using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Guardshield placement gizmo: select a location to place a MEXY_Guardshield after job completion.
/// Charges are consumed by the job on success only.
/// </summary>
public class GuardshieldGizmoEntry : GizmoEntryBase
{
    public int chargeCost = 2;
    public float range = 30f; // <=0 means unlimited

    public override IEnumerable<Gizmo> BuildGizmos(MEXY_SharedChargeGizmoComp ctx)
    {
        var wearer = ctx.Wearer;
        var reload = ctx;
        if (wearer == null)
            yield break;

        var cmd = new Command_TargetWithRangePreview
        {
            defaultLabel = (labelKey ?? "MEXY_PlaceGuardshield").Translate(),
            defaultDesc = !string.IsNullOrEmpty(descKey) ? descKey.Translate(chargeCost) : null,
            icon = ResolveIcon(),
            targetingParams = new TargetingParameters
            {
                canTargetPawns = false,
                canTargetCorpses = false,
                canTargetBuildings = false,
                canTargetLocations = true,
                mapObjectTargetsMustBeAutoAttackable = false,
                validator = t => IsValidLocation(wearer, t.Cell),
            },
            action = t => OnTarget(ctx, t),
            Order = order,
            displayRange = range > 0f && range < 999f ? range : -1f,
            rangeCenter = wearer,
            rangeColor = Color.blue,
            chargeCost = this.chargeCost,
            chargeContext = ctx,
            // Custom preview: show guardshield effective area at target location
            customPreviewDraw = (target, center) =>
            {
                if (target.IsValid && IsValidLocation(center, target.Cell))
                {
                    // Show the guardshield's protective area (4.9 tile radius)
                    GenDraw.DrawRadiusRing(target.Cell, 4.9f, Color.green);
                    GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
                }
            }
        };

        if (!HasEnough(reload))
            cmd.Disable("MEXY_SharedCharge_NotEnough".Translate());

        yield return cmd;
    }

    private bool HasEnough(MEXY_SharedChargeGizmoComp reload) =>
        reload != null && reload.GetRemainingCharges() >= chargeCost;

    private bool IsValidLocation(Pawn wearer, IntVec3 targetCell)
    {
        if (!targetCell.IsValid || !targetCell.InBounds(wearer.Map))
            return false;

        // Check range
        if (range > 0f && wearer.Position.DistanceTo(targetCell) > range)
            return false;

        // Check if location is passable (guardshield can be placed on any passable terrain)
        if (!targetCell.Standable(wearer.Map))
            return false;

        // Don't place on existing guardshields or similar blocking items
        var existingThings = targetCell.GetThingList(wearer.Map);
        foreach (var thing in existingThings)
        {
            if (thing.def.defName == "MEXY_Guardshield")
                return false;
            
            // Check if there's a building or other major obstruction
            if (thing.def.category == ThingCategory.Building && thing.def.fillPercent >= 1.0f)
                return false;
        }

        return true;
    }

    private void OnTarget(MEXY_SharedChargeGizmoComp ctx, LocalTargetInfo target)
    {
        var wearer = ctx.Wearer;
        if (wearer == null || wearer.Downed)
            return;
        if (!target.IsValid || !IsValidLocation(wearer, target.Cell))
            return;
        if (!HasEnough(ctx))
        {
            Messages.Message(
                "MEXY_SharedCharge_NotEnough".Translate(),
                MessageTypeDefOf.RejectInput
            );
            return;
        }

        clickSound?.PlayOneShotOnCamera();

        // Enqueue guardshield placement job
        wearer.pather?.StopDead();
        wearer.jobs?.StopAll();

        Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_PlaceGuardshieldRemote, target.Cell);
        job.count = chargeCost; // pass cost through count so the driver can consume on success
        job.maxNumMeleeAttacks = jobTicks; // pass job duration through maxNumMeleeAttacks
        job.playerForced = true;
        wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);

        // Show message about what's happening
        Messages.Message(
            "MEXY_GuardshieldPlacement_Started".Translate(target.Cell.Named("DESTINATION")),
            new LookTargets(new TargetInfo(target.Cell, wearer.Map)),
            MessageTypeDefOf.TaskCompletion
        );
    }
}
