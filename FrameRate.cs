using System;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace PowerSaver
{
    /// <summary>
    /// Fixes the game's FPS limit (ignored by Unity while VSync is on), adds more caps, and
    /// throttles the game while it is in the background.
    /// </summary>
    internal static class FrameRate
    {
        private const string CapKey = "fps_cap";
        private const string BackgroundKey = "background_fps";

        private static readonly int[] CapValues = { 0, 30, 40, 50, 60, 75, 90, 120, HalfRefresh };
        private const int HalfRefresh = -2;

        private static readonly int[] BackgroundValues = { 0, 10, 15, 30 };

        private static ModOptions options;
        private static bool installed;
        private static bool focused = true;
        private static int lastVSync = int.MinValue;
        private static int lastTarget = int.MinValue;
        private static int originalVSync;
        private static int originalTarget;

        internal static void RegisterOptions(ModOptions settings)
        {
            options = settings;
            settings.AddSelectionBox(CapKey,
                MenuText.Choices("game", "fps30", "fps40", "fps50", "fps60", "fps75", "fps90", "fps120", "half"),
                0, MenuText.Label("fps_cap"), _ => Apply());
            settings.AddSelectionBox(BackgroundKey, MenuText.Choices("off", "fps10", "fps15", "fps30"),
                2, MenuText.Label("background_fps"), _ => Apply());
        }

        internal static void Install()
        {
            originalVSync = QualitySettings.vSyncCount;
            originalTarget = Application.targetFrameRate;
            PowerSaverMod.Harmony.Patch(AccessTools.DeclaredMethod(typeof(DisplayManager), nameof(DisplayManager.SetVSyncAndLimitFPS)),
                postfix: new HarmonyMethod(typeof(FrameRate), nameof(AfterGameApplied)));
            focused = Application.isFocused;
            Application.focusChanged += OnFocusChanged;
            installed = true;
            Apply();
        }

        internal static void Shutdown()
        {
            if (!installed) return;
            installed = false;
            Application.focusChanged -= OnFocusChanged;
            // Hand control back to the game's own (unfixed) settings.
            var device = OptionsBinding.Instance ? OptionsBinding.Instance.DeviceOptions : null;
            if (device != null) DisplayManager.SetVSyncAndLimitFPS(device.GetInt("VSync", 1), ClampLimit(device.GetInt("LimitFPS", 0)));
            else { QualitySettings.vSyncCount = originalVSync; Application.targetFrameRate = originalTarget; }
        }

        private static void AfterGameApplied() => Apply();

        private static float nextBackgroundCheck;

        /// <summary>While unfocused, re-check once a second in case a friend joins or leaves.</summary>
        internal static void Tick()
        {
            if (!installed || focused || Time.unscaledTime < nextBackgroundCheck) return;
            nextBackgroundCheck = Time.unscaledTime + 1f;
            Apply();
        }

        private static void OnFocusChanged(bool hasFocus)
        {
            focused = hasFocus;
            Apply();
        }

        internal static string Describe() =>
            $"Frame pacing: vSync {QualitySettings.vSyncCount}, target {Application.targetFrameRate}.";

        internal static void Apply()
        {
            if (!installed) return;
            int background = BackgroundValues[Clamp(options.GetInt(BackgroundKey, 2), BackgroundValues.Length)];
            if (!focused && background > 0)
            {
                // Remote players depend on the host's ticks, and a client needs to keep up with
                // snapshots, so never go below 30 fps in a multiplayer session.
                int rate = InMultiplayer() ? Math.Max(30, background) : background;
                Set(0, rate, "in background");
                return;
            }

            var device = OptionsBinding.Instance ? OptionsBinding.Instance.DeviceOptions : null;
            int gameVSync = device != null ? device.GetInt("VSync", 1) : QualitySettings.vSyncCount;
            int gameLimit = device != null ? DisplayManager.limitFPSValues[ClampLimit(device.GetInt("LimitFPS", 0))] : 0;
            int choice = Clamp(options.GetInt(CapKey, 0), CapValues.Length);
            int cap = choice == 0 ? gameLimit : CapValues[choice];

            if (cap == HalfRefresh)
            {
                Set(2, -1, "half refresh rate");
                return;
            }
            if (cap <= 0)
            {
                Set(gameVSync, -1, "uncapped");
                return;
            }

            double hz = RefreshRate();
            if (gameVSync > 0 && hz > 1)
            {
                // A cap at or above the refresh rate is what VSync already does.
                if (cap >= hz - 1)
                {
                    Set(1, -1, $"cap {cap} >= {hz:0.#} Hz, VSync");
                    return;
                }
                // Use VSync every Nth refresh when the cap divides the refresh rate (50 on 100 Hz):
                // smooth pacing and no tearing.
                double ratio = hz / cap;
                int interval = (int)Math.Round(ratio);
                if (interval >= 2 && interval <= 4 && Math.Abs(ratio - interval) < 0.03 * interval)
                {
                    Set(interval, -1, $"cap {cap} on {hz:0.#} Hz, VSync every {interval} refreshes");
                    return;
                }
            }
            // Unity ignores targetFrameRate while VSync is on, so the cap needs VSync off.
            Set(0, cap, $"cap {cap}");
        }

        private static void Set(int vSync, int target, string reason)
        {
            QualitySettings.vSyncCount = vSync;
            Application.targetFrameRate = target;
            if (vSync == lastVSync && target == lastTarget) return;
            lastVSync = vSync;
            lastTarget = target;
            Debug.Log(PowerSaverMod.Tag + $"Frame pacing: vSync {vSync}, target {target} ({reason}).");
        }

        internal static bool InMultiplayer()
        {
            if (NetworkServer.active) return NetworkServer.connections.Count > 1;
            return NetworkClient.active;
        }

        private static double RefreshRate()
        {
            try { return Screen.currentResolution.refreshRateRatio.value; }
            catch { return 0; }
        }

        private static int ClampLimit(int index) => Clamp(index, DisplayManager.limitFPSValues.Length);

        private static int Clamp(int index, int length) => index < 0 || index >= length ? 0 : index;
    }
}
