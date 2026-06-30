using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Bandage wounds gizmo: select a friendly pawn to tend all their wounds with random quality between min and max.
/// Charges are consumed by the job on success only.
/// </summary>
public class BandageWoundsGizmoEntry : GizmoEntryBase
{
    public int chargeCost = 2;
    public float range = 30f; // <=0 means unlimited
    public float minTendQuality = 1.0f; // Minimum tend quality (configurable from XML)
    public float maxTendQuality = 4.0f; // Maximum tend quality (configurable from XML)

    public override IEnumerable<Gizmo> BuildGizmos(MEXY_SharedChargeGizmoComp ctx)
    {
        var wearer = ctx.Wearer;
        var reload = ctx;
        if (wearer == null)
            yield break;

        var cmd = new Command_TargetWithRangePreview
        {
            defaultLabel = (labelKey ?? "MEXY_EidolonSigil_BandageWounds").Translate(),
            defaultDesc = !string.IsNullOrEmpty(descKey) ? descKey.Translate(chargeCost, minTendQuality.ToString("F1"), maxTendQuality.ToString("F1")) : null,
            icon = ResolveIcon(),
            targetingParams = new TargetingParameters
            {
                canTargetPawns = true,
                canTargetCorpses = false,
                canTargetBuildings = false,
                canTargetLocations = false,
                mapObjectTargetsMustBeAutoAttackable = false,
                validator = t => t.Thing is Pawn p && IsValidTarget(wearer, p),
            },
            action = t => OnTarget(ctx, t),
            Order = order,
            displayRange = range > 0f && range < 999f ? range : -1f,
            rangeCenter = wearer,
            rangeColor = new Color(0.8f, 0.8f, 1.0f), // Light blue for medical
            chargeCost = this.chargeCost,
            chargeContext = ctx,
            customPreviewDraw = (target, center) =>
            {
                if (target.Thing is Pawn targetPawn)
                {
                    bool valid = IsValidTarget(center, targetPawn);
                    if (valid)
                    {
                        // Draw blue circle for valid target
                        GenDraw.DrawTargetHighlight(targetPawn);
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

    private bool IsValidTarget(Pawn wearer, Pawn target)
    {
        if (target == null || target.Dead || target.Destroyed)
            return false;
        if (target.Map != wearer.Map)
            return false;

        // Only allow friendly pawns (same faction or allied)
        if (target.Faction != wearer.Faction && !target.Faction?.AllyOrNeutralTo(wearer.Faction) == true)
            return false;

        // Check range
        if (range > 0f && wearer.Position.DistanceTo(target.Position) > range)
            return false;

        // Don't target pawns that are in mental break
        if (target.InMentalState)
            return false;

        // Only target pawns that have injuries that can be tended
        if (!HasTendableInjuries(target))
            return false;

        return true;
    }

    private bool HasTendableInjuries(Pawn pawn)
    {
        if (pawn?.health?.hediffSet?.hediffs == null)
            return false;

        foreach (var hediff in pawn.health.hediffSet.hediffs)
        {
            if (hediff is Hediff_Injury injury && injury.CanHealNaturally() && injury.TendableNow())
                return true;
        }
        return false;
    }

    private void OnTarget(MEXY_SharedChargeGizmoComp ctx, LocalTargetInfo target)
    {
        var wearer = ctx.Wearer;
        if (wearer == null || wearer.Downed)
            return;
        if (target.Thing is not Pawn targetPawn || !IsValidTarget(wearer, targetPawn))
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

        // Enqueue bandage wounds job
        wearer.pather?.StopDead();
        wearer.jobs?.StopAll();
        Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_BandageWoundsRemote, target.Thing);
        job.count = chargeCost; // pass cost through count so the driver can consume on success
        job.maxNumMeleeAttacks = jobTicks; // pass job duration through maxNumMeleeAttacks
        job.playerForced = true;
        
        // Pass tend quality range through job.countQueue
        job.countQueue = new List<int> 
        { 
            Mathf.RoundToInt(minTendQuality * 1000), // Multiply by 1000 to preserve decimal precision
            Mathf.RoundToInt(maxTendQuality * 1000)
        };
        
        wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }
}
