using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Planning;

internal static class PiercePawnWeightRegistry
{
    private const int CleanupIntervalTicks = 120;

    private sealed class PawnWeightRecord
    {
        public int ExpireTick;
        public float WeightMultiplier;
    }

    private static readonly Dictionary<int, Dictionary<int, PawnWeightRecord>> WeightsByMapId = new();

    public static void AddPawnWeightMultiplier(Map map, int pawnThingId, int expireTick, float weightMultiplier, int nowTick)
    {
        if (map == null || pawnThingId <= 0 || !(weightMultiplier > 0f) || weightMultiplier >= 1f || expireTick <= nowTick)
        {
            return;
        }

        if (!WeightsByMapId.TryGetValue(map.uniqueID, out Dictionary<int, PawnWeightRecord> mapWeights))
        {
            mapWeights = new Dictionary<int, PawnWeightRecord>();
            WeightsByMapId[map.uniqueID] = mapWeights;
        }

        if (mapWeights.TryGetValue(pawnThingId, out PawnWeightRecord existing) && existing != null)
        {
            existing.ExpireTick = existing.ExpireTick > expireTick ? existing.ExpireTick : expireTick;
            existing.WeightMultiplier = existing.WeightMultiplier < weightMultiplier ? existing.WeightMultiplier : weightMultiplier;
        }
        else
        {
            mapWeights[pawnThingId] = new PawnWeightRecord
            {
                ExpireTick = expireTick,
                WeightMultiplier = weightMultiplier
            };
        }

        if (nowTick % CleanupIntervalTicks == 0)
        {
            CleanupExpiredPawnWeights(map, nowTick);
        }
    }

    public static bool TryGetPawnWeightMultiplier(Map map, int pawnThingId, int nowTick, out float weightMultiplier)
    {
        weightMultiplier = 1f;
        if (map == null || pawnThingId <= 0 || !WeightsByMapId.TryGetValue(map.uniqueID, out Dictionary<int, PawnWeightRecord> mapWeights))
        {
            return false;
        }

        if (!mapWeights.TryGetValue(pawnThingId, out PawnWeightRecord existing) || existing == null)
        {
            return false;
        }

        if (existing.ExpireTick <= nowTick)
        {
            mapWeights.Remove(pawnThingId);
            if (mapWeights.Count == 0)
            {
                WeightsByMapId.Remove(map.uniqueID);
            }

            return false;
        }

        weightMultiplier = existing.WeightMultiplier;
        return true;
    }

    private static void CleanupExpiredPawnWeights(Map map, int nowTick)
    {
        if (map == null || !WeightsByMapId.TryGetValue(map.uniqueID, out Dictionary<int, PawnWeightRecord> mapWeights))
        {
            return;
        }

        List<int> expiredIds = null;
        foreach (KeyValuePair<int, PawnWeightRecord> pair in mapWeights)
        {
            PawnWeightRecord record = pair.Value;
            if (record == null || record.ExpireTick > nowTick)
            {
                continue;
            }

            expiredIds ??= new List<int>();
            expiredIds.Add(pair.Key);
        }

        if (expiredIds == null)
        {
            return;
        }

        for (int i = 0; i < expiredIds.Count; i++)
        {
            mapWeights.Remove(expiredIds[i]);
        }

        if (mapWeights.Count == 0)
        {
            WeightsByMapId.Remove(map.uniqueID);
        }
    }
}
