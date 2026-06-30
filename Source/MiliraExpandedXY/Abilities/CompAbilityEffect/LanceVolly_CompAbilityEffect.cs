using System;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY
{
    public class LanceVolly_CompAbilityEffect : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            Vector3 destPos = target.CenterVector3;

            // 模拟初始化：和 PawnFlyer 一致
            int lanceCount = 16;
            float lanceRadius = 37.5f;

            // 1. 计算所有长矛的起点
            var lances = new List<Vector3>();
            for (int i = 0; i < lanceCount; i++)
            {
                float angle = 360f / lanceCount * i;
                Vector3 offset =
                    new Vector3(
                        Mathf.Cos(angle * Mathf.Deg2Rad),
                        0f,
                        Mathf.Sin(angle * Mathf.Deg2Rad)
                    ) * lanceRadius;
                lances.Add(destPos + offset);
            }

            // 2. 对每根长矛调用静态高亮
            for (int i = 0; i < lanceCount; i++)
            {
                float colorValue = 1f / lanceCount * i;
                Color color = new(1f, 1f, colorValue, 1f);
                List<IntVec3> visitedCell = GenDraw_MEXY.DrawLineRangeOptimized(
                    lances[i],
                    destPos,
                    1.95f,
                    parent.pawn.Map
                );
                GenDraw.DrawFieldEdges(visitedCell, color);
            }

            // 3. 再画一次半径环
            GenDraw.DrawRadiusRing(target.Cell, 6f, Color.red);
        }
    }

    public class CompProperties_LanceVolly_CompAbilityEffect : CompProperties_AbilityEffect
    {
        public CompProperties_LanceVolly_CompAbilityEffect()
        {
            compClass = typeof(LanceVolly_CompAbilityEffect);
        }
    }
}
