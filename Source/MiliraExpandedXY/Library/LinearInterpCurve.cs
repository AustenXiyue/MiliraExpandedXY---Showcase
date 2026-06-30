using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiliraExpandedXY.Library;

internal class EasedKeyPoint
{
    internal float time;
    internal float value;
    internal Func<float, float> ease;

    internal EasedKeyPoint(float time, float value, Func<float, float> ease)
    {
        this.time = time;
        this.value = value;
        this.ease = ease ?? Linear;
    }

    internal static float Linear(float t) => t;
}

internal class EasedInterpCurve
{
    private readonly List<EasedKeyPoint> points = new();

    internal void AddPoint(float time, float value, Func<float, float> ease = null)
    {
        points.Add(new EasedKeyPoint(time, value, ease));
        points.Sort((a, b) => a.time.CompareTo(b.time));
    }

    internal void AddPoints(IEnumerable<EasedKeyPoint> newPoints)
    {
        points.AddRange(newPoints);
        points.Sort((a, b) => a.time.CompareTo(b.time));
    }

    internal void Clear()
    {
        points.Clear();
    }

    internal float Evaluate(float t)
    {
        if (points.Count == 0)
            return 0f;
        if (t <= points[0].time)
            return points[0].value;
        if (t >= points[points.Count - 1].time)
            return points[points.Count - 1].value;

        for (int i = 0; i < points.Count - 1; i++)
        {
            var p1 = points[i];
            var p2 = points[i + 1];
            if (t >= p1.time && t <= p2.time)
            {
                float rawT = (t - p1.time) / (p2.time - p1.time);
                float easedT = p1.ease?.Invoke(rawT) ?? rawT;
                return Mathf.Lerp(p1.value, p2.value, easedT);
            }
        }

        return 0f;
    }
}

internal class LinearInterpCurve
{
    private readonly List<Vector2> points = new();

    internal void AddPoint(float time, float value)
    {
        points.Add(new Vector2(time, value));
        points.Sort((a, b) => a.x.CompareTo(b.x));
    }

    internal void AddPoints(IEnumerable<Vector2> newPoints)
    {
        points.AddRange(newPoints);
        points.Sort((a, b) => a.x.CompareTo(b.x));
    }

    internal void Clear()
    {
        points.Clear();
    }

    internal float Evaluate(float t)
    {
        if (points.Count == 0)
            return 0f;
        if (t <= points[0].x)
            return points[0].y;
        if (t >= points[points.Count - 1].x)
            return points[points.Count - 1].y;

        for (int i = 0; i < points.Count - 1; i++)
        {
            var p1 = points[i];
            var p2 = points[i + 1];
            if (t >= p1.x && t <= p2.x)
            {
                float percent = (t - p1.x) / (p2.x - p1.x);
                return Mathf.Lerp(p1.y, p2.y, percent);
            }
        }

        return 0f;
    }
}
