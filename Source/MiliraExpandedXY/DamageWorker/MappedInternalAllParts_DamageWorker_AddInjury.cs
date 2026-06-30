using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MiliraExpandedXY;

public class MappedInternalAllParts_DamageWorker_AddInjury : DamageWorker_AddInjury
{
    public override DamageResult Apply(DamageInfo dinfo, Thing thing)
    {
        if (thing is not Pawn pawn)
        {
            return base.Apply(dinfo, thing);
        }

        if (dinfo.Amount <= 0f)
        {
            return new DamageResult { hitThing = pawn };
        }

        if (!DebugSettings.enablePlayerDamage && pawn.Faction == Faction.OfPlayer)
        {
            return new DamageResult { hitThing = pawn };
        }

        BodyPartRecord sourcePart = MappedInternalPart_DamageWorker_AddInjury.ResolveSourcePart(dinfo, pawn);
        if (sourcePart == null)
        {
            return base.Apply(dinfo, pawn);
        }

        List<BodyPartRecord> internalParts = new();
        MappedInternalPart_DamageWorker_AddInjury.CollectInternalParts(sourcePart, pawn, internalParts);
        if (internalParts.Count == 0)
        {
            DamageInfo fallbackDinfo = new(dinfo);
            fallbackDinfo.SetHitPart(sourcePart);
            fallbackDinfo.SetIgnoreArmor(true);
            fallbackDinfo.SetAllowDamagePropagation(false);
            return base.Apply(fallbackDinfo, pawn);
        }

        DamageResult result = new()
        {
            hitThing = pawn,
            parts = new List<BodyPartRecord>(),
            hediffs = new List<Hediff>()
        };
        float damagePerPart = dinfo.Amount / internalParts.Count;
        for (int i = 0; i < internalParts.Count; i++)
        {
            DamageInfo partDinfo = new(dinfo);
            partDinfo.SetAmount(damagePerPart);
            partDinfo.SetHitPart(internalParts[i]);
            partDinfo.SetIgnoreArmor(true);
            partDinfo.SetAllowDamagePropagation(false);
            MergeResult(result, base.Apply(partDinfo, pawn));
        }

        return result;
    }

    private static void MergeResult(DamageResult result, DamageResult partResult)
    {
        result.totalDamageDealt += partResult.totalDamageDealt;
        result.wounded = result.wounded || partResult.wounded;
        result.deflected = result.deflected || partResult.deflected;
        result.diminished = result.diminished || partResult.diminished;
        result.deflectedByMetalArmor = result.deflectedByMetalArmor || partResult.deflectedByMetalArmor;
        result.diminishedByMetalArmor = result.diminishedByMetalArmor || partResult.diminishedByMetalArmor;
        result.stunned = result.stunned || partResult.stunned;
        result.headshot = result.headshot || partResult.headshot;

        if (partResult.parts != null)
        {
            result.parts.AddRange(partResult.parts);
        }

        if (partResult.hediffs != null)
        {
            result.hediffs.AddRange(partResult.hediffs);
        }
    }
}
