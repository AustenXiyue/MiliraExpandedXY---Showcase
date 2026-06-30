using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Carrier;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Combat;

internal readonly struct OwnerHostileWindowEntry
{
    public OwnerHostileWindowEntry(Thing target, float ownerDistance, int ownerDistanceSq)
    {
        Target = target;
        OwnerDistance = ownerDistance;
        OwnerDistanceSq = ownerDistanceSq;
    }

    public Thing Target { get; }

    public float OwnerDistance { get; }

    public int OwnerDistanceSq { get; }
}

public class MapComponent_DroneOwnerPawnCache : MapComponent
{
    private const int RefreshIntervalTicks = 60;
    private const int InnerRadiusCells = 50;
    private const int OuterRadiusCells = 75;
    private const int InnerRadiusSq = InnerRadiusCells * InnerRadiusCells;
    private const int OuterRadiusSq = OuterRadiusCells * OuterRadiusCells;

    private readonly Dictionary<int, OwnerPawnWindowCache> ownerCaches = new();
    private readonly Dictionary<HostileCacheKey, List<OwnerHostileWindowEntry>> hostileCaches = new();
    private int nextRefreshTick;
    private int hostileCacheTick = -1;
    private bool hasRefreshed;

    public MapComponent_DroneOwnerPawnCache(Map map)
        : base(map) { }

    public bool TryGetCachedPawns(Pawn owner, float maxOwnerCellsFromAnchor, out IReadOnlyList<Pawn> pawns)
    {
        pawns = null;
        if (owner == null || owner.Map != map)
        {
            return false;
        }

        EnsureFresh();
        if (!ownerCaches.TryGetValue(owner.thingIDNumber, out OwnerPawnWindowCache cache))
        {
            return false;
        }

        if (maxOwnerCellsFromAnchor <= InnerRadiusCells)
        {
            pawns = cache.Within50;
            return true;
        }

        if (maxOwnerCellsFromAnchor <= OuterRadiusCells)
        {
            pawns = cache.Within75;
            return true;
        }

        return false;
    }

    internal bool TryGetCachedHostiles(
        Pawn owner,
        Faction referenceFaction,
        float maxOwnerCellsFromAnchor,
        bool requireOwnerTargetLineOfSight,
        bool includeHostileTurrets,
        out IReadOnlyList<OwnerHostileWindowEntry> hostiles
    )
    {
        hostiles = null;
        if (owner == null || referenceFaction == null || owner.Map != map)
        {
            return false;
        }

        float maxDistance = maxOwnerCellsFromAnchor >= 0f ? maxOwnerCellsFromAnchor : InnerRadiusCells;
        if (!TryGetCachedPawns(owner, maxDistance, out IReadOnlyList<Pawn> pawnCandidates))
        {
            return false;
        }

        int tick = Find.TickManager?.TicksGame ?? 0;
        if (tick != hostileCacheTick)
        {
            hostileCaches.Clear();
            hostileCacheTick = tick;
        }

        HostileCacheKey key = new(
            owner.thingIDNumber,
            referenceFaction,
            Mathf.CeilToInt(maxDistance * 100f),
            requireOwnerTargetLineOfSight,
            includeHostileTurrets
        );
        if (hostileCaches.TryGetValue(key, out List<OwnerHostileWindowEntry> cached))
        {
            hostiles = cached;
            return true;
        }

        IntVec3 ownerCell = owner.Position;
        int maxDistanceSq = Mathf.CeilToInt(maxDistance * maxDistance);
        List<OwnerHostileWindowEntry> entries = new();
        for (int i = 0; i < pawnCandidates.Count; i++)
        {
            Pawn candidate = pawnCandidates[i];
            if (candidate == null
                || candidate.Destroyed
                || candidate.Dead
                || !candidate.Spawned
                || candidate.Map != map
                || !candidate.HostileTo(referenceFaction))
            {
                continue;
            }

            int distanceSq = DistanceSquared(ownerCell, candidate.Position);
            if (distanceSq > maxDistanceSq)
            {
                continue;
            }

            if (requireOwnerTargetLineOfSight && !HasOwnerLineOfSight(ownerCell, candidate))
            {
                continue;
            }

            entries.Add(new OwnerHostileWindowEntry(candidate, Mathf.Sqrt(distanceSq), distanceSq));
        }

        if (includeHostileTurrets)
        {
            IReadOnlyList<Thing> turrets = map.GetComponent<MapComponent_AutoSeekTurretCache>()?.CachedTurrets;
            if (turrets != null)
            {
                for (int i = 0; i < turrets.Count; i++)
                {
                    Thing turret = turrets[i];
                    if (turret == null
                        || turret.Destroyed
                        || !turret.Spawned
                        || turret.Map != map
                        || turret.Faction == null
                        || !turret.Faction.HostileTo(referenceFaction))
                    {
                        continue;
                    }

                    int distanceSq = DistanceSquared(ownerCell, turret.Position);
                    if (distanceSq > maxDistanceSq)
                    {
                        continue;
                    }

                    if (requireOwnerTargetLineOfSight && !HasOwnerLineOfSight(ownerCell, turret))
                    {
                        continue;
                    }

                    entries.Add(new OwnerHostileWindowEntry(turret, Mathf.Sqrt(distanceSq), distanceSq));
                }
            }
        }

        hostileCaches[key] = entries;
        hostiles = entries;
        return true;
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
        ownerCaches.Clear();
        IReadOnlyList<Pawn> allSpawned = map?.mapPawns?.AllPawnsSpawned;
        if (allSpawned != null)
        {
            for (int i = 0; i < allSpawned.Count; i++)
            {
                Pawn owner = allSpawned[i];
                if (!IsValidOwner(owner) || !DroneCarrierUtility.HasAnyCarrier(owner))
                {
                    continue;
                }

                OwnerPawnWindowCache cache = new(owner.thingIDNumber);
                FillOwnerCache(owner, allSpawned, cache);
                ownerCaches[owner.thingIDNumber] = cache;
            }
        }

        hasRefreshed = true;
        nextRefreshTick = tick + RefreshIntervalTicks;
    }

    private void FillOwnerCache(Pawn owner, IReadOnlyList<Pawn> allSpawned, OwnerPawnWindowCache cache)
    {
        for (int i = 0; i < allSpawned.Count; i++)
        {
            Pawn candidate = allSpawned[i];
            if (!IsValidCandidate(owner, candidate))
            {
                continue;
            }

            int distanceSq = DistanceSquared(owner.Position, candidate.Position);
            if (distanceSq > OuterRadiusSq)
            {
                continue;
            }

            cache.Within75.Add(candidate);
            if (distanceSq <= InnerRadiusSq)
            {
                cache.Within50.Add(candidate);
            }
        }
    }

    private bool IsValidOwner(Pawn pawn) =>
        pawn != null
        && !pawn.Destroyed
        && !pawn.Dead
        && pawn.Spawned
        && pawn.Map == map;

    private bool IsValidCandidate(Pawn owner, Pawn candidate) =>
        candidate != null
        && candidate != owner
        && !candidate.Destroyed
        && !candidate.Dead
        && candidate.Spawned
        && candidate.Map == map;

    private static int DistanceSquared(IntVec3 a, IntVec3 b)
    {
        int dx = a.x - b.x;
        int dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private bool HasOwnerLineOfSight(IntVec3 ownerCell, Thing target)
    {
        if (map == null || !ownerCell.IsValid || target == null || !target.Spawned || target.Map != map)
        {
            return false;
        }

        return GenSight.LineOfSight(ownerCell, target.Position, map);
    }

    private sealed class OwnerPawnWindowCache
    {
        public OwnerPawnWindowCache(int ownerThingId)
        {
            OwnerThingId = ownerThingId;
        }

        public int OwnerThingId { get; }
        public List<Pawn> Within50 { get; } = new();
        public List<Pawn> Within75 { get; } = new();
    }

    private readonly struct HostileCacheKey : IEquatable<HostileCacheKey>
    {
        public HostileCacheKey(
            int ownerThingId,
            Faction referenceFaction,
            int radiusKey,
            bool requireOwnerTargetLineOfSight,
            bool includeHostileTurrets
        )
        {
            OwnerThingId = ownerThingId;
            ReferenceFaction = referenceFaction;
            RadiusKey = radiusKey;
            RequireOwnerTargetLineOfSight = requireOwnerTargetLineOfSight;
            IncludeHostileTurrets = includeHostileTurrets;
        }

        public int OwnerThingId { get; }

        public Faction ReferenceFaction { get; }

        public int RadiusKey { get; }

        public bool RequireOwnerTargetLineOfSight { get; }

        public bool IncludeHostileTurrets { get; }

        public bool Equals(HostileCacheKey other) =>
            OwnerThingId == other.OwnerThingId
            && ReferenceEquals(ReferenceFaction, other.ReferenceFaction)
            && RadiusKey == other.RadiusKey
            && RequireOwnerTargetLineOfSight == other.RequireOwnerTargetLineOfSight
            && IncludeHostileTurrets == other.IncludeHostileTurrets;

        public override bool Equals(object obj) => obj is HostileCacheKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = OwnerThingId;
                hash = (hash * 397) ^ (ReferenceFaction?.GetHashCode() ?? 0);
                hash = (hash * 397) ^ RadiusKey;
                hash = (hash * 397) ^ RequireOwnerTargetLineOfSight.GetHashCode();
                hash = (hash * 397) ^ IncludeHostileTurrets.GetHashCode();
                return hash;
            }
        }
    }
}
