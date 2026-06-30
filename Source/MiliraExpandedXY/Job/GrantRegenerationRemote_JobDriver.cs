using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Remote regeneration job: wait for 300 ticks, then grant MEXY_RapidRegeneration hediff to the target pawn.
/// On success, consume shared charges from the wearer's amulet.
/// </summary>
public class GrantRegenerationRemote_JobDriver : JobDriver
{
    private Mote warmupMote;

    // TargetIndex.A: target pawn to grant regeneration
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
        // Progress bar shows on the caster (TargetIndex.B)
        wait.WithProgressBarToilDelay(TargetIndex.B, false, -0.5f);
        yield return wait;

        // Perform regeneration grant
        yield return Toils_General.Do(DoGrantRegeneration);
    }

    private void DoGrantRegeneration()
    {
        var actor = pawn;
        if (TargetPawn == null || TargetPawn.Destroyed || TargetPawn.Dead)
            return;

        // Cleanup warmup mote
        warmupMote?.Destroy();
        warmupMote = null;

        try
        {
            // Play effect sounds
            SoundDefOf.Psycast_Skip_Entry.PlayOneShot(new TargetInfo(TargetPawn.Position, pawn.Map));

            // Create visual effect on target
            FleckMaker.Static(TargetPawn.Position, pawn.Map, FleckDefOf.PsycastSkipFlashEntry);

            // Get regeneration amount from job.countQueue
            float regenerationAmount = 100f; // default
            if (job.countQueue != null && job.countQueue.Count > 0)
            {
                regenerationAmount = job.countQueue[0];
            }

            // Grant the rapid regeneration hediff
            var existingHediff = TargetPawn.health.hediffSet.GetFirstHediffOfDef(Defof_MEXY.MEXY_RapidRegeneration);
            
            if (existingHediff == null)
            {
                // Create new hediff
                var hediff = HediffMaker.MakeHediff(Defof_MEXY.MEXY_RapidRegeneration, TargetPawn);
                if (hediff is MiracleRegeneration_Hediff regeneration)
                {
                    // Set regeneration amount from XML configuration
                    regeneration.SetHpCapacity(regenerationAmount);
                    regeneration.SetHpRemaining(regenerationAmount);
                }
                TargetPawn.health.AddHediff(hediff);
            }
            else if (existingHediff is MiracleRegeneration_Hediff existingRegeneration)
            {
                // Add to existing hediff directly
                float currentCapacity = existingRegeneration.GetHpCapacity();
                float newCapacity = currentCapacity + regenerationAmount;
                
                existingRegeneration.SetHpCapacity(newCapacity);
                existingRegeneration.AddHpRemaining(regenerationAmount);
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
            Messages.Message(
                "MEXY_EidolonSigil_RegenerationGranted".Translate(TargetPawn.NameShortColored, regenerationAmount),
                TargetPawn,
                MessageTypeDefOf.PositiveEvent
            );
        }
        catch (System.Exception)
        {
        }
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
}
