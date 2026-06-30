using System.IO;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Core;

/// <summary>
/// 飞控剖面测试存档：在 RimWorld 存档目录下读写 <c>ProfileTestSetting.xml</c>，供开发/编辑 UI 与运行时 <see cref="FlightKinematicsProfile"/> 共用。
/// </summary>
/// <remarks>
/// <see cref="Movement.DroneMovementRuntime"/> 构造时使用 <see cref="LiveDefault"/>；<see cref="Demo.Dialog_FlightProfileEditor"/> 修改后 <see cref="MarkDirty"/> 并在退出游戏时保存。
/// </remarks>
public static class ProfileTestSettingStorage
{
    private const string FileNameBase = "ProfileTestSetting";
    private static ProfileTestSettingSaveData cachedData;
    private static bool dirty;

    static ProfileTestSettingStorage()
    {
        Application.quitting += OnApplicationQuitting;
    }

    /// <summary>游戏退出时若数据已脏则落盘。</summary>
    private static void OnApplicationQuitting()
    {
        if (cachedData != null && dirty)
        {
            Save();
        }
    }

    /// <summary>懒加载的内存缓存；首次访问触发 <see cref="LoadOrCreate"/>。</summary>
    public static ProfileTestSettingSaveData Data
    {
        get
        {
            LoadOrCreate();
            return cachedData;
        }
    }

    /// <summary>当前默认飞控剖面（可编辑副本）。</summary>
    public static FlightKinematicsProfile LiveDefault => Data.defaultProfile;

    /// <summary>穿刺准备段剖面。</summary>
    public static FlightKinematicsProfile LivePiercingPrep => Data.piercingPrep;

    /// <summary>穿刺主跑段剖面。</summary>
    public static FlightKinematicsProfile LivePiercingRun => Data.piercingRun;

    /// <summary>从磁盘加载或新建模板数据；存档加载中则仅用内存模板。</summary>
    public static void LoadOrCreate()
    {
        if (cachedData != null)
        {
            return;
        }

        if (Scribe.mode != LoadSaveMode.Inactive)
        {
            cachedData ??= BuildFreshFromTemplates();
            return;
        }

        string path = GetFilePath();
        if (string.IsNullOrEmpty(path))
        {
            cachedData = BuildFreshFromTemplates();
            dirty = false;
            return;
        }

        try
        {
            if (File.Exists(path))
            {
                Scribe.loader.InitLoading(path);
                try
                {
                    cachedData = new ProfileTestSettingSaveData();
                    Scribe_Deep.Look(ref cachedData, "profileTestSettingSaveData");
                }
                finally
                {
                    Scribe.loader.FinalizeLoading();
                }
            }

            cachedData ??= BuildFreshFromTemplates();
            RepairNullProfiles();
            dirty = false;
        }
        catch (System.Exception)
        {
            cachedData = BuildFreshFromTemplates();
            dirty = false;
        }
    }

    /// <summary>将当前缓存写入 <see cref="GetFilePath"/>。</summary>
    public static void Save()
    {
        if (cachedData == null)
        {
            LoadOrCreate();
        }

        if (cachedData == null)
        {
            return;
        }

        RepairNullProfiles();

        string path = GetFilePath();
        try
        {
            string dir = global::System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            Scribe.saver.InitSaving(path, "ProfileTestSettingSaveData");
            Scribe_Deep.Look(ref cachedData, "profileTestSettingSaveData");
            Scribe.saver.FinalizeSaving();
            dirty = false;
            bool exists = File.Exists(path);
            long length = exists ? new FileInfo(path).Length : 0;
        }
        catch (System.Exception)
        {
        }
    }

    /// <summary>标记需在退出或显式保存时写入磁盘。</summary>
    public static void MarkDirty()
    {
        dirty = true;
    }

    /// <summary>是否自上次保存以来有未持久化修改。</summary>
    public static bool IsDirty()
    {
        return dirty;
    }

    /// <summary>清空内存缓存，下次访问重新 <see cref="LoadOrCreate"/>。</summary>
    public static void ResetCache()
    {
        cachedData = null;
        dirty = false;
    }

    /// <summary>RimWorld 存档数据目录下的模组 XML 路径。</summary>
    public static string GetFilePath()
    {
        return global::System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "MiliraExpandedXY", $"{FileNameBase}.xml");
    }

    /// <summary>从静态 <see cref="FlightKinematicsProfile"/> 预设深拷贝生成初始存档数据。</summary>
    private static ProfileTestSettingSaveData BuildFreshFromTemplates()
    {
        ProfileTestSettingSaveData data = new()
        {
            defaultProfile = new FlightKinematicsProfile().CopyValuesFrom(FlightKinematicsProfile.DefaultProfile),
            piercingPrep = new FlightKinematicsProfile().CopyValuesFrom(FlightKinematicsProfile.PiercingPrep),
            piercingRun = new FlightKinematicsProfile().CopyValuesFrom(FlightKinematicsProfile.PiercingRun)
        };
        return data;
    }

    /// <summary>读档后若某剖面为 null 则用模板补齐。</summary>
    private static void RepairNullProfiles()
    {
        if (cachedData.defaultProfile == null)
        {
            cachedData.defaultProfile = new FlightKinematicsProfile().CopyValuesFrom(FlightKinematicsProfile.DefaultProfile);
        }

        if (cachedData.piercingPrep == null)
        {
            cachedData.piercingPrep = new FlightKinematicsProfile().CopyValuesFrom(FlightKinematicsProfile.PiercingPrep);
        }

        if (cachedData.piercingRun == null)
        {
            cachedData.piercingRun = new FlightKinematicsProfile().CopyValuesFrom(FlightKinematicsProfile.PiercingRun);
        }
    }


}
