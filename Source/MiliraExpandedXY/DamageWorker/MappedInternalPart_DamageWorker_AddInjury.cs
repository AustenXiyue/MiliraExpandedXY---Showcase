using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MiliraExpandedXY;

public class MappedInternalPart_DamageWorker_AddInjury : DamageWorker_AddInjury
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

        BodyPartRecord sourcePart = ResolveSourcePart(dinfo, pawn);
        if (sourcePart == null)
        {
            return base.Apply(dinfo, pawn);
        }

        List<BodyPartRecord> internalParts = new();
        CollectInternalParts(sourcePart, pawn, internalParts);

        BodyPartRecord targetPart = internalParts.Count > 0
            ? internalParts.RandomElement()
            : sourcePart;

        DamageInfo mappedDinfo = new(dinfo);
        mappedDinfo.SetHitPart(targetPart);
        mappedDinfo.SetIgnoreArmor(true);
        mappedDinfo.SetAllowDamagePropagation(false);

        return base.Apply(mappedDinfo, pawn);
    }

    internal static BodyPartRecord ResolveSourcePart(DamageInfo dinfo, Pawn pawn)
    {
        if (dinfo.HitPart != null && IsUsablePart(pawn, dinfo.HitPart))
        {
            return dinfo.HitPart;
        }

        List<BodyPartRecord> allParts = pawn.RaceProps?.body?.AllParts;
        if (allParts == null)
        {
            return null;
        }

        List<BodyPartRecord> outsideParts = new();
        for (int i = 0; i < allParts.Count; i++)
        {
            BodyPartRecord part = allParts[i];
            if (part?.depth == BodyPartDepth.Outside && IsUsablePart(pawn, part))
            {
                outsideParts.Add(part);
            }
        }

        return outsideParts.Count > 0 ? outsideParts.RandomElement() : null;
    }

    internal static void CollectInternalParts(BodyPartRecord sourcePart, Pawn pawn, List<BodyPartRecord> result)
    {
        List<BodyPartRecord> childParts = sourcePart.parts;
        if (childParts == null)
        {
            return;
        }

        for (int i = 0; i < childParts.Count; i++)
        {
            BodyPartRecord part = childParts[i];
            if (IsInternalDamageCandidate(pawn, part))
            {
                result.Add(part);
            }

            CollectInternalParts(part, pawn, result);
        }
    }

    private static bool IsInternalDamageCandidate(Pawn pawn, BodyPartRecord part)
    {
        return part?.depth == BodyPartDepth.Inside && IsUsablePart(pawn, part);
    }

    private static bool IsUsablePart(Pawn pawn, BodyPartRecord part)
    {
        return part != null
            && pawn.health?.hediffSet != null
            && !pawn.health.hediffSet.PartIsMissing(part)
            && pawn.health.hediffSet.GetPartHealth(part) > 0f;
    }
}
