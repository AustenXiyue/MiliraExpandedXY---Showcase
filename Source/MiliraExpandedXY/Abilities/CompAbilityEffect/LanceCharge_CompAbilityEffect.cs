using System;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY
{
    public class LanceCharge_CompAbilityEffect : CompAbilityEffect
    {
        private static readonly Dictionary<int, List<IntVec3>> _circleCache = new();

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            Vector3 startVec = this.parent.pawn.DrawPos;
            Vector3 destPos = target.CenterVector3;

            List<IntVec3> cells = new();

            var mainInfo = GenerateMain(startVec, destPos);
            var mainCells = GenDraw_MEXY.DrawLineRangeOptimized(
                mainInfo.PivotPos,
                mainInfo.EndPos,
                mainInfo.Radius,
                this.parent.pawn.Map
            );
            cells.AddRange(mainCells);

            var subs = GenerateSubs(startVec, destPos, 12);
            foreach (var info in subs)
            {
                var subCells = GenDraw_MEXY.DrawLineRangeOptimized(
                    info.PivotPos,
                    info.EndPos,
                    info.Radius,
                    this.parent.pawn.Map
                );
                cells.AddRange(subCells);
            }
            GenDraw.DrawFieldEdges(cells);
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => false;

        public static TrajectoryPreviewInfo GenerateMain(Vector3 start, Vector3 dest)
        {
            float pivotRatio = -0.2f;
            float endRatio = 1f;
            Vector3 dir = dest - start;
            return new TrajectoryPreviewInfo(
                start + dir * pivotRatio,
                start + dir * endRatio,
                2.9f
            );
        }

        public static List<TrajectoryPreviewInfo> GenerateSubs(
            Vector3 start,
            Vector3 dest,
            int subWeaponCountRaw
        )
        {
            var list = new List<TrajectoryPreviewInfo>();
            int count = Mathf.FloorToInt(subWeaponCountRaw / 2f) * 2;
            if (count == 0)
                return list;

            int groupCount = count / 2;
            float groupDistance = 1f;

            for (int g = 0; g < groupCount; g++)
            {
                int groupNum = g + 1;
                float distance = groupDistance * groupNum;

                float pivot,
                    valueEnd,
                    fadeOutRatio;
                if (groupCount >= 5)
                {
                    pivot = -0.3f / groupCount * groupNum;
                    valueEnd = 1.3f - 0.3f / groupCount * groupNum;
                    fadeOutRatio = 0.6f + 0.3f / groupCount * groupNum;
                }
                else
                {
                    pivot = -0.05f * groupNum;
                    valueEnd = 1.2f - 0.05f * groupNum;
                    fadeOutRatio = 0.6f + 0.05f * groupNum;
                }

                Vector3 OffsetL(Vector3 s, Vector3 d)
                {
                    Vector3 fwd = (d - s).normalized;
                    Vector3 right = Vector3.Cross(Vector3.up, fwd);
                    return -right * distance;
                }

                Vector3 OffsetR(Vector3 s, Vector3 d)
                {
                    Vector3 fwd = (d - s).normalized;
                    Vector3 right = Vector3.Cross(Vector3.up, fwd);
                    return right * distance;
                }

                foreach (var offsetCalc in new[] { OffsetL, OffsetR })
                {
                    Vector3 pivotPos = start + (dest - start) * pivot + offsetCalc(start, dest);
                    Vector3 endPos = start + (dest - start) * valueEnd + offsetCalc(start, dest);
                    list.Add(new TrajectoryPreviewInfo(pivotPos, endPos, 1.9f));
                }
            }

            return list;
        }
    }

    public class CompProperties_LanceCharge_CompAbilityEffect : CompProperties_AbilityEffect
    {
        public CompProperties_LanceCharge_CompAbilityEffect()
        {
            compClass = typeof(LanceCharge_CompAbilityEffect);
        }
    }

    public struct TrajectoryPreviewInfo
    {
        public Vector3 PivotPos;
        public Vector3 EndPos;
        public float Radius;

        public TrajectoryPreviewInfo(Vector3 pivot, Vector3 end, float radius)
        {
            PivotPos = pivot;
            EndPos = end;
            Radius = radius;
        }
    }
}
