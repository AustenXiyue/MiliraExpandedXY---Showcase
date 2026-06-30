using RimWorld;
using UnityEngine;
using Verse;
using MiliraExpandedXY.Apparels;

namespace MiliraExpandedXY;

public class Hediff_TestInvincibleNeeds : Hediff_DamageAbsorber
{
    private PsyonicTuner_Main_ThingComp cachedTunerComp;

    public override string SeverityLabel => "";

    public override void PostTick()
    {
        base.PostTick();

        if (pawn == null || (cachedTunerComp == null && !pawn.IsHashIntervalTick(60)))
        {
            return;
        }

        PsyonicTuner_Main_ThingComp tuner = PawnCompCacheUtil.GetEquipmentCacheComp(
            pawn,
            ref cachedTunerComp
        );
        if (tuner != null)
        {
            tuner.Charge = tuner.MaxCharge;
        }
    }

    public override bool CheckPreAbsorbDamage(DamageInfo dinfo)
    {
        if (dinfo.Amount <= 0f)
        {
            return false;
        }

        if (pawn.Spawned && !suppressAbsorbText)
        {
            MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "Test blocked", Color.yellow, 2f);
        }

        return true;
    }
}
