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

internal sealed class CraftingAssistTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private const int ValidityCheckIntervalTicks = 10;
    private readonly DecisionUnitSpec spec;
    private readonly CraftingAssistTarget lockedTarget;
    private readonly bool manualMode;
    private readonly string manualModuleId;
    private Vector3 hoverAnchorOffsetFromTarget;
    private bool hoverAnchorOffsetResolved;
    private int lastTargetValidityCheckTick = -999999;
    private bool lastTargetValid;
    private CraftingAssistTarget lastCurrentTarget;
    private int lastExecuteValidityCheckTick = -999999;
    private bool lastExecuteValid;
    private Thing lastExecuteTarget;

    public CraftingAssistTacticSession(
        DecisionUnitSpec spec,
        CraftingAssistTarget lockedTarget,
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
        if (context == null)
        {
            return;
        }

        context.TempThingTarget = lockedTarget.BeamTarget;
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
        context.Movement.AttenuateHorizontalVelocity(0.42f);
        ApplyCraftingHover(context);
    }

    public void TickActing(DroneRuntimeContext context)
    {
        if (context == null || !TryGetCurrentLockedTarget(context, out CraftingAssistTarget current))
        {
            return;
        }

        context.TempThingTarget = current.BeamTarget;
        ApplyCraftingHover(context);
    }

    public bool ShouldExit(DroneRuntimeContext context) => !TryGetCurrentLockedTarget(context, out _);

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        if (context != null && context.TempThingTarget == lockedTarget.BeamTarget)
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
        if (!CanExecuteFromCraftingPosition(context, executeModule, out Thing target))
        {
            return true;
        }

        if (executeModule?.Module is IExecuteModuleThingTarget thingTargetModule)
        {
            thingTargetModule.TryExecuteThingTarget(context, drone, caster, target, spec);
        }

        return true;
    }

    private bool TryGetCurrentLockedTarget(DroneRuntimeContext context, out CraftingAssistTarget current)
    {
        int nowTick = Find.TickManager?.TicksGame ?? 0;
        if (nowTick - lastTargetValidityCheckTick >= ValidityCheckIntervalTicks)
        {
            lastTargetValidityCheckTick = nowTick;
            lastTargetValid = CraftingAssistTargeting.TryResolveOwnerCraftingTarget(context, out lastCurrentTarget)
                && CraftingAssistTargeting.MatchesLockedTarget(lastCurrentTarget, lockedTarget)
                && CraftingAssistTargeting.TargetAllowedForPrimaryModule(context, spec, lastCurrentTarget);
            if (!lastTargetValid)
            {
                lastCurrentTarget = default;
            }
        }

        current = lastCurrentTarget;
        return lastTargetValid;
    }

    private bool CanExecuteFromCraftingPosition(
        DroneRuntimeContext context,
        ExecuteModuleInstance executeModule,
        out Thing target
    )
    {
        target = lastExecuteTarget;
        int nowTick = Find.TickManager?.TicksGame ?? 0;
        if (nowTick - lastExecuteValidityCheckTick < ValidityCheckIntervalTicks)
        {
            return lastExecuteValid;
        }

        lastExecuteValidityCheckTick = nowTick;
        lastExecuteValid = false;
        lastExecuteTarget = null;
        target = null;

        if (!TryGetCurrentLockedTarget(context, out CraftingAssistTarget current))
        {
            return false;
        }

        target = current.BeamTarget;
        if (target == null || target.Destroyed || !target.Spawned)
        {
            target = current.WorkTable;
        }

        if (target == null || target.Destroyed || !target.Spawned)
        {
            return false;
        }

        if (executeModule?.Config?.rangeCells > 0f
            && context.HorizontalDistanceToDrawPos(target) > executeModule.Config.rangeCells + 0.1f)
        {
            target = null;
            return false;
        }

        if (executeModule?.Config?.requiresLineOfSight == true
            && !GenSight.LineOfSight(context.GetDroneLogicCell(), target.Position, context.Map))
        {
            target = null;
            return false;
        }

        if (executeModule?.Module is IExecuteModuleThingTarget thingTargetModule
            && !thingTargetModule.CanExecuteThingTarget(context, target, spec))
        {
            target = null;
            return false;
        }

        lastExecuteTarget = target;
        lastExecuteValid = true;
        return true;
    }

    private void ApplyCraftingHover(DroneRuntimeContext context)
    {
        if (context?.OwnerPawn == null || !TryGetCurrentLockedTarget(context, out CraftingAssistTarget current))
        {
            return;
        }

        Thing beamTarget = current.BeamTarget ?? current.WorkTable;
        Vector3 targetPos = beamTarget?.DrawPos ?? context.OwnerPawn.DrawPos;
        targetPos.y = 0f;
        if (!hoverAnchorOffsetResolved)
        {
            Vector3 ownerPos = context.OwnerPawn.DrawPos;
            ownerPos.y = 0f;
            Vector3 toOwner = ownerPos - targetPos;
            if (toOwner.sqrMagnitude <= 0.0001f)
            {
                toOwner = Vector3.forward;
            }

            float centerAngle = Mathf.Atan2(toOwner.z, toOwner.x);
            float angle = centerAngle + Rand.Range(-Mathf.PI / 3f, Mathf.PI / 3f);
            float radius = Rand.Range(2f, 3f);
            hoverAnchorOffsetFromTarget = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            hoverAnchorOffsetResolved = true;
        }

        Vector3 anchorPos = DroneAnchorUtility.ResolveAnchorPos(targetPos, hoverAnchorOffsetFromTarget);
        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                anchorPos,
                "CraftingAssistHover",
                null,
                DronePathApproachStyle.Default,
                ProfileTestSettingStorage.LiveDefault,
                null,
                null,
                null,
                null,
                null,
                CraftingAssistTargeting.BeamTargetDrawPos(current),
                1
            ),
            "CraftingAssistHover"
        );
    }
}
