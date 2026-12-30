using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PowerSaver
{
    /// <summary>
    /// Slow-moving health numbers for spotting drift over a long session: process and per-thread
    /// CPU use, managed memory, and how many objects of each kind exist. Comparing an early report
    /// with a late one shows whether the game itself is doing more work over time.
    /// </summary>
    internal static class Health
    {
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);
        [DllImport("kernel32.dll")] private static extern bool Thread32First(IntPtr snapshot, ref ThreadEntry entry);
        [DllImport("kernel32.dll")] private static extern bool Thread32Next(IntPtr snapshot, ref ThreadEntry entry);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenThread(uint access, bool inherit, uint threadId);
        [DllImport("kernel32.dll")] private static extern bool GetThreadTimes(IntPtr thread, out long created, out long exited, out long kernel, out long user);
        [DllImport("kernel32.dll")] private static extern int GetThreadDescription(IntPtr thread, out IntPtr description);
        [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

        [StructLayout(LayoutKind.Sequential)]
        private struct ThreadEntry
        {
            public uint Size, Usage, ThreadId, OwnerProcessId;
            public int BasePriority, DeltaPriority;
            public uint Flags;
        }

        private const uint SnapThreads = 0x4, ThreadQueryLimitedInformation = 0x0800;
        private static readonly IntPtr InvalidHandle = new IntPtr(-1);
        private static readonly Dictionary<int, string> ThreadNames = new Dictionary<int, string>();
        private static bool namesUnavailable;

        private static readonly float SessionStart = Time.realtimeSinceStartup;
        private static int mainThreadId = -1;

        private sealed class CpuSample
        {
            internal DateTime Wall = DateTime.MinValue;
            internal TimeSpan Process;
            internal Dictionary<int, TimeSpan> Threads = new Dictionary<int, TimeSpan>();
        }

        private static readonly CpuSample OverlaySample = new CpuSample();
        private static readonly CpuSample LogSample = new CpuSample();

        internal static void CaptureMainThread()
        {
            try { mainThreadId = (int)GetCurrentThreadId(); } catch { }
        }

        /// <summary>Process CPU as a percentage of one core, plus managed heap. Cheap.</summary>
        internal static string Short()
        {
            var text = new StringBuilder();
            try
            {
                using (var process = Process.GetCurrentProcess())
                {
                    var now = DateTime.UtcNow;
                    var cpu = process.TotalProcessorTime;
                    if (OverlaySample.Wall != DateTime.MinValue)
                    {
                        double wall = (now - OverlaySample.Wall).TotalSeconds;
                        if (wall > 0) text.Append($"process CPU {(cpu - OverlaySample.Process).TotalSeconds / wall * 100:0}% of a core | ");
                    }
                    OverlaySample.Wall = now;
                    OverlaySample.Process = cpu;
                }
            }
            catch { }
            text.Append(Memory());
            string gpu = Nvml.Text();
            if (gpu != null) text.Append(" | ").Append(gpu);
            return text.ToString();
        }

        private static string Memory()
        {
            long heap = 0, used = 0;
            try
            {
                heap = UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong();
                used = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            }
            catch { }
            if (used <= 0) used = GC.GetTotalMemory(false);
            return heap > 0 ? $"managed heap {used / 1048576.0:0} / {heap / 1048576.0:0} MB" : $"managed heap {used / 1048576.0:0} MB";
        }

        /// <summary>Full report for the log: per-thread CPU, memory, and object counts. Takes a few ms.</summary>
        internal static string Long()
        {
            var text = new StringBuilder();
            text.Append($"-- Health at {(Time.realtimeSinceStartup - SessionStart) / 60f:0.0} min ({DateTime.Now:HH:mm:ss}) --\n");
            string gpu = Nvml.Text();
            if (gpu != null) text.Append(gpu).Append('\n');
            try { AppendCpu(text); }
            catch (Exception error) { text.Append("CPU: n/a (" + error.Message + ")\n"); }
            text.Append(Memory());
            try { text.Append($" | Unity objects {Object.FindObjectsByType<Object>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length}"); } catch { }
            text.Append('\n');
            try { AppendObjects(text); }
            catch (Exception error) { text.Append("Objects: n/a (" + error.Message + ")\n"); }
            text.Append(Census.Render());
            return text.ToString();
        }

        private static void AppendCpu(StringBuilder text)
        {
            using (var process = Process.GetCurrentProcess())
            {
                var now = DateTime.UtcNow;
                var cpu = process.TotalProcessorTime;
                var threads = ThreadTimes(); // Mono's Process.Threads is empty, so ask Windows directly

                if (LogSample.Wall != DateTime.MinValue)
                {
                    double wall = Math.Max(0.001, (now - LogSample.Wall).TotalSeconds);
                    text.Append($"process CPU {(cpu - LogSample.Process).TotalSeconds / wall * 100:0}% of a core, {threads.Count} threads ({Environment.ProcessorCount} logical CPUs)\n");
                    var busy = threads
                        .Select(pair => (id: pair.Key, percent: (pair.Value - (LogSample.Threads.TryGetValue(pair.Key, out var before) ? before : TimeSpan.Zero)).TotalSeconds / wall * 100))
                        .Where(t => t.percent >= 0.5)
                        .OrderByDescending(t => t.percent)
                        .Take(12)
                        .Select(t => $"{ThreadLabel(t.id)} {t.percent:0.0}%");
                    text.Append("busiest threads: ").Append(string.Join(", ", busy)).Append('\n');
                }
                else
                {
                    text.Append($"process CPU: first sample, {threads.Count} threads (per-thread use appears from the next report)\n");
                }
                LogSample.Wall = now;
                LogSample.Process = cpu;
                LogSample.Threads = threads;
            }
        }

        private static Dictionary<int, TimeSpan> ThreadTimes()
        {
            var threads = new Dictionary<int, TimeSpan>();
            uint self = GetCurrentProcessId();
            IntPtr snapshot = CreateToolhelp32Snapshot(SnapThreads, 0);
            if (snapshot == InvalidHandle || snapshot == IntPtr.Zero) return threads;
            try
            {
                var entry = new ThreadEntry { Size = (uint)Marshal.SizeOf(typeof(ThreadEntry)) };
                for (bool more = Thread32First(snapshot, ref entry); more; more = Thread32Next(snapshot, ref entry))
                {
                    if (entry.OwnerProcessId != self) continue;
                    IntPtr handle = OpenThread(ThreadQueryLimitedInformation, false, entry.ThreadId);
                    if (handle == IntPtr.Zero) continue;
                    try
                    {
                        // FILETIME units are 100 ns, the same as TimeSpan ticks.
                        if (GetThreadTimes(handle, out _, out _, out long kernel, out long user))
                            threads[(int)entry.ThreadId] = new TimeSpan(kernel + user);
                        RememberName((int)entry.ThreadId, handle);
                    }
                    finally { CloseHandle(handle); }
                }
            }
            finally { CloseHandle(snapshot); }
            return threads;
        }

        private static void RememberName(int id, IntPtr handle)
        {
            if (namesUnavailable || ThreadNames.ContainsKey(id)) return;
            string name = null;
            try
            {
                if (GetThreadDescription(handle, out IntPtr text) >= 0 && text != IntPtr.Zero)
                {
                    name = Marshal.PtrToStringUni(text);
                    LocalFree(text);
                }
            }
            catch (EntryPointNotFoundException) { namesUnavailable = true; }
            ThreadNames[id] = string.IsNullOrEmpty(name) ? null : name;
        }

        private static string ThreadLabel(int id)
        {
            if (id == mainThreadId) return "main";
            return ThreadNames.TryGetValue(id, out var name) && name != null ? $"{name} #{id}" : "#" + id;
        }

        private static void AppendObjects(StringBuilder text)
        {
            int gameObjects = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            int allGameObjects = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            int particles = Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(p => p.isPlaying);
            int audio = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(a => a.isPlaying);
            int animators = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(a => a.isActiveAndEnabled);
            int renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(r => r.enabled);
            text.Append($"GameObjects active {gameObjects} / total {allGameObjects} | renderers {renderers} | animators {animators} | playing particles {particles} | playing audio {audio}\n");

            int textures = Resources.FindObjectsOfTypeAll<Texture>().Length;
            int renderTextures = Resources.FindObjectsOfTypeAll<RenderTexture>().Length;
            int materials = Resources.FindObjectsOfTypeAll<Material>().Length;
            int meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            text.Append($"loaded textures {textures} (render textures {renderTextures}) | materials {materials} | meshes {meshes}\n");

            // Everything Unity has in memory (assets included), by type, so growth can be pinned on something.
            var all = Resources.FindObjectsOfTypeAll<Object>();
            var kinds = all.GroupBy(o => o.GetType().Name)
                .Select(g => (name: g.Key, count: g.Count()))
                .OrderByDescending(g => g.count)
                .Take(14)
                .Select(g => $"{g.name} {g.count}");
            text.Append($"all loaded objects {all.Length}, by type: ").Append(string.Join(", ", kinds)).Append('\n');

            var meshList = Resources.FindObjectsOfTypeAll<Mesh>();
            var meshNames = meshList.GroupBy(m => string.IsNullOrEmpty(m.name) ? "(unnamed)" : m.name)
                .Select(g => (name: g.Key, count: g.Count(), kb: g.Sum(m => (long)m.vertexCount) * 48 / 1024))
                .OrderByDescending(g => g.count)
                .Take(10)
                .Select(g => $"{g.name} {g.count} (~{g.kb} KB)");
            long vertices = meshList.Sum(m => (long)m.vertexCount);
            text.Append($"meshes by name ({vertices} vertices total): ").Append(string.Join(", ", meshNames)).Append('\n');

            var behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var top = behaviours.Where(b => b.enabled)
                .GroupBy(b => b.GetType().Name)
                .Select(g => (name: g.Key, count: g.Count()))
                .OrderByDescending(g => g.count)
                .Take(15)
                .Select(g => $"{g.name} {g.count}");
            text.Append($"enabled scripts {behaviours.Count(b => b.enabled)}, most common: ").Append(string.Join(", ", top)).Append('\n');
        }
    }
}
