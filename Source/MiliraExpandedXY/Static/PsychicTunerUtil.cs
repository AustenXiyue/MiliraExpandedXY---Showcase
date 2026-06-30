using System.Reflection;
using MiliraExpandedXY.Apparels;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

internal struct TunerChargeRequirement
{
    internal float EntropyExcess;
    internal float PsyfocusExcess;
    internal float ChargeNeededForEntropy;
    internal float ChargeNeededForPsyfocus;
    internal readonly float TotalChargeNeeded => ChargeNeededForEntropy + ChargeNeededForPsyfocus;

    internal TunerChargeRequirement(
        float entropyExcess,
        float psyfocusExcess,
        float chargeNeededForEntropy,
        float chargeNeededForPsyfocus
    )
    {
        EntropyExcess = entropyExcess;
        PsyfocusExcess = psyfocusExcess;
        ChargeNeededForEntropy = chargeNeededForEntropy;
        ChargeNeededForPsyfocus = chargeNeededForPsyfocus;
    }
}

// 静态工具类
internal static class PsychicTunerUtil
{
    /// <summary>
    /// 计算在给定的精神消耗（psyCost）和心灵熵增量（entropyGain），
    /// 使用指定转换比率后，需要从 Tuner 中额外借用的充能总量。
    /// </summary>
    internal static TunerChargeRequirement ComputeChargeNeeded(
        Pawn pawn,
        float entropyGain,
        float psyCost,
        ref PsyonicTuner_Main_ThingComp cache
    )
    {
        PsyonicTuner_Main_ThingComp comp = PawnCompCacheUtil.GetEquipmentCacheComp(pawn, ref cache);
        // 心灵熵部分
        float entropyOverflowCharge = 0f;
        float overflowEntropy = 0f;
        if (entropyGain > float.Epsilon)
        {
            float maxEntropy = pawn.psychicEntropy.MaxEntropy;
            float currentEntropy = pawn.psychicEntropy.EntropyValue;
            if (pawn.psychicEntropy.limitEntropyAmount)
                overflowEntropy = currentEntropy + entropyGain - maxEntropy;
            if (overflowEntropy > 0f)
                entropyOverflowCharge = overflowEntropy / (comp?.Props?.ratioEntropy ?? 8f);
        }

        // 精神力部分
        float psyOverflowCharge = 0f;
        float overflowPsy = 0f;
        if (psyCost > float.Epsilon)
        {
            float currentPsy = pawn.psychicEntropy.CurrentPsyfocus;
            overflowPsy = psyCost - currentPsy;
            if (overflowPsy > 0f)
                psyOverflowCharge = overflowPsy / (comp?.Props?.ratioPsyfocus ?? 1f) * 100f;
        }

        // 返回结果
        return new TunerChargeRequirement(
            entropyExcess: overflowEntropy,
            psyfocusExcess: overflowPsy,
            chargeNeededForEntropy: entropyOverflowCharge,
            chargeNeededForPsyfocus: psyOverflowCharge
        );
    }

    /// <summary>
    /// 泛型方法：获取缓存的 comp，如果 chargeNeeded 为 0 则直接返回 true，
    /// 否则检测 comp.Charge 是否足够。
    /// </summary>
    internal static bool HasEnoughCharge(
        Pawn pawn,
        ref PsyonicTuner_Main_ThingComp cache,
        float chargeNeeded
    )
    {
        if (chargeNeeded <= 0f)
            return true;

        // 获取组件
        PsyonicTuner_Main_ThingComp comp = PawnCompCacheUtil.GetEquipmentCacheComp(pawn, ref cache);
        return comp != null && comp.Charge >= chargeNeeded;
    }

    /// <summary>
    /// 泛型消耗方法：如果 chargeCost 为 0，直接返回 true；
    /// 否则尝试从 comp 中扣除，失败则返回 false。
    /// </summary>
    internal static bool TryConsumeCharge(
        Pawn pawn,
        ref PsyonicTuner_Main_ThingComp cache,
        float chargeCost
    )
    {
        if (chargeCost <= 0f)
            return true;

        PsyonicTuner_Main_ThingComp comp = PawnCompCacheUtil.GetEquipmentCacheComp(pawn, ref cache);
        if (comp == null)
            return false;

        return comp.ConsumeCharge(chargeCost);
    }

    private static readonly FieldInfo EntropyField = typeof(Pawn_PsychicEntropyTracker).GetField(
        "currentEntropy",
        BindingFlags.Instance | BindingFlags.NonPublic
    );

    internal static void OffsetEntropyDirectly(this Pawn_PsychicEntropyTracker comp, float delta)
    {
        if (EntropyField == null)
        {
            return;
        }

        float current = (float)EntropyField.GetValue(comp);
        float next = current + delta;
        EntropyField.SetValue(comp, next);
    }

    internal static void SetEntropyDirectly(this Pawn_PsychicEntropyTracker comp, float value)
    {
        if (EntropyField == null)
        {
            return;
        }
        EntropyField.SetValue(comp, value);
    }
}
