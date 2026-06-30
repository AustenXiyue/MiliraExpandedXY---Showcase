using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Combat;

public static class AutoSeekTargetBlacklist
{
    private struct BlacklistKey
    {
        public int DroneThingId;
        public int TargetThingId;
    }

    private static readonly Dictionary<BlacklistKey, int> Entries = new();

    public static bool IsBlacklisted(ThingWithComps drone, Thing target, int nowTick)
    {
        if (drone == null || target == null)
        {
            return false;
        }

        BlacklistKey key = new()
        {
            DroneThingId = drone.thingIDNumber,
            TargetThingId = target.thingIDNumber,
        };
        if (!Entries.TryGetValue(key, out int untilTick))
        {
            return false;
        }

        if (untilTick > nowTick)
        {
            return true;
        }

        Entries.Remove(key);
        return false;
    }

    public static void AddBlacklist(ThingWithComps drone, Thing target, int untilTick)
    {
        if (drone == null || target == null)
        {
            return;
        }

        BlacklistKey key = new()
        {
            DroneThingId = drone.thingIDNumber,
            TargetThingId = target.thingIDNumber,
        };
        Entries[key] = untilTick;
    }
}
