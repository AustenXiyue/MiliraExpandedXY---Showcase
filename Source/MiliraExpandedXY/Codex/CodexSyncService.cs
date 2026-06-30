using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY;

public class CodexSyncService
{
    private readonly LocalCodexDatabase localDatabase;
    private readonly GlobalCodexDatabase globalDatabase;

    public CodexSyncService(LocalCodexDatabase localDatabase, GlobalCodexDatabase globalDatabase)
    {
        this.localDatabase = localDatabase;
        this.globalDatabase = globalDatabase;
    }

    // =============================
    // Public API
    // =============================
    public bool CanSyncToGlobal(CodexEntryRuntime entry, LocalCodexEntryState localState)
    {
        if (entry == null || localState == null)
        {
            return false;
        }

        if (!localState.discovered)
        {
            return false;
        }

        if (localState.syncedToGlobal)
        {
            return false;
        }

        if (entry.localOnly)
        {
            return false;
        }

        if (!entry.syncToGlobalOnDiscover)
        {
            return false;
        }

        return true;
    }

    public bool TrySyncEntry(
        CodexEntryRuntime entry,
        string sourceSaveGuid,
        string sourceSaveName,
        string sectorCode,
        string stellarSystemCode,
        string biomeDefName,
        string discoveredDefName,
        int currentTick
    )
    {
        LocalCodexEntryState localState = localDatabase.GetOrCreateState(
            entry.entryId,
            entry.discoveryId
        );

        if (!CanSyncToGlobal(entry, localState))
        {
            return false;
        }

        CodexSyncPayload payload = BuildPayload(
            entry,
            sourceSaveGuid,
            sourceSaveName,
            sectorCode,
            stellarSystemCode,
            biomeDefName,
            discoveredDefName,
            currentTick
        );

        if (!payload.IsValid)
        {
            return false;
        }

        bool applied = ApplyPayloadToGlobal(payload);
        if (!applied)
        {
            return false;
        }

        localState.syncedToGlobal = true;
        return true;
    }

    public CodexSyncPayload BuildPayload(
        CodexEntryRuntime entry,
        string sourceSaveGuid,
        string sourceSaveName,
        string sectorCode,
        string stellarSystemCode,
        string biomeDefName,
        string discoveredDefName,
        int currentTick
    )
    {
        if (entry == null)
        {
            return null;
        }

        return new CodexSyncPayload
        {
            entryId = entry.entryId,
            discoveryId = entry.discoveryId,
            sourceSaveGuid = sourceSaveGuid,
            sourceSaveName = sourceSaveName,
            sectorCode = sectorCode,
            stellarSystemCode = stellarSystemCode,
            biomeDefName = biomeDefName,
            discoveredDefName = discoveredDefName,
            discoveredAtUnixTime = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            discoveredAtGameTick = currentTick,
        };
    }

    public bool ApplyPayloadToGlobal(CodexSyncPayload payload)
    {
        if (payload == null || !payload.IsValid)
        {
            return false;
        }

        GlobalCodexEntryState state = globalDatabase.GetOrCreateState(
            payload.entryId,
            payload.discoveryId
        );
        if (state == null)
        {
            return false;
        }

        state.NotifyDiscovered(payload.discoveredAtGameTick);

        if (state.firstDiscoveredAtUnixTime <= 0L)
        {
            state.firstDiscoveredAtUnixTime = payload.discoveredAtUnixTime;
        }

        state.lastDiscoveredAtUnixTime = payload.discoveredAtUnixTime;
        state.permanentlyUnlocked = true;

        if (!globalDatabase.HasDiscoveryFromSave(payload.entryId, payload.sourceSaveGuid))
        {
            GlobalCodexDiscoveryRecord record = new GlobalCodexDiscoveryRecord
            {
                entryId = payload.entryId,
                discoveryId = payload.discoveryId,
                sourceSaveGuid = payload.sourceSaveGuid,
                sourceSaveName = payload.sourceSaveName,
                sectorCode = payload.sectorCode,
                stellarSystemCode = payload.stellarSystemCode,
                discoveredAtUnixTime = payload.discoveredAtUnixTime,
                discoveredAtGameTick = payload.discoveredAtGameTick,
                biomeDefName = payload.biomeDefName,
                discoveredDefName = payload.discoveredDefName,
            };

            if (globalDatabase.TryAddDiscoveryRecord(record))
            {
                state.uniqueSourceSaveCount++;

                if (state.firstSourceSaveId.NullOrEmpty())
                {
                    state.firstSourceSaveId = payload.sourceSaveGuid;
                }
            }
        }
        GlobalCodexStorage.MarkDirty();
        GlobalCodexStorage.Save();
        return true;
    }

    public int SyncAllDiscoveredEntries(
        IEnumerable<CodexEntryRuntime> entries,
        string sourceSaveGuid,
        string sourceSaveName,
        string sectorCode,
        string stellarSystemCode,
        string biomeDefNameResolverFallback = null,
        int currentTick = -1
    )
    {
        if (entries == null)
        {
            return 0;
        }

        int syncedCount = 0;

        foreach (CodexEntryRuntime entry in entries)
        {
            if (entry == null)
            {
                continue;
            }

            LocalCodexEntryState localState = localDatabase.GetState(entry.entryId);
            if (localState == null || !localState.discovered || localState.syncedToGlobal)
            {
                continue;
            }

            LocalCodexDiscoveryRecord localRecord = localDatabase.GetDiscoveryRecord(entry.entryId);

            string biomeDefName = localRecord?.biomeDefName ?? biomeDefNameResolverFallback;
            string discoveredDefName = localRecord?.discoveredDefName ?? entry.sourceDefName;

            if (
                TrySyncEntry(
                    entry,
                    sourceSaveGuid,
                    sourceSaveName,
                    sectorCode,
                    stellarSystemCode,
                    biomeDefName,
                    discoveredDefName,
                    currentTick >= 0 ? currentTick : localRecord?.discoveredAtGameTick ?? -1
                )
            )
            {
                syncedCount++;
            }
        }

        return syncedCount;
    }
}
