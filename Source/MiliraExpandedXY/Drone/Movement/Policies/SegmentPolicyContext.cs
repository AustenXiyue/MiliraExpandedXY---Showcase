using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using UnityEngine;

namespace MiliraExpandedXY.Drone.Movement.Policies;

/// <summary>调用 <see cref="IDroneSegmentPolicy.Resolve"/> 时的输入快照。</summary>
internal readonly struct SegmentPolicyContext
{
    /// <summary>构造段策略上下文。</summary>
    internal SegmentPolicyContext(
        FlightKinematicsProfile fallbackProfile,
        DroneFlightStrategy strategy,
        DroneMobilityMode currentMobilityMode,
        Vector3 visualPos,
        Vector3 targetPos,
        DronePathNode? activeNode,
        int activeNodeIndex,
        int totalNodeCount
    )
    {
        FallbackProfile = fallbackProfile;
        Strategy = strategy;
        CurrentMobilityMode = currentMobilityMode;
        VisualPos = visualPos;
        TargetPos = targetPos;
        ActiveNode = activeNode;
        ActiveNodeIndex = activeNodeIndex;
        TotalNodeCount = totalNodeCount;
    }

    /// <summary>无路径节点专用剖面时的回退剖面。</summary>
    internal FlightKinematicsProfile FallbackProfile { get; }

    /// <summary>当前飞行策略。</summary>
    internal DroneFlightStrategy Strategy { get; }

    /// <summary>当前机动模式。</summary>
    internal DroneMobilityMode CurrentMobilityMode { get; }

    /// <summary>机体视觉位置。</summary>
    internal Vector3 VisualPos { get; }

    /// <summary>当前追逐目标点。</summary>
    internal Vector3 TargetPos { get; }

    /// <summary>当前路径节点（若有）。</summary>
    internal DronePathNode? ActiveNode { get; }

    /// <summary>当前节点索引。</summary>
    internal int ActiveNodeIndex { get; }

    /// <summary>路径节点总数。</summary>
    internal int TotalNodeCount { get; }

    /// <summary>是否处于路径模式，且当前节点存在。</summary>
    internal bool IsPathNodeActive => ActiveNode.HasValue;

    /// <summary>当前是否为最后一个路径节点。</summary>
    internal bool IsFinalNode => IsPathNodeActive && ActiveNodeIndex >= TotalNodeCount - 1;
}
