using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class LongbowArmorPiercing_DamageWorker_AddInjury : DamageWorker_AddInjury
{
    [ThreadStatic]
    private static Stack<float> implosionDamagePoolMultiplierStack;

    internal static ImplosionDamagePoolMultiplierScope PushImplosionDamagePoolMultiplier(float multiplier)
    {
        implosionDamagePoolMultiplierStack ??= new Stack<float>();
        implosionDamagePoolMultiplierStack.Push(Mathf.Max(0f, multiplier));
        return new ImplosionDamagePoolMultiplierScope();
    }

    internal readonly struct ImplosionDamagePoolMultiplierScope : IDisposable
    {
        public void Dispose()
        {
            if (implosionDamagePoolMultiplierStack?.Count > 0)
            {
                implosionDamagePoolMultiplierStack.Pop();
            }
        }
    }

    public override DamageResult Apply(DamageInfo dinfo, Thing thing)
    {
        if (thing is not Pawn pawn)
        {
            return base.Apply(dinfo, thing);
        }

        LongbowArmorPiercingDamage_ModExtension ext = GetLongbowExtension();
        float armorPenetration = Mathf.Max(0f, dinfo.ArmorPenetrationInt);
        BodyPartRecord hitPart = ChooseInternalHitPart(dinfo, pawn);

        if (hitPart == null || armorPenetration <= 0f)
        {
            return base.Apply(dinfo, thing);
        }

        float requiredPenetration = LongbowArmorPiercingUtility.GetPartPathArmor(pawn, hitPart);
        float failedPenetrationThreshold = armorPenetration * 1.5f;
        if (requiredPenetration > failedPenetrationThreshold)
        {
            DamageInfo feedbackDinfo = MakeDamageInfo(dinfo, null, 1f, false, 1f);
            return base.Apply(feedbackDinfo, thing);
        }

        bool overpenetrates = (ext?.enableOverpenetration ?? true) && armorPenetration >= requiredPenetration * 2f;
        if (overpenetrates)
        {
            DamageInfo overpenetrationDinfo = MakeDamageInfo(dinfo, hitPart, 1f, true);
            return base.Apply(overpenetrationDinfo, thing);
        }

        DamageInfo idealDinfo = MakeDamageInfo(dinfo, hitPart, 1f, true);
        DamageResult result = base.Apply(idealDinfo, thing);
        float extraDamagePoolBase = Mathf.Max(0f, ext?.idealExtraDamagePoolBase ?? 150f);
        if (extraDamagePoolBase <= 0f)
        {
            extraDamagePoolBase = dinfo.Amount * Mathf.Max(0f, ext?.idealExtraDamagePoolMultiplier ?? 1.35f);
        }

        float implosionDamagePoolMultiplier = CurrentImplosionDamagePoolMultiplier;
        float extraDamagePool = extraDamagePoolBase * implosionDamagePoolMultiplier;
        DistributeIdealExtraDamage(pawn, dinfo, hitPart, extraDamagePool, result);
        return result;
    }

    private static float CurrentImplosionDamagePoolMultiplier =>
        implosionDamagePoolMultiplierStack != null && implosionDamagePoolMultiplierStack.Count > 0
            ? implosionDamagePoolMultiplierStack.Peek()
            : 1f;

    private void DistributeIdealExtraDamage(Pawn pawn, DamageInfo dinfo, BodyPartRecord hitPart, float damagePool, DamageResult result)
    {
        if (damagePool <= 0f || hitPart?.parent?.parts == null)
        {
            return;
        }

        List<BodyPartRecord> parts = new();
        List<BodyPartRecord> parentParts = hitPart.parent.parts;
        for (int i = 0; i < parentParts.Count; i++)
        {
            BodyPartRecord part = parentParts[i];
            if (part.depth == BodyPartDepth.Inside && !pawn.health.hediffSet.PartIsMissing(part))
            {
                parts.Add(part);
            }
        }

        if (!parts.Contains(hitPart))
        {
            parts.Add(hitPart);
        }

        float targetDamage = damagePool * Rand.Range(0.35f, 0.5f);
        MergeResult(result, ApplyExtraInjuryToPart(pawn, dinfo, hitPart, targetDamage));

        if (parts.Count <= 1)
        {
            return;
        }

        float remainingDamage = Mathf.Max(0f, damagePool - targetDamage);
        float totalWeight = 0f;
        float[] weights = new float[parts.Count];
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i] == hitPart)
            {
                continue;
            }

            weights[i] = Rand.Range(0.75f, 1.25f);
            totalWeight += weights[i];
        }

        for (int i = 0; i < parts.Count; i++)
        {
            BodyPartRecord part = parts[i];
            if (part == hitPart)
            {
                continue;
            }

            float partDamage = totalWeight > 0f ? remainingDamage * weights[i] / totalWeight : remainingDamage / (parts.Count - 1);
            MergeResult(result, ApplyExtraInjuryToPart(pawn, dinfo, part, partDamage));
        }
    }

    private DamageResult ApplyExtraInjuryToPart(Pawn pawn, DamageInfo dinfo, BodyPartRecord part, float amount)
    {
        DamageResult result = new()
        {
            hitThing = pawn,
            parts = new List<BodyPartRecord>(),
            hediffs = new List<Hediff>()
        };

        if (amount <= 0f || part == null || pawn.health.hediffSet.PartIsMissing(part))
        {
            return result;
        }

        float actualDamage = Mathf.Min(amount, pawn.health.hediffSet.GetPartHealth(part));
        if (actualDamage <= 0f)
        {
            return result;
        }

        HediffDef hediffDef = HealthUtility.GetHediffDefFromDamage(dinfo.Def, pawn, part);
        Hediff hediff = HediffMaker.MakeHediff(hediffDef, pawn, part);
        hediff.Severity = actualDamage;
        pawn.health.AddHediff(hediff, part, dinfo, result);

        result.totalDamageDealt = actualDamage;
        result.wounded = true;
        result.parts.Add(part);
        result.hediffs.Add(hediff);
        return result;
    }

    private BodyPartRecord ChooseInternalHitPart(DamageInfo dinfo, Pawn pawn)
    {
        if (dinfo.HitPart?.depth == BodyPartDepth.Inside && !pawn.health.hediffSet.PartIsMissing(dinfo.HitPart))
        {
            return dinfo.HitPart;
        }

        return pawn.health.hediffSet.GetRandomNotMissingPart(
            dinfo.Def,
            BodyPartHeight.Undefined,
            BodyPartDepth.Inside,
            null
        );
    }

    private LongbowArmorPiercingDamage_ModExtension GetLongbowExtension()
    {
        if (def.modExtensions == null)
        {
            return null;
        }

        for (int i = def.modExtensions.Count - 1; i >= 0; i--)
        {
            if (def.modExtensions[i] is LongbowArmorPiercingDamage_ModExtension ext)
            {
                return ext;
            }
        }

        return null;
    }

    private static DamageInfo MakeDamageInfo(
        DamageInfo dinfo,
        BodyPartRecord part,
        float amount,
        bool ignoreArmor,
        float? armorPenetrationOverride = null
    )
    {
        DamageInfo result = new(
            dinfo.Def,
            amount,
            armorPenetrationOverride ?? dinfo.ArmorPenetrationInt,
            dinfo.Angle,
            dinfo.Instigator,
            part,
            dinfo.Weapon,
            dinfo.Category,
            dinfo.IntendedTarget
        );

        if (ignoreArmor)
        {
            result.SetIgnoreArmor(true);
        }

        return result;
    }

    private static void MergeResult(DamageResult result, DamageResult extraResult)
    {
        result.totalDamageDealt += extraResult.totalDamageDealt;
        result.wounded = result.wounded || extraResult.wounded;
        result.deflected = result.deflected || extraResult.deflected;
        result.diminished = result.diminished || extraResult.diminished;
        result.deflectedByMetalArmor = result.deflectedByMetalArmor || extraResult.deflectedByMetalArmor;
        result.diminishedByMetalArmor = result.diminishedByMetalArmor || extraResult.diminishedByMetalArmor;
        result.stunned = result.stunned || extraResult.stunned;
        result.headshot = result.headshot || extraResult.headshot;

        if (extraResult.parts != null)
        {
            result.parts ??= new List<BodyPartRecord>();
            result.parts.AddRange(extraResult.parts);
        }

        if (extraResult.hediffs != null)
        {
            result.hediffs ??= new List<Hediff>();
            result.hediffs.AddRange(extraResult.hediffs);
        }
    }

}

public static class LongbowArmorPiercingUtility
{
    public static bool IsIdealLongbowTarget(
        Pawn pawn,
        ThingDef projectileDef,
        out float requiredArmor,
        out float armorPenetration,
        float? armorPenetrationOverride = null
    )
    {
        requiredArmor = 0f;
        armorPenetration = 0f;
        ProjectileProperties projectile = projectileDef?.projectile;
        DamageDef damageDef = projectile?.damageDef;
        if (pawn == null || projectile == null || damageDef == null || damageDef.workerClass != typeof(LongbowArmorPiercing_DamageWorker_AddInjury))
        {
            return false;
        }

        BodyPartRecord torso = GetTorsoPart(pawn);
        if (torso == null)
        {
            return false;
        }

        armorPenetration = Mathf.Max(0f, armorPenetrationOverride ?? projectile.GetArmorPenetration(null));
        if (armorPenetration <= 0f)
        {
            return false;
        }

        requiredArmor = GetPartPathArmor(pawn, torso);
        if (requiredArmor > armorPenetration * 1.5f)
        {
            return false;
        }

        LongbowArmorPiercingDamage_ModExtension ext = GetLongbowExtension(damageDef);
        return ext?.enableOverpenetration != true || armorPenetration < requiredArmor * 2f;
    }

    public static float GetPartPathArmor(Pawn pawn, BodyPartRecord part)
    {
        return GetPartPathArmor(pawn, part, StatDefOf.ArmorRating_Sharp);
    }

    public static float GetPartPathArmor(Pawn pawn, BodyPartRecord part, StatDef armorStat)
    {
        if (pawn == null || part == null)
        {
            return 0f;
        }

        armorStat ??= StatDefOf.ArmorRating_Sharp;
        float armor = Mathf.Max(0f, pawn.GetStatValue(armorStat, true));
        HashSet<Apparel> countedApparel = null;
        for (BodyPartRecord currentPart = part; currentPart != null; currentPart = currentPart.parent)
        {
            if (pawn.apparel?.WornApparel == null)
            {
                continue;
            }

            for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
            {
                Apparel apparel = pawn.apparel.WornApparel[i];
                if (apparel?.def?.apparel?.CoversBodyPart(currentPart) != true)
                {
                    continue;
                }

                countedApparel ??= new HashSet<Apparel>();
                if (countedApparel.Add(apparel))
                {
                    armor += Mathf.Max(0f, apparel.GetStatValue(armorStat, true));
                }
            }
        }

        return armor;
    }

    private static BodyPartRecord GetTorsoPart(Pawn pawn)
    {
        List<BodyPartRecord> parts = pawn?.RaceProps?.body?.AllParts;
        if (parts == null)
        {
            return null;
        }

        BodyPartRecord root = null;
        for (int i = 0; i < parts.Count; i++)
        {
            BodyPartRecord part = parts[i];
            if (part == null)
            {
                continue;
            }

            if (part.def?.defName == "Torso")
            {
                return part;
            }

            if (part.parent == null)
            {
                root ??= part;
            }
        }

        return root;
    }

    private static LongbowArmorPiercingDamage_ModExtension GetLongbowExtension(DamageDef damageDef)
    {
        if (damageDef?.modExtensions == null)
        {
            return null;
        }

        for (int i = damageDef.modExtensions.Count - 1; i >= 0; i--)
        {
            if (damageDef.modExtensions[i] is LongbowArmorPiercingDamage_ModExtension ext)
            {
                return ext;
            }
        }

        return null;
    }
}
