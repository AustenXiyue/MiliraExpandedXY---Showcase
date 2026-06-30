using AncotLibrary;
using RimWorld;
using RimWorld.Utility;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Abilities;

public class Lux_PawnFlyer_Verb_CastAbility : LuxPlumeSkill_Verb_CastAbility
{

    public AbilityVerb_ModExtension abilityVerbExtension =>
        ability.def.GetModExtension<AbilityVerb_ModExtension>();
    public virtual ThingDef JumpFlyerDef => abilityVerbExtension.PawnFlyer;
    protected override bool TryCastShot()
    {
        if (base.TryCastShot())
        {
            return FlyUtilities.DoJump(
                CasterPawn,
                currentTarget,
                verbProps,
                ability,
                base.CurrentTarget,
                JumpFlyerDef
            );
        }
        return false;
    }

}
