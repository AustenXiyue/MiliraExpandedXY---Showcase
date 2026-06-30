using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MiliraExpandedXY;

public class FoldedSpaceKineticMapping_DamageWorker_AddInjury : DamageWorker_AddInjury
{
    public override DamageResult Apply(DamageInfo dinfo, Thing thing)
    {
        if (thing is not Pawn pawn)
            return base.Apply(dinfo, thing);

        if (dinfo.Amount <= 0f)
            return new DamageResult { hitThing = pawn };

        if (!DebugSettings.enablePlayerDamage && pawn.Faction == Faction.OfPlayer)
            return new DamageResult { hitThing = pawn };

        List<BodyPartRecord> parts = new();
        List<BodyPartRecord> allParts = pawn.RaceProps?.body?.AllParts;
        if (allParts != null)
        {
            for (int i = 0; i < allParts.Count; i++)
            {
                BodyPartRecord part = allParts[i];
                if (
                    part?.depth == BodyPartDepth.Inside
                    && !pawn.health.hediffSet.PartIsMissing(part)
                    && pawn.health.hediffSet.GetPartHealth(part) > 0f
                )
                {
                    parts.Add(part);
                }
            }
        }

        if (parts.Count == 0)
            return base.Apply(dinfo, thing);

        DamageResult result = new()
        {
            hitThing = pawn,
            parts = new List<BodyPartRecord>(),
            hediffs = new List<Hediff>()
        };
        float damagePerPart = dinfo.Amount / parts.Count;
        for (int i = 0; i < parts.Count; i++)
        {
            BodyPartRecord part = parts[i];
            if (pawn.health.hediffSet.PartIsMissing(part))
                continue;

            DamageInfo partDinfo = new(
                dinfo.Def,
                damagePerPart,
                dinfo.ArmorPenetrationInt,
                dinfo.Angle,
                dinfo.Instigator,
                part,
                dinfo.Weapon,
                dinfo.Category,
                dinfo.IntendedTarget
            );
            partDinfo.SetIgnoreArmor(true);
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
            result.parts.AddRange(partResult.parts);
        if (partResult.hediffs != null)
            result.hediffs.AddRange(partResult.hediffs);
    }
}
