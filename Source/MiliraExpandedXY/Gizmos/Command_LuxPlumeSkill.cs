using System.Collections.Generic;
using System.Text;
using MiliraExpandedXY.Abilities;
using MiliraExpandedXY.Apparels;
using RimWorld;
using Verse;

namespace MiliraExpandedXY
{
    public class Command_LuxPlumeSkill : Command_Ability
    {
        private PsyonicTuner_Main_ThingComp cachedTunerComp;

        public Command_LuxPlumeSkill(LuxPlumeSkill_Ability ability, Pawn pawn)
            : base(ability, pawn)
        {
            shrinkable = false;
        }

        public override string TopRightLabel
        {
            get
            {
                var def = ability.def;
                var pawn = ability.pawn;

                // 1. 原生消耗信息
                var lines = new List<string>();
                if (def.EntropyGain > float.Epsilon)
                    lines.Add($"{"NeuralHeatLetter".Translate()}: {def.EntropyGain:0.##}");
                if (def.PsyfocusCost > float.Epsilon)
                    lines.Add($"{"PsyfocusLetter".Translate()}: {GetPsyfocusLabel(def)}");

                // 2. 计算 Tuner 充能需求
                var chargeInfo = PsychicTunerUtil.ComputeChargeNeeded(
                    pawn,
                    def.EntropyGain,
                    def.PsyfocusCost,
                    ref cachedTunerComp
                );
                if (chargeInfo.TotalChargeNeeded > 0f)
                    lines.Add(
                        $"{"TunerChargeLetter".Translate()}: {chargeInfo.TotalChargeNeeded:0.#}"
                    );

                return string.Join("\n", lines);
            }
        }

        protected override void DisabledCheck()
        {
            disabled = false;
            var def = ability.def;
            var pawn = ability.pawn;

            // 1. 先算一次 chargeInfo
            var chargeInfo = PsychicTunerUtil.ComputeChargeNeeded(
                pawn,
                def.EntropyGain,
                def.PsyfocusCost,
                ref cachedTunerComp
            );
            var tuner = cachedTunerComp; // 已由 ComputeChargeNeeded 缓存

            // 2. Psylink 等级：不可由 Tuner 替代
            if (def.EntropyGain > float.Epsilon && pawn.GetPsylinkLevel() < def.level)
            {
                DisableWithReason("CommandPsycastHigherLevelPsylinkRequired".Translate(def.level));
                return;
            }

            // 3. 心灵熵检查：无溢出 or 可被 Tuner 覆盖
            if (def.EntropyGain > float.Epsilon)
            {
                float queuedEntropy = PsycastUtility.TotalEntropyFromQueuedPsycasts(pawn);
                bool overflow = pawn.psychicEntropy.WouldOverflowEntropy(
                    def.EntropyGain + queuedEntropy
                );

                if (
                    overflow
                    && !PsychicTunerUtil.HasEnoughCharge(
                        pawn,
                        ref cachedTunerComp,
                        chargeInfo.ChargeNeededForEntropy
                    )
                )
                {
                    DisableWithReason("CommandPsycastWouldExceedEntropy".Translate(def.label));
                    return;
                }
            }

            // 4. 精神力检查：无不足 or 可被 Tuner 覆盖
            if (def.PsyfocusCost > float.Epsilon)
            {
                float queuedPsy = PsycastUtility.TotalPsyfocusCostOfQueuedPsycasts(pawn);
                float currentPsy = pawn.psychicEntropy.CurrentPsyfocus;
                bool insufficient = (def.PsyfocusCost + queuedPsy) > (currentPsy + 0.0005f);

                if (
                    insufficient
                    && !PsychicTunerUtil.HasEnoughCharge(
                        pawn,
                        ref cachedTunerComp,
                        chargeInfo.ChargeNeededForPsyfocus
                    )
                )
                {
                    DisableWithReason(
                        "CommandPsycastNotEnoughPsyfocus".Translate(
                            (def.PsyfocusCost + queuedPsy).ToStringPercent("0.#"),
                            (currentPsy - queuedPsy).ToStringPercent("0.#"),
                            def.label.Named("PSYCASTNAME"),
                            pawn.Named("CASTERNAME")
                        )
                    );
                    return;
                }
            }

            // 5. 最后统一检查 Tuner 总能量
            if (
                chargeInfo.TotalChargeNeeded > 0f
                && (tuner == null || tuner.Charge < chargeInfo.TotalChargeNeeded)
            )
            {
                DisableWithReason("CommandTunerNotEnoughCharge".Translate());
                return;
            }

            // 6. 其余由基类处理
            base.DisabledCheck();
        }

        private string GetPsyfocusLabel(AbilityDef def)
        {
            if (!def.AnyCompOverridesPsyfocusCost)
                return def.PsyfocusCostPercent;
            if (!(def.PsyfocusCostRange.Span > float.Epsilon))
                return def.PsyfocusCostPercentMax;
            return $"{def.PsyfocusCostRange.min * 100f:0.#}-{def.PsyfocusCostPercentMax}";
        }
    }
}
