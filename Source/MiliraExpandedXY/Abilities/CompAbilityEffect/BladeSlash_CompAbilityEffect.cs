using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class BladeSlash_CompAbilityEffect : CompAbilityEffect
{
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        Vector3 direction = (target.Cell - parent.pawn.Position).ToVector3().normalized;
        GenDraw_MEXY.DrawArcHighlight(
            parent.pawn.Map,
            parent.pawn.Position,
            direction.AngleFlat(),
            11f,
            170f,
            Color.red
        );
        GenDraw.DrawRadiusRing(parent.pawn.Position, 11f, Color.white);
        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }
}

public class CompProperties_BladeSlash_CompAbilityEffect : CompProperties_AbilityEffect
{
    public CompProperties_BladeSlash_CompAbilityEffect()
    {
        compClass = typeof(BladeSlash_CompAbilityEffect);
    }
}
