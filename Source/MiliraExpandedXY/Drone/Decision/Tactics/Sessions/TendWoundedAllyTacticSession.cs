using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal sealed class TendWoundedAllyTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private const int DefaultTreatmentTicks = 180;
    private const float TreatmentHoverMinRadiusCells = 2f;
    private const float TreatmentHoverMaxRadiusCells = 4f;
    private const float TreatmentAnchorReadyDistanceCells = 0.7f;
    private const float MovementReapplyDistanceSq = 0.0025f;
    private const string TreatmentHoverCommandKind = "IdleHover";

    private readonly DecisionUnitSpec spec;
    private readonly Pawn lockedTarget;
    private readonly bool manualMode;
    private readonly string manualModuleId;
    private IntVec3 hoverAnchorCell;
    private Vector3 hoverAnchorPos;
    private Vector3 hoverAnchorOffset;
    private int bandageProgressTicks;
    private int sessionStartTick;
    private bool shouldExit;
    private bool hasAppliedHoverFollow;
    private Vector3 lastAppliedHoverAnchorPos;

    public TendWoundedAllyTacticSession(
        DecisionUnitSpec spec,
        Pawn lockedTarget,
        bool manualMode = false,
        string manualModuleId = null
    )
    {
        this.spec = spec;
        this.lockedTarget = lockedTarget;
        this.manualMode = manualMode;
        this.manualModuleId = manualModuleId;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        if (context == null || lockedTarget == null)
        {
            return;
        }

        sessionStartTick = context.CurrentTick();
        bandageProgressTicks = 0;
        shouldExit = false;
        hasAppliedHoverFollow = false;
        context.TempTarget = lockedTarget;
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
        hoverAnchorOffset = DroneAnchorUtility.PickRandomOffsetInRing(TreatmentHoverMinRadiusCells, TreatmentHoverMaxRadiusCells);
        hoverAnchorPos = ResolveHoverAnchorPos(context, hoverAnchorOffset);
        hoverAnchorCell = hoverAnchorPos.ToIntVec3();
        context.Movement.ResetFollowMovement(hoverAnchorPos);
        ApplyHoverFollow(context);
        RefreshTreatmentClaim(context);
    }

    public void TickActing(DroneRuntimeContext context)
    {
        if (context == null || lockedTarget == null || !context.IsPawnAttackable(lockedTarget))
        {
            ClearTreatmentBeam(context);
            return;
        }

        hoverAnchorPos = ResolveHoverAnchorPos(context, hoverAnchorOffset);
        hoverAnchorCell = hoverAnchorPos.ToIntVec3();
        ApplyHoverFollow(context);
        RefreshTreatmentClaim(context);
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        if (shouldExit)
        {
            return true;
        }

        if (context == null || lockedTarget == null || !context.IsPawnAttackable(lockedTarget))
        {
            return true;
        }

        if (!TendWoundedAllyUtility.HasTreatmentTarget(lockedTarget, spec, context))
        {
            return true;
        }

        return context.CurrentTick() - sessionStartTick >= 900;
    }

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        ReleaseTreatmentClaim(context);
        ClearTreatmentBeam(context);

        if (context != null && context.TempTarget == lockedTarget)
        {
            context.TempTarget = null;
        }

        if (manualMode)
        {
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ClearManualModuleTarget(manualModuleId);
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
            ClearTreatmentBeam(context);
            shouldExit = true;
            context?.RequestBehaviorPollNow();
            return true;
        }

        int ticksNeeded = Mathf.Max(
            1,
            (executeModule?.Module as ITimedTreatmentExecuteModule)?.RequiredTreatmentTicks ?? DefaultTreatmentTicks
        );
        bool canTreatNow = CanBandageNow(context) && IsAtTreatmentAnchor(context);
        if (!canTreatNow)
        {
            if (executeModule?.Module is IMedicalTreatmentBeamVisualModule waitingBeam)
            {
                waitingBeam.ClearTreatmentBeam();
            }

            return true;
        }

        if (executeModule?.Module is IMedicalTreatmentBeamVisualModule activeBeam)
        {
            activeBeam.SetTreatmentBeamActive(lockedTarget);
        }

        bandageProgressTicks++;
        if (bandageProgressTicks < ticksNeeded)
        {
            return true;
        }

        if (executeModule?.Module?.TryExecute(context, drone, caster, lockedTarget, spec) == true)
        {
            if (executeModule.Module is IMedicalTreatmentBeamVisualModule completedBeam)
            {
                completedBeam.ClearTreatmentBeam();
            }

            bandageProgressTicks = 0;
            if (!TendWoundedAllyUtility.HasTreatmentTarget(lockedTarget, spec, context))
            {
                shouldExit = true;
                context.RequestBehaviorPollNow();
                return true;
            }

            hoverAnchorOffset = DroneAnchorUtility.PickRandomOffsetInRing(TreatmentHoverMinRadiusCells, TreatmentHoverMaxRadiusCells);
            hoverAnchorPos = ResolveHoverAnchorPos(context, hoverAnchorOffset);
            hoverAnchorCell = hoverAnchorPos.ToIntVec3();
            hasAppliedHoverFollow = false;
            ApplyHoverFollow(context);
            return true;
        }

        ClearTreatmentBeam(context);
        bandageProgressTicks = 0;
        shouldExit = true;
        context.RequestBehaviorPollNow();
        return true;
    }

    private int ResolveTreatmentTicks(DroneRuntimeContext context)
    {
        ExecuteModuleInstance executeModule =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec);
        return Mathf.Max(
            1,
            (executeModule?.Module as ITimedTreatmentExecuteModule)?.RequiredTreatmentTicks ?? DefaultTreatmentTicks
        );
    }

    private bool CanBandageNow(DroneRuntimeContext context)
    {
        if (context == null || lockedTarget == null || context.Map == null)
        {
            return false;
        }

        if (!TendWoundedAllyUtility.HasTreatmentTarget(lockedTarget, spec, context))
        {
            return false;
        }

        float maxTreatDistance = spec.RuntimeParams.Tend.MaxTreatDistanceCells;
        if (context.HorizontalDistanceToDrawPos(lockedTarget) > maxTreatDistance + 0.1f)
        {
            return false;
        }

        return true;
    }

    private bool IsAtTreatmentAnchor(DroneRuntimeContext context)
    {
        if (context == null || !hoverAnchorCell.IsValid)
        {
            return false;
        }

        Vector3 dronePos = context.GetDroneLogicWorldPos();
        float dx = dronePos.x - hoverAnchorPos.x;
        float dz = dronePos.z - hoverAnchorPos.z;
        return dx * dx + dz * dz <= TreatmentAnchorReadyDistanceCells * TreatmentAnchorReadyDistanceCells;
    }

    private void ClearTreatmentBeam(DroneRuntimeContext context)
    {
        if (context?.DroneThing
                ?.TryGetComp<Comp_DemoDroneRuntime>()
                ?.ResolveExecuteModule(spec)
                ?.Module is IMedicalTreatmentBeamVisualModule beam)
        {
            beam.ClearTreatmentBeam();
        }
    }

    private Vector3 ResolveHoverAnchorPos(DroneRuntimeContext context, Vector3 offset)
    {
        if (context?.Map == null || lockedTarget == null)
        {
            return context?.GetDroneLogicWorldPos() ?? Vector3.zero;
        }

        Vector3 anchorBase = lockedTarget.DrawPos;
        anchorBase.y = 0f;
        Vector3 desired = DroneAnchorUtility.ResolveAnchorPos(anchorBase, offset);
        desired.y = 0f;
        IntVec3 desiredCell = desired.ToIntVec3();
        if (desiredCell.IsValid && desiredCell.InBounds(context.Map) && desiredCell.Walkable(context.Map))
        {
            return desired;
        }

        if (hoverAnchorCell.IsValid && hoverAnchorCell.InBounds(context.Map) && hoverAnchorCell.Walkable(context.Map))
        {
            Vector3 previous = hoverAnchorCell.ToVector3Shifted();
            float maxTreatDistance = spec.RuntimeParams.Tend.MaxTreatDistanceCells;
            float dx = previous.x - anchorBase.x;
            float dz = previous.z - anchorBase.z;
            if (dx * dx + dz * dz <= maxTreatDistance * maxTreatDistance)
            {
                return previous;
            }
        }

        IntVec3 fallback = CellFinder.RandomClosewalkCellNear(lockedTarget.Position, context.Map, 2);
        if (fallback.IsValid)
        {
            return fallback.ToVector3Shifted();
        }

        Vector3 targetPos = lockedTarget.DrawPos;
        targetPos.y = 0f;
        return targetPos;
    }

    private void ApplyHoverFollow(DroneRuntimeContext context)
    {
        if (context == null || !hoverAnchorCell.IsValid)
        {
            return;
        }

        hoverAnchorPos.y = 0f;
        float dx = lastAppliedHoverAnchorPos.x - hoverAnchorPos.x;
        float dz = lastAppliedHoverAnchorPos.z - hoverAnchorPos.z;
        if (hasAppliedHoverFollow
            && string.Equals(context.Movement.ActiveCommandKind, TreatmentHoverCommandKind, System.StringComparison.Ordinal)
            && dx * dx + dz * dz <= MovementReapplyDistanceSq)
        {
            return;
        }

        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                hoverAnchorPos,
                TreatmentHoverCommandKind,
                null,
                DronePathApproachStyle.Default,
                ProfileTestSettingStorage.LiveDefault
            ),
            TreatmentHoverCommandKind
        );
        hasAppliedHoverFollow = true;
        lastAppliedHoverAnchorPos = hoverAnchorPos;
    }

    private void RefreshTreatmentClaim(DroneRuntimeContext context)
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

        int ttlTicks = spec.RuntimeParams.Tend.ClaimRefreshTtlTicks;
        TendWoundedAllyClaimRegistry.RefreshClaim(
            context.Map,
            droneThingId,
            lockedTarget.thingIDNumber,
            context.CurrentTick(),
            ttlTicks
        );
    }

    private void ReleaseTreatmentClaim(DroneRuntimeContext context)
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

        TendWoundedAllyClaimRegistry.ReleaseClaim(context.Map, droneThingId);
    }
}
