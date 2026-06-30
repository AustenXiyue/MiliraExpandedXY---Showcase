using System.Collections.Generic;
using System.Linq;
using Milira;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Abilities;

[StaticConstructorOnStartup]
public class BladeIII_LuxPlume_PawnFlyer : FlyStrike_LuxPlume
{
    internal float cachedAngle = 0f;

    protected override void RebuildFlyStrikeCurves()
    {
        base.RebuildFlyStrikeCurves();
        EasedInterpCurve linearInterpCurve2 = new EasedInterpCurve();
        linearInterpCurve2.AddPoint(0f, 0f);
        linearInterpCurve2.AddPoint(stage3ReachedVertex, 0f);
        linearInterpCurve2.AddPoint(stage4StartLanding, 0.99f);
        GroundPosPercentageCurve = linearInterpCurve2.Evaluate;
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        base.DrawAt(drawLoc, flip);
        if (drawContainedThing)
        {
            float aimAngle =
                flightProgress < stage3ReachedVertex ? 180f
                : direction.AngleFlat() > 0f && direction.AngleFlat() < 180f
                    ? 45f
                        + Mathf.Clamp01(
                            (flightProgress - stage5AlittleBitBeforeLanding)
                                / (1f - stage5AlittleBitBeforeLanding)
                        ) * 90f
                : 315f
                    - Mathf.Clamp01(
                        (flightProgress - stage5AlittleBitBeforeLanding)
                            / (1f - stage5AlittleBitBeforeLanding)
                    ) * 90f;
            ;

            cachedAngle = flightProgress < 0.999f ? aimAngle : cachedAngle;

            WeaponEffect(drawLoc, cachedAngle);
        }
    }

    internal virtual void WeaponEffect(Vector3 drawLoc, float aimAngle)
    {
        float num = aimAngle % 360f;
        Mesh mesh = aimAngle > 0f && aimAngle < 180f ? MeshPool.plane10 : MeshPool.plane10Flip;
        drawLoc.y = AltitudeLayer.PawnUnused.AltitudeFor();
        Matrix4x4 matrix = Matrix4x4.TRS(
            s: new Vector3(4f, 0f, 12f),
            pos: drawLoc,
            q: Quaternion.AngleAxis(num, Vector3.up)
        );
        Graphics.DrawMesh(mesh, matrix, MaterialLib.weaponKatanaMaterial, 0);
    }

    internal override void LandingEffects()
    {
        List<Thing> ignoreList = MEXY_Utilities
            .GetMapPawns(
                Map,
                FlyingPawn.Faction,
                includeSameFaction: true,
                includeAlly: true,
                includeHostile: false,
                includeNeutral: false
            )
            .Cast<Thing>()
            .ToList();
        ignoreList.Add(FlyingPawn);

        base.LandingEffects();
    }

    internal override void DrawEffectSymbol()
    {
        base.DrawEffectSymbol();
        var weaponMatrix = Matrix4x4.TRS(
            effectSymbolLoc,
            Quaternion.identity,
            new Vector3(effectSymbolSize, 0f, effectSymbolSize)
        );
        Graphics.DrawMesh(
            MeshPool.plane10,
            weaponMatrix,
            MaterialLib.effectBladeMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
