using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Remote Resurrection gizmo: select a corpse at range, enqueue a remote resurrection job on the wearer.
/// Charges are consumed by the job on success only.
/// </summary>
public class ResurrectGizmoEntry : GizmoEntryBase
{
    public int chargeCost = 5;
    public float range = 999f; // <=0 means unlimited

    public override IEnumerable<Gizmo> BuildGizmos(MEXY_SharedChargeGizmoComp ctx)
    {
        var wearer = ctx.Wearer;
        var reload = ctx; // 现在ctx本身就是reloadable组件
        if (wearer == null)
            yield break;

        var cmd = new Command_TargetWithRangePreview
        {
            defaultLabel = (labelKey ?? "MEXY_OracleAmulet_Resurrect").Translate(),
            defaultDesc = !string.IsNullOrEmpty(descKey) ? descKey.Translate(chargeCost) : null,
            icon = ResolveIcon(),
            targetingParams = new TargetingParameters
            {
                canTargetPawns = false,
                canTargetCorpses = true,
                canTargetBuildings = false,
                canTargetLocations = false,
                mapObjectTargetsMustBeAutoAttackable = false,
                validator = t => t.Thing is Corpse c && InRange(wearer, c) && IsValidResurrectionTarget(c),
            },
            action = t => OnTarget(ctx, t),
            displayRange = range > 0f && range < 999f ? range : -1f,
            rangeCenter = wearer,
            rangeColor = Color.magenta,
            chargeCost = this.chargeCost,
            chargeContext = ctx,
            // Custom preview: highlight corpses and show resurrection effect
            customPreviewDraw = (target, center) =>
            {
                if (target.Thing is Corpse corpse)
                {
                    bool inRange = InRange(center, corpse);
                    bool validTarget = IsValidResurrectionTarget(corpse);
                    if (inRange && validTarget)
                    {
                        // Valid corpse - show gold highlight and resurrection glow
                        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
                    }
                }
            }
        };
        cmd.Order = order;

        if (!HasEnough(reload))
            cmd.Disable("MEXY_SharedCharge_NotEnough".Translate());

        yield return cmd;
    }

    private bool HasEnough(MEXY_SharedChargeGizmoComp reload) =>
        reload != null && reload.GetRemainingCharges() >= chargeCost;

    private bool InRange(Pawn wearer, Corpse corpse)
    {
        if (range <= 0f || wearer == null || corpse == null)
            return true;
        if (corpse.Map != wearer.Map)
            return false;
        return wearer.Position.DistanceTo(corpse.Position) <= range;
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

    private void OnTarget(MEXY_SharedChargeGizmoComp ctx, LocalTargetInfo target)
    {
        var wearer = ctx.Wearer;
        if (wearer == null || wearer.Downed)
            return;
        if (target.Thing is not Corpse corpse || corpse.Destroyed)
            return;
        if (!IsValidResurrectionTarget(corpse))
        {
            Messages.Message(
                "MEXY_Resurrection_InvalidTarget".Translate(),
                MessageTypeDefOf.RejectInput
            );
            return;
        }
        if (!HasEnough(ctx))
        {
            Messages.Message(
                "MEXY_SharedCharge_NotEnough".Translate(),
                MessageTypeDefOf.RejectInput
            );
            return;
        }

        clickSound?.PlayOneShotOnCamera();

        // Enqueue remote job: wearer goes into wait(jobTicks) at current spot and then attempts remote resurrection.
        wearer.pather?.StopDead();
        wearer.jobs?.StopAll();
        Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_OracleResurrectRemote, target.Thing);
        job.count = chargeCost; // pass cost through count so the driver can consume on success
        job.maxNumMeleeAttacks = jobTicks; // pass job duration through maxNumMeleeAttacks
        job.playerForced = true;
        wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }
}
