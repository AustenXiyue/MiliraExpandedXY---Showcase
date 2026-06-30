using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class SpearProjectile_CompAbilityEffect : CompAbilityEffect
{
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        GenDraw.DrawRadiusRing(target.Cell, 7.1f, Color.yellow);
        GenDraw.DrawRadiusRing(target.Cell, 2.9f, Color.red);
        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }
}

public class CompProperties_SpearProjectile_CompAbilityEffect : CompProperties_AbilityEffect
{

    public CompProperties_SpearProjectile_CompAbilityEffect()
    {
        compClass = typeof(SpearProjectile_CompAbilityEffect);
    }
}
