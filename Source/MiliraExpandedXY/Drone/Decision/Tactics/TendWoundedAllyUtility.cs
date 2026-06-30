using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using System.Globalization;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal readonly struct TendWoundedAllyTargetInfo
{
    public TendWoundedAllyTargetInfo(
        Pawn pawn,
        int untendedInjuryCount,
        int ticksUntilBleedOut,
        float ownerDistance,
        float droneDistance,
        int foreignClaimCount
    )
    {
        Pawn = pawn;
        UntendedInjuryCount = untendedInjuryCount;
        TicksUntilBleedOut = ticksUntilBleedOut;
        OwnerDistance = ownerDistance;
        DroneDistance = droneDistance;
        ForeignClaimCount = foreignClaimCount;
    }

    public Pawn Pawn { get; }

    public int UntendedInjuryCount { get; }

    public int TicksUntilBleedOut { get; }

    public float OwnerDistance { get; }

    public float DroneDistance { get; }

    public int ForeignClaimCount { get; }

    public bool HasForeignClaim => ForeignClaimCount > 0;
}

internal static class TendWoundedAllyUtility
{
    private const float MinRetendQualityGap = 0.0001f;
    private const float DefaultMedicalTendTargetQuality = 1f;
    private const string MedicalTendFullQualityBlacklistPrefix = "tactic.tend.medicalTend.fullQuality.";

    public static bool TrySelectTreatmentTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out TendWoundedAllyTargetInfo bestInfo
    )
    {
        bestInfo = default;
        if (context == null || spec == null || context.Map == null)
        {
            return false;
        }

        Faction referenceFaction = context.GetReferenceFaction();
        if (referenceFaction == null)
        {
            return false;
        }

        float maxCandidateDistance = spec.RuntimeParams.Tend.MaxCandidateDistanceCells;
        float maxCandidateDistanceSq = maxCandidateDistance * maxCandidateDistance;
        int selfDroneThingId = context.DroneThing?.thingIDNumber ?? -1;
        int nowTick = context.CurrentTick();
        float medicalTargetQuality = ResolveMedicalTendTargetQuality(context, spec);
        IntVec3 ownerCell = context.GetOwnerAnchorCell();
        if (!ownerCell.IsValid || !ownerCell.InBounds(context.Map))
        {
            ownerCell = context.GetDroneMapSpawnCell();
        }

        bool found = false;
        System.Collections.Generic.IReadOnlyList<Pawn> allSpawned = context.Map.mapPawns.AllPawnsSpawned;
        for (int i = 0; i < allSpawned.Count; i++)
        {
            Pawn pawn = allSpawned[i];
            if (pawn == null || DistanceSquared(ownerCell, pawn.Position) > maxCandidateDistanceSq)
            {
                continue;
            }

            if (pawn?.Faction != referenceFaction
                && (pawn?.Faction == null || pawn.Faction.RelationKindWith(referenceFaction) != FactionRelationKind.Ally))
            {
                continue;
            }

            if (!PassesCoarseCandidateFilter(context, spec, pawn, medicalTargetQuality, nowTick))
            {
                continue;
            }

            if (!TryBuildTargetInfo(
                    context,
                    spec,
                    medicalTargetQuality,
                    pawn,
                    selfDroneThingId,
                    nowTick,
                    out TendWoundedAllyTargetInfo info))
            {
                continue;
            }

            if (!found || IsBetterCandidate(info, bestInfo))
            {
                bestInfo = info;
                found = true;
            }
        }

        return found;
    }

    public static bool HasUntendedNaturallyHealingInjury(Pawn pawn)
    {
        return CountUntendedNaturallyHealingInjuries(pawn) > 0;
    }

    public static bool HasTreatmentTarget(Pawn pawn, DecisionUnitSpec spec, DroneRuntimeContext context)
    {
        return UsesMedicalTend(spec)
            ? HasMedicalTendWork(pawn, ResolveMedicalTendTargetQuality(context, spec))
            : HasUntendedNaturallyHealingInjury(pawn);
    }

    public static int CountTreatmentTargets(Pawn pawn, DecisionUnitSpec spec, DroneRuntimeContext context)
    {
        return UsesMedicalTend(spec)
            ? CountMedicalTendWork(pawn, ResolveMedicalTendTargetQuality(context, spec))
            : CountUntendedNaturallyHealingInjuries(pawn);
    }

    public static bool HasMedicalTendWork(Pawn pawn, float targetQuality)
    {
        return CountMedicalTendWork(pawn, targetQuality) > 0;
    }

    public static int CountMedicalTendWork(Pawn pawn, float targetQuality)
    {
        if (pawn?.health?.hediffSet?.hediffs == null)
        {
            return 0;
        }

        int count = 0;
        for (int i = 0; i < pawn.health.hediffSet.hediffs.Count; i++)
        {
            Hediff hediff = pawn.health.hediffSet.hediffs[i];
            if (IsMedicalUntendedTarget(hediff) || IsMedicalRetendTarget(hediff, targetQuality))
            {
                count++;
            }
        }

        return count;
    }

    public static bool HasMedicalRetendTarget(Pawn pawn, float targetQuality)
    {
        return CountMedicalRetendTargets(pawn, targetQuality) > 0;
    }

    public static int CountMedicalRetendTargets(Pawn pawn, float targetQuality)
    {
        if (pawn?.health?.hediffSet?.hediffs == null)
        {
            return 0;
        }

        int count = 0;
        for (int i = 0; i < pawn.health.hediffSet.hediffs.Count; i++)
        {
            if (IsMedicalRetendTarget(pawn.health.hediffSet.hediffs[i], targetQuality))
            {
                count++;
            }
        }

        return count;
    }

    public static bool IsMedicalRetendTarget(Hediff hediff, float targetQuality)
    {
        HediffComp_TendDuration tendComp = hediff?.TryGetComp<HediffComp_TendDuration>();
        return IsMedicalTendCondition(hediff)
            && tendComp?.IsTended == true
            && tendComp.tendQuality + MinRetendQualityGap < targetQuality;
    }

    public static bool IsMedicalUntendedTarget(Hediff hediff)
    {
        HediffComp_TendDuration tendComp = hediff?.TryGetComp<HediffComp_TendDuration>();
        return IsMedicalTendCondition(hediff)
            && hediff.TendableNow()
            && tendComp?.IsTended != true;
    }

    public static int CountUntendedNaturallyHealingInjuries(Pawn pawn)
    {
        if (pawn?.health?.hediffSet?.hediffs == null)
        {
            return 0;
        }

        int count = 0;
        for (int i = 0; i < pawn.health.hediffSet.hediffs.Count; i++)
        {
            if (pawn.health.hediffSet.hediffs[i] is Hediff_Injury injury
                && injury.CanHealNaturally()
                && injury.TendableNow())
            {
                count++;
            }
        }

        return count;
    }

    public static bool TryGetBestUntendedInjury(Pawn pawn, out Hediff_Injury bestInjury)
    {
        bestInjury = null;
        if (pawn?.health?.hediffSet?.hediffs == null)
        {
            return false;
        }

        float currentBloodLossSeverity =
            pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss)?.Severity ?? 0f;
        int bestInjuryTicksToBleedOut = int.MaxValue;
        float bestBleedRate = float.MinValue;

        for (int i = 0; i < pawn.health.hediffSet.hediffs.Count; i++)
        {
            if (pawn.health.hediffSet.hediffs[i] is not Hediff_Injury injury
                || !injury.CanHealNaturally()
                || !injury.TendableNow())
            {
                continue;
            }

            float injuryBleedRate = Mathf.Max(0f, injury.BleedRate);
            int injuryTicksToBleedOut = injuryBleedRate < 0.0001f
                ? int.MaxValue
                : (int)((1f - currentBloodLossSeverity) / injuryBleedRate * 60000f);
            if (injuryTicksToBleedOut < bestInjuryTicksToBleedOut
                || (injuryTicksToBleedOut == bestInjuryTicksToBleedOut && injuryBleedRate > bestBleedRate)
                || bestInjury == null)
            {
                bestInjury = injury;
                bestInjuryTicksToBleedOut = injuryTicksToBleedOut;
                bestBleedRate = injuryBleedRate;
            }
        }

        return bestInjury != null;
    }

    private static bool TryBuildTargetInfo(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        float medicalTargetQuality,
        Pawn pawn,
        int selfDroneThingId,
        int nowTick,
        out TendWoundedAllyTargetInfo info
    )
    {
        info = default;
        int treatmentNeedCount = UsesMedicalTend(spec)
            ? CountMedicalTendWork(pawn, medicalTargetQuality)
            : CountUntendedNaturallyHealingInjuries(pawn);
        if (treatmentNeedCount <= 0)
        {
            return false;
        }

        int ticksUntilBleedOut = HealthUtility.TicksUntilDeathDueToBloodLoss(pawn);
        int foreignClaimCount = TendWoundedAllyClaimRegistry.CountForeignClaims(
            context.Map,
            pawn.thingIDNumber,
            selfDroneThingId,
            nowTick
        );
        info = new TendWoundedAllyTargetInfo(
            pawn,
            treatmentNeedCount,
            ticksUntilBleedOut,
            HorizontalDistance(context.GetOwnerAnchorPos(), pawn.DrawPos),
            context.HorizontalDistanceToDrawPos(pawn),
            foreignClaimCount
        );
        return true;
    }

    private static bool PassesCoarseCandidateFilter(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        Pawn pawn,
        float medicalTargetQuality,
        int nowTick
    )
    {
        if (context == null || pawn == null)
        {
            return false;
        }

        if (pawn.Destroyed || pawn.Dead || !pawn.Spawned || pawn.Map != context.Map)
        {
            return false;
        }

        HediffSet hediffSet = pawn.health?.hediffSet;
        if (hediffSet == null)
        {
            return false;
        }

        if (!UsesMedicalTend(spec))
        {
            return hediffSet.HasNaturallyHealingInjury() || hediffSet.BleedRateTotal > 0.0001f;
        }

        Comp_DemoDroneRuntime runtime = context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        string blacklistKey = MedicalTendFullQualityBlacklistKey(pawn);
        if (runtime != null && runtime.IsRuntimeTickGateActive(blacklistKey, nowTick))
        {
            return false;
        }

        if (HasMedicalTendWork(pawn, medicalTargetQuality))
        {
            return true;
        }

        if (CountMedicalTendConditions(pawn) > 0)
        {
            int ticks = spec.RuntimeParams.Tend.MedicalTendFullQualityBlacklistTicks;
            runtime?.SetRuntimeTickGateUntil(blacklistKey, nowTick + ticks);
        }

        return false;
    }

    private static bool IsBetterCandidate(TendWoundedAllyTargetInfo current, TendWoundedAllyTargetInfo best)
    {
        if (current.HasForeignClaim != best.HasForeignClaim)
        {
            return !current.HasForeignClaim;
        }

        if (current.ForeignClaimCount != best.ForeignClaimCount)
        {
            return current.ForeignClaimCount < best.ForeignClaimCount;
        }

        int currentBleedSort = current.TicksUntilBleedOut == int.MaxValue ? int.MaxValue : current.TicksUntilBleedOut;
        int bestBleedSort = best.TicksUntilBleedOut == int.MaxValue ? int.MaxValue : best.TicksUntilBleedOut;
        if (currentBleedSort != bestBleedSort)
        {
            return currentBleedSort < bestBleedSort;
        }

        if (current.UntendedInjuryCount != best.UntendedInjuryCount)
        {
            return current.UntendedInjuryCount > best.UntendedInjuryCount;
        }

        if (!Mathf.Approximately(current.OwnerDistance, best.OwnerDistance))
        {
            return current.OwnerDistance < best.OwnerDistance;
        }

        return current.DroneDistance < best.DroneDistance;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static float DistanceSquared(IntVec3 a, IntVec3 b)
    {
        int dx = a.x - b.x;
        int dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private static bool UsesMedicalTend(DecisionUnitSpec spec) =>
        string.Equals(spec?.PrimaryExecuteModuleId?.Trim(), "MedicalTend", System.StringComparison.OrdinalIgnoreCase);

    private static int CountMedicalTendConditions(Pawn pawn)
    {
        if (pawn?.health?.hediffSet?.hediffs == null)
        {
            return 0;
        }

        int count = 0;
        for (int i = 0; i < pawn.health.hediffSet.hediffs.Count; i++)
        {
            if (IsMedicalTendCondition(pawn.health.hediffSet.hediffs[i]))
            {
                count++;
            }
        }

        return count;
    }

    private static float ResolveMedicalTendTargetQuality(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        ExecuteModuleConfig config =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec)?.Config;
        if (config?.parameters == null)
        {
            return DefaultMedicalTendTargetQuality;
        }

        for (int i = 0; i < config.parameters.Count; i++)
        {
            DecisionParamEntry entry = config.parameters[i];
            if (string.Equals(entry?.key?.Trim(), "module.medicalTend.targetQualityPercent", System.StringComparison.OrdinalIgnoreCase)
                && float.TryParse(entry?.value?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedPercent))
            {
                return Mathf.Clamp(parsedPercent, 80f, 150f) / 100f;
            }
        }

        for (int i = 0; i < config.parameters.Count; i++)
        {
            DecisionParamEntry entry = config.parameters[i];
            if (string.Equals(entry?.key?.Trim(), "module.medicalTend.targetQuality", System.StringComparison.OrdinalIgnoreCase)
                && float.TryParse(entry?.value?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
            {
                return Mathf.Clamp(parsed, 0.8f, 1.5f);
            }
        }

        return DefaultMedicalTendTargetQuality;
    }

    private static string MedicalTendFullQualityBlacklistKey(Pawn pawn) =>
        MedicalTendFullQualityBlacklistPrefix + (pawn?.thingIDNumber ?? -1).ToString(CultureInfo.InvariantCulture);

    private static bool IsMedicalTendCondition(Hediff hediff)
    {
        if (hediff == null || hediff.def == null)
        {
            return false;
        }

        if (hediff is Hediff_Injury injury)
        {
            return injury.CanHealNaturally();
        }

        return hediff.def.tendable
            && hediff.TryGetComp<HediffComp_Immunizable>() != null
            && !IsExcludedCumulativeTreatmentCondition(hediff);
    }

    private static bool IsExcludedCumulativeTreatmentCondition(Hediff hediff)
    {
        string defName = hediff?.def?.defName;
        return string.Equals(defName, "GutWorms", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(defName, "MuscleParasites", System.StringComparison.OrdinalIgnoreCase);
    }
}
