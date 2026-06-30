using HarmonyLib;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Harmony;

[HarmonyPatch(typeof(Storyteller), nameof(Storyteller.TryFire))]
public static class Patch_Storyteller_VoidConcentration
{
    private static void Postfix(FiringIncident fi, bool queued, bool __result)
    {
        if (!__result
            || !ModsConfig.AnomalyActive
            || queued
            || fi?.def == null
            || fi.source == null
            || fi.sourceQuestPart != null
            || !fi.def.IsAnomalyIncident)
        {
            return;
        }

        ScenPart_VoidConcentrationThreat.NotifyNaturalAnomalyIncidentFiredForScenario();
    }
}
