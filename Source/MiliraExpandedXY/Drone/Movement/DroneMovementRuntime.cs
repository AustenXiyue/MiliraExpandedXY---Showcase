using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using MiliraExpandedXY.Drone.Movement.Policies;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Movement;

/// <summary>
/// 无人机视觉/逻辑飞行运行时：每 tick 求解水平位移、偏航、滚转与悬停表现，
/// 并执行路径节点序列或单点 <see cref="FlightCommand"/>。
/// </summary>
/// <remarks>
/// 由 <see cref="DroneRuntimeContext"/> 构造；<see cref="Demo.Comp_DemoDroneRuntime"/> 调用 <see cref="StepVisualFlight"/>；
/// 战术会话调用 <see cref="ApplyPathPlan"/>、<see cref="ApplyFlightCommand"/> 等。
/// </remarks>
public sealed class DroneMovementRuntime
{
    /// <summary>滞后跟随锚点时的默认延迟 tick 数。</summary>
    public const int DefaultFollowDelayTicks = 15;

    private const float TicksPerSecond = 60f;
    private const float TickDeltaSeconds = 1f / TicksPerSecond;
    private const float Tau = Mathf.PI * 2f;

    private readonly ICombatFacingQuery _facing;
    private readonly IDroneMovementTickHost _host;

    private Vector3 acceptedFollowAnchorPos;
    private Vector3 observedFollowAnchorPos;
    private int observedAnchorTick;
    private bool followAnchorInitialized;
    private bool visualInitialized;
    private bool hoverBobbingInitialized;
    private float currentYawDeg;
    private float hoverZBobPhase;
    private float hoverZBobSpeedMultiplier = 1f;
    private float hoverXBobPhase;
    private float hoverXBobSpeedMultiplier = 1f;
    private FlightCommand activeFlightCommand = FlightCommand.None;
    private FlightKinematicsProfile activeFlightProfile;
    private DroneFlightStrategy activeFlightStrategy = DroneFlightStrategy.Default.Clone();
    private DroneYawBasisPolicy activeYawBasisPolicy = DroneYawBasisPolicy.HoldCurrent;
    private Vector3 lastCommandTargetPos;
    private bool hasLastCommandTargetPos;
    private Vector3 estimatedTargetVelocity;
    private bool hasEstimatedTargetVelocity;
    private int lastMobilityModeSwitchTick = -99999;
    private bool directionalEntryActive;
    private int directionalEntryStartedTick = -1;
    private string lastFacingYawSource = "None";
    private float lastResolvedFacingYaw;
    private string lastDirectionalSpeedConstraintSource = "None";
    private DronePathPlan activePathPlan;
    private int activePathIndex;
    private DronePathPlan followCommandBackingPlan;
    private bool pathAdvanceOnReach;
    private IDroneSegmentPolicy activeSegmentPolicy = new DefaultSegmentPolicy();
    /// <summary>当前节点几何到达后、满足 <see cref="DronePathNode.MinHoldTicksAfterReach"/> 前的解禁 tick；-1 表示未在停留。</summary>
    private int pathNodeHoldUntilTick = -1;

    /// <summary>
    /// 注入战斗朝向查询与 tick 宿主；初始飞控剖面取 <see cref="ProfileTestSettingStorage.LiveDefault"/>。
    /// </summary>
    public DroneMovementRuntime(ICombatFacingQuery facing, IDroneMovementTickHost host)
    {
        _facing = facing ?? throw new ArgumentNullException(nameof(facing));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        activeFlightProfile = ProfileTestSettingStorage.LiveDefault;
    }

    /// <summary>逻辑/绘制用的世界位置（含高度表现）。</summary>
    public Vector3 VisualPos { get; private set; }

    /// <summary>当前水平 + 垂向速度（世界系）。</summary>
    public Vector3 Velocity { get; private set; }

    /// <summary>飞控当前追逐的目标点（水平引导）。</summary>
    public Vector3 DesiredPos { get; private set; }

    /// <summary>期望机头偏航（度）。</summary>
    public float DesiredYaw { get; private set; }

    /// <summary>横滚角（度），用于绘制倾斜。</summary>
    public float BankRoll { get; private set; }

    /// <summary>水平面速度模长（cells/s 量级）。</summary>
    public float VisualSpeed => new Vector2(Velocity.x, Velocity.z).magnitude;

    /// <summary>是否存在有效移动/路径目标。</summary>
    public bool HasMovementTarget { get; private set; }

    /// <summary>是否处于非静止水平运动（阈值由内部判定）。</summary>
    public bool IsMoving { get; private set; }

    /// <summary>当前机动范式：Omni 或 Directional。</summary>
    public DroneMobilityMode CurrentMobilityMode { get; private set; } = DroneMobilityMode.Omni;

    /// <summary>当前帧用于引导的锚点世界坐标。</summary>
    public Vector3 TargetAnchorPos { get; private set; }

    /// <summary>本次位移段的起始位置快照。</summary>
    public Vector3 MoveStartPos { get; private set; }

    /// <summary>当前活动 <see cref="FlightKinematicsProfile.ProfileId"/>。</summary>
    public string ActiveProfileId => activeFlightProfile?.ProfileId ?? "None";

    /// <summary>当前策略下的偏航基准策略。</summary>
    public DroneYawBasisPolicy ActiveYawBasisPolicy => activeYawBasisPolicy;

    /// <summary>当前 <see cref="FlightCommand.DebugKind"/> 或等价标签。</summary>
    public string ActiveCommandKind => activeFlightCommand?.DebugKind ?? "None";

    /// <summary>调试：Omni 求解距离误差。</summary>
    public float LastDistanceError { get; private set; }

    /// <summary>调试：相对目标速度误差。</summary>
    public float LastSpeedError { get; private set; }

    /// <summary>调试：制动项贡献。</summary>
    public float LastBrakeTerm { get; private set; }

    /// <summary>是否处于到点吸附/死区（等价于 <see cref="LastSnapApplied"/>）。</summary>
    public bool InArrivalDeadzone => LastSnapApplied;

    /// <summary>调试：目标水平速度。</summary>
    public float LastTargetSpeed { get; private set; }

    /// <summary>调试：相对目标速度大小。</summary>
    public float LastRelativeSpeed { get; private set; }

    /// <summary>调试：弹簧加速度模长。</summary>
    public float LastSpringAccel { get; private set; }

    /// <summary>调试：阻尼/阻力加速度模长。</summary>
    public float LastDragAccel { get; private set; }

    /// <summary>调试：Omni 弹簧角频率（归一化采样）。</summary>
    public float LastSpringOmega { get; private set; }

    /// <summary>调试：阻尼比。</summary>
    public float LastSpringDampingRatio { get; private set; }

    /// <summary>调试：线性阻力系数采样。</summary>
    public float LastSpringLinearDrag { get; private set; }

    /// <summary>调试：本 tick 是否应用了到点吸附。</summary>
    public bool LastSnapApplied { get; private set; }

    /// <summary>估计的目标速度（用于相对阻尼等）。</summary>
    public Vector3 EstimatedTargetVelocity => estimatedTargetVelocity;

    /// <summary>调试：最近一次 Omni/Directional 切换原因文本。</summary>
    public string LastModeDecisionReason { get; private set; } = "Init";

    /// <summary>调试：模式决策时与目标距离。</summary>
    public float LastModeDecisionDistance { get; private set; }

    /// <summary>调试：Omni 到达 ETA（tick 估计）。</summary>
    public float LastModeDecisionEtaOmniTicks { get; private set; }

    /// <summary>调试：Directional 每 tick 转弯率上限。</summary>
    public float LastDirectionalTurnRateDegPerTick { get; private set; }

    public float LastYawDeltaAppliedDeg { get; private set; }

    /// <summary>调试：机头与目标方位差。</summary>
    public float LastDirectionalAngleToTargetDeg { get; private set; }

    /// <summary>调试：预测制动距离（格）。</summary>
    public float LastBrakingDistanceEstimateCells { get; private set; }

    /// <summary>调试：本 tick 是否处于路径限速制动。</summary>
    public bool LastBrakingApplied { get; private set; }

    /// <summary>调试：合并后的加速度尺度。</summary>
    public float LastUnifiedAccel { get; private set; }

    public float LastSpeedDelta { get; private set; }

    public Vector3 LastVelocityDelta { get; private set; }

    /// <summary>是否处于 Directional 入口过渡态。</summary>
    public bool DirectionalEntryActive => directionalEntryActive;

    /// <summary>调试：退出入口态原因。</summary>
    public string LastDirectionalEntryExitReason { get; private set; } = "None";

    /// <summary>调试：入口态已持续 tick。</summary>
    public int LastDirectionalEntryElapsedTicks { get; private set; }

    /// <summary>调试：入口对齐角。</summary>
    public float LastDirectionalEntryAngleDeg { get; private set; }

    /// <summary>调试：活动段策略类型名。</summary>
    public string LastSegmentPolicyName { get; private set; } = "DefaultSegmentPolicy";

    /// <summary>调试：段解析使用的剖面 Id。</summary>
    public string LastResolvedSegmentProfileId { get; private set; } = "None";

    public float LastResolvedDirectionalAccelCellsPerSecondSq { get; private set; }

    public float LastResolvedDirectionalDecelCellsPerSecondSq { get; private set; }

    public float LastResolvedDirectionalDragLinear { get; private set; }

    public float LastResolvedJetMainSizeMultiplier { get; private set; } = 1f;

    public float LastResolvedJetRcsSizeMultiplier { get; private set; } = 1f;

    public float LastResolvedJetRcsOmniPowerMultiplier { get; private set; } = 1f;

    public float LastResolvedJetMainGrowResponsePerSecond { get; private set; } = 22f;

    public float LastResolvedJetMainShrinkResponsePerSecond { get; private set; } = 8f;

    public float LastResolvedJetRcsGrowResponsePerSecond { get; private set; } = 22f;

    public float LastResolvedJetRcsShrinkResponsePerSecond { get; private set; } = 8f;

    /// <summary>调试：当前段是否允许到点吸附。</summary>
    public bool LastResolvedAllowSnap { get; private set; } = true;

    public bool LastResolvedSuppressRcsJets { get; private set; }

    /// <summary>调试：本 tick 生效的路径速度约束。</summary>
    internal DroneSegmentSpeedConstraint LastEffectiveSpeedConstraint { get; private set; } = DroneSegmentSpeedConstraint.Inactive;

    /// <summary>调试：速度约束一行摘要。</summary>

    public string LastDirectionalSpeedConstraintSource => lastDirectionalSpeedConstraintSource;

    /// <summary>调试：策略建议的下一机动模式（若有）。</summary>
    public DroneMobilityMode? LastResolvedPreferredMobility { get; private set; }

    /// <summary>存在未完成的路径节点时（供其他系统查询）。</summary>
    public bool HasActivePathPlan =>
        activePathPlan != null && activePathIndex >= 0 && activePathIndex < activePathPlan.Nodes.Count;

    /// <summary>当前追逐的路径节点索引；-1 表示无。</summary>
    public int ActivePathIndex => activePathIndex;

    /// <summary>当前计划节点总数；无计划时为 0。</summary>
    public int ActivePathNodeCount => activePathPlan?.Nodes.Count ?? 0;

    /// <summary>
    /// 为 true 时：到达当前节点会推进索引，并在最后一个节点触发 <see cref="PathCompleted"/>。
    /// 单目标跟随（<see cref="ApplyFlightCommand"/>）为 false，避免每帧贴近锚点时误结束路径。
    /// </summary>
    public bool PathSequenceAdvanceEnabled => pathAdvanceOnReach;

    /// <summary>当前索引对应的路径节点；无计划时为 null。</summary>
    internal DronePathNode? CurrentPathNode =>
        HasActivePathPlan ? activePathPlan.Nodes[activePathIndex] : null;

    /// <summary>进入某路径节点为当前追逐目标时触发（含 <see cref="ApplyPathPlan"/> 时的首节点）。</summary>
    internal event Action<DronePathNode, int> PathNodeEntered;

    /// <summary>到达当前节点、索引递增之前触发。</summary>
    internal event Action<DronePathNode, int> PathNodeReached;

    /// <summary>最后一个节点到达并清空路径后触发。</summary>
    public event Action PathCompleted;

    /// <summary>
    /// 当前 profile/strategy 下，与 Omni/Directional 分带一致的“进入 Directional 外带”水平距离（格）。
    /// </summary>
    public float GetDirectionalOuterEnterDistanceCells()
    {
        EnsureVisualInitialized();
        FlightKinematicsProfile profile = activeFlightProfile ?? ProfileTestSettingStorage.LiveDefault;
        DroneFlightStrategy s = activeFlightStrategy ?? DroneFlightStrategy.Default;
        ResolveOmniDirectionalBandEdges(profile, s, out _, out float directionalOuterEnter);
        return Mathf.Max(0.01f, directionalOuterEnter);
    }

    /// <summary>按索引读取路径节点；越界或无计划返回 false。</summary>
    internal bool TryGetActivePathNode(int index, out DronePathNode node)
    {
        node = default;
        if (!HasActivePathPlan || activePathPlan == null || index < 0 || index >= activePathPlan.Nodes.Count)
        {
            return false;
        }

        node = activePathPlan.Nodes[index];
        return true;
    }

    /// <summary>将当前 <see cref="activePathPlan"/> 各节点世界坐标复制到 buffer；无计划或列表为空则清空。</summary>
    public void CollectActivePathWorldPositions(List<Vector3> buffer)
    {
        buffer.Clear();
        if (activePathPlan?.Nodes == null || activePathPlan.Nodes.Count == 0)
        {
            return;
        }

        for (int i = 0; i < activePathPlan.Nodes.Count; i++)
        {
            buffer.Add(activePathPlan.Nodes[i].Position);
        }
    }

    /// <summary>尝试解析当前路径上第一个 Predictive 限速点的入区起点，用于开发模式路径叠层显示。</summary>
    public bool TryGetPredictiveBrakeStartWorldPosition(out Vector3 position, out float yawDeg)
    {
        position = default;
        yawDeg = currentYawDeg;
        if (!HasActivePathPlan || activePathPlan?.Nodes == null)
        {
            return false;
        }

        IReadOnlyList<DronePathNode> nodes = activePathPlan.Nodes;
        int n = nodes.Count;
        if (n <= 0 || activePathIndex < 0 || activePathIndex >= n)
        {
            return false;
        }

        FlightKinematicsProfile profile = activeFlightProfile ?? ProfileTestSettingStorage.LiveDefault;
        float speedCs = VisualSpeed * TicksPerSecond;
        for (int j = activePathIndex; j < n; j++)
        {
            DronePathNode node = nodes[j];
            FlightKinematicsProfile nodeProfile = node.SegmentProfile ?? profile;
            DroneSegmentSpeedConstraint constraint = DroneSegmentSpeedConstraint.FromPathNode(in node, nodeProfile, j, n);
            if (!constraint.Active || constraint.ApproachMode != DroneSpeedApproachMode.Predictive)
            {
                continue;
            }

            DroneHorizontalFlightSolver.EstimateSpeedChangeBrakingTicksAndDistance(
                profile,
                speedCs,
                constraint.TargetSpeedCellsPerSecond,
                out _,
                out float dNeed
            );

            float markerRemain = dNeed + Math.Max(0f, profile.PredictiveApproachBufferCells);
            float totalRemain = PolylineRemainHorizontal(VisualPos, nodes, activePathIndex, j);
            float distanceFromCurrent = totalRemain - markerRemain;
            Vector3 cursor = VisualPos;
            cursor.y = 0f;

            if (distanceFromCurrent <= 0f)
            {
                Vector3 firstTarget = nodes[activePathIndex].Position;
                firstTarget.y = 0f;
                Vector3 dir = firstTarget - cursor;
                if (dir.sqrMagnitude < 0.0001f)
                {
                    Vector3 focal = node.Position;
                    focal.y = 0f;
                    dir = focal - cursor;
                }

                if (dir.sqrMagnitude < 0.0001f)
                {
                    position = cursor;
                    return true;
                }

                dir.Normalize();
                position = cursor + dir * distanceFromCurrent;
                yawDeg = Quaternion.LookRotation(dir, Vector3.up).eulerAngles.y;
                return true;
            }

            for (int k = activePathIndex; k <= j; k++)
            {
                Vector3 next = nodes[k].Position;
                next.y = 0f;
                Vector3 leg = next - cursor;
                float legLen = leg.magnitude;
                if (legLen <= 0.0001f)
                {
                    cursor = next;
                    continue;
                }

                if (distanceFromCurrent <= legLen)
                {
                    Vector3 dir = leg / legLen;
                    position = cursor + dir * distanceFromCurrent;
                    yawDeg = Quaternion.LookRotation(dir, Vector3.up).eulerAngles.y;
                    return true;
                }

                distanceFromCurrent -= legLen;
                cursor = next;
            }

            position = node.Position;
            return true;
        }

        Vector3 targetPos = nodes[activePathIndex].Position;
        targetPos.y = 0f;
        SegmentResolution segment = ResolveSegmentResolution(targetPos);
        FlightKinematicsProfile effectiveProfile = segment.Profile ?? profile;
        DroneFlightStrategy s = activeFlightStrategy ?? DroneFlightStrategy.Default;
        float handoffCap = effectiveProfile.DirectionalToOmniHandoffMaxSpeedCellsPerSecond;
        if (
            effectiveProfile.EnableDirectionalToOmniHandoffSpeedCap
            && !segment.SuppressHandoffSlow
            && s.CanOmniMobility
            && handoffCap > 0f
        )
        {
            Vector3 toTarget = targetPos - VisualPos;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance > 0.0001f)
            {
                DroneHorizontalFlightSolver.EstimateSpeedChangeBrakingTicksAndDistance(
                    effectiveProfile,
                    speedCs,
                    handoffCap,
                    out _,
                    out float dNeed
                );

                float markerRemain = GetHandoffInnerEnterDistanceCells(effectiveProfile, s) + dNeed;
                Vector3 dir = toTarget / distance;
                position = VisualPos + dir * (distance - markerRemain);
                position.y = 0f;
                yawDeg = Quaternion.LookRotation(dir, Vector3.up).eulerAngles.y;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 更新路径中某一节点的位置；若该节点为当前追逐索引，会同步 <see cref="TargetAnchorPos"/> 与有效指令目标。
    /// </summary>
    public bool TryRefreshActivePathNode(int nodeIndex, Vector3 position)
    {
        if (!pathAdvanceOnReach || !HasActivePathPlan || activePathPlan == null)
        {
            return false;
        }

        if (nodeIndex < 0 || nodeIndex >= activePathPlan.Nodes.Count)
        {
            return false;
        }

        activePathPlan.RuntimeSetNodePosition(nodeIndex, position);
        if (nodeIndex == activePathIndex)
        {
            position.y = 0f;
            TargetAnchorPos = position;
            if (activeFlightCommand.IsValid)
            {
                activeFlightCommand.TargetPosition = position;
            }
        }

        return true;
    }

    /// <summary>初始化或重置滞后跟随锚点状态。</summary>
    public void ResetFollowMovement(IntVec3 initialAnchorCell)
    {
        ResetFollowMovement(initialAnchorCell.IsValid ? initialAnchorCell.ToVector3Shifted() : Vector3.zero);
    }

    public void ResetFollowMovement(Vector3 initialAnchorPos)
    {
        initialAnchorPos.y = 0f;
        acceptedFollowAnchorPos = initialAnchorPos;
        observedFollowAnchorPos = initialAnchorPos;
        observedAnchorTick = _host.CurrentTick();
        followAnchorInitialized = true;
        EnsureVisualInitialized();
    }

    /// <summary>切换动力学参数剖面（null 忽略）。</summary>
    public void SetFlightProfile(FlightKinematicsProfile profile)
    {
        if (profile == null)
        {
            return;
        }

        activeFlightProfile = profile;
    }

    /// <summary>切换高层飞行策略（Omni/Directional、偏航、入口策略等）。</summary>
    internal void SetFlightStrategy(DroneFlightStrategy strategy)
    {
        activeFlightStrategy = (strategy ?? DroneFlightStrategy.Default).Clone();
    }

    /// <summary>切换当前 session 的朝向模式。</summary>
    public void SetYawBasisPolicy(DroneYawBasisPolicy policy)
    {
        activeYawBasisPolicy = policy;
    }

    /// <summary>设置路径段解析策略（null 时使用 <see cref="DefaultSegmentPolicy"/>）。</summary>
    internal void SetSegmentPolicy(IDroneSegmentPolicy policy)
    {
        activeSegmentPolicy = policy ?? new DefaultSegmentPolicy();
    }

    /// <summary>将水平速度按因子缩放（用于进入 Idle 时削弱“弹射”感）。</summary>
    public void AttenuateHorizontalVelocity(float factor)
    {
        EnsureVisualInitialized();
        factor = Mathf.Clamp01(factor);
        Velocity = new Vector3(Velocity.x * factor, Velocity.y, Velocity.z * factor);
    }

    /// <summary>提交瞬时平移命令；无效命令会放弃路径并清空移动目标。</summary>
    internal void ApplyFlightCommand(FlightCommand command)
    {
        FlightCommand cmd = command ?? FlightCommand.None;
        if (!cmd.IsValid)
        {
            EnsureVisualInitialized();
            AbandonActivePathSilently();
            activeFlightCommand = FlightCommand.None;
            HasMovementTarget = false;
            pathAdvanceOnReach = false;
            return;
        }

        ApplySinglePathNode(
            new DronePathNode(cmd.TargetPosition, cmd.DebugKind),
            cmd.DebugKind
        );
    }

    /// <summary>
    /// 将单节点路径作为当前移动目标（不推进索引），用于将历史单点命令统一到 path 执行栈。
    /// </summary>
    internal void ApplySinglePathNode(DronePathNode node, string debugKind = "PathFollow")
    {
        EnsureVisualInitialized();
        AbandonActivePathSilently();
        followCommandBackingPlan ??= DronePathPlan.FromSingle(node.Position, node.Tag);
        followCommandBackingPlan.RuntimeSetSingleNode(node);
        activePathPlan = followCommandBackingPlan;
        activePathIndex = 0;
        pathAdvanceOnReach = false;
        Vector3 p = node.Position;
        p.y = 0f;
        activeFlightCommand = new FlightCommand
        {
            IsValid = true,
            TargetPosition = p,
            DebugKind = debugKind
        };
        HasMovementTarget = true;
        TargetAnchorPos = p;
    }

    /// <summary>清除瞬时命令与估计目标速度；若当前路径为单点跟随备份则可能放弃路径。</summary>
    public void ClearFlightCommand()
    {
        activeFlightCommand = FlightCommand.None;
        hasLastCommandTargetPos = false;
        hasEstimatedTargetVelocity = false;
        estimatedTargetVelocity = Vector3.zero;
        if (activePathPlan == followCommandBackingPlan)
        {
            AbandonActivePathSilently();
        }

        pathAdvanceOnReach = pathAdvanceOnReach && HasActivePathPlan;
        HasMovementTarget = HasActivePathPlan;
        CompleteDirectionalEntryPhase("CommandCleared");
    }

    /// <summary>
    /// 按序追逐路径节点：会取消当前路径并重新开始。
    /// 注意：每 tick 调用 <see cref="ApplyFlightCommand"/> 会清空路径（与行为层契约）。
    /// </summary>
    internal void ApplyPathPlan(DronePathPlan plan)
    {
        EnsureVisualInitialized();
        if (plan == null || plan.Nodes.Count == 0)
        {
            ClearPathPlan();
            return;
        }

        AbandonActivePathSilently();
        activePathPlan = plan;
        activePathIndex = 0;
        pathAdvanceOnReach = plan.Nodes.Count > 0;
        DronePathNode n0 = plan.Nodes[0];
        activeFlightCommand = FlightCommand.CreateTranslate(n0.Position, "PathFollow");
        HasMovementTarget = true;
        TargetAnchorPos = n0.Position;
        RaisePathNodeEntered(n0, 0);
    }

    /// <summary>
    /// 仅清空路径状态，不修改当前 <see cref="FlightCommand"/>（与计划一致：<see cref="ClearFlightCommand"/> 不自动清路径）。
    /// </summary>
    public void ClearPathPlan()
    {
        AbandonActivePathSilently();
        pathAdvanceOnReach = false;
        HasMovementTarget = activeFlightCommand.IsValid;
        if (!HasMovementTarget)
        {
            CompleteDirectionalEntryPhase("PathCleared");
        }
    }

    /// <summary>带延迟地接受宿主期望锚点格，用于战斗风筝等“慢半拍”跟随。</summary>
    public IntVec3 GetLaggedFollowAnchorCell(IntVec3 desiredAnchorCell, int followDelayTicks = DefaultFollowDelayTicks)
    {
        return GetLaggedFollowAnchorPos(
            desiredAnchorCell.IsValid ? desiredAnchorCell.ToVector3Shifted() : Vector3.zero,
            followDelayTicks
        ).ToIntVec3();
    }

    public Vector3 GetLaggedFollowAnchorPos(Vector3 desiredAnchorPos, int followDelayTicks = DefaultFollowDelayTicks)
    {
        if (!followAnchorInitialized)
        {
            ResetFollowMovement(desiredAnchorPos);
        }

        desiredAnchorPos.y = 0f;
        int tick = _host.CurrentTick();
        if ((observedFollowAnchorPos - desiredAnchorPos).Yto0().sqrMagnitude > 0.000001f)
        {
            observedFollowAnchorPos = desiredAnchorPos;
            observedAnchorTick = tick;
        }

        if (
            (acceptedFollowAnchorPos - observedFollowAnchorPos).Yto0().sqrMagnitude > 0.000001f
            && tick - observedAnchorTick >= Math.Max(0, followDelayTicks)
        )
        {
            acceptedFollowAnchorPos = observedFollowAnchorPos;
        }

        return acceptedFollowAnchorPos;
    }

    /// <summary>
    /// 在滞后锚点基础上沿径向偏移 <paramref name="keepDistance"/>，得到世界目标点（越界则 null）。
    /// </summary>
    public Vector3? ComputeLaggedFollowTargetPosition(
        IntVec3 desiredAnchorCell,
        float keepDistance,
        int followDelayTicks = DefaultFollowDelayTicks
    )
    {
        return ComputeLaggedFollowTargetPosition(
            desiredAnchorCell.IsValid ? desiredAnchorCell.ToVector3Shifted() : VisualPos,
            keepDistance,
            followDelayTicks
        );
    }

    public Vector3? ComputeLaggedFollowTargetPosition(
        Vector3 desiredAnchorPos,
        float keepDistance,
        int followDelayTicks = DefaultFollowDelayTicks
    )
    {
        Thing scannerThing = _host.GetScannerThing();
        Map map = scannerThing?.Map;
        if (scannerThing == null || map == null)
        {
            return null;
        }

        EnsureVisualInitialized();
        Vector3 anchorPos = GetLaggedFollowAnchorPos(desiredAnchorPos, followDelayTicks);
        if (!anchorPos.ToIntVec3().IsValid)
        {
            anchorPos = VisualPos;
        }

        Vector3 scannerPos = VisualPos;
        Vector3 radial = scannerPos - anchorPos;
        radial.y = 0f;
        if (radial.sqrMagnitude < 0.001f)
        {
            radial = Vector3.right;
        }
        else
        {
            radial.Normalize();
        }

        Vector3 keepDistancePos = anchorPos + radial * Math.Max(0f, keepDistance);
        keepDistancePos.y = 0f;
        if (!keepDistancePos.ToIntVec3().InBounds(map))
        {
            return null;
        }

        return keepDistancePos;
    }

    /// <summary>首次将 <see cref="VisualPos"/> 与速度同步到扫描体位置；幂等。</summary>
    public void EnsureVisualInitialized()
    {
        if (visualInitialized)
        {
            return;
        }

        Thing scannerThing = _host.GetScannerThing();
        if (scannerThing == null)
        {
            LastYawDeltaAppliedDeg = 0f;
            return;
        }

        Vector3 start = scannerThing.Position.ToVector3Shifted();
        start.y = 0f;
        VisualPos = start;
        DesiredPos = start;
        Velocity = Vector3.zero;
        TargetAnchorPos = start;
        MoveStartPos = start;
        HasMovementTarget = false;
        IsMoving = false;
        DesiredYaw = scannerThing.Rotation.AsAngle;
        currentYawDeg = DesiredYaw;
        BankRoll = 0f;
        EnsureHoverBobbingInitialized();
        visualInitialized = true;
    }

    /// <summary>Reset visual state to a world position without carrying over previous velocity.</summary>
    public void ResetVisualPosition(Vector3 position, float? yawDeg = null)
    {
        EnsureVisualInitialized();
        position.y = 0f;
        VisualPos = position;
        DesiredPos = position;
        Velocity = Vector3.zero;
        TargetAnchorPos = position;
        MoveStartPos = position;
        activeFlightCommand = FlightCommand.None;
        hasLastCommandTargetPos = false;
        hasEstimatedTargetVelocity = false;
        estimatedTargetVelocity = Vector3.zero;
        AbandonActivePathSilently();
        pathAdvanceOnReach = false;
        HasMovementTarget = false;
        IsMoving = false;
        BankRoll = 0f;
        LastSnapApplied = true;
        CompleteDirectionalEntryPhase("VisualPositionReset");

        if (yawDeg.HasValue)
        {
            DesiredYaw = yawDeg.Value;
            currentYawDeg = yawDeg.Value;
        }
    }

    /// <summary>每 tick 主步进：路径推进、Omni/Directional 求解、偏航与绘制高度。</summary>
    public void StepVisualFlight(float turnLerp = 0.2f, float velocityLerp = 0.25f)
    {
        EnsureVisualInitialized();
        Thing scannerThing = _host.GetScannerThing();
        if (scannerThing == null)
        {
            LastYawDeltaAppliedDeg = 0f;
            return;
        }

        MoveStartPos = VisualPos;
        LastDistanceError = 0f;
        LastSpeedError = 0f;
        LastBrakeTerm = 0f;
        LastTargetSpeed = 0f;
        LastRelativeSpeed = 0f;
        LastSpringAccel = 0f;
        LastDragAccel = 0f;
        LastSnapApplied = false;
        LastDirectionalTurnRateDegPerTick = 0f;
        LastYawDeltaAppliedDeg = 0f;
        LastDirectionalAngleToTargetDeg = 0f;
        LastBrakingDistanceEstimateCells = 0f;
        LastBrakingApplied = false;
        LastUnifiedAccel = 0f;
        LastSpeedDelta = 0f;
        LastVelocityDelta = Vector3.zero;
        LastResolvedDirectionalAccelCellsPerSecondSq = 0f;
        LastResolvedDirectionalDecelCellsPerSecondSq = 0f;
        LastResolvedDirectionalDragLinear = 0f;
        LastResolvedJetMainSizeMultiplier = 1f;
        LastResolvedJetRcsSizeMultiplier = 1f;
        LastResolvedJetRcsOmniPowerMultiplier = 1f;
        LastResolvedJetMainGrowResponsePerSecond = 22f;
        LastResolvedJetMainShrinkResponsePerSecond = 8f;
        LastResolvedJetRcsGrowResponsePerSecond = 22f;
        LastResolvedJetRcsShrinkResponsePerSecond = 8f;
        LastResolvedSuppressRcsJets = false;
        LastEffectiveSpeedConstraint = DroneSegmentSpeedConstraint.Inactive;
        lastDirectionalSpeedConstraintSource = "Inactive";
        float yawBefore = currentYawDeg;

        bool pathFollowing = HasActivePathPlan;
        bool commandOk = activeFlightCommand.IsValid;
        if (!pathFollowing && !commandOk)
        {
            hasLastCommandTargetPos = false;
            hasEstimatedTargetVelocity = false;
            estimatedTargetVelocity = Vector3.zero;
            Vector3 velocityBefore = Velocity;
            float speedBefore = new Vector2(Velocity.x, Velocity.z).magnitude;
            Velocity = MoveVelocityToward(Velocity, Vector3.zero, activeFlightProfile.CoastAndDirectionalEntryDecelCellsPerSecondSq);
            LastSpeedDelta = new Vector2(Velocity.x, Velocity.z).magnitude - speedBefore;
            LastVelocityDelta = Velocity - velocityBefore;
            DesiredPos = VisualPos;
            IsMoving = Velocity.sqrMagnitude > 0.0001f;
            VisualPos += Velocity;
            VisualPos = new Vector3(VisualPos.x, 0f, VisualPos.z);
            UpdateFacingFromStrategy(activeFlightProfile, activeFlightStrategy, turnLerp);
            CompleteDirectionalEntryPhase("NoTarget");
            LastYawDeltaAppliedDeg = Mathf.DeltaAngle(yawBefore, currentYawDeg);
            return;
        }

        Vector3 targetPos;
        if (pathFollowing)
        {
            DronePathNode curNode = activePathPlan.Nodes[activePathIndex];
            targetPos = curNode.Position;
            targetPos.y = 0f;
            TargetAnchorPos = targetPos;
            if (commandOk)
            {
                activeFlightCommand.TargetPosition = targetPos;
            }
        }
        else
        {
            TargetAnchorPos = activeFlightCommand.TargetPosition;
            targetPos = TargetAnchorPos;
            targetPos.y = 0f;
        }

        SegmentResolution segment = ResolveSegmentResolution(targetPos);
        FlightKinematicsProfile effectiveProfile = segment.Profile ?? activeFlightProfile;
        LastSegmentPolicyName = activeSegmentPolicy?.GetType().Name ?? "DefaultSegmentPolicy";
        LastResolvedSegmentProfileId = effectiveProfile?.ProfileId ?? "None";
        LastResolvedDirectionalAccelCellsPerSecondSq = effectiveProfile?.DirectionalForwardAccelCellsPerSecondSq ?? 0f;
        LastResolvedDirectionalDecelCellsPerSecondSq = effectiveProfile?.DirectionalForwardDecelCellsPerSecondSq ?? 0f;
        LastResolvedDirectionalDragLinear = effectiveProfile?.DirectionalDragLinear ?? 0f;
        LastResolvedJetMainSizeMultiplier = Mathf.Max(0f, effectiveProfile?.JetMainSizeMultiplier ?? 1f);
        LastResolvedJetRcsSizeMultiplier = Mathf.Max(0f, effectiveProfile?.JetRcsSizeMultiplier ?? 1f);
        LastResolvedJetRcsOmniPowerMultiplier = Mathf.Max(0f, effectiveProfile?.JetRcsOmniPowerMultiplier ?? 1f);
        LastResolvedJetMainGrowResponsePerSecond = Mathf.Max(0.01f, effectiveProfile?.JetMainGrowResponsePerSecond ?? 22f);
        LastResolvedJetMainShrinkResponsePerSecond = Mathf.Max(0.01f, effectiveProfile?.JetMainShrinkResponsePerSecond ?? 8f);
        LastResolvedJetRcsGrowResponsePerSecond = Mathf.Max(0.01f, effectiveProfile?.JetRcsGrowResponsePerSecond ?? 22f);
        LastResolvedJetRcsShrinkResponsePerSecond = Mathf.Max(0.01f, effectiveProfile?.JetRcsShrinkResponsePerSecond ?? 8f);
        LastResolvedAllowSnap = segment.AllowSnap;
        LastResolvedSuppressRcsJets = segment.SuppressRcsJets;
        LastResolvedPreferredMobility = segment.PreferredMobility;
        UpdateTargetVelocityEstimate(targetPos, effectiveProfile);
        Vector3 velocityBeforePlanner = Velocity;
        float speedBeforePlanner = new Vector2(Velocity.x, Velocity.z).magnitude;
        StepMotionPlanner(effectiveProfile, activeFlightStrategy, targetPos, estimatedTargetVelocity, segment);
        if (segment.AllowSnap)
        {
            TrySnapToStillTarget(effectiveProfile, targetPos);
        }
        LastSpeedDelta = new Vector2(Velocity.x, Velocity.z).magnitude - speedBeforePlanner;
        LastVelocityDelta = Velocity - velocityBeforePlanner;

        VisualPos += Velocity;
        VisualPos = new Vector3(VisualPos.x, 0f, VisualPos.z);
        IsMoving = Velocity.sqrMagnitude > 0.0001f;
        if (pathAdvanceOnReach && HasActivePathPlan)
        {
            TryAdvancePathIfCurrentNodeReached();
        }

        if (CurrentMobilityMode != DroneMobilityMode.Directional)
        {
            UpdateFacingFromStrategy(activeFlightProfile, activeFlightStrategy, turnLerp);
        }

        LastYawDeltaAppliedDeg = Mathf.DeltaAngle(yawBefore, currentYawDeg);
    }

    private SegmentResolution ResolveSegmentResolution(Vector3 targetPos)
    {
        DronePathNode? node = null;
        int index = -1;
        int total = 0;
        if (HasActivePathPlan && activePathPlan != null)
        {
            node = activePathPlan.Nodes[activePathIndex];
            index = activePathIndex;
            total = activePathPlan.Nodes.Count;
        }

        SegmentPolicyContext context = new(
            fallbackProfile: activeFlightProfile,
            strategy: activeFlightStrategy,
            currentMobilityMode: CurrentMobilityMode,
            visualPos: VisualPos,
            targetPos: targetPos,
            activeNode: node,
            activeNodeIndex: index,
            totalNodeCount: total
        );
        IDroneSegmentPolicy policy = activeSegmentPolicy ?? new DefaultSegmentPolicy();
        return policy.Resolve(context);
    }

    private void AbandonActivePathSilently()
    {
        activePathPlan = null;
        activePathIndex = 0;
        pathNodeHoldUntilTick = -1;
    }

    private void SyncFlightCommandToPathNode(DronePathNode node)
    {
        Vector3 p = node.Position;
        p.y = 0f;
        if (!activeFlightCommand.IsValid)
        {
            activeFlightCommand = FlightCommand.CreateTranslate(p, "PathFollow");
        }
        else
        {
            activeFlightCommand.TargetPosition = p;
            activeFlightCommand.DebugKind = "PathFollow";
        }

        TargetAnchorPos = p;
        HasMovementTarget = true;
    }

    private void TryAdvancePathIfCurrentNodeReached()
    {
        if (!pathAdvanceOnReach || !HasActivePathPlan || activePathPlan == null)
        {
            return;
        }

        bool legProjectionAdvance =
            activeFlightProfile != null && activeFlightProfile.EnablePathLegProjectionAdvance;
        bool snapEligible = LastSnapApplied;
        int guard = 0;

        while (pathAdvanceOnReach && HasActivePathPlan && activePathPlan != null && activePathIndex < activePathPlan.Nodes.Count)
        {
            if (++guard > 256)
            {
                break;
            }

            DronePathNode node = activePathPlan.Nodes[activePathIndex];
            float r = node.ReachRadiusCells ?? activePathPlan.DefaultReachRadiusCells;
            Vector3 toTarget = node.Position - VisualPos;
            toTarget.y = 0f;
            bool distOk = toTarget.sqrMagnitude <= r * r;
            // 高速穿刺等：单 tick 位移可大于到达半径，终点在圆外但轨迹已扫过航点；用本 tick 位移段判定避免漏触发 PathNodeReached。
            bool sweptOk =
                HorizontalSegmentMinDistanceToPointSq(MoveStartPos, VisualPos, node.Position) <= r * r;
            bool reached = distOk || sweptOk;
            if (!reached && snapEligible)
            {
                reached = true;
                snapEligible = false;
            }

            if (!reached && legProjectionAdvance && ShouldAdvancePathPastWaypointAlongLeg(r))
            {
                reached = true;
            }

            if (!reached && node.AdvanceWhenProjectedPast && HasProjectedPastCurrentNode())
            {
                reached = true;
            }

            if (!reached)
            {
                pathNodeHoldUntilTick = -1;
                return;
            }

            int holdTicks = node.MinHoldTicksAfterReach ?? 0;
            if (holdTicks > 0)
            {
                if (node.HeadingTargetPosition.HasValue && CurrentMobilityMode != DroneMobilityMode.Omni)
                {
                    pathNodeHoldUntilTick = -1;
                    return;
                }

                int nowTick = _host.CurrentTick();
                if (pathNodeHoldUntilTick < 0)
                {
                    pathNodeHoldUntilTick = nowTick + holdTicks;
                }

                if (nowTick < pathNodeHoldUntilTick)
                {
                    return;
                }
            }

            pathNodeHoldUntilTick = -1;

            int reachedIndex = activePathIndex;
            RaisePathNodeReached(node, reachedIndex);

            // 队列式消费：除最后一个节点外，经过后直接从路径点列表删除，避免掠过后回追旧点。
            // 注意：这里删除后保持 activePathIndex 不变（通常为 0），并将下一节点自然下沉为当前节点。
            if (activePathPlan.Nodes.Count <= 1)
            {
                AbandonActivePathSilently();
                pathAdvanceOnReach = false;
                RaisePathCompleted();
                activeFlightCommand = FlightCommand.None;
                HasMovementTarget = false;
                hasLastCommandTargetPos = false;
                hasEstimatedTargetVelocity = false;
                estimatedTargetVelocity = Vector3.zero;
                CompleteDirectionalEntryPhase("PathCompleted");
                return;
            }

            activePathPlan.RuntimeRemoveNodeAt(activePathIndex);
            if (activePathIndex >= activePathPlan.Nodes.Count)
            {
                activePathIndex = Mathf.Max(0, activePathPlan.Nodes.Count - 1);
            }

            DronePathNode next = activePathPlan.Nodes[activePathIndex];
            SyncFlightCommandToPathNode(next);
            RaisePathNodeEntered(next, activePathIndex);
        }
    }

    /// <summary>
    /// 水平面线段上离 <paramref name="point"/> 最近距离的平方（Y 归零）。
    /// </summary>
    private static float HorizontalSegmentMinDistanceToPointSq(Vector3 segmentStart, Vector3 segmentEnd, Vector3 point)
    {
        Vector3 a = segmentStart;
        Vector3 b = segmentEnd;
        Vector3 p = point;
        a.y = 0f;
        b.y = 0f;
        p.y = 0f;
        Vector3 ab = b - a;
        float abLen2 = ab.sqrMagnitude;
        if (abLen2 < 1e-12f)
        {
            return (p - a).sqrMagnitude;
        }

        float t = Vector3.Dot(p - a, ab) / abLen2;
        if (t <= 0f)
        {
            return (p - a).sqrMagnitude;
        }

        if (t >= 1f)
        {
            return (p - b).sqrMagnitude;
        }

        Vector3 closest = a + ab * t;
        return (p - closest).sqrMagnitude;
    }

    private bool HasProjectedPastCurrentNode()
    {
        int i = activePathIndex;
        if (activePathPlan == null || i <= 0 || i >= activePathPlan.Nodes.Count)
        {
            return false;
        }

        Vector3 prev = activePathPlan.Nodes[i - 1].Position;
        Vector3 cur = activePathPlan.Nodes[i].Position;
        prev.y = 0f;
        cur.y = 0f;
        Vector3 leg = cur - prev;
        float legLen2 = leg.sqrMagnitude;
        if (legLen2 < 1e-8f)
        {
            return true;
        }

        Vector3 moveStart = MoveStartPos;
        Vector3 moveEnd = VisualPos;
        moveStart.y = 0f;
        moveEnd.y = 0f;
        float t0 = Vector3.Dot(moveStart - prev, leg) / legLen2;
        float t1 = Vector3.Dot(moveEnd - prev, leg) / legLen2;
        return t1 >= 1f || (t0 < 1f && t1 >= 1f);
    }

    /// <summary>
    /// 当前航点为 A、下一航点为 B 时，若机体在直线 AB 上的投影已足够靠近 B，或已比 A 更靠近 B，则视为可离开 A（避免切弯未进小到达圆）。
    /// </summary>
    private bool ShouldAdvancePathPastWaypointAlongLeg(float currentReachRadius)
    {
        int i = activePathIndex;
        if (activePathPlan == null || i + 1 >= activePathPlan.Nodes.Count)
        {
            return false;
        }

        Vector3 a = activePathPlan.Nodes[i].Position;
        Vector3 b = activePathPlan.Nodes[i + 1].Position;
        a.y = 0f;
        b.y = 0f;
        Vector3 p = VisualPos;
        p.y = 0f;
        Vector3 ab = b - a;
        float abLen2 = ab.sqrMagnitude;
        if (abLen2 < 1e-8f)
        {
            return true;
        }

        float t = Vector3.Dot(p - a, ab) / abLen2;
        float abLen = Mathf.Sqrt(abLen2);
        float rNext = activePathPlan.Nodes[i + 1].ReachRadiusCells ?? activePathPlan.DefaultReachRadiusCells;
        float slack = Mathf.Max(currentReachRadius, rNext, activePathPlan.DefaultReachRadiusCells);
        float marginAlong = Mathf.Clamp(slack / Mathf.Max(abLen, 0.01f), 0.03f, 0.55f);
        if (t >= 1f - marginAlong)
        {
            return true;
        }

        float da2 = (p - a).sqrMagnitude;
        float db2 = (p - b).sqrMagnitude;
        return t > 0.08f && db2 < da2;
    }

    private void RaisePathNodeEntered(DronePathNode node, int index)
    {
        PathNodeEntered?.Invoke(node, index);
    }

    private void RaisePathNodeReached(DronePathNode node, int index)
    {
        PathNodeReached?.Invoke(node, index);
    }

    private void RaisePathCompleted()
    {
        PathCompleted?.Invoke();
    }

    private void UpdateTargetVelocityEstimate(Vector3 currentTargetPos, FlightKinematicsProfile profile)
    {
        currentTargetPos.y = 0f;
        if (!hasLastCommandTargetPos)
        {
            lastCommandTargetPos = currentTargetPos;
            hasLastCommandTargetPos = true;
            estimatedTargetVelocity = Vector3.zero;
            hasEstimatedTargetVelocity = true;
            LastTargetSpeed = 0f;
            return;
        }

        Vector3 rawVelocity = currentTargetPos - lastCommandTargetPos;
        rawVelocity.y = 0f;
        if (rawVelocity.sqrMagnitude <= profile.TargetVelocityDeadzonePerTick * profile.TargetVelocityDeadzonePerTick)
        {
            rawVelocity = Vector3.zero;
        }

        float lerp = Mathf.Clamp01(profile.TargetVelocityLerp);
        if (hasEstimatedTargetVelocity)
        {
            estimatedTargetVelocity = Vector3.Lerp(estimatedTargetVelocity, rawVelocity, lerp);
        }
        else
        {
            estimatedTargetVelocity = rawVelocity;
            hasEstimatedTargetVelocity = true;
        }

        if (
            estimatedTargetVelocity.sqrMagnitude
            <= (profile.TargetVelocityDeadzonePerTick * 0.5f) * (profile.TargetVelocityDeadzonePerTick * 0.5f)
        )
        {
            estimatedTargetVelocity = Vector3.zero;
        }

        lastCommandTargetPos = currentTargetPos;
        LastTargetSpeed = estimatedTargetVelocity.magnitude;
    }

    private void StepMotionPlanner(
        FlightKinematicsProfile profile,
        DroneFlightStrategy strategy,
        Vector3 targetPos,
        Vector3 targetVelocity,
        SegmentResolution segment
    )
    {
        UnifiedHorizontalFlightStep(profile, strategy, targetPos, targetVelocity, segment);
    }

    private void UnifiedHorizontalFlightStep(
        FlightKinematicsProfile profile,
        DroneFlightStrategy strategy,
        Vector3 targetPos,
        Vector3 targetVelocity,
        SegmentResolution segment
    )
    {
        DroneFlightStrategy s = strategy ?? DroneFlightStrategy.Default;
        DroneMobilityMode desiredMode = ResolveDesiredMobilityMode(
            profile,
            strategy,
            targetPos,
            segment.MobilityDistanceBiasCells,
            segment.PreferredMobility
        );
        MaybeSwitchMobilityMode(desiredMode, strategy);

        float blend = Mathf.Clamp01(s.DirectionalOmniBlend);

        if (CurrentMobilityMode == DroneMobilityMode.Directional)
        {
            if (TryProcessDirectionalEntryPhase(profile, s, targetPos))
            {
                return;
            }

            Vector3 v0 = Velocity;
            Vector3 omniPart = Vector3.zero;
            if (blend > 0f && s.CanOmniMobility)
            {
                omniPart =
                    DroneHorizontalFlightSolver.ComputeOmniVelocityDelta(
                        VisualPos,
                        v0,
                        targetPos,
                        targetVelocity,
                        profile,
                        out DroneHorizontalFlightSolver.OmniAccelDiagnostics omniDiag
                    )
                    * blend;
                CopyOmniDiagnosticsFromSolver(omniDiag, profile, blend);
            }

            Vector3 v1 = v0 + omniPart;
            DroneSegmentSpeedConstraint speedConstraint = MergeSpeedConstraintForDirectional(profile, s, segment, targetPos);
            LastEffectiveSpeedConstraint = speedConstraint;
            float yaw = currentYawDeg;

            Vector3 dirPart = DroneHorizontalFlightSolver.ComputeDirectionalVelocityDelta(
                VisualPos,
                v1,
                ref yaw,
                targetPos,
                profile,
                in speedConstraint,
                0f,
                out float desiredYaw,
                out float angleDeg,
                out float turnRt,
                out float brakeDist,
                out bool brakeAp
            );
            currentYawDeg = yaw;
            DesiredYaw = desiredYaw;
            LastDirectionalAngleToTargetDeg = angleDeg;
            LastDirectionalTurnRateDegPerTick = turnRt;
            LastBrakingDistanceEstimateCells = brakeDist;
            LastBrakingApplied = brakeAp;

            UpdateDirectionalBankRoll(6f, 0.25f);

            Vector3 deltaV = omniPart + dirPart;
            Velocity += deltaV;
            LastUnifiedAccel = deltaV.magnitude;
            LastSpeedError = LastTargetSpeed - VisualSpeed;
            return;
        }

        targetPos.y = 0f;
        DesiredPos = targetPos;

        Vector3 omniDelta = DroneHorizontalFlightSolver.ComputeOmniVelocityDelta(
            VisualPos,
            Velocity,
            targetPos,
            targetVelocity,
            profile,
            out DroneHorizontalFlightSolver.OmniAccelDiagnostics diag
        );
        CopyOmniDiagnosticsFromSolver(diag, profile, 1f);

        Velocity += omniDelta;
        LastUnifiedAccel = omniDelta.magnitude;
        ApplyOmniVelocityCapsAfterSpringDelta(profile);
        LastSpeedError = LastTargetSpeed - VisualSpeed;
    }

    private void CopyOmniDiagnosticsFromSolver(
        DroneHorizontalFlightSolver.OmniAccelDiagnostics diag,
        FlightKinematicsProfile profile,
        float springDragScale
    )
    {
        LastDistanceError = diag.DistanceError;
        LastRelativeSpeed = diag.RelativeSpeed;
        LastSpringAccel = diag.SpringAccelMag * springDragScale;
        LastDragAccel = diag.DragAccelMag * springDragScale;
        LastSpringOmega = profile.SpringFrequencyHz;
        LastSpringDampingRatio = profile.DampingRatio;
        LastSpringLinearDrag = profile.LinearDrag;
        LastBrakeTerm = LastDragAccel;
    }

    private void ApplyOmniVelocityCapsAfterSpringDelta(FlightKinematicsProfile profile)
    {
        if (profile.OmniMaxSpeedCellsPerSecond <= 0f)
        {
            return;
        }

        float maxPerTick = Math.Max(0.0001f, profile.OmniMaxSpeedCellsPerSecond * TickDeltaSeconds);
        Velocity = Vector3.ClampMagnitude(Velocity, maxPerTick);
    }

    private bool TryProcessDirectionalEntryPhase(
        FlightKinematicsProfile profile,
        DroneFlightStrategy strategy,
        Vector3 targetPos
    )
    {
        if (!directionalEntryActive)
        {
            return false;
        }

        LastDirectionalEntryElapsedTicks = Math.Max(0, _host.CurrentTick() - directionalEntryStartedTick);
        if (!TryResolveFacingYaw(strategy, targetPos, out float targetYaw))
        {
            CompleteDirectionalEntryPhase("NoYawSolution");
            return false;
        }

        LastDirectionalEntryAngleDeg = Mathf.Abs(Mathf.DeltaAngle(currentYawDeg, targetYaw));
        bool timeout = IsDirectionalEntryTimeout(strategy, LastDirectionalEntryElapsedTicks);
        bool aligned = IsDirectionalEntryAligned(strategy, LastDirectionalEntryAngleDeg);
        if (timeout || aligned)
        {
            CompleteDirectionalEntryPhase(timeout ? "Timeout" : "AngleOk");
            return false;
        }

        StepPreAlignYaw(profile, strategy, targetPos);
        UpdateDirectionalBankRoll(6f, 0.25f);

        ApplyDirectionalEntryBrake(profile, strategy);
        LastUnifiedAccel = 0f;
        LastSpeedError = LastTargetSpeed - VisualSpeed;
        return true;
    }

    private void StepPreAlignYaw(FlightKinematicsProfile profile, DroneFlightStrategy strategy, Vector3 targetPos)
    {
        if (!TryResolveFacingYaw(strategy, targetPos, out float targetYaw))
        {
            return;
        }

        float turnPerTick;
        if (profile.DirectionalClampVelocityHeadingTurnRate)
        {
            float speedCellsPerSecond = VisualSpeed * TicksPerSecond;
            turnPerTick = DroneHorizontalFlightSolver.ResolveDirectionalTurnRateDegPerTick(
                profile,
                speedCellsPerSecond
            );
        }
        else
        {
            turnPerTick = Mathf.Max(0.01f, profile.DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed / TicksPerSecond);
        }

        LastDirectionalTurnRateDegPerTick = turnPerTick;
        currentYawDeg = Mathf.MoveTowardsAngle(currentYawDeg, targetYaw, turnPerTick);

        DesiredYaw = targetYaw;
    }

    private bool TryResolveFacingYaw(DroneFlightStrategy strategy, Vector3 targetPos, out float targetYaw)
    {
        if (
            CurrentMobilityMode == DroneMobilityMode.Directional
            && activeYawBasisPolicy == DroneYawBasisPolicy.FollowPath
            && TryResolveActivePathHeadingTargetYaw(out targetYaw)
        )
        {
            lastFacingYawSource = "FollowPathExplicitYaw";
            lastResolvedFacingYaw = targetYaw;
            return true;
        }

        if (
            CurrentMobilityMode == DroneMobilityMode.Directional
            && TryResolveMovementFacingYaw(targetPos, out targetYaw)
        )
        {
            lastFacingYawSource = "DirectionalMovementPriority";
            lastResolvedFacingYaw = targetYaw;
            return true;
        }

        switch (activeYawBasisPolicy)
        {
            case DroneYawBasisPolicy.HoldCurrent:
                targetYaw = currentYawDeg;
                lastFacingYawSource = "HoldCurrentNoYaw";
                lastResolvedFacingYaw = targetYaw;
                return false;
            case DroneYawBasisPolicy.FaceVelocity:
                Vector3 flatVelocity = new(Velocity.x, 0f, Velocity.z);
                if (flatVelocity.sqrMagnitude < 0.0001f)
                {
                    targetYaw = currentYawDeg;
                    lastFacingYawSource = "FaceVelocityNoVelocity";
                    lastResolvedFacingYaw = targetYaw;
                    return false;
                }

                targetYaw = Quaternion.LookRotation(flatVelocity, Vector3.up).eulerAngles.y;
                lastFacingYawSource = "FaceVelocity";
                lastResolvedFacingYaw = targetYaw;
                return true;
            case DroneYawBasisPolicy.FaceTarget:
                if (_facing.TryGetCombatTargetFacingYaw(VisualPos, out float combatYaw))
                {
                    targetYaw = combatYaw;
                    lastFacingYawSource = "FaceTargetCombat";
                    lastResolvedFacingYaw = targetYaw;
                    return true;
                }

                targetYaw = currentYawDeg;
                lastFacingYawSource = "FaceTargetNoCombat";
                lastResolvedFacingYaw = targetYaw;
                return false;
            case DroneYawBasisPolicy.FollowPath:
                bool resolvedPathYaw = TryResolveActivePathHeadingTargetYaw(out targetYaw)
                    || TryResolveMovementFacingYaw(targetPos, out targetYaw);
                lastFacingYawSource = resolvedPathYaw ? "FollowPathExplicitOrMovement" : "FollowPathNoYaw";
                lastResolvedFacingYaw = targetYaw;
                return resolvedPathYaw;
            case DroneYawBasisPolicy.FixedUp:
                targetYaw = 0f;
                lastFacingYawSource = "FixedUp";
                lastResolvedFacingYaw = targetYaw;
                return true;
            default:
                targetYaw = currentYawDeg;
                lastFacingYawSource = "DefaultNoYaw";
                lastResolvedFacingYaw = targetYaw;
                return false;
        }
    }

    private bool TryResolveMovementFacingYaw(Vector3 targetPos, out float targetYaw)
    {
        if (
            HasActivePathPlan
            && activePathPlan != null
            && activePathIndex >= 0
            && activePathIndex < activePathPlan.Nodes.Count
        )
        {
            DronePathNode activeNode = activePathPlan.Nodes[activePathIndex];
            Vector3? hp = activeNode.HeadingTargetPosition;
            if (hp.HasValue)
            {
                Vector3 toHeading = hp.Value - VisualPos;
                toHeading.y = 0f;
                if (toHeading.sqrMagnitude >= 0.0001f)
                {
                    targetYaw = Quaternion.LookRotation(toHeading, Vector3.up).eulerAngles.y;
                    return true;
                }
            }

            Vector3 toPathNode = activeNode.Position - VisualPos;
            toPathNode.y = 0f;
            if (toPathNode.sqrMagnitude >= 0.0001f)
            {
                targetYaw = Quaternion.LookRotation(toPathNode, Vector3.up).eulerAngles.y;
                return true;
            }
        }

        Vector3 toTarget = targetPos - VisualPos;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude >= 0.0001f)
        {
            targetYaw = Quaternion.LookRotation(toTarget, Vector3.up).eulerAngles.y;
            return true;
        }

        Vector3 flatVelocity = new(Velocity.x, 0f, Velocity.z);
        if (flatVelocity.sqrMagnitude >= 0.0001f)
        {
            targetYaw = Quaternion.LookRotation(flatVelocity, Vector3.up).eulerAngles.y;
            return true;
        }

        targetYaw = currentYawDeg;
        return false;
    }

    private bool TryResolveActivePathHeadingTargetYaw(out float targetYaw)
    {
        if (
            HasActivePathPlan
            && activePathPlan != null
            && activePathIndex >= 0
            && activePathIndex < activePathPlan.Nodes.Count
        )
        {
            DronePathNode activeNode = activePathPlan.Nodes[activePathIndex];
            if (activeNode.FixedYawDeg.HasValue)
            {
                targetYaw = activeNode.FixedYawDeg.Value;
                return true;
            }

            Vector3? hp = activeNode.HeadingTargetPosition;
            if (hp.HasValue)
            {
                Vector3 toHeading = hp.Value - VisualPos;
                toHeading.y = 0f;
                if (toHeading.sqrMagnitude >= 0.0001f)
                {
                    targetYaw = Quaternion.LookRotation(toHeading, Vector3.up).eulerAngles.y;
                    return true;
                }
            }
        }

        targetYaw = currentYawDeg;
        return false;
    }

    private static bool IsDirectionalEntryAligned(DroneFlightStrategy strategy, float angleDeg)
    {
        float tolerance = Mathf.Clamp(strategy.DirectionalEntryAlignToleranceDeg, 0.1f, 180f);
        return angleDeg <= tolerance;
    }

    private static bool IsDirectionalEntryTimeout(DroneFlightStrategy strategy, int elapsedTicks)
    {
        int maxTicks = Math.Max(0, strategy.DirectionalEntryMaxAlignTicks);
        return elapsedTicks >= maxTicks;
    }

    private void ApplyDirectionalEntryBrake(FlightKinematicsProfile profile, DroneFlightStrategy strategy)
    {
        float maxDecel = Math.Max(0f, profile.CoastAndDirectionalEntryDecelCellsPerSecondSq);
        float scale = Math.Max(0f, strategy.DirectionalEntryBrakeDecelScale);
        float maxDelta = maxDecel * TickDeltaSeconds * TickDeltaSeconds * scale;
        float minSpeedPerTick = Math.Max(0f, strategy.DirectionalEntryMinSpeedCs) * TickDeltaSeconds;
        Vector2 horizontal = new(Velocity.x, Velocity.z);
        float currentSpeed = horizontal.magnitude;
        if (currentSpeed <= 0.000001f)
        {
            LastBrakeTerm = maxDelta;
            return;
        }

        float nextSpeed = Mathf.MoveTowards(currentSpeed, minSpeedPerTick, maxDelta);
        float ratio = nextSpeed / Math.Max(0.000001f, currentSpeed);
        Velocity = new Vector3(Velocity.x * ratio, Velocity.y, Velocity.z * ratio);
        LastBrakeTerm = maxDelta;
    }

    private void UpdateDirectionalBankRoll(float maxBankAbs, float lerp)
    {
        float yawDeltaForBank = Mathf.DeltaAngle(currentYawDeg, DesiredYaw);
        BankRoll = Mathf.Lerp(BankRoll, Mathf.Clamp(-yawDeltaForBank * 0.15f, -maxBankAbs, maxBankAbs), lerp);
    }

    private static int ResolveOmniModeReachTicks(DroneFlightStrategy s)
    {
        if (s.MobilityOmniModeReachTicks > 0)
        {
            return Mathf.Max(1, s.MobilityOmniModeReachTicks);
        }

        return Mathf.Max(1, s.MobilityOmniDirectionalReachTicks);
    }

    private static float ResolveOmniModeReachCenterCells(FlightKinematicsProfile profile, DroneFlightStrategy s)
    {
        float omniSpeed = Mathf.Max(0.01f, profile.OmniMaxSpeedCellsPerSecond);
        int reachTicks = ResolveOmniModeReachTicks(s);
        return omniSpeed * (reachTicks / TicksPerSecond);
    }

    private static void ResolveOmniDirectionalBandEdges(
        FlightKinematicsProfile profile,
        DroneFlightStrategy s,
        out float omniInnerEnter,
        out float directionalOuterEnter
    )
    {
        float hysteresis = Mathf.Max(0f, s.ModeSwitchHysteresisCells);
        float center = ResolveOmniModeReachCenterCells(profile, s);
        omniInnerEnter = Mathf.Max(0f, center - hysteresis);
        directionalOuterEnter = center + hysteresis;
    }

    private static void ComputeMobilityZoneGeometry(
        Vector3 visualPos,
        Vector3 targetPos,
        FlightKinematicsProfile profile,
        DroneFlightStrategy s,
        float mobilityDistanceBiasCells,
        out float distanceRaw,
        out float etaOmni,
        out bool withinOmniRange,
        out bool beyondDirectionalRange
    )
    {
        Vector3 vp = visualPos;
        vp.y = 0f;
        Vector3 tp = targetPos;
        tp.y = 0f;
        distanceRaw = (tp - vp).magnitude;
        float dMode = distanceRaw + mobilityDistanceBiasCells;
        float omniSpeed = Math.Max(0.01f, profile.OmniMaxSpeedCellsPerSecond);
        etaOmni = distanceRaw / omniSpeed * TicksPerSecond;
        ResolveOmniDirectionalBandEdges(profile, s, out float omniEnterD, out float directionalEnterD);
        withinOmniRange = dMode <= omniEnterD;
        beyondDirectionalRange = dMode >= directionalEnterD;
    }

    private static float GetOmniInnerEnterDistanceCells(FlightKinematicsProfile profile, DroneFlightStrategy s)
    {
        ResolveOmniDirectionalBandEdges(profile, s, out float omniInnerEnter, out _);
        return omniInnerEnter;
    }

    private DroneMobilityMode ResolveDesiredMobilityMode(
        FlightKinematicsProfile profile,
        DroneFlightStrategy strategy,
        Vector3 targetPos,
        float mobilityDistanceBiasCells,
        DroneMobilityMode? preferredMobility
    )
    {
        DroneFlightStrategy s = strategy ?? DroneFlightStrategy.Default;
        bool canOmni = s.CanOmniMobility;
        bool canDirectional = s.CanDirectionalMobility;
        if (!canOmni && !canDirectional)
        {
            canOmni = true;
        }

        if (!canDirectional)
        {
            LastModeDecisionReason = "DirectionalDisabled";
            return DroneMobilityMode.Omni;
        }

        if (!canOmni)
        {
            LastModeDecisionReason = "OmniDisabled";
            return DroneMobilityMode.Directional;
        }

        if (preferredMobility.HasValue)
        {
            if (preferredMobility.Value == DroneMobilityMode.Omni && canOmni)
            {
                LastModeDecisionReason = "PreferredOmni";
                return DroneMobilityMode.Omni;
            }

            if (preferredMobility.Value == DroneMobilityMode.Directional && canDirectional)
            {
                LastModeDecisionReason = "PreferredDirectional";
                return DroneMobilityMode.Directional;
            }
        }

        ComputeMobilityZoneGeometry(
            VisualPos,
            targetPos,
            profile,
            s,
            mobilityDistanceBiasCells,
            out float distance,
            out float etaOmni,
            out bool withinOmniRange,
            out bool beyondDirectionalRange
        );
        LastModeDecisionDistance = distance;
        LastModeDecisionEtaOmniTicks = etaOmni;
        if (withinOmniRange)
        {
            LastModeDecisionReason = "WithinOmniReach";
            return DroneMobilityMode.Omni;
        }

        if (beyondDirectionalRange)
        {
            LastModeDecisionReason = "BeyondDirectionalReach";
            return DroneMobilityMode.Directional;
        }

        LastModeDecisionReason = "KeepByMiddleBand";
        return CurrentMobilityMode;
    }

    private void MaybeSwitchMobilityMode(DroneMobilityMode desiredMode, DroneFlightStrategy strategy)
    {
        if (desiredMode == CurrentMobilityMode)
        {
            return;
        }

        int tick = _host.CurrentTick();
        DroneFlightStrategy s = strategy ?? DroneFlightStrategy.Default;
        if (tick - lastMobilityModeSwitchTick < Math.Max(0, s.MinModeHoldTicks))
        {
            LastModeDecisionReason += ":Hold";
            return;
        }

        DroneMobilityMode previousMode = CurrentMobilityMode;
        CurrentMobilityMode = desiredMode;
        lastMobilityModeSwitchTick = tick;
        if (previousMode == DroneMobilityMode.Omni && desiredMode == DroneMobilityMode.Directional)
        {
            StartDirectionalEntryPhase();
        }
        else if (desiredMode == DroneMobilityMode.Omni)
        {
            CompleteDirectionalEntryPhase("SwitchedToOmni");
        }
    }

    private void StartDirectionalEntryPhase()
    {
        directionalEntryStartedTick = _host.CurrentTick();
        LastDirectionalEntryElapsedTicks = 0;
        LastDirectionalEntryAngleDeg = 0f;

        directionalEntryActive = true;
        LastDirectionalEntryExitReason = "Pending";
    }

    private void CompleteDirectionalEntryPhase(string reason)
    {
        directionalEntryActive = false;
        directionalEntryStartedTick = -1;
        LastDirectionalEntryElapsedTicks = 0;
        LastDirectionalEntryAngleDeg = 0f;
        LastDirectionalEntryExitReason = reason;
    }

    private static int ResolveDirectionalToOmniHandoffReachTicks(FlightKinematicsProfile profile)
    {
        int h = profile.DirectionalToOmniHandoffReachTicks;
        if (h <= 0)
        {
            h = 60;
        }

        return Mathf.Max(1, h);
    }

    private static float GetHandoffInnerEnterDistanceCells(FlightKinematicsProfile profile, DroneFlightStrategy s)
    {
        float hysteresis = Mathf.Max(0f, s.ModeSwitchHysteresisCells);
        float omniSpeed = Mathf.Max(0.01f, profile.OmniMaxSpeedCellsPerSecond);
        int reachTicks = ResolveDirectionalToOmniHandoffReachTicks(profile);
        float center = omniSpeed * (reachTicks / TicksPerSecond);
        return Mathf.Max(0f, center - hysteresis);
    }

    private static float PolylineRemainHorizontal(
        Vector3 visualPos,
        IReadOnlyList<DronePathNode> nodes,
        int startIdx,
        int focalIdx
    )
    {
        if (startIdx > focalIdx || nodes == null || focalIdx >= nodes.Count || startIdx < 0)
        {
            return 0f;
        }

        Vector3 v = visualPos;
        v.y = 0f;
        Vector3 p0 = nodes[startIdx].Position;
        p0.y = 0f;
        float sum = (v - p0).magnitude;
        for (int i = startIdx; i < focalIdx; i++)
        {
            Vector3 a = nodes[i].Position;
            a.y = 0f;
            Vector3 b = nodes[i + 1].Position;
            b.y = 0f;
            sum += (b - a).magnitude;
        }

        return sum;
    }

    private bool TryResolvePathSpeedConstraintLookahead(
        FlightKinematicsProfile profile,
        out DroneSegmentSpeedConstraint constraint
    )
    {
        constraint = DroneSegmentSpeedConstraint.Inactive;
        if (!HasActivePathPlan || activePathPlan?.Nodes == null)
        {
            return false;
        }

        IReadOnlyList<DronePathNode> nodes = activePathPlan.Nodes;
        int n = nodes.Count;
        if (n <= 0)
        {
            return false;
        }

        for (int j = activePathIndex; j < n; j++)
        {
            DronePathNode node = nodes[j];
            FlightKinematicsProfile nodeProfile = node.SegmentProfile ?? profile;
            DroneSegmentSpeedConstraint c = DroneSegmentSpeedConstraint.FromPathNode(in node, nodeProfile, j, n);
            if (!c.Active)
            {
                continue;
            }

            float remain = PolylineRemainHorizontal(VisualPos, nodes, activePathIndex, j);
            Vector3 focal = nodes[j].Position;
            focal.y = 0f;
            constraint = new DroneSegmentSpeedConstraint(
                true,
                c.TargetSpeedCellsPerSecond,
                c.ApproachMode,
                remain,
                focal
            );
            return true;
        }

        return false;
    }

    private bool EvaluateHandoffApproachZone(
        FlightKinematicsProfile profile,
        DroneFlightStrategy strategy,
        Vector3 targetPos
    )
    {
        float cap = profile.DirectionalToOmniHandoffMaxSpeedCellsPerSecond;
        if (cap <= 0f)
        {
            return false;
        }

        DroneFlightStrategy s = strategy ?? DroneFlightStrategy.Default;
        Vector3 tp = targetPos;
        tp.y = 0f;
        Vector3 vp = VisualPos;
        vp.y = 0f;
        float distance = (tp - vp).magnitude;
        float omniEnter = GetHandoffInnerEnterDistanceCells(profile, s);
        float omniSpeed = Math.Max(0.01f, profile.OmniMaxSpeedCellsPerSecond);
        float etaOmni = distance / omniSpeed * TicksPerSecond;
        int omniTickGate = ResolveDirectionalToOmniHandoffReachTicks(profile);
        bool withinOmniRange = distance <= omniEnter;
        float speedCs = VisualSpeed * TicksPerSecond;
        DroneHorizontalFlightSolver.EstimateSpeedChangeBrakingTicksAndDistance(
            profile,
            speedCs,
            cap,
            out int ticksBudget,
            out float dNeed
        );
        bool approachingByDist = distance <= omniEnter + dNeed;
        bool approachingByTime = etaOmni <= omniTickGate + ticksBudget;
        return approachingByDist || approachingByTime || withinOmniRange;
    }

    private DroneSegmentSpeedConstraint MergeSpeedConstraintForDirectional(
        FlightKinematicsProfile profile,
        DroneFlightStrategy strategy,
        SegmentResolution segment,
        Vector3 targetPos
    )
    {
        DroneFlightStrategy s = strategy ?? DroneFlightStrategy.Default;
        DroneSegmentSpeedConstraint pathCandidate = DroneSegmentSpeedConstraint.Inactive;
        lastDirectionalSpeedConstraintSource = "Inactive";

        if (profile.EnablePathSpeedConstraintPlanner)
        {
            if (HasActivePathPlan && activePathPlan?.Nodes != null && activePathPlan.Nodes.Count > 0)
            {
                TryResolvePathSpeedConstraintLookahead(profile, out pathCandidate);
            }
            else
            {
                DroneSegmentSpeedConstraint t = segment.PathSpeedConstraintTemplate;
                if (t.Active)
                {
                    Vector3 tp = targetPos;
                    tp.y = 0f;
                    Vector3 vp = VisualPos;
                    vp.y = 0f;
                    float remain = (tp - vp).magnitude;
                    pathCandidate = new DroneSegmentSpeedConstraint(
                        true,
                        t.TargetSpeedCellsPerSecond,
                        t.ApproachMode,
                        remain,
                        tp
                    );
                }
            }
        }

        bool pathInZone = false;
        if (pathCandidate.Active)
        {
            float speedCs = VisualSpeed * TicksPerSecond;
            pathInZone = DroneHorizontalFlightSolver.IsSpeedConstraintInZone(
                profile,
                speedCs,
                pathCandidate.TargetSpeedCellsPerSecond,
                pathCandidate.RemainDistanceCells,
                pathCandidate.ApproachMode,
                out _
            );
        }

        if (pathCandidate.Active && pathCandidate.ApproachMode == DroneSpeedApproachMode.HardBrake && pathInZone)
        {
            lastDirectionalSpeedConstraintSource = "PathHardBrake";
            return pathCandidate;
        }

        if (pathCandidate.Active && pathCandidate.ApproachMode == DroneSpeedApproachMode.Predictive && pathInZone)
        {
            lastDirectionalSpeedConstraintSource = "PathPredictive";
            return pathCandidate;
        }

        if (
            profile.EnableDirectionalToOmniHandoffSpeedCap
            && !segment.SuppressHandoffSlow
            && s.CanOmniMobility
            && EvaluateHandoffApproachZone(profile, strategy, targetPos)
        )
        {
            Vector3 tp = targetPos;
            tp.y = 0f;
            Vector3 vp = VisualPos;
            vp.y = 0f;
            float dist = (tp - vp).magnitude;
            lastDirectionalSpeedConstraintSource = "DirectionalToOmniHandoff";
            return new DroneSegmentSpeedConstraint(
                true,
                profile.DirectionalToOmniHandoffMaxSpeedCellsPerSecond,
                DroneSpeedApproachMode.Predictive,
                dist,
                tp
            );
        }

        return DroneSegmentSpeedConstraint.Inactive;
    }

    private void TrySnapToStillTarget(FlightKinematicsProfile profile, Vector3 targetPos)
    {
        float targetSpeedThreshold = Math.Max(0f, profile.SnapTargetSpeedPerTick);
        if (estimatedTargetVelocity.sqrMagnitude > targetSpeedThreshold * targetSpeedThreshold)
        {
            return;
        }

        Vector3 toTarget = targetPos - VisualPos;
        toTarget.y = 0f;
        float snapDistance = Math.Max(0f, profile.SnapDistance);
        float snapSpeed = Math.Max(0f, profile.SnapSpeedPerTick);
        if (toTarget.sqrMagnitude > snapDistance * snapDistance || Velocity.sqrMagnitude > snapSpeed * snapSpeed)
        {
            return;
        }

        VisualPos = targetPos;
        Velocity = Vector3.zero;
        LastSnapApplied = true;
    }

    private static Vector3 MoveVelocityToward(Vector3 currentVelocity, Vector3 targetVelocity, float maxDecelCellsPerSecondSq)
    {
        float maxDelta = Math.Max(0.00001f, maxDecelCellsPerSecondSq * TickDeltaSeconds * TickDeltaSeconds);
        return Vector3.MoveTowards(currentVelocity, targetVelocity, maxDelta);
    }

    /// <summary>叠加高度/呼吸后的最终绘制位置（RealtimeOnly 实体侧 Thing 调用）。</summary>
    public Vector3 GetVisualDrawPos()
    {
        EnsureVisualInitialized();
        EnsureHoverBobbingInitialized();
        int ticks = _host.CurrentTick();
        FlightKinematicsProfile profile = activeFlightProfile ?? ProfileTestSettingStorage.LiveDefault;
        Vector3 pos = VisualPos;
        pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
        pos.z += profile.HoverBase;
        if (profile.UseHoverBobbing)
        {
            float bobHz = profile.HoverBobSpeed > 0f ? profile.HoverBobSpeed : 0.12f;
            float bobTick =
                hoverZBobPhase
                + ticks * Tau * bobHz * hoverZBobSpeedMultiplier * TickDeltaSeconds;
            pos.z += Mathf.Sin(bobTick) * profile.HoverAmplitude;
        }
        pos.x += profile.HoverXBase;
        if (profile.UseHoverXBobbing)
        {
            float xBobHz = profile.HoverXBobSpeed > 0f ? profile.HoverXBobSpeed : 0.12f;
            float xBobTick =
                hoverXBobPhase
                + ticks * Tau * xBobHz * hoverXBobSpeedMultiplier * TickDeltaSeconds;
            pos.x += Mathf.Sin(xBobTick) * profile.HoverXAmplitude;
        }

        return pos;
    }

    private void EnsureHoverBobbingInitialized()
    {
        if (hoverBobbingInitialized)
        {
            return;
        }

        int baseSeed = (_host.DroneThing?.thingIDNumber ?? 0) ^ ((_host.OwnerThing?.thingIDNumber ?? 0) * 397);
        FlightKinematicsProfile profile = activeFlightProfile ?? ProfileTestSettingStorage.LiveDefault;
        int syncKey = profile.HoverSyncFrequencyKey;

        hoverZBobPhase = DeterministicUnitFloat(baseSeed) * Tau;
        hoverXBobPhase = DeterministicUnitFloat(baseSeed ^ 0x27D4EB2D) * Tau;
        hoverZBobSpeedMultiplier = ResolveHoverSpeedMultiplier(baseSeed ^ 0x5F3759DF, syncKey);
        hoverXBobSpeedMultiplier = ResolveHoverSpeedMultiplier(baseSeed ^ unchecked((int)0x9E3779B9u), syncKey);
        hoverBobbingInitialized = true;
    }

    private static float ResolveHoverSpeedMultiplier(int droneSeed, int syncKey)
    {
        int speedSeed = syncKey >= 0 ? syncKey ^ 0x45D9F3B : droneSeed;
        float speed01 = DeterministicUnitFloat(speedSeed);
        return Mathf.Lerp(0.9f, 1.1f, speed01);
    }

    private static float DeterministicUnitFloat(int seed)
    {
        unchecked
        {
            uint x = (uint)seed;
            x ^= 2747636419u;
            x *= 2654435769u;
            x ^= x >> 16;
            x *= 2654435769u;
            x ^= x >> 16;
            return (x & 0x00FFFFFFu) / 16777215f;
        }
    }

    /// <summary>当前机头偏航（度），供绘制旋转使用。</summary>
    public float GetCurrentYaw()
    {
        return currentYawDeg;
    }

    /// <summary><see cref="VisualPos"/> 对应的地图格（逻辑水平面）。</summary>
    public IntVec3 GetVisualLogicCell()
    {
        return VisualPos.ToIntVec3();
    }

    private void UpdateFacingFromStrategy(FlightKinematicsProfile profile, DroneFlightStrategy strategy, float turnLerp)
    {
        DroneFlightStrategy s = strategy ?? DroneFlightStrategy.Default;
        if (!TryResolveFacingYaw(s, DesiredPos, out float resolvedYaw))
        {
            DesiredYaw = currentYawDeg;
        }
        else
        {
            DesiredYaw = resolvedYaw;
        }

        if (profile.BodyYawUseStepLimitedTurn)
        {
            currentYawDeg = Mathf.MoveTowardsAngle(
                currentYawDeg,
                DesiredYaw,
                Math.Max(0.01f, profile.BodyYawMaxTurnStepDegPerTick)
            );
        }
        else
        {
            currentYawDeg = Mathf.LerpAngle(currentYawDeg, DesiredYaw, Mathf.Clamp01(turnLerp));
        }

        float yawDelta = Mathf.DeltaAngle(currentYawDeg, DesiredYaw);
        BankRoll = Mathf.Lerp(BankRoll, Mathf.Clamp(-yawDelta * 0.15f, -4f, 4f), 0.2f);
    }

}
