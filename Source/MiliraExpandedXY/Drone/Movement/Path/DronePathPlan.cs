using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Core;
using UnityEngine;

namespace MiliraExpandedXY.Drone.Path;

/// <summary>
/// 有序路径节点列表，供 <see cref="MiliraExpandedXY.Drone.Movement.DroneMovementRuntime.ApplyPathPlan"/> 逐步追逐；支持运行时单点更新与队列删除。
/// </summary>
internal sealed class DronePathPlan
{
    /// <summary>未指定节点到达半径时使用的计划级默认（格）。</summary>
    internal const float DefaultPlanReachRadiusCells = 1f;

    private readonly List<DronePathNode> _nodes;

    /// <summary>拷贝 <paramref name="nodes"/> 为内部列表并记录默认到达半径。</summary>
    internal DronePathPlan(IEnumerable<DronePathNode> nodes, float defaultReachRadiusCells = DefaultPlanReachRadiusCells)
    {
        _nodes = nodes != null ? new List<DronePathNode>(nodes) : new List<DronePathNode>();
        DefaultReachRadiusCells = Math.Max(0.01f, defaultReachRadiusCells);
    }

    /// <summary>只读节点序列。</summary>
    internal IReadOnlyList<DronePathNode> Nodes => _nodes;

    /// <summary>计划级默认到达半径。</summary>
    internal float DefaultReachRadiusCells { get; }

    /// <summary>便捷构造单节点路径。</summary>
    internal static DronePathPlan FromSingle(
        Vector3 position,
        string tag = null,
        float defaultReachRadiusCells = DefaultPlanReachRadiusCells,
        FlightKinematicsProfile segmentProfile = null
    )
    {
        return new DronePathPlan(new[] { new DronePathNode(position, tag, null, DronePathApproachStyle.Default, segmentProfile) }, defaultReachRadiusCells);
    }

    /// <summary>
    /// 仅由 <see cref="MiliraExpandedXY.Drone.Movement.DroneMovementRuntime"/> 用于「单目标跟随」：每 tick 更新唯一节点，不产生新分配。
    /// </summary>
    internal void RuntimeSetSingleFollowNode(
        Vector3 position,
        string tag = null
    )
    {
        position.y = 0f;
        if (_nodes.Count == 1)
        {
            DronePathNode old = _nodes[0];
            _nodes[0] = new DronePathNode(
                position,
                tag,
                old.ReachRadiusCells,
                old.ApproachStyle,
                old.SegmentProfile,
                old.PreferredMobility,
                old.AllowSnap,
                old.MobilityDistanceBiasCells,
                old.SegmentTargetSpeedCellsPerSecond,
                old.SegmentSpeedApproachMode,
                old.HeadingTargetPosition,
                old.MinHoldTicksAfterReach,
                old.SuppressRcsJets,
                old.SuppressHandoffSlow,
                old.AdvanceWhenProjectedPast,
                old.FixedYawDeg
            );
        }
        else
        {
            _nodes.Clear();
            _nodes.Add(new DronePathNode(position, tag));
        }
    }

    internal void RuntimeSetSingleNode(DronePathNode node)
    {
        if (_nodes.Count == 1)
        {
            _nodes[0] = node;
            return;
        }

        _nodes.Clear();
        _nodes.Add(node);
    }

    /// <summary>原地更新某节点世界坐标，保留该节点的策略与 profile 配置。</summary>
    internal void RuntimeSetNodePosition(int index, Vector3 position)
    {
        if (index < 0 || index >= _nodes.Count)
        {
            return;
        }

        DronePathNode n = _nodes[index];
        position.y = 0f;
        _nodes[index] = new DronePathNode(
            position,
            n.Tag,
            n.ReachRadiusCells,
            n.ApproachStyle,
            n.SegmentProfile,
            n.PreferredMobility,
            n.AllowSnap,
            n.MobilityDistanceBiasCells,
            n.SegmentTargetSpeedCellsPerSecond,
            n.SegmentSpeedApproachMode,
            n.HeadingTargetPosition,
            n.MinHoldTicksAfterReach,
            n.SuppressRcsJets,
            n.SuppressHandoffSlow,
            n.AdvanceWhenProjectedPast,
            n.FixedYawDeg
        );
    }

    /// <summary>
    /// 运行时移除某节点（用于路径队列式消费：经过后删除，避免回追旧点）。
    /// </summary>
    internal bool RuntimeRemoveNodeAt(int index)
    {
        if (index < 0 || index >= _nodes.Count)
        {
            return false;
        }

        _nodes.RemoveAt(index);
        return true;
    }
}
