using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Apparels;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal readonly struct PersonalShieldTargetInfo
{
    public PersonalShieldTargetInfo(
        Pawn pawn,
        bool isOwner,
        bool isDowned,
        float ownerDistance,
        float droneDistance,
        int foreignClaimCount
    )
    {
        Pawn = pawn;
        IsOwner = isOwner;
        IsDowned = isDowned;
        OwnerDistance = ownerDistance;
        DroneDistance = droneDistance;
        ForeignClaimCount = foreignClaimCount;
    }

    public Pawn Pawn { get; }

    public bool IsOwner { get; }

    public bool IsDowned { get; }

    public float OwnerDistance { get; }

    public float DroneDistance { get; }

    public int ForeignClaimCount { get; }

    public bool HasForeignClaim => ForeignClaimCount > 0;
}

internal static class PersonalShieldUtility
{
    public static bool TrySelectUnclaimedShieldTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out PersonalShieldTargetInfo bestInfo
    )
    {
        return TrySelectShieldTarget(context, spec, requireUnclaimedTarget: true, requireDownedTarget: false, out bestInfo);
    }

    public static bool TrySelectUnclaimedDownedShieldTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out PersonalShieldTargetInfo bestInfo
    )
    {
        return TrySelectShieldTarget(context, spec, requireUnclaimedTarget: true, requireDownedTarget: true, out bestInfo);
    }

    public static bool TrySelectShieldTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out PersonalShieldTargetInfo bestInfo
    )
    {
        return TrySelectShieldTarget(context, spec, requireUnclaimedTarget: false, requireDownedTarget: false, out bestInfo);
    }

    private static bool TrySelectShieldTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        bool requireUnclaimedTarget,
        bool requireDownedTarget,
        out PersonalShieldTargetInfo bestInfo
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

        DecisionUnitPersonalShieldRuntimeParams shield = spec.RuntimeParams.PersonalShield;
        float maxCandidateDistance = shield.MaxCandidateDistanceCells;
        float maxCandidateDistanceSq = maxCandidateDistance * maxCandidateDistance;
        bool sameFactionOnly = shield.SameFactionOnly;
        bool prioritizeDownedTargets = shield.PrioritizeDownedTargets;
        bool excludePsylinkTargets = ShouldExcludePsylinkTargets(context, spec);
        int selfDroneThingId = context.DroneThing?.thingIDNumber ?? -1;
        int nowTick = context.CurrentTick();
        IntVec3 ownerCell = context.GetOwnerAnchorCell();
        if (!ownerCell.IsValid || !ownerCell.InBounds(context.Map))
        {
            ownerCell = context.GetDroneMapSpawnCell();
        }

        bool found = false;
        Pawn ownerPawn = context.OwnerPawn;
        if (ownerPawn != null
            && TryBuildTargetInfo(
                context,
                ownerPawn,
                true,
                selfDroneThingId,
                nowTick,
                requireUnclaimedTarget,
                requireDownedTarget,
                sameFactionOnly,
                excludePsylinkTargets,
                out PersonalShieldTargetInfo ownerInfo))
        {
            bestInfo = ownerInfo;
            found = true;
        }

        System.Collections.Generic.IReadOnlyList<Pawn> allSpawned = context.Map.mapPawns.AllPawnsSpawned;
        for (int i = 0; i < allSpawned.Count; i++)
        {
            Pawn pawn = allSpawned[i];
            if (pawn == null || pawn == ownerPawn || DistanceSquared(ownerCell, pawn.Position) > maxCandidateDistanceSq)
            {
                continue;
            }

            if (!TryBuildTargetInfo(
                    context,
                    pawn,
                    false,
                    selfDroneThingId,
                    nowTick,
                    requireUnclaimedTarget,
                    requireDownedTarget,
                    sameFactionOnly,
                    excludePsylinkTargets,
                    out PersonalShieldTargetInfo info))
            {
                continue;
            }

            if (bestInfo.Pawn == null || IsBetterCandidate(info, bestInfo, prioritizeDownedTargets))
            {
                bestInfo = info;
                found = true;
            }
        }

        return found;
    }

    public static bool HasActivePersonalShield(Pawn pawn)
    {
        return pawn?.health?.hediffSet?.GetFirstHediffOfDef(Defof_MEXY.MEXY_DronePersonalShield) != null;
    }

    public static int GetPersonalShieldRemainingTicks(Pawn pawn)
    {
        Hediff shield = pawn?.health?.hediffSet?.GetFirstHediffOfDef(Defof_MEXY.MEXY_DronePersonalShield);
        return shield?.TryGetComp<HediffComp_Disappears>()?.ticksToDisappear ?? 0;
    }

    private static bool TryBuildTargetInfo(
        DroneRuntimeContext context,
        Pawn pawn,
        bool isOwner,
        int selfDroneThingId,
        int nowTick,
        bool requireUnclaimedTarget,
        bool requireDownedTarget,
        bool sameFactionOnly,
        bool excludePsylinkTargets,
        out PersonalShieldTargetInfo info
    )
    {
        info = default;
        if (!PassesCoarseCandidateFilter(context, pawn, sameFactionOnly)
            || requireDownedTarget && !pawn.Downed
            || excludePsylinkTargets && pawn.GetPsylinkLevel() > 0
            || HasActivePersonalShield(pawn)
            || HasShieldCore(pawn))
        {
            return false;
        }

        int foreignClaimCount = PersonalShieldClaimRegistry.CountForeignClaims(
            context.Map,
            pawn.thingIDNumber,
            selfDroneThingId,
            nowTick
        );
        if (requireUnclaimedTarget && foreignClaimCount > 0)
        {
            return false;
        }

        info = new PersonalShieldTargetInfo(
            pawn,
            isOwner,
            pawn.Downed,
            HorizontalDistance(context.GetOwnerAnchorPos(), pawn.DrawPos),
            context.HorizontalDistanceToDrawPos(pawn),
            foreignClaimCount
        );
        return true;
    }

    private static bool PassesCoarseCandidateFilter(DroneRuntimeContext context, Pawn pawn, bool sameFactionOnly)
    {
        if (context == null || pawn == null || !context.IsPawnAttackable(pawn))
        {
            return false;
        }

        Faction refFaction = context.GetReferenceFaction();
        if (refFaction == null || pawn.HostileTo(refFaction))
        {
            return false;
        }

        return !sameFactionOnly || pawn.Faction == refFaction;
    }

    private static bool HasShieldCore(Pawn pawn)
    {
        if (pawn?.apparel?.WornApparel == null)
        {
            return false;
        }

        for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
        {
            if (pawn.apparel.WornApparel[i].TryGetComp<ShieldCore_Main_CompShield>() != null)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBetterCandidate(PersonalShieldTargetInfo current, PersonalShieldTargetInfo best, bool prioritizeDownedTargets)
    {
        if (current.HasForeignClaim != best.HasForeignClaim)
        {
            return !current.HasForeignClaim;
        }

        if (prioritizeDownedTargets && current.IsDowned != best.IsDowned)
        {
            return current.IsDowned;
        }

        if (current.IsOwner != best.IsOwner)
        {
            return current.IsOwner;
        }

        if (current.ForeignClaimCount != best.ForeignClaimCount)
        {
            return current.ForeignClaimCount < best.ForeignClaimCount;
        }

        if (!Mathf.Approximately(current.OwnerDistance, best.OwnerDistance))
        {
            return current.OwnerDistance < best.OwnerDistance;
        }

        return current.DroneDistance < best.DroneDistance;
    }

    private static bool ShouldExcludePsylinkTargets(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        ExecuteModuleConfig config =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec)?.Config;
        if (!GetModuleBool(
                config,
                PersonalShieldExecuteModule.PsychicShroudEnabledParamKey,
                false))
        {
            return false;
        }

        return !GetModuleBool(
            config,
            PersonalShieldExecuteModule.AllowPsylinkTargetWithPsychicShroudParamKey,
            false
        );
    }

    private static bool GetModuleBool(ExecuteModuleConfig config, string key, bool defaultValue)
    {
        if (config?.parameters == null || string.IsNullOrWhiteSpace(key))
        {
            return defaultValue;
        }

        for (int i = 0; i < config.parameters.Count; i++)
        {
            DecisionParamEntry entry = config.parameters[i];
            if (string.Equals(entry?.key?.Trim(), key, System.StringComparison.OrdinalIgnoreCase)
                && bool.TryParse(entry.value?.Trim(), out bool parsed))
            {
                return parsed;
            }
        }

        return defaultValue;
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
}
