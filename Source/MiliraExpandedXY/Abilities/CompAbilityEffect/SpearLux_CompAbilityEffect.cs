using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class SpearLux_CompAbilityEffect : CompAbilityEffect
{
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        GenDraw.DrawRadiusRing(target.Cell, 3.1f);

        GenDraw.DrawRadiusRing(target.Cell, 2.9f, Color.red);
        GenDraw.DrawRadiusRing(target.Cell, 7.1f, Color.yellow);
        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }
}

public class CompProperties_SpearLux_CompAbilityEffect : CompProperties_AbilityEffect
{

    public CompProperties_SpearLux_CompAbilityEffect()
    {
        compClass = typeof(SpearLux_CompAbilityEffect);
    }
}
