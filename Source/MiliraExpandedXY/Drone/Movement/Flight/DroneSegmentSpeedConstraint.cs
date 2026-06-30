using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using UnityEngine;

namespace MiliraExpandedXY.Drone.Core;

/// <summary>
/// 本 tick Directional 求解使用的速度约束：由路径 lookahead 与 Omni 交接压速合并得到。
/// </summary>
/// <remarks>
/// 由 <see cref="Movement.DroneMovementRuntime"/> 与 <see cref="Movement.Policies.DefaultSegmentPolicy"/> / <see cref="Path.DronePathNode"/> 推导。
/// </remarks>
internal readonly struct DroneSegmentSpeedConstraint
{
    /// <summary>构造一条约束；<paramref name="focalPosition"/> 的 Y 会被压平。</summary>
    internal DroneSegmentSpeedConstraint(
        bool active,
        float targetSpeedCellsPerSecond,
        DroneSpeedApproachMode approachMode,
        float remainDistanceCells,
        Vector3 focalPosition
    )
    {
        Active = active;
        TargetSpeedCellsPerSecond = Mathf.Max(0f, targetSpeedCellsPerSecond);
        ApproachMode = approachMode;
        RemainDistanceCells = Mathf.Max(0f, remainDistanceCells);
        focalPosition.y = 0f;
        FocalPosition = focalPosition;
    }

    /// <summary>本 tick 是否启用限速逻辑。</summary>
    internal bool Active { get; }

    /// <summary>目标水平速率（cells/s）。</summary>
    internal float TargetSpeedCellsPerSecond { get; }

    /// <summary>接近期望速率的方式。</summary>
    internal DroneSpeedApproachMode ApproachMode { get; }

    /// <summary>剩余路径距离（cells），供制动规划使用。</summary>
    internal float RemainDistanceCells { get; }

    /// <summary>约束焦点（例如路径段终点），水平面使用。</summary>
    internal Vector3 FocalPosition { get; }

    /// <summary>不启用路径限速时的单例。</summary>
    internal static DroneSegmentSpeedConstraint Inactive { get; } = new(false, 0f, DroneSpeedApproachMode.Predictive, 0f, Vector3.zero);

    /// <summary>用剖面默认到点速率/模式生成约束。</summary>
    internal static DroneSegmentSpeedConstraint CreateDefaultPathConstraint(FlightKinematicsProfile profile)
    {
        if (profile == null)
        {
            return Inactive;
        }

        return new DroneSegmentSpeedConstraint(
            true,
            profile.DefaultArrivalTargetSpeedCellsPerSecond,
            profile.DefaultArrivalApproachMode,
            0f,
            Vector3.zero
        );
    }

    /// <summary>
    /// 与 DefaultSegmentPolicy 规则一致：Transit 且非终点不参与路径速度约束。
    /// </summary>
    internal static DroneSegmentSpeedConstraint FromPathNode(
        in DronePathNode node,
        FlightKinematicsProfile fallbackProfile,
        int nodeIndex,
        int totalNodeCount
    )
    {
        FlightKinematicsProfile p = node.SegmentProfile ?? fallbackProfile;
        if (p == null)
        {
            return Inactive;
        }

        bool isFinal = totalNodeCount <= 0 || nodeIndex >= totalNodeCount - 1;
        if (node.ApproachStyle == DronePathApproachStyle.Transit && !isFinal)
        {
            return Inactive;
        }

        float target = node.SegmentTargetSpeedCellsPerSecond ?? p.DefaultArrivalTargetSpeedCellsPerSecond;
        DroneSpeedApproachMode mode = node.SegmentSpeedApproachMode ?? p.DefaultArrivalApproachMode;
        Vector3 focal = node.Position;
        focal.y = 0f;
        return new DroneSegmentSpeedConstraint(true, target, mode, 0f, focal);
    }
}
