using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Library;

internal static class MapBoundsUtility
{
    internal static bool TryGetInnerPlayBounds(
        Map map,
        float marginCells,
        out float minX,
        out float maxX,
        out float minZ,
        out float maxZ
    )
    {
        minX = maxX = minZ = maxZ = 0f;
        if (map == null)
        {
            return false;
        }

        int maxXi = map.Size.x - 2;
        int maxZi = map.Size.z - 2;
        minX = 1f + marginCells;
        maxX = maxXi - marginCells;
        minZ = 1f + marginCells;
        maxZ = maxZi - marginCells;
        if (minX > maxX)
        {
            minX = maxX = (1f + maxXi) * 0.5f;
        }

        if (minZ > maxZ)
        {
            minZ = maxZ = (1f + maxZi) * 0.5f;
        }

        return true;
    }

    internal static Vector3 ClampWorldToInnerPlayBounds(Vector3 pos, Map map, float marginCells = 0f)
    {
        if (!TryGetInnerPlayBounds(map, marginCells, out float minX, out float maxX, out float minZ, out float maxZ))
        {
            pos.y = 0f;
            return pos;
        }

        pos.x = Mathf.Clamp(pos.x, minX, maxX);
        pos.z = Mathf.Clamp(pos.z, minZ, maxZ);
        pos.y = 0f;
        return pos;
    }

    internal static Vector3 PointAlongRayInsideInnerPlayBounds(Vector3 origin, Vector3 direction, float distanceCells, Map map, float marginCells = 0f)
    {
        origin.y = 0f;
        direction.y = 0f;
        if (direction.sqrMagnitude < 1e-8f || distanceCells <= 0f)
        {
            return origin;
        }

        direction.Normalize();
        if (!TryGetInnerPlayBounds(map, marginCells, out float minX, out float maxX, out float minZ, out float maxZ))
        {
            return origin + direction * distanceCells;
        }

        float maxDistance = distanceCells;
        if (direction.x > 1e-5f)
        {
            maxDistance = Mathf.Min(maxDistance, Mathf.Max(0f, (maxX - origin.x) / direction.x));
        }
        else if (direction.x < -1e-5f)
        {
            maxDistance = Mathf.Min(maxDistance, Mathf.Max(0f, (minX - origin.x) / direction.x));
        }

        if (direction.z > 1e-5f)
        {
            maxDistance = Mathf.Min(maxDistance, Mathf.Max(0f, (maxZ - origin.z) / direction.z));
        }
        else if (direction.z < -1e-5f)
        {
            maxDistance = Mathf.Min(maxDistance, Mathf.Max(0f, (minZ - origin.z) / direction.z));
        }

        Vector3 result = origin + direction * maxDistance;
        result.y = 0f;
        return result;
    }

    internal static bool IsPointInsideInnerPlayBounds(
        Vector3 pos,
        Map map,
        float marginCells,
        float epsilon = 1e-3f
    )
    {
        return TryGetInnerPlayBounds(map, marginCells, out float minX, out float maxX, out float minZ, out float maxZ)
            && pos.x >= minX - epsilon
            && pos.x <= maxX + epsilon
            && pos.z >= minZ - epsilon
            && pos.z <= maxZ + epsilon;
    }

    internal static bool IsPointInsideBounds(
        Vector3 pos,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        float epsilon = 1e-3f
    )
    {
        return pos.x >= minX - epsilon
            && pos.x <= maxX + epsilon
            && pos.z >= minZ - epsilon
            && pos.z <= maxZ + epsilon;
    }

    internal static bool IsPolylineInsideInnerPlayBounds(
        List<Vector3> points,
        Map map,
        float marginCells,
        float epsilon = 1e-3f
    )
    {
        if (points == null
            || !TryGetInnerPlayBounds(map, marginCells, out float minX, out float maxX, out float minZ, out float maxZ))
        {
            return false;
        }

        foreach (Vector3 point in points)
        {
            if (!IsPointInsideBounds(point, minX, maxX, minZ, maxZ, epsilon))
            {
                return false;
            }
        }

        return true;
    }
}
