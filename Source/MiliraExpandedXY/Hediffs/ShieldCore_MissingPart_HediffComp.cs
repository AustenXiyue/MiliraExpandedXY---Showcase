using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Hediffs;

public class ShieldCore_MissingPart_HediffComp : HediffComp
{
    public override void CompPostTick(ref float severityAdjustment)
    {
        base.CompPostTick(ref severityAdjustment);
        if (!Gen.IsHashIntervalTick(Find.CurrentMap, 10))
        {
            return;
        }
        PerformDeathPreventionHealing(parent.pawn);
    }
    private static void PerformDeathPreventionHealing(Pawn pawn)
    {
        if (pawn?.health == null)
            return;

        List<Hediff_MissingPart> missingPartsCommonAncestors =
            pawn.health.hediffSet.GetMissingPartsCommonAncestors();
        if (missingPartsCommonAncestors.Count > 0)
        {
            for (int j = 0; j < missingPartsCommonAncestors.Count; j++)
            {
                BodyPartRecord part = missingPartsCommonAncestors[j].Part;
                pawn.health.RestorePart(part);
            }
        }

        HealAllInjuries(pawn);
    }

    private static void HealAllInjuries(Pawn pawn)
    {
        if (pawn?.health?.hediffSet == null)
            return;

        var injuriesToTend = new List<Hediff_Injury>();

        foreach (var hediff in pawn.health.hediffSet.hediffs)
        {
            if (hediff is Hediff_Injury injury && injury.TendableNow())
            {
                injuriesToTend.Add(injury);
            }
        }

        foreach (var injury in injuriesToTend)
        {
            injury.Tended(2.0f, 2.0f, 0);
        }

        var bleeding = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss);
        if (bleeding != null)
        {
            pawn.health.RemoveHediff(bleeding);
        }

        var infections = new List<Hediff>();
        foreach (var hediff in pawn.health.hediffSet.hediffs)
        {
            if (
                (
                    hediff.def.defName.Contains("Infection")
                    || hediff.def == HediffDefOf.WoundInfection
                )
                && hediff is Hediff_Injury infectiousInjury
                && infectiousInjury.TendableNow()
            )
            {
                infections.Add(hediff);
            }
        }

        foreach (var infection in infections)
        {
            if (infection is Hediff_Injury infectiousInjury)
            {
                infectiousInjury.Tended(2.0f, 2.0f, 0);
            }
        }
    }
}

public class CompProperties_ShieldCore_MissingPart : HediffCompProperties
{
    public CompProperties_ShieldCore_MissingPart()
    {
        this.compClass = typeof(ShieldCore_MissingPart_HediffComp);
    }
}