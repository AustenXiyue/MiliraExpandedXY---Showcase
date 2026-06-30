using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal static class DroneAnchorUtility
{
    public static Vector3 PickRandomOffsetInRing(float minRadius = 0f, float maxRadius = 2f)
    {
        ResolveRadiusRange(minRadius, maxRadius, out float min, out float max);
        float angle = Rand.Range(0f, Mathf.PI * 2f);
        float radius = Rand.Range(min, max);
        return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
    }

    public static Vector3 ClampOffsetToRing(Vector3 offset, float minRadius = 0f, float maxRadius = 2f)
    {
        ResolveRadiusRange(minRadius, maxRadius, out float min, out float max);
        offset.y = 0f;
        float sqrMagnitude = offset.sqrMagnitude;
        if (sqrMagnitude <= 0.0001f)
        {
            return PickRandomOffsetInRing(min, min);
        }

        float radius = Mathf.Sqrt(sqrMagnitude);
        float clampedRadius = Mathf.Clamp(radius, min, max);
        return offset * (clampedRadius / radius);
    }

    public static Vector3 ResolveAnchorPos(Vector3 targetPos, Vector3 offset)
    {
        Vector3 anchorPos = targetPos + offset;
        anchorPos.y = 0f;
        return anchorPos;
    }

    private static void ResolveRadiusRange(float minRadius, float maxRadius, out float min, out float max)
    {
        min = Mathf.Max(0f, Mathf.Min(minRadius, maxRadius));
        max = Mathf.Max(min, Mathf.Max(minRadius, maxRadius));
    }
}
