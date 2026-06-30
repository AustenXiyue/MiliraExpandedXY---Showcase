using System.Collections.Generic;
using MiliraExpandedXY.Library;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Path;

/// <summary>
/// <see cref="PierceLinePlanner"/> 的 partial 扩展：地图边界 margin、Detour 接入等几何辅助。
/// </summary>
public static partial class PierceLinePlanner
{
    public static bool TryGetMarginPointAlongRay(
        Vector3 origin,
        Vector3 directionUnitXZ,
        Map map,
        float marginCells,
        float maxDistanceAlongRay,
        out Vector3 hit
    )
    {
        hit = default;
        if (map == null)
        {
            return false;
        }
        directionUnitXZ.y = 0f;
        if (directionUnitXZ.sqrMagnitude < 1e-8f)
        {
            return false;
        }
        directionUnitXZ.Normalize();
        origin.y = 0f;

        if (!MapBoundsUtility.TryGetInnerPlayBounds(map, marginCells, out float minX, out float maxX, out float minZ, out float maxZ))
        {
            hit = MapBoundsUtility.ClampWorldToInnerPlayBounds(origin, map, marginCells);
            return true;
        }

        float ox = origin.x;
        float oz = origin.z;
        float dx = directionUnitXZ.x;
        float dz = directionUnitXZ.z;
        float t0 = 0f;
        float t1 = float.PositiveInfinity;

        if (Mathf.Abs(dx) < 1e-6f)
        {
            if (ox < minX || ox > maxX)
            {
                return false;
            }
        }
        else
        {
            float inv = 1f / dx;
            float tx1 = (minX - ox) * inv;
            float tx2 = (maxX - ox) * inv;
            if (tx1 > tx2)
            {
                float tmp = tx1;
                tx1 = tx2;
                tx2 = tmp;
            }
            t0 = Mathf.Max(t0, tx1);
            t1 = Mathf.Min(t1, tx2);
        }

        if (Mathf.Abs(dz) < 1e-6f)
        {
            if (oz < minZ || oz > maxZ)
            {
                return false;
            }
        }
        else
        {
            float inv = 1f / dz;
            float tz1 = (minZ - oz) * inv;
            float tz2 = (maxZ - oz) * inv;
            if (tz1 > tz2)
            {
                float tmp = tz1;
                tz1 = tz2;
                tz2 = tmp;
            }
            t0 = Mathf.Max(t0, tz1);
            t1 = Mathf.Min(t1, tz2);
        }

        if (t0 > t1 || t1 < 0f)
        {
            return false;
        }
        float tf = Mathf.Min(t1, Mathf.Max(0f, maxDistanceAlongRay));
        tf = Mathf.Clamp(tf, t0, t1);
        hit = origin + (directionUnitXZ * tf);
        hit.y = 0f;
        hit = MapBoundsUtility.ClampWorldToInnerPlayBounds(hit, map, marginCells);
        return true;
    }

}
