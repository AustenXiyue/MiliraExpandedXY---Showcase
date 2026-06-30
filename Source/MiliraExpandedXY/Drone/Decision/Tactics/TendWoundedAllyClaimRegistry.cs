using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal static class TendWoundedAllyClaimRegistry
{
    private sealed class ClaimEntry
    {
        public int DroneThingId;
        public int TargetPawnId;
        public int ExpireTick;
    }

    private static readonly Dictionary<int, Dictionary<int, ClaimEntry>> ClaimsByMapId = new();

    public static void RefreshClaim(Map map, int droneThingId, int targetPawnId, int nowTick, int ttlTicks)
    {
        if (map == null || droneThingId <= 0 || targetPawnId <= 0)
        {
            return;
        }

        Dictionary<int, ClaimEntry> mapClaims = GetOrCreateMapClaims(map.uniqueID);
        CleanupExpiredClaims(mapClaims, nowTick);
        mapClaims[droneThingId] = new ClaimEntry
        {
            DroneThingId = droneThingId,
            TargetPawnId = targetPawnId,
            ExpireTick = nowTick + ttlTicks,
        };
    }

    public static void ReleaseClaim(Map map, int droneThingId)
    {
        if (map == null || droneThingId <= 0)
        {
            return;
        }

        if (!ClaimsByMapId.TryGetValue(map.uniqueID, out Dictionary<int, ClaimEntry> mapClaims))
        {
            return;
        }

        mapClaims.Remove(droneThingId);
        if (mapClaims.Count == 0)
        {
            ClaimsByMapId.Remove(map.uniqueID);
        }
    }

    public static int CountForeignClaims(Map map, int targetPawnId, int selfDroneThingId, int nowTick)
    {
        if (map == null || targetPawnId <= 0)
        {
            return 0;
        }

        if (!ClaimsByMapId.TryGetValue(map.uniqueID, out Dictionary<int, ClaimEntry> mapClaims))
        {
            return 0;
        }

        CleanupExpiredClaims(mapClaims, nowTick);
        int count = 0;
        foreach (ClaimEntry claim in mapClaims.Values)
        {
            if (claim.TargetPawnId == targetPawnId && claim.DroneThingId != selfDroneThingId)
            {
                count++;
            }
        }

        if (mapClaims.Count == 0)
        {
            ClaimsByMapId.Remove(map.uniqueID);
        }

        return count;
    }

    private static Dictionary<int, ClaimEntry> GetOrCreateMapClaims(int mapId)
    {
        if (!ClaimsByMapId.TryGetValue(mapId, out Dictionary<int, ClaimEntry> mapClaims))
        {
            mapClaims = new Dictionary<int, ClaimEntry>();
            ClaimsByMapId[mapId] = mapClaims;
        }

        return mapClaims;
    }

    private static void CleanupExpiredClaims(Dictionary<int, ClaimEntry> mapClaims, int nowTick)
    {
        if (mapClaims.Count == 0)
        {
            return;
        }

        List<int> expiredDroneIds = null;
        foreach (KeyValuePair<int, ClaimEntry> pair in mapClaims)
        {
            if (pair.Value == null || pair.Value.ExpireTick < nowTick)
            {
                expiredDroneIds ??= new List<int>();
                expiredDroneIds.Add(pair.Key);
            }
        }

        if (expiredDroneIds == null)
        {
            return;
        }

        for (int i = 0; i < expiredDroneIds.Count; i++)
        {
            mapClaims.Remove(expiredDroneIds[i]);
        }
    }
}
