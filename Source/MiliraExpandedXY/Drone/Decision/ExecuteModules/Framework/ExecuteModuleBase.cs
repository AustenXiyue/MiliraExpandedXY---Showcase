using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using RimWorld;
using UnityEngine;
using Verse;
using System.Collections.Generic;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

internal abstract class ExecuteModuleBase : IExecuteModule
{
    protected ExecuteModuleBase(string id)
    {
        Id = id;
    }

    protected ExecuteModuleInstance Instance { get; private set; }

    public string Id { get; }

    public virtual void Bind(ExecuteModuleInstance instance)
    {
        Instance = instance;
    }

    public virtual void ResetExecutionState()
    {
        if (Instance != null)
        {
            Instance.NextExecuteTick = 0;
        }
    }

    public virtual bool CanExecute(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec = null)
    {
        return CanExecutePawnTarget(context, target, spec);
    }

    protected bool CanExecutePawnTarget(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec = null, bool ignoreRange = false)
    {
        if (context?.DroneThing == null)
        {
            return false;
        }

        if (Instance?.TargetKind == ExecuteModuleTargetKind.None)
        {
            return true;
        }

        int ticksGame = Find.TickManager?.TicksGame ?? 0;
        if (Instance != null && ticksGame < Instance.NextExecuteTick)
        {
            return false;
        }

        if (target == null || !context.IsPawnAttackable(target))
        {
            return false;
        }

        Faction refFaction = context.GetReferenceFaction();
        bool hostile = refFaction != null && target.HostileTo(refFaction);
        if (Instance?.TargetKind == ExecuteModuleTargetKind.HostilePawn && !hostile)
        {
            return false;
        }

        if (Instance?.TargetKind == ExecuteModuleTargetKind.FriendlyPawn && hostile)
        {
            return false;
        }

        if (
            !ignoreRange
            &&
            Instance?.Config?.rangeCells > 0f
            && context.HorizontalDistanceToDrawPos(target) > Instance.Config.rangeCells + 0.1f
        )
        {
            return false;
        }

        if (
            Instance?.Config?.requiresLineOfSight == true
            && !GenSight.LineOfSight(context.GetDroneLogicCell(), target.Position, context.Map)
        )
        {
            return false;
        }

        return true;
    }

    protected bool CanExecuteHostileThingTarget(DroneRuntimeContext context, Thing target, DecisionUnitSpec spec = null)
    {
        if (context?.DroneThing == null)
        {
            return false;
        }

        if (Instance?.TargetKind == ExecuteModuleTargetKind.None)
        {
            return true;
        }

        int ticksGame = Find.TickManager?.TicksGame ?? 0;
        if (Instance != null && ticksGame < Instance.NextExecuteTick)
        {
            return false;
        }

        if (target is Pawn pawn)
        {
            return CanExecute(context, pawn, spec);
        }

        if (target == null || !context.IsThingAttackable(target))
        {
            return false;
        }

        Faction refFaction = context.GetReferenceFaction();
        bool hostile = refFaction != null && target.Faction != null && target.Faction.HostileTo(refFaction);
        if (Instance?.TargetKind == ExecuteModuleTargetKind.HostilePawn && !hostile)
        {
            return false;
        }

        if (Instance?.TargetKind == ExecuteModuleTargetKind.FriendlyPawn && hostile)
        {
            return false;
        }

        if (
            Instance?.Config?.rangeCells > 0f
            && context.HorizontalDistanceToDrawPos(target) > Instance.Config.rangeCells + 0.1f
        )
        {
            return false;
        }

        if (
            Instance?.Config?.requiresLineOfSight == true
            && !GenSight.LineOfSight(context.GetDroneLogicCell(), target.Position, context.Map)
        )
        {
            return false;
        }

        return true;
    }

    protected void ArmCooldown()
    {
        if (Instance == null)
        {
            return;
        }

        int ticksGame = Find.TickManager?.TicksGame ?? 0;
        Instance.NextExecuteTick = ticksGame + Mathf.Max(1, Instance.Config?.cooldownTicks ?? 0);
    }

    public abstract bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    );

    public virtual void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
    }
}
