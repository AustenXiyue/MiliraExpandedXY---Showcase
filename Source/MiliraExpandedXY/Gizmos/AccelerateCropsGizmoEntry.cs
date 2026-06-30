using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Accelerate crops gizmo: select a location to accelerate crop growth in a radius around it.
/// Charges are consumed by the job on success only.
/// </summary>
public class AccelerateCropsGizmoEntry : GizmoEntryBase
{
    public int chargeCost = 5;
    public float range = 30f; // <=0 means unlimited
    public int accelerationRadius = 3; // Radius around target location to affect crops (configurable from XML)
    public int totalGrowthDays = 9; // Total days of growth to distribute among crops (configurable from XML)

    public override IEnumerable<Gizmo> BuildGizmos(MEXY_SharedChargeGizmoComp ctx)
    {
        var wearer = ctx.Wearer;
        var reload = ctx;
        if (wearer == null)
            yield break;

        var cmd = new Command_TargetWithRangePreview
        {
            defaultLabel = (labelKey ?? "MEXY_EidolonSigil_AccelerateCrops").Translate(),
            defaultDesc = !string.IsNullOrEmpty(descKey) ? descKey.Translate(chargeCost, accelerationRadius, totalGrowthDays) : null,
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
            rangeColor = new Color(0.2f, 0.8f, 0.2f), // Green for crops
            chargeCost = this.chargeCost,
            chargeContext = ctx,
            customPreviewDraw = (target, center) =>
            {
                if (target.IsValid && target.Cell.IsValid)
                {
                    bool valid = IsValidLocation(center, target.Cell);
                    var cropCells = GetCropsInRadius(target.Cell, center.Map, accelerationRadius);
                    
                    if (valid && cropCells.Count > 0)
                    {
                        // Draw green area showing acceleration radius
                        GenDraw.DrawRadiusRing(target.Cell, accelerationRadius, new Color(0.2f, 0.8f, 0.2f, 0.3f));
                        // Draw highlights on each crop position
                        foreach (var cropCell in cropCells)
                        {
                            GenDraw.DrawTargetHighlightWithLayer(cropCell, AltitudeLayer.MetaOverlays);
                        }
                    }
                    else if (valid && cropCells.Count == 0)
                    {
                        // Draw yellow area if no crops found
                        GenDraw.DrawRadiusRing(target.Cell, accelerationRadius, new Color(0.8f, 0.8f, 0.2f, 0.3f));
                        // No crop highlights to draw
                    }
                    else
                    {
                        // Draw red area for invalid location
                        GenDraw.DrawRadiusRing(target.Cell, accelerationRadius, new Color(0.8f, 0.2f, 0.2f, 0.3f));
                        // No crop highlights to draw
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

    private bool IsValidLocation(Pawn wearer, IntVec3 targetCell)
    {
        if (!targetCell.IsValid || !targetCell.InBounds(wearer.Map))
            return false;

        // Check range from wearer
        if (range > 0f && wearer.Position.DistanceTo(targetCell) > range)
            return false;

        return true;
    }
    private List<IntVec3> GetCropsInRadius(IntVec3 center, Map map, int radius)
    {
        var cropCells = new List<IntVec3>();
        
        if (map == null || !center.IsValid || !center.InBounds(map))
            return cropCells;

        var cells = GenRadial.RadialCellsAround(center, radius, true);
        
        foreach (var cell in cells)
        {
            if (!cell.InBounds(map))
                continue;

            var plant = cell.GetPlant(map);
            if (plant != null && plant.def.plant != null && plant.def.plant.Harvestable && 
                plant.LifeStage != PlantLifeStage.Mature && !plant.def.plant.IsTree)
            {
                cropCells.Add(cell);
            }
        }
        return cropCells;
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

        // Check if there are crops in the area
        var cropCount = GetCropsInRadius(target.Cell, wearer.Map, accelerationRadius).Count;
        if (cropCount == 0)
        {
            Messages.Message(
                "MEXY_EidolonSigil_NoCropsInArea".Translate(),
                MessageTypeDefOf.RejectInput
            );
            return;
        }

        clickSound?.PlayOneShotOnCamera();

        // Enqueue crop acceleration job
        wearer.pather?.StopDead();
        wearer.jobs?.StopAll();
        Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_AccelerateCropsRemote, target.Cell);
        job.count = chargeCost; // pass cost through count so the driver can consume on success
        job.maxNumMeleeAttacks = jobTicks; // pass job duration through maxNumMeleeAttacks
        job.playerForced = true;
        
        // Pass acceleration parameters through job.countQueue
        job.countQueue = new List<int> 
        { 
            accelerationRadius,
            totalGrowthDays
        };
        
        wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }
}
