using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Remote Teleport gizmo: first select a friendly pawn, then select destination to teleport pawn and nearby items.
/// Charges are consumed by the job on success only.
/// </summary>
public class TeleportPawnGizmoEntry : GizmoEntryBase
{
    public int chargeCost = 3;
    public float range = 999f; // <=0 means unlimited

    public override IEnumerable<Gizmo> BuildGizmos(MEXY_SharedChargeGizmoComp ctx)
    {
        var wearer = ctx.Wearer;
        var reload = ctx;
        if (wearer == null)
            yield break;

        // Use the advanced command with custom preview
        var cmd = new Command_TargetWithRangePreview
        {
            defaultLabel = (labelKey ?? "MEXY_TeleportPawn").Translate(),
            defaultDesc = !string.IsNullOrEmpty(descKey) ? descKey.Translate(chargeCost) : null,
            icon = ResolveIcon(),
            targetingParams = new TargetingParameters
            {
                canTargetPawns = true,
                canTargetSelf = false,
                canTargetCorpses = false,
                canTargetBuildings = false,
                canTargetLocations = false,
                mapObjectTargetsMustBeAutoAttackable = false,
                validator = t => t.Thing is Pawn p && IsValidPawn(wearer, p),
            },
            action = t => OnTargetPawn(ctx, t),
            Order = order,
            displayRange = range > 0f && range < 999f ? range : -1f,
            rangeCenter = wearer,
            rangeColor = Color.cyan,
            chargeCost = this.chargeCost,
            chargeContext = ctx,
            // Custom preview: highlight valid pawn targets in green, invalid in red
            customPreviewDraw = (target, center) =>
            {
                if (target.Thing is Pawn targetPawn)
                {
                    bool valid = IsValidPawn(center, targetPawn);
                    Color highlightColor = valid ? Color.green : Color.red;
                    GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
                    
                    // Draw a line from caster to target
                    if (valid)
                    {
                        GenDraw.DrawLineBetween(center.DrawPos, target.CenterVector3, SimpleColor.Green);
                        GenDraw.DrawRadiusRing(targetPawn.Position, 2f, Color.yellow); // Teleport radius
                        
                        // Get and highlight items that will be teleported along with the pawn
                        var itemCells = GetItemCellsAroundPawn(targetPawn, center);
                        foreach (var itemCell in itemCells)
                        {
                            GenDraw.DrawTargetHighlightWithLayer(itemCell, AltitudeLayer.MetaOverlays);
                        }
                    }
                }
            }
        };

        if (!HasEnough(reload))
            cmd.Disable("MEXY_SharedCharge_NotEnough".Translate());

        yield return cmd;
    }

    private bool HasEnough(MEXY_SharedChargeGizmoComp reload) =>
        reload != null && reload.GetRemainingCharges() >= chargeCost;

    private bool IsValidPawn(Pawn wearer, Pawn target)
    {
        if (target == null || target.Dead || target.Destroyed)
            return false;
        if (target.Map != wearer.Map)
            return false;

        // Only allow friendly pawns (same faction or allied)
        if (target.Faction != wearer.Faction)
            return false;
        if (target == wearer)
            return false;

        // Check range
        if (range > 0f && wearer.Position.DistanceTo(target.Position) > range)
            return false;

        // Check if pawn can be teleported (not too large, not skip resistant)
        if (target.BodySize > 2f) // Similar to vanilla skip limitations
            return false;

        if (target.kindDef?.skipResistant == true)
            return false;

        return true;
    }

    private List<IntVec3> GetItemCellsAroundPawn(Pawn targetPawn, Pawn caster)
    {
        var itemCells = new List<IntVec3>();
        
        if (targetPawn == null || targetPawn.Map == null || !targetPawn.Spawned)
            return itemCells;

        var searchCells = GenRadial.RadialCellsAround(targetPawn.Position, 2f, true);
        
        foreach (var cell in searchCells)
        {
            if (!cell.InBounds(targetPawn.Map))
                continue;

            var things = cell.GetThingList(targetPawn.Map);
            bool hasItems = false;
            
            for (int i = things.Count - 1; i >= 0; i--)
            {
                var thing = things[i];
                if (
                    thing != targetPawn
                    && thing.def.category == ThingCategory.Item
                    && !thing.IsForbidden(caster)
                    && thing.SpawnedOrAnyParentSpawned
                )
                {
                    hasItems = true;
                    break;
                }
            }
            
            if (hasItems)
            {
                itemCells.Add(cell);
            }
        }
        
        return itemCells;
    }

    private void OnTargetPawn(MEXY_SharedChargeGizmoComp ctx, LocalTargetInfo pawnTarget)
    {
        var wearer = ctx.Wearer;
        if (wearer == null || wearer.Downed)
            return;
        if (pawnTarget.Thing is not Pawn targetPawn || !IsValidPawn(wearer, targetPawn))
            return;
        if (!HasEnough(ctx))
        {
            Messages.Message(
                "MEXY_SharedCharge_NotEnough".Translate(),
                MessageTypeDefOf.RejectInput
            );
            return;
        }

        // Now ask for destination
        Find.Targeter.BeginTargeting(
            new TargetingParameters
            {
                canTargetPawns = false,
                canTargetCorpses = false,
                canTargetBuildings = false,
                canTargetLocations = true,
                validator = dest => IsValidDestination(targetPawn, dest.Cell),
            },
            dest => OnTargetDestination(ctx, targetPawn, dest),
            wearer,
            null,
            ResolveIcon()
        );
    }

    private bool IsValidDestination(Pawn targetPawn, IntVec3 destCell)
    {
        if (!destCell.IsValid || !destCell.InBounds(targetPawn.Map))
            return false;

        // Check if destination is passable for the target pawn
        if (!destCell.Standable(targetPawn.Map))
            return false;

        // Check if there's already a pawn at destination
        if (destCell.GetFirstPawn(targetPawn.Map) != null)
            return false;

        // Optional: add range check from target pawn to destination
        // if (targetPawn.Position.DistanceTo(destCell) > maxTeleportRange)
        //     return false;

        return true;
    }

    private void OnTargetDestination(
        MEXY_SharedChargeGizmoComp ctx,
        Pawn targetPawn,
        LocalTargetInfo destination
    )
    {
        var wearer = ctx.Wearer;
        if (wearer == null || wearer.Downed)
            return;
        if (targetPawn == null || targetPawn.Dead || targetPawn.Destroyed)
            return;
        if (!destination.IsValid || !IsValidDestination(targetPawn, destination.Cell))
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

        // Enqueue remote teleport job
        wearer.pather?.StopDead();
        wearer.jobs?.StopAll();

        Job job = JobMaker.MakeJob(
            Defof_MEXY.MEXY_TeleportPawnRemote,
            targetPawn,
            destination.Cell
        );
        job.count = chargeCost; // pass cost through count so the driver can consume on success
        job.maxNumMeleeAttacks = jobTicks; // pass job duration through maxNumMeleeAttacks
        job.playerForced = true;
        wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);

        // Show message about what's happening
        Messages.Message(
            "MEXY_TeleportStarted".Translate(
                targetPawn.Named("PAWN"),
                destination.Cell.Named("DESTINATION")
            ),
            new LookTargets(
                new TargetInfo[] { targetPawn, new TargetInfo(destination.Cell, targetPawn.Map) }
            ),
            MessageTypeDefOf.TaskCompletion
        );
    }
}
