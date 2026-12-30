using System;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace PowerSaver
{
    internal static class MenuText
    {
        private const string Prefix = "inuok.powersaver.";

        internal static LocalizedString Label(string key) => new LocalizedString(Prefix + key);

        internal static LocalizedString[] Choices(params string[] keys) => Array.ConvertAll(keys, Label);

        internal static void Install()
        {
            var harmony = PowerSaverMod.Harmony;
            harmony.Patch(AccessTools.Method(typeof(UI_ModOptionRow), nameof(UI_ModOptionRow.Bind)),
                postfix: new HarmonyMethod(typeof(MenuText), nameof(FitRow)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(UI_ModOptionsSection), "BuildDetails"),
                postfix: new HarmonyMethod(typeof(MenuText), nameof(FitTitle)));
            harmony.Patch(AccessTools.Method(typeof(UI_ModOptionsSection), nameof(UI_ModOptionsSection.Refresh)),
                postfix: new HarmonyMethod(typeof(MenuText), nameof(FitEntry)));
        }

        private static void FitRow(UI_ModOptionRow __instance, ModOptionDefinition definition)
        {
            if (definition.Options.ModId != PowerSaverMod.Options.ModId) return;
            Fit(__instance.label);
            Fit(__instance.valueText);
        }

        private static void FitTitle(UI_ModOptionsSection __instance, ModOptionsPage page)
        {
            if (page.ModId == PowerSaverMod.Options.ModId) Fit(__instance.detailTitle);
        }

        private static void FitEntry(UI_ModOptionsSection __instance)
        {
            var entry = __instance.gameplayScroll?.content?.Find("Mod_" + PowerSaverMod.Options.ModId);
            if (entry && entry.TryGetComponent(out UI_HorayButton button)) Fit(button.text);
        }

        private static void Fit(TMP_Text text)
        {
            if (!text) return;
            float size = text.enableAutoSizing ? text.fontSizeMax : text.fontSize;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.fontSizeMax = size;
            text.fontSizeMin = Mathf.Max(1f, size * 0.7f);
            text.enableAutoSizing = true;
        }
    }
}
