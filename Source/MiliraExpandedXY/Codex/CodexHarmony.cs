using HarmonyLib;
using MiliraExpandedXY;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Harmony;

[HarmonyPatch(typeof(PlaySettings), "DoPlaySettingsGlobalControls")]
public static class Patch_PlaySettings_LocalCodexButton
{
    static void Postfix(WidgetRow row, bool worldView)
    {
        if (row.ButtonText("MEXY_Codex_OpenButton".Translate()))
        {
            Find.WindowStack.Add(new Dialog_CodexBrowser());
        }
    }
}
