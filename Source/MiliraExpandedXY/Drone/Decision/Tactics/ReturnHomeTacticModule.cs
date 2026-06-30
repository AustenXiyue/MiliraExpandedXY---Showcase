using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using MiliraExpandedXY.Drone.Demo;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal sealed class ReturnHomeTacticModule : IDroneTacticModule
{
    public string Id => "ReturnHome";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime == null)
        {
            return 0;
        }

        if (runtime.IsReturnHomeDespawnActive)
        {
            return int.MaxValue;
        }

        return runtime.HasPendingReturnHomeRequest || runtime.IsReturnHomeActive ? spec.Tier : 0;
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime == null
            || !runtime.TryPeekReturnHomeRequest(
                out int carrierId,
                out bool forced,
                out bool hasAnchorOffset,
                out Vector3 anchorOffset
            ))
        {
            return null;
        }

        return new ReturnHomeTacticSession(spec, carrierId, forced, hasAnchorOffset, anchorOffset);
    }
}
