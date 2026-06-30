using System;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY
{
    public class BladeGravity_CompAbilityEffect : CompAbilityEffect
    {
        private const float ConeRadius = 21f;
        private const float GatherRadius = 13f;
        private const float ConeAngle = 180f;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            Vector3 direction = (target.Cell - parent.pawn.Position).ToVector3();
            if (direction.sqrMagnitude < 0.001f)
            {
                direction = parent.pawn.Rotation.FacingCell.ToVector3();
            }
            direction.Normalize();
            GenDraw_MEXY.DrawArcHighlight(
                parent.pawn.Map,
                parent.pawn.Position,
                direction.AngleFlat(),
                ConeRadius,
                ConeAngle,
                Color.yellow
            );
            GenDraw_MEXY.DrawArcHighlight(
                parent.pawn.Map,
                parent.pawn.Position,
                direction.AngleFlat(),
                GatherRadius,
                ConeAngle,
                Color.red
            );
            GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
        }

    }

    public class CompProperties_BladeGravity_CompAbilityEffect : CompProperties_AbilityEffect
    {
        public CompProperties_BladeGravity_CompAbilityEffect()
        {
            compClass = typeof(BladeGravity_CompAbilityEffect);
        }
    }
}
