using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class LuxPlumeSlash_CompAbilityEffect : CompAbilityEffect
{
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        //GenDraw.DrawRadiusRing(parent.pawn.Position, 8f);

        float dirAngle =
            target.Thing != null
                ? (target.Thing.DrawPos - parent.pawn.Position.ToVector3Shifted()).AngleFlat()
                : (
                    target.Cell.ToVector3Shifted() - parent.pawn.Position.ToVector3Shifted()
                ).AngleFlat();

        GenDraw_MEXY.DrawArcHighlight(
            parent.pawn.Map,
            parent.pawn.Position,
            dirAngle + 90f,
            8f,
            170f,
            Color.yellow
        );
        GenDraw_MEXY.DrawArcHighlight(
            parent.pawn.Map,
            parent.pawn.Position,
            dirAngle - 90f,
            8f,
            170f,
            Color.red
        );
        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }
}

public class CompProperties_LuxPlumeSlash_CompAbilityEffect : CompProperties_AbilityEffect
{
    public CompProperties_LuxPlumeSlash_CompAbilityEffect()
    {
        compClass = typeof(LuxPlumeSlash_CompAbilityEffect);
    }
}
