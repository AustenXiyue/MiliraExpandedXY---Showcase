using System;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal sealed class OwnerFollowTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private readonly DecisionUnitSpec spec;
    private readonly Pawn initialTarget;
    private readonly IntVec3 initialAnchorCell;
    private readonly Predicate<Pawn> targetFilter;
    private Pawn lastTrackedTarget;
    private IntVec3 combatAnchorCell;
    private int nextLightValidationTick;
    private int nextFullRescanTick;
    private bool shouldExit;

    public OwnerFollowTacticSession(
        DecisionUnitSpec spec,
        Pawn initialTarget,
        IntVec3 initialAnchorCell,
        Predicate<Pawn> targetFilter = null
    )
    {
        this.spec = spec;
        this.initialTarget = initialTarget;
        this.initialAnchorCell = initialAnchorCell;
        this.targetFilter = targetFilter;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        if (context == null)
        {
            return;
        }

        AutoSeekAnchorQueryResult query = AutoSeekAnchorQuery.Describe(context, spec);
        Pawn target = initialTarget;
        IntVec3 anchorCell = initialAnchorCell;
        if (target == null || !anchorCell.IsValid)
        {
            if (!OwnerFollowCombatTargets.TryResolveOwnerFollowAttackTarget(
                    context,
                    spec,
                    AutoSeekAnchorQueryKind.AutoSeekSessionRescan,
                    out target,
                    out query,
                    targetFilter: targetFilter
                ))
            {
                shouldExit = true;
                return;
            }

            anchorCell = query.AnchorCell;
        }

        lastTrackedTarget = target;
        combatAnchorCell = anchorCell;
        context.DesiredCombatDistance = query.DesiredDistance;
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
        context.TempTarget = null;
        context.QueryOwnerCombatFocusForFacing = true;
        context.Movement.ResetFollowMovement(combatAnchorCell);
        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                combatAnchorCell.ToVector3Shifted(),
                "AttackFollow",
                null,
                DronePathApproachStyle.Default,
                ProfileTestSettingStorage.LiveDefault
            ),
            "AttackFollow"
        );

        int tick = context.CurrentTick();
        nextLightValidationTick = tick;
        const int fullRescanCooldownTicks = 60;
        nextFullRescanTick = tick + fullRescanCooldownTicks;
    }

    public void TickActing(DroneRuntimeContext context)
    {
        if (context?.GetScannerThing() == null || shouldExit)
        {
            shouldExit = true;
            return;
        }

        int tick = context.CurrentTick();
        const int anchorValidationTicks = 20;
        const int fullRescanCooldownTicks = 60;

        Pawn target = OwnerFollowCombatTargets.ResolveOwnerFollowAttackTarget(context, targetFilter: targetFilter);
        if (target == null)
        {
            shouldExit = true;
            return;
        }

        AutoSeekAnchorQueryResult query = AutoSeekAnchorQuery.Describe(context, spec);
        context.DesiredCombatDistance = query.DesiredDistance;
        if (target != lastTrackedTarget)
        {
            if (!AutoSeekAnchorQuery.TryFindAnchor(context, target, spec, AutoSeekAnchorQueryKind.AutoSeekSessionRescan, out query))
            {
                shouldExit = true;
                return;
            }

            lastTrackedTarget = target;
            combatAnchorCell = query.AnchorCell;
            context.ClearCombatFacingIntent();
            context.DesiredCombatDistance = query.DesiredDistance;
            context.Movement.ResetFollowMovement(combatAnchorCell);
            nextLightValidationTick = tick;
            nextFullRescanTick = tick + fullRescanCooldownTicks;
        }

        bool anchorValid = combatAnchorCell.IsValid;
        if (!anchorValid || tick >= nextLightValidationTick)
        {
            nextLightValidationTick = tick + anchorValidationTicks;
            anchorValid = AutoSeekAnchorQuery.IsAnchorUsable(context, target, combatAnchorCell, query);
        }

        if (!anchorValid || tick >= nextFullRescanTick)
        {
            nextFullRescanTick = tick + fullRescanCooldownTicks;
            if (!anchorValid)
            {
                if (!AutoSeekAnchorQuery.TryFindAnchor(
                        context,
                        target,
                        spec,
                        AutoSeekAnchorQueryKind.AutoSeekSessionRescan,
                        out query,
                        context.GetOwnerAnchorCell()
                    ))
                {
                    shouldExit = true;
                    return;
                }

                lastTrackedTarget = target;
                combatAnchorCell = query.AnchorCell;
                context.ClearCombatFacingIntent();
                context.DesiredCombatDistance = query.DesiredDistance;
                context.Movement.ResetFollowMovement(combatAnchorCell);
                nextLightValidationTick = tick + anchorValidationTicks;
            }
        }

        Vector3? desiredPos = context.Movement.ComputeLaggedFollowTargetPosition(
            combatAnchorCell,
            0f
        );
        if (!desiredPos.HasValue)
        {
            shouldExit = true;
            return;
        }

        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                desiredPos.Value,
                "AttackFollow",
                null,
                DronePathApproachStyle.Default,
                ProfileTestSettingStorage.LiveDefault
            ),
            "AttackFollow"
        );
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        if (shouldExit)
        {
            return true;
        }

        Pawn target = lastTrackedTarget;
        if (context == null || target == null || target.Destroyed || target.Dead || target.Downed || !context.IsPawnHostileTarget(target))
        {
            return true;
        }

        return OwnerEngageSpatial.IsBeyondOwnerEngageRange(context, target);
    }

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        context.QueryOwnerCombatFocusForFacing = false;
        lastTrackedTarget = null;
    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context) =>
        context != null
            && context.IsPawnHostileTarget(lastTrackedTarget)
            && (targetFilter == null || targetFilter(lastTrackedTarget))
                ? lastTrackedTarget
                : null;

    public bool TryTickExecuteModule(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        ExecuteModuleInstance executeModule,
        DecisionUnitSpec spec
    )
    {
        Pawn target = GetWeaponTarget(context);
        return executeModule?.Module?.TryExecute(context, drone, caster, target) == true;
    }
}
