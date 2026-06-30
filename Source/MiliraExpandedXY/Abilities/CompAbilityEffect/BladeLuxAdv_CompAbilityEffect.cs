using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Abilities;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class BladeLuxAdv_CompAbilityEffect : CompAbilityEffect
{
    public int ticks = 0;

    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
        base.Apply(target, dest);
        ticks = 0;
    }

    public override void CompTick()
    {
        if (
            parent.pawn.holdingOwner?.Owner is not MEXYSkill_PawnFlyer
            && parent.RemainingCharges < parent.maxCharges
        )
            ticks++;

        if (
            !parent.OnCooldown
            && parent.RemainingCharges != parent.maxCharges
            && ticks > parent.def.cooldownTicksRange.max
        )
        {
            parent.StartCooldown(parent.def.cooldownTicksRange.min);
            parent.RemainingCharges = parent.maxCharges;
            ticks = 0;
        }
        if (parent.RemainingCharges < parent.maxCharges && parent.Casting)
        {
            parent.verb.WarmupComplete();
        }
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }
}

public class CompProperties_BladeLuxAdv_CompAbilityEffect : CompProperties_AbilityEffect
{
    public CompProperties_BladeLuxAdv_CompAbilityEffect()
    {
        compClass = typeof(BladeLuxAdv_CompAbilityEffect);
    }
}
