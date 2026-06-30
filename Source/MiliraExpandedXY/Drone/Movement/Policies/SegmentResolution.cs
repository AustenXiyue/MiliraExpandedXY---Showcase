using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Enums;

namespace MiliraExpandedXY.Drone.Movement.Policies;

/// <summary>段策略输出：本段使用的剖面、机动偏好、吸附与路径限速模板。</summary>
internal readonly struct SegmentResolution
{
    /// <summary>冻结解析结果。</summary>
    internal SegmentResolution(
        FlightKinematicsProfile profile,
        float mobilityDistanceBiasCells,
        DroneMobilityMode? preferredMobility,
        bool allowSnap,
        bool suppressHandoffSlow,
        bool suppressRcsJets,
        DroneSegmentSpeedConstraint pathSpeedConstraintTemplate
    )
    {
        Profile = profile;
        MobilityDistanceBiasCells = mobilityDistanceBiasCells;
        PreferredMobility = preferredMobility;
        AllowSnap = allowSnap;
        SuppressHandoffSlow = suppressHandoffSlow;
        SuppressRcsJets = suppressRcsJets;
        PathSpeedConstraintTemplate = pathSpeedConstraintTemplate;
    }

    /// <summary>本段活动剖面。</summary>
    internal FlightKinematicsProfile Profile { get; }

    /// <summary>模式切换距离偏置。</summary>
    internal float MobilityDistanceBiasCells { get; }

    /// <summary>建议机动模式。</summary>
    internal DroneMobilityMode? PreferredMobility { get; }

    /// <summary>是否允许到点吸附。</summary>
    internal bool AllowSnap { get; }
    /// <summary>Transit 途经点：不触发 Omni 交接 Predictive 压速。</summary>
    internal bool SuppressHandoffSlow { get; }
    internal bool SuppressRcsJets { get; }
    /// <summary>当前路径节点上的速度约束模板；<see cref="DroneSegmentSpeedConstraint.RemainDistanceCells"/> 由 Runtime lookahead 填写。</summary>
    /// <summary>当前路径节点上的速度约束模板。</summary>
    internal DroneSegmentSpeedConstraint PathSpeedConstraintTemplate { get; }

    /// <summary>无路径节点时的默认解析。</summary>
    internal static SegmentResolution ForDefault(FlightKinematicsProfile profile)
    {
        return new SegmentResolution(
            profile,
            mobilityDistanceBiasCells: 0f,
            preferredMobility: null,
            allowSnap: true,
            suppressHandoffSlow: false,
            suppressRcsJets: false,
            pathSpeedConstraintTemplate: DroneSegmentSpeedConstraint.CreateDefaultPathConstraint(profile)
        );
    }
}
