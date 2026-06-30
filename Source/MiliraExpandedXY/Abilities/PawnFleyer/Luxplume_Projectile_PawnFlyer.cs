using System;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Linq;
using AncotLibrary;
using Milira;
using MiliraExpandedXY.Effects;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities;

[StaticConstructorOnStartup]
public class Luxplume_Projectile_PawnFlyer : MoteProjectileLaunch_PawnFlyer
{
    internal override void MoteLaunch()
    {
        int launchNum = IntValue("flyer_NumProjectiles", 12);
        int range = 40;

        // 先算出方向枚举
        var dirEnum = DirectionUtils.GetDirection(direction);

        // 根据方向决定插值区间 [min,max]
        float min,
            max;
        switch (dirEnum)
        {
            case QuadDirection.Left:
                min = 0f;
                max = range;
                break;
            case QuadDirection.Right:
                min = -range;
                max = 0f;
                break;
            default: // Up 或 Down
                min = -range;
                max = range;
                break;
        }

        for (int i = 0; i < launchNum; i++)
        {
            var projectile = (Projectile)
                GenSpawn.Spawn(Defof_MEXY.MEXY_LandToSky_Feather, Position, Map);
            projectile.Launch(
                FlyingPawn,
                effectivePos,
                target,
                target,
                ProjectileHitFlags.IntendedTarget
            );

            if (projectile is LandToSky_Main_Projectile skyfeller)
            {
                // 归一化参数 t ∈ [0,1]
                float t = (launchNum > 1) ? (float)i / (launchNum - 1) : 0.5f;

                // 在 [min,max] 插值并取整
                float interpolated = Mathf.Lerp(min, max, t);
                skyfeller.backValue = Mathf.RoundToInt(interpolated);
            }
        }
        Defof_MEXY.MEXY_LaunchFeather.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
    }

    internal override void DrawEffectSymbol()
    {
        base.DrawEffectSymbol();

        Vector3 meshScale = new Vector3(effectSymbolSize, 0f, effectSymbolSize);
        var cradleMatrix = Matrix4x4.TRS(effectSymbolLoc, Quaternion.identity, meshScale * 2f);
        Graphics.DrawMesh(
            MeshPool.plane10,
            cradleMatrix,
            MaterialLib.effectCradkleMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
