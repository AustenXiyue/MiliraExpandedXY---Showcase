using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal sealed class AoeHediffTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private readonly DecisionUnitSpec spec;
    private readonly Pawn centerPawn;
    private readonly int expectedTargetCount;
    private IntVec3 effectCenterCell = IntVec3.Invalid;
    private Vector3 effectCenterPos;
    private Vector3 holdPos;
    private int sessionStartTick;
    private bool initialized;
    private bool applied;
    private bool completed;
    private bool waitingForCooldown;

    public AoeHediffTacticSession(DecisionUnitSpec spec, Pawn centerPawn, int expectedTargetCount)
    {
        this.spec = spec;
        this.centerPawn = centerPawn;
        this.expectedTargetCount = expectedTargetCount;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        applied = false;
        completed = false;
        waitingForCooldown = false;
        initialized = false;
        if (context == null || centerPawn == null)
        {
            return;
        }

        context.TempTarget = centerPawn;
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
        sessionStartTick = context.CurrentTick();
        InitializeHold(context);
    }

    public void TickActing(DroneRuntimeContext context)
    {
        if (context == null || centerPawn == null)
        {
            return;
        }

        ApplyHold(context);
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        if (completed)
        {
            return true;
        }

        if (context == null || !initialized)
        {
            return true;
        }

        return context.CurrentTick() - sessionStartTick >= 900;
    }

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        if (context != null && context.TempTarget == centerPawn)
        {
            context.TempTarget = null;
        }

    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context) =>
        context != null && centerPawn != null && context.IsPawnHostileTarget(centerPawn)
            ? centerPawn
            : null;

    public bool TryTickExecuteModule(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        ExecuteModuleInstance executeModule,
        DecisionUnitSpec spec
    )
    {
        if (completed)
        {
            return true;
        }

        if (context == null || !initialized)
        {
            completed = true;
            return true;
        }

        if (!context.IsPawnHostileTarget(centerPawn))
        {
            completed = true;
            return true;
        }

        ApplyHold(context);
        if (executeModule?.Module is not AoeHediffExecuteModule aoeModule)
        {
            completed = true;
            return true;
        }

        if (waitingForCooldown)
        {
            int tick = context.CurrentTick();
            if (executeModule.NextExecuteTick > tick)
            {
                if (!context.IsPawnHostileTarget(centerPawn))
                {
                    completed = true;
                    return true;
                }

                effectCenterCell = centerPawn.Position;
                effectCenterPos = centerPawn.DrawPos;
                effectCenterPos.y = 0f;
                ApplyHold(context);
                return true;
            }

            waitingForCooldown = false;
        }

        bool beamCycleCompleted = aoeModule.TickWarmupBeam(
            context,
            drone,
            caster,
            effectCenterCell,
            effectCenterPos,
            this.spec,
            out applied
        );
        if (!beamCycleCompleted)
        {
            return true;
        }

        if (!applied || !context.IsPawnHostileTarget(centerPawn))
        {
            completed = true;
            return true;
        }

        AoeHediffSettings settings = AoeHediffSettings.FromConfig(executeModule.Config);
        Hediff centerHediff = centerPawn.health?.hediffSet?.GetFirstHediffOfDef(settings.HediffDef);
        float targetSeverity = Mathf.Min(settings.EffectiveMaxSeverity, settings.SeverityThreshold);
        if (centerHediff == null
            || targetSeverity < float.MaxValue && centerHediff.Severity >= targetSeverity - 0.01f)
        {
            completed = true;
            return true;
        }

        effectCenterCell = centerPawn.Position;
        effectCenterPos = centerPawn.DrawPos;
        effectCenterPos.y = 0f;
        waitingForCooldown = true;
        return true;
    }

    private void InitializeHold(DroneRuntimeContext context)
    {
        if (context?.Map == null || centerPawn == null)
        {
            return;
        }

        effectCenterCell = centerPawn.Position;
        effectCenterPos = centerPawn.DrawPos;
        effectCenterPos.y = 0f;
        holdPos = context.GetDroneLogicWorldPos();
        holdPos.y = 0f;
        context.Movement.ResetFollowMovement(context.GetDroneLogicCell());
        initialized = true;
        ApplyHold(context);
    }

    private void ApplyHold(DroneRuntimeContext context)
    {
        if (context == null || !initialized)
        {
            return;
        }

        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                holdPos,
                "AoeHediffWarmupHold",
                null,
                DronePathApproachStyle.Default,
                ProfileTestSettingStorage.LiveDefault,
                null,
                false,
                null,
                0f,
                DroneSpeedApproachMode.HardBrake,
                effectCenterPos,
                1
            ),
            "AoeHediffWarmupHold"
        );
    }

}
