using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MiliraExpandedXY;
using MiliraExpandedXY.Abilities;
using MiliraExpandedXY.Apparels;
using MiliraExpandedXY.Hediffs;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Decision.Tactics;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Harmony;

[HarmonyPatch(typeof(Pawn_EquipmentTracker))]
[HarmonyPatch("EquipmentTrackerTick")]
//public static class MEXY_Harmony_CompTick
//{
//    [HarmonyPostfix]
//    public static void Postfix(Pawn_EquipmentTracker __instance)
//    {
//        Pawn ___pawn = __instance.pawn;
//        ThingWithComps primary = ___pawn.equipment.Primary;
//        if (primary == null || primary.AllComps.NullOrEmpty())
//        {
//            return;
//        }
//        //foreach (ThingComp allComp in primary.AllComps)
//        //{
//        //    if (allComp is MEXY_Base_Gun_refill compWeaponAA)
//        //    {
//        //        compWeaponAA.CompTick();
//        //    }
//        //}
//    }
//}

//[HarmonyPatch(typeof(Tool), "AdjustedCooldown", new Type[] { typeof(Thing) })]
//public static class MEXY_Adjust_Tool_Cooldown
//{
//    public static void Postfix(Thing ownerEquipment, ref float __result)
//    {
//        if (ownerEquipment?.ParentHolder is Pawn_EquipmentTracker eq)
//        {
//            __result *= eq.pawn.GetStatValue(Defof_MEXY.MEXY_MeleeAttackCooldown);
//        }
//    }
//}

[HarmonyPatch(typeof(Pawn), "Kill")]
public static class Pawn_Kill_Patch
{
    private static void Postfix(Pawn __instance, DamageInfo? dinfo, Hediff exactCulprit = null)
    {
        if (!dinfo.HasValue || dinfo.Value.Instigator is not Pawn killer)
            return;
        int bodySizeCeil = (int)Math.Ceiling(__instance.BodySize);
        killer
            .health?.hediffSet?.GetFirstHediff<DynamicStat_HediffWithComps>()
            ?.NotifyPawnSlained(bodySizeCeil);
    }
}

[HarmonyPatch(typeof(MassUtility), nameof(MassUtility.Capacity))]
public static class Patch_MassUtility_Capacity
{
    const int CacheIntervalTicks = 120;

    class CacheEntry
    {
        public int tick = -CacheIntervalTicks;
        public bool dirty = true;
        public float adder;
        public float multiplier = 1f;
    }

    static readonly Dictionary<Pawn, CacheEntry> Cache = new Dictionary<Pawn, CacheEntry>();

    public static void NotifyPawnCapacityStatsDirty(Pawn pawn)
    {
        if (pawn != null && Cache.TryGetValue(pawn, out CacheEntry entry))
        {
            entry.dirty = true;
        }
    }

    public static void Postfix(Pawn p, ref float __result)
    {
        if (__result <= 0f || p == null)
            return;

        int ticksGame = Current.Game?.tickManager?.TicksGame ?? 0;
        if (!Cache.TryGetValue(p, out CacheEntry entry))
        {
            entry = new CacheEntry();
            Cache[p] = entry;
        }

        if (entry.dirty || ticksGame - entry.tick >= CacheIntervalTicks)
        {
            entry.adder = Defof_MEXY.MEXY_MassCarryingIncrease != null
                ? p.GetStatValue(Defof_MEXY.MEXY_MassCarryingIncrease, applyPostProcess: true)
                : 0f;
            entry.multiplier = Defof_MEXY.MEXY_MassCarryingMultiplier != null
                ? p.GetStatValue(Defof_MEXY.MEXY_MassCarryingMultiplier, applyPostProcess: true)
                : 1f;
            entry.tick = ticksGame;
            entry.dirty = false;
        }

        __result = (__result + entry.adder) * entry.multiplier;
    }
}

[HarmonyPatch(typeof(Command), "GizmoOnGUIInt")]
static class Patch_Command_DrawBladeTicks
{
    static void Postfix(Rect butRect, GizmoRenderParms parms, Command __instance)
    {
        if (__instance is not Command_Ability ca)
            return;

        var bladeComp = ca
            .Ability.EffectComps.OfType<BladeLuxAdv_CompAbilityEffect>()
            .FirstOrDefault();
        if (bladeComp == null)
            return;

        float seconds = (ca.Ability.def.cooldownTicksRange.max - bladeComp.ticks) / 60f;
        string text = $"{seconds:F1}s";

        Rect labelRect = new Rect(butRect.x + 2f, butRect.y + 2f, 50f, Text.LineHeight);
        TextAnchor prevAnchor = Text.Anchor;
        GameFont prevFont = Text.Font;
        Text.Anchor = TextAnchor.UpperLeft;
        Text.Font = GameFont.Tiny;
        Widgets.Label(labelRect, text);
        Text.Anchor = prevAnchor;
        Text.Font = prevFont;
    }
}

[HarmonyPatch(typeof(Hediff), nameof(Hediff.CapMods), MethodType.Getter)]
static class Patch_Hediff_CapMods
{
    static readonly Dictionary<Hediff, (int bucket, List<PawnCapacityModifier> scaled)> Cache =
        new Dictionary<Hediff, (int, List<PawnCapacityModifier>)>();

    static void Postfix(Hediff __instance, ref List<PawnCapacityModifier> __result)
    {
        if (
            __instance.pawn.Dead
            || __instance is not HediffCapcityScaledSeverity
            || __result == null
        )
            return;

        int bucket = Find.TickManager.TicksGame / 30;

        if (Cache.TryGetValue(__instance, out var entry) && entry.bucket == bucket)
        {
            __result = entry.scaled;
        }
        else
        {
            var original = __result;

            float sev = __instance.Severity / __instance.def.maxSeverity;

            var scaled = new List<PawnCapacityModifier>(original.Count);
            foreach (var mod in original)
            {
                var copy = mod.DeepClone();
                copy.offset *= sev;
                scaled.Add(copy);
            }
            Cache[__instance] = (bucket, scaled);
            __result = scaled;
        }
    }
}

public static class CapacityModifierExtensions
{
    public static PawnCapacityModifier DeepClone(this PawnCapacityModifier src)
    {
        return new PawnCapacityModifier
        {
            capacity = src.capacity,
            offset = src.offset,
            setMax = src.setMax,
            postFactor = src.postFactor,
            statFactorMod = src.statFactorMod,
            setMaxCurveOverride = src.setMaxCurveOverride,
            setMaxCurveEvaluateStat = src.setMaxCurveEvaluateStat,
        };
    }
}

[HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAiming))]
[StaticConstructorOnStartup]
static class Patch_RiftEdge_DrawEquipmentAiming
{
    const string RiftEdgeDefName = "MEXY_RiftEdge";
    const string FoldedSpaceAcceleratorDefName = "MEXY_FoldedSpaceAccelerator";
    const float HandleAltitudeOffset = 0.006f;
    const float BladeAltitudeOffset = -0.006f;
    const float LightStripAltitudeOffset = 0.006f;
    static Material handleMaterial;
    static Material bladeMaterial;
    static Material foldedSpaceLightStripMaterial;

    static bool Prefix(Thing eq, Vector3 drawLoc, float aimAngle)
    {
        bool isRiftEdge = eq?.def?.defName == RiftEdgeDefName;
        bool isFoldedSpaceAccelerator = eq?.def?.defName == FoldedSpaceAcceleratorDefName;
        if ((!isRiftEdge && !isFoldedSpaceAccelerator) || eq.Graphic == null)
            return true;

        float angle = aimAngle - 90f;
        Mesh mesh;
        if (aimAngle > 20f && aimAngle < 160f)
        {
            mesh = MeshPool.plane10;
            angle += eq.def.equippedAngleOffset;
        }
        else
        {
            mesh = MeshPool.plane10Flip;
            angle -= 180f;
            angle -= eq.def.equippedAngleOffset;
        }

        CompEquippable compEquippable = eq.TryGetComp<CompEquippable>();
        if (compEquippable != null)
        {
            EquipmentUtility.Recoil(
                eq.def,
                EquipmentUtility.GetRecoilVerb(compEquippable.AllVerbs),
                out Vector3 drawOffset,
                out float angleOffset,
                aimAngle
            );
            drawLoc += drawOffset;
            angle += angleOffset;
        }

        handleMaterial ??= MaterialPool.MatFrom("MiliraExpandedXY/Weapon/RiftEdgeHandle");
        bladeMaterial ??= MaterialPool.MatFrom(
            "MiliraExpandedXY/Weapon/RiftEdgeBlade",
            ShaderDatabase.MoteGlow,
            Color.white,
            MapMaterialRenderQueues.OrbitalBeam + 1
        );

        Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.up);
        Vector3 scale = new Vector3(eq.Graphic.drawSize.x, 0f, eq.Graphic.drawSize.y);

        if (isFoldedSpaceAccelerator)
        {
            foldedSpaceLightStripMaterial ??= MaterialPool.MatFrom(
                "MiliraExpandedXY/Weapon/FoldedSpaceAcceleratorLightStrip",
                ShaderDatabase.MoteGlow,
                Color.white,
                MapMaterialRenderQueues.OrbitalBeam + 1
            );

            Graphics.DrawMesh(
                mesh,
                Matrix4x4.TRS(drawLoc, rotation, scale),
                eq.Graphic.MatSingleFor(eq),
                0
            );

            Vector3 lightStripLoc = drawLoc;
            lightStripLoc.y += LightStripAltitudeOffset;
            Graphics.DrawMesh(
                mesh,
                Matrix4x4.TRS(lightStripLoc, rotation, scale),
                foldedSpaceLightStripMaterial,
                0
            );
            return false;
        }

        Vector3 bladeLoc = drawLoc;
        bladeLoc.y += BladeAltitudeOffset;
        Graphics.DrawMesh(mesh, Matrix4x4.TRS(bladeLoc, rotation, scale), bladeMaterial, 0);

        Vector3 handleLoc = drawLoc;
        handleLoc.y += HandleAltitudeOffset;
        Graphics.DrawMesh(mesh, Matrix4x4.TRS(handleLoc, rotation, scale), handleMaterial, 0);
        return false;
    }
}

[StaticConstructorOnStartup]
static class Patch_GenRadial_SetupRadialPattern
{
    static Patch_GenRadial_SetupRadialPattern()
    {
        float[] currentRadii = (float[])
            AccessTools.Field(typeof(GenRadial), "RadialPatternRadii").GetValue(null);
        float currentMax = currentRadii[currentRadii.Length - 1];
        int desired = 200;
        if (currentMax < desired)
        {
            List<IntVec3> list = new();
            for (int i = -desired; i < desired; i++)
            for (int j = -desired; j < desired; j++)
                list.Add(new IntVec3(i, 0, j));
            list.Sort((A, B) => A.LengthHorizontalSquared.CompareTo(B.LengthHorizontalSquared));
            GenRadial.RadialPattern = list.ToArray();
            var newRadii = list.Select(c => c.LengthHorizontal).ToArray();
            AccessTools.Field(typeof(GenRadial), "RadialPatternRadii").SetValue(null, newRadii);
        }
    }
}

//[HarmonyPatch(typeof(AbilityDef), nameof(AbilityDef.IsPsycast), MethodType.Getter)]
//static class Patch_AbilityDef_IsPsycast
//{
//    private static void Postfix(AbilityDef __instance, ref bool __result)
//    {
//        if (__instance.abilityClass == typeof(LuxPlumeSkill_Ability))
//        {
//            __result = false;
//        }
//    }
//}

[HarmonyPatch(typeof(CompDevourer), nameof(CompDevourer.StartDigesting))]
static class Patch_CompDevourer_StartDigesting
{
    static bool Prefix(CompDevourer __instance, IntVec3 origin, LocalTargetInfo target)
    {
        // 只对有 Thing 且是 Pawn 的情况生效
        if (target.HasThing && target.Thing is Pawn victim)
        {
            // 尝试获取盾组件
            ShieldCore_Main_CompShield shieldComp = null;
            foreach (var apparel in victim.apparel.WornApparel)
            {
                shieldComp = apparel.TryGetComp<ShieldCore_Main_CompShield>();
                if (shieldComp != null)
                    break;
            }
            if (shieldComp != null && shieldComp.ShieldState == ShieldState.Active)
            {
                //const float devourDamage = 200f;
                const float reflectDamage = 15f;

                //shieldComp.ConsumeEnergyFromDamage(devourDamage);

                var devourer = __instance.Pawn;
                var dinfo = new DamageInfo(
                    DamageDefOf.Burn,
                    reflectDamage,
                    armorPenetration: 0f,
                    angle: 0f,
                    instigator: victim,
                    weapon: null,
                    intendedTarget: null,
                    category: DamageInfo.SourceCategory.ThingOrUnknown
                );
                dinfo.SetApplyAllDamage(true);
                DamageRouter.ApplyDamage(
                    devourer,
                    DamageDefOf.Burn,
                    reflectDamage,
                    armorPenetration: 0,
                    armorPenetrationCE: 0,
                    instigator: victim,
                    weaponDef: victim.equipment.Primary?.def
                );

                // 给玩家一个小提示
                //if (victim.Faction == Faction.OfPlayer)
                //{
                //    Messages.Message(
                //        $"{victim.Name} 的护盾拦截了吞噬并反伤了吞噬兽！",
                //        MessageTypeDefOf.ThreatSmall
                //    );
                //}

                // 返回 false，跳过原 StartDigesting，取消吞噬
                return false;
            }
        }

        // 其他情况继续执行原逻辑
        return true;
    }
}

[HarmonyPatch(typeof(GameComponent_Anomaly), "Hypnotize")]
public static class Patch_GameComponent_Anomaly_Hypnotize
{
    // 在 Hypnotize 方法执行之前调用
    static bool Prefix(Pawn pawn, Pawn instigator, int ticks)
    {
        // 1. 尝试获取 pawn 身上的 CompShieldCore_Main_CompShield
        if (pawn != null)
        {
            ShieldCore_Main_CompShield shield = null;
            _ = PawnCompCacheUtil.GetEquipmentCacheComp<ShieldCore_Main_CompShield>(
                pawn,
                ref shield
            );
            if (shield != null && shield.Energy > 0.3f)
            {
                Find.BattleLog.Add(
                    new BattleLogEntry_Event(pawn, RulePackDefOf.Event_Hypnotized, instigator)
                );
                // 扣除能量
                shield.ConsumeEnergyFromDamage(0.3f);
                // 返回 false，表示“跳过”原有 Hypnotize 逻辑（不向 hypnotisedPawns 添加条目）
                return false;
            }
        }
        // 否则让原方法继续执行
        return true;
    }
}

[HarmonyPatch(typeof(CompRevenant), "Hypnotize")]
public static class Patch_CompRevenant_Hypnotize
{
    // 在 Hypnotize 方法执行之前调用
    static bool Prefix(Pawn victim)
    {
        // 1. 尝试获取 pawn 身上的 CompShieldCore_Main_CompShield
        if (victim != null)
        {
            ShieldCore_Main_CompShield shield = null;
            PawnCompCacheUtil.GetEquipmentCacheComp(victim, ref shield);
            if (shield != null && shield.Energy > 5f)
            {
                // 扣除能量
                shield.ConsumeEnergyFromDamage(5f);
                if (PawnUtility.ShouldSendNotificationAbout(victim))
                {
                    Find.LetterStack.ReceiveLetter(
                        "LetterLabelPawnHypnotizedPreventedByShield".Translate(
                            victim.Named("PAWN")
                        ),
                        "LetterPawnHypnotizedPreventByShield".Translate(victim.Named("PAWN")),
                        LetterDefOf.PositiveEvent,
                        victim
                    );
                }
                return false;
            }
        }
        // 否则让原方法继续执行
        return true;
    }
}

[HarmonyPatch(typeof(PsycastUtility), nameof(PsycastUtility.TotalEntropyFromQueuedPsycasts))]
public static class PsycastUtility_TotalEntropyFromQueuedPsycasts_Patch
{
    public static void Postfix(Pawn pawn, ref float __result)
    {
        if (pawn == null || pawn.jobs == null)
            return;

        var curVerb = pawn.jobs.curJob?.verbToUse;
        if (curVerb is LuxPlumeSkill_Verb_CastAbility luxVerbCur)
        {
            __result += luxVerbCur.Ability.def.EntropyGain;
        }

        for (int i = 0; i < pawn.jobs.jobQueue.Count; i++)
        {
            var qj = pawn.jobs.jobQueue[i];
            if (qj.job.verbToUse is LuxPlumeSkill_Verb_CastAbility luxVerbQueued)
            {
                __result += luxVerbQueued.Ability.def.EntropyGain;
            }
        }
    }
}

[HarmonyPatch(typeof(GameComponent_PawnDuplicator))]
[HarmonyPatch("CopyAbilities", new Type[] { typeof(Pawn), typeof(Pawn) })]
static class Patch_GameComponent_PawnDuplicator_CopyAbilities
{
    static void Postfix(Pawn pawn, Pawn newPawn)
    {
        for (int i = newPawn.abilities.abilities.Count - 1; i >= 0; i--)
        {
            var ability = newPawn.abilities.abilities[i];
            if (ability is LuxPlumeSkill_Ability)
            {
                newPawn.abilities.RemoveAbility(ability.def);
            }
        }
    }
}

[HarmonyPatch(typeof(PsycastUtility), nameof(PsycastUtility.TotalPsyfocusCostOfQueuedPsycasts))]
public static class PsycastUtility_TotalPsyfocusCostOfQueuedPsycasts_Patch
{
    public static void Postfix(Pawn pawn, ref float __result)
    {
        if (pawn == null || pawn.jobs == null)
            return;

        var curVerb = pawn.jobs.curJob?.verbToUse;
        if (curVerb is LuxPlumeSkill_Verb_CastAbility luxVerbCur)
        {
            __result += luxVerbCur.Ability.FinalPsyfocusCost(pawn.jobs.curJob.targetA);
        }

        for (int i = 0; i < pawn.jobs.jobQueue.Count; i++)
        {
            QueuedJob qj = pawn.jobs.jobQueue[i];
            if (qj.job.verbToUse is LuxPlumeSkill_Verb_CastAbility luxVerbQueued)
            {
                __result += luxVerbQueued.Ability.FinalPsyfocusCost(qj.job.targetA);
            }
        }
    }
}

[HarmonyPatch(typeof(Hediff_Psylink), nameof(Hediff_Psylink.PostAdd))]
public static class Hediff_Psylink_PostAdd_DroneCarrierPatch
{
    public static void Postfix(Hediff_Psylink __instance)
    {
        DroneCarrierUtility.RefreshPsylinkCarrierCapacityForPawn(__instance?.pawn);
    }
}

[HarmonyPatch(typeof(Hediff_Psylink), nameof(Hediff_Psylink.ChangeLevel), new Type[] { typeof(int), typeof(bool) })]
public static class Hediff_Psylink_ChangeLevel_DroneCarrierPatch
{
    public static void Postfix(Hediff_Psylink __instance)
    {
        DroneCarrierUtility.RefreshPsylinkCarrierCapacityForPawn(__instance?.pawn);
    }
}

[HarmonyPatch(typeof(Hediff_Psylink), nameof(Hediff_Psylink.PostRemoved))]
public static class Hediff_Psylink_PostRemoved_DroneCarrierPatch
{
    public static void Postfix(Hediff_Psylink __instance)
    {
        DroneCarrierUtility.RefreshPsylinkCarrierCapacityForPawn(__instance?.pawn);
    }
}

[StaticConstructorOnStartup]
public static class ApparelAttachAbilityPatches
{
    static ApparelAttachAbilityPatches()
    {
        var harmony = new HarmonyLib.Harmony("XiyueYM.ApparelAttachAbility");
        // 装备（武器）变化
        harmony.Patch(
            original: AccessTools.Method(
                typeof(Pawn_EquipmentTracker),
                nameof(Pawn_EquipmentTracker.Notify_EquipmentAdded)
            ),
            postfix: new HarmonyMethod(
                typeof(ApparelAttachAbilityPatches),
                nameof(OnEquipmentChanged)
            )
        );
        harmony.Patch(
            original: AccessTools.Method(
                typeof(Pawn_EquipmentTracker),
                nameof(Pawn_EquipmentTracker.Notify_EquipmentRemoved)
            ),
            postfix: new HarmonyMethod(
                typeof(ApparelAttachAbilityPatches),
                nameof(OnEquipmentChanged)
            )
        );
        // 衣物变化
        harmony.Patch(
            original: AccessTools.Method(
                typeof(Pawn_ApparelTracker),
                nameof(Pawn_ApparelTracker.Notify_ApparelAdded)
            ),
            postfix: new HarmonyMethod(
                typeof(ApparelAttachAbilityPatches),
                nameof(OnApparelChanged)
            )
        );
        harmony.Patch(
            original: AccessTools.Method(
                typeof(Pawn_ApparelTracker),
                nameof(Pawn_ApparelTracker.Notify_ApparelRemoved)
            ),
            postfix: new HarmonyMethod(
                typeof(ApparelAttachAbilityPatches),
                nameof(OnApparelChanged)
            )
        );
    }

    // 当武器装备或卸下时调用
    public static void OnEquipmentChanged(Pawn_EquipmentTracker __instance)
    {
        var pawn = __instance.pawn;
        TriggerAllListeners(pawn);
    }

    public static void OnApparelChanged(Pawn_ApparelTracker __instance)
    {
        var pawn = __instance.pawn;
        TriggerAllListeners(pawn);
    }

    private static void TriggerAllListeners(Pawn pawn)
    {
        if (pawn == null)
            return;

        Patch_MassUtility_Capacity.NotifyPawnCapacityStatsDirty(pawn);

        foreach (
            ThingWithComps item in pawn.apparel?.WornApparel.Cast<ThingWithComps>()
                .Concat(
                    pawn.equipment?.AllEquipmentListForReading ?? Enumerable.Empty<ThingWithComps>()
                ) ?? Enumerable.Empty<ThingWithComps>()
        )
        {
            foreach (ThingComp comp in item.AllComps)
            {
                if (comp is IEquipmentChangeListener listener)
                    listener.Notify_EquipmentChanged(pawn);
            }
        }
    }
}


[HarmonyPatch(typeof(Pawn), "PreApplyDamage")]
public static class Pawn_PreApplyDamage_Patch
{
    public static void Prefix(Pawn __instance, ref DamageInfo dinfo, ref bool absorbed)
    {
        if (absorbed || dinfo.Amount <= 0f)
            return;
        
        var absorberHediffs = __instance.health.hediffSet.hediffs
            .OfType<Hediff_DamageAbsorber>()
            .ToList();
        
        foreach (var absorber in absorberHediffs)
        {
            if (absorber.CheckPreAbsorbDamage(dinfo))
            {
                absorbed = true;
                dinfo.SetAmount(0f);

                if (__instance.Spawned && dinfo.CheckForJobOverride)
                {
                    __instance.jobs.Notify_DamageTaken(dinfo);
                }
                break;
            }
        }
    }
}

[HarmonyPatch(typeof(PawnRenderer), nameof(PawnRenderer.RenderPawnAt))]
public static class PawnRenderer_RenderPawnAt_DronePersonalShield_Patch
{
    public static void Postfix(Pawn ___pawn)
    {
        if (___pawn == null || !___pawn.Spawned || PawnShieldBubbleDrawer.HasVisibleApparelShield(___pawn))
        {
            return;
        }

        if (___pawn.health?.hediffSet?.GetFirstHediffOfDef(Defof_MEXY.MEXY_DronePersonalShield) == null)
        {
            return;
        }

        PawnShieldBubbleDrawer.DrawShieldCoreBubble(
            ___pawn,
            PawnShieldBubbleDrawer.DefaultDroneShieldSize,
            Vector3.zero,
            ShieldCoreHexShieldPalette.Tuning,
            null,
            null,
            null,
            0,
            PawnShieldBubbleDrawer.DefaultDroneShieldColor
        );
    }
}

[HarmonyPatch(typeof(CompProjectileInterceptor), nameof(CompProjectileInterceptor.CheckIntercept))]
public static class CompProjectileInterceptor_CheckIntercept_JointShieldNode_Patch
{
    public static void Postfix(
        CompProjectileInterceptor __instance,
        Projectile projectile,
        Vector3 lastExactPos,
        Vector3 newExactPos,
        bool __result
    )
    {
        if (!__result || __instance?.parent?.def != Defof_MEXY.MEXY_JointShieldNode)
        {
            return;
        }

        Comp_JointShieldNode node = __instance.parent.TryGetComp<Comp_JointShieldNode>();
        if (node == null)
        {
            return;
        }

        Vector3 center = __instance.parent.Position.ToVector3Shifted();
        Vector3 segment = (newExactPos - lastExactPos).Yto0();
        Vector3 fromCenter = (lastExactPos - center).Yto0();
        Vector3 impactPoint = newExactPos;
        float a = Vector3.Dot(segment, segment);
        if (a > 1e-6f)
        {
            float radius = Mathf.Max(0.01f, __instance.Props.radius);
            float b = 2f * Vector3.Dot(fromCenter, segment);
            float c = Vector3.Dot(fromCenter, fromCenter) - radius * radius;
            float discriminant = b * b - 4f * a * c;
            if (discriminant >= 0f)
            {
                float sqrt = Mathf.Sqrt(discriminant);
                float t = Mathf.Clamp01((-b - sqrt) / (2f * a));
                impactPoint = lastExactPos + segment * t;
            }
        }

        float damage = projectile?.def?.projectile != null ? projectile.def.projectile.GetDamageAmount(null) : 1f;
        Vector3 impactDirection = (newExactPos - lastExactPos).Yto0();
        node.NotifyBlockedProjectile(Mathf.Max(1f, damage), impactPoint, impactDirection);
    }
}

[HarmonyPatch(typeof(CompProjectileInterceptor), nameof(CompProjectileInterceptor.PostDraw))]
public static class CompProjectileInterceptor_PostDraw_JointShieldNode_Patch
{
    public static bool Prefix(CompProjectileInterceptor __instance)
    {
        return __instance?.parent?.def != Defof_MEXY.MEXY_JointShieldNode || GravityWellLoader.HexShieldMat == null;
    }
}
