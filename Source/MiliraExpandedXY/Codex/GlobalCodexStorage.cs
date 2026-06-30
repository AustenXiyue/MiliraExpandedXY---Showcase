using System.IO;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public static class GlobalCodexStorage
{
    private const string GlobalCodexFileName = "MiliraExpandedXY_GlobalCodex";
    private static GlobalCodexSaveData cachedData;
    private static bool dirty;

    static GlobalCodexStorage()
    {
        Application.quitting += OnApplicationQuitting;
    }

    private static void OnApplicationQuitting()
    {
        if (cachedData != null)
        {
            Save();
        }
    }

    public static GlobalCodexSaveData Data
    {
        get
        {
            if (cachedData == null)
            {
                LoadOrCreate();
            }

            return cachedData;
        }
    }

    public static GlobalCodexDatabase Database => Data.globalDatabase;

    public static void LoadOrCreate()
    {
        if (cachedData != null)
            return;
        // 存档加载阶段（如 PostLoadInit）不能调用 Scribe.loader.InitLoading，否则报错；
        // 此时直接返回，等进入游戏后首次访问时再加载。
        if (Scribe.mode != LoadSaveMode.Inactive)
            return;

        string path = GetFilePath();
        if (string.IsNullOrEmpty(path))
        {
            cachedData = new GlobalCodexSaveData();
            cachedData.globalDatabase ??= new GlobalCodexDatabase();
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
                    cachedData = new GlobalCodexSaveData();
                    Scribe_Deep.Look(ref cachedData, "globalCodexSaveData");
                }
                finally
                {
                    Scribe.loader.FinalizeLoading();
                }
            }

            cachedData ??= new GlobalCodexSaveData();
            cachedData.globalDatabase ??= new GlobalCodexDatabase();

            dirty = false;

        }
        catch (System.Exception)
        {
            cachedData = new GlobalCodexSaveData();
            cachedData.globalDatabase ??= new GlobalCodexDatabase();
            dirty = false;
        }
    }

    public static void Save()
    {
        if (cachedData == null)
        {
            LoadOrCreate();
        }

        string path = GetFilePath();

        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            Scribe.saver.InitSaving(path, "GlobalCodexSaveData");
            Scribe_Deep.Look(ref cachedData, "globalCodexSaveData");
            Scribe.saver.FinalizeSaving();

            dirty = false;

            bool exists = File.Exists(path);
            long length = exists ? new FileInfo(path).Length : 0;
        }
        catch (System.Exception)
        {
        }
    }

    public static void MarkDirty()
    {
        dirty = true;
    }

    public static bool IsDirty()
    {
        return dirty;
    }

    public static void ResetCache()
    {
        cachedData = null;
        dirty = false;
    }

    public static string GetFilePath()
    {
        return Path.Combine(GenFilePaths.SaveDataFolderPath, "MiliraExpandedXY", $"{GlobalCodexFileName}.xml");
    }
}
