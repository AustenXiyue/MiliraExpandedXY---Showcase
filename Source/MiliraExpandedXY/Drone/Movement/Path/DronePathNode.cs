using UnityEngine;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Enums;

namespace MiliraExpandedXY.Drone.Path;

internal readonly struct DronePathNode
{
    internal DronePathNode(
        Vector3 position,
        string tag = null,
        float? reachRadiusCells = null,
        DronePathApproachStyle approachStyle = DronePathApproachStyle.Default,
        FlightKinematicsProfile segmentProfile = null,
        DroneMobilityMode? preferredMobility = null,
        bool? allowSnap = null,
        float? mobilityDistanceBiasCells = null,
        float? segmentTargetSpeedCellsPerSecond = null,
        DroneSpeedApproachMode? segmentSpeedApproachMode = null,
        // Only used when paired with minHoldTicksAfterReach.
        // The movement runtime will not apply this heading unless both values are non-null.
        Vector3? headingTargetPosition = null,
        // Must be non-null together with headingTargetPosition to trigger heading alignment after reach.
        int? minHoldTicksAfterReach = null,
        bool suppressRcsJets = false,
        bool? suppressHandoffSlow = null,
        bool advanceWhenProjectedPast = false,
        float? fixedYawDeg = null
    )
    {
        position.y = 0f;
        Position = position;
        Tag = tag;
        ReachRadiusCells = reachRadiusCells;
        ApproachStyle = approachStyle;
        SegmentProfile = segmentProfile;
        PreferredMobility = preferredMobility;
        AllowSnap = allowSnap;
        MobilityDistanceBiasCells = mobilityDistanceBiasCells;
        SegmentTargetSpeedCellsPerSecond = segmentTargetSpeedCellsPerSecond;
        SegmentSpeedApproachMode = segmentSpeedApproachMode;
        HeadingTargetPosition = headingTargetPosition.HasValue
            ? new Vector3(headingTargetPosition.Value.x, 0f, headingTargetPosition.Value.z)
            : null;
        MinHoldTicksAfterReach = minHoldTicksAfterReach;
        SuppressRcsJets = suppressRcsJets;
        SuppressHandoffSlow = suppressHandoffSlow;
        AdvanceWhenProjectedPast = advanceWhenProjectedPast;
        FixedYawDeg = fixedYawDeg;
    }

    internal Vector3 Position { get; }
    internal string Tag { get; }
    internal float? ReachRadiusCells { get; }
    internal DronePathApproachStyle ApproachStyle { get; }
    internal FlightKinematicsProfile SegmentProfile { get; }
    internal DroneMobilityMode? PreferredMobility { get; }
    internal bool? AllowSnap { get; }
    internal float? MobilityDistanceBiasCells { get; }
    internal float? SegmentTargetSpeedCellsPerSecond { get; }
    internal DroneSpeedApproachMode? SegmentSpeedApproachMode { get; }
    // Only takes effect when MinHoldTicksAfterReach is also non-null.
    internal Vector3? HeadingTargetPosition { get; }
    // Only takes effect when HeadingTargetPosition is also non-null.
    internal int? MinHoldTicksAfterReach { get; }
    internal bool SuppressRcsJets { get; }
    internal bool? SuppressHandoffSlow { get; }
    internal bool AdvanceWhenProjectedPast { get; }
    internal float? FixedYawDeg { get; }
}
