using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY;

/// <summary>
/// Remote resurrection job: wait for 300 ticks, then attempt resurrection on the targeted corpse.
/// On success, consume shared charges from the wearer's amulet.
/// </summary>
public class ResurrectMiracleRemote_JobDriver : JobDriver
{
    private Mote warmupMote;
    private Mote warmupMote1;

    // TargetIndex.A: corpse
    private Corpse Corpse => (Corpse)job.GetTarget(TargetIndex.A).Thing;

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => Corpse == null || Corpse.Destroyed);

        // The pawn stays where they are; warmup wait
        // Attach progress bar to the user instead of the corpse
        job.SetTarget(TargetIndex.B, pawn);
        int waitTicks = job.maxNumMeleeAttacks > 0 ? job.maxNumMeleeAttacks : 300; // Use configurable duration or default
        Toil wait = Toils_General.Wait(waitTicks);
        // Ensure the user faces the corpse while channeling
        wait.handlingFacing = true;
        wait.initAction = delegate
        {
            if (Corpse != null && !Corpse.Destroyed)
            {
                pawn.rotationTracker.FaceCell(Corpse.Position);
            }
        };
        wait.tickAction = delegate
        {
            if (Corpse != null && !Corpse.Destroyed)
            {
                pawn.rotationTracker.FaceCell(Corpse.Position);
                // Spawn and maintain warmup motes on the corpse
                warmupMote ??= MoteMaker.MakeAttachedOverlay(
                    Corpse,
                    Defof_MEXY.MEXY_Mote_ResurrectWarmupOracle,
                    Vector3.zero
                );
                warmupMote1 ??= MoteMaker.MakeAttachedOverlay(
                    Corpse,
                    Defof_MEXY.Mote_MEXY_ResurrectSilhouetteOracle,
                    Vector3.zero
                );
                warmupMote?.Maintain();
                warmupMote1?.Maintain();
            }
        };
        // Progress bar now shows on the user (TargetIndex.B)
        wait.WithProgressBarToilDelay(TargetIndex.B, false, -0.5f);
        yield return wait;

        // Perform resurrect
        yield return Toils_General.Do(DoResurrect);
    }

    private void DoResurrect()
    {
        var actor = pawn;
        if (Corpse == null || Corpse.Destroyed)
            return;

        // Safety check: validate resurrection target
        if (!IsValidResurrectionTarget(Corpse))
        {
            Messages.Message(
                "MEXY_Resurrection_InvalidTarget".Translate(),
                MessageTypeDefOf.RejectInput
            );
            return;
        }

        // Cleanup warmup motes
        warmupMote?.Destroy();
        warmupMote = null;
        warmupMote1?.Destroy();
        warmupMote1 = null;

        bool ok = ResurrectionHelper.TryDoResurrection(Corpse);
        if (ok)
        {
            // Try consume shared charges from the same apparel that provides the gizmo
            // We expect the actor to be the wearer; scan worn apparel for our reloadable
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
    }

    private bool IsValidResurrectionTarget(Corpse corpse)
    {
        if (corpse?.InnerPawn?.RaceProps == null)
            return false;
        
        // Must be flesh creature (not mechanical)
        if (corpse.InnerPawn.RaceProps.FleshType != FleshTypeDefOf.Normal &&
            corpse.InnerPawn.RaceProps.FleshType != FleshTypeDefOf.Insectoid)
            return false;
        
        // Must not be hostile (enemy faction)
        if (corpse.InnerPawn.Faction != null && corpse.InnerPawn.Faction.HostileTo(Faction.OfPlayer))
            return false;
        
        return true;
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
}
