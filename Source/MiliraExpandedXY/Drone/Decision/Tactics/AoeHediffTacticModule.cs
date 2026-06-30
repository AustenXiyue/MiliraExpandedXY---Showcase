using System.Collections.Generic;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal readonly struct AoeHediffTargetInfo
{
    public AoeHediffTargetInfo(Pawn centerPawn, int eligibleCount, float ownerDistance)
    {
        CenterPawn = centerPawn;
        EligibleCount = eligibleCount;
        OwnerDistance = ownerDistance;
    }

    public Pawn CenterPawn { get; }

    public int EligibleCount { get; }

    public float OwnerDistance { get; }
}

internal sealed class AoeHediffTacticModule : IDroneTacticModule
{
    public string Id => "AoeHediff";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        return AoeHediffTargetingUtility.TrySelectBestTarget(context, spec, out _)
            ? spec.Tier
            : 0;
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        return AoeHediffTargetingUtility.TrySelectBestTarget(context, spec, out AoeHediffTargetInfo bestInfo)
            ? new AoeHediffTacticSession(spec, bestInfo.CenterPawn, bestInfo.EligibleCount)
            : null;
    }
}

internal static class AoeHediffTargetingUtility
{
    private const float MaxCandidateDistanceCells = 50f;
    private const int MaxCandidates = 128;
    private static readonly List<Pawn> Candidates = new(128);

    public static bool TrySelectBestTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out AoeHediffTargetInfo bestInfo
    )
    {
        bestInfo = default;
        ExecuteModuleInstance executeModule =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec);
        if (context?.Map == null || spec == null || executeModule?.Config == null)
        {
            return false;
        }

        int nowTick = context.CurrentTick();
        if (nowTick < executeModule.NextExecuteTick)
        {
            return false;
        }

        AoeHediffSettings settings = AoeHediffSettings.FromConfig(executeModule.Config);
        if (settings.HediffDef == null || settings.ApplySeverity <= 0f || settings.AoeRadiusCells <= 0f)
        {
            return false;
        }

        Faction referenceFaction = context.GetReferenceFaction();
        float maxCandidateDistanceSq = MaxCandidateDistanceCells * MaxCandidateDistanceCells;
        if (referenceFaction == null)
        {
            return false;
        }

        IntVec3 ownerCell = context.GetOwnerAnchorCell();
        if (!ownerCell.IsValid || !ownerCell.InBounds(context.Map))
        {
            ownerCell = context.GetDroneMapSpawnCell();
        }

        if (!ownerCell.IsValid || !ownerCell.InBounds(context.Map))
        {
            return false;
        }

        Candidates.Clear();
        IReadOnlyList<Pawn> allSpawned = context.Map.mapPawns.AllPawnsSpawned;
        for (int i = 0; i < allSpawned.Count; i++)
        {
            Pawn pawn = allSpawned[i];
            if (pawn == null
                || DistanceSquared(ownerCell, pawn.Position) > maxCandidateDistanceSq
                || !context.IsPawnAttackable(pawn)
                || !pawn.HostileTo(referenceFaction))
            {
                continue;
            }

            Candidates.Add(pawn);
        }

        if (Candidates.Count == 0)
        {
            return false;
        }

        if (Candidates.Count > MaxCandidates)
        {
            Candidates.Sort((left, right) =>
                DistanceSquared(ownerCell, left.Position).CompareTo(DistanceSquared(ownerCell, right.Position)));
            Candidates.RemoveRange(MaxCandidates, Candidates.Count - MaxCandidates);
        }

        bool found = false;
        for (int i = 0; i < Candidates.Count; i++)
        {
            Pawn centerPawn = Candidates[i];
            int eligibleCount = 0;
            float radiusSq = settings.AoeRadiusCells * settings.AoeRadiusCells;
            for (int j = 0; j < Candidates.Count; j++)
            {
                Pawn candidate = Candidates[j];
                if (DistanceSquared(centerPawn.Position, candidate.Position) > radiusSq
                    || !settings.IsEligible(candidate, out _))
                {
                    continue;
                }

                eligibleCount++;
            }

            if (eligibleCount <= 0)
            {
                continue;
            }

            AoeHediffTargetInfo info = new(
                centerPawn,
                eligibleCount,
                DistanceSquared(ownerCell, centerPawn.Position)
            );
            if (!found || IsBetterCandidate(info, bestInfo))
            {
                bestInfo = info;
                found = true;
            }
        }

        return found;
    }

    private static bool IsBetterCandidate(
        AoeHediffTargetInfo current,
        AoeHediffTargetInfo best
    )
    {
        if (current.EligibleCount != best.EligibleCount)
        {
            return current.EligibleCount > best.EligibleCount;
        }

        return current.OwnerDistance < best.OwnerDistance;
    }

    private static float DistanceSquared(IntVec3 left, IntVec3 right)
    {
        int dx = left.x - right.x;
        int dz = left.z - right.z;
        return dx * dx + dz * dz;
    }
}
