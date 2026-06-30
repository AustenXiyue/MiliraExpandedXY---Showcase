using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Remote restore vitality job: wait for 300 ticks, then restore food, rest, and grant mood bonus.
/// On success, consume shared charges from the wearer's amulet.
/// </summary>
public class RestoreVitalityRemote_JobDriver : JobDriver
{
    private Mote warmupMote;

    // TargetIndex.A: target pawn to restore vitality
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

        // Perform vitality restoration
        yield return Toils_General.Do(DoRestoreVitality);
    }

    private void DoRestoreVitality()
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

            // Get mood bonus and duration from job.countQueue
            int moodBonus = 50;
            int durationHours = 6;
            if (job.countQueue != null && job.countQueue.Count >= 2)
            {
                moodBonus = job.countQueue[0];
                durationHours = job.countQueue[1];
            }

            // Restore food need
            if (TargetPawn.needs?.food != null)
            {
                TargetPawn.needs.food.CurLevel = TargetPawn.needs.food.MaxLevel;
            }

            // Restore rest need
            if (TargetPawn.needs?.rest != null)
            {
                TargetPawn.needs.rest.CurLevel = TargetPawn.needs.rest.MaxLevel;
            }

            // Add mood bonus hediff
            var existingHediff = TargetPawn.health.hediffSet.GetFirstHediffOfDef(Defof_MEXY.MEXY_VitalityRestored);
            if (existingHediff == null)
            {
                var hediff = HediffMaker.MakeHediff(Defof_MEXY.MEXY_VitalityRestored, TargetPawn);
                TargetPawn.health.AddHediff(hediff);
            }
            else
            {
                // Reset the duration if already exists
                var comp = existingHediff.TryGetComp<HediffComp_Disappears>();
                if (comp != null)
                {
                    comp.ticksToDisappear = durationHours * 3600; // 3600 ticks per hour
                }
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
                "MEXY_EidolonSigil_VitalityRestored".Translate(
                    TargetPawn.NameShortColored, 
                    moodBonus, 
                    durationHours
                ),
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
