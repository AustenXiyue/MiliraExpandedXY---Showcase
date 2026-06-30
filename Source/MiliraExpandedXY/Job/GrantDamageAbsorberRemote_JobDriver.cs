using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Remote damage absorber job: wait for 300 ticks, then grant damage absorber hediff to the target pawn.
/// On success, consume shared charges from the wearer's amulet.
/// </summary>
public class GrantDamageAbsorberRemote_JobDriver : JobDriver
{
    private Mote warmupMote;

    // TargetIndex.A: target pawn to grant damage absorber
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
                    Defof_MEXY.MEXY_Mote_ResurrectWarmupOracle, // Reuse existing warmup mote
                    Vector3.zero
                );
                warmupMote?.Maintain();
            }
        };
        // Progress bar shows on the caster (TargetIndex.B)
        wait.WithProgressBarToilDelay(TargetIndex.B, false, -0.5f);
        yield return wait;

        // Perform damage absorber grant
        yield return Toils_General.Do(DoGrantDamageAbsorber);
    }

    private void DoGrantDamageAbsorber()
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
            SoundDefOf.Psycast_Skip_Entry.PlayOneShot(
                new TargetInfo(TargetPawn.Position, pawn.Map)
            );

            // Create visual effect on target
            FleckMaker.Static(TargetPawn.Position, pawn.Map, FleckDefOf.PsycastSkipFlashEntry);

            // Grant the damage absorber hediff
            var existingHediff = TargetPawn.health.hediffSet.GetFirstHediffOfDef(
                Defof_MEXY.MEXY_DamageAbsorber
            );

            if (existingHediff == null)
            {
                // Create new hediff
                var hediff = HediffMaker.MakeHediff(Defof_MEXY.MEXY_DamageAbsorber, TargetPawn);
                if (hediff is Hediff_DamageAbsorber absorber)
                {
                    // Set absorption amount (250 damage by default)
                    absorber.maxAbsorption = 250;
                    absorber.remainingAbsorption = 250;
                    absorber.invincible = false;
                }
                TargetPawn.health.AddHediff(hediff);
            }
            else if (existingHediff is Hediff_DamageAbsorber existingAbsorber)
            {
                // Stack with existing hediff
                existingAbsorber.maxAbsorption += 250f;
                existingAbsorber.remainingAbsorption += 250f;
                HediffComp_Disappears timer = existingAbsorber.GetComp<HediffComp_Disappears>();
                if (timer != null)
                    timer.ticksToDisappear = timer.Props.disappearsAfterTicks.max;
            }

            // Success message
            Messages.Message(
                "MEXY_DamageAbsorber_Success".Translate(TargetPawn.LabelShort, "250"),
                new LookTargets(new TargetInfo(TargetPawn)),
                MessageTypeDefOf.PositiveEvent
            );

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
        catch (System.Exception)
        {
            Messages.Message(
                "MEXY_DamageAbsorber_Failed_Generic".Translate(),
                MessageTypeDefOf.RejectInput
            );
        }
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
}
