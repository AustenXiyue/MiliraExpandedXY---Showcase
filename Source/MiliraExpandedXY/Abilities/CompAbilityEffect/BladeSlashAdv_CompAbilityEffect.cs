using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class BladeSlashAdv_CompAbilityEffect : CompAbilityEffect
{
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        Vector3 direction = (target.Cell - parent.pawn.Position).ToVector3().normalized;
        Vector3 tipPos = parent.pawn.Position.ToVector3Shifted() - direction * 2f;
        GenDraw_MEXY.DrawArcHighlight(
            parent.pawn.Map,
            tipPos.ToIntVec3(),
            direction.AngleFlat(),
            15f,
            180f,
            Color.yellow
        );
        GenDraw_MEXY.DrawArcHighlight(
            parent.pawn.Map,
            tipPos.ToIntVec3(),
            direction.AngleFlat(),
            10f,
            170f,
            Color.red  
        );
        GenDraw.DrawRadiusRing(tipPos.ToIntVec3(), 15f, Color.white);
        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
        GenDraw.DrawTargetHighlightWithLayer(tipPos.ToIntVec3().ToVector3Shifted(), AltitudeLayer.MetaOverlays);
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }
}

public class CompProperties_BladeSlashAdv_CompAbilityEffect : CompProperties_AbilityEffect
{

    public CompProperties_BladeSlashAdv_CompAbilityEffect()
    {
        compClass = typeof(BladeSlashAdv_CompAbilityEffect);
    }
}
