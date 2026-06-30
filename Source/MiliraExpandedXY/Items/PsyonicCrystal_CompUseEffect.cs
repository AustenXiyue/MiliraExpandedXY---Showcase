using MiliraExpandedXY.Apparels;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class PsyonicCrystal_CompUseEffect : CompUseEffect
{
    CompProperties_PsyonicCrystal Props => props as CompProperties_PsyonicCrystal;
    private PsyonicTuner_Main_ThingComp cachedTunerComp = null;

    public override void DoEffect(Pawn pawn)
    {
        if (pawn == null || !pawn.Spawned)
            return;
        if (Props == null || Props.hediffDef == null)
            return;
        Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(Props.hediffDef);
        if (hediff == null)
        {
            hediff = HediffMaker.MakeHediff(Props.hediffDef, pawn);
            hediff.Severity = Props.severityPerUse;
            if (Props.bodyPart != null)
            {
                BodyPartRecord bodyPartRecord = pawn
                    .RaceProps.body.GetPartsWithDef(Props.bodyPart)
                    .FirstOrFallback();
                if (bodyPartRecord != null)
                {
                    pawn.health.AddHediff(hediff, bodyPartRecord);
                }
            }
        }
        else
        {
            hediff.Severity += Props.severityPerUse;
        }

        if (Props.tunerCharge > 0f)
        {
            PawnCompCacheUtil.GetEquipmentCacheComp(pawn, ref cachedTunerComp);
            cachedTunerComp?.AddCharge(Props.tunerCharge);
        }
    }

    public override AcceptanceReport CanBeUsedBy(Pawn p)
    {
        if (p == null || !p.Spawned)
            return false;
        if (Props == null || Props.hediffDef == null)
            return false;
        PawnCompCacheUtil.GetEquipmentCacheComp(p, ref cachedTunerComp);
        if (cachedTunerComp == null)
        {
            return new AcceptanceReport("MEXY_CannotUsePsyonicTunerNotFound".Translate());
        }
        Hediff hedExistent = p.health.hediffSet.GetFirstHediffOfDef(Props.hediffDef);
        if (hedExistent != null && hedExistent.Severity + Props.severityPerUse > Props.hediffDef.maxSeverity)
        {
            return new AcceptanceReport("MEXY_WillExceedHediffMaxSeverity".Translate());
        }
        return true;
    }
}

public class CompProperties_PsyonicCrystal : CompProperties_UseEffect
{
    public HediffDef hediffDef;
    public BodyPartDef bodyPart;
    public float severityPerUse = 1f;
    public float tunerCharge = 100f;

    public CompProperties_PsyonicCrystal()
    {
        compClass = typeof(PsyonicCrystal_CompUseEffect);
    }
}
