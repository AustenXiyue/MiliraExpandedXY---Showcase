using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Effects;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

internal readonly struct ForceDecayShieldTarget
{
    public ForceDecayShieldTarget(
        int shieldId,
        Thing thing,
        Pawn pawn,
        CompShield personalShield,
        CompProjectileInterceptor interceptor,
        Vector3 center,
        IntVec3 cell,
        float diameter
    )
    {
        ShieldId = shieldId;
        Thing = thing;
        Pawn = pawn;
        PersonalShield = personalShield;
        Interceptor = interceptor;
        Center = center.Yto0();
        Cell = cell;
        Diameter = Mathf.Max(0.1f, diameter);
    }

    public int ShieldId { get; }
    public Thing Thing { get; }
    public Pawn Pawn { get; }
    public CompShield PersonalShield { get; }
    public CompProjectileInterceptor Interceptor { get; }
    public Vector3 Center { get; }
    public IntVec3 Cell { get; }
    public float Diameter { get; }
    public float Radius => Diameter * 0.5f;
    public bool IsPersonalShield => PersonalShield != null;
    public bool IsValid => ShieldId > 0 && Thing != null && !Thing.Destroyed;
}

internal readonly struct ForceDecayApplyResult
{
    public ForceDecayApplyResult(
        float maxPoints,
        float currentPointsBefore,
        float desiredDrainPoints,
        float actualDrainPoints,
        float rawEnergyMax,
        float rawEnergyBefore,
        float rawEnergyDeducted,
        float totalDamage,
        int damagedPartCount,
        float damagePerPart,
        int damagedPawnCount,
        int stunTicks,
        bool brokeShield
    )
    {
        MaxPoints = maxPoints;
        CurrentPointsBefore = currentPointsBefore;
        DesiredDrainPoints = desiredDrainPoints;
        ActualDrainPoints = actualDrainPoints;
        RawEnergyMax = rawEnergyMax;
        RawEnergyBefore = rawEnergyBefore;
        RawEnergyDeducted = rawEnergyDeducted;
        TotalDamage = totalDamage;
        DamagedPartCount = damagedPartCount;
        DamagePerPart = damagePerPart;
        DamagedPawnCount = damagedPawnCount;
        StunTicks = stunTicks;
        BrokeShield = brokeShield;
    }

    public float MaxPoints { get; }
    public float CurrentPointsBefore { get; }
    public float DesiredDrainPoints { get; }
    public float ActualDrainPoints { get; }
    public float RawEnergyMax { get; }
    public float RawEnergyBefore { get; }
    public float RawEnergyDeducted { get; }
    public float TotalDamage { get; }
    public int DamagedPartCount { get; }
    public float DamagePerPart { get; }
    public int DamagedPawnCount { get; }
    public int StunTicks { get; }
    public bool BrokeShield { get; }
    public bool Applied => ActualDrainPoints > 0f;
}

internal sealed class ForceDecayExecuteModule : ExecuteModuleBase
{
    private const string ParamPrefix = "module.forceDecay.";
    private const string DefaultProjectileDefName = "MEXY_DroneBullet_ForceDecay";
    private const float DefaultShieldDamageMultiplierPercent = 100f;
    private const int FacingIntentActiveTicks = 30;

    private ThingDef projectileDef;
    private string projectileDefName = DefaultProjectileDefName;
    private bool requireAlignedToTargetBeforeFire = true;
    private float fireAlignmentToleranceDegrees = 10f;
    private float shieldDamageMultiplier = 1f;

    public ForceDecayExecuteModule()
        : base("ForceDecay") { }

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        projectileDefName = DefaultProjectileDefName;
        requireAlignedToTargetBeforeFire = true;
        fireAlignmentToleranceDegrees = 10f;
        shieldDamageMultiplier = 1f;

        if (instance?.Config?.parameters != null)
        {
            for (int i = 0; i < instance.Config.parameters.Count; i++)
            {
                DecisionParamEntry entry = instance.Config.parameters[i];
                string key = entry?.key?.Trim();
                string value = entry?.value?.Trim();
                if (string.IsNullOrWhiteSpace(key)
                    || string.IsNullOrWhiteSpace(value)
                    || !key.StartsWith(ParamPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                switch (key.Substring(ParamPrefix.Length).ToLowerInvariant())
                {
                    case "projectiledef":
                        projectileDefName = value;
                        break;
                    case "requirealignedtotargetbeforefire":
                        if (bool.TryParse(value, out bool parsedRequireAligned))
                        {
                            requireAlignedToTargetBeforeFire = parsedRequireAligned;
                        }
                        break;
                    case "firealignmenttolerancedegrees":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedTolerance))
                        {
                            fireAlignmentToleranceDegrees = Mathf.Max(0f, parsedTolerance);
                        }
                        break;
                    case "shielddamagemultiplierpercent":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedShieldDamageMultiplier))
                        {
                            shieldDamageMultiplier = Mathf.Clamp(parsedShieldDamageMultiplier, 100f, 150f) / 100f;
                        }
                        break;
                }
            }
        }

        projectileDef = DefDatabase<ThingDef>.GetNamedSilentFail(projectileDefName)
            ?? DefDatabase<ThingDef>.GetNamedSilentFail(DefaultProjectileDefName);
    }

    public override bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    )
    {
        if (target == null
            || !ForceDecayShieldUtility.TryResolveTargetForThing(target, context?.GetReferenceFaction(), out ForceDecayShieldTarget shieldTarget))
        {
            return false;
        }

        return TryExecuteShield(context, drone, caster, shieldTarget, spec);
    }

    public bool TryExecuteShield(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        ForceDecayShieldTarget target,
        DecisionUnitSpec spec = null
    )
    {
        if (context?.Map == null
            || drone == null
            || drone.Destroyed
            || !drone.Spawned
            || projectileDef == null
            || !ForceDecayShieldUtility.IsTargetStillValid(target, context.GetReferenceFaction()))
        {
            return false;
        }

        if (Instance?.Config?.rangeCells > 0f
            && HorizontalDistance(context.GetDroneLogicWorldPos(), target.Center) > Instance.Config.rangeCells + 0.1f)
        {
            return false;
        }

        if (Instance?.Config?.requiresLineOfSight == true
            && !GenSight.LineOfSight(context.GetDroneLogicCell(), target.Cell, context.Map))
        {
            return false;
        }

        int ticksGame = context.CurrentTick();
        if (Instance != null && ticksGame < Instance.NextExecuteTick)
        {
            return false;
        }

        context.SetCombatFacingIntentWorldPos(target.Center, ticksGame + FacingIntentActiveTicks, true);
        if (requireAlignedToTargetBeforeFire
            && !IsAlignedToAim(context, target.Center, fireAlignmentToleranceDegrees))
        {
            return false;
        }

        IntVec3 spawnCell = context.GetDroneMapSpawnCell();
        if (!spawnCell.IsValid || !spawnCell.InBounds(context.Map))
        {
            return false;
        }

        Projectile projectile = (Projectile)GenSpawn.Spawn(projectileDef, spawnCell, context.Map);
        if (projectile is ForceDecayDroneBullet forceDecayProjectile)
        {
            forceDecayProjectile.SetIntendedShieldTarget(target.Thing, shieldDamageMultiplier);
        }

        Thing launchCaster = caster ?? drone;
        LocalTargetInfo targetInfo = new(target.Thing);
        projectile.Launch(
            launchCaster,
            drone.DrawPos,
            targetInfo,
            targetInfo,
            ProjectileHitFlags.IntendedTarget | ProjectileHitFlags.NonTargetWorld,
            false
        );
        DroneProjectileUtility.SpawnMuzzleFlash(context, drone, target.Center, 1.25f);

        ArmCooldown();
        return true;
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        if (rows == null)
        {
            return;
        }

        string Resolve(string key, string fallback) =>
            context?.ResolveParamValue?.Invoke(key, fallback) ?? fallback;
        string shieldDamageMultiplierText = Resolve(
            ParamPrefix + "shieldDamageMultiplierPercent",
            DefaultShieldDamageMultiplierPercent.ToString(CultureInfo.InvariantCulture)
        );
        float shieldDamageMultiplierPercent = DefaultShieldDamageMultiplierPercent;
        if (!string.IsNullOrWhiteSpace(shieldDamageMultiplierText)
            && float.TryParse(shieldDamageMultiplierText, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedShieldDamageMultiplierPercent))
        {
            shieldDamageMultiplierPercent = Mathf.Clamp(parsedShieldDamageMultiplierPercent, 100f, 150f);
        }

        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_ShieldDamage_Label",
            description = "MEXY_DroneEditor_Info_ShieldDamage_Description",
            value = "MEXY_DroneEditor_Info_ForceDecayShieldDamage_Value".Translate(
                shieldDamageMultiplierPercent.ToString("0.##", CultureInfo.InvariantCulture) + "%"
            ).ToString(),
            valueForColor = shieldDamageMultiplierPercent,
            initialValueForColor = shieldDamageMultiplierPercent,
            defaultValueForColor = DefaultShieldDamageMultiplierPercent,
            invertColorDirection = true
        });
    }

    private static bool IsAlignedToAim(DroneRuntimeContext context, Vector3 aimWorld, float toleranceDegrees)
    {
        if (context?.Movement == null)
        {
            return true;
        }

        Vector3 from = context.Movement.VisualPos.Yto0();
        aimWorld = aimWorld.Yto0();
        Vector3 toAim = aimWorld - from;
        if (toAim.sqrMagnitude < 0.0001f)
        {
            return true;
        }

        float desiredYaw = Quaternion.LookRotation(toAim, Vector3.up).eulerAngles.y;
        float delta = Mathf.Abs(Mathf.DeltaAngle(context.Movement.GetCurrentYaw(), desiredYaw));
        return delta <= Mathf.Max(0f, toleranceDegrees);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}

internal static class ForceDecayShieldUtility
{
    private const float MinimumDrainPoints = 150f;
    private const float FractionalDrain = 0.34f;
    private const float TimedInterceptorDeactivateChance = 0.5f;
    private const float SpreadHitRangeFactor = 0.95f;
    private const float StunTicksPerLength = 60f;
    private const string DamageDefName = "MEXY_DecayEnergy";
    private const string ShieldProbeDamageDefName = "MEXY_ForceDecayShieldProbe";
    private const string WaveMoteDefName = "MEXY_Mote_ForceDecayWave";
    private static readonly Color ForceDecayEffectColor = new(0.25f, 0.85f, 1f, 0.85f);

    private static readonly FieldInfo InterceptorHitPointsField = AccessTools.Field(typeof(CompProjectileInterceptor), "currentHitPoints");
    private static readonly FieldInfo InterceptorStartedChargingTickField = AccessTools.Field(typeof(CompProjectileInterceptor), "startedChargingTick");
    private static readonly MethodInfo InterceptorBreakMethod = AccessTools.Method(typeof(CompProjectileInterceptor), "BreakShieldHitpoints");
    private static readonly List<ForceDecayShieldTarget> SnapshotTargets = new();
    private static readonly List<BodyPartRecord> SurfaceParts = new();
    private static readonly HashSet<string> MainSurfaceGroupNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Torso",
        "FullHead",
        "HeadAttackTool",
        "Arms",
        "Legs",
        "BulbTurret"
    };
    private static readonly HashSet<string> MinorSurfaceGroupNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Hands",
        "Feet",
        "Eyes",
        "Teeth",
        "Mouth",
        "Neck",
        "Shoulders",
        "Waist"
    };
    private static readonly string[] MainSurfaceDefNameFragments =
    {
        "Torso",
        "Thorax",
        "Body",
        "Head",
        "Arm",
        "Leg",
        "Turret"
    };
    private static readonly string[] MinorSurfaceDefNameFragments =
    {
        "Hand",
        "Foot",
        "Finger",
        "Toe",
        "Eye",
        "Ear",
        "Nose",
        "Jaw",
        "Sensor",
        "Neck",
        "Shoulder",
        "Waist"
    };
    private static DamageDef decayDamageDef;
    private static DamageDef shieldProbeDamageDef;
    private static ThingDef waveMoteDef;
    private static ThingDef flashShieldBreakDef;
    private static ThingDef cracksShieldBreakDef;
    private static FleckDef blastMechBandShockwaveDef;
    private static FleckDef instantFlashDef;
    private static FleckDef flashSpreadStrongDef;
    private static SoundDef energyShieldBrokenDef;

    private static DamageDef DecayDamageDef =>
        decayDamageDef ??= DefDatabase<DamageDef>.GetNamedSilentFail(DamageDefName);

    private static DamageDef ShieldProbeDamageDef =>
        shieldProbeDamageDef ??= DefDatabase<DamageDef>.GetNamedSilentFail(ShieldProbeDamageDefName);

    private static ThingDef WaveMoteDef =>
        waveMoteDef ??= DefDatabase<ThingDef>.GetNamedSilentFail(WaveMoteDefName);

    private static ThingDef FlashShieldBreakDef =>
        flashShieldBreakDef ??= DefDatabase<ThingDef>.GetNamedSilentFail("MEXY_ForceDecayFlashShieldBreak");

    private static ThingDef CracksShieldBreakDef =>
        cracksShieldBreakDef ??= DefDatabase<ThingDef>.GetNamedSilentFail("MEXY_ForceDecayCracksShieldBreak");

    private static FleckDef BlastMechBandShockwaveDef =>
        blastMechBandShockwaveDef ??= DefDatabase<FleckDef>.GetNamedSilentFail("MEXY_BlastMechBandShockwave");

    private static FleckDef InstantFlashDef =>
        instantFlashDef ??= DefDatabase<FleckDef>.GetNamedSilentFail("MEXY_InstantFlash");

    private static FleckDef FlashSpreadStrongDef =>
        flashSpreadStrongDef ??= DefDatabase<FleckDef>.GetNamedSilentFail("MEXY_FlashSpreadStrong");

    private static SoundDef EnergyShieldBrokenDef =>
        energyShieldBrokenDef ??= DefDatabase<SoundDef>.GetNamedSilentFail("EnergyShield_Broken");

    public static bool TryFindBestTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out ForceDecayShieldTarget target,
        int excludedShieldId = -1,
        Func<ForceDecayShieldTarget, bool> rejectTarget = null
    )
    {
        target = default;
        if (context?.Map == null)
        {
            return false;
        }

        Faction refFaction = context.GetReferenceFaction();
        if (refFaction == null)
        {
            return false;
        }

        float maxDistance = Mathf.Max(0f, spec?.GetFloat("tactic.forceDecay.maxCandidateDistanceCells", 50f) ?? 50f);
        float maxDistanceSq = maxDistance * maxDistance;
        Vector3 ownerPos = context.GetOwnerAnchorPos().Yto0();
        Vector3 dronePos = context.GetDroneLogicWorldPos().Yto0();
        bool found = false;
        float bestOwnerDistanceSq = float.MaxValue;
        float bestDroneDistanceSq = float.MaxValue;

        BuildTargetSnapshot(context.Map, refFaction, SnapshotTargets);
        for (int i = 0; i < SnapshotTargets.Count; i++)
        {
            ForceDecayShieldTarget candidate = SnapshotTargets[i];
            if (candidate.ShieldId == excludedShieldId)
            {
                continue;
            }

            float ownerDistanceSq = HorizontalDistanceSquared(ownerPos, candidate.Center);
            if (ownerDistanceSq > maxDistanceSq)
            {
                continue;
            }

            if (rejectTarget?.Invoke(candidate) == true)
            {
                continue;
            }

            float droneDistanceSq = HorizontalDistanceSquared(dronePos, candidate.Center);
            if (!found
                || ownerDistanceSq < bestOwnerDistanceSq
                || Mathf.Approximately(ownerDistanceSq, bestOwnerDistanceSq) && droneDistanceSq < bestDroneDistanceSq)
            {
                found = true;
                target = candidate;
                bestOwnerDistanceSq = ownerDistanceSq;
                bestDroneDistanceSq = droneDistanceSq;
            }
        }

        SnapshotTargets.Clear();
        return found;
    }

    public static bool TryResolveTargetByShieldId(
        Map map,
        Faction refFaction,
        int shieldId,
        out ForceDecayShieldTarget target
    )
    {
        target = default;
        if (map == null || refFaction == null || shieldId <= 0)
        {
            return false;
        }

        BuildTargetSnapshot(map, refFaction, SnapshotTargets);
        for (int i = 0; i < SnapshotTargets.Count; i++)
        {
            if (SnapshotTargets[i].ShieldId == shieldId)
            {
                target = SnapshotTargets[i];
                SnapshotTargets.Clear();
                return true;
            }
        }

        SnapshotTargets.Clear();
        return false;
    }

    public static bool TryResolveTargetForThing(
        Thing thing,
        Faction refFaction,
        out ForceDecayShieldTarget target
    )
    {
        target = default;
        if (thing == null || refFaction == null)
        {
            return false;
        }

        if (thing is Pawn pawn
            && IsHostilePawn(pawn, refFaction)
            && TryGetActivePersonalShield(pawn, out CompShield shield))
        {
            target = BuildPersonalTarget(pawn, shield);
            return target.IsValid;
        }

        if (thing is ThingWithComps withComps
            && IsHostileThing(withComps, refFaction)
            && TryGetActiveInterceptor(withComps, out CompProjectileInterceptor interceptor))
        {
            target = BuildInterceptorTarget(withComps, interceptor);
            return target.IsValid;
        }

        return false;
    }

    public static bool IsTargetStillValid(ForceDecayShieldTarget target, Faction refFaction)
    {
        if (!target.IsValid || refFaction == null)
        {
            return false;
        }

        if (target.IsPersonalShield)
        {
            return IsHostilePawn(target.Pawn, refFaction)
                && IsActivePersonalShield(target.PersonalShield);
        }

        return target.Thing is ThingWithComps withComps
            && IsHostileThing(withComps, refFaction)
            && IsActiveInterceptor(target.Interceptor);
    }

    public static bool TryApplyChain(
        Map map,
        Thing hitThing,
        Thing intendedThing,
        Faction refFaction,
        Thing instigator,
        ThingDef weaponDef,
        int chainId,
        float shieldDamageMultiplier = 1f
    )
    {
        if (map == null || refFaction == null)
        {
            return false;
        }

        BuildTargetSnapshot(map, refFaction, SnapshotTargets);
        if (!TryResolveInitialTarget(map, hitThing, intendedThing, refFaction, out ForceDecayShieldTarget initial))
        {
            SnapshotTargets.Clear();
            return false;
        }

        int nowTick = Find.TickManager?.TicksGame ?? 0;
        ForceDecayChainState chain = new(chainId, refFaction, instigator, weaponDef, SnapshotTargets, shieldDamageMultiplier);
        bool appliedAny = ApplyChainTarget(map, chain, initial, true, nowTick);
        if (appliedAny && chain.PendingTargets.Count > 0)
        {
            RegisterDelayedChain(map, chain);
        }

        SnapshotTargets.Clear();
        return appliedAny;
    }

    public static bool TryApplySingle(
        Map map,
        Thing hitThing,
        Thing intendedThing,
        Faction refFaction,
        Thing instigator,
        ThingDef weaponDef,
        float fractionalDrain,
        float minimumDrainPoints,
        out ForceDecayShieldTarget target,
        out ForceDecayApplyResult result
    )
    {
        target = default;
        result = default;
        if (map == null || refFaction == null)
        {
            return false;
        }

        BuildTargetSnapshot(map, refFaction, SnapshotTargets);
        if (!TryResolveInitialTarget(map, hitThing, intendedThing, refFaction, out target))
        {
            SnapshotTargets.Clear();
            return false;
        }

        result = ApplyDecay(
            target,
            refFaction,
            instigator,
            weaponDef,
            Mathf.Max(0f, fractionalDrain),
            Mathf.Max(0f, minimumDrainPoints)
        );
        SnapshotTargets.Clear();
        if (!result.Applied)
        {
            return false;
        }

        float baseDiameter = Mathf.Max(0.1f, target.Diameter);
        float spreadDiameter = Mathf.Pow(result.ActualDrainPoints, 1f / 3f) * 2f;
        SpawnShieldBreakMotes(target, baseDiameter);
        SpawnForceDecayWave(map, target.Center, baseDiameter, baseDiameter + spreadDiameter);
        return true;
    }

    public static bool TryShatterRemainingShieldEnergy(
        ForceDecayShieldTarget target,
        Faction refFaction,
        Thing instigator,
        ThingDef weaponDef,
        out float damagePool
    )
    {
        damagePool = 0f;
        if (!IsTargetStillValid(target, refFaction))
        {
            return false;
        }

        if (target.IsPersonalShield)
        {
            CompShield shield = target.PersonalShield;
            Pawn pawn = target.Pawn;
            if (shield == null || pawn == null || ShieldProbeDamageDef == null)
            {
                return false;
            }

            float energyLossPerDamage = Mathf.Max(0.0001f, shield.Props.energyLossPerDamage);
            damagePool = Mathf.Max(0f, shield.Energy / energyLossPerDamage);
            if (damagePool <= 0f)
            {
                return false;
            }

            DamageInfo shieldProbe = new(
                ShieldProbeDamageDef,
                damagePool + 0.001f,
                0f,
                -1f,
                instigator,
                null,
                weaponDef,
                DamageInfo.SourceCategory.ThingOrUnknown,
                pawn
            );
            pawn.TakeDamage(shieldProbe);
            ApplyDecayEnergyInjuries(pawn, damagePool, instigator, weaponDef, out _, out _);
            ApplyForceDecayStun(pawn, damagePool, instigator);
        }
        else
        {
            CompProjectileInterceptor interceptor = target.Interceptor;
            if (!IsActiveInterceptor(interceptor))
            {
                return false;
            }

            if (IsTimedNoHitPointsInterceptor(interceptor))
            {
                damagePool = MinimumDrainPoints;
                interceptor.Deactivate();
            }
            else
            {
                int current = GetInterceptorCurrentHitPoints(interceptor);
                if (current <= 0)
                {
                    return false;
                }

                damagePool = current;
                if (InterceptorBreakMethod != null)
                {
                    DamageInfo dinfo = new(DecayDamageDef ?? DamageDefOf.EMP, current, 999f, -1f, instigator, null, weaponDef);
                    dinfo.SetIgnoreArmor(true);
                    InterceptorBreakMethod.Invoke(interceptor, new object[] { dinfo });
                }

                SetInterceptorCurrentHitPoints(interceptor, 0);
                StartInterceptorCharging(interceptor);
            }

            ApplyInterceptorAreaDecayDamage(target, refFaction, damagePool, instigator, weaponDef, out _, out _, out _, out _);
        }

        float baseDiameter = Mathf.Max(0.1f, target.Diameter);
        float spreadDiameter = Mathf.Pow(damagePool, 1f / 3f) * 2f;
        SpawnShieldBreakMotes(target, baseDiameter);
        SpawnForceDecayWave(target.Thing?.Map, target.Center, baseDiameter, baseDiameter + spreadDiameter);
        return true;
    }

    internal static void TickDelayedChains(Map map, List<ForceDecayChainState> chains)
    {
        if (map == null || chains == null || chains.Count == 0)
        {
            return;
        }

        int nowTick = Find.TickManager?.TicksGame ?? 0;
        for (int chainIndex = chains.Count - 1; chainIndex >= 0; chainIndex--)
        {
            ForceDecayChainState chain = chains[chainIndex];
            for (int targetIndex = chain.PendingTargets.Count - 1; targetIndex >= 0; targetIndex--)
            {
                ForceDecayPendingTarget pending = chain.PendingTargets[targetIndex];
                if (pending.TriggerTick > nowTick)
                {
                    continue;
                }

                chain.PendingTargets.RemoveAt(targetIndex);
                if (chain.VisitedShieldIds.Contains(pending.Target.ShieldId))
                {
                    continue;
                }

                ForceDecayShieldTarget target = pending.Target;
                if (TryResolveTargetForThing(pending.Target.Thing, chain.ReferenceFaction, out ForceDecayShieldTarget refreshed)
                    && refreshed.ShieldId == pending.Target.ShieldId)
                {
                    target = refreshed;
                }

                ApplyChainTarget(map, chain, target, false, nowTick);
            }

            if (chain.PendingTargets.Count == 0)
            {
                chains.RemoveAt(chainIndex);
            }
        }
    }

    private static bool ApplyChainTarget(
        Map map,
        ForceDecayChainState chain,
        ForceDecayShieldTarget current,
        bool isInitial,
        int nowTick
    )
    {
        if (!chain.VisitedShieldIds.Add(current.ShieldId)
            || !IsTargetStillValid(current, chain.ReferenceFaction))
        {
            return false;
        }

        ForceDecayApplyResult result = ApplyDecay(
            current,
            chain.ReferenceFaction,
            chain.Instigator,
            chain.WeaponDef,
            FractionalDrain * Mathf.Clamp(chain.ShieldDamageMultiplier, 1f, 1.5f),
            MinimumDrainPoints * Mathf.Clamp(chain.ShieldDamageMultiplier, 1f, 1.5f)
        );
        if (!result.Applied)
        {
            return false;
        }

        float baseDiameter = Mathf.Max(0.1f, current.Diameter);
        float spreadDiameter = Mathf.Pow(result.ActualDrainPoints, 1f / 3f) * 2f;
        float finalDiameter = baseDiameter + spreadDiameter;
        SpawnShieldBreakMotes(current, baseDiameter);
        SpawnForceDecayWave(map, current.Center, baseDiameter, finalDiameter);

        ScheduleSpreadTargets(chain, current, baseDiameter, finalDiameter, nowTick);
        return true;
    }

    private static void ScheduleSpreadTargets(
        ForceDecayChainState chain,
        ForceDecayShieldTarget current,
        float baseDiameter,
        float finalDiameter,
        int nowTick
    )
    {
        float startRadius = baseDiameter * 0.5f * SpreadHitRangeFactor;
        float finalRadius = finalDiameter * 0.5f * SpreadHitRangeFactor;
        float radiusDelta = Mathf.Max(0.0001f, finalRadius - startRadius);
        for (int i = 0; i < chain.Targets.Count; i++)
        {
            ForceDecayShieldTarget candidate = chain.Targets[i];
            if (chain.VisitedShieldIds.Contains(candidate.ShieldId))
            {
                continue;
            }

            float centerDistance = HorizontalDistance(current.Center, candidate.Center);
            float requiredWaveRadius = Mathf.Max(0f, centerDistance - candidate.Radius);
            if (requiredWaveRadius > finalRadius)
            {
                continue;
            }

            float progress = Mathf.Clamp01((requiredWaveRadius - startRadius) / radiusDelta);
            int delayTicks = Mathf.Clamp(
                Mathf.CeilToInt(progress * ForceDecayWave_Mote.LifetimeTicks),
                0,
                ForceDecayWave_Mote.LifetimeTicks
            );
            chain.PendingTargets.Add(new ForceDecayPendingTarget(nowTick + delayTicks, candidate));
        }
    }

    private static void RegisterDelayedChain(Map map, ForceDecayChainState chain)
    {
        map?.GetComponent<MapComponent_ForceDecayChains>()?.RegisterChain(chain);
    }

    private static bool TryResolveInitialTarget(
        Map map,
        Thing hitThing,
        Thing intendedThing,
        Faction refFaction,
        out ForceDecayShieldTarget target
    )
    {
        if (TryResolveTargetForThing(intendedThing, refFaction, out target)
            || TryResolveTargetForThing(hitThing, refFaction, out target))
        {
            return true;
        }

        IntVec3 impactCell = hitThing?.Position ?? intendedThing?.Position ?? IntVec3.Invalid;
        if (!impactCell.IsValid)
        {
            impactCell = map != null ? IntVec3.Invalid : impactCell;
        }

        if (!impactCell.IsValid)
        {
            return false;
        }

        Vector3 impactPos = impactCell.ToVector3Shifted().Yto0();
        float bestDistanceSq = float.MaxValue;
        bool found = false;
        for (int i = 0; i < SnapshotTargets.Count; i++)
        {
            ForceDecayShieldTarget candidate = SnapshotTargets[i];
            float distanceSq = HorizontalDistanceSquared(impactPos, candidate.Center);
            float maxDistance = Mathf.Max(2f, candidate.Radius + 2f);
            if (distanceSq > maxDistance * maxDistance || distanceSq >= bestDistanceSq)
            {
                continue;
            }

            found = true;
            target = candidate;
            bestDistanceSq = distanceSq;
        }

        return found;
    }

    private static void BuildTargetSnapshot(Map map, Faction refFaction, List<ForceDecayShieldTarget> targets)
    {
        targets.Clear();
        if (map == null || refFaction == null)
        {
            return;
        }

        IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
        for (int i = 0; i < pawns.Count; i++)
        {
            Pawn pawn = pawns[i];
            if (!IsHostilePawn(pawn, refFaction))
            {
                continue;
            }

            if (TryGetActivePersonalShield(pawn, out CompShield shield))
            {
                ForceDecayShieldTarget target = BuildPersonalTarget(pawn, shield);
                if (target.IsValid)
                {
                    targets.Add(target);
                }
            }

            if (TryGetActiveInterceptor(pawn, out CompProjectileInterceptor interceptor))
            {
                ForceDecayShieldTarget target = BuildInterceptorTarget(pawn, interceptor);
                if (target.IsValid)
                {
                    targets.Add(target);
                }
            }
        }

        List<Thing> allThings = map.listerThings.AllThings;
        for (int i = 0; i < allThings.Count; i++)
        {
            if (allThings[i] is Pawn
                || allThings[i] is not ThingWithComps thing
                || !IsHostileThing(thing, refFaction)
                || !TryGetActiveInterceptor(thing, out CompProjectileInterceptor interceptor))
            {
                continue;
            }

            ForceDecayShieldTarget target = BuildInterceptorTarget(thing, interceptor);
            if (target.IsValid)
            {
                targets.Add(target);
            }
        }
    }

    private static ForceDecayShieldTarget BuildPersonalTarget(Pawn pawn, CompShield shield)
    {
        float diameter = shield.Props.maxDrawSize;
        Vector3 center = pawn.DrawPos.Yto0();
        return new ForceDecayShieldTarget(
            shield.parent?.thingIDNumber ?? pawn.thingIDNumber,
            pawn,
            pawn,
            shield,
            null,
            center,
            pawn.Position,
            diameter
        );
    }

    private static ForceDecayShieldTarget BuildInterceptorTarget(ThingWithComps thing, CompProjectileInterceptor interceptor)
    {
        float diameter = Mathf.Max(0.1f, interceptor.Props.radius * 2f);
        Vector3 center = thing.DrawPos.Yto0();
        return new ForceDecayShieldTarget(
            thing.thingIDNumber,
            thing,
            thing as Pawn,
            null,
            interceptor,
            center,
            thing.Position,
            diameter
        );
    }

    private static ForceDecayApplyResult ApplyDecay(
        ForceDecayShieldTarget target,
        Faction refFaction,
        Thing instigator,
        ThingDef weaponDef,
        float fractionalDrain,
        float minimumDrainPoints
    )
    {
        return target.IsPersonalShield
            ? ApplyPersonalShieldDecay(target, instigator, weaponDef, fractionalDrain, minimumDrainPoints)
            : ApplyInterceptorDecay(target, refFaction, instigator, weaponDef, fractionalDrain, minimumDrainPoints);
    }

    private static ForceDecayApplyResult ApplyPersonalShieldDecay(
        ForceDecayShieldTarget target,
        Thing instigator,
        ThingDef weaponDef,
        float fractionalDrain,
        float minimumDrainPoints
    )
    {
        CompShield shield = target.PersonalShield;
        Pawn pawn = target.Pawn;
        DamageDef probeDamageDef = ShieldProbeDamageDef;
        if (shield == null || pawn == null || probeDamageDef == null || !IsActivePersonalShield(shield))
        {
            return default;
        }

        float energyLossPerDamage = Mathf.Max(0.0001f, shield.Props.energyLossPerDamage);
        float rawEnergyBefore = Mathf.Max(0f, shield.Energy);
        float rawEnergyMax = GetShieldEnergyMax(shield);
        float currentPoints = Mathf.Max(0f, rawEnergyBefore / energyLossPerDamage);
        float maxPoints = Mathf.Max(0f, rawEnergyMax / energyLossPerDamage);
        float desiredDrain = Mathf.Max(maxPoints * fractionalDrain, minimumDrainPoints);
        float actualDrain = Mathf.Min(currentPoints, desiredDrain);
        if (actualDrain <= 0f)
        {
            return default;
        }

        float rawDeducted = actualDrain * energyLossPerDamage;
        bool brokeShield = actualDrain >= currentPoints - 0.0001f;
        float probeAmount = brokeShield ? actualDrain + 0.001f : actualDrain;
        DamageInfo shieldProbe = new(
            probeDamageDef,
            probeAmount,
            0f,
            -1f,
            instigator,
            null,
            weaponDef,
            DamageInfo.SourceCategory.ThingOrUnknown,
            pawn
        );
        pawn.TakeDamage(shieldProbe);

        float damagePool = desiredDrain;
        int partCount = ApplyDecayEnergyInjuries(pawn, damagePool, instigator, weaponDef, out float totalDamage, out float damagePerPart);
        int stunTicks = partCount > 0 ? ApplyForceDecayStun(pawn, damagePool, instigator) : 0;
        return new ForceDecayApplyResult(
            maxPoints,
            currentPoints,
            desiredDrain,
            actualDrain,
            rawEnergyMax,
            rawEnergyBefore,
            rawDeducted,
            totalDamage,
            partCount,
            damagePerPart,
            partCount > 0 ? 1 : 0,
            stunTicks,
            brokeShield
        );
    }

    private static ForceDecayApplyResult ApplyInterceptorDecay(
        ForceDecayShieldTarget target,
        Faction refFaction,
        Thing instigator,
        ThingDef weaponDef,
        float fractionalDrain,
        float minimumDrainPoints
    )
    {
        CompProjectileInterceptor interceptor = target.Interceptor;
        if (!IsActiveInterceptor(interceptor))
        {
            return default;
        }

        if (IsTimedNoHitPointsInterceptor(interceptor))
        {
            float timedDamagePool = minimumDrainPoints;
            bool deactivated = Rand.Chance(TimedInterceptorDeactivateChance);
            if (deactivated)
            {
                interceptor.Deactivate();
            }

            int timedDamagedPawnCount = ApplyInterceptorAreaDecayDamage(
                target,
                refFaction,
                timedDamagePool,
                instigator,
                weaponDef,
                out float timedTotalDamage,
                out int timedTotalDamagedParts,
                out float timedAverageDamagePerPart,
                out int timedStunTicks
            );
            return new ForceDecayApplyResult(
                0f,
                0f,
                timedDamagePool,
                timedDamagePool,
                0f,
                0f,
                0f,
                timedTotalDamage,
                timedTotalDamagedParts,
                timedAverageDamagePerPart,
                timedDamagedPawnCount,
                timedStunTicks,
                deactivated
            );
        }

        int current = GetInterceptorCurrentHitPoints(interceptor);
        int max = Mathf.Max(0, interceptor.HitPointsMax);
        if (current <= 0 || max <= 0)
        {
            return default;
        }

        float desiredDrain = Mathf.Max(max * fractionalDrain, minimumDrainPoints);
        float actualDrain = Mathf.Min(current, desiredDrain);
        if (actualDrain <= 0f)
        {
            return default;
        }

        int drainInt = Mathf.Clamp(Mathf.CeilToInt(actualDrain), 1, current);
        bool brokeShield = drainInt >= current;
        if (brokeShield && InterceptorBreakMethod != null)
        {
            DamageInfo dinfo = new(DecayDamageDef ?? DamageDefOf.EMP, drainInt, 999f, -1f, instigator, null, weaponDef);
            dinfo.SetIgnoreArmor(true);
            InterceptorBreakMethod.Invoke(interceptor, new object[] { dinfo });
            SetInterceptorCurrentHitPoints(interceptor, 0);
            StartInterceptorCharging(interceptor);
        }
        else if (brokeShield)
        {
            SetInterceptorCurrentHitPoints(interceptor, 0);
            StartInterceptorCharging(interceptor);
        }
        else
        {
            SetInterceptorCurrentHitPoints(interceptor, Mathf.Max(0, current - drainInt));
        }

        float damagePool = desiredDrain;
        int damagedPawnCount = ApplyInterceptorAreaDecayDamage(target, refFaction, damagePool, instigator, weaponDef, out float totalDamage, out int totalDamagedParts, out float averageDamagePerPart, out int stunTicks);
        return new ForceDecayApplyResult(
            max,
            current,
            desiredDrain,
            drainInt,
            max,
            current,
            drainInt,
            totalDamage,
            totalDamagedParts,
            averageDamagePerPart,
            damagedPawnCount,
            stunTicks,
            brokeShield
        );
    }

    private static int ApplyInterceptorAreaDecayDamage(
        ForceDecayShieldTarget target,
        Faction refFaction,
        float damagePoolPerPawn,
        Thing instigator,
        ThingDef weaponDef,
        out float totalDamage,
        out int totalDamagedParts,
        out float averageDamagePerPart,
        out int stunTicksPerPawn
    )
    {
        totalDamage = 0f;
        totalDamagedParts = 0;
        averageDamagePerPart = 0f;
        stunTicksPerPawn = 0;
        Map map = target.Thing?.Map;
        if (map == null || refFaction == null || damagePoolPerPawn <= 0f)
        {
            return 0;
        }

        float radiusSq = target.Radius * target.Radius;
        int damagedPawnCount = 0;
        IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
        for (int i = 0; i < pawns.Count; i++)
        {
            Pawn pawn = pawns[i];
            if (!IsHostilePawn(pawn, refFaction)
                || HorizontalDistanceSquared(pawn.DrawPos.Yto0(), target.Center) > radiusSq)
            {
                continue;
            }

            int partCount = ApplyDecayEnergyInjuries(pawn, damagePoolPerPawn, instigator, weaponDef, out float pawnDamage, out _);
            if (partCount <= 0)
            {
                continue;
            }

            damagedPawnCount++;
            totalDamage += pawnDamage;
            totalDamagedParts += partCount;
            stunTicksPerPawn = ApplyForceDecayStun(pawn, damagePoolPerPawn, instigator);
        }

        if (totalDamagedParts > 0)
        {
            averageDamagePerPart = totalDamage / totalDamagedParts;
        }

        return damagedPawnCount;
    }

    private static int ApplyDecayEnergyInjuries(Pawn pawn, float damagePool, Thing instigator, ThingDef weaponDef, out float totalDamage, out float damagePerPart)
    {
        totalDamage = 0f;
        damagePerPart = 0f;
        DamageDef damageDef = DecayDamageDef;
        if (pawn?.health?.hediffSet == null || damageDef == null || damagePool <= 0f)
        {
            return 0;
        }

        SurfaceParts.Clear();
        List<BodyPartRecord> allParts = pawn.RaceProps?.body?.AllParts;
        if (allParts == null)
        {
            return 0;
        }

        for (int pass = 0; pass < 2 && SurfaceParts.Count == 0; pass++)
        {
            bool mainPartsOnly = pass == 0;
            for (int i = 0; i < allParts.Count; i++)
            {
                BodyPartRecord part = allParts[i];
                if (part?.depth != BodyPartDepth.Outside
                    || part.coverage <= 0f
                    || part.def?.conceptual == true
                    || part.def?.hitPoints <= 0
                    || pawn.health.hediffSet.PartIsMissing(part)
                    || pawn.health.hediffSet.GetPartHealth(part) <= 0f
                    || mainPartsOnly && !IsMainSurfaceDecayPart(part))
                {
                    continue;
                }

                SurfaceParts.Add(part);
            }
        }

        if (SurfaceParts.Count == 0)
        {
            return 0;
        }

        totalDamage = damagePool;
        damagePerPart = damagePool / SurfaceParts.Count;
        int partCount = SurfaceParts.Count;
        for (int i = 0; i < SurfaceParts.Count; i++)
        {
            BodyPartRecord part = SurfaceParts[i];
            DamageInfo dinfo = new(
                damageDef,
                damagePerPart,
                999f,
                -1f,
                instigator,
                part,
                weaponDef,
                DamageInfo.SourceCategory.ThingOrUnknown,
                pawn
            );
            dinfo.SetIgnoreArmor(true);
            pawn.TakeDamage(dinfo);
        }

        SurfaceParts.Clear();
        return partCount;
    }

    private static int ApplyForceDecayStun(Pawn pawn, float actualDrainDamage, Thing instigator)
    {
        if (pawn == null || pawn.Destroyed || pawn.Dead || pawn.stances?.stunner == null || actualDrainDamage <= 0f)
        {
            return 0;
        }

        int stunTicks = Mathf.Max(60, Mathf.CeilToInt(Mathf.Pow(actualDrainDamage, 1f / 3f) * StunTicksPerLength));
        pawn.stances.stunner.StunFor(stunTicks, instigator, addBattleLog: false, showMote: true);
        return stunTicks;
    }

    private static bool IsMainSurfaceDecayPart(BodyPartRecord part)
    {
        if (part?.parent == null)
        {
            return true;
        }

        bool hasMainGroup = false;
        List<BodyPartGroupDef> groups = part.groups;
        if (groups != null)
        {
            for (int i = 0; i < groups.Count; i++)
            {
                string groupName = groups[i]?.defName;
                if (string.IsNullOrEmpty(groupName))
                {
                    continue;
                }

                if (MinorSurfaceGroupNames.Contains(groupName))
                {
                    return false;
                }

                hasMainGroup |= MainSurfaceGroupNames.Contains(groupName);
            }
        }

        if (hasMainGroup)
        {
            return true;
        }

        string defName = part.def?.defName;
        if (string.IsNullOrEmpty(defName))
        {
            return false;
        }

        for (int i = 0; i < MinorSurfaceDefNameFragments.Length; i++)
        {
            if (defName.IndexOf(MinorSurfaceDefNameFragments[i], StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }
        }

        for (int i = 0; i < MainSurfaceDefNameFragments.Length; i++)
        {
            if (defName.IndexOf(MainSurfaceDefNameFragments[i], StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static void SpawnShieldBreakMotes(ForceDecayShieldTarget target, float diameter)
    {
        Map map = target.Thing?.Map;
        if (map == null)
        {
            return;
        }

        Vector3 center = target.Center;
        EnergyShieldBrokenDef?.PlayOneShot(new TargetInfo(target.Cell, map));
        if (FlashShieldBreakDef != null)
        {
            MEXY_Utilities.ForceMakeStaticMote(center, map, FlashShieldBreakDef, diameter, true);
        }

        if (CracksShieldBreakDef != null)
        {
            MEXY_Utilities.ForceMakeStaticMote(center, map, CracksShieldBreakDef, diameter, true);
        }

        if (BlastMechBandShockwaveDef != null)
        {
            FleckUtilities.SpawnFleck(
                BlastMechBandShockwaveDef,
                center,
                map,
                colorOverride: ForceDecayEffectColor,
                exactScale: new Vector3(diameter * 0.1f, 1f, diameter * 0.1f)
            );
        }

        if (InstantFlashDef != null)
        {
            FleckUtilities.SpawnFleck(InstantFlashDef, center, map, colorOverride: ForceDecayEffectColor);
        }

        if (FlashSpreadStrongDef != null)
        {
            FleckUtilities.SpawnFleck(FlashSpreadStrongDef, center, map, scale: 24f, colorOverride: ForceDecayEffectColor);
        }
    }

    private static void SpawnForceDecayWave(Map map, Vector3 center, float startDiameter, float endDiameter)
    {
        ThingDef def = WaveMoteDef;
        if (map == null || def == null || !center.InBounds(map))
        {
            return;
        }

        ForceDecayWave_Mote mote = (ForceDecayWave_Mote)ThingMaker.MakeThing(def);
        mote.exactPosition = center;
        mote.Initialize(startDiameter, endDiameter);
        GenSpawn.Spawn(mote, center.ToIntVec3(), map);
    }

    private static bool TryGetActivePersonalShield(Pawn pawn, out CompShield shield)
    {
        shield = null;
        if (pawn == null || pawn.Destroyed || pawn.Dead || !pawn.Spawned)
        {
            return false;
        }

        if (pawn is ThingWithComps pawnWithComps
            && pawnWithComps.TryGetComp<CompShield>() is CompShield builtIn
            && builtIn.GetType() == typeof(CompShield)
            && IsActivePersonalShield(builtIn))
        {
            shield = builtIn;
            return true;
        }

        List<Apparel> apparel = pawn.apparel?.WornApparel;
        if (apparel == null)
        {
            return false;
        }

        for (int i = 0; i < apparel.Count; i++)
        {
            CompShield candidate = apparel[i]?.TryGetComp<CompShield>();
            if (candidate?.GetType() != typeof(CompShield) || !IsActivePersonalShield(candidate))
            {
                continue;
            }

            shield = candidate;
            return true;
        }

        return false;
    }

    private static bool IsActivePersonalShield(CompShield shield)
    {
        return shield != null
            && shield.GetType() == typeof(CompShield)
            && shield.ShieldState == ShieldState.Active
            && shield.Energy > 0f;
    }

    private static float GetShieldEnergyMax(CompShield shield)
    {
        return shield?.parent != null
            ? Mathf.Max(0f, shield.parent.GetStatValue(StatDefOf.EnergyShieldEnergyMax))
            : 0f;
    }

    private static bool TryGetActiveInterceptor(ThingWithComps thing, out CompProjectileInterceptor interceptor)
    {
        interceptor = thing?.TryGetComp<CompProjectileInterceptor>();
        return IsActiveInterceptor(interceptor);
    }

    private static bool IsActiveInterceptor(CompProjectileInterceptor interceptor)
    {
        return interceptor != null
            && interceptor.parent != null
            && !interceptor.parent.Destroyed
            && interceptor.parent.Spawned
            && interceptor.Active
            && (GetInterceptorCurrentHitPoints(interceptor) > 0 || IsTimedNoHitPointsInterceptor(interceptor));
    }

    private static bool IsTimedNoHitPointsInterceptor(CompProjectileInterceptor interceptor)
    {
        return interceptor?.Props != null
            && interceptor.Props.hitPoints < 0
            && (interceptor.parent?.TryGetComp<CompDestroyAfterDelay>() != null
                || interceptor.Props.chargeDurationTicks > 0
                || interceptor.Props.chargeIntervalTicks > 0
                || interceptor.Props.activeDuration > 0);
    }

    private static int GetInterceptorCurrentHitPoints(CompProjectileInterceptor interceptor)
    {
        if (interceptor == null || InterceptorHitPointsField == null)
        {
            return 0;
        }

        return InterceptorHitPointsField.GetValue(interceptor) is int value ? value : 0;
    }

    private static void SetInterceptorCurrentHitPoints(CompProjectileInterceptor interceptor, int value)
    {
        InterceptorHitPointsField?.SetValue(interceptor, Mathf.Max(0, value));
    }

    private static void StartInterceptorCharging(CompProjectileInterceptor interceptor)
    {
        InterceptorStartedChargingTickField?.SetValue(interceptor, Find.TickManager?.TicksGame ?? 0);
    }

    private static bool IsHostilePawn(Pawn pawn, Faction refFaction)
    {
        return pawn != null
            && !pawn.Destroyed
            && !pawn.Dead
            && pawn.Spawned
            && refFaction != null
            && pawn.HostileTo(refFaction);
    }

    private static bool IsHostileThing(Thing thing, Faction refFaction)
    {
        return thing != null
            && !thing.Destroyed
            && thing.Spawned
            && refFaction != null
            && thing.Faction != null
            && thing.Faction.HostileTo(refFaction);
    }

    private static float HorizontalDistanceSquared(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        return Mathf.Sqrt(HorizontalDistanceSquared(a, b));
    }

    internal sealed class ForceDecayChainState
    {
        public ForceDecayChainState(
            int chainId,
            Faction referenceFaction,
            Thing instigator,
            ThingDef weaponDef,
            List<ForceDecayShieldTarget> targets,
            float shieldDamageMultiplier
        )
        {
            ChainId = chainId;
            ReferenceFaction = referenceFaction;
            Instigator = instigator;
            WeaponDef = weaponDef;
            Targets = new List<ForceDecayShieldTarget>(targets);
            ShieldDamageMultiplier = Mathf.Clamp(shieldDamageMultiplier, 1f, 1.5f);
        }

        public int ChainId { get; }
        public Faction ReferenceFaction { get; }
        public Thing Instigator { get; }
        public ThingDef WeaponDef { get; }
        public float ShieldDamageMultiplier { get; }
        public List<ForceDecayShieldTarget> Targets { get; }
        public List<ForceDecayPendingTarget> PendingTargets { get; } = new();
        public HashSet<int> VisitedShieldIds { get; } = new();
    }

    internal readonly struct ForceDecayPendingTarget
    {
        public ForceDecayPendingTarget(int triggerTick, ForceDecayShieldTarget target)
        {
            TriggerTick = triggerTick;
            Target = target;
        }

        public int TriggerTick { get; }
        public ForceDecayShieldTarget Target { get; }
    }
}

public class MapComponent_ForceDecayChains : MapComponent
{
    private readonly List<ForceDecayShieldUtility.ForceDecayChainState> activeChains = new();
    private readonly List<SuppressedShieldTarget> suppressedShieldTargets = new();

    public MapComponent_ForceDecayChains(Map map)
        : base(map) { }

    internal void RegisterChain(ForceDecayShieldUtility.ForceDecayChainState chain)
    {
        if (chain != null)
        {
            activeChains.Add(chain);
        }
    }

    internal void SuppressShieldTarget(int shieldId, int untilTick)
    {
        if (shieldId <= 0)
        {
            return;
        }

        for (int i = 0; i < suppressedShieldTargets.Count; i++)
        {
            SuppressedShieldTarget current = suppressedShieldTargets[i];
            if (current.ShieldId == shieldId)
            {
                suppressedShieldTargets[i] = new SuppressedShieldTarget(shieldId, Mathf.Max(current.UntilTick, untilTick));
                return;
            }
        }

        suppressedShieldTargets.Add(new SuppressedShieldTarget(shieldId, untilTick));
    }

    internal bool IsShieldTargetSuppressed(int shieldId, int tick)
    {
        for (int i = 0; i < suppressedShieldTargets.Count; i++)
        {
            SuppressedShieldTarget suppressed = suppressedShieldTargets[i];
            if (suppressed.ShieldId == shieldId && suppressed.UntilTick > tick)
            {
                return true;
            }
        }

        return false;
    }

    public override void MapComponentTick()
    {
        ForceDecayShieldUtility.TickDelayedChains(map, activeChains);
        PruneSuppressedTargets(Find.TickManager?.TicksGame ?? 0);
    }

    private void PruneSuppressedTargets(int tick)
    {
        for (int i = suppressedShieldTargets.Count - 1; i >= 0; i--)
        {
            if (suppressedShieldTargets[i].UntilTick <= tick)
            {
                suppressedShieldTargets.RemoveAt(i);
            }
        }
    }

    private readonly struct SuppressedShieldTarget
    {
        public SuppressedShieldTarget(int shieldId, int untilTick)
        {
            ShieldId = shieldId;
            UntilTick = untilTick;
        }

        public int ShieldId { get; }
        public int UntilTick { get; }
    }
}
