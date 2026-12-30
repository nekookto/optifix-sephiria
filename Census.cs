using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PowerSaver
{
    /// <summary>
    /// What the GPU is being asked to draw: cameras, 2D lights and how URP batches them, UI coverage,
    /// visible sprites, and active post-processing. Written to the log with the profiler report.
    /// </summary>
    internal static class Census
    {
        private static bool batchesBroken;
        private static MethodInfo calculateBatches;
        private static FieldInfo batchStats, batchStyles, statLights, statVolumetric, statShadows, statNormals, statStylesWithLights;
        private static readonly Vector3[] Corners = new Vector3[4];

        internal static string Render()
        {
            var text = new StringBuilder();
            text.Append("-- GPU work --\n");
            Try(text, "cameras", AppendCameras);
            Try(text, "2D lights", AppendLights);
            Try(text, "2D layer batches", AppendBatches);
            Try(text, "UI", AppendUi);
            Try(text, "sprites", AppendSprites);
            Try(text, "post-processing", AppendPost);
            return text.ToString();
        }

        private static void Try(StringBuilder text, string what, Action<StringBuilder> append)
        {
            try { append(text); }
            catch (Exception error) { text.Append(what).Append(": n/a (").Append((error.InnerException ?? error).Message).Append(")\n"); }
        }

        private static void AppendCameras(StringBuilder text)
        {
            var parts = Camera.allCameras.Select(c => c.targetTexture
                ? $"{c.name} -> texture {c.targetTexture.width}x{c.targetTexture.height}"
                : $"{c.name} {c.pixelWidth}x{c.pixelHeight}");
            text.Append("cameras: ").Append(string.Join(", ", parts)).Append('\n');
        }

        private static void AppendLights(StringBuilder text)
        {
            var lights = Object.FindObjectsByType<Light2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(l => l.isActiveAndEnabled).ToArray();
            var types = lights.GroupBy(l => l.lightType).Select(g => $"{g.Key} {g.Count()}");
            int volumetric = lights.Count(l => l.volumetricEnabled && l.volumeIntensity > 0f);
            int shadows = lights.Count(l => l.shadowsEnabled);
            int normals = lights.Count(l => l.normalMapQuality != Light2D.NormalMapQuality.Disabled);
            int styles = lights.Select(l => l.blendStyleIndex).Distinct().Count();
            text.Append($"2D lights {lights.Length} ({string.Join(", ", types)}) | volumetric {volumetric} | shadows {shadows} | " +
                        $"normal maps {normals} | blend styles {styles} | sorting layers {SortingLayer.layers.Length}\n");
        }

        private static void AppendBatches(StringBuilder text)
        {
            if (batchesBroken) return;
            var data = Rendering.Renderer2D;
            if (data == null) return;
            try
            {
                if (calculateBatches == null)
                {
                    calculateBatches = AccessTools.Method(AccessTools.TypeByName("UnityEngine.Rendering.Universal.LayerUtility"), "CalculateBatches");
                    var batch = AccessTools.TypeByName("UnityEngine.Rendering.Universal.LayerBatch");
                    batchStats = AccessTools.Field(batch, "lightStats");
                    batchStyles = AccessTools.Field(batch, "activeBlendStylesIndices");
                    var stats = batchStats.FieldType;
                    statLights = AccessTools.Field(stats, "totalLights");
                    statVolumetric = AccessTools.Field(stats, "totalVolumetricUsage");
                    statShadows = AccessTools.Field(stats, "totalShadows");
                    statNormals = AccessTools.Field(stats, "totalNormalMapUsage");
                    statStylesWithLights = AccessTools.Field(stats, "blendStylesWithLights");
                }
                // Recomputed by URP every frame from the last culling result, so calling it here changes nothing.
                var args = new object[] { data, 0 };
                var batches = (Array)calculateBatches.Invoke(null, args);
                int count = (int)args[1];
                int textures = 0, drawnTextures = 0, lit = 0;
                var parts = new List<string>();
                for (int i = 0; i < count; i++)
                {
                    object batch = batches.GetValue(i);
                    object stats = batchStats.GetValue(batch);
                    int lights = (int)statLights.GetValue(stats);
                    int styles = ((int[])batchStyles.GetValue(batch))?.Length ?? 0;
                    int withLights = CountBits((uint)statStylesWithLights.GetValue(stats));
                    int volumetric = (int)statVolumetric.GetValue(stats);
                    int shadows = (int)statShadows.GetValue(stats);
                    int normals = (int)statNormals.GetValue(stats);
                    textures += styles;
                    drawnTextures += withLights;
                    if (lights > 0) lit++;
                    string part = $"{lights}L/{styles}T";
                    if (volumetric > 0) part += $"/{volumetric}V";
                    if (shadows > 0) part += $"/{shadows}S";
                    if (normals > 0) part += $"/{normals}N";
                    parts.Add(part);
                }
                text.Append($"2D layer batches {count} ({lit} lit) -> {textures} light textures per frame ({drawnTextures} with local lights): ")
                    .Append(string.Join(" ", parts)).Append('\n');
            }
            catch
            {
                batchesBroken = true;
                throw;
            }
        }

        private static int CountBits(uint value)
        {
            int count = 0;
            for (; value != 0; value &= value - 1) count++;
            return count;
        }

        private static void AppendUi(StringBuilder text)
        {
            float screenW = Mathf.Max(1, Screen.width), screenH = Mathf.Max(1, Screen.height);
            int drawn = 0, transparent = 0, faded = 0, world = 0;
            float area = 0f, transparentArea = 0f, fadedArea = 0f, biggest = 0f;
            string biggestName = "";
            foreach (var graphic in Object.FindObjectsByType<Graphic>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!graphic.isActiveAndEnabled) continue;
                var renderer = graphic.canvasRenderer;
                var canvas = graphic.canvas;
                if (renderer == null || renderer.cull || canvas == null || !canvas.isActiveAndEnabled) continue;
                bool vertexClear = graphic.color.a < 0.004f;
                if (vertexClear && renderer.cullTransparentMesh) continue; // Unity already skips these

                float coverage;
                if (canvas.renderMode == RenderMode.WorldSpace) { world++; coverage = 0f; }
                else
                {
                    graphic.rectTransform.GetWorldCorners(Corners);
                    var cam = canvas.renderMode == RenderMode.ScreenSpaceCamera ? canvas.worldCamera : null;
                    Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, Corners[0]);
                    Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, Corners[2]);
                    float w = Mathf.Clamp(Mathf.Max(a.x, b.x), 0, screenW) - Mathf.Clamp(Mathf.Min(a.x, b.x), 0, screenW);
                    float h = Mathf.Clamp(Mathf.Max(a.y, b.y), 0, screenH) - Mathf.Clamp(Mathf.Min(a.y, b.y), 0, screenH);
                    coverage = Mathf.Max(0f, w) * Mathf.Max(0f, h) / (screenW * screenH);
                }

                drawn++;
                area += coverage;
                if (vertexClear) { transparent++; transparentArea += coverage; }
                else if (renderer.GetInheritedAlpha() < 0.004f) { faded++; fadedArea += coverage; }
                else if (coverage > biggest) { biggest = coverage; biggestName = graphic.name; }
            }
            var fadedGroups = Object.FindObjectsByType<CanvasGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(g => g.isActiveAndEnabled && g.alpha < 0.004f)
                .Select(g => $"{g.name}{(g.blocksRaycasts ? " (blocks clicks)" : "")}");
            text.Append($"UI graphics drawn {drawn} covering {area:0.00} screens | invisible (alpha 0) {transparent} covering {transparentArea:0.00} | " +
                        $"in a faded-out group {faded} covering {fadedArea:0.00} | world-space {world} | largest visible \"{biggestName}\" {biggest:0.00}\n");
            text.Append("faded-out groups: ").Append(string.Join(", ", fadedGroups)).Append('\n');
        }

        private static void AppendSprites(StringBuilder text)
        {
            var visible = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(s => s.enabled && s.isVisible && s.sprite != null).ToArray();
            var shaders = visible.GroupBy(s => s.sharedMaterial && s.sharedMaterial.shader ? s.sharedMaterial.shader.name : "none")
                .OrderByDescending(g => g.Count()).Take(6).Select(g => $"{g.Key} {g.Count()}");
            int textures = visible.Select(s => s.sprite.texture).Distinct().Count();
            text.Append($"visible sprites {visible.Length} using {textures} textures | shaders: ").Append(string.Join(", ", shaders)).Append('\n');
            var particles = Object.FindObjectsByType<ParticleSystemRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Count(p => p.enabled && p.isVisible);
            text.Append($"visible particle systems {particles}\n");
        }

        private static void AppendPost(StringBuilder text)
        {
            var volumes = Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(v => v.isActiveAndEnabled && v.weight > 0f && v.sharedProfile != null).ToArray();
            var effects = volumes.SelectMany(v => v.sharedProfile.components)
                .Where(c => c != null && c.active)
                .GroupBy(c => c.GetType().Name)
                .Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key);
            text.Append($"post-processing volumes {volumes.Length}: ").Append(string.Join(", ", effects)).Append('\n');
        }
    }
}
