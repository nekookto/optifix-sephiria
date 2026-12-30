using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace PowerSaver
{
    /// <summary>
    /// Runtime-only render settings. Nothing here is written to the game files; everything is
    /// restored when the mod unloads or an option goes back to the game's value.
    /// </summary>
    internal static class Rendering
    {
        private const string ScaleKey = "render_scale";
        private const string FilterKey = "upscale_filter";
        private const string LightKey = "light_scale";
        private const string HdrKey = "disable_hdr";
        private const string BloomKey = "bloom";
        private const string GrainKey = "disable_grain_ca";
        private const string ScreenFxKey = "screen_fx";

        // New choices go at the end so saved indices keep their meaning.
        private static readonly string[] ScaleChoices = { "p100", "p75", "p67", "p50", "p33", "p25" };
        private static readonly float[] ScaleValues = { 1f, 0.75f, 2f / 3f, 0.5f, 1f / 3f, 0.25f };
        // Measured with the power test (RTX 3060 Laptop, 3440x1440 @ 100 Hz): 100% 44 W, 50% 30 W, 25% 29 W GPU.
        // Snapping keeps at least two render pixels per art pixel at any common screen height, so 50% loses no art detail.
        private const int DefaultScale = 3;
        private static readonly string[] FilterChoices = { "nearest", "bilinear" };

        // The game's camera shows 2 * 5.625 world units (TargetTracker.DefaultZoom) at 16 pixels per unit,
        // so the art is 180 pixels tall. Rendering at a whole multiple of that keeps every art pixel the same size.
        private const float ArtPixelsTall = 2f * 5.625f * 16f;
        private static readonly string[] LightChoices = { "100% (game)", "50%", "25%" }; // diagnostics build only
        private static readonly float[] LightValues = { 0f, 0.5f, 0.25f };
        private static readonly string[] BloomChoices = { "Game", "Quarter resolution", "Off" };
        private static readonly string[] ScreenFxChoices = { "fx_visible", "fx_always", "off" };

        private static readonly int GlitchIntensity = Shader.PropertyToID("_GlitchIntensity");
        private static readonly int ColorIntensity = Shader.PropertyToID("_ColorIntensity");
        private static readonly int ColorTint = Shader.PropertyToID("_ColorTint");
        private static readonly int DistortionIntensity = Shader.PropertyToID("_Intensity");

        private static readonly AccessTools.FieldRef<Renderer2DData, float> LightScaleField =
            AccessTools.FieldRefAccess<Renderer2DData, float>("m_LightRenderTextureScale");

        private static ModOptions options;
        private static UniversalRenderPipelineAsset asset;
        private static bool installed;
        private static float originalScale;
        private static UpscalingFilterSelection originalFilter;
        private static bool originalHdr;
        private static readonly List<(Renderer2DData data, float scale)> Renderers2D = new List<(Renderer2DData, float)>();

        /// <summary>Settings forced by the power test (scale value, light index, bloom index); null = use the options.</summary>
#pragma warning disable CS0649 // only the diagnostics build assigns these
        internal struct TestSettings { internal float Scale; internal int Light, Bloom; }
#pragma warning restore CS0649
        private static TestSettings? test;

        internal static void SetTest(TestSettings? settings)
        {
            test = settings;
            ApplyPipeline();
            ApplyVolumes();
        }

        private static int appliedHeight;
        private static int renderRows;
        private static bool sharpUpscale;

        private static int screenFxMode;
        private static ScreenPass glitch;
        private static ScreenPass distortion;

        private static readonly Dictionary<Bloom, (bool active, bool overridden, BloomDownscaleMode mode)> Blooms =
            new Dictionary<Bloom, (bool, bool, BloomDownscaleMode)>();
        private static readonly Dictionary<VolumeComponent, bool> Extras = new Dictionary<VolumeComponent, bool>();

        private sealed class ScreenPass
        {
            internal FullScreenPassRendererFeature Feature;
            internal Material Material;
            internal bool OriginallyActive;
            internal bool Active;
        }

        internal static void RegisterOptions(ModOptions settings)
        {
            options = settings;
            settings.AddSelectionBox(ScaleKey, MenuText.Choices(ScaleChoices), DefaultScale, MenuText.Label("render_scale"), _ => ApplyPipeline());
            settings.AddSelectionBox(FilterKey, MenuText.Choices(FilterChoices), 0, MenuText.Label("upscale_filter"), _ => ApplyPipeline());
            settings.AddToggle(HdrKey, true, MenuText.Label("disable_hdr"), _ => ApplyPipeline());
            settings.AddSelectionBox(ScreenFxKey, MenuText.Choices(ScreenFxChoices), 0, MenuText.Label("screen_fx"), _ => ApplyScreenFxMode());
#if POWERSAVER_DIAGNOSTICS
            // The power test measured no saving from these (RTX 3060 Laptop), so players don't see them.
            settings.AddSelectionBox(LightKey, LightChoices, 0, "2D lighting resolution", _ => ApplyPipeline());
            settings.AddSelectionBox(BloomKey, BloomChoices, 0, "Bloom", _ => ApplyVolumes());
            settings.AddToggle(GrainKey, false, "Disable film grain and chromatic aberration", _ => ApplyVolumes());
#endif
        }

        internal static void Install()
        {
            asset = (QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
            if (asset == null) throw new InvalidOperationException("No URP asset is active.");
            originalScale = asset.renderScale;
            originalFilter = asset.upscalingFilter;
            originalHdr = asset.supportsHDR;

            foreach (var data in asset.rendererDataList)
            {
                if (data == null) continue;
                if (data is Renderer2DData data2D) Renderers2D.Add((data2D, LightScaleField(data2D)));
                foreach (var feature in data.rendererFeatures)
                {
                    if (!(feature is FullScreenPassRendererFeature pass) || pass.passMaterial == null || pass.passMaterial.shader == null) continue;
                    string shader = pass.passMaterial.shader.name;
                    var entry = new ScreenPass { Feature = pass, Material = pass.passMaterial, OriginallyActive = pass.isActive, Active = pass.isActive };
                    if (shader == "Shader Graphs/FS-Glitch") glitch = entry;
                    else if (shader == "Shader Graphs/FS-Distortion") distortion = entry;
                }
            }
            if (glitch == null || distortion == null)
                Debug.LogWarning(PowerSaverMod.Tag + $"Screen-effect passes found: glitch {glitch != null}, distortion {distortion != null}.");
            try { PatchFinalBlitFilter(); }
            catch (Exception error) { Debug.LogWarning(PowerSaverMod.Tag + "Sharp upscaling unavailable (it will look smooth): " + error.Message); }
            installed = true;
            ApplyPipeline();
            ApplyVolumes();
            ApplyScreenFxMode();
        }

        internal static string Describe()
        {
            if (!installed) return "Rendering settings unavailable.";
            float light = Renderers2D.Count > 0 ? LightScaleField(Renderers2D[0].data) : -1f;
            return $"Render scale {asset.renderScale:0.###} ({RowsText()}{asset.upscalingFilter}), HDR {asset.supportsHDR}, 2D light scale {light:0.##}, " +
                   $"glitch pass {Status(glitch)}, distortion pass {Status(distortion)}.";
        }

        private static string Status(ScreenPass pass) =>
            pass == null ? "missing" : !pass.OriginallyActive ? "off by launch option" : pass.Active ? "on" : "idle";

        internal static void OnSceneLoaded()
        {
            if (!installed) return;
            ApplyVolumes();
        }

        private static void ApplyPipeline()
        {
            if (!installed) return;
            float scale = test?.Scale ?? ScaleValues[Pick(ScaleKey, DefaultScale, ScaleValues.Length)];
            bool sharp = Pick(FilterKey, 0, FilterChoices.Length) == 0;
            appliedHeight = Screen.height;
            if (scale < 0.999f && sharp) scale = SnapToArtPixels(scale, appliedHeight);
            if (scale >= 0.999f)
            {
                asset.renderScale = originalScale;
                asset.upscalingFilter = originalFilter;
                sharpUpscale = false;
                renderRows = 0;
            }
            else
            {
                asset.renderScale = scale;
                asset.upscalingFilter = sharp ? UpscalingFilterSelection.Point : UpscalingFilterSelection.Linear;
                sharpUpscale = sharp;
                renderRows = (int)(appliedHeight * scale);
            }
            SetUpscaleFix(asset.renderScale < 0.999f);
            asset.supportsHDR = options.GetBool(HdrKey, true) ? false : originalHdr;

            float light = LightValues[test?.Light ?? Advanced(LightKey, LightValues.Length)];
            foreach (var (data, original) in Renderers2D)
                if (data) LightScaleField(data) = light > 0f ? Mathf.Min(light, original) : original;
        }

        /// <summary>Called every Update. Re-snaps the render scale when the window height changes.</summary>
        internal static void Tick()
        {
            if (installed && Screen.height != appliedHeight) ApplyPipeline();
        }

        private static float SnapToArtPixels(float scale, int screenHeight)
        {
            if (screenHeight <= 0) return scale;
            int multiple = Mathf.Max(1, Mathf.RoundToInt(screenHeight * scale / ArtPixelsTall));
            float rows = multiple * ArtPixelsTall;
            if (rows >= screenHeight - 0.5f) return 1f;
            return (rows + 0.25f) / screenHeight; // URP truncates width/height, so aim a hair above the row count
        }

        private static string RowsText() => renderRows > 0 ? $"{renderRows}p, " : "";

        internal static Renderer2DData Renderer2D => Renderers2D.Count > 0 ? Renderers2D[0].data : null;

        private static void ApplyVolumes()
        {
            if (!installed) return;
            int bloomMode = test?.Bloom ?? Advanced(BloomKey, BloomChoices.Length);
            bool dropExtras = AdvancedToggle(GrainKey);
            // Release builds leave the volumes alone unless the power test is running.
            if (bloomMode == 0 && !dropExtras && Blooms.Count == 0 && Extras.Count == 0) return;
            foreach (var profile in Resources.FindObjectsOfTypeAll<VolumeProfile>())
            {
                if (profile == null) continue;
                foreach (var component in profile.components)
                {
                    if (component == null) continue;
                    if (component is Bloom bloom)
                    {
                        if (!Blooms.TryGetValue(bloom, out var saved))
                            Blooms[bloom] = saved = (bloom.active, bloom.downscale.overrideState, bloom.downscale.value);
                        bloom.active = bloomMode != 2 && saved.active;
                        bool quarter = bloomMode == 1;
                        bloom.downscale.overrideState = quarter || saved.overridden;
                        bloom.downscale.value = quarter ? BloomDownscaleMode.Quarter : saved.mode;
                    }
                    else if (component is FilmGrain || component is ChromaticAberration)
                    {
                        if (!Extras.TryGetValue(component, out bool active)) Extras[component] = active = component.active;
                        component.active = active && !dropExtras;
                    }
                }
            }
        }

        private static void ApplyScreenFxMode()
        {
            if (!installed) return;
            int mode = screenFxMode = Pick(ScreenFxKey, 0, ScreenFxChoices.Length);
            if (mode == 1) { SetPass(glitch, true); SetPass(distortion, true); }
            else if (mode == 2) { SetPass(glitch, false); SetPass(distortion, false); }
            else GateScreenEffects();
        }

        /// <summary>Called every LateUpdate. Enables each full-screen pass only while its effect is visible.</summary>
        internal static void GateScreenEffects()
        {
            if (!installed || screenFxMode != 0) return;
            if (glitch != null && glitch.Material)
            {
                var m = glitch.Material;
                SetPass(glitch, m.GetFloat(GlitchIntensity) != 0f || m.GetFloat(ColorIntensity) != 0f ||
                                Mathf.Abs(m.GetFloat(ColorTint) - 1f) > 1e-4f);
            }
            if (distortion != null && distortion.Material)
                SetPass(distortion, distortion.Material.GetFloat(DistortionIntensity) != 0f);
        }

        private static void SetPass(ScreenPass pass, bool active)
        {
            if (pass == null || !pass.Feature) return;
            // -disable_screen_effects turned it off before we loaded; keep it off.
            active &= pass.OriginallyActive;
            if (pass.Active == active) return;
            pass.Active = active;
            pass.Feature.SetActive(active);
        }

        // ---- Render scale fix -----------------------------------------------------------------
        // Renderer2D only runs its final (upscaling) blit when some pass is queued after post-processing.
        // Otherwise post-processing writes straight to the screen at the scaled size, which leaves the
        // picture in the bottom-left corner. The game's glitch/distortion passes normally sit there; when
        // they are idle (or turned off) this empty pass takes their place so the final blit still runs.

        private sealed class KeepFinalBlitPass : ScriptableRenderPass
        {
            internal KeepFinalBlitPass() { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing; }
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData) { }
        }

        private static readonly KeepFinalBlitPass FinalBlitPass = new KeepFinalBlitPass();
        private static bool upscaleFix;

        private static void SetUpscaleFix(bool on)
        {
            if (on == upscaleFix) return;
            upscaleFix = on;
            if (on) RenderPipelineManager.beginCameraRendering += QueueFinalBlit;
            else RenderPipelineManager.beginCameraRendering -= QueueFinalBlit;
        }

        private static void QueueFinalBlit(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || camera.targetTexture != null) return;
            if (!camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) || data.renderType != CameraRenderType.Base) return;
            data.scriptableRenderer?.EnqueuePass(FinalBlitPass);
        }

        // ---- Sharp upscaling ------------------------------------------------------------------
        // The final blit picks its sampler from the source texture's filter mode, and Renderer2D always
        // allocates the camera colour texture as bilinear, so the "Point" upscaling filter is ignored and
        // the picture comes out soft. While nearest-neighbour upscaling is on, report Point to that pass.

        internal static FilterMode FinalBlitFilter(Texture texture) => sharpUpscale ? FilterMode.Point : texture.filterMode;

        private static readonly MethodInfo FilterModeGetter = AccessTools.PropertyGetter(typeof(Texture), nameof(Texture.filterMode));

        private static void PatchFinalBlitFilter()
        {
            var pass = AccessTools.TypeByName("UnityEngine.Rendering.Universal.Internal.FinalBlitPass")
                       ?? throw new InvalidOperationException("FinalBlitPass not found.");
            var transpiler = new HarmonyMethod(typeof(Rendering), nameof(FilterTranspiler));
            int patched = 0;
            foreach (var type in WithNested(pass))
            foreach (var method in AccessTools.GetDeclaredMethods(type))
            {
                if (method.IsAbstract || method.ContainsGenericParameters || method.GetMethodBody() == null) continue;
                if (!PatchProcessor.ReadMethodBody(method).Any(op => Equals(op.Value, FilterModeGetter))) continue;
                PowerSaverMod.Harmony.Patch(method, transpiler: transpiler);
                patched++;
            }
            if (patched == 0) throw new InvalidOperationException("no filter-mode check found in FinalBlitPass.");
            Debug.Log(PowerSaverMod.Tag + $"Sharp upscaling: patched {patched} final-blit method(s).");
        }

        private static IEnumerable<Type> WithNested(Type type)
        {
            yield return type;
            foreach (var nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
            foreach (var inner in WithNested(nested))
                yield return inner;
        }

        private static IEnumerable<CodeInstruction> FilterTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var helper = AccessTools.Method(typeof(Rendering), nameof(FinalBlitFilter));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(FilterModeGetter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = helper;
                }
                yield return instruction;
            }
        }

        internal static void Restore()
        {
            if (!installed) return;
            installed = false;
            sharpUpscale = false;
            SetUpscaleFix(false);
            asset.renderScale = originalScale;
            asset.upscalingFilter = originalFilter;
            asset.supportsHDR = originalHdr;
            foreach (var (data, original) in Renderers2D)
                if (data) LightScaleField(data) = original;
            foreach (var pair in Blooms)
            {
                if (!pair.Key) continue;
                pair.Key.active = pair.Value.active;
                pair.Key.downscale.overrideState = pair.Value.overridden;
                pair.Key.downscale.value = pair.Value.mode;
            }
            foreach (var pair in Extras)
                if (pair.Key) pair.Key.active = pair.Value;
            foreach (var pass in new[] { glitch, distortion })
                if (pass != null && pass.Feature) pass.Feature.SetActive(pass.OriginallyActive);
            Renderers2D.Clear();
            Blooms.Clear();
            Extras.Clear();
        }

#if POWERSAVER_DIAGNOSTICS
        internal static string Summary()
        {
            if (!installed) return "render: n/a";
            float light = Renderers2D.Count > 0 ? LightScaleField(Renderers2D[0].data) : -1f;
            return $"scale {asset.renderScale:0.###} {RowsText()}{asset.upscalingFilter} | HDR {(asset.supportsHDR ? "on" : "off")} | light {light:0.##} | " +
                   $"glitch {Status(glitch)} | distortion {Status(distortion)} | {FadedUi.Describe()}";
        }
#endif

        // Hidden options keep the game's value in release builds, even if an older version saved another one.
#if POWERSAVER_DIAGNOSTICS
        private static int Advanced(string key, int length) => Pick(key, 0, length);
        private static bool AdvancedToggle(string key) => options.GetBool(key, false);
#else
        private static int Advanced(string key, int length) => 0;
        private static bool AdvancedToggle(string key) => false;
#endif

        private static int Pick(string key, int fallback, int length)
        {
            int value = options.GetInt(key, fallback);
            return value < 0 || value >= length ? fallback : value;
        }
    }
}
