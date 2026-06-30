using System;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal sealed class IdleWanderPlannerParams
{
    public float VelocityAttenuationFactor = 0.42f;
    public string FlightCommandKind = "IdleHover";
    public bool HasFixedAnchorOffset;
    public Vector3 FixedAnchorOffset;
}

internal sealed class IdleWanderTacticSession : IDroneTacticSession, IDroneAnchorOffsetProvider
{
    private const float MovementReapplyDistanceSq = 0.0025f;
    private const float YawReapplyDegrees = 0.1f;

    private readonly IdleWanderPlannerParams p;
    private IntVec3 idleAnchorCell;
    private Vector3 idleAnchorOffset;
    private Vector3 idleHeadingTargetPos;
    private bool hasFormationSlot;
    private int formationSlotIndex = -1;
    private int formationParticipantCount;
    private float formationYawDeg;
    private bool hasAppliedIdleFollow;
    private Vector3 lastAppliedAnchorPos;
    private Vector3 lastAppliedHeadingTargetPos;
    private float lastAppliedFormationYawDeg;
    private bool lastAppliedHasFormationSlot;

    public IdleWanderTacticSession(IdleWanderPlannerParams plannerParams = null)
    {
        p = plannerParams ?? new IdleWanderPlannerParams();
    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context) => null;

    public bool TryGetAnchorOffset(out Vector3 offset)
    {
        offset = idleAnchorOffset;
        return idleAnchorCell.IsValid;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        context.TempTarget = null;
        Vector3 anchorPos = ResolveIdleAnchorPose(context);
        idleAnchorCell = anchorPos.ToIntVec3();
        context.Movement.AttenuateHorizontalVelocity(p.VelocityAttenuationFactor);
        context.Movement.ResetFollowMovement(idleAnchorCell);
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
        context.Movement.SetYawBasisPolicy(hasFormationSlot ? DroneYawBasisPolicy.FollowPath : DroneYawBasisPolicy.FixedUp);
        if (idleAnchorCell.IsValid)
        {
            ApplyIdleFollow(context, anchorPos);
        }

    }

    public void TickActing(DroneRuntimeContext context)
    {
        Vector3 anchorPos = ResolveIdleAnchorPose(context);
        idleAnchorCell = anchorPos.ToIntVec3();
        if (!idleAnchorCell.IsValid)
        {
            context.Movement.ClearFlightCommand();
            hasAppliedIdleFollow = false;
            return;
        }

        ApplyIdleFollow(context, anchorPos);
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        if (context.IsPawnAttackable(context.TempTarget))
        {
            return true;
        }

        return false;
    }

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
    }

    private static Vector3 ResolveFollowAnchorPos(DroneRuntimeContext context, Vector3 offset)
    {
        if (context?.HasTrackableOwnerAnchor == true)
        {
            Vector3 ownerPos = context.GetOwnerAnchorPos();
            return DroneAnchorUtility.ResolveAnchorPos(ownerPos, offset);
        }

        if (context?.DroneThing != null)
        {
            return context.GetDroneLogicWorldPos();
        }

        return Vector3.zero;
    }

    private Vector3 ResolveIdleAnchorPose(DroneRuntimeContext context)
    {
        if (!p.HasFixedAnchorOffset && OwnerFormationUtility.TryResolveSlot(context, out OwnerFormationSlot slot))
        {
            hasFormationSlot = true;
            idleAnchorOffset = slot.Offset;
            idleHeadingTargetPos = slot.HeadingTargetPos;
            formationSlotIndex = slot.SlotIndex;
            formationParticipantCount = slot.ParticipantCount;
            formationYawDeg = slot.YawDeg;
            context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
            return slot.AnchorPos;
        }

        hasFormationSlot = false;
        formationSlotIndex = -1;
        formationParticipantCount = 0;
        formationYawDeg = 0f;
        if (p.HasFixedAnchorOffset)
        {
            idleAnchorOffset = DroneAnchorUtility.ClampOffsetToRing(p.FixedAnchorOffset, 2f, 2f);
        }
        else if (!idleAnchorCell.IsValid)
        {
            idleAnchorOffset = DroneAnchorUtility.PickRandomOffsetInRing(2f, 2f);
        }

        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FixedUp);
        return ResolveFollowAnchorPos(context, idleAnchorOffset);
    }

    private DronePathNode BuildIdleHoverPathNode(Vector3 anchorPos)
    {
        return new DronePathNode(
            anchorPos,
            p.FlightCommandKind,
            null,
            DronePathApproachStyle.Default,
            ProfileTestSettingStorage.LiveDefault,
            headingTargetPosition: hasFormationSlot ? idleHeadingTargetPos : null,
            minHoldTicksAfterReach: hasFormationSlot ? 1 : null,
            fixedYawDeg: hasFormationSlot ? formationYawDeg : null
        );
    }

    private void ApplySingleAnchorFollow(DroneRuntimeContext context, Vector3 anchorPos)
    {
        anchorPos.y = 0f;
        Vector3 headingPos = idleHeadingTargetPos;
        headingPos.y = 0f;
        if (hasAppliedIdleFollow
            && lastAppliedHasFormationSlot == hasFormationSlot
            && string.Equals(context.Movement.ActiveCommandKind, p.FlightCommandKind, StringComparison.Ordinal)
            && (lastAppliedAnchorPos - anchorPos).Yto0().sqrMagnitude <= MovementReapplyDistanceSq
            && (!hasFormationSlot
                || (lastAppliedHeadingTargetPos - headingPos).Yto0().sqrMagnitude <= MovementReapplyDistanceSq
                && Mathf.Abs(Mathf.DeltaAngle(lastAppliedFormationYawDeg, formationYawDeg)) <= YawReapplyDegrees))
        {
            return;
        }

        context.Movement.ApplySinglePathNode(
            BuildIdleHoverPathNode(anchorPos),
            p.FlightCommandKind
        );
        hasAppliedIdleFollow = true;
        lastAppliedAnchorPos = anchorPos;
        lastAppliedHeadingTargetPos = headingPos;
        lastAppliedFormationYawDeg = formationYawDeg;
        lastAppliedHasFormationSlot = hasFormationSlot;
    }

    private void ApplyIdleFollow(DroneRuntimeContext context, Vector3 anchorPos)
    {
        if (context.Movement.PathSequenceAdvanceEnabled)
        {
            return;
        }

        ApplySingleAnchorFollow(context, anchorPos);
    }
}
