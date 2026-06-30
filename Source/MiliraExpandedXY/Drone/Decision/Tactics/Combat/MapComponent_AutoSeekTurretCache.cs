using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Combat;

public class MapComponent_AutoSeekTurretCache : MapComponent
{
    private const int RefreshIntervalTicks = 360;

    private readonly List<Thing> cachedTurrets = new();
    private int nextRefreshTick;
    private bool hasRefreshed;

    public MapComponent_AutoSeekTurretCache(Map map)
        : base(map) { }

    public IReadOnlyList<Thing> CachedTurrets
    {
        get
        {
            EnsureFresh();
            return cachedTurrets;
        }
    }

    public override void MapComponentTick()
    {
        EnsureFresh();
    }

    private void EnsureFresh()
    {
        int tick = Find.TickManager?.TicksGame ?? 0;
        if (hasRefreshed && tick < nextRefreshTick)
        {
            return;
        }

        RefreshNow(tick);
    }

    private void RefreshNow(int tick)
    {
        cachedTurrets.Clear();
        List<Thing> buildings = map?.listerThings?.ThingsInGroup(ThingRequestGroup.BuildingArtificial);
        if (buildings != null)
        {
            for (int i = 0; i < buildings.Count; i++)
            {
                Thing thing = buildings[i];
                if (thing is Building_Turret && thing.Spawned && !thing.Destroyed && thing.Map == map)
                {
                    cachedTurrets.Add(thing);
                }
            }
        }

        hasRefreshed = true;
        nextRefreshTick = tick + RefreshIntervalTicks;
    }
}
