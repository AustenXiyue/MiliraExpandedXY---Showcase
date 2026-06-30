using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class HammerLux_CompAbilityEffect : CompAbilityEffect
{
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        GenDraw.DrawRadiusRing(target.Cell, 8.7f);

        GenDraw.DrawRadiusRing(target.Cell, 4f, Color.red);
        GenDraw.DrawRadiusRing(target.Cell, 7.3f, Color.yellow);
        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }
}

public class CompProperties_HammerLux_CompAbilityEffect : CompProperties_AbilityEffect
{
    public CompProperties_HammerLux_CompAbilityEffect()
    {
        compClass = typeof(HammerLux_CompAbilityEffect);
    }
}
