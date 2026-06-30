//using System.Collections.Generic;
//using System.Linq;
//using HarmonyLib;
//using MiliraExpandedXY.Weapons;
//using RimWorld;
//using Verse;
//
//namespace MiliraExpandedXY;
//
//public static class MEXY_StatFilterLib
//{
//    public static readonly HashSet<string> FilteredStats_MultiMode = new()
//    {
//        "AccuracyLong",
//        "AccuracyMedium",
//        "AccuracyShort",
//        "AccuracyTouch",
//        "RangedWeapon_Cooldown"
//    };
//    public static bool IsMultiModeWeapon(Thing thing)
//    {
//        if (thing is MEXY_MultiModeWeapon)
//            return true;
//
//        return false;
//    }
//    public static bool IsMultiModeWeapon(ThingDef thingDef)
//    {
//        if (thingDef is MEXY_MultiModeWeaponDef)
//            return true;
//
//        return false;
//    }
//}
//
//
//[HarmonyPatch(typeof(StatsReportUtility), "StatsToDraw", typeof(Thing))]
//public static class MEXY_Patch_StatFilter
//{
//
//    [HarmonyPostfix]
//    public static void Postfix(ref IEnumerable<StatDrawEntry> __result, Thing thing)
//    {
//        if (!MEXY_StatFilterLib.IsMultiModeWeapon(thing))
//            return;
//
//        __result = __result.Where(entry => 
//            entry.stat == null || 
//            !MEXY_StatFilterLib.FilteredStats_MultiMode.Contains(entry.stat.defName)
//        );
//    }
//}
//
//
//[HarmonyPatch(typeof(StatsReportUtility), "StatsToDraw", typeof(Def), typeof(ThingDef))]
//public static class MEXY_Patch_StatFilter_ThingDef
//{
//    [HarmonyPostfix]
//    public static void Postfix(ref IEnumerable<StatDrawEntry> __result, Def def, ThingDef stuff)
//    {
//        if (def is not ThingDef thingDef || !MEXY_StatFilterLib.IsMultiModeWeapon(thingDef))
//            return;
//
//        __result = __result.Where(entry =>
//            entry.stat == null ||
//            !MEXY_StatFilterLib.FilteredStats_MultiMode.Contains(entry.stat.defName)
//        );
//    }
//}