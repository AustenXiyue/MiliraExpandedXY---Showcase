using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Remote guardshield placement job: wait for 300 ticks, then spawn a MEXY_Guardshield at the target location.
/// On success, consume shared charges from the wearer's amulet.
/// </summary>
public class PlaceGuardshieldRemote_JobDriver : JobDriver
{
    private Mote warmupMote;

    // TargetIndex.A: destination cell for guardshield
    private IntVec3 DestinationCell => job.GetTarget(TargetIndex.A).Cell;

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOn(() => !DestinationCell.IsValid || !DestinationCell.InBounds(pawn.Map));

        // The pawn stays where they are; warmup wait
        // Attach progress bar to the caster
        job.SetTarget(TargetIndex.B, pawn);
        int waitTicks = job.maxNumMeleeAttacks > 0 ? job.maxNumMeleeAttacks : 300; // Use configurable duration or default
        Toil wait = Toils_General.Wait(waitTicks);
        wait.handlingFacing = true;
        wait.initAction = delegate
        {
            if (DestinationCell.IsValid)
            {
                pawn.rotationTracker.FaceCell(DestinationCell);
            }
        };
        wait.tickAction = delegate
        {
            if (DestinationCell.IsValid)
            {
                pawn.rotationTracker.FaceCell(DestinationCell);
                // Spawn and maintain warmup mote on the caster
                warmupMote ??= MoteMaker.MakeAttachedOverlay(
                    pawn,
                    Defof_MEXY.MEXY_Mote_ResurrectWarmupOracle, // Reuse existing warmup mote
                    Vector3.zero
                );
                warmupMote?.Maintain();
            }
        };
        // Progress bar shows on the caster (TargetIndex.B)
        wait.WithProgressBarToilDelay(TargetIndex.B, false, -0.5f);
        yield return wait;

        // Perform guardshield placement
        yield return Toils_General.Do(DoPlaceGuardshield);
    }

    private void DoPlaceGuardshield()
    {
        var actor = pawn;
        if (!DestinationCell.IsValid || !DestinationCell.InBounds(pawn.Map))
            return;

        // Cleanup warmup mote
        warmupMote?.Destroy();
        warmupMote = null;

        try
        {
            // Check if location is still valid
            if (!DestinationCell.Standable(pawn.Map))
            {
                Messages.Message(
                    "MEXY_GuardshieldPlacement_Failed_InvalidLocation".Translate(),
                    MessageTypeDefOf.RejectInput
                );
                return;
            }

            // Check for conflicting things at destination
            var existingThings = DestinationCell.GetThingList(pawn.Map);
            foreach (var thing in existingThings)
            {
                if (thing.def.defName == "MEXY_Guardshield")
                {
                    Messages.Message(
                        "MEXY_GuardshieldPlacement_Failed_AlreadyExists".Translate(),
                        MessageTypeDefOf.RejectInput
                    );
                    return;
                }
                if (thing.def.category == ThingCategory.Building && thing.def.fillPercent >= 1.0f)
                {
                    Messages.Message(
                        "MEXY_GuardshieldPlacement_Failed_Blocked".Translate(),
                        MessageTypeDefOf.RejectInput
                    );
                    return;
                }
            }

            // Play placement effects
            SoundDefOf.Psycast_Skip_Entry.PlayOneShot(new TargetInfo(DestinationCell, pawn.Map));

            // Create placement effect
            FleckMaker.Static(DestinationCell, pawn.Map, FleckDefOf.PsycastSkipFlashEntry);

            // Spawn the guardshield
            Thing guardshield = ThingMaker.MakeThing(Defof_MEXY.MEXY_Guardshield);
            if (guardshield != null)
            {
                
                GenSpawn.Spawn(guardshield, DestinationCell, pawn.Map);
                
                // Success message
                Messages.Message(
                    "MEXY_GuardshieldPlacement_Success".Translate(DestinationCell.Named("DESTINATION")),
                    new LookTargets(new TargetInfo(DestinationCell, pawn.Map)),
                    MessageTypeDefOf.PositiveEvent
                );

                // Send skip used signal for any mod compatibility
                CompAbilityEffect_Teleport.SendSkipUsedSignal(DestinationCell, pawn);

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
            else
            {
                Messages.Message(
                    "MEXY_GuardshieldPlacement_Failed_Generic".Translate(),
                    MessageTypeDefOf.RejectInput
                );
            }
        }
        catch (System.Exception)
        {
            Messages.Message(
                "MEXY_GuardshieldPlacement_Failed_Generic".Translate(),
                MessageTypeDefOf.RejectInput
            );
        }
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
}
