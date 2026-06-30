using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class LuxPlumeMove_CompAbilityEffect : CompAbilityEffect
{
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }
}

public class CompProperties_LuxPlumeMove_CompAbilityEffect : CompProperties_AbilityEffect
{
    public CompProperties_LuxPlumeMove_CompAbilityEffect()
    {
        compClass = typeof(LuxPlumeMove_CompAbilityEffect);
    }
}
