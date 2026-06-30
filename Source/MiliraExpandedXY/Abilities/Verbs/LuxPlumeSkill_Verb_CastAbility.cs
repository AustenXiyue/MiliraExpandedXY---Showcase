using System.Linq;
using AncotLibrary;
using MiliraExpandedXY.Apparels;
using RimWorld;
using RimWorld.Utility;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Abilities;

public class LuxPlumeSkill_Verb_CastAbility : Verb_CastAbility
{
    public virtual bool requirePawnAbleToStand =>
        ability.def.GetModExtension<AbilityVerb_ModExtension>()?.RequirePawnAbleToStand ?? true;

    private PsyonicTuner_Main_ThingComp cachedTunerComp = null;
    public override float EffectiveRange
    {
        get
        {
            if (ignoreRange)
            {
                if (caster == null || caster.Map == null)
                {
                    return 999.1f;
                }
                return caster.Map.Size.x + 0.1f;
            }
            return verbProps.range + ((verbProps.range % 1 == 0) ? 0.1f : 0f);
        }
    }
    public virtual bool ignoreRange =>
        ability.def.GetModExtension<AbilityVerb_ModExtension>()?.ignoreRange ?? false;

    public LuxPlumeSkill_Ability LuxPlumeSkill => ability as LuxPlumeSkill_Ability;

    public override void OnGUI(LocalTargetInfo target)
    {
        bool flag = ability.EffectComps.Any((CompAbilityEffect e) => e.Props.psychic);
        Texture2D texture2D = UIIcon;
        if (target.IsValid && ValidateTarget(target, showMessages: false))
        {
            foreach (LocalTargetInfo affectedTarget in ability.GetAffectedTargets(target))
            {
                if (flag)
                {
                    DrawSensitivityStat(affectedTarget);
                }
            }
            if (ability.EffectComps.Any(e => !e.Valid(target)))
            {
                texture2D = TexCommand.CannotShoot;
            }
        }
        else
        {
            texture2D = TexCommand.CannotShoot;
        }
        GenUI.DrawMouseAttachment(texture2D);

        DrawAttachmentExtraLabel(target);
    }

    public override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true)
    {
        if (caster == null || !base.ValidateTarget(target, showMessages))
            return false;

        var pawn = CasterPawn;
        var def = LuxPlumeSkill.def;

        // 1. 精神敏感度校验
        if (pawn.psychicEntropy.PsychicSensitivity < float.Epsilon)
        {
            if (showMessages)
                Messages.Message(
                    "CommandPsycastZeroPsychicSensitivity".Translate(),
                    caster,
                    MessageTypeDefOf.RejectInput,
                    historical: false
                );
            return false;
        }

        // 2. 计算本次精神力和心灵熵的原生消耗
        var riftEdgeComp = ability
            .EffectComps.OfType<RiftEdgeLux_CompAbilityEffect>()
            .FirstOrDefault();
        float entropyGain = def.EntropyGain;
        float psyThis = LuxPlumeSkill.FinalPsyfocusCost(target);
        if (riftEdgeComp != null)
        {
            int targetCount = riftEdgeComp.TargetCountFor(target);
            entropyGain = targetCount * RiftEdgeLux_CompAbilityEffect.EntropyGainPerTarget;
            psyThis = targetCount * RiftEdgeLux_CompAbilityEffect.FocusCostPerTarget;
        }

        // 3. 调谐器组件 & 充能需求
        var tuner = PawnCompCacheUtil.GetEquipmentCacheComp(
            pawn,
            ref cachedTunerComp
        );
        var chargeInfo = PsychicTunerUtil.ComputeChargeNeeded(
            pawn,
            entropyGain,
            psyThis,
            ref cachedTunerComp
        );

        // 4. 心灵熵溢出校验（可由调谐器覆盖）
        if (entropyGain > float.Epsilon)
        {
            float queuedEntropy = PsycastUtility.TotalEntropyFromQueuedPsycasts(pawn);
            bool wouldOverflow = pawn.psychicEntropy.WouldOverflowEntropy(
                entropyGain + queuedEntropy
            );

            if (
                wouldOverflow
                && !PsychicTunerUtil.HasEnoughCharge(
                    pawn,
                    ref cachedTunerComp,
                    chargeInfo.ChargeNeededForEntropy
                )
            )
            {
                if (showMessages)
                    Messages.Message(
                        "CommandPsycastWouldExceedEntropy".Translate(def.label),
                        caster,
                        MessageTypeDefOf.RejectInput,
                        historical: false
                    );
                return false;
            }
        }

        // 5. 精神力不足校验（可由调谐器覆盖）
        if (psyThis > float.Epsilon)
        {
            float queuedPsy = PsycastUtility.TotalPsyfocusCostOfQueuedPsycasts(pawn);
            float currentPsy = pawn.psychicEntropy.CurrentPsyfocus;
            bool psyInsufficient = psyThis + queuedPsy > currentPsy + 0.0005f;

            if (
                psyInsufficient
                && !PsychicTunerUtil.HasEnoughCharge(
                    pawn,
                    ref cachedTunerComp,
                    chargeInfo.ChargeNeededForPsyfocus
                )
            )
            {
                if (showMessages)
                    Messages.Message(
                        "CommandPsycastNotEnoughPsyfocus".Translate(
                            (psyThis + queuedPsy).ToStringPercent("0.#"),
                            (currentPsy - queuedPsy).ToStringPercent("0.#"),
                            def.label.Named("PSYCASTNAME"),
                            caster.Named("CASTERNAME")
                        ),
                        caster,
                        MessageTypeDefOf.RejectInput,
                        historical: false
                    );
                return false;
            }
        }

        // 6. 调谐器总充能校验
        if (
            chargeInfo.TotalChargeNeeded > 0f
            && (tuner == null || tuner.Charge < chargeInfo.TotalChargeNeeded)
        )
        {
            if (showMessages)
                Messages.Message(
                    "CommandTunerNotEnoughCharge".Translate(),
                    caster,
                    MessageTypeDefOf.RejectInput,
                    historical: false
                );
            return false;
        }

        // 7. 射程、队列、Reload 等其它校验
        if (
            !CanHitTarget(target)
            || !FlyUtilities.ValidJumpTarget(caster.Map, target.Cell, requirePawnAbleToStand)
            || !ReloadableUtility.CanUseConsideringQueuedJobs(pawn, base.EquipmentSource)
        )
        {
            return false;
        }

        return true;
    }

    private void DrawSensitivityStat(LocalTargetInfo target)
    {
        if (target.Pawn != null && !target.Pawn.IsHiddenFromPlayer())
        {
            Pawn pawn = target.Pawn;
            float statValue = pawn.GetStatValue(StatDefOf.PsychicSensitivity);
            Vector3 drawPos = pawn.DrawPos;
            drawPos.z += 1f;
            GenMapUI.DrawText(
                new Vector2(drawPos.x, drawPos.z),
                (string)(StatDefOf.PsychicSensitivity.LabelCap + ": ") + statValue,
                (statValue > float.Epsilon) ? Color.white : Color.red
            );
        }
    }

    public override bool CanHitTarget(LocalTargetInfo targ)
    {
        if (verbProps.range <= 0f)
        {
            return true;
        }
        if (caster == null || !caster.Spawned)
        {
            return false;
        }

        if (targ == caster)
        {
            return true;
        }

        return CanHitTargetFrom(caster.Position, targ);
    }

    public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo targ)
    {
        if (targ.Thing != null && targ.Thing == caster && ability.def.targetRequired)
        {
            return false;
        }

        if (
            targ.Pawn != null
            && targ.Pawn.IsPsychologicallyInvisible()
            && caster.HostileTo(targ.Pawn)
        )
        {
            return false;
        }

        ShootLine resultingLine;
        return TryFindShootLineFromTo(root, targ, out resultingLine);
    }

    public override void DrawHighlight(LocalTargetInfo target)
    {
        AbilityDef def = ability.def;
        if (verbProps.range > 0f)
        {
            if (!ignoreRange)
                verbProps.DrawRadiusRing(caster.Position, this);
        }

        if (CanHitTarget(target) && IsApplicableTo(target))
        {
            if (def.HasAreaOfEffect)
            {
                if (target.IsValid)
                {
                    GenDraw.DrawTargetHighlightWithLayer(
                        target.CenterVector3,
                        AltitudeLayer.MetaOverlays
                    );
                    if (!ignoreRange)
                        GenDraw.DrawRadiusRing(target.Cell, def.EffectRadius, RadiusHighlightColor);
                }
            }
            else
            {
                GenDraw.DrawTargetHighlightWithLayer(
                    target.CenterVector3,
                    AltitudeLayer.MetaOverlays
                );
            }
        }

        if (target.IsValid)
        {
            ability.DrawEffectPreviews(target);
        }
    }
}
