using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MiliraExpandedXY.Apparels;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities;

public class LuxPlumeSkill_Ability : Ability
{
    private Mote moteCast;
    public ApparelAttachAbility_ThingComp attachSource;

    private static float MoteCastFadeTime = 0.4f;

    private static float MoteCastScale = 1f;

    private static Vector3 MoteCastOffset = new Vector3(0f, 0f, 0.48f);
    private PsyonicTuner_Main_ThingComp cachedTunerComp = null;
    private bool FreeCast => def.GetModExtension<AbilityVerb_ModExtension>()?.freeCast ?? false;

    public override AcceptanceReport CanCast
    {
        get
        {
            if (!base.CanCast)
                return false;
            if (FreeCast)
                return true;

            TunerChargeRequirement chargeInfo = PsychicTunerUtil.ComputeChargeNeeded(
                pawn,
                def.EntropyGain,
                def.PsyfocusCost,
                ref cachedTunerComp
            );

            if (
                !PsychicTunerUtil.HasEnoughCharge(
                    pawn,
                    ref cachedTunerComp,
                    chargeInfo.TotalChargeNeeded
                )
            )
                return false;

            return true;
        }
    }

    public LuxPlumeSkill_Ability(Pawn pawn)
        : base(pawn) { }

    public LuxPlumeSkill_Ability(Pawn pawn, AbilityDef def)
        : base(pawn, def) { }

    public override IEnumerable<Command> GetGizmos()
    {
        gizmo ??= new Command_LuxPlumeSkill(this, pawn);
        yield return gizmo;
    }

    public override bool Activate(LocalTargetInfo target, LocalTargetInfo dest)
    {
        if (FreeCast)
            return base.Activate(target, dest);

        var riftEdgeComp = EffectComps.OfType<RiftEdgeLux_CompAbilityEffect>().FirstOrDefault();
        float entropyGain = def.EntropyGain;
        float psyCost = FinalPsyfocusCost(target);
        if (riftEdgeComp != null)
        {
            int targetCount = riftEdgeComp.TargetCountFor(target);
            entropyGain = targetCount * RiftEdgeLux_CompAbilityEffect.EntropyGainPerTarget;
            psyCost = targetCount * RiftEdgeLux_CompAbilityEffect.FocusCostPerTarget;
        }
        // 3. 计算整次施法需额外消耗的调谐器充能
        var chargeInfo = PsychicTunerUtil.ComputeChargeNeeded(
            pawn,
            entropyGain,
            psyCost,
            ref cachedTunerComp
        );
        if (
            !PsychicTunerUtil.HasEnoughCharge(
                pawn,
                ref cachedTunerComp,
                chargeInfo.TotalChargeNeeded
            )
        )
            return false;

        if (entropyGain > float.Epsilon)
        {
            var entropyComp = pawn.psychicEntropy;
            if (entropyComp?.limitEntropyAmount == true)
            {
                float newEntropy = Mathf.Min(
                    entropyComp.EntropyValue + entropyGain,
                    entropyComp.MaxEntropy
                );
                PsychicTunerUtil.SetEntropyDirectly(pawn.psychicEntropy, newEntropy);
            }
            else
            {
                pawn.psychicEntropy.OffsetEntropyDirectly(entropyGain);
            }
        }

        // 2. 精神力
        if (psyCost > float.Epsilon)
            pawn.psychicEntropy.OffsetPsyfocusDirectly(-psyCost);

        if (
            !PsychicTunerUtil.TryConsumeCharge(
                pawn,
                ref cachedTunerComp,
                chargeInfo.TotalChargeNeeded
            )
        )
        {
            // 虽然前面已经校验了，但保险起见
            return false;
        }

        // —— 原有特效和音效 —— //

        if (def.showPsycastEffects)
        {
            if (base.EffectComps.Any((CompAbilityEffect c) => c.Props.psychic))
            {
                if (def.HasAreaOfEffect)
                {
                    FleckMaker.Static(
                        target.Cell,
                        pawn.Map,
                        FleckDefOf.PsycastAreaEffect,
                        def.EffectRadius
                    );
                    SoundDefOf.PsycastPsychicPulse.PlayOneShot(
                        new TargetInfo(target.Cell, pawn.Map)
                    );
                }
                else
                {
                    SoundDefOf.PsycastPsychicEffect.PlayOneShot(
                        new TargetInfo(target.Cell, pawn.Map)
                    );
                }
            }
            else if (def.HasAreaOfEffect && def.canUseAoeToGetTargets)
            {
                SoundDefOf.Psycast_Skip_Pulse.PlayOneShot(new TargetInfo(target.Cell, pawn.Map));
            }
        }
        attachSource?.NotifyUsedOnce();
        return base.Activate(target, dest);
    }

    public override bool Activate(GlobalTargetInfo target)
    {
        if (FreeCast)
            return base.Activate(target);

        float entropyGain = def.EntropyGain;
        float psyCost = def.PsyfocusCost;
        var chargeInfo = PsychicTunerUtil.ComputeChargeNeeded(
            pawn,
            entropyGain,
            psyCost,
            ref cachedTunerComp
        );
        if (
            !PsychicTunerUtil.HasEnoughCharge(
                pawn,
                ref cachedTunerComp,
                chargeInfo.TotalChargeNeeded
            )
        )
            return false;

        if (entropyGain > float.Epsilon)
        {
            var entropyComp = pawn.psychicEntropy;
            float newEntropy = Mathf.Min(
                entropyComp.EntropyValue + entropyGain,
                entropyComp.MaxEntropy
            );
            PsychicTunerUtil.SetEntropyDirectly(pawn.psychicEntropy, newEntropy);
        }

        if (psyCost > float.Epsilon)
            pawn.psychicEntropy.OffsetPsyfocusDirectly(-psyCost);

        if (
            !PsychicTunerUtil.TryConsumeCharge(
                pawn,
                ref cachedTunerComp,
                chargeInfo.TotalChargeNeeded
            )
        )
        {
            return false;
        }

        return base.Activate(target);
    }

    protected override void ApplyEffects(
        IEnumerable<CompAbilityEffect> effects,
        LocalTargetInfo target,
        LocalTargetInfo dest
    )
    {
        foreach (CompAbilityEffect effect in effects)
        {
            effect.Apply(target, dest);
        }
        return;
    }

    public override void AbilityTick()
    {
        base.AbilityTick();
        if (pawn.Spawned && base.Casting)
        {
            if (moteCast == null || moteCast.Destroyed)
            {
                moteCast = MoteMaker.MakeAttachedOverlay(
                    pawn,
                    ThingDefOf.Mote_CastPsycast,
                    MoteCastOffset,
                    MoteCastScale,
                    base.verb.verbProps.warmupTime - MoteCastFadeTime
                );
            }
            else
            {
                moteCast.Maintain();
            }
        }
    }

    public override void QueueCastingJob(LocalTargetInfo target, LocalTargetInfo destination)
    {
        pawn.stances.CancelBusyStanceHard();

        pawn.jobs.StopAll(ifLayingKeepLaying: false, canReturnToPool: true);

        var job = GetJob(target, LocalTargetInfo.Invalid);

        job.playerForced = true;
        pawn.jobs.StartJob(job, JobCondition.InterruptForced);
    }

}
