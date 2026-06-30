using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Remote crop acceleration job: wait for 300 ticks, then accelerate crop growth in radius around target location.
/// On success, consume shared charges from the wearer's amulet.
/// </summary>
public class AccelerateCropsRemote_JobDriver : JobDriver
{
    private Mote warmupMote;

    // TargetIndex.A: target location (center of acceleration area)
    private IntVec3 TargetLocation => job.GetTarget(TargetIndex.A).Cell;

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOn(() => !TargetLocation.IsValid || !TargetLocation.InBounds(pawn.Map));

        // The pawn stays where they are; warmup wait
        // Attach progress bar to the caster
        job.SetTarget(TargetIndex.B, pawn);
        int waitTicks = job.maxNumMeleeAttacks > 0 ? job.maxNumMeleeAttacks : 300; // Use configurable duration or default
        Toil wait = Toils_General.Wait(waitTicks);
        wait.handlingFacing = true;
        wait.initAction = delegate
        {
            if (TargetLocation.IsValid)
            {
                pawn.rotationTracker.FaceCell(TargetLocation);
            }
        };
        wait.tickAction = delegate
        {
            if (TargetLocation.IsValid)
            {
                pawn.rotationTracker.FaceCell(TargetLocation);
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

        // Perform crop acceleration
        yield return Toils_General.Do(DoAccelerateCrops);
    }

    private void DoAccelerateCrops()
    {
        var actor = pawn;
        if (!TargetLocation.IsValid || !TargetLocation.InBounds(pawn.Map))
            return;

        // Cleanup warmup mote
        warmupMote?.Destroy();
        warmupMote = null;

        try
        {
            // Get acceleration parameters from job.countQueue
            int radius = 3;
            int totalGrowthDays = 9;
            if (job.countQueue != null && job.countQueue.Count >= 2)
            {
                radius = job.countQueue[0];
                totalGrowthDays = job.countQueue[1];
            }

            // Play effect sounds
            SoundDefOf.Psycast_Skip_Entry.PlayOneShot(new TargetInfo(TargetLocation, pawn.Map));

            // Create visual effect at target location
            FleckMaker.Static(TargetLocation, pawn.Map, FleckDefOf.PsycastSkipFlashEntry);

            // Find all crops in the radius
            var cropsToAccelerate = new List<Plant>();
            var cells = GenRadial.RadialCellsAround(TargetLocation, radius, true);
            
            foreach (var cell in cells)
            {
                if (!cell.InBounds(pawn.Map))
                    continue;

                var plant = cell.GetPlant(pawn.Map);
                if (plant != null && plant.def.plant != null && plant.def.plant.Harvestable && 
                    plant.LifeStage != PlantLifeStage.Mature && !plant.def.plant.IsTree)
                {
                    cropsToAccelerate.Add(plant);
                }
            }

            if (cropsToAccelerate.Count == 0)
            {
                Messages.Message(
                    "MEXY_EidolonSigil_NoCropsInArea".Translate(),
                    MessageTypeDefOf.NeutralEvent
                );
                return;
            }

            // Calculate growth to distribute per crop
            // Total growth ticks = totalGrowthDays * 60000 (60000 ticks per day)
            float totalGrowthTicks = totalGrowthDays * 60000f;
            float growthPerCrop = totalGrowthTicks / cropsToAccelerate.Count;

            int cropsAccelerated = 0;
            foreach (var crop in cropsToAccelerate)
            {
                if (crop.Destroyed)
                    continue;

                // Add growth progress
                crop.Growth = Mathf.Min(1f, crop.Growth + (growthPerCrop / crop.def.plant.growDays / 60000f));
                
                // Create visual effect on each crop
                FleckMaker.ThrowDustPuffThick(crop.Position.ToVector3Shifted(), pawn.Map, 1f, new Color(0.2f, 0.8f, 0.2f));
                
                cropsAccelerated++;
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
                "MEXY_EidolonSigil_CropsAccelerated".Translate(
                    cropsAccelerated, 
                    totalGrowthDays,
                    (totalGrowthDays / (float)cropsAccelerated).ToString("F1")
                ),
                new TargetInfo(TargetLocation, pawn.Map),
                MessageTypeDefOf.PositiveEvent
            );
        }
        catch (System.Exception)
        {
        }
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
}
