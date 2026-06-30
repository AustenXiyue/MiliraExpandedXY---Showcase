using System;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

/// <summary>Owner-guard kite session refreshes an owner-centric attack anchor around a locked target and follows it smoothly.</summary>
/// <remarks>Currently created by <see cref="GarrisonInnerTacticModule"/>.</remarks>
internal sealed class OwnerGuardKiteTacticSession : IDroneTacticSession, IDroneAnchorOffsetProvider
{
    private const float IdleFollowVelocityAttenuationFactor = 0.42f;
    private const float DefaultMinPivotRadiusCells = 6f;
    private const int DefaultMaxAnchorSampleTries = 12;
    private const int DefaultOwnerFallbackRadiusCells = 3;

    private readonly DecisionUnitSpec spec;
    private readonly Pawn lockedTarget;
    private readonly float exitIfOwnerDistanceAboveCells;
    private readonly Predicate<Pawn> targetFilter;
    private IntVec3 combatAnchorCell;
    private Vector3 combatAnchorOffset;
    private Vector3 combatHeadingTargetPos;

    public OwnerGuardKiteTacticSession(
        DecisionUnitSpec spec,
        Pawn lockedTarget,
        float exitIfOwnerDistanceAboveCells = -1f,
        float minPivotRadiusCells = DefaultMinPivotRadiusCells,
        int maxAnchorSampleTries = DefaultMaxAnchorSampleTries,
        int ownerFallbackRadiusCells = DefaultOwnerFallbackRadiusCells,
        bool requireTargetLineOfSight = true,
        bool useTargetRingEdgeAnchors = false,
        Predicate<Pawn> targetFilter = null
    )
    {
        this.spec = spec;
        this.lockedTarget = lockedTarget;
        this.exitIfOwnerDistanceAboveCells = exitIfOwnerDistanceAboveCells;
        this.targetFilter = targetFilter;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        float maxRange =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec)?.Config?.rangeCells
            ?? 40f;
        context.DesiredCombatDistance = maxRange * 1.5f;
        context.TempTarget = lockedTarget;
        context.TempThingTarget = lockedTarget;
        context.Movement.AttenuateHorizontalVelocity(IdleFollowVelocityAttenuationFactor);
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
        Vector3 anchorPos = ResolveOwnerFollowAnchorPos(context);
        combatAnchorCell = anchorPos.ToIntVec3();
        if (combatAnchorCell.IsValid)
        {
            context.Movement.ResetFollowMovement(combatAnchorCell);
            ApplyOwnerFollow(context, anchorPos);
        }
    }

    public void TickActing(DroneRuntimeContext context)
    {
        Thing scannerThing = context?.GetScannerThing();
        Pawn target = lockedTarget;
        if (scannerThing == null || target == null)
        {
            return;
        }

        Vector3 anchorPos = ResolveOwnerFollowAnchorPos(context);
        combatAnchorCell = anchorPos.ToIntVec3();
        if (!combatAnchorCell.IsValid)
        {
            context.Movement.ClearFlightCommand();
            return;
        }

        context.TempTarget = target;
        context.TempThingTarget = target;
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
        ApplyOwnerFollow(context, anchorPos);
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        Pawn target = lockedTarget;
        if (context == null || target == null || target.Destroyed || target.Dead || !context.IsPawnHostileTarget(target))
        {
            return true;
        }

        if (target.Downed)
        {
            return true;
        }

        if (targetFilter != null && !targetFilter(target))
        {
            return true;
        }

        if (exitIfOwnerDistanceAboveCells > 0f)
        {
            IntVec3 origin = OwnerEngageSpatial.ResolveOwnerEngageOriginCell(context);
            if (origin.IsValid && origin.DistanceTo(target.Position) > exitIfOwnerDistanceAboveCells)
            {
                return true;
            }
        }

        return OwnerEngageSpatial.IsBeyondOwnerEngageRange(context, target);
    }

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        if (context != null && context.TempTarget == lockedTarget)
        {
            context.TempTarget = null;
        }

        if (context != null && context.TempThingTarget == lockedTarget)
        {
            context.TempThingTarget = null;
        }
    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context) =>
        context != null
        && context.IsPawnHostileTarget(lockedTarget)
        && (targetFilter == null || targetFilter(lockedTarget))
            ? lockedTarget
            : null;

    public bool TryGetAnchorOffset(out Vector3 offset)
    {
        offset = combatAnchorOffset;
        return combatAnchorCell.IsValid;
    }

    private Vector3 ResolveOwnerFollowAnchorPos(DroneRuntimeContext context)
    {
        Vector3 headingTargetPos = ResolveEnemyHeadingTargetPos();
        if (OwnerFormationUtility.TryResolveSlot(context, out OwnerFormationSlot slot, headingTargetPos))
        {
            combatAnchorOffset = slot.Offset;
            combatHeadingTargetPos = headingTargetPos;
            return slot.AnchorPos;
        }

        if (!combatAnchorCell.IsValid)
        {
            combatAnchorOffset = DroneAnchorUtility.PickRandomOffsetInRing(2f, 2f);
        }

        combatHeadingTargetPos = headingTargetPos;
        if (context?.HasTrackableOwnerAnchor == true)
        {
            return DroneAnchorUtility.ResolveAnchorPos(context.GetOwnerAnchorPos(), combatAnchorOffset);
        }

        return context?.DroneThing != null ? context.GetDroneLogicWorldPos() : Vector3.zero;
    }

    private Vector3 ResolveEnemyHeadingTargetPos()
    {
        Vector3 heading = lockedTarget != null ? lockedTarget.DrawPos : Vector3.zero;
        heading.y = 0f;
        return heading;
    }

    private void ApplyOwnerFollow(DroneRuntimeContext context, Vector3 anchorPos)
    {
        if (context.Movement.PathSequenceAdvanceEnabled)
        {
            return;
        }

        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                anchorPos,
                "GarrisonOwnerFollow",
                null,
                DronePathApproachStyle.Default,
                ProfileTestSettingStorage.LiveDefault,
                headingTargetPosition: combatHeadingTargetPos,
                minHoldTicksAfterReach: 1
            ),
            "GarrisonOwnerFollow"
        );
    }
}
