using System.Reflection;
using HarmonyLib;
using MiliraExpandedXY.Drone.Core;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

/// <summary>模组入口：应用 Harmony 补丁，并在加载完成后初始化 <see cref="ProfileTestSettingStorage"/> 与设置。</summary>
public class MiliraExpandedXY : Mod
{
    public static HarmonyLib.Harmony harmony;
    public MEXY_ModSetting settings;
    public static MiliraExpandedXY Instance { get; private set; }
    public MEXY_ModSetting MEXY_ModSetting => Instance.settings;

    public MiliraExpandedXY(ModContentPack pack)
        : base(pack)
    {
        Instance = this;
        harmony = new HarmonyLib.Harmony("XiyueYM.MiliraExpandedXY_Harmony_Patch");
        harmony.PatchAll(Assembly.GetExecutingAssembly());
        settings = GetSettings<MEXY_ModSetting>();
        LongEventHandler.ExecuteWhenFinished(() =>
        {
            ProfileTestSettingStorage.LoadOrCreate();
            if (!settings.didInitDefaults)
            {
                settings.Initialize();
                settings.ResetToDefault();
                settings.didInitDefaults = true;
                WriteSettings();
            }
            ;
            settings.BuildSchemaIndex();
            settings.NotifyAllDefs();
        });
    }

    public override void WriteSettings()
    {
        // 让当前 TextField 立刻“失焦”（有时能触发你自己的 defocus 提交逻辑）
        GUI.FocusControl(null);

        // ✅ 强制把仍在编辑态的 buffer 全部解析写回 values
        settings.CommitAllEditingBuffers();
        base.WriteSettings();
        settings.BuildSchemaIndex();
        settings.NotifyAllDefs();
    }

    public override string SettingsCategory()
    {
        return base.Content.Name;
    }

    public override void DoSettingsWindowContents(Rect inRect)
    {
        base.DoSettingsWindowContents(inRect);
        settings.DoSettingsWindowContents(inRect);
    }

    public class Drone
    {
        public class Decision
        {
        }
    }
}
