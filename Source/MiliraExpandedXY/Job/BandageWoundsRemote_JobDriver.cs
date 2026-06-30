using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Remote bandage wounds job: wait for 300 ticks, then tend all wounds on the target pawn with random quality.
/// On success, consume shared charges from the wearer's amulet.
/// </summary>
public class BandageWoundsRemote_JobDriver : JobDriver
{
    private Mote warmupMote;

    // TargetIndex.A: target pawn to bandage wounds
    private Pawn TargetPawn => (Pawn)job.GetTarget(TargetIndex.A).Thing;

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => TargetPawn == null || TargetPawn.Destroyed || TargetPawn.Dead);

        // The pawn stays where they are; warmup wait
        // Attach progress bar to the caster
        job.SetTarget(TargetIndex.B, pawn);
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
            {
                pawn.rotationTracker.FaceTarget(TargetPawn);
                // Spawn and maintain warmup mote on the caster
                warmupMote ??= MoteMaker.MakeAttachedOverlay(
                    pawn,
                    Defof_MEXY.MEXY_Mote_ResurrectWarmupOracle,
                    Vector3.zero
                );
                warmupMote?.Maintain();
            }
        };
        // Progress bar shows on the caster (TargetIndex.B) and play sustainer sound during the wait
        wait.WithProgressBarToilDelay(TargetIndex.B, false, -0.5f).PlaySustainerOrSound(SoundDefOf.Interact_Tend);
        yield return wait;

        // Perform wound bandaging
        yield return Toils_General.Do(DoBandageWounds);
    }

    private void DoBandageWounds()
    {
        var actor = pawn;
        if (TargetPawn == null || TargetPawn.Destroyed || TargetPawn.Dead)
            return;

        // Cleanup warmup mote
        warmupMote?.Destroy();
        warmupMote = null;

        try
        {
            // Create visual effect on target
            FleckMaker.Static(TargetPawn.Position, pawn.Map, FleckDefOf.PsycastSkipFlashEntry);

            // Get tend quality range from job.countQueue
            float minQuality = 1.0f;
            float maxQuality = 4.0f;
            if (job.countQueue != null && job.countQueue.Count >= 2)
            {
                minQuality = job.countQueue[0] / 1000f; // Divide by 1000 to restore decimal precision
                maxQuality = job.countQueue[1] / 1000f;
            }

            // Find and tend all tendable injuries
            var hediffsToTend = new List<Hediff_Injury>();
            if (TargetPawn?.health?.hediffSet?.hediffs != null)
            {
                foreach (var hediff in TargetPawn.health.hediffSet.hediffs)
                {
                    if (hediff is Hediff_Injury injury && injury.CanHealNaturally() && injury.TendableNow())
                    {
                        hediffsToTend.Add(injury);
                    }
                }
            }

            int woundsTended = 0;
            foreach (var injury in hediffsToTend)
            {
                // Generate random tend quality within the specified range
                float tendQuality = Rand.Range(minQuality, maxQuality);
                
                // Apply the tending
                injury.Tended(tendQuality, tendQuality);
                woundsTended++;
            }

            // Success - consume charges from the wearer's apparel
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

            // Show success message
            if (woundsTended > 0)
            {
                Messages.Message(
                    "MEXY_EidolonSigil_WoundsBandaged".Translate(
                        TargetPawn.NameShortColored, 
                        woundsTended, 
                        minQuality.ToString("F1"), 
                        maxQuality.ToString("F1")
                    ),
                    TargetPawn,
                    MessageTypeDefOf.PositiveEvent
                );
            }
            else
            {
                Messages.Message(
                    "MEXY_EidolonSigil_NoWoundsToTend".Translate(TargetPawn.NameShortColored),
                    TargetPawn,
                    MessageTypeDefOf.NeutralEvent
                );
            }
        }
        catch (System.Exception)
        {
        }
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
}
