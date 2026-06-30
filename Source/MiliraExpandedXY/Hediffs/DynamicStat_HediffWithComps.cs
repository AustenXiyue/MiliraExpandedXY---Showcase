using System.Collections.Generic;
using System.Linq;
using System.Text;
using MiliraExpandedXY.Abilities;
using MiliraExpandedXY.Apparels;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Hediffs;

public class DynamicStat_HediffWithComps : HediffWithComps
{
    public PsyonicTuner_Main_ThingComp tunerC;
    public ShieldCore_Main_CompShield shieldC;

    public PsyonicTuner_Main_ThingComp Tuner(Pawn p) =>
        PawnCompCacheUtil.GetEquipmentCacheComp(p, ref tunerC);

    public ShieldCore_Main_CompShield Shield(Pawn p) =>
        PawnCompCacheUtil.GetEquipmentCacheComp(p, ref shieldC);

    public int killedCount = 0;
    public DynamicStatHediff_ModExtension Props =>
        def.GetModExtension<DynamicStatHediff_ModExtension>();
    private int lastKillCount = -1;

    private HediffStage cachedStage;
    public override string LabelBase
    {
        get
        {
            StringBuilder stringBuilder = new StringBuilder();
            stringBuilder.Append(base.LabelBase);
            stringBuilder.Append(": ");
            stringBuilder.Append(killedCount + " / " + Props.maxKillCount);
            return stringBuilder.ToString();
        }
    }
    public override HediffStage CurStage
    {
        get
        {
            int kc = killedCount;

            if (kc == lastKillCount && cachedStage != null)
                return cachedStage;
            var baseStage = def.stages[0];
            var dynStage = baseStage.ShallowClone();

            dynStage.statOffsets = new List<StatModifier>(
                baseStage.statOffsets ?? Enumerable.Empty<StatModifier>()
            );
            dynStage.statFactors = new List<StatModifier>(
                baseStage.statFactors ?? Enumerable.Empty<StatModifier>()
            );

            foreach (var e in Props.statOffsets)
            {
                float val = e.initial + e.extraPerKill * kc;
                var existing = dynStage.statOffsets.FirstOrDefault(s => s.stat == e.stat);
                if (existing != null)
                {
                    existing.value += val;
                }
                else
                {
                    dynStage.statOffsets.Add(new StatModifier { stat = e.stat, value = val });
                }
            }
            foreach (var e in Props.statFactors)
            {
                float val = e.initial + e.extraPerKill * kc;
                var existing = dynStage.statFactors.FirstOrDefault(s => s.stat == e.stat);
                if (existing != null)
                {
                    existing.value *= val;
                }
                else
                {
                    dynStage.statFactors.Add(new StatModifier { stat = e.stat, value = val });
                }
            }

            lastKillCount = kc;
            cachedStage = dynStage;
            return cachedStage;
        }
    }
    private HediffComp_Disappears _dispCache;
    public HediffComp_Disappears DispComp
    {
        get
        {
            _dispCache ??= this.TryGetComp<HediffComp_Disappears>();
            return _dispCache;
        }
    }

    public void NotifyPawnSlained(int bodySize = 1)
    {

        if (DispComp != null)
        {
            int currentDuration = DispComp.ticksToDisappear;
            currentDuration = Mathf.Min(
                currentDuration + Props.durationIncreasePerSkill * bodySize,
                Props.maxDurationTicks
            );
            DispComp.ticksToDisappear = currentDuration;
            Shield(pawn)?.SetBoostDuration(currentDuration);
        }
        Shield(pawn)?.DecreaseCooldown(Props.coolDownShieldDecreasePerSkill * bodySize);

        if (Tuner(pawn) != null)
            Tuner(pawn).Charge += Tuner(pawn).ChargeRate * 60 * bodySize;
        killedCount = Mathf.Min(killedCount + bodySize, Props.maxKillCount);
        OnStageIndexChanged(0);
    }

    Effecter hediffEffecter;

    public override void PostTick()
    {
        base.PostTick();
        //hediffEffecter ??= Defof_MEXY.MEXY_ShieldExpandingPulse.SpawnAttached(pawn, pawn.Map, 1f);
        if (hediffEffecter == null)
        {
            hediffEffecter = Defof_MEXY.MEXY_ShieldExpandingPulse.SpawnAttached(
                pawn,
                pawn.Map,
                1f
            );
            hediffEffecter.offset = Vector3.zero;
        }
        if (pawn.holdingOwner?.Owner is MEXYSkill_PawnFlyer) return;
        hediffEffecter.EffectTick(pawn, pawn);
    }

    public override void PostRemoved()
    {
        pawn.health.AddHediff(Defof_MEXY.MEXY_ShieldBoostSequelae);
        hediffEffecter?.Cleanup();
        Shield(pawn)?.SetBoostDuration(0);
    }
}
