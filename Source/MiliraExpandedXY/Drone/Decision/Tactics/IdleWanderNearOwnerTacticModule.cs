using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

/// <summary>
/// 待机游荡：扫描体存在时作为兜底战术，启动 <see cref="Sessions.IdleWanderTacticSession"/>。
/// </summary>
/// <remarks>注册 Id 为 <c>IdleWanderNearOwner</c>。</remarks>
internal sealed class IdleWanderNearOwnerTacticModule : IDroneTacticModule
{
    /// <inheritdoc />
    public string Id => "IdleWanderNearOwner";

    /// <inheritdoc />
    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        return context?.GetScannerThing() != null ? spec.Tier : 0;
    }

    /// <inheritdoc />
    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        return context?.GetScannerThing() != null
            ? new IdleWanderTacticSession()
            : null;
    }
}
