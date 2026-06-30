using System;
using UnityEngine;

namespace MiliraExpandedXY;

internal static class DiminishingUtility
{
    internal static double Compute(double rawValue, double baseValue = 1.0, double maxIncrease = 1.0, double halfPoint = 2.0, double minValue = 0.0)
    {
        if (rawValue <= 1.0)
        {
            return rawValue;
        }

        double k = Math.Log(2) / (halfPoint - 1.0);
        double increase = maxIncrease * (1 - Math.Exp(-k * (rawValue - 1.0)));
        return baseValue + increase;
    }

    internal static float ComputeBoundedEfficiencyMultiplier(float loadRatio)
    {
        if (loadRatio <= 0f)
        {
            return 0.5f;
        }

        if (loadRatio < 1f)
        {
            return 0.5f + 0.5f * Mathf.Sqrt(loadRatio);
        }

        return 2f - 1f / loadRatio;
    }
}
