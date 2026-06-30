using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MiliraExpandedXY;

public class CodexManager : GameComponent
{
    private const int AnimalMapScanIntervalTicks = 1500;

    // =============================
    // Runtime Entries
    // =============================
    public static CodexManager Instance => Current.Game.GetComponent<CodexManager>();

    private Dictionary<string, CodexEntryRuntime> entriesById = new();
    private Dictionary<PawnKindDef, CodexEntryRuntime> animalEntriesByPawnKind = new();
    private Dictionary<ThingDef, CodexEntryRuntime> animalEntriesByRaceDef = new();

    // =============================
    // Databases
    // =============================

    public LocalCodexDatabase localDatabase = new();
    public GlobalCodexDatabase globalDatabase;

    // =============================
    // Sync Service
    // =============================

    private CodexSyncService syncService;

    // =============================
    // Constructor
    // =============================

    public CodexManager(Game game) { }

    // =============================
    // Initialization
    // =============================

    public override void FinalizeInit()
    {
        base.FinalizeInit();

        GlobalCodexStorage.LoadOrCreate();
        globalDatabase = GlobalCodexStorage.Database;

        localDatabase ??= new LocalCodexDatabase();
        syncService = new CodexSyncService(localDatabase, globalDatabase);


        RebuildRuntimeEntries();
    }

    // =============================
    // Runtime Entry Registration
    // =============================

    public void RebuildRuntimeEntries()
    {
        entriesById = new Dictionary<string, CodexEntryRuntime>();

        CodexEntryRuntimeBuilder builder = new();
        List<CodexEntryRuntime> builtEntries = builder.BuildAllEntries();

        for (int i = 0; i < builtEntries.Count; i++)
        {
            CodexEntryRuntime entry = builtEntries[i];
            if (entry == null || entry.entryId.NullOrEmpty())
            {
                continue;
            }

            entriesById[entry.entryId] = entry;
        }

        RebuildAnimalDiscoveryLookup();
    }

    public void RegisterEntry(CodexEntryRuntime entry)
    {
        if (entry == null || entry.entryId.NullOrEmpty())
        {
            return;
        }

        entriesById[entry.entryId] = entry;
        RegisterAnimalDiscoveryEntry(entry);
    }

    public CodexEntryRuntime GetEntry(string entryId)
    {
        if (entryId.NullOrEmpty())
        {
            return null;
        }

        entriesById.TryGetValue(entryId, out CodexEntryRuntime entry);
        return entry;
    }

    public IEnumerable<CodexEntryRuntime> AllEntries()
    {
        return entriesById.Values;
    }

    public override void GameComponentTick()
    {
        base.GameComponentTick();

        int tick = Find.TickManager?.TicksGame ?? 0;
        if (tick <= 0 || tick % AnimalMapScanIntervalTicks != 0)
        {
            return;
        }

        ScanMapsForAnimalDiscoveries();
    }

    /// <summary>
    /// 返回指定分类下的所有图鉴条目；若 category 为 null 则返回全部。
    /// </summary>
    public IEnumerable<CodexEntryRuntime> EntriesForCategory(CodexEntryCategoryDef category)
    {
        foreach (CodexEntryRuntime entry in entriesById.Values)
        {
            if (category == null || entry?.category == category)
            {
                yield return entry;
            }
        }
    }

    /// <summary>
    /// 按分类 defName 返回该分类下的所有图鉴条目。
    /// </summary>
    public IEnumerable<CodexEntryRuntime> EntriesForCategory(string categoryDefName)
    {
        if (categoryDefName.NullOrEmpty())
        {
            return entriesById.Values;
        }

        CodexEntryCategoryDef category = DefDatabase<CodexEntryCategoryDef>.GetNamedSilentFail(categoryDefName);
        return EntriesForCategory(category);
    }

    // =============================
    // Discovery API
    // =============================

    public bool NotifyEntryDiscovered(string entryId, string biomeDefName, string discoveredDefName)
    {
        EnsureGlobalCodexLoaded();
        CodexEntryRuntime entry = GetEntry(entryId);
        if (entry == null)
        {
            return false;
        }

        int tick = Find.TickManager.TicksGame;

        // Local database update
        LocalCodexEntryState localState = localDatabase.MarkDiscovered(
            entry.entryId,
            entry.discoveryId,
            tick,
            CurrentSaveName,
            biomeDefName,
            discoveredDefName
        );

        if (localState == null)
        {
            return false;
        }

        // Sync attempt
        syncService.TrySyncEntry(
            entry,
            CurrentSaveGuid,
            CurrentSaveName,
            CurrentSectorCode,
            CurrentStellarSystemCode,
            biomeDefName,
            discoveredDefName,
            tick
        );

        return true;
    }

    // =============================
    // State Queries
    // =============================

    public LocalCodexEntryState GetLocalState(string entryId)
    {
        return localDatabase.GetState(entryId);
    }

    public GlobalCodexEntryState GetGlobalState(string entryId)
    {
        EnsureGlobalCodexLoaded();
        return globalDatabase?.GetState(entryId);
    }

    public List<GlobalCodexDiscoveryRecord> GetGlobalDiscoveryRecords(string entryId)
    {
        EnsureGlobalCodexLoaded();
        return globalDatabase?.GetDiscoveryRecords(entryId);
    }

    // =============================
    // Batch Sync
    // =============================

    public int SyncAllLocalDiscoveries()
    {
        EnsureGlobalCodexLoaded();
        return syncService.SyncAllDiscoveredEntries(
            entriesById.Values,
            CurrentSaveGuid,
            CurrentSaveName,
            CurrentSectorCode,
            CurrentStellarSystemCode,
            null,
            Find.TickManager.TicksGame
        );
    }

    // =============================
    // Save Data
    // =============================

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Deep.Look(ref localDatabase, "localDatabase");

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            localDatabase ??= new LocalCodexDatabase();
            // 不在 PostLoadInit 中调用 GlobalCodexStorage.LoadOrCreate()，否则会触发
            // Scribe.loader.InitLoading() 与当前模式冲突；全局图鉴延后到首次使用时再加载。
        }
    }

    /// <summary>在非加载阶段确保全局图鉴已加载，避免在 PostLoadInit 中调用 InitLoading。</summary>
    private void EnsureGlobalCodexLoaded()
    {
        if (globalDatabase != null)
            return;
        if (Scribe.mode != LoadSaveMode.Inactive)
            return;
        GlobalCodexStorage.LoadOrCreate();
        globalDatabase = GlobalCodexStorage.Database;
        syncService = new CodexSyncService(localDatabase, globalDatabase);
    }

    private void RebuildAnimalDiscoveryLookup()
    {
        animalEntriesByPawnKind = new Dictionary<PawnKindDef, CodexEntryRuntime>();
        animalEntriesByRaceDef = new Dictionary<ThingDef, CodexEntryRuntime>();
        foreach (CodexEntryRuntime entry in entriesById.Values)
        {
            RegisterAnimalDiscoveryEntry(entry);
        }
    }

    private void RegisterAnimalDiscoveryEntry(CodexEntryRuntime entry)
    {
        if (entry == null || entry.entryId.NullOrEmpty() || !entry.recordable)
        {
            return;
        }

        if (entry.sourceDef is PawnKindDef pawnKindDef && pawnKindDef.race?.race?.Animal == true)
        {
            animalEntriesByPawnKind[pawnKindDef] = entry;
        }
        else if (entry.sourceDef is ThingDef thingDef && thingDef.race?.Animal == true)
        {
            animalEntriesByRaceDef[thingDef] = entry;
        }
    }

    private void ScanMapsForAnimalDiscoveries()
    {
        if (Find.Maps.NullOrEmpty())
        {
            return;
        }

        for (int mapIndex = 0; mapIndex < Find.Maps.Count; mapIndex++)
        {
            Map map = Find.Maps[mapIndex];
            IReadOnlyList<Pawn> pawns = map?.mapPawns?.AllPawnsSpawned;
            if (pawns == null || pawns.Count == 0)
            {
                continue;
            }

            for (int pawnIndex = 0; pawnIndex < pawns.Count; pawnIndex++)
            {
                Pawn pawn = pawns[pawnIndex];
                if (pawn?.RaceProps?.Animal != true)
                {
                    continue;
                }

                if (pawn.kindDef != null
                    && animalEntriesByPawnKind.TryGetValue(pawn.kindDef, out CodexEntryRuntime pawnKindEntry)
                    && localDatabase.GetState(pawnKindEntry.entryId)?.discovered != true)
                {
                    NotifyEntryDiscovered(pawnKindEntry.entryId, map.Biome?.defName, pawnKindEntry.sourceDefName);
                }

                if (pawn.def != null
                    && animalEntriesByRaceDef.TryGetValue(pawn.def, out CodexEntryRuntime raceEntry)
                    && localDatabase.GetState(raceEntry.entryId)?.discovered != true)
                {
                    NotifyEntryDiscovered(raceEntry.entryId, map.Biome?.defName, raceEntry.sourceDefName);
                }
            }
        }
    }

    // =============================
    // Helpers
    // =============================

    private string CurrentSaveGuid
    {
        get { return MiliraExpandedXY_SaveUtility.GetCurrentSaveGuid(); }
    }

    private string CurrentSaveName
    {
        get { return MiliraExpandedXY_SaveUtility.GetCurrentSaveName(); }
    }

    private string CurrentSectorCode
    {
        get { return MiliraExpandedXY_SaveUtility.GetCurrentSectorCode(); }
    }

    private string CurrentStellarSystemCode
    {
        get { return MiliraExpandedXY_SaveUtility.GetCurrentStellarSystemCode(); }
    }
}

[StaticConstructorOnStartup]
public static class CodexGlobalStorageBootstrap
{
    static CodexGlobalStorageBootstrap()
    {
        // 不在静态构造时加载，避免 GenFilePaths.SaveDataFolderPath 尚未就绪导致路径错误；首次访问 Data/Database 时会 LoadOrCreate。
    }
}
