using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class HammerProjectile_CompAbilityEffect : CompAbilityEffect
{
    private float Radius => Defof_MEXY.MEXY_Hammer_Projectile.projectile.explosionRadius;

    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        for (int i = 0; i < 3; i++)
        {
            Vector3 offset =
                Quaternion.AngleAxis(i * 120f, Vector3.up) * Vector3.forward * 7f / Mathf.Sqrt(3f) + target.CenterVector3;

            GenDraw.DrawRadiusRing(offset.ToIntVec3(), Radius);
            GenDraw.DrawTargetHighlightWithLayer(offset, AltitudeLayer.MetaOverlays);
        }
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }
}

public class CompProperties_HammerProjectile_CompAbilityEffect : CompProperties_AbilityEffect
{
    public CompProperties_HammerProjectile_CompAbilityEffect()
    {
        compClass = typeof(HammerProjectile_CompAbilityEffect);
    }
}
