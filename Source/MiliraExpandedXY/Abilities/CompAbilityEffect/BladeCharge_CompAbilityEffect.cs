using System;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY
{
    public class BladeCharge_CompAbilityEffect : CompAbilityEffect
    {

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            List<IntVec3> visitedCell = GenDraw_MEXY.DrawLineRangeOptimized(
                parent.pawn.Position.ToVector3Shifted(),
                target.CenterVector3,
                1.9f,
                parent.pawn.Map
            );
            GenDraw.DrawFieldEdges(visitedCell, Color.red);
            GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
        }

    }

    public class CompProperties_BladeCharge_CompAbilityEffect : CompProperties_AbilityEffect
    {
        public CompProperties_BladeCharge_CompAbilityEffect()
        {
            compClass = typeof(BladeCharge_CompAbilityEffect);
        }
    }
}
