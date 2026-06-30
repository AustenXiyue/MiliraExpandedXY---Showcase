using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Path;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Planning;

internal static class DistanceClusterPiercePlanner
{
    private const float EdgeMarginCells = 3f;

    internal readonly struct PlannerParams
    {
        public readonly float CandidateRadiusCells = 50f;
        public readonly int MaxHostilesInWindow;
        public readonly float ClusterLinkDistCells;
        public readonly int MinClusterSize;
        public readonly float CorridorWidthCells;
        public readonly int CorridorDirectionCount;
        public readonly int CorridorOffsetSteps;
        public readonly int TopExecutableCandidates;
        public readonly int MaxDistCells;
        public readonly float PrepDistanceCells;
        public readonly float AfterDistanceCells;

        public PlannerParams(
            float candidateRadiusCells,
            int maxHostilesInWindow,
            float clusterLinkDistCells,
            int minClusterSize,
            float corridorWidthCells,
            int corridorDirectionCount,
            int corridorOffsetSteps,
            int topExecutableCandidates,
            int maxDistCells,
            float prepDistanceCells,
            float afterDistanceCells
        )
        {
            CandidateRadiusCells = Mathf.Max(0f, candidateRadiusCells);
            MaxHostilesInWindow = Mathf.Clamp(maxHostilesInWindow, 1, 128);
            ClusterLinkDistCells = Mathf.Max(0.5f, clusterLinkDistCells);
            MinClusterSize = Mathf.Max(1, minClusterSize);
            CorridorWidthCells = Mathf.Max(0.5f, corridorWidthCells);
            CorridorDirectionCount = Mathf.Clamp(corridorDirectionCount, 4, 64);
            CorridorOffsetSteps = Mathf.Max(0, corridorOffsetSteps);
            TopExecutableCandidates = Mathf.Clamp(topExecutableCandidates, 1, 16);
            MaxDistCells = Mathf.Max(2, maxDistCells);
            PrepDistanceCells = Mathf.Max(1f, prepDistanceCells);
            AfterDistanceCells = Mathf.Max(0f, afterDistanceCells);
        }
    }

    internal readonly struct PlannerDiagnostics
    {
        public readonly int HostileCount;
        public readonly int ClusterCount;
        public readonly int CorridorCount;
        public readonly int BestHitCount;
        public readonly int BestClusterHitCount;
        public readonly float BestScore;

        public PlannerDiagnostics(
            int hostileCount,
            int clusterCount,
            int corridorCount,
            int bestHitCount,
            int bestClusterHitCount,
            float bestScore
        )
        {
            HostileCount = hostileCount;
            ClusterCount = clusterCount;
            CorridorCount = corridorCount;
            BestHitCount = bestHitCount;
            BestClusterHitCount = bestClusterHitCount;
            BestScore = bestScore;
        }
    }

    internal readonly struct PlannerResult
    {
        public readonly IntVec3 StartCell;
        public readonly IntVec3 EndCell;
        public readonly Vector3 StartWorld;
        public readonly Vector3 EndWorld;
        public readonly IntVec3 ClusterCenterCell;
        public readonly int HitCount;
        public readonly int ClusterHitCount;
        public readonly int ClusterSize;
        public readonly float Score;
        public readonly PlannerDiagnostics Diagnostics;

        public PlannerResult(
            IntVec3 startCell,
            IntVec3 endCell,
            Vector3 startWorld,
            Vector3 endWorld,
            IntVec3 clusterCenterCell,
            int hitCount,
            int clusterHitCount,
            int clusterSize,
            float score,
            PlannerDiagnostics diagnostics
        )
        {
            StartCell = startCell;
            EndCell = endCell;
            startWorld.y = 0f;
            endWorld.y = 0f;
            StartWorld = startWorld;
            EndWorld = endWorld;
            ClusterCenterCell = clusterCenterCell;
            HitCount = hitCount;
            ClusterHitCount = clusterHitCount;
            ClusterSize = clusterSize;
            Score = score;
            Diagnostics = diagnostics;
        }
    }

    private readonly struct WindowHostile
    {
        public readonly Vector3 Pos;
        public readonly IntVec3 Cell;
        public readonly int PawnThingId;

        public WindowHostile(Vector3 pos, IntVec3 cell, int pawnThingId)
        {
            Pos = pos;
            Cell = cell;
            PawnThingId = pawnThingId;
        }
    }

    private sealed class Cluster
    {
        public readonly List<int> Members = new();
        public Vector3 Center;
        public IntVec3 CenterCell;
        public Vector3 PrimaryDir;
    }

    private readonly struct CorridorCandidate
    {
        public readonly int ClusterIndex;
        public readonly Vector3 Start;
        public readonly Vector3 End;
        public readonly Vector3 Dir;
        public readonly int HitCount;
        public readonly int ClusterHitCount;
        public readonly int ClusterSize;
        public readonly float WeightedHitScore;
        public readonly float WeightedClusterHitScore;
        public readonly float Score;

        public CorridorCandidate(
            int clusterIndex,
            Vector3 start,
            Vector3 end,
            Vector3 dir,
            int hitCount,
            int clusterHitCount,
            int clusterSize,
            float weightedHitScore,
            float weightedClusterHitScore,
            float score
        )
        {
            ClusterIndex = clusterIndex;
            Start = start;
            End = end;
            Dir = dir;
            HitCount = hitCount;
            ClusterHitCount = clusterHitCount;
            ClusterSize = clusterSize;
            WeightedHitScore = weightedHitScore;
            WeightedClusterHitScore = weightedClusterHitScore;
            Score = score;
        }
    }

    internal static bool HasViableCluster(
        Map map,
        Faction referenceFaction,
        IntVec3 ownerAnchorCell,
        Vector3 ownerAnchorPos,
        PlannerParams p,
        out PlannerDiagnostics diagnostics
    )
    {
        diagnostics = new PlannerDiagnostics(0, 0, 0, 0, 0, float.NegativeInfinity);
        if (!TryCollectWindowHostiles(map, referenceFaction, ownerAnchorCell, ownerAnchorPos, p, out List<WindowHostile> hostiles))
        {
            return false;
        }

        List<Cluster> clusters = BuildClusters(hostiles, ownerAnchorPos, p);
        diagnostics = new PlannerDiagnostics(hostiles.Count, clusters.Count, 0, 0, 0, float.NegativeInfinity);
        return clusters.Count > 0;
    }

    internal static bool TryPlan(
        Map map,
        Faction referenceFaction,
        IntVec3 ownerAnchorCell,
        Vector3 ownerAnchorPos,
        Vector3? prepWorld,
        PlannerParams p,
        out PlannerResult result
    )
    {
        result = default;
        Vector3 planAnchorPos = ownerAnchorPos;
        IntVec3 planAnchorCell = ownerAnchorCell;

        if (!TryCollectWindowHostiles(map, referenceFaction, planAnchorCell, planAnchorPos, p, out List<WindowHostile> hostiles))
        {
            return false;
        }

        List<Cluster> clusters = BuildClusters(hostiles, planAnchorPos, p);
        if (clusters.Count == 0)
        {
            return false;
        }

        List<CorridorCandidate> corridors = prepWorld.HasValue
            ? EnumeratePrepOriginCorridors(map, prepWorld.Value, hostiles, clusters, p)
            : EnumerateCorridors(map, planAnchorPos, hostiles, clusters, p);
        if (corridors.Count == 0)
        {
            return false;
        }

        corridors.Sort((a, b) => b.Score.CompareTo(a.Score));
        CorridorCandidate bestCandidate = corridors[0];
        PlannerDiagnostics diagnostics = new(
            hostiles.Count,
            clusters.Count,
            corridors.Count,
            bestCandidate.HitCount,
            bestCandidate.ClusterHitCount,
            bestCandidate.Score
        );

        int limit = Mathf.Min(p.TopExecutableCandidates, corridors.Count);
        for (int i = 0; i < limit; i++)
        {
            CorridorCandidate candidate = corridors[i];
            if (!TryValidateCandidate(map, planAnchorPos, prepWorld, p, candidate, out Vector3 start, out Vector3 end))
            {
                continue;
            }

            Cluster cluster = clusters[candidate.ClusterIndex];
            result = new PlannerResult(
                start.ToIntVec3(),
                end.ToIntVec3(),
                start,
                end,
                cluster.CenterCell,
                candidate.HitCount,
                candidate.ClusterHitCount,
                candidate.ClusterSize,
                candidate.Score,
                diagnostics
            );
            return true;
        }

        return false;
    }

    private static bool TryCollectWindowHostiles(
        Map map,
        Faction referenceFaction,
        IntVec3 ownerAnchorCell,
        Vector3 ownerAnchorPos,
        PlannerParams p,
        out List<WindowHostile> hostiles
    )
    {
        hostiles = new();
        if (map == null || referenceFaction == null)
        {
            return false;
        }

        IntVec3 anchor = ownerAnchorCell.IsValid && ownerAnchorCell.InBounds(map)
            ? ownerAnchorCell
            : ownerAnchorPos.ToIntVec3();
        if (!anchor.IsValid || !anchor.InBounds(map))
        {
            anchor = new IntVec3(map.Size.x / 2, 0, map.Size.z / 2);
        }

        float candidateRadiusSq = p.CandidateRadiusCells * p.CandidateRadiusCells;
        IReadOnlyList<Pawn> allSpawned = map.mapPawns.AllPawnsSpawned;
        for (int i = 0; i < allSpawned.Count; i++)
        {
            Pawn pawn = allSpawned[i];
            if (!IsHostileCandidate(pawn, map, referenceFaction)
                || DistanceSquared(anchor, pawn.Position) > candidateRadiusSq)
            {
                continue;
            }

            Vector3 pos = pawn.DrawPos;
            pos.y = 0f;
            hostiles.Add(new WindowHostile(pos, pawn.Position, pawn.thingIDNumber));
        }

        if (hostiles.Count == 0)
        {
            return false;
        }

        hostiles.Sort((a, b) =>
        {
            float da = (a.Pos - ownerAnchorPos).sqrMagnitude;
            float db = (b.Pos - ownerAnchorPos).sqrMagnitude;
            return da.CompareTo(db);
        });

        if (hostiles.Count > p.MaxHostilesInWindow)
        {
            hostiles.RemoveRange(p.MaxHostilesInWindow, hostiles.Count - p.MaxHostilesInWindow);
        }

        return hostiles.Count > 0;
    }

    private static List<Cluster> BuildClusters(List<WindowHostile> hostiles, Vector3 ownerAnchorPos, PlannerParams p)
    {
        List<Cluster> clusters = new();
        if (hostiles == null || hostiles.Count == 0)
        {
            return clusters;
        }

        float linkDistSq = p.ClusterLinkDistCells * p.ClusterLinkDistCells;
        bool[] visited = new bool[hostiles.Count];
        List<int> scratch = new();

        for (int i = 0; i < hostiles.Count; i++)
        {
            if (visited[i])
            {
                continue;
            }

            scratch.Clear();
            scratch.Add(i);
            visited[i] = true;

            for (int cursor = 0; cursor < scratch.Count; cursor++)
            {
                int idx = scratch[cursor];
                Vector3 a = hostiles[idx].Pos;
                for (int j = 0; j < hostiles.Count; j++)
                {
                    if (visited[j])
                    {
                        continue;
                    }

                    Vector3 d = hostiles[j].Pos - a;
                    d.y = 0f;
                    if (d.sqrMagnitude > linkDistSq)
                    {
                        continue;
                    }

                    visited[j] = true;
                    scratch.Add(j);
                }
            }

            if (scratch.Count < p.MinClusterSize)
            {
                continue;
            }

            Cluster cluster = new();
            cluster.Members.AddRange(scratch);

            Vector3 sum = Vector3.zero;
            IntVec3 centerCell = IntVec3.Invalid;
            float bestOwnerDistSq = float.PositiveInfinity;
            for (int m = 0; m < cluster.Members.Count; m++)
            {
                WindowHostile hostile = hostiles[cluster.Members[m]];
                sum += hostile.Pos;
                float ownerDistSq = (hostile.Pos - ownerAnchorPos).sqrMagnitude;
                if (ownerDistSq < bestOwnerDistSq)
                {
                    bestOwnerDistSq = ownerDistSq;
                    centerCell = hostile.Cell;
                }
            }

            cluster.Center = sum / cluster.Members.Count;
            cluster.Center.y = 0f;
            cluster.CenterCell = centerCell.IsValid ? centerCell : cluster.Center.ToIntVec3();
            cluster.PrimaryDir = ResolvePrimaryDir(hostiles, cluster, ownerAnchorPos);
            clusters.Add(cluster);
        }

        return clusters;
    }

    private static Vector3 ResolvePrimaryDir(List<WindowHostile> hostiles, Cluster cluster, Vector3 ownerAnchorPos)
    {
        float bestSq = 0f;
        Vector3 bestDir = Vector3.zero;

        for (int i = 0; i < cluster.Members.Count; i++)
        {
            Vector3 a = hostiles[cluster.Members[i]].Pos;
            for (int j = i + 1; j < cluster.Members.Count; j++)
            {
                Vector3 delta = hostiles[cluster.Members[j]].Pos - a;
                delta.y = 0f;
                float sq = delta.sqrMagnitude;
                if (sq <= bestSq)
                {
                    continue;
                }

                bestSq = sq;
                bestDir = delta;
            }
        }

        if (bestDir.sqrMagnitude < 0.0001f)
        {
            bestDir = cluster.Center - ownerAnchorPos;
            bestDir.y = 0f;
        }

        if (bestDir.sqrMagnitude < 0.0001f)
        {
            return Vector3.right;
        }

        return bestDir.normalized;
    }

    private static List<CorridorCandidate> EnumerateCorridors(
        Map map,
        Vector3 ownerAnchorPos,
        List<WindowHostile> hostiles,
        List<Cluster> clusters,
        PlannerParams p
    )
    {
        List<CorridorCandidate> corridors = new();
        float halfLength = p.MaxDistCells * 0.5f;
        float offsetStride = Mathf.Max(0.5f, p.CorridorWidthCells * 0.5f);
        float halfWidth = p.CorridorWidthCells * 0.5f;

        for (int ci = 0; ci < clusters.Count; ci++)
        {
            Cluster cluster = clusters[ci];
            float baseAngle = Mathf.Atan2(cluster.PrimaryDir.z, cluster.PrimaryDir.x);
            HashSet<int> clusterMembers = new HashSet<int>(cluster.Members);

            for (int dirIndex = 0; dirIndex < p.CorridorDirectionCount; dirIndex++)
            {
                float angle = baseAngle + (Mathf.PI * 2f * dirIndex / p.CorridorDirectionCount);
                Vector3 dir = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 normal = new(-dir.z, 0f, dir.x);

                for (int offsetIndex = -p.CorridorOffsetSteps; offsetIndex <= p.CorridorOffsetSteps; offsetIndex++)
                {
                    Vector3 center = cluster.Center + (normal * offsetIndex * offsetStride);
                    Vector3 start = center - (dir * halfLength);
                    Vector3 end = center + (dir * halfLength);

                    ScoreCorridor(hostiles, clusterMembers, start, dir, p.MaxDistCells, halfWidth, map, out int hitCount, out int clusterHitCount, out float weightedHitScore, out float weightedClusterHitScore, out float span, out _, out _);
                    if (hitCount < p.MinClusterSize || clusterHitCount < p.MinClusterSize)
                    {
                        continue;
                    }

                    float score = weightedHitScore * 10f;
                    score += weightedClusterHitScore * 4f;
                    score += span * 0.75f;
                    score -= Mathf.Abs(offsetIndex) * 0.5f;
                    if (DistancePointToSegment(ownerAnchorPos, start, end) < 1.5f)
                    {
                        score -= 40f;
                    }
                    score -= EdgePenalty(map, start, end, p);

                    corridors.Add(new CorridorCandidate(
                        ci,
                        start,
                        end,
                        dir,
                        hitCount,
                        clusterHitCount,
                        cluster.Members.Count,
                        weightedHitScore,
                        weightedClusterHitScore,
                        score
                    ));
                }
            }
        }

        return corridors;
    }

    private static List<CorridorCandidate> EnumeratePrepOriginCorridors(
        Map map,
        Vector3 prepWorld,
        List<WindowHostile> hostiles,
        List<Cluster> clusters,
        PlannerParams p
    )
    {
        List<CorridorCandidate> corridors = new();
        prepWorld.y = 0f;
        float halfWidth = p.CorridorWidthCells * 0.5f;
        int angleSlotCount = Mathf.Max(16, p.CorridorDirectionCount * 4);
        int scanDirectionCount = Mathf.Max(8, p.CorridorDirectionCount * 2);

        for (int ci = 0; ci < clusters.Count; ci++)
        {
            Cluster cluster = clusters[ci];
            HashSet<int> clusterMembers = new(cluster.Members);
            HashSet<int> seenAngles = new();

            Vector3 toCenter = cluster.Center - prepWorld;
            toCenter.y = 0f;
            float baseAngle = toCenter.sqrMagnitude > 0.0001f
                ? Mathf.Atan2(toCenter.z, toCenter.x)
                : Mathf.Atan2(cluster.PrimaryDir.z, cluster.PrimaryDir.x);

            for (int dirIndex = 0; dirIndex < scanDirectionCount; dirIndex++)
            {
                float angle = baseAngle + (Mathf.PI * 2f * dirIndex / scanDirectionCount);
                Vector3 dir = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                int angleSlot = Mathf.RoundToInt(angle / (Mathf.PI * 2f) * angleSlotCount);
                if (seenAngles.Add(angleSlot))
                {
                    AddPrepOriginCandidate(corridors, map, prepWorld, hostiles, clusterMembers, cluster, dir, toCenter, p, ci, halfWidth);
                }
            }

            if (toCenter.sqrMagnitude > 0.0001f)
            {
                float centerAngle = Mathf.Atan2(toCenter.z, toCenter.x);
                int angleSlot = Mathf.RoundToInt(centerAngle / (Mathf.PI * 2f) * angleSlotCount);
                if (seenAngles.Add(angleSlot))
                {
                    AddPrepOriginCandidate(corridors, map, prepWorld, hostiles, clusterMembers, cluster, toCenter, toCenter, p, ci, halfWidth);
                }
            }
        }

        return corridors;
    }

    private static void AddPrepOriginCandidate(
        List<CorridorCandidate> corridors,
        Map map,
        Vector3 prepWorld,
        List<WindowHostile> hostiles,
        HashSet<int> clusterMembers,
        Cluster cluster,
        Vector3 dir,
        Vector3 toCenter,
        PlannerParams p,
        int clusterIndex,
        float halfWidth
    )
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
        {
            return;
        }

        dir.Normalize();
        float searchLength = Mathf.Max(p.MaxDistCells, p.PrepDistanceCells + p.MaxDistCells);
        ScoreCorridor(hostiles, clusterMembers, prepWorld, dir, searchLength, halfWidth, map, out int hitCount, out int clusterHitCount, out float weightedHitScore, out float weightedClusterHitScore, out float span, out float minProj, out float maxProj);
        if (hitCount < p.MinClusterSize || clusterHitCount < p.MinClusterSize)
        {
            return;
        }

        float desiredLength = Mathf.Clamp(span + p.CorridorWidthCells, 2f, p.MaxDistCells);
        float centerAlong = (minProj + maxProj) * 0.5f;
        float startAlong = Mathf.Max(0f, centerAlong - desiredLength * 0.5f);
        float maxStartAlong = Mathf.Max(0f, searchLength - desiredLength);
        startAlong = Mathf.Min(startAlong, maxStartAlong);
        float endAlong = startAlong + desiredLength;
        Vector3 start = prepWorld + dir * startAlong;
        Vector3 end = prepWorld + dir * endAlong;

        float score = weightedHitScore * 10f;
        score += weightedClusterHitScore * 4f;
        score += span * 0.75f;
        if (toCenter.sqrMagnitude > 0.0001f)
        {
            score += Mathf.Max(0f, Vector3.Dot(dir, toCenter.normalized)) * 3f;
        }
        score -= EdgePenalty(map, prepWorld, end, p);

        corridors.Add(new CorridorCandidate(
            clusterIndex,
            start,
            end,
            dir,
            hitCount,
            clusterHitCount,
            cluster.Members.Count,
            weightedHitScore,
            weightedClusterHitScore,
            score
        ));
    }

    private static void ScoreCorridor(
        List<WindowHostile> hostiles,
        HashSet<int> clusterMembers,
        Vector3 start,
        Vector3 dir,
        float segmentLength,
        float halfWidth,
        Map map,
        out int hitCount,
        out int clusterHitCount,
        out float weightedHitScore,
        out float weightedClusterHitScore,
        out float span,
        out float minProj,
        out float maxProj
    )
    {
        hitCount = 0;
        clusterHitCount = 0;
        weightedHitScore = 0f;
        weightedClusterHitScore = 0f;
        minProj = float.PositiveInfinity;
        maxProj = float.NegativeInfinity;
        int nowTick = Find.TickManager?.TicksGame ?? 0;

        for (int i = 0; i < hostiles.Count; i++)
        {
            Vector3 delta = hostiles[i].Pos - start;
            delta.y = 0f;
            float along = Vector3.Dot(delta, dir);
            if (along < 0f || along > segmentLength)
            {
                continue;
            }

            Vector3 lateral = delta - dir * along;
            lateral.y = 0f;
            if (lateral.sqrMagnitude > halfWidth * halfWidth)
            {
                continue;
            }

            hitCount++;
            float weight = 1f;
            PiercePawnWeightRegistry.TryGetPawnWeightMultiplier(map, hostiles[i].PawnThingId, nowTick, out weight);
            weightedHitScore += weight;
            if (clusterMembers.Contains(i))
            {
                clusterHitCount++;
                weightedClusterHitScore += weight;
            }

            minProj = Mathf.Min(minProj, along);
            maxProj = Mathf.Max(maxProj, along);
        }

        span = hitCount > 1 ? maxProj - minProj : 0f;
    }

    private static bool TryValidateCandidate(
        Map map,
        Vector3 ownerAnchorPos,
        Vector3? prepWorld,
        PlannerParams p,
        CorridorCandidate candidate,
        out Vector3 start,
        out Vector3 end
    )
    {
        Vector3 dir = candidate.Dir;
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-8f)
        {
            start = Vector3.zero;
            end = Vector3.zero;
            return false;
        }

        dir.Normalize();
        if (prepWorld.HasValue)
        {
            Vector3 prep = prepWorld.Value;
            prep.y = 0f;
            float startAlong = Mathf.Max(0f, Vector3.Dot(candidate.Start - prep, dir));
            float endAlong = Mathf.Max(startAlong, Vector3.Dot(candidate.End - prep, dir));
            start = MapBoundsUtility.PointAlongRayInsideInnerPlayBounds(prep, dir, startAlong, map, EdgeMarginCells);
            end = MapBoundsUtility.PointAlongRayInsideInnerPlayBounds(prep, dir, endAlong, map, EdgeMarginCells);
        }
        else
        {
            start = MapBoundsUtility.ClampWorldToInnerPlayBounds(candidate.Start, map, EdgeMarginCells);
            end = MapBoundsUtility.ClampWorldToInnerPlayBounds(candidate.End, map, EdgeMarginCells);
        }

        start.y = 0f;
        end.y = 0f;

        Vector3 validatedDir = end - start;
        validatedDir.y = 0f;
        if (validatedDir.sqrMagnitude < 4f)
        {
            return false;
        }

        dir = validatedDir.normalized;
        if (!prepWorld.HasValue && DistancePointToSegment(ownerAnchorPos, start, end) < 1.5f)
        {
            return false;
        }

        if (!prepWorld.HasValue && !PierceLinePlanner.TryGetMarginPointAlongRay(
                start,
                -dir,
                map,
                EdgeMarginCells,
                p.PrepDistanceCells,
                out _))
        {
            return false;
        }

        Vector3 afterPoint = prepWorld.HasValue
            ? MapBoundsUtility.PointAlongRayInsideInnerPlayBounds(end, dir, Mathf.Max(0f, p.AfterDistanceCells), map, EdgeMarginCells)
            : MapBoundsUtility.ClampWorldToInnerPlayBounds(
                end + (dir * Mathf.Max(0f, p.AfterDistanceCells)),
                map,
                EdgeMarginCells);
        afterPoint.y = 0f;
        if ((afterPoint - end).sqrMagnitude < 0.25f)
        {
            return false;
        }

        if (prepWorld.HasValue)
        {
            float forward = Vector3.Dot(start - prepWorld.Value, dir);
            if (forward < -0.01f)
            {
                return false;
            }
        }

        return true;
    }

    private static float DistancePointToSegment(Vector3 point, Vector3 start, Vector3 end)
    {
        Vector3 a = start;
        Vector3 b = end;
        Vector3 p = point;
        a.y = 0f;
        b.y = 0f;
        p.y = 0f;
        Vector3 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 1e-6f)
        {
            return (p - a).magnitude;
        }

        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
        return (p - (a + ab * t)).magnitude;
    }

    private static float EdgePenalty(Map map, Vector3 start, Vector3 end, PlannerParams p)
    {
        float minDist = Mathf.Min(
            Mathf.Min(start.x, map.Size.x - 1 - start.x),
            Mathf.Min(start.z, map.Size.z - 1 - start.z));
        minDist = Mathf.Min(
            minDist,
            Mathf.Min(
                Mathf.Min(end.x, map.Size.x - 1 - end.x),
                Mathf.Min(end.z, map.Size.z - 1 - end.z)));
        float margin = EdgeMarginCells + 1f;
        return minDist >= margin ? 0f : (margin - minDist) * 2f;
    }

    private static bool IsHostileCandidate(Pawn pawn, Map map, Faction referenceFaction)
    {
        if (pawn == null || pawn.Destroyed || pawn.Dead || !pawn.Spawned || pawn.Map != map)
        {
            return false;
        }

        return pawn.HostileTo(referenceFaction);
    }

    private static float DistanceSquared(IntVec3 a, IntVec3 b)
    {
        int dx = a.x - b.x;
        int dz = a.z - b.z;
        return dx * dx + dz * dz;
    }
}
