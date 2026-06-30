using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal sealed class GarrisonOuterThreatTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private readonly DecisionUnitSpec spec;
    private readonly Pawn lockedTarget;
    private IntVec3 combatAnchorCell;
    private int nextLightValidationTick;
    private int nextFullRescanTick;
    private int noFeasibleAnchorSinceTick = -1;

    public GarrisonOuterThreatTacticSession(DecisionUnitSpec spec, Pawn lockedTarget)
    {
        this.spec = spec;
        this.lockedTarget = lockedTarget;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        Pawn target = lockedTarget;
        if (target == null || context == null)
        {
            return;
        }

        AutoSeekAnchorQueryResult query = AutoSeekAnchorQuery.Describe(context, spec);
        context.DesiredCombatDistance = query.DesiredDistance;
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
        if (AutoSeekAnchorQuery.TryFindAnchor(context, target, spec, AutoSeekAnchorQueryKind.AutoSeekSessionRescan, out query))
        {
            combatAnchorCell = query.AnchorCell;
        }

        IntVec3 followCell = combatAnchorCell.IsValid ? combatAnchorCell : context.GetDroneLogicCell();
        context.Movement.ResetFollowMovement(followCell);
        ApplyMovementNode(
            context,
            followCell.ToVector3Shifted(),
            combatAnchorCell.IsValid ? "GarrisonOuterFollow" : "GarrisonOuterHoverWait"
        );
        if (!combatAnchorCell.IsValid)
        {
            noFeasibleAnchorSinceTick = context.CurrentTick();
        }

        int tick = context.CurrentTick();
        nextLightValidationTick = tick;
        const int fullRescanCooldownTicks = 60;
        nextFullRescanTick = tick + fullRescanCooldownTicks;
    }

    public void TickActing(DroneRuntimeContext context)
    {
        Pawn target = lockedTarget;
        if (context?.GetScannerThing() == null || target == null)
        {
            return;
        }

        int tick = context.CurrentTick();
        const int anchorValidationTicks = 20;
        const int fullRescanCooldownTicks = 60;
        AutoSeekAnchorQueryResult query = AutoSeekAnchorQuery.Describe(context, spec);
        context.DesiredCombatDistance = query.DesiredDistance;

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
                if (AutoSeekAnchorQuery.TryFindAnchor(context, target, spec, AutoSeekAnchorQueryKind.AutoSeekSessionRescan, out query))
                {
                    combatAnchorCell = query.AnchorCell;
                    context.DesiredCombatDistance = query.DesiredDistance;
                    context.Movement.ResetFollowMovement(combatAnchorCell);
                    noFeasibleAnchorSinceTick = -1;
                    anchorValid = true;
                    nextLightValidationTick = tick + anchorValidationTicks;
                }
                else
                {
                    combatAnchorCell = IntVec3.Invalid;
                    if (noFeasibleAnchorSinceTick < 0)
                    {
                        noFeasibleAnchorSinceTick = tick;
                    }
                }
            }
        }

        Vector3? desiredPos = null;
        if (anchorValid)
        {
            desiredPos = context.Movement.ComputeLaggedFollowTargetPosition(
                combatAnchorCell,
                0f
            );
            if (desiredPos.HasValue)
            {
                ApplyMovementNode(context, desiredPos.Value, "GarrisonOuterFollow");
            }
            else
            {
                anchorValid = false;
                combatAnchorCell = IntVec3.Invalid;
                if (noFeasibleAnchorSinceTick < 0)
                {
                    noFeasibleAnchorSinceTick = tick;
                }
            }
        }

        if (!anchorValid)
        {
            Vector3 hoverPos = context.GetDroneLogicWorldPos();
            hoverPos.y = 0f;
            ApplyMovementNode(context, hoverPos, "GarrisonOuterHoverWait");
        }
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        Pawn target = lockedTarget;
        if (context == null || target == null || target.Destroyed || target.Dead || target.Downed || !context.IsPawnHostileTarget(target))
        {
            return true;
        }

        if (OwnerEngageSpatial.IsBeyondOwnerEngageRange(context, target))
        {
            return true;
        }

        GarrisonThreatQueryResult query = GarrisonThreatLogic.Resolve(context, spec);
        if (!query.Found || query.Target != target)
        {
            return true;
        }

        if (noFeasibleAnchorSinceTick >= 0)
        {
            int anchorLostExitTicks = 90;
            if (context.CurrentTick() - noFeasibleAnchorSinceTick >= anchorLostExitTicks)
            {
                return true;
            }
        }

        return false;
    }

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        if (context != null)
        {
            if (context.TempTarget == lockedTarget)
            {
                context.TempTarget = null;
            }
        }
    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context) =>
        context != null && context.IsPawnHostileTarget(lockedTarget) ? lockedTarget : null;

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

    private static void ApplyMovementNode(DroneRuntimeContext context, Vector3 pos, string tag)
    {
        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                pos,
                tag,
                null,
                DronePathApproachStyle.Default,
                ProfileTestSettingStorage.LiveDefault
            ),
            tag
        );
    }
}
