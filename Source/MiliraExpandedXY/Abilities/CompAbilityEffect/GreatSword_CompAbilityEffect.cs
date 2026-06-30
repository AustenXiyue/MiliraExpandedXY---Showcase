using System.Collections.Generic;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class GreatSword_CompAbilityEffect : CompAbilityEffect
{
    private ThingDef gsDef => Defof_MEXY.MEXY_GREATSWORD_Bullet;
    private CustomProjectile_ModExtension ext =>
        gsDef.GetModExtension<CustomProjectile_ModExtension>();

    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
    }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        Vector3 origin3D = parent.pawn.Position.ToVector3Shifted();
        Vector3 dest3D = target.Cell.ToVector3Shifted();

        int interval = ext.multiExplodeInterval;
        int count = ext.multiExplodeCount;

        Vector3 flatDir = (dest3D - origin3D).Yto0().normalized;
        Vector3 tipPos = origin3D - flatDir * 10f;
        Vector3 baseCtr = tipPos - flatDir * 7f;
        Vector3 perp = new(-flatDir.z, 0f, flatDir.x);
        
        List<Vector3> points = new() { tipPos, baseCtr + perp * 3.5f, baseCtr - perp * 3.5f };
        List<Vector3> offsets = new();
        foreach (var p in points)
            offsets.Add(p - tipPos);

        float distance = (dest3D - tipPos).Yto0().magnitude;
        int speedTicks = Mathf.Max(1, Mathf.RoundToInt(distance / gsDef.projectile.SpeedTilesPerTick));

        float baseRadius = gsDef.projectile.explosionRadius;
        float decayPct = ext.multiExplodeRangeDecayPercent;
        for (int e = 0; e < count; e++)
        {
            int ticksToImpact = 0 - interval * e;
            float prog = 1f - ticksToImpact / (float)speedTicks;
            float thisR = baseRadius * (1f - decayPct * e);

            Vector3 flatMove = (dest3D - tipPos).Yto0() * prog;
            Vector3 effPos = tipPos + flatMove;
            
            foreach (var off in offsets)
            {
                Vector3 center3D = effPos + off;
                IntVec3 cell = center3D.ToIntVec3();
                GenDraw.DrawRadiusRing(cell, thisR);
                GenDraw.DrawTargetHighlightWithLayer(cell.ToVector3Shifted(), AltitudeLayer.MetaOverlays);
            }
        }
    }

    public override bool AICanTargetNow(LocalTargetInfo target) => false;
}

public class CompProperties_GreatSword_CompAbilityEffect : CompProperties_AbilityEffect
{
    public CompProperties_GreatSword_CompAbilityEffect() =>
        compClass = typeof(GreatSword_CompAbilityEffect);
}
