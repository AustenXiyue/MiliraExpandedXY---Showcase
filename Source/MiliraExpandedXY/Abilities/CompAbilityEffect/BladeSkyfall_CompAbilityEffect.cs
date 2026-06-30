using System;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY
{
    public class BladeSkyfall_CompAbilityEffect : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            GenDraw.DrawRadiusRing(target.Cell, 3f, Color.red);
            GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
        }
    }

    public class CompProperties_BladeSkyfall_CompAbilityEffect : CompProperties_AbilityEffect
    {
        public CompProperties_BladeSkyfall_CompAbilityEffect()
        {
            compClass = typeof(BladeSkyfall_CompAbilityEffect);
        }
    }
}
