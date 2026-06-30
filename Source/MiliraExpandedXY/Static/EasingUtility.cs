using System;
using UnityEngine;

namespace MiliraExpandedXY;

internal static class EasingUtility
{
    internal static float Linear(float t) => t;

    internal static float EaseInQuad(float t) => Mathf.Pow(t, 2f);

    internal static float EaseOutQuad(float t) => 1f - Mathf.Pow(1f - t, 2f);

    internal static float EaseInOutQuad(float t) =>
        t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;

    internal static float EaseInQuadFast(float t)
    {
        t = Mathf.Clamp01(t * 3f);
        return Mathf.Pow(t, 2f);
    }

    internal static float InterpolateWithPivotEase(
        float progress, 
        float valueStart, 
        float valuePivot, 
        float valueEnd, 
        Func<float, float> easePrepare, 
        Func<float, float> easeMain,
        float rangeStart = 0f,
        float rangeEnd = 1f, 
        float prepareRatio = 0.2f
    )
    {
        float t = Mathf.InverseLerp(rangeStart, rangeEnd, progress);
        t = Mathf.Clamp01(t);

        if (t < prepareRatio)
        {
            float tPrepare = t / prepareRatio;
            float easedPrepare = easePrepare(tPrepare);
            return Mathf.Lerp(valueStart, valuePivot, easedPrepare);
        }
        else
        {
            float tMain = (t - prepareRatio) / (1f - prepareRatio);
            float easedMain = easeMain(tMain);
            return Mathf.Lerp(valuePivot, valueEnd, easedMain);
        }
    }
}
