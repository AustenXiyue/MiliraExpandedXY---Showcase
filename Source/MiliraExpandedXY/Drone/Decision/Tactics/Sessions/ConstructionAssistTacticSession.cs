using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal sealed class ConstructionAssistTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private const int RetargetScanIntervalTicks = 60;

    private readonly DecisionUnitSpec spec;
    private readonly bool manualMode;
    private readonly string manualModuleId;
    private Thing lockedTarget;
    private ConstructionAssistWorkKind lockedKind;
    private IntVec3 anchorCell;
    private int nextRetargetScanTick;

    public ConstructionAssistTacticSession(
        DecisionUnitSpec spec,
        Thing lockedTarget,
        ConstructionAssistWorkKind lockedKind,
        IntVec3 anchorCell,
        bool manualMode = false,
        string manualModuleId = null
    )
    {
        this.spec = spec;
        this.lockedTarget = lockedTarget;
        this.lockedKind = lockedKind;
        this.anchorCell = anchorCell;
        this.manualMode = manualMode;
        this.manualModuleId = manualModuleId;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        if (context == null || lockedTarget == null)
        {
            return;
        }

        nextRetargetScanTick = context.CurrentTick() + RetargetScanIntervalTicks;
        context.ClearCombatFacingIntent();
        context.TempThingTarget = lockedTarget;
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
        context.Movement.AttenuateHorizontalVelocity(0.42f);
        context.Movement.ResetFollowMovement(anchorCell);
        ApplyConstructionHover(context);
        RefreshConstructionClaim(context);
    }

    public void TickActing(DroneRuntimeContext context)
    {
        if (context == null)
        {
            return;
        }

        if (!IsLockedTargetValid(context))
        {
            TryRetarget(context);
            return;
        }

        int nowTick = context.CurrentTick();
        if (nowTick >= nextRetargetScanTick)
        {
            nextRetargetScanTick = nowTick + RetargetScanIntervalTicks;
            if (!IsAnchorStillUsable(context))
            {
                TryRetarget(context);
            }
        }

        RefreshConstructionClaim(context);
        ApplyConstructionHover(context);
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        return context == null || !IsLockedTargetValid(context);
    }

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        ReleaseConstructionClaim(context);

        if (context != null && context.TempThingTarget == lockedTarget)
        {
            context.TempThingTarget = null;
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
            return true;
        }

        if (!CanExecuteFromAnchor(context))
        {
            return true;
        }

        if (executeModule?.Module is IExecuteModuleThingTarget thingTargetModule)
        {
            thingTargetModule.TryExecuteThingTarget(context, drone, caster, lockedTarget, spec);
        }

        return true;
    }

    private void TryRetarget(DroneRuntimeContext context)
    {
        if (context == null)
        {
            return;
        }

        if (manualMode)
        {
            if (lockedTarget != null)
            {
                AutoSeekTargetBlacklist.AddBlacklist(context.DroneThing, lockedTarget, context.CurrentTick() + 90);
            }

            lockedTarget = null;
            anchorCell = IntVec3.Invalid;
            ReleaseConstructionClaim(context);
            return;
        }

        if (!ConstructionAssistTargeting.TryResolveConstructionTarget(context, spec, out ConstructionAssistTarget target))
        {
            if (lockedTarget != null)
            {
                AutoSeekTargetBlacklist.AddBlacklist(context.DroneThing, lockedTarget, context.CurrentTick() + 90);
            }

            lockedTarget = null;
            anchorCell = IntVec3.Invalid;
            ReleaseConstructionClaim(context);
            return;
        }

        lockedTarget = target.Target;
        lockedKind = target.Kind;
        anchorCell = target.AnchorCell;
        context.TempThingTarget = lockedTarget;
        context.ClearCombatFacingIntent();
        context.Movement.ResetFollowMovement(anchorCell);
        ApplyConstructionHover(context);
        RefreshConstructionClaim(context);
    }

    private bool CanExecuteFromAnchor(DroneRuntimeContext context)
    {
        if (!IsLockedTargetValid(context) || !anchorCell.IsValid)
        {
            return false;
        }

        float maxDistance = spec.RuntimeParams.Construction.MaxAnchorExecuteDistanceCells;
        Vector3 dronePos = context.GetDroneLogicWorldPos();
        Vector3 anchorPos = anchorCell.ToVector3Shifted();
        float dx = dronePos.x - anchorPos.x;
        float dz = dronePos.z - anchorPos.z;
        if (dx * dx + dz * dz > maxDistance * maxDistance)
        {
            return false;
        }

        ExecuteModuleInstance executeModule =
            context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec);
        return executeModule?.Config?.requiresLineOfSight != true
            || GenSight.LineOfSight(context.GetDroneLogicCell(), lockedTarget.Position, context.Map);
    }

    private bool IsAnchorStillUsable(DroneRuntimeContext context)
    {
        if (context?.Map == null || lockedTarget == null || !anchorCell.IsValid || !anchorCell.InBounds(context.Map) || !anchorCell.Standable(context.Map))
        {
            return false;
        }

        ExecuteModuleInstance executeModule =
            context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec);
        return executeModule?.Config?.requiresLineOfSight != true
            || GenSight.LineOfSight(anchorCell, lockedTarget.Position, context.Map);
    }

    private bool IsLockedTargetValid(DroneRuntimeContext context)
    {
        ConstructionAssistTargeting.ConstructionBeamSettings settings =
            ConstructionAssistTargeting.ResolveBeamSettings(context, spec);
        return manualMode
            ? ConstructionAssistTargeting.IsValidManualConstructionTarget(context, lockedTarget, lockedKind, settings)
            : ConstructionAssistTargeting.IsValidConstructionTarget(context, lockedTarget, lockedKind, settings: settings);
    }

    private void ApplyConstructionHover(DroneRuntimeContext context)
    {
        if (context == null || lockedTarget == null || !anchorCell.IsValid)
        {
            return;
        }

        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                anchorCell.ToVector3Shifted(),
                "ConstructionAssistHover",
                null,
                DronePathApproachStyle.Default,
                ProfileTestSettingStorage.LiveDefault,
                null,
                null,
                null,
                null,
                null,
                lockedTarget.DrawPos,
                1
            ),
            "ConstructionAssistHover"
        );
    }

    private void RefreshConstructionClaim(DroneRuntimeContext context)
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

        int ttlTicks = spec.RuntimeParams.Construction.ClaimRefreshTtlTicks;
        ConstructionAssistClaimRegistry.RefreshClaim(
            context.Map,
            droneThingId,
            lockedTarget.thingIDNumber,
            context.CurrentTick(),
            ttlTicks
        );
    }

    private void ReleaseConstructionClaim(DroneRuntimeContext context)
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

        ConstructionAssistClaimRegistry.ReleaseClaim(context.Map, droneThingId);
    }
}
