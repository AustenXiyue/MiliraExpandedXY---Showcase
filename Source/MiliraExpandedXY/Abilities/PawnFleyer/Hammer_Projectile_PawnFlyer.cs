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
public class Hammer_Projectile_PawnFlyer : MoteProjectileLaunch_PawnFlyer
{
    internal override void MoteCreation()
    {
        // —— 1. 计算 tipPos ——
        Vector3 tipPos =
            startVec
            + new Vector3(0f, 0f, 10f)
            + new Vector3(0f, Defof_MEXY.MEXY_Hammer_Projectile.Altitude, 0f);

        // —— 2. 计算目标朝向平面向量和平面角度 ——
        Vector3 dirToTarget = (DestinationPos - startVec).Yto0().normalized;
        float baseAngle = dirToTarget.AngleFlat(); // 0° 对准 +Z

        // —— 3. 生成等边三角形的三个顶点 A(顶点)、B、C ——
        float sideLength = 7f;
        float radius = sideLength / Mathf.Sqrt(3f);
        Vector3[] verts = new Vector3[3];
        for (int i = 0; i < 3; i++)
        {
            float angleDeg = baseAngle + i * 120f;
            Vector3 offset = Quaternion.AngleAxis(angleDeg, Vector3.up) * Vector3.forward * radius;
            verts[i] = tipPos + offset;
        }
        Vector3 A = verts[0],
            B = verts[1],
            C = verts[2];

        // —— 4. 计算需要的行数 rows，使得 rows*(rows+1)/2 >= projectileNum ——
        int projectileNum = IntValue("flyer_NumProjectiles", 3);
        int rows = Mathf.CeilToInt((Mathf.Sqrt(8f * projectileNum + 1f) - 1f) / 2f);

        // —— 5. 按行插值生成分布点 ——
        var points = new List<Vector3>(projectileNum);
        for (int row = 0; row < rows && points.Count < projectileNum; row++)
        {
            float t = rows == 1 ? 0f : (float)row / (rows - 1); // 从顶点行 (t=0) 到底边行 (t=1)
            Vector3 leftEdge = Vector3.Lerp(A, B, t); // A→B 线上对应点
            Vector3 rightEdge = Vector3.Lerp(A, C, t); // A→C 线上对应点

            int countThisRow = row + 1; // 本行点数
            for (int i = 0; i < countThisRow && points.Count < projectileNum; i++)
            {
                float u = countThisRow == 1 ? 0f : (float)i / (countThisRow - 1);
                points.Add(Vector3.Lerp(leftEdge, rightEdge, u));
            }
        }

        // —— 6. 发射 motes ——
        for (int i = 0; i < points.Count; i++)
        {
            ProjectileLauncher_Mote mote = (ProjectileLauncher_Mote)
                MEXY_Utilities.ForceMakeStaticMote(
                    startVec,
                    Map,
                    Defof_MEXY.MEXY_TEST_Hammer_CHARGE,
                    1f,
                    makeOffscreen: false,
                    0f
                );

            mote.forceExistForTicks =
                ticksFlightTime * (stage2StartRelease - stage1CreateMote)
                + ticksFlightTime * (1f - stage2StartRelease) / points.Count * (i + 1);
            mote.ignoreBaseEndOfLife = true;
            mote.projectile = Defof_MEXY.MEXY_Hammer_Projectile;
            mote.caster = FlyingPawn;
            mote.target = target;
            mote.hitFlags = ProjectileHitFlags.IntendedTarget;
            mote.extraAngle =
                dirToTarget.AngleFlat() > 0f && dirToTarget.AngleFlat() < 180f ? -150f : 150f;
            mote.trackTargetPosition = true;
            mote.presetTargetOffset = points[i] - tipPos;
            mote.effectivePos = points[i];
            warmUpMotes.Add(mote);
        }
    }

    internal override void DrawEffectSymbol()
    {
        base.DrawEffectSymbol();
        var weaponMatrix = Matrix4x4.TRS(
            effectSymbolLoc,
            Quaternion.identity,
            new Vector3(effectSymbolSize * 1.5f, 0f, effectSymbolSize * 1.5f)
        );
        Graphics.DrawMesh(
            MeshPool.plane10,
            weaponMatrix,
            MaterialLib.effectHammerMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
