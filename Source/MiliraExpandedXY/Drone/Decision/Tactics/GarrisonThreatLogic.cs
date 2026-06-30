using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal readonly struct GarrisonThreatQueryResult
{
    public static readonly GarrisonThreatQueryResult None = new(
        found: false,
        target: null,
        ownerDistance: float.MaxValue,
        susRingCells: 0f,
        dangerRingCells: 0f,
        effectiveTier: 0
    );

    public GarrisonThreatQueryResult(
        bool found,
        Pawn target,
        float ownerDistance,
        float susRingCells,
        float dangerRingCells,
        int effectiveTier
    )
    {
        Found = found;
        Target = target;
        OwnerDistance = ownerDistance;
        SusRingCells = susRingCells;
        DangerRingCells = dangerRingCells;
        EffectiveTier = effectiveTier;
    }

    public bool Found { get; }

    public Pawn Target { get; }

    public float OwnerDistance { get; }

    public float SusRingCells { get; }

    public float DangerRingCells { get; }

    public int EffectiveTier { get; }

    public bool IsInDangerRing => Found && OwnerDistance <= DangerRingCells;
}

internal static class GarrisonThreatLogic
{
    private readonly struct CacheKey : IEquatable<CacheKey>
    {
        public CacheKey(int droneThingId, string behaviorId, int tick)
        {
            DroneThingId = droneThingId;
            BehaviorId = behaviorId ?? string.Empty;
            Tick = tick;
        }

        public int DroneThingId { get; }

        public string BehaviorId { get; }

        public int Tick { get; }

        public bool Equals(CacheKey other) =>
            DroneThingId == other.DroneThingId && Tick == other.Tick && string.Equals(BehaviorId, other.BehaviorId, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is CacheKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = DroneThingId;
                hash = (hash * 397) ^ Tick;
                hash = (hash * 397) ^ BehaviorId.GetHashCode();
                return hash;
            }
        }
    }

    private static readonly Dictionary<CacheKey, GarrisonThreatQueryResult> CachedByTick = new();

    public static GarrisonThreatQueryResult Resolve(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        ThingWithComps droneThing = context?.DroneThing;
        if (droneThing == null || spec == null)
        {
            return GarrisonThreatQueryResult.None;
        }

        CacheKey cacheKey = new(droneThing.thingIDNumber, spec.BehaviorId, context.CurrentTick());
        if (CachedByTick.TryGetValue(cacheKey, out GarrisonThreatQueryResult cached))
        {
            return cached;
        }

        GarrisonThreatQueryResult resolved = ResolveUncached(context, spec);
        CachedByTick[cacheKey] = resolved;
        return resolved;
    }

    private static GarrisonThreatQueryResult ResolveUncached(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        DecisionUnitGarrisonThreatRuntimeParams threatParams = spec.RuntimeParams.GarrisonThreat;
        float susRingCells = threatParams.SusRingCells;
        float dangerRingCells = threatParams.DangerRingCells;
        int dangerTierBonus = threatParams.DangerTierBonus;

        Pawn target = CombatThreatQueries.TryPickNearestHostileByOwnerDistance(
            context,
            susRingCells,
            requireOwnerTargetLineOfSight: true
        );
        if (target == null)
        {
            return new GarrisonThreatQueryResult(
                found: false,
                target: null,
                ownerDistance: float.MaxValue,
                susRingCells: susRingCells,
                dangerRingCells: dangerRingCells,
                effectiveTier: 0
            );
        }

        IntVec3 ownerCell = OwnerEngageSpatial.ResolveOwnerEngageOriginCell(context);
        if (!ownerCell.IsValid)
        {
            return GarrisonThreatQueryResult.None;
        }

        float ownerDistance = ownerCell.DistanceTo(target.Position);
        int effectiveTier = spec.Tier;
        if (ownerDistance <= dangerRingCells)
        {
            effectiveTier += dangerTierBonus;
        }
        effectiveTier = Mathf.Clamp(effectiveTier, 1, 99);

        return new GarrisonThreatQueryResult(
            found: true,
            target: target,
            ownerDistance: ownerDistance,
            susRingCells: susRingCells,
            dangerRingCells: dangerRingCells,
            effectiveTier: effectiveTier
        );
    }

}
