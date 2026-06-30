using System.Collections.Generic;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal sealed class CraftingAssistTacticModule : IDroneTacticModule
{
    public string Id => "CraftingAssist";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (TryGetManualCraftingTarget(runtime, context, spec, out _))
        {
            return 99;
        }

        if (runtime != null && !runtime.IsModuleAutoTargetEnabled(spec?.PrimaryExecuteModuleId))
        {
            return 0;
        }

        return CraftingAssistTargeting.TryResolveOwnerCraftingTarget(context, out CraftingAssistTarget target)
            && CraftingAssistTargeting.TargetAllowedForPrimaryModule(context, spec, target)
            ? Mathf.Clamp(spec?.Tier ?? 0, 1, 99)
            : 0;
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime?.TryGetManualModuleTarget(spec?.PrimaryExecuteModuleId, out Thing manualTarget) == true)
        {
            if (CraftingAssistTargeting.TryResolveOwnerCraftingTargetForWorkTable(context, spec, manualTarget, out CraftingAssistTarget manualResolved))
            {
                return new CraftingAssistTacticSession(
                    spec,
                    manualResolved,
                    manualMode: true,
                    spec.PrimaryExecuteModuleId
                );
            }

            runtime.ClearManualModuleTarget(spec?.PrimaryExecuteModuleId);
            return null;
        }

        if (runtime != null && !runtime.IsModuleAutoTargetEnabled(spec?.PrimaryExecuteModuleId))
        {
            return null;
        }

        return CraftingAssistTargeting.TryResolveOwnerCraftingTarget(context, out CraftingAssistTarget target)
            && CraftingAssistTargeting.TargetAllowedForPrimaryModule(context, spec, target)
            ? new CraftingAssistTacticSession(spec, target)
            : null;
    }

    private static bool TryGetManualCraftingTarget(
        Comp_DemoDroneRuntime runtime,
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out CraftingAssistTarget target
    )
    {
        target = default;
        if (runtime?.TryGetManualModuleTarget(spec?.PrimaryExecuteModuleId, out Thing manualTarget) != true)
        {
            return false;
        }

        if (CraftingAssistTargeting.TryResolveOwnerCraftingTargetForWorkTable(context, spec, manualTarget, out target))
        {
            return true;
        }

        runtime.ClearManualModuleTarget(spec?.PrimaryExecuteModuleId);
        return false;
    }
}

internal readonly struct CraftingAssistTarget
{
    public CraftingAssistTarget(
        Job job,
        JobDriver_DoBill driver,
        Bill bill,
        Thing workTable,
        UnfinishedThing unfinishedThing
    )
    {
        Job = job;
        Driver = driver;
        Bill = bill;
        WorkTable = workTable;
        UnfinishedThing = unfinishedThing;
    }

    public Job Job { get; }
    public JobDriver_DoBill Driver { get; }
    public Bill Bill { get; }
    public Thing WorkTable { get; }
    public UnfinishedThing UnfinishedThing { get; }
    public Thing BeamTarget => UnfinishedThing != null && UnfinishedThing.Spawned && !UnfinishedThing.Destroyed
        ? UnfinishedThing
        : WorkTable;
}

internal static class CraftingAssistTargeting
{
    public static bool TryResolveOwnerCraftingTarget(DroneRuntimeContext context, out CraftingAssistTarget resolved)
    {
        resolved = default;
        Pawn owner = context?.OwnerPawn;
        if (owner?.Map == null || context?.Map == null || owner.Map != context.Map)
        {
            return false;
        }

        Job job = owner.CurJob;
        if (job?.def != JobDefOf.DoBill || job.bill?.recipe?.workSkill != SkillDefOf.Crafting)
        {
            return false;
        }

        if (owner.jobs?.curDriver is not JobDriver_DoBill driver || driver.ActiveSkill != SkillDefOf.Crafting)
        {
            return false;
        }

        Thing workTable = job.GetTarget(TargetIndex.A).Thing ?? driver.BillGiver as Thing;
        if (workTable == null || workTable.Destroyed || !workTable.Spawned || workTable.Map != context.Map)
        {
            return false;
        }

        if (!GenAdj.AdjacentTo8WayOrInside(owner.Position, workTable))
        {
            return false;
        }

        UnfinishedThing unfinishedThing = ResolveUnfinishedThing(job, job.bill, workTable);
        if (unfinishedThing != null
            && (unfinishedThing.Destroyed
                || unfinishedThing.Recipe != job.bill.recipe
                || unfinishedThing.BoundWorkTable != null && unfinishedThing.BoundWorkTable != workTable))
        {
            unfinishedThing = null;
        }

        resolved = new CraftingAssistTarget(job, driver, job.bill, workTable, unfinishedThing);
        return true;
    }

    public static bool TryResolveOwnerCraftingTargetForWorkTable(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        Thing workTable,
        out CraftingAssistTarget resolved
    )
    {
        resolved = default;
        if (workTable == null
            || !TryResolveOwnerCraftingTarget(context, out CraftingAssistTarget current)
            || current.WorkTable != workTable
            || !TargetAllowedForPrimaryModule(context, spec, current))
        {
            return false;
        }

        resolved = current;
        return true;
    }

    public static bool MatchesLockedTarget(CraftingAssistTarget current, CraftingAssistTarget locked)
    {
        return current.Job == locked.Job
            && current.Driver == locked.Driver
            && current.Bill == locked.Bill
            && current.WorkTable == locked.WorkTable
            && current.UnfinishedThing == locked.UnfinishedThing;
    }

    public static bool TargetAllowedForPrimaryModule(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        CraftingAssistTarget target
    )
    {
        ExecuteModuleInstance executeModule =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec);
        return executeModule?.Module is not CraftingBeamExecuteModule craftingBeam
            || !craftingBeam.QualityWorkEnabled
            || CanReceiveQualityWork(target);
    }

    public static bool CanReceiveQualityWork(CraftingAssistTarget target)
    {
        UnfinishedThing unfinishedThing = target.UnfinishedThing;
        RecipeDef recipe = unfinishedThing?.Recipe ?? target.Bill?.recipe;
        if (unfinishedThing == null
            || recipe == null
            || !recipe.UsesUnfinishedThing
            || recipe.unfinishedThingDef?.isUnfinishedThing != true
            || unfinishedThing.Destroyed
            || !unfinishedThing.Spawned
            || unfinishedThing.TryGetComp<Comp_CraftingQualityWork>() == null
            || recipe.products == null)
        {
            return false;
        }

        for (int i = 0; i < recipe.products.Count; i++)
        {
            ThingDef productDef = recipe.products[i]?.thingDef;
            if (productDef?.comps == null)
            {
                continue;
            }

            for (int j = 0; j < productDef.comps.Count; j++)
            {
                if (typeof(CompQuality).IsAssignableFrom(productDef.comps[j]?.compClass))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static Vector3 BeamTargetDrawPos(CraftingAssistTarget target)
    {
        Thing beamTarget = target.BeamTarget;
        Vector3 pos = beamTarget?.DrawPos ?? target.WorkTable?.DrawPos ?? Vector3.zero;
        pos.y = AltitudeLayer.MetaOverlays.AltitudeFor();
        return pos;
    }

    private static UnfinishedThing ResolveUnfinishedThing(Job job, Bill bill, Thing workTable)
    {
        if (bill is Bill_ProductionWithUft billWithUft && IsRelevantUnfinishedThing(billWithUft.BoundUft, bill, workTable))
        {
            return billWithUft.BoundUft;
        }

        UnfinishedThing target = TryGetUnfinishedThing(job.GetTarget(TargetIndex.A), bill, workTable)
            ?? TryGetUnfinishedThing(job.GetTarget(TargetIndex.B), bill, workTable)
            ?? TryGetUnfinishedThing(job.GetTarget(TargetIndex.C), bill, workTable);
        if (target != null)
        {
            return target;
        }

        return TryGetUnfinishedThingFromQueue(job.GetTargetQueue(TargetIndex.A), bill, workTable)
            ?? TryGetUnfinishedThingFromQueue(job.GetTargetQueue(TargetIndex.B), bill, workTable);
    }

    private static UnfinishedThing TryGetUnfinishedThing(LocalTargetInfo target, Bill bill, Thing workTable)
    {
        return target.Thing is UnfinishedThing unfinishedThing
            && IsRelevantUnfinishedThing(unfinishedThing, bill, workTable)
            ? unfinishedThing
            : null;
    }

    private static UnfinishedThing TryGetUnfinishedThingFromQueue(
        List<LocalTargetInfo> queue,
        Bill bill,
        Thing workTable
    )
    {
        if (queue == null)
        {
            return null;
        }

        for (int i = 0; i < queue.Count; i++)
        {
            UnfinishedThing unfinishedThing = TryGetUnfinishedThing(queue[i], bill, workTable);
            if (unfinishedThing != null)
            {
                return unfinishedThing;
            }
        }

        return null;
    }

    private static bool IsRelevantUnfinishedThing(UnfinishedThing unfinishedThing, Bill bill, Thing workTable)
    {
        if (unfinishedThing == null || bill?.recipe == null || unfinishedThing.Destroyed)
        {
            return false;
        }

        if (unfinishedThing.Recipe != bill.recipe)
        {
            return false;
        }

        Thing boundTable = unfinishedThing.BoundWorkTable;
        return boundTable == null || boundTable == workTable;
    }
}
