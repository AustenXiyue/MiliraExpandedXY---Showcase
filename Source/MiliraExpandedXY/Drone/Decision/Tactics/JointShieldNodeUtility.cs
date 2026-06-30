using System.Collections.Generic;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Demo;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal static class JointShieldNodeUtility
{
    public static bool TryResolveDrone(Map map, int droneThingId, out ThingWithComps drone)
    {
        drone = null;
        if (map?.listerThings?.AllThings == null || droneThingId <= 0)
        {
            return false;
        }

        for (int i = 0; i < map.listerThings.AllThings.Count; i++)
        {
            Thing thing = map.listerThings.AllThings[i];
            if (thing is ThingWithComps withComps
                && withComps.thingIDNumber == droneThingId
                && !withComps.Destroyed)
            {
                drone = withComps;
                return true;
            }
        }

        return false;
    }

    public static bool TryResolveNode(Map map, int nodeId, out Comp_JointShieldNode node)
    {
        return JointShieldNodeRegistry.TryResolveNode(map, nodeId, out node);
    }

    public static bool TryFindBestNodeForOwnerWindow(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out Comp_JointShieldNode bestNode,
        bool preferLowMemberCount = false
    )
    {
        bestNode = null;
        if (context?.Map == null || context.OwnerPawn == null)
        {
            return false;
        }

        int ownerPawnId = context.OwnerPawn.thingIDNumber;
        IntVec3 ownerCell = context.GetOwnerAnchorCell();
        float maxCandidateDistance = spec == null ? 50f : spec.RuntimeParams.ShieldNode.MaxCandidateDistanceCells;
        float maxCandidateDistanceSq = maxCandidateDistance * maxCandidateDistance;
        List<Comp_JointShieldNode> nodes = JointShieldNodeRegistry.GetActiveNodes(context.Map);

        for (int i = 0; i < nodes.Count; i++)
        {
            Comp_JointShieldNode node = nodes[i];
            if (!IsCandidateForOwner(node, ownerPawnId)
                || node.IsFull
                || !node.CanAcceptSupport
                || HorizontalDistanceSquared(ownerCell, node.parent.Position) > maxCandidateDistanceSq)
            {
                continue;
            }

            if (bestNode == null || IsBetterByOwnerWindowPreference(ownerCell, node, bestNode, preferLowMemberCount))
            {
                bestNode = node;
            }
        }

        return bestNode != null;
    }

    public static bool TryFindBestCoveringNode(
        Map map,
        IntVec3 targetCell,
        int ownerPawnThingId,
        float maxCandidateDistanceCells,
        float maxRadiusCells,
        out Comp_JointShieldNode bestNode
    )
    {
        bestNode = null;
        if (map == null || !targetCell.IsValid)
        {
            return false;
        }

        float queryRadius = Mathf.Max(0f, Mathf.Max(maxCandidateDistanceCells, maxRadiusCells));
        float queryRadiusSq = queryRadius * queryRadius;
        List<Comp_JointShieldNode> nodes = JointShieldNodeRegistry.GetActiveNodes(map);

        for (int i = 0; i < nodes.Count; i++)
        {
            Comp_JointShieldNode node = nodes[i];
            if (!IsCandidateForOwner(node, ownerPawnThingId)
                || HorizontalDistanceSquared(targetCell, node.parent.Position) > queryRadiusSq
                || !node.CoversCell(targetCell))
            {
                continue;
            }

            if (bestNode == null || IsBetterByCellDistance(targetCell, node, bestNode))
            {
                bestNode = node;
            }
        }

        return bestNode != null;
    }

    public static bool TryFindBestCoveringNodeForImpact(
        Map map,
        IntVec3 targetCell,
        float maxCandidateDistanceCells,
        float maxRadiusCells,
        out Comp_JointShieldNode bestNode
    )
    {
        bestNode = null;
        if (map == null || !targetCell.IsValid)
        {
            return false;
        }

        float queryRadius = Mathf.Max(0f, Mathf.Max(maxCandidateDistanceCells, maxRadiusCells));
        float queryRadiusSq = queryRadius * queryRadius;
        List<Comp_JointShieldNode> nodes = JointShieldNodeRegistry.GetActiveNodes(map);

        for (int i = 0; i < nodes.Count; i++)
        {
            Comp_JointShieldNode node = nodes[i];
            if (HorizontalDistanceSquared(targetCell, node.parent.Position) > queryRadiusSq
                || !node.CoversCell(targetCell))
            {
                continue;
            }

            if (bestNode == null || IsBetterByCellDistance(targetCell, node, bestNode))
            {
                bestNode = node;
            }
        }

        return bestNode != null;
    }

    public static bool IsCandidateForOwner(Comp_JointShieldNode node, int ownerPawnThingId)
    {
        return node != null
            && ownerPawnThingId > 0
            && node.OwnerPawnThingId == ownerPawnThingId
            && node.parent != null
            && !node.parent.Destroyed;
    }

    public static bool IsShieldNodeProjectionDrone(Thing thing, bool requireManualTactic)
    {
        Comp_DemoDroneRuntime runtime = thing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime == null)
        {
            return false;
        }

        return requireManualTactic
            ? runtime.HasManualShieldNodeProjectionDecisionUnit()
            : runtime.HasShieldNodeProjectionDecisionUnit();
    }

    private static bool IsBetterByCellDistance(IntVec3 targetCell, Comp_JointShieldNode current, Comp_JointShieldNode best)
    {
        float currentDist = HorizontalDistanceSquared(targetCell, current.parent.Position);
        float bestDist = HorizontalDistanceSquared(targetCell, best.parent.Position);
        if (!Mathf.Approximately(currentDist, bestDist))
        {
            return currentDist < bestDist;
        }

        if (current.StableSequence != best.StableSequence)
        {
            return current.StableSequence < best.StableSequence;
        }

        int currentZeroDist = current.parent.Position.x * current.parent.Position.x + current.parent.Position.z * current.parent.Position.z;
        int bestZeroDist = best.parent.Position.x * best.parent.Position.x + best.parent.Position.z * best.parent.Position.z;
        return currentZeroDist < bestZeroDist;
    }

    private static bool IsBetterByOwnerWindowPreference(
        IntVec3 targetCell,
        Comp_JointShieldNode current,
        Comp_JointShieldNode best,
        bool preferLowMemberCount
    )
    {
        if (!preferLowMemberCount)
        {
            return IsBetterByCellDistance(targetCell, current, best);
        }

        float currentFill = current.MaxMembers > 0 ? current.MemberCount / (float)current.MaxMembers : 1f;
        float bestFill = best.MaxMembers > 0 ? best.MemberCount / (float)best.MaxMembers : 1f;
        if (!Mathf.Approximately(currentFill, bestFill))
        {
            return currentFill < bestFill;
        }

        if (current.MemberCount != best.MemberCount)
        {
            return current.MemberCount < best.MemberCount;
        }

        return IsBetterByCellDistance(targetCell, current, best);
    }

    private static float HorizontalDistanceSquared(IntVec3 a, IntVec3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }
}
