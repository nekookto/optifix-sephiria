using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Mirror;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.LowLevel;
using Debug = UnityEngine.Debug;

namespace PowerSaver
{
    /// <summary>
    /// Lightweight in-game profiler for release builds. Times every engine phase of the player
    /// loop, optionally every script Update/LateUpdate/FixedUpdate, and reads the counters Unity
    /// exposes in release players. Costs nothing while switched off.
    /// </summary>
    internal static class Profiler
    {
        private const string OverlayKey = "profiler_overlay";
        private const string LogKey = "profiler_log";
        private const string ScriptsKey = "profiler_scripts";
        private const float OverlayWindow = 1f;
        private const float LogWindow = 30f;

        private static ModOptions options;
        private static bool overlay;
        private static bool logging;

        // Player loop phase timing.
        private sealed class Marker { }
        private static bool loopInstalled;
        private static string[] labels = new string[0];
        private static long[] phaseTicks = new long[0];
        private static long lastMark;
        private static Window overlayWindow;
        private static Window logWindow;

        // Script timing.
        private static readonly Harmony ScriptHarmony = new Harmony("inuok.powersaver.profiler");
        private static readonly Dictionary<MethodBase, int> ScriptIndex = new Dictionary<MethodBase, int>();
        private static readonly List<MethodBase> Scripts = new List<MethodBase>();
        private static long[] scriptTicks = new long[0];
        private static long[] scriptCalls = new long[0];
        private static readonly long[] StackStart = new long[64];
        private static readonly long[] StackChild = new long[64];
        private static int depth;
        private static List<MethodBase> pending;
        private static int pendingAt;
        private static bool scriptsWanted;
        private static bool scriptsPatched;

        // Counters.
        private static ProfilerRecorder gcAlloc, drawCalls, batches, setPass, mainThread, renderThread;
        private static readonly FrameTiming[] Timing = new FrameTiming[1];
        private static string overlayText = "";
        private static GUIStyle style;

        private sealed class Window
        {
            internal readonly float Length;
            internal float Started = -1f;
            internal int Frames;
            internal long[] Phases = new long[0];
            internal long[] ScriptTicks = new long[0];
            internal long[] ScriptCalls = new long[0];
            internal long GcBytes;
            internal int GcCollections;
            internal long DrawCalls, Batches, SetPass;
            internal double GpuMs, CpuMainMs, CpuRenderMs;
            internal int GpuSamples;
            internal long SkippedMessages;
            internal Window(float length) { Length = length; }
        }

        internal static void RegisterOptions(ModOptions settings)
        {
            options = settings;
            settings.AddToggle(OverlayKey, false, "Profiler: show on-screen overlay", _ => Refresh());
            settings.AddToggle(LogKey, false, "Profiler: write a report to the game log every 30 s", _ => Refresh());
            settings.AddToggle(ScriptsKey, false, "Profiler: time every script update (also writes the report; slower)", _ => Refresh());
        }

        internal static void Install()
        {
            overlayWindow = new Window(OverlayWindow);
            logWindow = new Window(LogWindow);
            Health.CaptureMainThread();
            Refresh();
        }

        private static void Refresh()
        {
            if (overlayWindow == null) return;
            overlay = options.GetBool(OverlayKey, false);
            bool scripts = options.GetBool(ScriptsKey, false);
            logging = options.GetBool(LogKey, false) || scripts; // script timing is useless without a report
            bool active = overlay || logging;
            if (active && !loopInstalled) InstallLoop();
            else if (!active && loopInstalled) RemoveLoop();
            scriptsWanted = scripts;
            if (scriptsWanted && !scriptsPatched && pending == null) BeginScriptPatching();
            else if (!scriptsWanted && (scriptsPatched || pending != null)) UnpatchScripts();
            overlayWindow.Started = logWindow.Started = -1f;
        }

        internal static void Shutdown()
        {
            if (scriptsPatched || pending != null) UnpatchScripts();
            if (loopInstalled) RemoveLoop();
        }

        // ---- Player loop ------------------------------------------------------------------------

        private static void InstallLoop()
        {
            var root = PlayerLoop.GetCurrentPlayerLoop();
            var names = new List<string>();
            var phases = root.subSystemList;
            for (int p = 0; p < phases.Length; p++)
            {
                var phase = phases[p];
                string phaseName = phase.type != null ? phase.type.Name : "Phase" + p;
                var subs = phase.subSystemList ?? new PlayerLoopSystem[0];
                var list = new List<PlayerLoopSystem>(subs.Length * 2 + 1);
                // The marker at the start of a phase collects the time since the previous phase ended.
                list.Add(MakeMarker(names, p == 0 ? "(between frames)" : phaseName + " (gap)"));
                foreach (var sub in subs)
                {
                    list.Add(sub);
                    list.Add(MakeMarker(names, phaseName + "." + (sub.type != null ? sub.type.Name : "?")));
                }
                phase.subSystemList = list.ToArray();
                phases[p] = phase;
            }
            root.subSystemList = phases;
            labels = names.ToArray();
            phaseTicks = new long[labels.Length];
            lastMark = Stopwatch.GetTimestamp();
            PlayerLoop.SetPlayerLoop(root);
            loopInstalled = true;
            StartRecorders();
            Debug.Log(PowerSaverMod.Tag + $"Profiler on: {labels.Length} player loop markers.");
        }

        private static PlayerLoopSystem MakeMarker(List<string> names, string label)
        {
            int index = names.Count;
            names.Add(label);
            PlayerLoopSystem.UpdateFunction mark = index == 0 ? (PlayerLoopSystem.UpdateFunction)FrameStart : () => Mark(index);
            return new PlayerLoopSystem { type = typeof(Marker), updateDelegate = mark };
        }

        private static void FrameStart()
        {
            Mark(0);
            depth = 0;
        }

        private static void Mark(int index)
        {
            long now = Stopwatch.GetTimestamp();
            phaseTicks[index] += now - lastMark;
            lastMark = now;
        }

        private static void RemoveLoop()
        {
            // Remove only our markers so systems other code added since then survive.
            var root = PlayerLoop.GetCurrentPlayerLoop();
            var phases = root.subSystemList;
            for (int p = 0; p < phases.Length; p++)
            {
                var phase = phases[p];
                if (phase.subSystemList == null) continue;
                phase.subSystemList = phase.subSystemList.Where(s => s.type != typeof(Marker)).ToArray();
                phases[p] = phase;
            }
            root.subSystemList = phases;
            PlayerLoop.SetPlayerLoop(root);
            loopInstalled = false;
            StopRecorders();
            overlayText = "";
            Debug.Log(PowerSaverMod.Tag + "Profiler off.");
        }

        // ---- Script timing ----------------------------------------------------------------------

        private static void BeginScriptPatching()
        {
            var names = new HashSet<string> { "Update", "LateUpdate", "FixedUpdate" };
            var assemblies = new[] { typeof(DisplayManager).Assembly, typeof(NetworkServer).Assembly }
                .Concat(AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "Mirror.Components"))
                .Distinct();
            pending = new List<MethodBase>();
            foreach (var assembly in assemblies)
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException error) { types = error.Types.Where(t => t != null).ToArray(); }
                foreach (var type in types)
                {
                    if (type.ContainsGenericParameters || !typeof(MonoBehaviour).IsAssignableFrom(type)) continue;
                    foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (!names.Contains(method.Name) || method.IsAbstract || method.GetParameters().Length != 0 ||
                            method.ReturnType != typeof(void) || method.GetMethodBody() == null) continue;
                        pending.Add(method);
                    }
                }
            }
            pendingAt = 0;
            Debug.Log(PowerSaverMod.Tag + $"Profiler: timing {pending.Count} script update methods (patching over the next few frames).");
        }

        private static void PatchSomeScripts()
        {
            var prefix = new HarmonyMethod(typeof(Profiler), nameof(ScriptPrefix)) { priority = Priority.First };
            var postfix = new HarmonyMethod(typeof(Profiler), nameof(ScriptPostfix)) { priority = Priority.Last };
            int end = Math.Min(pending.Count, pendingAt + 25);
            for (; pendingAt < end; pendingAt++)
            {
                var method = pending[pendingAt];
                try
                {
                    if (!ScriptIndex.ContainsKey(method))
                    {
                        ScriptIndex[method] = Scripts.Count;
                        Scripts.Add(method);
                    }
                    ScriptHarmony.Patch(method, prefix: prefix, postfix: postfix);
                }
                catch (Exception error)
                {
                    Debug.LogWarning(PowerSaverMod.Tag + $"Profiler could not time {method.DeclaringType?.Name}.{method.Name}: {error.Message}");
                }
            }
            if (scriptTicks.Length < Scripts.Count)
            {
                Array.Resize(ref scriptTicks, Scripts.Count);
                Array.Resize(ref scriptCalls, Scripts.Count);
            }
            if (pendingAt >= pending.Count)
            {
                pending = null;
                scriptsPatched = true;
                Debug.Log(PowerSaverMod.Tag + "Profiler: script timing ready.");
            }
        }

        private static void UnpatchScripts()
        {
            pending = null;
            scriptsPatched = false;
            ScriptHarmony.UnpatchAll(ScriptHarmony.Id);
        }

        private static void ScriptPrefix()
        {
            if (depth < StackStart.Length)
            {
                StackStart[depth] = Stopwatch.GetTimestamp();
                StackChild[depth] = 0;
            }
            depth++;
        }

        private static void ScriptPostfix(MethodBase __originalMethod)
        {
            if (depth <= 0) return;
            depth--;
            if (depth >= StackStart.Length) return;
            long elapsed = Stopwatch.GetTimestamp() - StackStart[depth];
            if (ScriptIndex.TryGetValue(__originalMethod, out int index) && index < scriptTicks.Length)
            {
                // Exclusive time: base.Update() calls inside an override count for the base method.
                scriptTicks[index] += elapsed - StackChild[depth];
                scriptCalls[index]++;
            }
            if (depth > 0 && depth - 1 < StackChild.Length) StackChild[depth - 1] += elapsed;
        }

        // ---- Counters ---------------------------------------------------------------------------

        private static void StartRecorders()
        {
            gcAlloc = Start(ProfilerCategory.Memory, "GC Allocated In Frame");
            drawCalls = Start(ProfilerCategory.Render, "Draw Calls Count");
            batches = Start(ProfilerCategory.Render, "Batches Count");
            setPass = Start(ProfilerCategory.Render, "SetPass Calls Count");
            mainThread = Start(ProfilerCategory.Internal, "Main Thread");
            renderThread = Start(ProfilerCategory.Internal, "Render Thread");
        }

        private static ProfilerRecorder Start(ProfilerCategory category, string name)
        {
            try { return ProfilerRecorder.StartNew(category, name); }
            catch { return default; }
        }

        private static void StopRecorders()
        {
            foreach (var recorder in new[] { gcAlloc, drawCalls, batches, setPass, mainThread, renderThread })
                if (recorder.Valid) recorder.Dispose();
            gcAlloc = drawCalls = batches = setPass = mainThread = renderThread = default;
        }

        private static long Last(ProfilerRecorder recorder) => recorder.Valid ? recorder.LastValue : -1;

        // ---- Per-frame bookkeeping --------------------------------------------------------------

        internal static void Tick()
        {
            if (pending != null) PatchSomeScripts();
            if (!loopInstalled) return;

            long gc = Last(gcAlloc);
            long draws = Last(drawCalls), batch = Last(batches), passes = Last(setPass);
            double gpu = 0, cpuMain = 0, cpuRender = 0;
            try
            {
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, Timing) > 0)
                {
                    gpu = Timing[0].gpuFrameTime;
                    cpuMain = Timing[0].cpuMainThreadFrameTime;
                    cpuRender = Timing[0].cpuRenderThreadFrameTime;
                }
            }
            catch { }

            float now = Time.unscaledTime;
            foreach (var window in new[] { overlayWindow, logWindow })
            {
                if (window.Started < 0f) Reset(window, now);
                window.Frames++;
                if (gc > 0) window.GcBytes += gc;
                if (draws > 0) window.DrawCalls += draws;
                if (batch > 0) window.Batches += batch;
                if (passes > 0) window.SetPass += passes;
                if (gpu > 0) { window.GpuMs += gpu; window.CpuMainMs += cpuMain; window.CpuRenderMs += cpuRender; window.GpuSamples++; }
            }

            if (now - overlayWindow.Started >= overlayWindow.Length)
            {
                if (overlay) overlayText = Health.Short() + "\n" + Report(overlayWindow, now, 12, 10);
                Reset(overlayWindow, now);
            }
            if (now - logWindow.Started >= logWindow.Length)
            {
                if (logging) Debug.Log(PowerSaverMod.Tag + "Profiler report\n" + Report(logWindow, now, 40, 40) + Health.Long());
                Reset(logWindow, now);
            }
        }

        private static void Reset(Window window, float now)
        {
            window.Started = now;
            window.Frames = 0;
            window.Phases = (long[])phaseTicks.Clone();
            window.ScriptTicks = (long[])scriptTicks.Clone();
            window.ScriptCalls = (long[])scriptCalls.Clone();
            window.GcBytes = window.DrawCalls = window.Batches = window.SetPass = 0;
            window.GcCollections = GC.CollectionCount(0);
            window.GpuMs = window.CpuMainMs = window.CpuRenderMs = 0;
            window.GpuSamples = 0;
            window.SkippedMessages = CpuPatches.SkippedMessages;
        }

        private static double Ms(long ticks, int frames) => frames == 0 ? 0 : ticks * 1000.0 / Stopwatch.Frequency / frames;

        private static string Report(Window window, float now, int phaseLines, int scriptLines)
        {
            int frames = Math.Max(1, window.Frames);
            float seconds = Math.Max(0.001f, now - window.Started);
            var text = new StringBuilder();
            long total = 0;
            var phases = new List<(string label, long ticks)>();
            for (int i = 0; i < labels.Length && i < window.Phases.Length; i++)
            {
                long delta = phaseTicks[i] - window.Phases[i];
                total += delta;
                phases.Add((labels[i], delta));
            }
            text.Append($"OptiFix {PowerSaverMod.Version} | {window.Frames / seconds:0.0} fps | frame {Ms(total, frames):0.00} ms | " +
                        $"vSync {QualitySettings.vSyncCount} target {Application.targetFrameRate} | focus {Application.isFocused}\n");
            text.Append(Rendering.Summary()).Append(" | ").Append(CpuPatches.Summary()).Append('\n');
            if (window.GpuSamples > 0)
                text.Append($"GPU {window.GpuMs / window.GpuSamples:0.00} ms | CPU main {window.CpuMainMs / window.GpuSamples:0.00} ms | render thread {window.CpuRenderMs / window.GpuSamples:0.00} ms\n");
            var counters = new List<string>();
            if (window.GcBytes > 0) counters.Add($"GC alloc {window.GcBytes / frames / 1024.0:0.0} KB/frame");
            counters.Add($"GC collections {GC.CollectionCount(0) - window.GcCollections}");
            if (window.DrawCalls > 0) counters.Add($"draw calls {window.DrawCalls / frames}");
            if (window.Batches > 0) counters.Add($"batches {window.Batches / frames}");
            if (window.SetPass > 0) counters.Add($"set-pass {window.SetPass / frames}");
            long skipped = CpuPatches.SkippedMessages - window.SkippedMessages;
            if (NetworkServer.active) counters.Add($"net conns {NetworkServer.connections.Count}, solo msgs skipped {skipped / seconds:0}/s");
            text.Append(string.Join(" | ", counters)).Append('\n');

            text.Append("-- Player loop (ms/frame; WaitForLastPresentation = idle, waiting for VSync/cap) --\n");
            foreach (var (label, ticks) in phases.OrderByDescending(p => p.ticks).Take(phaseLines))
            {
                double ms = Ms(ticks, frames);
                if (ms < 0.01) break;
                text.Append($"{ms,7:0.00}  {label}\n");
            }

            if (scriptsPatched || pending != null)
            {
                var scripts = new List<(int index, long ticks, long calls)>();
                for (int i = 0; i < Scripts.Count && i < window.ScriptTicks.Length; i++)
                {
                    long delta = scriptTicks[i] - window.ScriptTicks[i];
                    if (delta > 0) scripts.Add((i, delta, scriptCalls[i] - window.ScriptCalls[i]));
                }
                long scriptTotal = scripts.Sum(s => s.ticks);
                text.Append($"-- Scripts (exclusive ms/frame, calls/frame), total {Ms(scriptTotal, frames):0.00} ms --\n");
                foreach (var (index, ticks, calls) in scripts.OrderByDescending(s => s.ticks).Take(scriptLines))
                {
                    var method = Scripts[index];
                    text.Append($"{Ms(ticks, frames),7:0.000}  {calls / (double)frames,7:0.0}  {method.DeclaringType?.Name}.{method.Name}\n");
                }
            }
            return text.ToString();
        }

        internal static void DrawOverlay()
        {
            if (!overlay || !loopInstalled || string.IsNullOrEmpty(overlayText)) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 13, richText = false, wordWrap = false };
                style.normal.textColor = Color.white;
            }
            var content = new GUIContent(overlayText);
            Vector2 size = style.CalcSize(content);
            GUI.Box(new Rect(8, 8, size.x + 8, size.y + 4), content, style);
        }
    }
}
