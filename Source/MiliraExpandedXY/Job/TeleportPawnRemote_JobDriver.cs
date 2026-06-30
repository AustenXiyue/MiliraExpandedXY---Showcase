using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Remote teleport job: wait for 300 ticks, then teleport target pawn and nearby items to destination.
/// On success, consume shared charges from the wearer's amulet.
/// </summary>
public class TeleportPawnRemote_JobDriver : JobDriver
{

    // TargetIndex.A: target pawn to teleport
    // TargetIndex.B: destination cell
    private Pawn TargetPawn => (Pawn)job.GetTarget(TargetIndex.A).Thing;
    private IntVec3 DestinationCell => job.GetTarget(TargetIndex.B).Cell;

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => TargetPawn == null || TargetPawn.Destroyed || TargetPawn.Dead);
        this.FailOn(() => !DestinationCell.IsValid || !DestinationCell.InBounds(pawn.Map));

        // The pawn stays where they are; warmup wait
        // Attach progress bar to the caster
        job.SetTarget(TargetIndex.C, pawn);
        int waitTicks = job.maxNumMeleeAttacks > 0 ? job.maxNumMeleeAttacks : 300; // Use configurable duration or default
        Toil wait = Toils_General.Wait(waitTicks);
        wait.handlingFacing = true;
        wait.initAction = delegate
        {
            if (TargetPawn != null && !TargetPawn.Destroyed)
            {
                pawn.rotationTracker.FaceTarget(TargetPawn);
            }
        };
        wait.tickAction = delegate
        {
            if (TargetPawn != null && !TargetPawn.Destroyed)
                pawn.rotationTracker.FaceTarget(TargetPawn);
        };
        // Progress bar shows on the caster (TargetIndex.C)
        wait.WithProgressBarToilDelay(TargetIndex.C, false, -0.5f);
        yield return wait;

        // Perform teleport
        yield return Toils_General.Do(DoTeleport);
    }

    private void DoTeleport()
    {
        var actor = pawn;
        if (TargetPawn == null || TargetPawn.Destroyed || TargetPawn.Dead)
            return;

        // No need to cleanup motes as they're temporary flecks

        // Play teleport effects
        SoundDefOf.Psycast_Skip_Entry.PlayOneShot(new TargetInfo(TargetPawn.Position, pawn.Map));
        SoundDefOf.Psycast_Skip_Exit.PlayOneShot(new TargetInfo(DestinationCell, pawn.Map));

        // Create entry and exit effects
        FleckMaker.Static(TargetPawn.Position, pawn.Map, FleckDefOf.PsycastSkipFlashEntry);
        FleckMaker.Static(DestinationCell, pawn.Map, FleckDefOf.PsycastSkipInnerExit);
        FleckMaker.Static(DestinationCell, pawn.Map, FleckDefOf.PsycastSkipOuterRingExit);

        // Collect items within 2 tiles of target pawn
        var itemsToTeleport = new List<Thing>();
        var searchCells = GenRadial.RadialCellsAround(TargetPawn.Position, 2f, true);

        foreach (var cell in searchCells)
        {
            if (!cell.InBounds(pawn.Map))
                continue;

            var things = cell.GetThingList(pawn.Map);
            for (int i = things.Count - 1; i >= 0; i--)
            {
                var thing = things[i];
                if (
                    thing != TargetPawn
                    && thing.def.category == ThingCategory.Item
                    && thing.SpawnedOrAnyParentSpawned
                )
                {
                    itemsToTeleport.Add(thing);
                }
            }
        }

        // Teleport the target pawn
        TargetPawn.Position = DestinationCell;
        TargetPawn.stances.stunner.StunFor(60, actor, addBattleLog: false, showMote: false);
        TargetPawn.Notify_Teleported();

        // Unfog destination if player controlled
        if (
            (TargetPawn.Faction == Faction.OfPlayer || TargetPawn.IsPlayerControlled)
            && DestinationCell.Fogged(pawn.Map)
        )
        {
            FloodFillerFog.FloodUnfog(DestinationCell, pawn.Map);
        }

        // Teleport items
        foreach (var item in itemsToTeleport)
        {
            if (item.Destroyed || item.Map != pawn.Map)
                continue;

            try
            {
                // Store the item's current state
                IntVec3 originalPos = item.Position;

                // Remove item from current position without destroying it
                item.DeSpawn(DestroyMode.Vanish);

                // Try to place item near destination
                if (!GenPlace.TryPlaceThing(item, DestinationCell, pawn.Map, ThingPlaceMode.Near))
                {
                    // If placement fails, try to restore to original position
                    if (!GenPlace.TryPlaceThing(item, originalPos, pawn.Map, ThingPlaceMode.Direct))
                    {
                        // If even restoration fails, drop it somewhere safe
                        GenPlace.TryPlaceThing(item, originalPos, pawn.Map, ThingPlaceMode.Near);
                    }
                }
            }
            catch (System.Exception)
            {
            }
        }

        // Send skip used signal for any mod compatibility
        CompAbilityEffect_Teleport.SendSkipUsedSignal(DestinationCell, TargetPawn);

        // Try consume shared charges from the same apparel that provides the gizmo
        var apparelTracker = actor.apparel;
        if (apparelTracker != null)
        {
            foreach (var ap in apparelTracker.WornApparel)
            {
                var comp = ap.GetComp<MEXY_SharedChargeGizmoComp>();
                if (comp != null)
                {
                    int cost = Mathf.Max(0, job.count);
                    comp.TryConsumeCharges(cost);
                    break;
                }
            }
        }
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
}
