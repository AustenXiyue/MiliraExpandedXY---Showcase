using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.Tactics.Planning;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

/// <summary>
/// 自动热值穿刺：�?owner 附近选取最高热格，规划一次穿刺线段，先飞到沿 -T 方向、距�?capped 的预备点停稳（必要时收束到边�?margin），
/// 随后以预备点为约束重算穿刺起终点并执行加速穿刺�?
/// </summary>
/// <remarks>
/// 冷却与重试存放于 <see cref="Comp_DemoDroneRuntime"/> 的运行时字段，避免每 tick 反复建会话�?
/// </remarks>
internal sealed class AutoPierceRunTactic : IDroneTacticModule
{
    public const string CooldownTickGateKey = "tactic.AutoPierceRun.cooldown";

    public string Id => "AutoPierceRun";

    private static DistanceClusterPiercePlanner.PlannerParams BuildPlannerParams(DecisionUnitSpec spec)
    {
        DecisionUnitPierceRuntimeParams pierce = spec.RuntimeParams.Pierce;
        return new DistanceClusterPiercePlanner.PlannerParams(
            pierce.CandidateRadiusCells,
            pierce.MaxHostilesInWindow,
            pierce.ClusterLinkDistCells,
            pierce.MinClusterSize,
            pierce.CorridorWidthCells,
            pierce.CorridorDirectionCount,
            pierce.CorridorOffsetSteps,
            pierce.TopExecutableCandidates,
            pierce.MaxDistCells,
            pierce.PrepDistanceCells,
            pierce.AfterDistanceCells
        );
    }

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (context == null || spec == null)
        {
            return 0;
        }

        Map map = context.Map;
        if (map == null)
        {
            return 0;
        }

        Faction referenceFaction = context.OwnerThing?.Faction ?? context.GetReferenceFaction();
        if (referenceFaction == null)
        {
            return 0;
        }

        Comp_DemoDroneRuntime comp = context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        int now = context.CurrentTick();
        if (comp != null && comp.IsRuntimeTickGateActive(CooldownTickGateKey, now))
        {
            return 0;
        }

        DistanceClusterPiercePlanner.PlannerParams plannerParams = BuildPlannerParams(spec);
        return DistanceClusterPiercePlanner.HasViableCluster(
            map,
            referenceFaction,
            context.GetOwnerAnchorCell(),
            context.GetOwnerAnchorPos(),
            plannerParams,
            out _)
            ? spec.Tier
            : 0;
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (context == null || spec == null)
        {
            return null;
        }

        Comp_DemoDroneRuntime comp = context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        int now = context.CurrentTick();
        if (comp != null && comp.IsRuntimeTickGateActive(CooldownTickGateKey, now))
        {
            return null;
        }

        return new AutoPierceRunSession(spec);
    }

}

