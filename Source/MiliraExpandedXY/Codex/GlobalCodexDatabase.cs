using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY;

public class GlobalCodexDatabase : IExposable
{
    // =============================
    // Serialized Data
    // =============================

    public List<GlobalCodexEntryState> allStates = new();
    public List<GlobalCodexDiscoveryRecord> allDiscoveryRecords = new();

    // =============================
    // Runtime Indices
    // =============================

    public Dictionary<string, GlobalCodexEntryState> statesByEntryId = new();
    public Dictionary<string, List<GlobalCodexDiscoveryRecord>> discoveryRecordsByEntryId = new();

    public void ExposeData()
    {
        Scribe_Collections.Look(ref allStates, "allStates", LookMode.Deep);
        Scribe_Collections.Look(ref allDiscoveryRecords, "allDiscoveryRecords", LookMode.Deep);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            allStates ??= new();
            allDiscoveryRecords ??= new();
            RebuildIndices();
        }
    }

    public void RebuildIndices()
    {
        statesByEntryId = new Dictionary<string, GlobalCodexEntryState>();
        discoveryRecordsByEntryId = new Dictionary<string, List<GlobalCodexDiscoveryRecord>>();

        for (int i = 0; i < allStates.Count; i++)
        {
            GlobalCodexEntryState state = allStates[i];
            if (state == null || state.entryId.NullOrEmpty())
            {
                continue;
            }

            statesByEntryId[state.entryId] = state;
        }

        for (int i = 0; i < allDiscoveryRecords.Count; i++)
        {
            GlobalCodexDiscoveryRecord record = allDiscoveryRecords[i];
            if (record == null || record.entryId.NullOrEmpty())
            {
                continue;
            }

            if (!discoveryRecordsByEntryId.TryGetValue(record.entryId, out List<GlobalCodexDiscoveryRecord> list))
            {
                list = new List<GlobalCodexDiscoveryRecord>();
                discoveryRecordsByEntryId[record.entryId] = list;
            }

            list.Add(record);
        }
    }

    public GlobalCodexEntryState GetState(string entryId)
    {
        if (entryId.NullOrEmpty())
        {
            return null;
        }

        statesByEntryId.TryGetValue(entryId, out GlobalCodexEntryState state);
        return state;
    }

    public GlobalCodexEntryState GetOrCreateState(string entryId, string discoveryId = null)
    {
        if (entryId.NullOrEmpty())
        {
            return null;
        }

        if (statesByEntryId.TryGetValue(entryId, out GlobalCodexEntryState existing))
        {
            if (existing.discoveryId.NullOrEmpty() && !discoveryId.NullOrEmpty())
            {
                existing.discoveryId = discoveryId;
            }

            return existing;
        }

        GlobalCodexEntryState created = new GlobalCodexEntryState
        {
            entryId = entryId,
            discoveryId = discoveryId
        };

        allStates.Add(created);
        statesByEntryId[entryId] = created;
        return created;
    }

    public List<GlobalCodexDiscoveryRecord> GetDiscoveryRecords(string entryId)
    {
        if (entryId.NullOrEmpty())
        {
            return null;
        }

        discoveryRecordsByEntryId.TryGetValue(entryId, out List<GlobalCodexDiscoveryRecord> list);
        return list;
    }

    public bool HasDiscoveryFromSave(string entryId, string sourceSaveGuid)
    {
        if (entryId.NullOrEmpty() || sourceSaveGuid.NullOrEmpty())
        {
            return false;
        }

        if (!discoveryRecordsByEntryId.TryGetValue(entryId, out List<GlobalCodexDiscoveryRecord> list) || list == null)
        {
            return false;
        }

        for (int i = 0; i < list.Count; i++)
        {
            GlobalCodexDiscoveryRecord record = list[i];
            if (record != null && record.sourceSaveGuid == sourceSaveGuid)
            {
                return true;
            }
        }

        return false;
    }

    public bool TryAddDiscoveryRecord(GlobalCodexDiscoveryRecord record)
    {
        if (record == null || record.entryId.NullOrEmpty() || record.sourceSaveGuid.NullOrEmpty())
        {
            return false;
        }

        if (HasDiscoveryFromSave(record.entryId, record.sourceSaveGuid))
        {
            return false;
        }

        allDiscoveryRecords.Add(record);

        if (!discoveryRecordsByEntryId.TryGetValue(record.entryId, out List<GlobalCodexDiscoveryRecord> list))
        {
            list = new List<GlobalCodexDiscoveryRecord>();
            discoveryRecordsByEntryId[record.entryId] = list;
        }

        list.Add(record);
        return true;
    }

    public GlobalCodexEntryState MarkDiscoveredFromSave(
        string entryId,
        string discoveryId,
        string sourceSaveGuid,
        string sourceSaveName,
        string sectorCode,
        string stellarSystemCode,
        int currentTick,
        string biomeDefName,
        string discoveredDefName)
    {
        GlobalCodexEntryState state = GetOrCreateState(entryId, discoveryId);
        if (state == null)
        {
            return null;
        }

        state.NotifyDiscovered(currentTick);

        long nowUnix = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        if (state.firstDiscoveredAtUnixTime <= 0L)
        {
            state.firstDiscoveredAtUnixTime = nowUnix;
        }

        state.lastDiscoveredAtUnixTime = nowUnix;

        if (!HasDiscoveryFromSave(entryId, sourceSaveGuid))
        {
            GlobalCodexDiscoveryRecord record = new GlobalCodexDiscoveryRecord
            {
                entryId = entryId,
                discoveryId = discoveryId,
                sourceSaveGuid = sourceSaveGuid,
                sourceSaveName = sourceSaveName,
                sectorCode = sectorCode,
                stellarSystemCode = stellarSystemCode,
                discoveredAtUnixTime = nowUnix,
                discoveredAtGameTick = currentTick,
                biomeDefName = biomeDefName,
                discoveredDefName = discoveredDefName
            };

            if (TryAddDiscoveryRecord(record))
            {
                state.uniqueSourceSaveCount++;
                if (state.firstSourceSaveId.NullOrEmpty())
                {
                    state.firstSourceSaveId = sourceSaveGuid;
                }
            }
        }

        state.permanentlyUnlocked = true;
        return state;
    }
}