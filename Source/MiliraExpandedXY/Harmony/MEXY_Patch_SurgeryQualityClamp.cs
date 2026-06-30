using HarmonyLib;
using MiliraExpandedXY;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Harmony;

[HarmonyPatch(typeof(SurgeryOutcomeComp_ClampToRange), nameof(SurgeryOutcomeComp_ClampToRange.AffectQuality))]
public static class MEXY_Patch_SurgeryQualityClamp
{
    [HarmonyPrefix]
    public static bool Prefix(
        SurgeryOutcomeComp_ClampToRange __instance,
        Pawn patient,
        ref float quality
    )
    {
        Building_Bed bed = patient?.CurrentBed();
        CompRefuelable refuelable = bed?.GetComp<CompRefuelable>();
        if (bed?.def == Defof_MEXY.MiliraExpandedXY_SmartHospitalBed && refuelable?.Fuel >= 1f)
        {
            // Fueled smart hospital bed removes quality ceiling while preserving minimum floor.
            quality = Mathf.Max(__instance.range.min, quality);
            return false;
        }

        return true;
    }
}

[HarmonyPatch(typeof(Bill_Medical), nameof(Bill_Medical.Notify_IterationCompleted))]
public static class MEXY_Patch_SurgeryQualityClamp_ConsumeFuel
{
    [HarmonyPrefix]
    public static void Prefix(Bill_Medical __instance, ref CompRefuelable __state)
    {
        if (__instance?.recipe?.Worker is Recipe_Surgery)
        {
            Building_Bed bed = __instance.GiverPawn?.CurrentBed();
            CompRefuelable refuelable = bed?.GetComp<CompRefuelable>();
            if (bed?.def == Defof_MEXY.MiliraExpandedXY_SmartHospitalBed && refuelable?.Fuel >= 1f)
            {
                __state = refuelable;
            }
        }
    }

    [HarmonyPostfix]
    public static void Postfix(CompRefuelable __state)
    {
        if (__state?.Fuel >= 1f)
        {
            __state.ConsumeFuel(1f);
        }
    }
}
