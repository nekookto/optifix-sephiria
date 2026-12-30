using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PowerSaver
{
    public sealed class PowerSaverMod : WorkshopModBase
    {
        internal const string Tag = "[PowerSaver] ";
        internal static ModOptions Options;
        internal static Harmony Harmony;
        internal static string Version = "?";
        private GameObject host;

        protected override void OnModLoaded()
        {
            Version = metadata.modVersion;
            Options = Context.Options;
            Options.DisplayName = MenuText.Label("title");
            Harmony = new Harmony(Context.Definition.ModId);

            Rendering.RegisterOptions(Options);
            FrameRate.RegisterOptions(Options);
            CpuPatches.RegisterOptions(Options);

            Run("menu text", MenuText.Install);
            Run("frame rate", FrameRate.Install);
            Run("rendering", Rendering.Install);
            Run("CPU patches", CpuPatches.Install);
#if POWERSAVER_DIAGNOSTICS
            Run("faded UI culling", FadedUi.Install);
            Run("profiler", Profiler.Install);
            Run("power test", PowerTest.Install);
#endif

            host = new GameObject("PowerSaver");
            Object.DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            host.AddComponent<PowerSaverDriver>();
            SceneManager.sceneLoaded += OnSceneLoaded;
            Debug.Log(Tag + $"{Version} ready. {Rendering.Describe()} {FrameRate.Describe()}");
        }

        protected override void OnModUnloaded()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (host) Object.Destroy(host);
#if POWERSAVER_DIAGNOSTICS
            Run("power test shutdown", PowerTest.Shutdown);
            Run("profiler shutdown", Profiler.Shutdown);
            Run("faded UI restore", FadedUi.Shutdown);
            Run("NVIDIA library", Nvml.Shutdown);
#endif
            Run("rendering restore", Rendering.Restore);
            Run("frame rate restore", FrameRate.Shutdown);
            Run("worker threads restore", CpuPatches.Restore);
            Harmony?.UnpatchAll(Harmony.Id);
            Options?.UnregisterUI();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
#if POWERSAVER_DIAGNOSTICS
            Run("scene settings", Rendering.OnSceneLoaded);
#endif
            Run("frame pacing", FrameRate.Apply);
        }

        internal static void Run(string what, Action action)
        {
            try { action(); }
            catch (Exception error) { Debug.LogWarning(Tag + what + " unavailable: " + error); }
        }
    }

    internal sealed class PowerSaverDriver : MonoBehaviour
    {
        private void Update()
        {
            FrameRate.Tick();
            Rendering.Tick();
#if POWERSAVER_DIAGNOSTICS
            Profiler.Tick();
            PowerTest.Tick();
#endif
        }

        private void LateUpdate()
        {
            // Coroutines that drive the screen-effect materials resume after Update, so this
            // sees the values that will be rendered this frame.
            Rendering.GateScreenEffects();
        }

#if POWERSAVER_DIAGNOSTICS
        private void OnGUI()
        {
            Profiler.DrawOverlay();
            PowerTest.Draw();
        }
#endif
    }
}
