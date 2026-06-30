using System.Collections.Generic;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal sealed class SustainedPierceTacticModule : IDroneTacticModule
{
    public string Id => "SustainedPierce";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        return TryResolveTarget(context, spec, out _, useTargetOccupancy: false) ? spec.Tier : 0;
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (!TryResolveTarget(context, spec, out Pawn target))
        {
            return null;
        }

        context.TempTarget = target;
        return new SustainedPierceTacticSession(spec, target);
    }

    internal static bool TryResolveTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out Pawn target,
        bool useTargetOccupancy = true
    )
    {
        target = null;
        if (context == null || spec == null)
        {
            return false;
        }

        DecisionUnitSustainedPierceRuntimeParams sustainedPierce = spec.RuntimeParams.SustainedPierce;
        List<Pawn> candidates = CombatThreatQueries.GetHostilesInWindowSortedByOwnerDistance(
            context,
            sustainedPierce.MaxOwnerCellsFromAnchor,
            sustainedPierce.RequireOwnerLineOfSight
        );
        if (!useTargetOccupancy)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                Pawn candidate = candidates[i];
                if (candidate?.Downed != true)
                {
                    target = candidate;
                    return true;
                }
            }

            return false;
        }

        float allowance = DroneTargetOccupancyUtility.ResolveAllowance(context, spec);
        for (int i = 0; i < candidates.Count; i++)
        {
            Pawn candidate = candidates[i];
            if (candidate?.Downed == true)
            {
                continue;
            }

            if (DroneTargetOccupancyUtility.GetOccupiedScore(context, candidate) <= allowance)
            {
                target = candidate;
                return true;
            }
        }

        float bestScore = float.MaxValue;
        for (int i = 0; i < candidates.Count; i++)
        {
            Pawn candidate = candidates[i];
            if (candidate?.Downed == true)
            {
                continue;
            }

            float score = DroneTargetOccupancyUtility.GetOccupiedScore(context, candidate);
            if (target == null || score < bestScore - 0.0001f)
            {
                target = candidate;
                bestScore = score;
            }
        }

        return target != null;
    }
}
