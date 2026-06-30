using System;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

/// <summary>
/// 璺熸墦锛氬涓绘墜鍔ㄧ洰鏍囨垨 Job 鐒︾偣鍦ㄦ帴鎴樿寖鍥村唴鏃堕€変腑锛岃繘锟?<see cref="Sessions.OwnerFollowTacticSession"/>锟?
/// </summary>
/// <remarks>娉ㄥ唽 Id 锟?<c>OwnerFollowAttack</c>锟?/remarks>
internal sealed class OwnerFollowAttackTacticModule : IDroneTacticModule
{
    /// <inheritdoc />
    public string Id => "OwnerFollowAttack";

    /// <inheritdoc />
    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Predicate<Pawn> targetFilter = ExecuteModuleTargetFilterUtility.Resolve(context, spec);
        return OwnerFollowCombatTargets.TryResolveOwnerFollowAttackTarget(
            context,
            spec,
            AutoSeekAnchorQueryKind.AutoSeekEvaluate,
            out _,
            out _,
            targetFilter: targetFilter
        )
            ? spec.Tier
            : 0;
    }

    /// <inheritdoc />
    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Predicate<Pawn> targetFilter = ExecuteModuleTargetFilterUtility.Resolve(context, spec);
        if (!OwnerFollowCombatTargets.TryResolveOwnerFollowAttackTarget(
                context,
                spec,
                AutoSeekAnchorQueryKind.AutoSeekEvaluate,
                out Pawn resolved,
                out AutoSeekAnchorQueryResult query,
                targetFilter: targetFilter
            ))
        {
            return null;
        }

        context.TempTarget = resolved;
        return new OwnerFollowTacticSession(spec, resolved, query.AnchorCell, targetFilter);
    }
}
