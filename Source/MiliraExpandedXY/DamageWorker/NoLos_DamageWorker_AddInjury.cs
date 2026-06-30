using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class NoLos_DamageWorker_AddInjury : DamageWorker_AddInjury
{
    List<IntVec3> openCellsLocal = new List<IntVec3>();
    List<IntVec3> adjWallCellsLocal = new List<IntVec3>();
    public override IEnumerable<IntVec3> ExplosionCellsToHit(IntVec3 center, Map map, float radius, IntVec3? needLOSToCell1 = null, IntVec3? needLOSToCell2 = null, FloatRange? affectedAngle = null)
    {

        openCellsLocal.Clear();
        adjWallCellsLocal.Clear();
        float num = affectedAngle?.min ?? 0f;
        float num2 = affectedAngle?.max ?? 0f;
        int num3 = GenRadial.NumCellsInRadius(radius);
        for (int i = 0; i < num3; i++)
        {
            IntVec3 intVec = center + GenRadial.RadialPattern[i];
            if (!intVec.InBounds(map))
            {
                continue;
            }

            if (affectedAngle.HasValue)
            {
                float lengthHorizontal = (intVec - center).LengthHorizontal;
                float num4 = lengthHorizontal / radius;
                if (!(lengthHorizontal > 0.5f))
                {
                    continue;
                }

                float num5 = Mathf.Atan2(-(intVec.z - center.z), intVec.x - center.x) * 57.29578f;
                float num6 = num;
                float num7 = num2;
                if (num5 - num6 < -0.5f * num4 || num5 - num7 > 0.5f * num4)
                {
                    continue;
                }
            }

            openCellsLocal.Add(intVec);
        }

        for (int j = 0; j < openCellsLocal.Count; j++)
        {
            IntVec3 intVec2 = openCellsLocal[j];
            if (!intVec2.Walkable(map))
            {
                continue;
            }

            for (int k = 0; k < 4; k++)
            {
                IntVec3 intVec3 = intVec2 + GenAdj.CardinalDirections[k];
                if (intVec3.InHorDistOf(center, radius) && intVec3.InBounds(map) && !intVec3.Standable(map) && intVec3.GetEdifice(map) != null && !openCellsLocal.Contains(intVec3) && !adjWallCellsLocal.Contains(intVec3))
                {
                    adjWallCellsLocal.Add(intVec3);
                }
            }
        }

        return openCellsLocal.Concat(adjWallCellsLocal);
    }
}