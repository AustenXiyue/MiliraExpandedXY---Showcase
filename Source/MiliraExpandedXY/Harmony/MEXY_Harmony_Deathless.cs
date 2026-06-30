//using System;
//using System.Collections.Generic;
//using System.Reflection;
//using HarmonyLib;
//using RimWorld;
//using Verse;
//
//namespace MiliraExpandedXY;
//
//[StaticConstructorOnStartup]
//public class MEXY_Harmony_Deathless
//{
//    static MEXY_Harmony_Deathless()
//    {
//        MiliraExpandedXY.harmony.Patch(
//            AccessTools.Method(typeof(Pawn), "Kill"),
//            prefix: new HarmonyMethod(typeof(MEXY_Harmony_Deathless), nameof(Prefix_Kill))
//        );
//
//        // 同时拦截ForceDeathrestOrComa方法
//        MiliraExpandedXY.harmony.Patch(
//            AccessTools.Method(typeof(Pawn_HealthTracker), "ForceDeathrestOrComa"),
//            prefix: new HarmonyMethod(
//                typeof(MEXY_Harmony_Deathless),
//                nameof(Prefix_ForceDeathrestOrComa)
//            )
//        );
//    }
//
//    private static bool Prefix_Kill(Pawn __instance, DamageInfo? dinfo, Hediff exactCulprit = null)
//    {
//        if (__instance == null || __instance.Dead)
//            return true;
//
//        // 首先检查是否已经有DeathDenial，如果有则直接阻止死亡
//        if (__instance.health?.hediffSet.HasHediff(Defof_MEXY.MiliraExpandedXY_DeathDenial) == true)
//        {
//            return false; // 阻止死亡
//        }
//
//        // 检查是否有preventDeath标记的SharedChargeGizmoComp且充能足够
//        bool hasPreventDeathCharges = CheckAndConsumePreventDeathCharges(__instance);
//
//        // 如果有旧的防死亡Hediff，也要处理
//        bool hasPreventDeath =
//            __instance.health?.hediffSet.HasHediff(Defof_MEXY.MiliraExpandedXY_DeathDenial) == true;
//
//        if (!hasPreventDeathCharges && !hasPreventDeath)
//            return true;
//
//        // 添加DeathDenial标记（如果还没有的话）
//        Hediff hediff = __instance.health.hediffSet.GetFirstHediffOfDef(
//            Defof_MEXY.MiliraExpandedXY_DeathDenial
//        );
//
//        if (hediff == null)
//        {
//            BodyPartRecord part = __instance.RaceProps.body.AllParts[0];
//            if (part != null)
//            {
//                __instance.health.AddHediff(Defof_MEXY.MiliraExpandedXY_DeathDenial, part);
//            }
//        }
//
//        // 阻止死亡，返回false
//        return false;
//    }
//
//
//
//    /// <summary>
//    /// 检查并消耗防死亡充能
//    /// </summary>
//    /// <param name="pawn">要检查的pawn</param>
//    /// <returns>是否成功消耗了防死亡充能</returns>
//    private static bool CheckAndConsumePreventDeathCharges(Pawn pawn)
//    {
//        if (pawn.apparel == null)
//            return false;
//
//        foreach (var apparel in pawn.apparel.WornApparel)
//        {
//            var comp = apparel.GetComp<MEXY_SharedChargeGizmoComp>();
//            if (
//                comp != null
//                && comp.PropsTyped.effectTag == "preventDeath"
//                && comp.GetRemainingCharges() >= 10
//            )
//            {
//                // 先添加DeathDenial标记
//                Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(
//                    Defof_MEXY.MiliraExpandedXY_DeathDenial
//                );
//
//                if (hediff == null)
//                {
//                    BodyPartRecord part = pawn.RaceProps.body.AllParts[0];
//                    if (part != null)
//                    {
//                        Hediff hediffAdded = pawn.health.AddHediff(Defof_MEXY.MiliraExpandedXY_DeathDenial, part);
//                        if (hediffAdded is Hediff_DamageAbsorber damageAbsorber)
//                        {
//                            damageAbsorber.invincible = true;
//                        }
//                    }
//                }
//
//                // 然后消耗充能
//                comp.TryConsumeCharges(10);
//
//                return true;
//            }
//        }
//
//        return false;
//    }
//
//    private static bool Prefix_ForceDeathrestOrComa(
//        Pawn_HealthTracker __instance,
//        DamageInfo? dinfo,
//        Hediff hediff
//    )
//    {
//        // 通过反射获取pawn实例
//        Pawn pawn = (Pawn)
//            AccessTools.Field(typeof(Pawn_HealthTracker), "pawn").GetValue(__instance);
//
//        if (pawn == null || pawn.Dead)
//            return true; // 允许执行原方法
//
//        // 首先检查是否已经有DeathDenial，如果有则直接阻止死眠/昏迷
//        if (pawn.health?.hediffSet.HasHediff(Defof_MEXY.MiliraExpandedXY_DeathDenial) == true)
//        {
//            return false; // 阻止进入死眠/昏迷状态
//        }
//
//        // 检查是否有preventDeath标记的SharedChargeGizmoComp且充能足够
//        bool hasPreventDeathCharges = CheckAndConsumePreventDeathCharges(pawn);
//
//        // 检查是否有防死亡效果
//        bool hasPreventDeath =
//            pawn.health?.hediffSet.HasHediff(Defof_MEXY.MiliraExpandedXY_DeathDenial) == true;
//
//        if (!hasPreventDeathCharges && !hasPreventDeath)
//            return true; // 允许执行原方法
//
//        // 添加第二个防死亡标记（如果还没有的话）
//        Hediff secondHediff = pawn.health.hediffSet.GetFirstHediffOfDef(
//            Defof_MEXY.MiliraExpandedXY_DeathDenial
//        );
//
//        if (secondHediff == null)
//        {
//            BodyPartRecord part = pawn.RaceProps.body.AllParts[0];
//            if (part != null)
//            {
//                pawn.health.AddHediff(Defof_MEXY.MiliraExpandedXY_DeathDenial, part);
//            }
//        }
//
//        // 阻止进入死眠/昏迷状态，返回false
//        return false;
//    }
//}
//