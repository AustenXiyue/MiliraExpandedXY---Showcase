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
public class GreatSword_Projectile_PawnFlyer : MoteProjectileLaunch_PawnFlyer
{
    internal override void MoteCreation()
    {
        // —— 1. 计算“目标→施法者”这条射线的单位平面向量 ——
        Vector3 flatDir = (target.CenterVector3 - startVec).Yto0().normalized;

        // —— 2. 把角 A 放在这条线上，距离施法者 10 单位处 ——
        Vector3 tipPos =
            startVec
            - flatDir * 10f
            + new Vector3(0f, Defof_MEXY.MEXY_GREATSWORD_Bullet.Altitude, 0f);

        // —— 3. 定义三角形的“底边”中心和宽度 ——
        float backDistance = 7f;
        float baseWidth = 7f;
        Vector3 baseCenter = tipPos - flatDir * backDistance;

        // —— 4. 在平面上求垂直于 flatDir 的向量，用于两侧偏移 ——
        Vector3 perp = new Vector3(-flatDir.z, 0f, flatDir.x);

        // —— 5. 根据 projectileNum 计算需要的“行”数 ——
        //    行数 k 满足 k*(k+1)/2 ≥ projectileNum
        //int projectileNum = skillSetting?.projectileCount ?? 3;
        int projectileNum = IntValue("flyer_NumProjectiles", 3);
        int rows = Mathf.CeilToInt((Mathf.Sqrt(8f * projectileNum + 1f) - 1f) / 2f);

        // —— 6. 按行生成每个点 ——
        List<Vector3> points = new List<Vector3>(projectileNum);
        for (int row = 0; row < rows; row++)
        {
            // t 从 0（顶点行）到 1（底边行）
            float t = rows == 1 ? 0f : (float)row / (rows - 1);

            // 本行宽度：底边宽度按 t 线性缩放
            float w = baseWidth * t;

            // 本行中心：tipPos 到 baseCenter 按 t 插值
            Vector3 center = Vector3.Lerp(tipPos, baseCenter, t);

            // 两侧端点
            Vector3 leftEnd = center + perp * (w * 0.5f);
            Vector3 rightEnd = center - perp * (w * 0.5f);

            // 本行应插入的点数：row+1
            int countThisRow = row + 1;
            for (int i = 0; i < countThisRow; i++)
            {
                // 在 leftEnd→rightEnd 上按等分插值
                float u = countThisRow == 1 ? 0f : (float)i / (countThisRow - 1);
                Vector3 p = Vector3.Lerp(leftEnd, rightEnd, u);
                points.Add(p);

                if (points.Count >= projectileNum)
                    break;
            }
            if (points.Count >= projectileNum)
                break;
        }

        // —— 7. 发射 motes ——
        for (int i = 0; i < points.Count; i++)
        {
            ProjectileLauncher_Mote mote = (ProjectileLauncher_Mote)
                MEXY_Utilities.ForceMakeStaticMote(
                    startVec,
                    Map,
                    Defof_MEXY.MEXY_TEST_GS_CHARGE,
                    1f,
                    makeOffscreen: false,
                    0f
                );

            mote.forceExistForTicks =
                ticksFlightTime * (stage2StartRelease - stage1CreateMote)
                + ticksFlightTime * (1f - stage2StartRelease) / points.Count * (i + 1);
            mote.ignoreBaseEndOfLife = true;
            mote.projectile = Defof_MEXY.MEXY_GREATSWORD_Bullet;
            mote.caster = FlyingPawn;
            mote.target = target;
            mote.hitFlags = ProjectileHitFlags.IntendedTarget;
            mote.presetTargetOffset = points[i] - tipPos;
            mote.trackTargetPosition = true;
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
            MaterialLib.effectGreatSwordMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
