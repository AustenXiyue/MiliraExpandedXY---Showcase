using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Abilities;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Apparels;

public class SpecialAbilityEntry
{
    public ThingDef weaponDef;
    public List<AbilityDef> abilityDefs;
}

public class CompProperties_ApparelAttachAbility : CompProperties
{
    public List<AbilityDef> defaultAbilities = new();

    public List<SpecialAbilityEntry> specialEntries = new();

    public CompProperties_ApparelAttachAbility()
    {
        compClass = typeof(ApparelAttachAbility_ThingComp);
    }
}

public class ApparelAttachAbility_ThingComp : ThingComp, IEquipmentChangeListener
{
    private CompProperties_ApparelAttachAbility Props =>
        props as CompProperties_ApparelAttachAbility;

    public void NotifyUsedOnce()
    {
        parent?.TryGetComp<CompApparelReloadable>()?.UsedOnce();
    }

    public override void Notify_Unequipped(Pawn pawn)
    {
        var abilityTracker = pawn.abilities;
        if (abilityTracker == null)
            return;

        var allSpecial = Props.specialEntries.SelectMany(e => e.abilityDefs).Distinct();

        var toRemove = new HashSet<AbilityDef>(allSpecial);

        var primaryDef = pawn.equipment?.Primary?.def;

        foreach (var abDef in toRemove)
            abilityTracker.RemoveAbility(abDef);
        foreach (var def in Props.defaultAbilities)
            abilityTracker.RemoveAbility(def);
    }

    public void Notify_EquipmentChanged(Pawn pawn)
    {
        var allSpecial = Props.specialEntries.SelectMany(e => e.abilityDefs).Distinct();

        var toRemove = new HashSet<AbilityDef>(allSpecial);

        var primaryDef = pawn.equipment?.Primary?.def;
        SpecialAbilityEntry matched = null;
        if (primaryDef != null)
        {
            matched = Props.specialEntries.FirstOrDefault(e => e.weaponDef == primaryDef);
            if (matched != null)
            {
                foreach (var keep in matched.abilityDefs)
                    toRemove.Remove(keep);
            }
        }

        foreach (var def in Props.defaultAbilities)
            toRemove.Remove(def);

        foreach (var abDef in toRemove)
            pawn.abilities?.RemoveAbility(abDef);

        // 6. 确保 defaultAbilities 始终在身上
        foreach (var def in Props.defaultAbilities)
            GrantAbilityWithAttachLink(pawn, def);

        // 7. 确保 matched 条目中的能力在身上
        if (matched != null)
        {
            foreach (var def in matched.abilityDefs)
                GrantAbilityWithAttachLink(pawn, def);
        }
    }

    public void GrantAbilityWithAttachLink(Pawn pawn, AbilityDef def)
    {
        var abilityTracker = pawn.abilities;
        if (abilityTracker == null)
            return;
        if (!abilityTracker.abilities.Any(a => a.def == def))
        {
            Ability ability = AbilityUtility.MakeAbility(def, pawn);
            LuxPlumeSkill_Ability lps = ability as LuxPlumeSkill_Ability;
            if (lps != null)
                lps.attachSource = this;
            abilityTracker.abilities.Add(lps);
            abilityTracker.Notify_TemporaryAbilitiesChanged();
        }
    }
}
