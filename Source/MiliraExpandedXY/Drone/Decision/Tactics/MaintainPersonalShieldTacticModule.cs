using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using UnityEngine;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal sealed class MaintainPersonalShieldTacticModule : IDroneTacticModule
{
    public string Id => "MaintainPersonalShield";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (!PersonalShieldUtility.TrySelectUnclaimedShieldTarget(context, spec, out _))
        {
            return 0;
        }
        
        return spec.Tier;
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (!PersonalShieldUtility.TrySelectUnclaimedShieldTarget(context, spec, out PersonalShieldTargetInfo bestInfo))
        {
            return null;
        }

        return new MaintainPersonalShieldTacticSession(spec, bestInfo.Pawn);
    }
}
