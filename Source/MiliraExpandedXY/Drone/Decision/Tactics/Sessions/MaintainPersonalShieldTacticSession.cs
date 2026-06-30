using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal sealed class MaintainPersonalShieldTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private const int DefaultRefreshIntervalTicks = 30;

    private readonly DecisionUnitSpec spec;
    private Pawn lockedTarget;
    private IntVec3 hoverAnchorCell;
    private Vector3 hoverAnchorOffset;
    private Vector3 hoverHeadingTargetPos;
    private bool hasFormationSlot;
    private float formationYawDeg;
    private int shieldRefreshProgressTicks;
    private int sessionStartTick;
    private int nextDownedRetargetScanTick;

    public MaintainPersonalShieldTacticSession(DecisionUnitSpec spec, Pawn lockedTarget)
    {
        this.spec = spec;
        this.lockedTarget = lockedTarget;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        if (context == null || lockedTarget == null)
        {
            return;
        }

        sessionStartTick = context.CurrentTick();
        nextDownedRetargetScanTick = sessionStartTick;
        shieldRefreshProgressTicks = 0;
        context.TempTarget = lockedTarget;
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
        Vector3 anchorPos = ResolveHoverAnchorPos(context);
        hoverAnchorCell = anchorPos.ToIntVec3();
        context.Movement.AttenuateHorizontalVelocity(0.42f);
        context.Movement.ResetFollowMovement(hoverAnchorCell);
        ApplyHoverFollow(context, anchorPos);
        RefreshShieldClaim(context);
    }

    public void TickActing(DroneRuntimeContext context)
    {
        if (context == null || lockedTarget == null || !context.IsPawnAttackable(lockedTarget))
        {
            return;
        }

        TryRetargetDownedPawn(context);

        Vector3 anchorPos = ResolveHoverAnchorPos(context);
        hoverAnchorCell = anchorPos.ToIntVec3();
        if (!hoverAnchorCell.IsValid)
        {
            context.Movement.ClearFlightCommand();
            return;
        }

        ApplyHoverFollow(context, anchorPos);
        RefreshShieldClaim(context);

        if (CanShieldNow(context))
        {
            shieldRefreshProgressTicks++;
        }
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        if (context == null || lockedTarget == null || !context.IsPawnAttackable(lockedTarget))
        {
            return true;
        }
        
        return false;
    }

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        ReleaseShieldClaim(context);

        if (context != null && context.TempTarget == lockedTarget)
        {
            context.TempTarget = null;
        }

    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context) => null;

    public bool TryTickExecuteModule(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        ExecuteModuleInstance executeModule,
        DecisionUnitSpec spec
    )
    {
        if (context == null || lockedTarget == null)
        {
            return true;
        }

        int ticksNeeded = ResolveRefreshTicks(context);
        if (shieldRefreshProgressTicks < ticksNeeded || !CanShieldNow(context))
        {
            return true;
        }

        if (executeModule?.Module?.TryExecute(context, drone, caster, lockedTarget, spec) == true)
        {
            shieldRefreshProgressTicks = 0;
            Vector3 anchorPos = ResolveHoverAnchorPos(context);
            hoverAnchorCell = anchorPos.ToIntVec3();
            ApplyHoverFollow(context, anchorPos);
        }

        return true;
    }

    private int ResolveRefreshTicks(DroneRuntimeContext context)
    {
        ExecuteModuleInstance executeModule =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec);
        int fallback = (executeModule?.Module as ITimedTreatmentExecuteModule)?.RequiredTreatmentTicks ?? DefaultRefreshIntervalTicks;
        DecisionUnitPersonalShieldRuntimeParams shield = spec.RuntimeParams.PersonalShield;
        return shield.HasRefreshIntervalTicksOverride ? shield.RefreshIntervalTicks : Mathf.Max(1, fallback);
    }

    private void TryRetargetDownedPawn(DroneRuntimeContext context)
    {
        if (context == null
            || lockedTarget == null
            || lockedTarget.Downed
            || !spec.RuntimeParams.PersonalShield.PrioritizeDownedTargets
            || !spec.RuntimeParams.PersonalShield.AllowDownedRetarget)
        {
            return;
        }

        int nowTick = context.CurrentTick();
        if (nowTick < nextDownedRetargetScanTick)
        {
            return;
        }

        int scanIntervalTicks = spec.RuntimeParams.PersonalShield.DownedRetargetScanIntervalTicks;
        nextDownedRetargetScanTick = nowTick + scanIntervalTicks;
        if (!PersonalShieldUtility.TrySelectUnclaimedDownedShieldTarget(context, spec, out PersonalShieldTargetInfo downedInfo)
            || downedInfo.Pawn == null
            || downedInfo.Pawn == lockedTarget)
        {
            return;
        }

        ReleaseShieldClaim(context);
        lockedTarget = downedInfo.Pawn;
        shieldRefreshProgressTicks = 0;
        context.TempTarget = lockedTarget;
        hoverAnchorOffset = DroneAnchorUtility.PickRandomOffsetInRing();
        Vector3 anchorPos = ResolveHoverAnchorPos(context);
        hoverAnchorCell = anchorPos.ToIntVec3();
        context.Movement.ResetFollowMovement(hoverAnchorCell);
        ApplyHoverFollow(context, anchorPos);
        RefreshShieldClaim(context);
    }

    private bool CanShieldNow(DroneRuntimeContext context)
    {
        if (context == null || lockedTarget == null || context.Map == null)
        {
            return false;
        }

        float maxShieldDistance = spec.RuntimeParams.PersonalShield.MaxShieldDistanceCells;
        if (context.HorizontalDistanceToDrawPos(lockedTarget) > maxShieldDistance + 0.1f)
        {
            return false;
        }

        return GenSight.LineOfSight(context.GetDroneLogicCell(), lockedTarget.Position, context.Map);
    }

    private Vector3 ResolveFollowAnchorPos(DroneRuntimeContext context, Vector3 offset)
    {
        if (lockedTarget != null && lockedTarget.Spawned)
        {
            Vector3 targetPos = lockedTarget.DrawPos;
            return DroneAnchorUtility.ResolveAnchorPos(targetPos, offset);
        }

        if (context?.DroneThing != null)
        {
            return context.GetDroneLogicWorldPos();
        }

        return Vector3.zero;
    }

    private Vector3 ResolveHoverAnchorPos(DroneRuntimeContext context)
    {
        if (lockedTarget == context?.OwnerPawn && OwnerFormationUtility.TryResolveSlot(context, out OwnerFormationSlot slot))
        {
            hasFormationSlot = true;
            hoverAnchorOffset = slot.Offset;
            hoverHeadingTargetPos = slot.HeadingTargetPos;
            formationYawDeg = slot.YawDeg;
            context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
            return slot.AnchorPos;
        }

        hasFormationSlot = false;
        formationYawDeg = 0f;
        if (!hoverAnchorCell.IsValid)
        {
            hoverAnchorOffset = DroneAnchorUtility.PickRandomOffsetInRing();
        }

        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FixedUp);
        return ResolveFollowAnchorPos(context, hoverAnchorOffset);
    }

    private void ApplyHoverFollow(DroneRuntimeContext context, Vector3 anchorPos)
    {
        if (context == null || !hoverAnchorCell.IsValid)
        {
            return;
        }

        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                anchorPos,
                "PersonalShieldHover",
                null,
                DronePathApproachStyle.Default,
                ProfileTestSettingStorage.LiveDefault,
                headingTargetPosition: hasFormationSlot ? hoverHeadingTargetPos : null,
                minHoldTicksAfterReach: hasFormationSlot ? 1 : null,
                fixedYawDeg: hasFormationSlot ? formationYawDeg : null
            ),
            "PersonalShieldHover"
        );
    }

    private void RefreshShieldClaim(DroneRuntimeContext context)
    {
        if (context?.Map == null || lockedTarget == null)
        {
            return;
        }

        int droneThingId = context.DroneThing?.thingIDNumber ?? -1;
        if (droneThingId <= 0)
        {
            return;
        }

        int ttlTicks = spec.RuntimeParams.PersonalShield.ClaimRefreshTtlTicks;
        PersonalShieldClaimRegistry.RefreshClaim(
            context.Map,
            droneThingId,
            lockedTarget.thingIDNumber,
            context.CurrentTick(),
            ttlTicks
        );
    }

    private void ReleaseShieldClaim(DroneRuntimeContext context)
    {
        if (context?.Map == null)
        {
            return;
        }

        int droneThingId = context.DroneThing?.thingIDNumber ?? -1;
        if (droneThingId <= 0)
        {
            return;
        }

        PersonalShieldClaimRegistry.ReleaseClaim(context.Map, droneThingId);
    }
}
