using System;
using System.Collections.Generic;
using System.Globalization;
using Verse;

namespace MiliraExpandedXY.Drone.Decision;

public static class DecisionParams
{
    public static bool TryGet(this IReadOnlyDictionary<string, string> p, string key, out string value)
    {
        if (p == null)
        {
            value = null;
            return false;
        }

        return p.TryGetValue(key, out value) && !string.IsNullOrWhiteSpace(value);
    }

    public static int GetInt(
        this IReadOnlyDictionary<string, string> p,
        string behaviorId,
        string key,
        int defaultValue
    )
    {
        if (!p.TryGet(key, out string raw))
        {
            return defaultValue;
        }

        if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
        {
            return v;
        }

        return defaultValue;
    }

    public static float GetFloat(
        this IReadOnlyDictionary<string, string> p,
        string behaviorId,
        string key,
        float defaultValue
    )
    {
        if (!p.TryGet(key, out string raw))
        {
            return defaultValue;
        }

        if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
        {
            return v;
        }

        return defaultValue;
    }

    public static bool GetBool(
        this IReadOnlyDictionary<string, string> p,
        string behaviorId,
        string key,
        bool defaultValue
    )
    {
        if (!p.TryGet(key, out string raw))
        {
            return defaultValue;
        }

        if (bool.TryParse(raw, out bool v))
        {
            return v;
        }

        return defaultValue;
    }

    public static TEnum GetEnum<TEnum>(
        this IReadOnlyDictionary<string, string> p,
        string behaviorId,
        string key,
        TEnum defaultValue
    )
        where TEnum : struct
    {
        if (!p.TryGet(key, out string raw))
        {
            return defaultValue;
        }

        if (Enum.TryParse(raw, ignoreCase: true, out TEnum v))
        {
            return v;
        }

        return defaultValue;
    }
}

