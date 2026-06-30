using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY;

public class LocalCodexDatabase : IExposable
{
    // =============================
    // Serialized Data
    // =============================

    public List<LocalCodexEntryState> allStates = new();
    public List<LocalCodexDiscoveryRecord> allDiscoveryRecords = new();

    // =============================
    // Runtime Indices
    // =============================

    public Dictionary<string, LocalCodexEntryState> statesByEntryId = new();
    public Dictionary<string, LocalCodexDiscoveryRecord> discoveryRecordByEntryId = new();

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
        statesByEntryId = new Dictionary<string, LocalCodexEntryState>();
        discoveryRecordByEntryId = new Dictionary<string, LocalCodexDiscoveryRecord>();

        for (int i = 0; i < allStates.Count; i++)
        {
            LocalCodexEntryState state = allStates[i];
            if (state == null || state.entryId.NullOrEmpty())
            {
                continue;
            }

            statesByEntryId[state.entryId] = state;
        }

        for (int i = 0; i < allDiscoveryRecords.Count; i++)
        {
            LocalCodexDiscoveryRecord record = allDiscoveryRecords[i];
            if (record == null || record.entryId.NullOrEmpty())
            {
                continue;
            }

            discoveryRecordByEntryId[record.entryId] = record;
        }
    }

    public LocalCodexEntryState GetState(string entryId)
    {
        if (entryId.NullOrEmpty())
        {
            return null;
        }

        statesByEntryId.TryGetValue(entryId, out LocalCodexEntryState state);
        return state;
    }

    public LocalCodexEntryState GetOrCreateState(string entryId, string discoveryId = null)
    {
        if (entryId.NullOrEmpty())
        {
            return null;
        }

        if (statesByEntryId.TryGetValue(entryId, out LocalCodexEntryState existing))
        {
            if (existing.discoveryId.NullOrEmpty() && !discoveryId.NullOrEmpty())
            {
                existing.discoveryId = discoveryId;
            }

            return existing;
        }

        LocalCodexEntryState created = new LocalCodexEntryState
        {
            entryId = entryId,
            discoveryId = discoveryId
        };

        allStates.Add(created);
        statesByEntryId[entryId] = created;
        return created;
    }

    public LocalCodexDiscoveryRecord GetDiscoveryRecord(string entryId)
    {
        if (entryId.NullOrEmpty())
        {
            return null;
        }

        discoveryRecordByEntryId.TryGetValue(entryId, out LocalCodexDiscoveryRecord record);
        return record;
    }

    public bool HasDiscoveryRecord(string entryId)
    {
        if (entryId.NullOrEmpty())
        {
            return false;
        }

        return discoveryRecordByEntryId.ContainsKey(entryId);
    }

    public bool TryAddDiscoveryRecord(LocalCodexDiscoveryRecord record)
    {
        if (record == null || record.entryId.NullOrEmpty())
        {
            return false;
        }

        if (discoveryRecordByEntryId.ContainsKey(record.entryId))
        {
            return false;
        }

        allDiscoveryRecords.Add(record);
        discoveryRecordByEntryId[record.entryId] = record;
        return true;
    }

    public LocalCodexEntryState MarkDiscovered(
        string entryId,
        string discoveryId,
        int currentTick,
        string sourceSaveName,
        string biomeDefName,
        string discoveredDefName)
    {
        LocalCodexEntryState state = GetOrCreateState(entryId, discoveryId);
        if (state == null)
        {
            return null;
        }

        state.NotifyDiscovered(currentTick);

        if (!HasDiscoveryRecord(entryId))
        {
            LocalCodexDiscoveryRecord record = new LocalCodexDiscoveryRecord
            {
                entryId = entryId,
                discoveryId = discoveryId,
                sourceSaveName = sourceSaveName,
                discoveredAtUnixTime = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                discoveredAtGameTick = currentTick,
                biomeDefName = biomeDefName,
                discoveredDefName = discoveredDefName
            };

            TryAddDiscoveryRecord(record);
        }

        return state;
    }
}