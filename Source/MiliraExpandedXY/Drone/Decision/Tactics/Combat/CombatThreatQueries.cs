using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Combat;

public static class CombatThreatQueries
{
    private const float DefaultCandidateRadiusCells = 50f;
    private const float TieEps = 0.01f;

    private struct HostileCandidate
    {
        public Thing Target;
        public float OwnerDistance;
        public float DroneDistance;
    }

    public static float GetMinOwnerDistanceInWindow(
        DroneRuntimeContext context,
        float maxOwnerCellsFromAnchor = -1f,
        bool requireOwnerTargetLineOfSight = false
    )
    {
        float min = float.MaxValue;
        EnumerateHostilesInWindow(context, maxOwnerCellsFromAnchor, requireOwnerTargetLineOfSight, (pawn, dOwner, _) =>
        {
            if (dOwner < min)
            {
                min = dOwner;
            }
        });
        return min;
    }

    public static Pawn TryPickNearestHostileByOwnerDistance(
        DroneRuntimeContext context,
        float maxOwnerCellsFromAnchor = -1f,
        bool requireOwnerTargetLineOfSight = false
    )
    {
        Pawn best = null;
        float bestDOwner = float.MaxValue;
        float bestDroneDist = float.MaxValue;

        EnumerateHostilesInWindow(context, maxOwnerCellsFromAnchor, requireOwnerTargetLineOfSight, (pawn, dOwner, dDrone) =>
        {
            if (best == null)
            {
                best = pawn;
                bestDOwner = dOwner;
                bestDroneDist = dDrone;
                return;
            }

            if (dOwner < bestDOwner - TieEps)
            {
                best = pawn;
                bestDOwner = dOwner;
                bestDroneDist = dDrone;
            }
            else if (Mathf.Abs(dOwner - bestDOwner) <= TieEps && dDrone < bestDroneDist)
            {
                best = pawn;
                bestDOwner = dOwner;
                bestDroneDist = dDrone;
            }
        });

        return best;
    }

    public static List<Pawn> GetHostilesInWindowSortedByOwnerDistance(
        DroneRuntimeContext context,
        float maxOwnerCellsFromAnchor = -1f,
        bool requireOwnerTargetLineOfSight = false,
        int maxResults = -1
    )
    {
        List<HostileCandidate> candidates = new();
        EnumerateHostilesInWindow(context, maxOwnerCellsFromAnchor, requireOwnerTargetLineOfSight, (pawn, dOwner, dDrone) =>
        {
            HostileCandidate candidate = new()
            {
                Target = pawn,
                OwnerDistance = dOwner,
                DroneDistance = dDrone,
            };
            if (maxResults > 0)
            {
                AddSortedLimited(candidates, candidate, maxResults, byOwnerDistance: true);
                return;
            }

            candidates.Add(candidate);
        });
        if (maxResults <= 0)
        {
            candidates.Sort(CompareByOwnerDistance);
        }

        int count = maxResults > 0 ? Math.Min(maxResults, candidates.Count) : candidates.Count;
        List<Pawn> ordered = new(count);
        for (int i = 0; i < count; i++)
        {
            if (candidates[i].Target is Pawn pawn)
            {
                ordered.Add(pawn);
            }
        }

        return ordered;
    }

    public static List<Pawn> GetHostilesInWindowSortedByDroneDistance(
        DroneRuntimeContext context,
        float maxOwnerCellsFromAnchor = -1f,
        bool requireOwnerTargetLineOfSight = false,
        int maxResults = -1
    )
    {
        List<HostileCandidate> candidates = new();
        EnumerateHostilesInWindow(context, maxOwnerCellsFromAnchor, requireOwnerTargetLineOfSight, (pawn, dOwner, dDrone) =>
        {
            HostileCandidate candidate = new()
            {
                Target = pawn,
                OwnerDistance = dOwner,
                DroneDistance = dDrone,
            };
            if (maxResults > 0)
            {
                AddSortedLimited(candidates, candidate, maxResults, byOwnerDistance: false);
                return;
            }

            candidates.Add(candidate);
        });
        if (maxResults <= 0)
        {
            candidates.Sort(CompareByDroneDistance);
        }

        int count = maxResults > 0 ? Math.Min(maxResults, candidates.Count) : candidates.Count;
        List<Pawn> ordered = new(count);
        for (int i = 0; i < count; i++)
        {
            if (candidates[i].Target is Pawn pawn)
            {
                ordered.Add(pawn);
            }
        }

        return ordered;
    }

    public static List<Thing> GetHostileTargetsInWindowSortedByDroneDistance(
        DroneRuntimeContext context,
        float maxOwnerCellsFromAnchor = -1f,
        bool requireOwnerTargetLineOfSight = false,
        bool includeHostileTurrets = false,
        int maxResults = -1
    )
    {
        List<HostileCandidate> candidates = new();
        EnumerateHostileTargetsInWindow(context, maxOwnerCellsFromAnchor, requireOwnerTargetLineOfSight, includeHostileTurrets, (target, dOwner, dDrone) =>
        {
            HostileCandidate candidate = new()
            {
                Target = target,
                OwnerDistance = dOwner,
                DroneDistance = dDrone,
            };
            if (maxResults > 0)
            {
                AddSortedLimited(candidates, candidate, maxResults, byOwnerDistance: false);
                return;
            }

            candidates.Add(candidate);
        });
        if (maxResults <= 0)
        {
            candidates.Sort(CompareByDroneDistance);
        }

        int count = maxResults > 0 ? Math.Min(maxResults, candidates.Count) : candidates.Count;
        List<Thing> ordered = new(count);
        for (int i = 0; i < count; i++)
        {
            ordered.Add(candidates[i].Target);
        }

        return ordered;
    }

    private static void EnumerateHostilesInWindow(
        DroneRuntimeContext context,
        float maxOwnerCellsFromAnchor,
        bool requireOwnerTargetLineOfSight,
        Action<Pawn, float, float> onHostile
    )
    {
        EnumerateHostileTargetsInWindow(context, maxOwnerCellsFromAnchor, requireOwnerTargetLineOfSight, false, (target, dOwner, dDrone) =>
        {
            if (target is Pawn pawn)
            {
                onHostile(pawn, dOwner, dDrone);
            }
        });
    }

    private static void EnumerateHostileTargetsInWindow(
        DroneRuntimeContext context,
        float maxOwnerCellsFromAnchor,
        bool requireOwnerTargetLineOfSight,
        bool includeHostileTurrets,
        Action<Thing, float, float> onHostile
    )
    {
        Thing droneThing = context?.DroneThing;
        if (droneThing == null || droneThing.Map == null)
        {
            return;
        }

        IntVec3 anchorCell =
            context.OwnerThing != null ? context.OwnerThing.Position : context.GetDroneLogicCell();
        Faction referenceFaction = context.GetReferenceFaction();
        if (referenceFaction == null)
        {
            return;
        }

        float maxDistance = maxOwnerCellsFromAnchor >= 0f ? maxOwnerCellsFromAnchor : DefaultCandidateRadiusCells;
        if (TryEnumerateCachedOwnerHostiles(
                context,
                referenceFaction,
                maxDistance,
                requireOwnerTargetLineOfSight,
                includeHostileTurrets,
                onHostile))
        {
            return;
        }

        float maxDistanceSq = maxDistance * maxDistance;
        IReadOnlyList<Pawn> pawnCandidates = TryGetCachedOwnerPawnCandidates(context, maxDistance, out IReadOnlyList<Pawn> cachedPawns)
            ? cachedPawns
            : droneThing.Map.mapPawns.AllPawnsSpawned;
        for (int i = 0; i < pawnCandidates.Count; i++)
        {
            Pawn hostile = pawnCandidates[i];
            if (hostile == null || !context.IsPawnAttackable(hostile) || !hostile.HostileTo(referenceFaction))
            {
                continue;
            }

            float dOwnerSq = DistanceSquared(anchorCell, hostile.Position);
            if (dOwnerSq > maxDistanceSq)
            {
                continue;
            }

            if (requireOwnerTargetLineOfSight && !HasOwnerLineOfSight(context, anchorCell, hostile))
            {
                continue;
            }

            float dOwner = Mathf.Sqrt(dOwnerSq);
            float dDrone = context.HorizontalDistanceToDrawPos(hostile);
            onHostile(hostile, dOwner, dDrone);
        }

        if (!includeHostileTurrets)
        {
            return;
        }

        IReadOnlyList<Thing> turrets = droneThing.Map.GetComponent<MapComponent_AutoSeekTurretCache>()?.CachedTurrets;
        if (turrets == null)
        {
            return;
        }

        for (int i = 0; i < turrets.Count; i++)
        {
            Thing hostile = turrets[i];
            if (!context.IsThingAttackable(hostile)
                || !IsHostileThing(hostile, referenceFaction))
            {
                continue;
            }

            float dOwnerSq = DistanceSquared(anchorCell, hostile.Position);
            if (dOwnerSq > maxDistanceSq)
            {
                continue;
            }

            if (requireOwnerTargetLineOfSight && !HasOwnerLineOfSight(context, anchorCell, hostile))
            {
                continue;
            }

            float dOwner = Mathf.Sqrt(dOwnerSq);
            float dDrone = context.HorizontalDistanceToDrawPos(hostile);
            onHostile(hostile, dOwner, dDrone);
        }
    }

    private static bool HasOwnerLineOfSight(DroneRuntimeContext context, IntVec3 ownerCell, Thing hostile)
    {
        Thing droneThing = context?.DroneThing;
        Map map = droneThing?.Map;
        if (map == null || !ownerCell.IsValid || hostile == null || !hostile.Spawned || hostile.Map != map)
        {
            return false;
        }

        return GenSight.LineOfSight(ownerCell, hostile.Position, map);
    }

    private static bool TryEnumerateCachedOwnerHostiles(
        DroneRuntimeContext context,
        Faction referenceFaction,
        float maxOwnerCellsFromAnchor,
        bool requireOwnerTargetLineOfSight,
        bool includeHostileTurrets,
        Action<Thing, float, float> onHostile
    )
    {
        Pawn ownerPawn = context?.OwnerPawn;
        Map map = context?.DroneThing?.Map;
        if (ownerPawn == null || map == null || ownerPawn.Map != map)
        {
            return false;
        }

        MapComponent_DroneOwnerPawnCache cache = map.GetComponent<MapComponent_DroneOwnerPawnCache>();
        if (cache?.TryGetCachedHostiles(
                ownerPawn,
                referenceFaction,
                maxOwnerCellsFromAnchor,
                requireOwnerTargetLineOfSight,
                includeHostileTurrets,
                out IReadOnlyList<OwnerHostileWindowEntry> entries) != true)
        {
            return false;
        }

        for (int i = 0; i < entries.Count; i++)
        {
            Thing hostile = entries[i].Target;
            if (!context.IsThingAttackable(hostile) || !IsHostileThing(hostile, referenceFaction))
            {
                continue;
            }

            onHostile(hostile, entries[i].OwnerDistance, context.HorizontalDistanceToDrawPos(hostile));
        }

        return true;
    }

    private static bool IsHostileThing(Thing thing, Faction referenceFaction)
    {
        if (thing == null || referenceFaction == null)
        {
            return false;
        }

        if (thing is Pawn pawn)
        {
            return pawn.HostileTo(referenceFaction);
        }

        return thing.Faction != null && thing.Faction.HostileTo(referenceFaction);
    }

    private static bool TryGetCachedOwnerPawnCandidates(
        DroneRuntimeContext context,
        float maxOwnerCellsFromAnchor,
        out IReadOnlyList<Pawn> candidates
    )
    {
        candidates = null;
        Pawn ownerPawn = context?.OwnerPawn;
        Map map = context?.DroneThing?.Map;
        if (ownerPawn == null || map == null || ownerPawn.Map != map)
        {
            return false;
        }

        return map.GetComponent<MapComponent_DroneOwnerPawnCache>()
            ?.TryGetCachedPawns(ownerPawn, maxOwnerCellsFromAnchor, out candidates) == true;
    }

    private static float DistanceSquared(IntVec3 a, IntVec3 b)
    {
        int dx = a.x - b.x;
        int dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private static int CompareByOwnerDistance(HostileCandidate a, HostileCandidate b)
    {
        if (a.OwnerDistance < b.OwnerDistance - TieEps)
        {
            return -1;
        }

        if (a.OwnerDistance > b.OwnerDistance + TieEps)
        {
            return 1;
        }

        return a.DroneDistance.CompareTo(b.DroneDistance);
    }

    private static int CompareByDroneDistance(HostileCandidate a, HostileCandidate b)
    {
        if (a.DroneDistance < b.DroneDistance - TieEps)
        {
            return -1;
        }

        if (a.DroneDistance > b.DroneDistance + TieEps)
        {
            return 1;
        }

        return a.OwnerDistance.CompareTo(b.OwnerDistance);
    }

    private static void AddSortedLimited(
        List<HostileCandidate> candidates,
        HostileCandidate candidate,
        int maxResults,
        bool byOwnerDistance
    )
    {
        int insertIndex = candidates.Count;
        for (int i = 0; i < candidates.Count; i++)
        {
            int comparison = byOwnerDistance
                ? CompareByOwnerDistance(candidate, candidates[i])
                : CompareByDroneDistance(candidate, candidates[i]);
            if (comparison < 0)
            {
                insertIndex = i;
                break;
            }
        }

        if (insertIndex >= maxResults)
        {
            return;
        }

        candidates.Insert(insertIndex, candidate);
        if (candidates.Count > maxResults)
        {
            candidates.RemoveAt(candidates.Count - 1);
        }
    }
}
