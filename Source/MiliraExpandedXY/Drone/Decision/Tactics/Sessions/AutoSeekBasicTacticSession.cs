using System;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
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

internal sealed class AutoSeekBasicTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private const int RandomSectorRetargetShotLock = 2;
    private const int OwnerFollowRetargetCheckTicks = 20;
    private const int NoFeasibleAnchorBlacklistTicks = 180;
    private const float MovementReapplyDistanceSq = 0.0025f;

    private readonly DecisionUnitSpec spec;
    private Thing lockedTarget;
    private readonly Vector3 initialAnchorPos;
    private readonly Predicate<Pawn> targetFilter;
    private readonly bool manualMode;
    private readonly string manualModuleId;
    private Vector3 combatAnchorPos;
    private bool combatAnchorUsable;
    private bool anchorFlightPending;
    private int anchorSoftLockUntilTick = -1;
    private int nextLightValidationTick;
    private int nextFullRescanTick;
    private int lostAnchorSinceTick = -1;
    private int noFeasibleAnchorSinceTick = -1;
    private bool retargetRequested;
    private bool shouldExit;
    private int shotsFired;
    private int roundsSinceForcedRepositionCheck;
    private int nextRandomSectorRetargetAllowedShot;
    private int nextOwnerFollowRetargetCheckTick;
    private bool hasLastMovementNode;
    private Vector3 lastMovementNodePos;
    private string lastMovementNodeTag;

    public AutoSeekBasicTacticSession(
        DecisionUnitSpec spec,
        Thing lockedTarget,
        Vector3 initialAnchorPos,
        Predicate<Pawn> targetFilter = null,
        bool manualMode = false,
        string manualModuleId = null
    )
    {
        this.spec = spec;
        this.lockedTarget = lockedTarget;
        initialAnchorPos.y = 0f;
        this.initialAnchorPos = initialAnchorPos;
        this.targetFilter = targetFilter;
        this.manualMode = manualMode;
        this.manualModuleId = manualModuleId;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        Thing target = lockedTarget;
        if (target == null)
        {
            return;
        }

        AutoSeekAnchorQueryResult query = AutoSeekAnchorQuery.Describe(context, spec);
        context.DesiredCombatDistance = query.DesiredDistance;
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
        combatAnchorPos = initialAnchorPos;
        combatAnchorUsable = AutoSeekAnchorQuery.IsAnchorUsable(
            context,
            target,
            combatAnchorPos,
            query
        );
        if (!combatAnchorUsable)
        {
            AutoSeekAnchorQuery.TryFindAnchor(
                context,
                target,
                spec,
                AutoSeekAnchorQueryKind.AutoSeekSessionRescan,
                out query,
                randomizeInitialScanAngle8Way: false
            );
            if (query.Found)
            {
                combatAnchorPos = query.AnchorPos;
                combatAnchorUsable = true;
            }
        }

        if (combatAnchorUsable)
        {
            MarkAnchorAccepted(context);
        }

        context.Movement.ResetFollowMovement(
            combatAnchorUsable ? combatAnchorPos : context.GetDroneLogicWorldPos()
        );
        hasLastMovementNode = false;
        if (combatAnchorUsable)
        {
            context.Movement.ApplySinglePathNode(
                new DronePathNode(
                    combatAnchorPos,
                    "AutoSeekBasicFollow",
                    null,
                    DronePathApproachStyle.Default,
                    ProfileTestSettingStorage.LiveDefault
                ),
                "AutoSeekBasicFollow"
            );
            hasLastMovementNode = true;
            lastMovementNodePos = combatAnchorPos;
            lastMovementNodeTag = "AutoSeekBasicFollow";
        }
        else
        {
            lostAnchorSinceTick = context.CurrentTick();
            noFeasibleAnchorSinceTick = context.CurrentTick();
            ClearAnchorSoftLock();
            Vector3 hoverPos = context.GetDroneLogicWorldPos();
            hoverPos.y = 0f;
            context.Movement.ApplySinglePathNode(
                new DronePathNode(
                    hoverPos,
                    "AutoSeekBasicHoverWait",
                    null,
                    DronePathApproachStyle.Default,
                    ProfileTestSettingStorage.LiveDefault
                ),
                "AutoSeekBasicHoverWait"
            );
            hasLastMovementNode = true;
            lastMovementNodePos = hoverPos;
            lastMovementNodeTag = "AutoSeekBasicHoverWait";
        }

        int tick = context.CurrentTick();
        nextLightValidationTick = tick;
        const int fullRescanCooldownTicks = 60;
        nextFullRescanTick = tick + fullRescanCooldownTicks;
    }

    public void TickActing(DroneRuntimeContext context)
    {
        Thing scannerThing = context?.GetScannerThing();
        Thing target = lockedTarget;
        if (scannerThing == null)
        {
            return;
        }

        const int anchorValidationTicks = 20;
        const int fullRescanCooldownTicks = 60;

        int tick = context.CurrentTick();
        AutoSeekAnchorQueryResult query = AutoSeekAnchorQuery.Describe(context, spec);
        context.DesiredCombatDistance = query.DesiredDistance;

        bool targetInvalid =
            target == null
            || target.Destroyed
            || target is Pawn { Dead: true }
            || target is Pawn { Downed: true }
            || !context.IsThingHostileTarget(target)
            || target is Pawn targetPawn
                && (targetPawn.IsPsychologicallyInvisible()
                    || targetFilter != null && !targetFilter(targetPawn))
            || !manualMode && OwnerEngageSpatial.IsBeyondOwnerEngageRange(context, target);
        if (!targetInvalid
            && !retargetRequested
            && !manualMode
            && AutoSeekBasicTacticModule.IsOwnerFollowTargetPriorityEnabled(spec)
            && tick >= nextOwnerFollowRetargetCheckTick)
        {
            nextOwnerFollowRetargetCheckTick = tick + OwnerFollowRetargetCheckTicks;
            Pawn ownerTarget = OwnerFollowCombatTargets.ResolveOwnerFollowAttackTarget(
                context,
                targetFilter: targetFilter
            );
            if (ownerTarget != null && ownerTarget != target)
            {
                retargetRequested = true;
            }
        }

        if (targetInvalid || retargetRequested)
        {
            if (manualMode)
            {
                shouldExit = true;
                return;
            }

            IntVec3 oldAnchorCell = combatAnchorPos.ToIntVec3();
            bool allowRandomSectorRetarget = shotsFired >= nextRandomSectorRetargetAllowedShot;
            if (!AutoSeekBasicTacticModule.TryResolveAutoSeekTarget(
                    context,
                    spec,
                    out Thing retargeted,
                    out query,
                    out _,
                    out bool randomSectorDeferred,
                    oldAnchorCell.IsValid ? oldAnchorCell : (IntVec3?)null,
                    allowRandomSectorRetarget))
            {
                if (randomSectorDeferred)
                {
                    retargetRequested = true;
                    if (noFeasibleAnchorSinceTick < 0)
                    {
                        noFeasibleAnchorSinceTick = tick;
                    }

                    Vector3 holdPos = combatAnchorUsable
                        ? combatAnchorPos
                        : context.GetDroneLogicWorldPos();
                    holdPos.y = 0f;
                    const string retargetWaitTag = "AutoSeekBasicRetargetWait";
                    if (!hasLastMovementNode
                        || !string.Equals(lastMovementNodeTag, retargetWaitTag, StringComparison.Ordinal)
                        || !string.Equals(context.Movement.ActiveCommandKind, retargetWaitTag, StringComparison.Ordinal)
                        || (lastMovementNodePos - holdPos).Yto0().sqrMagnitude > MovementReapplyDistanceSq)
                    {
                        context.Movement.ApplySinglePathNode(
                            new DronePathNode(
                                holdPos,
                                retargetWaitTag,
                                null,
                                DronePathApproachStyle.Default,
                                ProfileTestSettingStorage.LiveDefault
                            ),
                            retargetWaitTag
                        );
                        hasLastMovementNode = true;
                        lastMovementNodePos = holdPos;
                        lastMovementNodeTag = retargetWaitTag;
                    }
                    return;
                }

                shouldExit = true;
                return;
            }

            lockedTarget = retargeted;
            target = retargeted;
            context.ClearCombatFacingIntent();
            context.TempTarget = retargeted as Pawn;
            context.TempThingTarget = retargeted;
            context.DesiredCombatDistance = query.DesiredDistance;
            combatAnchorPos = query.AnchorPos;
            combatAnchorUsable = query.Found;
            lostAnchorSinceTick = query.Found ? -1 : tick;
            noFeasibleAnchorSinceTick = query.Found ? -1 : tick;
            if (query.Found)
            {
                if (query.InitialScanUsedWeightedRandomSector)
                {
                    nextRandomSectorRetargetAllowedShot = shotsFired + RandomSectorRetargetShotLock;
                }

                MarkAnchorAccepted(context);
            }
            else
            {
                ClearAnchorSoftLock();
            }
            retargetRequested = false;
            nextOwnerFollowRetargetCheckTick = tick + OwnerFollowRetargetCheckTicks;
            nextLightValidationTick = tick;
            nextFullRescanTick = tick + fullRescanCooldownTicks;
            context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
            hasLastMovementNode = false;
            context.Movement.ResetFollowMovement(
                query.Found ? combatAnchorPos : context.GetDroneLogicWorldPos()
            );
        }

        bool anchorValid = combatAnchorUsable;
        if (anchorValid)
        {
            AutoSeekAnchorStabilityUtility.UpdateSoftLock(
                context,
                combatAnchorPos,
                ref anchorFlightPending,
                ref anchorSoftLockUntilTick
            );
        }

        bool anchorSoftLocked = AutoSeekAnchorStabilityUtility.IsSoftLocked(
            context,
            anchorFlightPending,
            anchorSoftLockUntilTick
        );

        if (!anchorValid || tick >= nextLightValidationTick)
        {
            nextLightValidationTick = tick + anchorValidationTicks;
            if (anchorSoftLocked && anchorValid)
            {
                anchorValid = AutoSeekAnchorStabilityUtility.IsAnchorHardUsable(context, combatAnchorPos);
            }
            else
            {
                anchorValid = AutoSeekAnchorQuery.IsAnchorUsable(
                    context,
                    target,
                    combatAnchorPos,
                    query
                );
            }
            combatAnchorUsable = anchorValid;
            if (anchorValid)
            {
                lostAnchorSinceTick = -1;
                noFeasibleAnchorSinceTick = -1;
            }
            else if (lostAnchorSinceTick < 0)
            {
                ClearAnchorSoftLock();
                lostAnchorSinceTick = tick;
                noFeasibleAnchorSinceTick = tick;
            }
        }

        if (tick >= nextFullRescanTick)
        {
            nextFullRescanTick = tick + fullRescanCooldownTicks;
            if (!anchorValid)
            {
                if (
                    AutoSeekAnchorQuery.TryFindAnchor(
                        context,
                        target,
                        spec,
                        AutoSeekAnchorQueryKind.AutoSeekSessionRescan,
                        out query,
                        combatAnchorPos.ToIntVec3(),
                        randomizeInitialScanAngle8Way: false
                    )
                )
                {
                    context.DesiredCombatDistance = query.DesiredDistance;
                    noFeasibleAnchorSinceTick = -1;
                    combatAnchorPos = query.AnchorPos;
                    anchorValid = true;
                    combatAnchorUsable = true;
                    lostAnchorSinceTick = -1;
                    MarkAnchorAccepted(context);
                    hasLastMovementNode = false;
                    context.Movement.ResetFollowMovement(combatAnchorPos);
                }
                else
                {
                    combatAnchorUsable = false;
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
            desiredPos = context.Movement.ComputeLaggedFollowTargetPosition(combatAnchorPos, 0f);
            if (desiredPos.HasValue)
            {
                const string followTag = "AutoSeekBasicFollow";
                Vector3 followPos = desiredPos.Value;
                followPos.y = 0f;
                if (!hasLastMovementNode
                    || !string.Equals(lastMovementNodeTag, followTag, StringComparison.Ordinal)
                    || !string.Equals(context.Movement.ActiveCommandKind, followTag, StringComparison.Ordinal)
                    || (lastMovementNodePos - followPos).Yto0().sqrMagnitude > MovementReapplyDistanceSq)
                {
                    context.Movement.ApplySinglePathNode(
                        new DronePathNode(
                            followPos,
                            followTag,
                            null,
                            DronePathApproachStyle.Default,
                            ProfileTestSettingStorage.LiveDefault
                        ),
                        followTag
                    );
                    hasLastMovementNode = true;
                    lastMovementNodePos = followPos;
                    lastMovementNodeTag = followTag;
                }
            }
            else
            {
                anchorValid = false;
                combatAnchorUsable = false;
                ClearAnchorSoftLock();
                if (lostAnchorSinceTick < 0)
                {
                    lostAnchorSinceTick = tick;
                }
                if (noFeasibleAnchorSinceTick < 0)
                {
                    noFeasibleAnchorSinceTick = tick;
                }
                Vector3 hoverPos = context.GetDroneLogicWorldPos();
                hoverPos.y = 0f;
                const string hoverTag = "AutoSeekBasicHoverWait";
                if (!hasLastMovementNode
                    || !string.Equals(lastMovementNodeTag, hoverTag, StringComparison.Ordinal)
                    || !string.Equals(context.Movement.ActiveCommandKind, hoverTag, StringComparison.Ordinal)
                    || (lastMovementNodePos - hoverPos).Yto0().sqrMagnitude > MovementReapplyDistanceSq)
                {
                    context.Movement.ApplySinglePathNode(
                        new DronePathNode(
                            hoverPos,
                            hoverTag,
                            null,
                            DronePathApproachStyle.Default,
                            ProfileTestSettingStorage.LiveDefault
                        ),
                        hoverTag
                    );
                    hasLastMovementNode = true;
                        lastMovementNodePos = hoverPos;
                        lastMovementNodeTag = hoverTag;
                    }
            }
        }
        else
        {
            Vector3 hoverPos = context.GetDroneLogicWorldPos();
            hoverPos.y = 0f;
            const string hoverTag = "AutoSeekBasicHoverWait";
            if (!hasLastMovementNode
                || !string.Equals(lastMovementNodeTag, hoverTag, StringComparison.Ordinal)
                || !string.Equals(context.Movement.ActiveCommandKind, hoverTag, StringComparison.Ordinal)
                || (lastMovementNodePos - hoverPos).Yto0().sqrMagnitude > MovementReapplyDistanceSq)
            {
                context.Movement.ApplySinglePathNode(
                    new DronePathNode(
                        hoverPos,
                        hoverTag,
                        null,
                        DronePathApproachStyle.Default,
                        ProfileTestSettingStorage.LiveDefault
                    ),
                    hoverTag
                );
                hasLastMovementNode = true;
                lastMovementNodePos = hoverPos;
                lastMovementNodeTag = hoverTag;
            }
        }
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        if (shouldExit)
        {
            return true;
        }

        if (context == null)
        {
            return true;
        }

        Thing target = lockedTarget;
        if (target == null
            || target.Destroyed
            || target is Pawn { Dead: true }
            || target is Pawn { Downed: true }
            || !context.IsThingHostileTarget(target))
        {
            if (manualMode)
            {
                return true;
            }

            retargetRequested = true;
            return false;
        }

        if (target is Pawn targetPawn
            && (targetPawn.IsPsychologicallyInvisible()
                || targetFilter != null && !targetFilter(targetPawn)))
        {
            if (manualMode)
            {
                return true;
            }

            retargetRequested = true;
            return false;
        }

        if (noFeasibleAnchorSinceTick >= 0)
        {
            int anchorLostExitTicks = 90;
            if (context.CurrentTick() - noFeasibleAnchorSinceTick >= anchorLostExitTicks)
            {
                if (manualMode)
                {
                    return true;
                }

                AutoSeekTargetBlacklist.AddBlacklist(
                    context?.DroneThing,
                    target,
                    context.CurrentTick() + NoFeasibleAnchorBlacklistTicks
                );
                retargetRequested = true;
                return false;
            }
        }

        bool beyondOwnerRange = OwnerEngageSpatial.IsBeyondOwnerEngageRange(context, target);
        if (!manualMode && beyondOwnerRange)
        {
            retargetRequested = true;
        }

        return false;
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

        if (manualMode)
        {
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ClearManualDecisionUnitTarget(spec);
        }
    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context)
    {
        Thing target = GetThingWeaponTarget(context);
        return target as Pawn;
    }

    public bool TryTickExecuteModule(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        ExecuteModuleInstance executeModule,
        DecisionUnitSpec spec
    )
    {
        Thing target = GetThingWeaponTarget(context);
        if (target == null || executeModule?.Module == null)
        {
            return true;
        }

        int tick = context?.CurrentTick() ?? 0;
        if (tick < executeModule.NextExecuteTick)
        {
            return true;
        }

        bool executed = executeModule?.Module is IExecuteModuleThingTarget thingTargetModule
            ? thingTargetModule.TryExecuteThingTarget(context, drone, caster, target, spec)
            : executeModule?.Module?.TryExecute(context, drone, caster, target as Pawn, spec) == true;
        if (executed)
        {
            shotsFired++;
            AutoSeekRepositionSettings repositionSettings = AutoSeekRepositionSettings.FromExecuteModule(executeModule);
            bool executionRoundCompleted = executeModule?.Module is IExecuteModuleRoundCompletionStatus roundStatus
                ? roundStatus.LastExecutionCompletedRound
                : true;
            if (executionRoundCompleted && repositionSettings.ForcedRepositionEnabled)
            {
                roundsSinceForcedRepositionCheck++;
                if (roundsSinceForcedRepositionCheck >= repositionSettings.ShotsBeforeForcedReposition)
                {
                    roundsSinceForcedRepositionCheck = 0;
                    if (Rand.Chance(repositionSettings.ForcedRepositionChance)
                        && AutoSeekForcedRepositionUtility.TryFindAnchor(
                            context,
                            spec,
                            target,
                            combatAnchorPos,
                            repositionSettings,
                            out AutoSeekAnchorQueryResult forcedQuery
                        ))
                    {
                        combatAnchorPos = forcedQuery.AnchorPos;
                        combatAnchorUsable = true;
                        lostAnchorSinceTick = -1;
                        noFeasibleAnchorSinceTick = -1;
                        MarkAnchorAccepted(context);
                        hasLastMovementNode = false;
                        context.Movement.ResetFollowMovement(combatAnchorPos);
                        context.Movement.ApplySinglePathNode(
                            new DronePathNode(
                                combatAnchorPos,
                                "AutoSeekBasicForcedReposition",
                                null,
                                DronePathApproachStyle.Default,
                                ProfileTestSettingStorage.LiveDefault
                            ),
                            "AutoSeekBasicForcedReposition"
                        );
                        hasLastMovementNode = true;
                        lastMovementNodePos = combatAnchorPos;
                        lastMovementNodeTag = "AutoSeekBasicForcedReposition";
                    }
                }
            }
        }

        return true;
    }

    private void MarkAnchorAccepted(DroneRuntimeContext context)
    {
        combatAnchorPos.y = 0f;
        AutoSeekAnchorStabilityUtility.StartSoftLock(
            context,
            ref anchorFlightPending,
            ref anchorSoftLockUntilTick
        );
    }

    private void ClearAnchorSoftLock()
    {
        anchorFlightPending = false;
        anchorSoftLockUntilTick = -1;
    }

    private Thing GetThingWeaponTarget(DroneRuntimeContext context)
    {
        if (context == null || !context.IsThingHostileTarget(lockedTarget))
        {
            return null;
        }

        return lockedTarget is Pawn pawn
            && (pawn.IsPsychologicallyInvisible()
                || targetFilter != null && !targetFilter(pawn))
            ? null
            : lockedTarget;
    }

}

internal static class AutoSeekForcedRepositionUtility
{
    public static bool TryFindAnchor(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        Thing target,
        Vector3 currentAnchorPos,
        AutoSeekRepositionSettings settings,
        out AutoSeekAnchorQueryResult query
    )
    {
        query = default;
        if (context?.Movement == null || target == null)
        {
            return false;
        }

        float maxTravel = context.Movement.GetDirectionalOuterEnterDistanceCells()
            * settings.MaxAnchorTravelDirectionalFraction;
        if (maxTravel <= 0f)
        {
            return false;
        }

        Vector3 dronePos = context.GetDroneLogicWorldPos();
        dronePos.y = 0f;
        IntVec3 currentAnchorCell = currentAnchorPos.ToIntVec3();
        AutoSeekAnchorSearchConstraints constraints = new(currentAnchorCell, dronePos, maxTravel);
        return AutoSeekAnchorQuery.TryFindAnchor(
            context,
            target,
            spec,
            AutoSeekAnchorQueryKind.AutoSeekSessionRescan,
            out query,
            currentAnchorCell,
            AutoSeekInitialScanAngleMode.WeightedRetargetSector,
            allowStickyOriginReuse: false,
            repositionSettings: settings,
            constraints: constraints
        );
    }
}

internal sealed class AutoSeekSonicSuppressionTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private const int DefaultShotsBeforeRetarget = 5;
    private const int BlacklistTicks = 90;
    private const int AnchorValidationTicks = 20;
    private const int FullRescanCooldownTicks = 60;
    private const int AnchorLostExitTicks = 90;
    private const float FireAnchorReachRadiusCells = 1.25f;
    private const float MovementReapplyDistanceSq = 0.0025f;

    private readonly DecisionUnitSpec spec;
    private readonly Pawn lockedTarget;
    private readonly Vector3 initialAnchorPos;
    private readonly bool manualMode;
    private readonly string manualModuleId;
    private Vector3 combatAnchorPos;
    private bool combatAnchorUsable;
    private bool anchorFlightPending;
    private int anchorSoftLockUntilTick = -1;
    private int nextLightValidationTick;
    private int nextFullRescanTick;
    private int lostAnchorSinceTick = -1;
    private int noFeasibleAnchorSinceTick = -1;
    private int shotsFired;
    private int shotsBeforeRetarget = DefaultShotsBeforeRetarget;
    private Vector3 currentFireAnchorPos;
    private bool hasFireAnchorPos;
    private bool fireAnchorReady;
    private bool resolvedShotsBeforeRetarget;
    private bool shouldExit;
    private bool hasLastMovementNode;
    private Vector3 lastMovementNodePos;
    private string lastMovementNodeTag;

    public AutoSeekSonicSuppressionTacticSession(
        DecisionUnitSpec spec,
        Pawn lockedTarget,
        Vector3 initialAnchorPos,
        bool manualMode = false,
        string manualModuleId = null
    )
    {
        this.spec = spec;
        this.lockedTarget = lockedTarget;
        initialAnchorPos.y = 0f;
        this.initialAnchorPos = initialAnchorPos;
        this.manualMode = manualMode;
        this.manualModuleId = manualModuleId;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        Pawn target = lockedTarget;
        if (target == null || context == null)
        {
            shouldExit = true;
            return;
        }

        AutoSeekAnchorQueryResult query = AutoSeekAnchorQuery.Describe(context, spec);
        context.DesiredCombatDistance = query.DesiredDistance;
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
        combatAnchorPos = initialAnchorPos;
        combatAnchorUsable = AutoSeekAnchorQuery.IsAnchorUsable(context, target, combatAnchorPos, query);
        if (!combatAnchorUsable)
        {
            AutoSeekAnchorQuery.TryFindAnchor(
                context,
                target,
                spec,
                AutoSeekAnchorQueryKind.AutoSeekSessionRescan,
                out query,
                randomizeInitialScanAngle8Way: false
            );
            if (query.Found)
            {
                combatAnchorPos = query.AnchorPos;
                combatAnchorUsable = true;
            }
        }

        if (combatAnchorUsable)
        {
            MarkAnchorAccepted(context);
        }

        context.Movement.ResetFollowMovement(
            combatAnchorUsable ? combatAnchorPos : context.GetDroneLogicWorldPos()
        );
        hasLastMovementNode = false;
        if (combatAnchorUsable)
        {
            currentFireAnchorPos = combatAnchorPos;
            currentFireAnchorPos.y = 0f;
            hasFireAnchorPos = true;
            fireAnchorReady = true;
            ApplyMovementNode(context, currentFireAnchorPos, "AutoSeekSonicSuppressionFollow");
        }
        else
        {
            lostAnchorSinceTick = context.CurrentTick();
            noFeasibleAnchorSinceTick = context.CurrentTick();
            ClearAnchorSoftLock();
            Vector3 hoverPos = context.GetDroneLogicWorldPos();
            hoverPos.y = 0f;
            currentFireAnchorPos = hoverPos;
            hasFireAnchorPos = true;
            fireAnchorReady = false;
            ApplyMovementNode(context, hoverPos, "AutoSeekSonicSuppressionHoverWait");
        }

        int tick = context.CurrentTick();
        nextLightValidationTick = tick;
        nextFullRescanTick = tick + FullRescanCooldownTicks;
    }

    public void TickActing(DroneRuntimeContext context)
    {
        Thing scannerThing = context?.GetScannerThing();
        Pawn target = lockedTarget;
        if (scannerThing == null
            || target == null
            || shouldExit
            || !context.IsPawnHostileTarget(target)
            || target.IsPsychologicallyInvisible())
        {
            shouldExit = true;
            return;
        }

        int tick = context.CurrentTick();
        AutoSeekAnchorQueryResult query = AutoSeekAnchorQuery.Describe(context, spec);
        context.DesiredCombatDistance = query.DesiredDistance;

        bool anchorValid = combatAnchorUsable;
        if (anchorValid)
        {
            AutoSeekAnchorStabilityUtility.UpdateSoftLock(
                context,
                combatAnchorPos,
                ref anchorFlightPending,
                ref anchorSoftLockUntilTick
            );
        }

        bool anchorSoftLocked = AutoSeekAnchorStabilityUtility.IsSoftLocked(
            context,
            anchorFlightPending,
            anchorSoftLockUntilTick
        );

        if (!anchorValid || tick >= nextLightValidationTick)
        {
            nextLightValidationTick = tick + AnchorValidationTicks;
            anchorValid = anchorSoftLocked && anchorValid
                ? AutoSeekAnchorStabilityUtility.IsAnchorHardUsable(context, combatAnchorPos)
                : AutoSeekAnchorQuery.IsAnchorUsable(context, target, combatAnchorPos, query);
            combatAnchorUsable = anchorValid;
            if (anchorValid)
            {
                lostAnchorSinceTick = -1;
                noFeasibleAnchorSinceTick = -1;
            }
            else if (lostAnchorSinceTick < 0)
            {
                ClearAnchorSoftLock();
                lostAnchorSinceTick = tick;
                noFeasibleAnchorSinceTick = tick;
            }
        }

        if (tick >= nextFullRescanTick)
        {
            nextFullRescanTick = tick + FullRescanCooldownTicks;
            if (!anchorValid)
            {
                if (
                    AutoSeekAnchorQuery.TryFindAnchor(
                        context,
                        target,
                        spec,
                        AutoSeekAnchorQueryKind.AutoSeekSessionRescan,
                        out query,
                        combatAnchorPos.ToIntVec3(),
                        randomizeInitialScanAngle8Way: false
                    )
                )
                {
                    context.DesiredCombatDistance = query.DesiredDistance;
                    noFeasibleAnchorSinceTick = -1;
                    combatAnchorPos = query.AnchorPos;
                    anchorValid = true;
                    combatAnchorUsable = true;
                    lostAnchorSinceTick = -1;
                    MarkAnchorAccepted(context);
                    hasLastMovementNode = false;
                    context.Movement.ResetFollowMovement(combatAnchorPos);
                }
                else
                {
                    combatAnchorUsable = false;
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
            desiredPos = context.Movement.ComputeLaggedFollowTargetPosition(combatAnchorPos, 0f);
            if (desiredPos.HasValue)
            {
                currentFireAnchorPos = desiredPos.Value;
                currentFireAnchorPos.y = 0f;
                hasFireAnchorPos = true;
                fireAnchorReady = true;
                ApplyMovementNode(context, desiredPos.Value, "AutoSeekSonicSuppressionFollow");
            }
            else
            {
                anchorValid = false;
                combatAnchorUsable = false;
                ClearAnchorSoftLock();
                if (lostAnchorSinceTick < 0)
                {
                    lostAnchorSinceTick = tick;
                }
                if (noFeasibleAnchorSinceTick < 0)
                {
                    noFeasibleAnchorSinceTick = tick;
                }
                Vector3 hoverPos = context.GetDroneLogicWorldPos();
                hoverPos.y = 0f;
                currentFireAnchorPos = hoverPos;
                hasFireAnchorPos = true;
                fireAnchorReady = false;
                ApplyMovementNode(context, hoverPos, "AutoSeekSonicSuppressionHoverWait");
            }
        }
        else
        {
            Vector3 hoverPos = context.GetDroneLogicWorldPos();
            hoverPos.y = 0f;
            currentFireAnchorPos = hoverPos;
            hasFireAnchorPos = true;
            fireAnchorReady = false;
            ApplyMovementNode(context, hoverPos, "AutoSeekSonicSuppressionHoverWait");
        }

        float fireAnchorDistance = hasFireAnchorPos
            ? (context.GetDroneLogicWorldPos() - currentFireAnchorPos).Yto0().magnitude
            : 0f;
        bool canFaceTargetForFire = fireAnchorReady
            && hasFireAnchorPos
            && fireAnchorDistance <= FireAnchorReachRadiusCells;
        context.Movement.SetYawBasisPolicy(canFaceTargetForFire
            ? DroneYawBasisPolicy.FaceTarget
            : DroneYawBasisPolicy.FollowPath);
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        if (shouldExit)
        {
            return true;
        }

        Pawn target = lockedTarget;
        if (context == null
            || target == null
            || target.Destroyed
            || target.Dead
            || target.Downed
            || !context.IsPawnHostileTarget(target)
            || target.IsPsychologicallyInvisible())
        {
            return true;
        }

        SonicSuppressionTargetingSettings settings = SonicSuppressionTargetingSettings.FromSpec(spec);
        if (SonicSuppressionTargetingUtility.GetSonicSuppressionSeverity(target) >= settings.SmartSeverityThreshold)
        {
            shouldExit = true;
            context?.RequestBehaviorPollNow();
            return true;
        }

        int nowTick = context?.CurrentTick() ?? 0;
        if (noFeasibleAnchorSinceTick >= 0 && nowTick - noFeasibleAnchorSinceTick >= AnchorLostExitTicks)
        {
            if (!manualMode)
            {
                AutoSeekTargetBlacklist.AddBlacklist(context?.DroneThing, target, nowTick + BlacklistTicks);
            }
            return true;
        }

        return !manualMode && OwnerEngageSpatial.IsBeyondOwnerEngageRange(context, target);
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

        if (manualMode)
        {
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ClearManualDecisionUnitTarget(spec);
        }
    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context) =>
        context != null
            && context.IsPawnHostileTarget(lockedTarget)
            && !lockedTarget.IsPsychologicallyInvisible()
                ? lockedTarget
                : null;

    public bool TryTickExecuteModule(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        ExecuteModuleInstance executeModule,
        DecisionUnitSpec spec
    )
    {
        if (shouldExit)
        {
            return true;
        }

        if (!resolvedShotsBeforeRetarget && executeModule != null)
        {
            resolvedShotsBeforeRetarget = true;
            if (executeModule.Config?.parameters != null)
            {
                for (int i = 0; i < executeModule.Config.parameters.Count; i++)
                {
                    var entry = executeModule.Config.parameters[i];
                    if (!string.Equals(entry?.key, "module.shootBase.shotsPerRound", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (int.TryParse(entry.value, out int parsedShots))
                    {
                        shotsBeforeRetarget = Math.Max(5, Math.Min(7, parsedShots));
                    }
                    break;
                }
            }
        }

        Pawn target = GetWeaponTarget(context);
        if (target == null || executeModule?.Module == null)
        {
            return true;
        }

        int tick = context?.CurrentTick() ?? 0;
        if (tick < executeModule.NextExecuteTick)
        {
            return true;
        }

        if (!fireAnchorReady
            || !hasFireAnchorPos
            || (context.GetDroneLogicWorldPos() - currentFireAnchorPos).Yto0().sqrMagnitude
                > FireAnchorReachRadiusCells * FireAnchorReachRadiusCells)
        {
            return true;
        }

        if (!executeModule.Module.TryExecute(context, drone, caster, target, spec))
        {
            return true;
        }

        shotsFired++;
        if (shotsFired >= shotsBeforeRetarget)
        {
            if (!manualMode)
            {
                AutoSeekTargetBlacklist.AddBlacklist(context?.DroneThing, target, context.CurrentTick() + BlacklistTicks);
            }
            shouldExit = true;
            context?.RequestBehaviorPollNow();
        }

        return true;
    }

    private void MarkAnchorAccepted(DroneRuntimeContext context)
    {
        combatAnchorPos.y = 0f;
        AutoSeekAnchorStabilityUtility.StartSoftLock(
            context,
            ref anchorFlightPending,
            ref anchorSoftLockUntilTick
        );
    }

    private void ClearAnchorSoftLock()
    {
        anchorFlightPending = false;
        anchorSoftLockUntilTick = -1;
    }

    private void ApplyMovementNode(DroneRuntimeContext context, Vector3 pos, string tag)
    {
        if (context?.Movement == null)
        {
            return;
        }

        pos.y = 0f;
        if (hasLastMovementNode
            && string.Equals(lastMovementNodeTag, tag, StringComparison.Ordinal)
            && string.Equals(context.Movement.ActiveCommandKind, tag, StringComparison.Ordinal)
            && (lastMovementNodePos - pos).Yto0().sqrMagnitude <= MovementReapplyDistanceSq)
        {
            return;
        }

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
        hasLastMovementNode = true;
        lastMovementNodePos = pos;
        lastMovementNodeTag = tag;
    }
}

internal static class AutoSeekAnchorStabilityUtility
{
    private const int AnchorInitialSoftLockTicks = 60;
    private const int AnchorArrivalSoftLockTicks = 15;
    private const float AnchorReachRadiusCells = 1.25f;

    public static void StartSoftLock(
        DroneRuntimeContext context,
        ref bool anchorFlightPending,
        ref int anchorSoftLockUntilTick
    )
    {
        int tick = context?.CurrentTick() ?? 0;
        anchorFlightPending = true;
        anchorSoftLockUntilTick = tick + AnchorInitialSoftLockTicks;
    }

    public static void UpdateSoftLock(
        DroneRuntimeContext context,
        Vector3 anchorPos,
        ref bool anchorFlightPending,
        ref int anchorSoftLockUntilTick
    )
    {
        if (context == null || !anchorFlightPending)
        {
            return;
        }

        Vector3 currentPos = context.GetDroneLogicWorldPos();
        currentPos.y = 0f;
        anchorPos.y = 0f;
        if ((currentPos - anchorPos).sqrMagnitude > AnchorReachRadiusCells * AnchorReachRadiusCells)
        {
            return;
        }

        int tick = context.CurrentTick();
        anchorFlightPending = false;
        anchorSoftLockUntilTick = Math.Max(anchorSoftLockUntilTick, tick + AnchorArrivalSoftLockTicks);
    }

    public static bool IsSoftLocked(
        DroneRuntimeContext context,
        bool anchorFlightPending,
        int anchorSoftLockUntilTick
    )
    {
        return context != null
            && (anchorFlightPending || context.CurrentTick() < anchorSoftLockUntilTick);
    }

    public static bool IsAnchorHardUsable(
        DroneRuntimeContext context,
        Vector3 anchorPos
    )
    {
        Thing scannerThing = context?.GetScannerThing();
        Map map = scannerThing?.Map;
        IntVec3 supportCell = anchorPos.ToIntVec3();
        bool mapOk = map != null;
        bool supportValid = supportCell.IsValid;
        bool inBounds = mapOk && supportValid && supportCell.InBounds(map);
        bool walkable = mapOk && inBounds && supportCell.Walkable(map);
        return mapOk && supportValid && inBounds && walkable;
    }
}
