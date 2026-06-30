using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Damage absorber gizmo: select a friendly pawn to grant damage absorber hediff.
/// Charges are consumed by the job on success only.
/// </summary>
public class DamageAbsorberGizmoEntry : GizmoEntryBase
{
    public int chargeCost = 3;
    public float range = 30f; // <=0 means unlimited
    public float absorptionAmount = 1000f; // Amount of damage the hediff can absorb

    public override IEnumerable<Gizmo> BuildGizmos(MEXY_SharedChargeGizmoComp ctx)
    {
        var wearer = ctx.Wearer;
        var reload = ctx;
        if (wearer == null)
            yield break;

        var cmd = new Command_TargetWithRangePreview
        {
            defaultLabel = (labelKey ?? "MEXY_GrantDamageAbsorber").Translate(),
            defaultDesc = !string.IsNullOrEmpty(descKey) ? descKey.Translate(chargeCost, absorptionAmount.ToString("F0")) : null,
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
            rangeColor = Color.yellow,
            chargeCost = this.chargeCost,
            chargeContext = ctx,
            // Custom preview: highlight valid friendly pawns and show absorption shield effect
            customPreviewDraw = (target, center) =>
            {
                if (target.Thing is Pawn targetPawn)
                {
                    bool valid = IsValidTarget(center, targetPawn);
                    if (valid)
                    {
                        // Show valid target with green highlight and small shield ring
                        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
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

        // Don't target pawns that are downed or in mental break
        if (target.Downed || target.InMentalState)
            return false;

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

        // Enqueue damage absorber job
        wearer.pather?.StopDead();
        wearer.jobs?.StopAll();

        Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_GrantDamageAbsorberRemote, targetPawn);
        job.count = chargeCost; // pass cost through count so the driver can consume on success
        job.maxNumMeleeAttacks = jobTicks; // pass job duration through maxNumMeleeAttacks
        job.playerForced = true;
        wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);

        // Show message about what's happening
        Messages.Message(
            "MEXY_DamageAbsorber_Started".Translate(targetPawn.LabelShort, absorptionAmount.ToString("F0")),
            new LookTargets(new TargetInfo(targetPawn)),
            MessageTypeDefOf.TaskCompletion
        );
    }
}
