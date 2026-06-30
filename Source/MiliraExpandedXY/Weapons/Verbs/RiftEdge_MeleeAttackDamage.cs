using System.Collections.Generic;
using AncotLibrary;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Weapons;

public class RiftEdge_MeleeAttackDamage : Verb_MeleeAttackDamage, IMultiModeVerb
{
    private const int ModePierce = 0;
    private const int ModeBlade = 1;
    private const int ModeDecay = 2;
    private const int ChargedCost = 2;
    private const float DecayFractionalDrain = 0.34f / 3f;
    private const float DecayMinimumDrain = 150f / 3f;

    private static readonly List<BodyPartRecord> PartBuffer = new();
    private static readonly List<BodyPartRecord> ExtraPartBuffer = new();

    private static DamageDef focusedDamageDef;
    private int currentModeIndex;
    private RangeWeaponModesExtension cachedExt;

    public int CurrentModeIndex => currentModeIndex;

    public RangeWeaponModesExtension Extension
    {
        get
        {
            if (cachedExt == null && EquipmentSource?.def != null)
            {
                cachedExt = EquipmentSource.def.GetModExtension<RangeWeaponModesExtension>();
            }

            return cachedExt;
        }
    }

    public void SetMode(int index)
    {
        RangeWeaponModesExtension ext = Extension;
        if (ext == null || index < 0 || index >= ext.modes.Count)
        {
            return;
        }

        currentModeIndex = index;
        Reset();
    }

    protected override DamageWorker.DamageResult ApplyMeleeDamageToTarget(LocalTargetInfo target)
    {
        if (target.ThingDestroyed)
        {
            return new DamageWorker.DamageResult();
        }

        float damageAmount = Rand.Range(
            verbProps.AdjustedMeleeDamageAmount(this, CasterPawn) * 0.8f,
            verbProps.AdjustedMeleeDamageAmount(this, CasterPawn) * 1.2f);
        if (damageAmount < 1f)
        {
            damageAmount = 1f;
        }

        return currentModeIndex switch
        {
            ModeBlade => ApplyBladeMode(target, damageAmount),
            ModeDecay => ApplyDecayMode(target, damageAmount),
            _ => ApplyPierceMode(target, damageAmount),
        };
    }

    private DamageWorker.DamageResult ApplyPierceMode(LocalTargetInfo target, float damageAmount)
    {
        DamageWorker.DamageResult result = new();
        if (target.Thing is not Pawn pawn || pawn.health?.hediffSet == null)
        {
            return ApplyFallbackDamage(target, FocusedDamageDef, damageAmount);
        }

        BodyPartRecord hitPart = ChooseUsableInternalPart(pawn) ?? ChooseAnyUsablePart(pawn);
        if (hitPart == null)
        {
            return ApplyFallbackDamage(target, FocusedDamageDef, damageAmount);
        }

        DamageWorker.DamageResult mainResult = ApplyDirectInjury(pawn, hitPart, FocusedDamageDef, damageAmount);
        MergeResult(result, mainResult);
        if (mainResult.wounded && HasEnoughCharge())
        {
            BodyPartRecord mainPart = ResolveMainPart(hitPart, pawn);
            CollectUsableDescendants(mainPart ?? hitPart, pawn, ExtraPartBuffer, hitPart);
            int extraCount = Mathf.Min(3, ExtraPartBuffer.Count);
            for (int i = 0; i < extraCount; i++)
            {
                BodyPartRecord extraPart = ExtraPartBuffer.RandomElement();
                ExtraPartBuffer.Remove(extraPart);
                MergeResult(result, ApplyDirectInjury(
                    pawn,
                    extraPart,
                    FocusedDamageDef,
                    damageAmount * Rand.Range(0.3f, 0.6f)
                ));
            }

            ExtraPartBuffer.Clear();
            ConsumeCharge();
        }

        return result;
    }

    private DamageWorker.DamageResult ApplyBladeMode(LocalTargetInfo target, float damageAmount)
    {
        return RiftEdgeBladeDamageUtility.ApplyBladeDamage(
            target,
            CasterPawn,
            caster,
            EquipmentSource,
            tool,
            damageAmount,
            forceSever: false,
            consumeCharge: true,
            chargedCost: ChargedCost
        );
    }

    private DamageWorker.DamageResult ApplyDecayMode(LocalTargetInfo target, float damageAmount)
    {
        Thing thing = target.Thing;
        Faction refFaction = CasterPawn?.Faction ?? caster?.Faction;
        float qualityMultiplier = QualityMultiplier();
        if (thing?.Map == null
            || refFaction == null
            || !ForceDecayShieldUtility.TryApplySingle(
                thing.Map,
                thing,
                thing,
                refFaction,
                caster,
                EquipmentSource?.def,
                DecayFractionalDrain * qualityMultiplier,
                DecayMinimumDrain * qualityMultiplier,
                out ForceDecayShieldTarget shieldTarget,
                out ForceDecayApplyResult decayResult))
        {
            return ApplyPierceMode(target, damageAmount);
        }

        DamageWorker.DamageResult result = new()
        {
            hitThing = thing,
            totalDamageDealt = decayResult.TotalDamage,
            wounded = decayResult.TotalDamage > 0f,
            stunned = decayResult.StunTicks > 0
        };

        if (HasEnoughCharge())
        {
            ConsumeCharge();
            float shatterChance = decayResult.CurrentPointsBefore > 0f
                ? Mathf.Clamp01(decayResult.ActualDrainPoints / decayResult.CurrentPointsBefore)
                : 0f;
            if (!decayResult.BrokeShield
                && shatterChance > 0f
                && Rand.Chance(shatterChance)
                && ForceDecayShieldUtility.TryShatterRemainingShieldEnergy(
                    shieldTarget,
                    refFaction,
                    caster,
                    EquipmentSource?.def,
                    out float remainingDamage))
            {
                result.totalDamageDealt += remainingDamage;
                result.wounded = true;
            }
        }

        return result;
    }

    private DamageWorker.DamageResult ApplyFallbackDamage(LocalTargetInfo target, DamageDef damageDef, float damageAmount)
    {
        if (target.Thing == null || target.ThingDestroyed)
        {
            return new DamageWorker.DamageResult();
        }

        return target.Thing.TakeDamage(MakeDamageInfo(damageDef, damageAmount, null, target.Thing));
    }

    private DamageWorker.DamageResult ApplyDirectInjury(Pawn pawn, BodyPartRecord part, DamageDef damageDef, float damageAmount)
    {
        DamageWorker.DamageResult result = new()
        {
            hitThing = pawn,
            parts = new List<BodyPartRecord>(),
            hediffs = new List<Hediff>()
        };

        if (damageAmount <= 0f || !IsUsablePart(pawn, part))
        {
            return result;
        }

        if (!DebugSettings.enablePlayerDamage && pawn.Faction == Faction.OfPlayer)
        {
            return result;
        }

        float actualDamage = Mathf.Min(damageAmount, pawn.health.hediffSet.GetPartHealth(part));
        if (actualDamage <= 0f)
        {
            return result;
        }

        DamageInfo dinfo = MakeDamageInfo(damageDef, actualDamage, part, pawn);
        dinfo.SetIgnoreArmor(true);
        dinfo.SetAllowDamagePropagation(false);

        HediffDef hediffDef = HealthUtility.GetHediffDefFromDamage(damageDef, pawn, part);
        Hediff hediff = HediffMaker.MakeHediff(hediffDef, pawn, part);
        hediff.Severity = actualDamage;
        pawn.health.AddHediff(hediff, part, dinfo, result);

        result.totalDamageDealt = actualDamage;
        result.wounded = true;
        result.parts.Add(part);
        result.hediffs.Add(hediff);
        return result;
    }

    private DamageInfo MakeDamageInfo(DamageDef damageDef, float damageAmount, BodyPartRecord part, Thing intendedTarget)
    {
        QualityCategory quality = QualityCategory.Normal;
        ThingDef source = EquipmentSource?.def ?? CasterPawn?.def;
        EquipmentSource?.TryGetQuality(out quality);

        Vector3 direction = intendedTarget != null && CasterPawn != null
            ? (intendedTarget.Position - CasterPawn.Position).ToVector3()
            : Vector3.zero;
        bool instigatorGuilty = caster is not Pawn pawn || !pawn.Drafted;
        DamageInfo dinfo = new(
            damageDef,
            damageAmount,
            999f,
            -1f,
            caster,
            part,
            source,
            DamageInfo.SourceCategory.ThingOrUnknown,
            intendedTarget,
            instigatorGuilty
        );
        dinfo.SetAngle(direction);
        dinfo.SetTool(tool);
        dinfo.SetWeaponQuality(quality);
        return dinfo;
    }

    private BodyPartRecord ChooseUsableInternalPart(Pawn pawn)
    {
        PartBuffer.Clear();
        List<BodyPartRecord> allParts = pawn.RaceProps?.body?.AllParts;
        if (allParts == null)
        {
            return null;
        }

        for (int i = 0; i < allParts.Count; i++)
        {
            BodyPartRecord part = allParts[i];
            if (part?.depth == BodyPartDepth.Inside && IsUsablePart(pawn, part))
            {
                PartBuffer.Add(part);
            }
        }

        BodyPartRecord result = PartBuffer.Count > 0 ? PartBuffer.RandomElement() : null;
        PartBuffer.Clear();
        return result;
    }

    private BodyPartRecord ChooseAnyUsablePart(Pawn pawn)
    {
        PartBuffer.Clear();
        List<BodyPartRecord> allParts = pawn.RaceProps?.body?.AllParts;
        if (allParts == null)
        {
            return null;
        }

        for (int i = 0; i < allParts.Count; i++)
        {
            if (IsUsablePart(pawn, allParts[i]))
            {
                PartBuffer.Add(allParts[i]);
            }
        }

        BodyPartRecord result = PartBuffer.Count > 0 ? PartBuffer.RandomElement() : null;
        PartBuffer.Clear();
        return result;
    }

    private BodyPartRecord ResolveMainPart(BodyPartRecord part, Pawn pawn)
    {
        BodyPartRecord corePart = pawn.RaceProps?.body?.corePart;
        BodyPartRecord current = part;
        while (current?.parent != null && current.parent != corePart)
        {
            current = current.parent;
        }

        return current == corePart ? part : current;
    }

    private void CollectUsableDescendants(BodyPartRecord root, Pawn pawn, List<BodyPartRecord> result, BodyPartRecord excluded)
    {
        result.Clear();
        if (root?.parts == null)
        {
            return;
        }

        for (int i = 0; i < root.parts.Count; i++)
        {
            CollectUsableDescendantsRecursive(root.parts[i], pawn, result, excluded);
        }
    }

    private void CollectUsableDescendantsRecursive(BodyPartRecord part, Pawn pawn, List<BodyPartRecord> result, BodyPartRecord excluded)
    {
        if (part == null)
        {
            return;
        }

        if (part != excluded && IsUsablePart(pawn, part))
        {
            result.Add(part);
        }

        if (part.parts == null)
        {
            return;
        }

        for (int i = 0; i < part.parts.Count; i++)
        {
            CollectUsableDescendantsRecursive(part.parts[i], pawn, result, excluded);
        }
    }

    private bool IsUsablePart(Pawn pawn, BodyPartRecord part)
    {
        return part != null
            && pawn.health?.hediffSet != null
            && !pawn.health.hediffSet.PartIsMissing(part)
            && pawn.health.hediffSet.GetPartHealth(part) > 0f;
    }

    private bool HasEnoughCharge()
    {
        return EquipmentSource?.TryGetComp<CompWeaponCharge>() is CompWeaponCharge charge
            && charge.Charge >= ChargedCost;
    }

    private void ConsumeCharge()
    {
        CompWeaponCharge charge = EquipmentSource?.TryGetComp<CompWeaponCharge>();
        if (charge != null)
        {
            charge.Charge = Mathf.Max(0, charge.Charge - ChargedCost);
        }
    }

    private float QualityMultiplier()
    {
        QualityCategory quality = QualityCategory.Normal;
        EquipmentSource?.TryGetQuality(out quality);
        return quality switch
        {
            QualityCategory.Awful => 0.8f,
            QualityCategory.Poor => 0.9f,
            QualityCategory.Good => 1.2f,
            QualityCategory.Excellent => 1.4f,
            QualityCategory.Masterwork => 1.6f,
            QualityCategory.Legendary => 1.8f,
            _ => 1f,
        };
    }

    private static void MergeResult(DamageWorker.DamageResult result, DamageWorker.DamageResult extra)
    {
        result.hitThing ??= extra.hitThing;
        result.totalDamageDealt += extra.totalDamageDealt;
        result.wounded = result.wounded || extra.wounded;
        result.deflected = result.deflected || extra.deflected;
        result.diminished = result.diminished || extra.diminished;
        result.deflectedByMetalArmor = result.deflectedByMetalArmor || extra.deflectedByMetalArmor;
        result.diminishedByMetalArmor = result.diminishedByMetalArmor || extra.diminishedByMetalArmor;
        result.stunned = result.stunned || extra.stunned;
        result.headshot = result.headshot || extra.headshot;

        if (extra.parts != null)
        {
            result.parts ??= new List<BodyPartRecord>();
            result.parts.AddRange(extra.parts);
        }

        if (extra.hediffs != null)
        {
            result.hediffs ??= new List<Hediff>();
            result.hediffs.AddRange(extra.hediffs);
        }
    }

    private static DamageDef FocusedDamageDef =>
        focusedDamageDef ??= DefDatabase<DamageDef>.GetNamed("MEXY_RiftEdge_FocusedSeverance");
}

public static class RiftEdgeBladeDamageUtility
{
    private static readonly List<BodyPartRecord> PartBuffer = new();
    private static DamageDef edgeDamageDef;
    private static HediffDef edgeHediffDef;

    public static DamageWorker.DamageResult ApplyBladeDamage(
        LocalTargetInfo target,
        Pawn casterPawn,
        Thing caster,
        ThingWithComps equipmentSource,
        Tool tool,
        float damageAmount,
        bool forceSever,
        bool consumeCharge,
        int chargedCost = 0
    )
    {
        if (target.Thing is not Pawn pawn || pawn.health?.hediffSet == null)
        {
            return ApplyFallbackDamage(
                target,
                casterPawn,
                caster,
                equipmentSource,
                tool,
                damageAmount
            );
        }

        DamageWorker.DamageResult result = new();
        BodyPartRecord hitPart = ChooseWeightedBladePart(pawn);
        if (hitPart == null)
        {
            return ApplyFallbackDamage(
                target,
                casterPawn,
                caster,
                equipmentSource,
                tool,
                damageAmount
            );
        }

        float partHealthBefore = pawn.health.hediffSet.GetPartHealth(hitPart);
        DamageWorker.DamageResult mainResult = ApplyDirectInjury(
            pawn,
            hitPart,
            casterPawn,
            caster,
            equipmentSource,
            tool,
            damageAmount
        );
        MergeResult(result, mainResult);
        bool hasCharge = !consumeCharge || HasEnoughCharge(equipmentSource, chargedCost);
        if (mainResult.wounded && hasCharge)
        {
            if (consumeCharge)
            {
                ConsumeCharge(equipmentSource, chargedCost);
            }

            float severChance = forceSever
                ? 1f
                : partHealthBefore > 0f
                    ? Mathf.Clamp01(damageAmount / partHealthBefore / 2f)
                    : 0f;
            bool canSever = forceSever
                ? hitPart != null && !pawn.health.hediffSet.PartIsMissing(hitPart)
                : IsUsablePart(pawn, hitPart);
            if (severChance > 0f && Rand.Chance(severChance) && canSever)
            {
                DamageInfo dinfo = MakeDamageInfo(
                    casterPawn,
                    caster,
                    equipmentSource,
                    tool,
                    EdgeDamageDef,
                    damageAmount,
                    hitPart,
                    pawn
                );
                Hediff missing = HediffMaker.MakeHediff(
                    HediffDefOf.MissingBodyPart,
                    pawn,
                    hitPart
                );
                pawn.health.AddHediff(missing, hitPart, dinfo, result);
                result.parts ??= new List<BodyPartRecord>();
                result.hediffs ??= new List<Hediff>();
                result.parts.Add(hitPart);
                result.hediffs.Add(missing);
                result.wounded = true;
            }
        }

        return result;
    }

    private static DamageWorker.DamageResult ApplyFallbackDamage(
        LocalTargetInfo target,
        Pawn casterPawn,
        Thing caster,
        ThingWithComps equipmentSource,
        Tool tool,
        float damageAmount
    )
    {
        if (target.Thing == null || target.ThingDestroyed)
        {
            return new DamageWorker.DamageResult();
        }

        return target.Thing.TakeDamage(
            MakeDamageInfo(
                casterPawn,
                caster,
                equipmentSource,
                tool,
                EdgeDamageDef,
                damageAmount,
                null,
                target.Thing
            )
        );
    }

    private static DamageWorker.DamageResult ApplyDirectInjury(
        Pawn pawn,
        BodyPartRecord part,
        Pawn casterPawn,
        Thing caster,
        ThingWithComps equipmentSource,
        Tool tool,
        float damageAmount
    )
    {
        DamageWorker.DamageResult result = new()
        {
            hitThing = pawn,
            parts = new List<BodyPartRecord>(),
            hediffs = new List<Hediff>(),
        };

        if (damageAmount <= 0f || !IsUsablePart(pawn, part))
        {
            return result;
        }

        if (!DebugSettings.enablePlayerDamage && pawn.Faction == Faction.OfPlayer)
        {
            return result;
        }

        float actualDamage = Mathf.Min(damageAmount, pawn.health.hediffSet.GetPartHealth(part));
        if (actualDamage <= 0f)
        {
            return result;
        }

        DamageInfo dinfo = MakeDamageInfo(
            casterPawn,
            caster,
            equipmentSource,
            tool,
            EdgeDamageDef,
            actualDamage,
            part,
            pawn
        );
        dinfo.SetIgnoreArmor(true);
        dinfo.SetAllowDamagePropagation(false);

        HediffDef hediffDef = HealthUtility.GetHediffDefFromDamage(EdgeDamageDef, pawn, part);
        Hediff hediff = HediffMaker.MakeHediff(hediffDef, pawn, part);
        hediff.Severity = actualDamage;
        pawn.health.AddHediff(hediff, part, dinfo, result);

        result.totalDamageDealt = actualDamage;
        result.wounded = true;
        result.parts.Add(part);
        result.hediffs.Add(hediff);
        return result;
    }

    private static DamageInfo MakeDamageInfo(
        Pawn casterPawn,
        Thing caster,
        ThingWithComps equipmentSource,
        Tool tool,
        DamageDef damageDef,
        float damageAmount,
        BodyPartRecord part,
        Thing intendedTarget
    )
    {
        QualityCategory quality = QualityCategory.Normal;
        ThingDef source = equipmentSource?.def ?? casterPawn?.def;
        equipmentSource?.TryGetQuality(out quality);

        Vector3 direction = intendedTarget != null && casterPawn != null
            ? (intendedTarget.Position - casterPawn.Position).ToVector3()
            : Vector3.zero;
        bool instigatorGuilty = caster is not Pawn pawn || !pawn.Drafted;
        DamageInfo dinfo = new(
            damageDef,
            damageAmount,
            999f,
            -1f,
            caster,
            part,
            source,
            DamageInfo.SourceCategory.ThingOrUnknown,
            intendedTarget,
            instigatorGuilty
        );
        dinfo.SetAngle(direction);
        if (tool != null)
        {
            dinfo.SetTool(tool);
        }
        dinfo.SetWeaponQuality(quality);
        return dinfo;
    }

    private static BodyPartRecord ChooseWeightedBladePart(Pawn pawn)
    {
        PartBuffer.Clear();
        List<BodyPartRecord> allParts = pawn.RaceProps?.body?.AllParts;
        if (allParts == null)
        {
            return null;
        }

        float totalWeight = 0f;
        for (int i = 0; i < allParts.Count; i++)
        {
            BodyPartRecord part = allParts[i];
            if (!IsMainBladePart(pawn, part))
            {
                continue;
            }

            PartBuffer.Add(part);
            totalWeight += BladePartWeight(pawn, part);
        }

        if (PartBuffer.Count == 0 || totalWeight <= 0f)
        {
            PartBuffer.Clear();
            return null;
        }

        float selected = Rand.Range(0f, totalWeight);
        for (int i = 0; i < PartBuffer.Count; i++)
        {
            BodyPartRecord part = PartBuffer[i];
            selected -= BladePartWeight(pawn, part);
            if (selected <= 0f)
            {
                PartBuffer.Clear();
                return part;
            }
        }

        BodyPartRecord fallback = PartBuffer[PartBuffer.Count - 1];
        PartBuffer.Clear();
        return fallback;
    }

    private static float BladePartWeight(Pawn pawn, BodyPartRecord part)
    {
        float weight = Mathf.Max(0.001f, part.coverage);
        return HasEdgeInjuryOnPart(pawn, part) ? weight * 2f : weight;
    }

    private static bool IsMainBladePart(Pawn pawn, BodyPartRecord part)
    {
        BodyPartRecord corePart = pawn.RaceProps?.body?.corePart;
        return part != null
            && part != corePart
            && part.parent == corePart
            && part.depth == BodyPartDepth.Outside
            && part.coverage > 0f
            && part.def?.conceptual != true
            && part.def?.hitPoints > 0
            && IsUsablePart(pawn, part);
    }

    private static bool HasEdgeInjuryOnPart(Pawn pawn, BodyPartRecord part)
    {
        List<Hediff> hediffs = pawn.health?.hediffSet?.hediffs;
        if (hediffs == null)
        {
            return false;
        }

        HediffDef edge = EdgeHediffDef;
        for (int i = 0; i < hediffs.Count; i++)
        {
            if (hediffs[i]?.Part == part && hediffs[i].def == edge)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsUsablePart(Pawn pawn, BodyPartRecord part)
    {
        return part != null
            && pawn.health?.hediffSet != null
            && !pawn.health.hediffSet.PartIsMissing(part)
            && pawn.health.hediffSet.GetPartHealth(part) > 0f;
    }

    private static bool HasEnoughCharge(ThingWithComps equipmentSource, int chargedCost)
    {
        return equipmentSource?.TryGetComp<CompWeaponCharge>() is CompWeaponCharge charge
            && charge.Charge >= chargedCost;
    }

    private static void ConsumeCharge(ThingWithComps equipmentSource, int chargedCost)
    {
        CompWeaponCharge charge = equipmentSource?.TryGetComp<CompWeaponCharge>();
        if (charge != null)
        {
            charge.Charge = Mathf.Max(0, charge.Charge - chargedCost);
        }
    }

    private static void MergeResult(DamageWorker.DamageResult result, DamageWorker.DamageResult extra)
    {
        result.hitThing ??= extra.hitThing;
        result.totalDamageDealt += extra.totalDamageDealt;
        result.wounded = result.wounded || extra.wounded;
        result.deflected = result.deflected || extra.deflected;
        result.diminished = result.diminished || extra.diminished;
        result.deflectedByMetalArmor = result.deflectedByMetalArmor || extra.deflectedByMetalArmor;
        result.diminishedByMetalArmor = result.diminishedByMetalArmor || extra.diminishedByMetalArmor;
        result.stunned = result.stunned || extra.stunned;
        result.headshot = result.headshot || extra.headshot;

        if (extra.parts != null)
        {
            result.parts ??= new List<BodyPartRecord>();
            result.parts.AddRange(extra.parts);
        }

        if (extra.hediffs != null)
        {
            result.hediffs ??= new List<Hediff>();
            result.hediffs.AddRange(extra.hediffs);
        }
    }

    private static DamageDef EdgeDamageDef =>
        edgeDamageDef ??= DefDatabase<DamageDef>.GetNamed("MEXY_RiftEdge_EdgeSeverance");

    private static HediffDef EdgeHediffDef =>
        edgeHediffDef ??= DefDatabase<HediffDef>.GetNamed("MEXY_RiftEdge_EdgeInjury");
}
