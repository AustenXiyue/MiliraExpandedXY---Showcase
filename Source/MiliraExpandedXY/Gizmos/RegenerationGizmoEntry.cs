using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Regeneration gizmo: select a friendly pawn to grant MEXY_RapidRegeneration hediff.
/// Charges are consumed by the job on success only.
/// </summary>
public class RegenerationGizmoEntry : GizmoEntryBase
{
    public int chargeCost = 4;
    public float range = 30f; // <=0 means unlimited
    public float regenerationAmount = 500f; // Amount of HP regeneration to grant (configurable from XML)

    public override IEnumerable<Gizmo> BuildGizmos(MEXY_SharedChargeGizmoComp ctx)
    {
        var wearer = ctx.Wearer;
        var reload = ctx;
        if (wearer == null)
            yield break;

        var cmd = new Command_TargetWithRangePreview
        {
            defaultLabel = (labelKey ?? "MEXY_EidolonSigil_Regeneration").Translate(),
            defaultDesc = !string.IsNullOrEmpty(descKey) ? descKey.Translate(chargeCost, regenerationAmount.ToString("F0")) : null,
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
            rangeColor = Color.green,
            chargeCost = this.chargeCost,
            chargeContext = ctx,
            customPreviewDraw = (target, center) =>
            {
                if (target.Thing is Pawn targetPawn)
                {
                    bool valid = IsValidTarget(center, targetPawn);
                    if (valid)
                    {
                        // Draw green circle for valid target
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

        // Allow targeting injured pawns or healthy pawns (for preemptive healing)
        return true;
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

        // Enqueue regeneration job
        wearer.pather?.StopDead();
        wearer.jobs?.StopAll();
        Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_GrantRegenerationRemote, target.Thing);
        job.count = chargeCost; // pass cost through count so the driver can consume on success
        job.maxNumMeleeAttacks = jobTicks; // pass job duration through maxNumMeleeAttacks
        job.playerForced = true;
        
        // Pass regeneration amount through job.countQueue
        job.countQueue = new List<int> { Mathf.RoundToInt(regenerationAmount) };
        
        wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }
}
