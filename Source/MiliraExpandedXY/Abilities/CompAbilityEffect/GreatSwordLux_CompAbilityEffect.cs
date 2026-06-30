using System.Collections.Generic;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class GreatSwordLux_CompAbilityEffect : CompAbilityEffect
{
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
    }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        GenDraw.DrawRadiusRing(target.Cell, 20f, Color.white);
        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
    }

    public override bool AICanTargetNow(LocalTargetInfo target) => false;
}

public class CompProperties_GreatSwordLux_CompAbilityEffect : CompProperties_AbilityEffect
{
    public CompProperties_GreatSwordLux_CompAbilityEffect() =>
        compClass = typeof(GreatSwordLux_CompAbilityEffect);
}
