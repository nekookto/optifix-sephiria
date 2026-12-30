using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PowerSaver
{
    /// <summary>
    /// Unity keeps drawing UI that a CanvasGroup has faded to alpha 0: every quad is still blended
    /// over the full-resolution screen, it just adds nothing. The game hides several full-screen
    /// panels this way. While a group sits at alpha 0 this culls its graphics, and un-culls them the
    /// moment it starts fading back in. Graphics that would still block clicks are left alone, so
    /// input behaves exactly as before.
    /// </summary>
    internal static class FadedUi
    {
        private const string Key = "ui_cull_faded";
        private const float Invisible = 0.004f;
        private const float RescanSeconds = 1f;

        private static ModOptions options;
        private static bool wanted;
        private static bool hooked;
        private static float nextScan;
        private static CanvasGroup[] groups = new CanvasGroup[0];
        private static readonly Dictionary<CanvasGroup, Hidden> HiddenGroups = new Dictionary<CanvasGroup, Hidden>();
        private static readonly List<CanvasGroup> Scratch = new List<CanvasGroup>();
        private static readonly List<Graphic> GraphicScratch = new List<Graphic>();
        private static AccessTools.FieldRef<RectMask2D, bool> forceClip;

        internal static bool? TestOverride;

        private sealed class Hidden
        {
            internal readonly List<CanvasRenderer> Targets = new List<CanvasRenderer>();
            internal readonly HashSet<CanvasRenderer> CulledByUs = new HashSet<CanvasRenderer>();
            internal float NextRefresh;
        }

        internal static int HiddenGroupCount => HiddenGroups.Count;
        internal static int CulledCount { get { int n = 0; foreach (var h in HiddenGroups.Values) n += h.CulledByUs.Count; return n; } }

        internal static void RegisterOptions(ModOptions settings)
        {
            options = settings;
            settings.AddToggle(Key, false, "Skip drawing UI that is faded out (invisible)", _ => Refresh());
        }

        internal static void Install()
        {
            try { forceClip = AccessTools.FieldRefAccess<RectMask2D, bool>("m_ForceClip"); }
            catch { forceClip = null; }
            Refresh();
        }

        internal static void Refresh()
        {
            if (options == null) return;
            wanted = TestOverride ?? options.GetBool(Key, false);
            if (wanted && !hooked)
            {
                // Runs right before the UI is batched, after every Update/LateUpdate tween has set this frame's alpha.
                Canvas.willRenderCanvases += BeforeCanvases;
                hooked = true;
                nextScan = 0f;
            }
            else if (!wanted && hooked)
            {
                Canvas.willRenderCanvases -= BeforeCanvases;
                hooked = false;
                ReleaseAll();
            }
        }

        internal static void Shutdown()
        {
            TestOverride = false;
            Refresh();
            TestOverride = null;
        }

        internal static string Describe() =>
            wanted ? $"faded UI culled {CulledCount} in {HiddenGroupCount} groups" : "faded UI culling off";

        private static void BeforeCanvases()
        {
            try { Step(); }
            catch (Exception error)
            {
                Debug.LogWarning(PowerSaverMod.Tag + "Faded UI culling stopped: " + error);
                Canvas.willRenderCanvases -= BeforeCanvases;
                hooked = false;
                ReleaseAll();
            }
        }

        private static void Step()
        {
            float now = Time.realtimeSinceStartup;
            if (now >= nextScan)
            {
                groups = Object.FindObjectsByType<CanvasGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                nextScan = now + RescanSeconds;
                // Forget groups that were destroyed or deactivated (their graphics are gone or no longer drawn).
                Scratch.Clear();
                foreach (var group in HiddenGroups.Keys)
                    if (!group || !group.isActiveAndEnabled) Scratch.Add(group);
                foreach (var group in Scratch) Release(group);
            }

            foreach (var group in groups)
            {
                if (!group) continue;
                bool faded = group.isActiveAndEnabled && group.alpha < Invisible;
                HiddenGroups.TryGetValue(group, out var hidden);
                if (!faded)
                {
                    if (hidden != null) Release(group);
                    continue;
                }
                if (hidden == null)
                {
                    hidden = new Hidden();
                    HiddenGroups[group] = hidden;
                }
                if (now >= hidden.NextRefresh)
                {
                    Collect(group, hidden);
                    hidden.NextRefresh = now + RescanSeconds;
                }
                // Masks may un-cull a graphic when their clip rect changes, so re-apply every frame (one bool read each).
                foreach (var target in hidden.Targets)
                {
                    if (!target || target.cull) continue;
                    target.cull = true;
                    hidden.CulledByUs.Add(target);
                }
            }
        }

        private static void Collect(CanvasGroup group, Hidden hidden)
        {
            hidden.Targets.Clear();
            group.GetComponentsInChildren(false, GraphicScratch);
            foreach (var graphic in GraphicScratch)
            {
                if (!graphic.isActiveAndEnabled || graphic.GetComponent<Mask>() != null) continue;
                if (!IsHiddenBy(graphic.transform, group, graphic.raycastTarget)) continue;
                var renderer = graphic.canvasRenderer;
                if (renderer) hidden.Targets.Add(renderer);
            }
            GraphicScratch.Clear();
        }

        /// <summary>
        /// True when the faded group really hides this graphic (no nested group ignores its parents)
        /// and culling it can't change what receives clicks.
        /// </summary>
        private static bool IsHiddenBy(Transform node, CanvasGroup faded, bool raycastTarget)
        {
            bool blocksClicks = raycastTarget;
            for (var t = node; t != null; t = t.parent)
            {
                foreach (var group in t.GetComponents<CanvasGroup>())
                {
                    if (!group.enabled) continue;
                    if (!group.blocksRaycasts) blocksClicks = false;
                    if (group == faded) return !blocksClicks;
                    if (group.ignoreParentGroups) return false;
                }
            }
            return false;
        }

        private static void Release(CanvasGroup group)
        {
            if (!HiddenGroups.TryGetValue(group, out var hidden)) return;
            HiddenGroups.Remove(group);
            foreach (var renderer in hidden.CulledByUs)
                if (renderer) renderer.cull = false;
            // RectMask2D only re-culls its children when its clip rect changes; ask it to re-check
            // so anything scrolled out of view while hidden is clipped again.
            if (group && hidden.CulledByUs.Count > 0)
                foreach (var mask in group.GetComponentsInChildren<RectMask2D>(false))
                {
                    if (forceClip != null) forceClip(mask) = true;
                    else { mask.enabled = false; mask.enabled = true; }
                }
        }

        private static void ReleaseAll()
        {
            Scratch.Clear();
            Scratch.AddRange(HiddenGroups.Keys);
            foreach (var group in Scratch) Release(group);
            groups = new CanvasGroup[0];
        }
    }
}
