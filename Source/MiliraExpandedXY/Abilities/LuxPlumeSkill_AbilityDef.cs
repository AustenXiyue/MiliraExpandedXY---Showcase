using System.Reflection;
using RimWorld;
using Verse;

namespace MiliraExpandedXY;

public class LuxPlumeSkill_AbilityDef : AbilityDef
{
    private MEXY_ModSetting Settings => MiliraExpandedXY.Instance.MEXY_ModSetting;

    public void OnModSettingsSaved()
    {
        // ✅ 直接读设置：你可以按 schema clamp / fallback
        float entropyGain =
            SettingsKeyUtility.GetFloat(Settings, this, "EntropyGain", fallback: 0f, clamp: true);
        float psyfocusCost = SettingsKeyUtility.GetFloat(
            Settings,
            this,
            "psyFocusConsumption",
            fallback: 0f,
            clamp: true
        );

        // ✅ 写回 statBases（和你原逻辑一致）
        SetOrAddStat(StatDefOf.Ability_EntropyGain, entropyGain);
        SetOrAddStat(StatDefOf.Ability_PsyfocusCost, psyfocusCost);

        // ✅ 清理缓存
        ClearPsyfocusCache();
    }

    private void SetOrAddStat(StatDef stat, float value)
    {
        statBases ??= new System.Collections.Generic.List<StatModifier>();

        var mod = statBases.FirstOrDefault(m => m.stat == stat);
        if (mod != null)
            mod.value = value;
        else
            statBases.Add(new StatModifier { stat = stat, value = value });
    }

    public void ClearPsyfocusCache()
    {
        var defType = typeof(AbilityDef);

        // 1. 清空 psyfocusCostPercent
        var pctField = defType.GetField(
            "psyfocusCostPercent",
            BindingFlags.Instance | BindingFlags.NonPublic
        );
        pctField?.SetValue(this, null);

        // 2. （可选）清理 psyfocusCostPercentMax
        var pctMaxField = defType.GetField(
            "psyfocusCostPercentMax",
            BindingFlags.Instance | BindingFlags.NonPublic
        );
        pctMaxField?.SetValue(this, null);

        // 3. 重置 requiredPsyfocusBandCached
        var bandField = defType.GetField(
            "requiredPsyfocusBandCached",
            BindingFlags.Instance | BindingFlags.NonPublic
        );
        bandField?.SetValue(this, -1);
    }
}
