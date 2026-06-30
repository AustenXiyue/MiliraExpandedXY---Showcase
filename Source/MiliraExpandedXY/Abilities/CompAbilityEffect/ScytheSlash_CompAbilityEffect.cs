using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class ScytheSlash_CompAbilityEffect : CompAbilityEffect
{
    private float maxRadius = 16f;
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        GenDraw_MEXY.DrawArcHighlight(parent.pawn, target.Cell, maxRadius, 170f);
        GenDraw.DrawRadiusRing(parent.pawn.Position, maxRadius, Color.yellow);
        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }
}

public class CompProperties_ScytheSlash_CompAbilityEffect : CompProperties_AbilityEffect
{

    public CompProperties_ScytheSlash_CompAbilityEffect()
    {
        compClass = typeof(ScytheSlash_CompAbilityEffect);
    }
}
