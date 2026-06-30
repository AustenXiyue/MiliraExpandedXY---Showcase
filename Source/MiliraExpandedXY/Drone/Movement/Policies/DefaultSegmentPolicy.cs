using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Path;

namespace MiliraExpandedXY.Drone.Movement.Policies;

/// <summary>
/// 默认段策略：路径节点可覆写剖面；当 <see cref="DronePathApproachStyle.Transit"/> 且非最终节点时，
/// 抑制 handoff 减速与路径限速（作为“途经点”快速穿过）。
/// </summary>
internal sealed class DefaultSegmentPolicy : IDroneSegmentPolicy
{
    /// <summary>
    /// 途经点（<see cref="DronePathApproachStyle.Transit"/> 且非最终节点）用于模式切换的默认距离偏置（格）。
    /// </summary>
    internal const float DefaultTransitMobilityBiasCells = 8f;

    /// <inheritdoc />
    public SegmentResolution Resolve(in SegmentPolicyContext context)
    {
        FlightKinematicsProfile profile = context.FallbackProfile;
        if (context.ActiveNode.HasValue && context.ActiveNode.Value.SegmentProfile != null)
        {
            profile = context.ActiveNode.Value.SegmentProfile;
        }

        SegmentResolution defaults = SegmentResolution.ForDefault(profile);
        if (!context.ActiveNode.HasValue)
        {
            return defaults;
        }

        DronePathNode node = context.ActiveNode.Value;
        bool allowSnap = node.AllowSnap ?? defaults.AllowSnap;
        float mobilityBias = node.MobilityDistanceBiasCells ?? defaults.MobilityDistanceBiasCells;
        bool suppressHandoffSlow = node.SuppressHandoffSlow ?? false;
        DroneSegmentSpeedConstraint pathTemplate = DroneSegmentSpeedConstraint.FromPathNode(
            in node,
            profile,
            context.ActiveNodeIndex,
            context.TotalNodeCount
        );

        if (node.ApproachStyle == DronePathApproachStyle.Transit && !context.IsFinalNode)
        {
            allowSnap = false;
            suppressHandoffSlow = true;
            pathTemplate = DroneSegmentSpeedConstraint.Inactive;
            if (node.MobilityDistanceBiasCells == null)
            {
                mobilityBias = DefaultTransitMobilityBiasCells;
            }
        }

        return new SegmentResolution(
            profile,
            mobilityDistanceBiasCells: mobilityBias,
            preferredMobility: node.PreferredMobility ?? defaults.PreferredMobility,
            allowSnap: allowSnap,
            suppressHandoffSlow: suppressHandoffSlow,
            suppressRcsJets: node.SuppressRcsJets,
            pathSpeedConstraintTemplate: pathTemplate
        );
    }
}
