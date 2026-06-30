using RimWorld;
using Verse;

namespace MiliraExpandedXY;

internal static class SettingsKeyUtility
{
    // --- key composition ---
    internal static string Compose(Def def, string fieldId)
    {
        var ext = def?.GetModExtension<MEXY_SettingsNodeExtension>();
        var stableKey = ext?.stableKey;
        if (stableKey.NullOrEmpty())
        {
            stableKey = def?.defName ?? "MEXY_MISSING_DEF";
        }
        return Compose(stableKey, fieldId);
    }

    internal static string Compose(string stableKey, string fieldId)
    {
        if (stableKey.NullOrEmpty())
        {
            stableKey = "MEXY_MISSING_DEF";
        }

        if (fieldId.NullOrEmpty())
        {
            return stableKey;
        }

        return $"{stableKey}.{fieldId}";
    }

    // --- typed getters: def + fieldId ---
    internal static bool GetBool(MEXY_ModSetting settings, Def def, string fieldId, bool fallback = false) =>
        settings.GetBool(Compose(def, fieldId), fallback);

    internal static int GetInt(
        MEXY_ModSetting settings,
        Def def,
        string fieldId,
        int fallback = 0,
        bool clamp = true
    ) => settings.GetInt(Compose(def, fieldId), fallback, clampToSchemaMinMax: clamp);

    internal static float GetFloat(
        MEXY_ModSetting settings,
        Def def,
        string fieldId,
        float fallback = 0f,
        bool clamp = true
    ) => settings.GetFloat(Compose(def, fieldId), fallback, clampToSchemaMinMax: clamp);

    internal static float GetPercent01(MEXY_ModSetting settings, Def def, string fieldId, float fallback01 = 0f) =>
        settings.GetPercent01(Compose(def, fieldId), fallback01);

    internal static FloatRange GetFloatRange(
        MEXY_ModSetting settings,
        Def def,
        string fieldId,
        FloatRange fallback = default
    ) => settings.GetFloatRange(Compose(def, fieldId), fallback);

    internal static IntRange GetIntRange(
        MEXY_ModSetting settings,
        Def def,
        string fieldId,
        IntRange fallback = default
    ) => settings.GetIntRange(Compose(def, fieldId), fallback);

    internal static string GetString(
        MEXY_ModSetting settings,
        Def def,
        string fieldId,
        string fallback = null
    ) => settings.GetString(Compose(def, fieldId), fallback);

    // --- typed getters: stableKey + fieldId ---
    internal static bool GetBool(MEXY_ModSetting settings, string stableKey, string fieldId, bool fallback = false) =>
        settings.GetBool(Compose(stableKey, fieldId), fallback);

    internal static int GetInt(
        MEXY_ModSetting settings,
        string stableKey,
        string fieldId,
        int fallback = 0,
        bool clamp = true
    ) => settings.GetInt(Compose(stableKey, fieldId), fallback, clampToSchemaMinMax: clamp);

    internal static float GetFloat(
        MEXY_ModSetting settings,
        string stableKey,
        string fieldId,
        float fallback = 0f,
        bool clamp = true
    ) => settings.GetFloat(Compose(stableKey, fieldId), fallback, clampToSchemaMinMax: clamp);

    internal static float GetPercent01(
        MEXY_ModSetting settings,
        string stableKey,
        string fieldId,
        float fallback01 = 0f
    ) => settings.GetPercent01(Compose(stableKey, fieldId), fallback01);

    internal static FloatRange GetFloatRange(
        MEXY_ModSetting settings,
        string stableKey,
        string fieldId,
        FloatRange fallback = default
    ) => settings.GetFloatRange(Compose(stableKey, fieldId), fallback);

    internal static IntRange GetIntRange(
        MEXY_ModSetting settings,
        string stableKey,
        string fieldId,
        IntRange fallback = default
    ) => settings.GetIntRange(Compose(stableKey, fieldId), fallback);

    internal static string GetString(
        MEXY_ModSetting settings,
        string stableKey,
        string fieldId,
        string fallback = null
    ) => settings.GetString(Compose(stableKey, fieldId), fallback);
}
