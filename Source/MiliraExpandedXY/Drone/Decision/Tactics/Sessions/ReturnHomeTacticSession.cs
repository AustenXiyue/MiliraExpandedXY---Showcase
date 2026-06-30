using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal sealed class ReturnHomeTacticSession : IDroneTacticSession
{
    private const string FlightCommandKind = "ReturnHome";

    private readonly DecisionUnitSpec spec;
    private readonly int carrierId;
    private readonly bool forced;
    private readonly bool hasInheritedAnchorOffset;
    private readonly Vector3 inheritedAnchorOffset;
    private int startTick;
    private bool shouldExit;
    private bool despawnStarted;
    private Vector3 returnAnchorOffset;
    private Vector3 returnHeadingTargetPos;
    private bool hasFormationSlot;
    private float formationYawDeg;

    public ReturnHomeTacticSession(
        DecisionUnitSpec spec,
        int carrierId,
        bool forced,
        bool hasInheritedAnchorOffset,
        Vector3 inheritedAnchorOffset
    )
    {
        this.spec = spec;
        this.carrierId = carrierId;
        this.forced = forced;
        this.hasInheritedAnchorOffset = hasInheritedAnchorOffset;
        this.inheritedAnchorOffset = inheritedAnchorOffset;
    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context) => null;

    public void OnEnter(DroneRuntimeContext context)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime == null || !runtime.ConsumeReturnHomeRequest(carrierId, forced))
        {
            shouldExit = true;
            return;
        }

        startTick = context.CurrentTick();
        context.TempTarget = null;
        context.Movement.AttenuateHorizontalVelocity(0.42f);
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
        Thing anchor = ResolveReturnAnchorThing(context);
        if (anchor != null)
        {
            returnAnchorOffset = hasInheritedAnchorOffset
                ? DroneAnchorUtility.ClampOffsetToRing(inheritedAnchorOffset, 1.5f, 2f)
                : DroneAnchorUtility.PickRandomOffsetInRing(1.5f, 2f);
            Vector3 anchorPos = ResolveReturnAnchorPos(context, anchor);
            context.Movement.ResetFollowMovement(anchorPos.ToIntVec3());
            ApplyReturnFollow(context, anchorPos);
        }
    }

    public void TickActing(DroneRuntimeContext context)
    {
        if (context == null || context.DroneThing == null || context.DroneThing.Destroyed)
        {
            return;
        }

        Comp_DemoDroneRuntime runtime = context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>();
        if (despawnStarted)
        {
            if (runtime?.IsReturnHomeDespawnFinished == true)
            {
                StoreOrLoseDrone(context);
            }

            return;
        }

        if (context.CurrentTick() - startTick >= ResolveTimeoutTicks())
        {
            if (forced)
            {
                VanishLostDrone(context);
            }
            else
            {
                shouldExit = true;
            }

            return;
        }

        Thing anchor = ResolveReturnAnchorThing(context);
        if (anchor == null || !anchor.Spawned)
        {
            if (forced)
            {
                VanishLostDrone(context);
            }
            else
            {
                shouldExit = true;
            }

            return;
        }

        Vector3 anchorPos = ResolveReturnAnchorPos(context, anchor);
        ApplyReturnFollow(context, anchorPos);

        float distance = HorizontalDistance(context.GetDroneLogicWorldPos(), anchorPos);
        float arrivalRadius = ResolveArrivalRadius();
        if (distance > arrivalRadius)
        {
            return;
        }

        despawnStarted = true;
        context.Movement.AttenuateHorizontalVelocity(0f);
        runtime?.StartReturnHomeDespawnEffect();
    }

    public bool ShouldExit(DroneRuntimeContext context) => shouldExit;

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.NotifyReturnHomeSessionEnded();
    }

    private void ApplyReturnFollow(DroneRuntimeContext context, Vector3 anchorPos)
    {
        if (context?.Movement == null)
        {
            return;
        }

        anchorPos.y = 0f;
        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                anchorPos,
                FlightCommandKind,
                null,
                DronePathApproachStyle.Default,
                ProfileTestSettingStorage.LiveDefault,
                headingTargetPosition: hasFormationSlot ? returnHeadingTargetPos : null,
                minHoldTicksAfterReach: hasFormationSlot ? 1 : null,
                fixedYawDeg: hasFormationSlot ? formationYawDeg : null
            ),
            FlightCommandKind
        );
    }

    private Thing ResolveReturnAnchorThing(DroneRuntimeContext context)
    {
        if (context?.OwnerPawn != null)
        {
            Pawn ownerPawn = context.OwnerPawn;
            if (ownerPawn.Spawned)
            {
                return ownerPawn;
            }

            if (ownerPawn.Corpse != null && ownerPawn.Corpse.Spawned)
            {
                return ownerPawn.Corpse;
            }
        }

        return context?.OwnerThing?.Spawned == true ? context.OwnerThing : null;
    }

    private Vector3 ResolveReturnAnchorPos(DroneRuntimeContext context, Thing anchor)
    {
        if (anchor == context?.OwnerThing && OwnerFormationUtility.TryResolveSlot(context, out OwnerFormationSlot slot))
        {
            hasFormationSlot = true;
            returnAnchorOffset = slot.Offset;
            returnHeadingTargetPos = slot.HeadingTargetPos;
            formationYawDeg = slot.YawDeg;
            context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
            return slot.AnchorPos;
        }

        hasFormationSlot = false;
        formationYawDeg = 0f;
        context?.Movement?.SetYawBasisPolicy(DroneYawBasisPolicy.FixedUp);
        Vector3 basePos = anchor?.DrawPos ?? Vector3.zero;
        basePos.y = 0f;
        return DroneAnchorUtility.ResolveAnchorPos(basePos, returnAnchorOffset);
    }

    private void StoreOrLoseDrone(DroneRuntimeContext context)
    {
        context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.NotifyReturnHomeSessionEnded();
        if (DroneCarrierUtility.TryStoreReturnedDrone(context?.OwnerPawn, carrierId, context?.DroneThing))
        {
            return;
        }

        if (forced)
        {
            VanishLostDrone(context);
        }
        else if (context != null)
        {
            shouldExit = true;
        }
    }

    private void VanishLostDrone(DroneRuntimeContext context)
    {
        context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.NotifyReturnHomeSessionEnded();

        if (context?.DroneThing != null && !context.DroneThing.Destroyed)
        {
            context.DroneThing.Destroy(DestroyMode.Vanish);
        }
    }

    private float ResolveArrivalRadius() =>
        spec == null ? 1.5f : spec.RuntimeParams.ReturnHome.ArrivalRadiusCells;

    private int ResolveTimeoutTicks() =>
        spec == null
            ? (forced ? 3600 : 1800)
            : forced
                ? spec.RuntimeParams.ReturnHome.ForcedTimeoutTicks
                : spec.RuntimeParams.ReturnHome.SoftTimeoutTicks;

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
