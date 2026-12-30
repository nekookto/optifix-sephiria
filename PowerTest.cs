using System;
using System.Diagnostics;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace PowerSaver
{
    /// <summary>
    /// Steps through the GPU settings, holding each one for a short time, and measures frame rate,
    /// process CPU and (on NVIDIA) GPU board power for each. Prints a table on screen and to the log,
    /// then puts every setting back.
    /// </summary>
    internal static class PowerTest
    {
        private const string Key = "power_test";
        private const float Countdown = 6f, Settle = 8f, Measure = 20f;

        private struct Step
        {
            internal string Name;
            internal float Scale;
            internal int Light, Bloom;
            internal bool CullUi;
        }

        private static readonly Step[] Steps =
        {
            new Step { Name = "Game as shipped (100%, lights 100%, bloom full)", Scale = 1f, Light = 0, Bloom = 0, CullUi = false },
            new Step { Name = "Render 50%", Scale = 0.5f, Light = 0, Bloom = 0, CullUi = false },
            new Step { Name = "Render 25%", Scale = 0.25f, Light = 0, Bloom = 0, CullUi = false },
            new Step { Name = "25% + lights 50%", Scale = 0.25f, Light = 1, Bloom = 0, CullUi = false },
            new Step { Name = "25% + lights 50% + bloom quarter", Scale = 0.25f, Light = 1, Bloom = 1, CullUi = false },
            new Step { Name = "25% + lights 50% + bloom off", Scale = 0.25f, Light = 1, Bloom = 2, CullUi = false },
            new Step { Name = "25% + lights 50% + bloom quarter + skip faded UI", Scale = 0.25f, Light = 1, Bloom = 1, CullUi = true },
            new Step { Name = "Game as shipped again (checks for heat drift)", Scale = 1f, Light = 0, Bloom = 0, CullUi = false },
        };

        private sealed class Result
        {
            internal int Frames;
            internal double Seconds, CpuSeconds;
            internal double Watts, Load, CoreMhz, MemoryMhz;
            internal int GpuSamples;
            internal bool LostFocus;
        }

        private static ModOptions options;
        private static bool running;
        private static int step;
        private static float phaseStart;
        private static bool measuring;
        private static Result[] results;
        private static TimeSpan cpuStart;
        private static float nextGpuSample;
        private static string table;
        private static float tableUntil;
        private static GUIStyle style;

        internal static void RegisterOptions(ModOptions settings)
        {
            options = settings;
            settings.AddToggle(Key, false, "Power test: compare settings (turn on, close the menu, stand still for 4 min)", on =>
            {
                if (on) Begin();
                else if (running) Finish(aborted: true);
            });
        }

        internal static void Install()
        {
            // A test can't survive a restart; don't leave the toggle showing on.
            if (options.GetBool(Key, false)) { options.SetBool(Key, false); options.Save(); }
        }

        private static void Begin()
        {
            if (running) return;
            running = true;
            step = -1;
            results = new Result[Steps.Length];
            phaseStart = Time.realtimeSinceStartup;
            table = null;
            Debug.Log(PowerSaverMod.Tag + $"Power test started at {DateTime.Now:HH:mm:ss}. NVIDIA power readings {(Nvml.Available ? "available" : "unavailable")}.");
        }

        internal static void Tick()
        {
            if (!running) return;
            float now = Time.realtimeSinceStartup;
            if (step < 0)
            {
                if (now - phaseStart >= Countdown) StartStep(0, now);
                return;
            }

            var result = results[step];
            if (!Application.isFocused) result.LostFocus = true;
            if (!measuring)
            {
                if (now - phaseStart < Settle) return;
                measuring = true;
                phaseStart = now;
                cpuStart = ProcessCpu();
                nextGpuSample = now;
                return;
            }

            result.Frames++;
            if (now >= nextGpuSample && Nvml.TryRead(out var gpu))
            {
                result.Watts += gpu.Watts;
                result.Load += gpu.Load;
                result.CoreMhz += gpu.CoreMhz;
                result.MemoryMhz += gpu.MemoryMhz;
                result.GpuSamples++;
                nextGpuSample = now + 0.25f;
            }
            if (now - phaseStart >= Measure)
            {
                result.Seconds = now - phaseStart;
                result.CpuSeconds = (ProcessCpu() - cpuStart).TotalSeconds;
                if (step + 1 < Steps.Length) StartStep(step + 1, now);
                else Finish(aborted: false);
            }
        }

        private static void StartStep(int index, float now)
        {
            step = index;
            measuring = false;
            phaseStart = now;
            results[index] = new Result();
            var s = Steps[index];
            Rendering.SetTest(new Rendering.TestSettings { Scale = s.Scale, Light = s.Light, Bloom = s.Bloom });
            FadedUi.TestOverride = s.CullUi;
            FadedUi.Refresh();
            Debug.Log(PowerSaverMod.Tag + $"Power test step {index + 1}/{Steps.Length} at {DateTime.Now:HH:mm:ss}: {s.Name}");
        }

        private static void Finish(bool aborted)
        {
            running = false;
            Rendering.SetTest(null);
            FadedUi.TestOverride = null;
            FadedUi.Refresh();
            if (options.GetBool(Key, false)) { options.SetBool(Key, false); options.Save(); }

            var text = new StringBuilder();
            text.Append(aborted ? "Power test stopped early.\n" : "Power test results (lower is better):\n");
            bool gpu = false;
            for (int i = 0; i < Steps.Length; i++)
            {
                var r = results?[i];
                if (r == null || r.Seconds <= 0) continue;
                text.Append($"{i + 1}. {Steps[i].Name}\n    {r.Frames / r.Seconds:0.0} fps | process CPU {r.CpuSeconds / r.Seconds * 100:0}% of a core");
                if (r.GpuSamples > 0)
                {
                    gpu = true;
                    double n = r.GpuSamples;
                    text.Append($" | GPU {r.Watts / n:0.0} W, load {r.Load / n:0}%, {r.CoreMhz / n:0}/{r.MemoryMhz / n:0} MHz");
                }
                if (r.LostFocus) text.Append(" | game lost focus (ignore this row)");
                text.Append('\n');
            }
            if (!gpu) text.Append("(GPU power can only be read on NVIDIA graphics.)\n");
            table = text.ToString();
            tableUntil = Time.realtimeSinceStartup + 90f;
            Debug.Log(PowerSaverMod.Tag + $"{DateTime.Now:HH:mm:ss} " + table);
        }

        internal static void Shutdown()
        {
            if (running) Finish(aborted: true);
        }

        private static TimeSpan ProcessCpu()
        {
            try { using (var process = Process.GetCurrentProcess()) return process.TotalProcessorTime; }
            catch { return TimeSpan.Zero; }
        }

        internal static void Draw()
        {
            string text;
            if (running)
            {
                float now = Time.realtimeSinceStartup;
                if (step < 0) text = $"Power test starts in {Countdown - (now - phaseStart):0} s. Close the menu and stand still somewhere quiet.";
                else
                {
                    string phase = measuring ? $"measuring, {Measure - (now - phaseStart):0} s left" : "settling";
                    text = $"Power test {step + 1}/{Steps.Length}: {Steps[step].Name}\n{phase}. Stand still; don't open menus or switch windows.";
                }
            }
            else if (table != null && Time.realtimeSinceStartup < tableUntil) text = table + "(also saved in Player.log)";
            else return;

            if (style == null)
                style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 15, richText = false, wordWrap = false };
            var content = new GUIContent(text);
            var size = style.CalcSize(content);
            GUI.Box(new Rect(Screen.width - size.x - 24, 8, size.x + 12, size.y + 6), content, style);
        }
    }
}
