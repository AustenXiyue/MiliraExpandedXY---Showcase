using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Library;

internal static class CurveUtils
{
    internal static List<Vector3> GetCurvePoints(List<Vector3> controlPoints, float resolutionPerSegment = 10f)
    {
        List<Vector3> curvePoints = new();

        List<Vector3> points = new();

        points.AddRange(controlPoints);

        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector3 p0 = i == 0 ? points[i] : points[i - 1];
            Vector3 p1 = points[i];
            Vector3 p2 = points[i + 1];

            Vector3 p3 = i + 2 < points.Count ? points[i + 2] : points[i + 1];

            for (int j = 0; j < resolutionPerSegment; j++)
            {
                float t = j / resolutionPerSegment;
                Vector3 curvePoint = CatmullRom(p0, p1, p2, p3, t);
                curvePoints.Add(curvePoint);
            }
        }


        return curvePoints;
    }

    internal static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {

        float t2 = t * t;
        float t3 = t2 * t;


        float x = 0.5f * (2f * p1.x + (-p0.x + p2.x) * t +
                         (2f * p0.x - 5f * p1.x + 4f * p2.x - p3.x) * t2 +
                         (-p0.x + 3f * p1.x - 3f * p2.x + p3.x) * t3);


        float z = 0.5f * (2f * p1.z + (-p0.z + p2.z) * t +
                         (2f * p0.z - 5f * p1.z + 4f * p2.z - p3.z) * t2 +
                         (-p0.z + 3f * p1.z - 3f * p2.z + p3.z) * t3);

        return new Vector3(x, 0f, z);
    }



    internal static List<Vector3> GenerateSmoothCurve(
        Vector3 origin,
        Vector3 destination,
        int pointCount,
        float minCurvature,
        float maxCurvature,
        Vector3? currentForward = null)
    {
        List<Vector3> curvePoints = new List<Vector3>();

        Vector3 flatDirection = destination - origin;
        float distance = flatDirection.Yto0().magnitude;

        if (currentForward == null)
        {
            Vector3 midPoint = (origin + destination) / 2f;

            Vector3 normal = Vector3.Cross(flatDirection.normalized, Vector3.up).normalized;

            float directionSign = Random.value > 0.5f ? 1f : -1f;

            float curveAmount = Random.Range(minCurvature, maxCurvature);
            Vector3 controlPoint = midPoint + normal * directionSign * curveAmount;

            for (int i = 0; i <= pointCount; i++)
            {
                float t = i / (float)pointCount;
                Vector3 point = CalculateQuadraticBezierPoint(t, origin, controlPoint, destination);
                curvePoints.Add(point);
            }
            return curvePoints;
        }

        Vector3 forward = currentForward.Value.normalized;

        Vector3 controlPoint1 = origin + forward * Mathf.Clamp(distance / 2f, minCurvature, maxCurvature);

        Vector3 toDestination = (destination - origin).normalized;
        Vector3 controlPoint2 = destination - toDestination * Mathf.Clamp(distance / 2f, minCurvature, maxCurvature);

        for (int i = 0; i <= pointCount; i++)
        {
            float t = i / (float)pointCount;
            Vector3 point = CalculateCubicBezierPoint(t, origin, controlPoint1, controlPoint2, destination);
            curvePoints.Add(point);
        }

        return curvePoints;
    }

    private static Vector3 CalculateQuadraticBezierPoint(float t, Vector3 p0, Vector3 p1, Vector3 p2)
    {
        float u = 1f - t;
        return u * u * p0 + 2f * u * t * p1 + t * t * p2;
    }

    private static Vector3 CalculateCubicBezierPoint(float t, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
    {
        float u = 1f - t;
        float tt = t * t;
        float uu = u * u;

        return (uu * u) * p0
             + 3 * uu * t * p1
             + 3 * u * tt * p2
             + tt * t * p3;
    }
}

