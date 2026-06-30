using System.Collections.Generic;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal sealed class ConstructionAssistTacticModule : IDroneTacticModule
{
    public string Id => "ConstructionAssist";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (TryGetManualConstructionTarget(runtime, context, spec, out _))
        {
            return 99;
        }

        if (runtime != null && !runtime.IsModuleAutoTargetEnabled(spec?.PrimaryExecuteModuleId))
        {
            return 0;
        }

        if (!ConstructionAssistTargeting.TryResolveConstructionTarget(context, spec, out ConstructionAssistTarget target))
        {
            return 0;
        }

        int priority = spec.Tier;
        if (!target.HasForeignClaim)
        {
            return Mathf.Clamp(priority, 1, 99);
        }

        float multiplier = spec.RuntimeParams.Construction.AllClaimedPriorityMultiplier;
        return Mathf.Clamp(Mathf.RoundToInt(priority * multiplier), 1, 99);
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime?.TryGetManualModuleTarget(spec?.PrimaryExecuteModuleId, out Thing manualTarget) == true)
        {
            if (ConstructionAssistTargeting.TryResolveManualConstructionTarget(context, spec, manualTarget, out ConstructionAssistTarget manualResolved))
            {
                return new ConstructionAssistTacticSession(
                    spec,
                    manualResolved.Target,
                    manualResolved.Kind,
                    manualResolved.AnchorCell,
                    manualMode: true,
                    spec.PrimaryExecuteModuleId
                );
            }

            runtime.ClearManualModuleTarget(spec?.PrimaryExecuteModuleId);
            return null;
        }

        if (runtime != null && !runtime.IsModuleAutoTargetEnabled(spec?.PrimaryExecuteModuleId))
        {
            return null;
        }

        return ConstructionAssistTargeting.TryResolveConstructionTarget(context, spec, out ConstructionAssistTarget target)
            ? new ConstructionAssistTacticSession(spec, target.Target, target.Kind, target.AnchorCell)
            : null;
    }

    private static bool TryGetManualConstructionTarget(
        Comp_DemoDroneRuntime runtime,
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out ConstructionAssistTarget target
    )
    {
        target = default;
        if (runtime?.TryGetManualModuleTarget(spec?.PrimaryExecuteModuleId, out Thing manualTarget) != true)
        {
            return false;
        }

        if (ConstructionAssistTargeting.TryResolveManualConstructionTarget(context, spec, manualTarget, out target))
        {
            return true;
        }

        runtime.ClearManualModuleTarget(spec?.PrimaryExecuteModuleId);
        return false;
    }
}

public enum ConstructionAssistWorkKind
{
    BuildFrame,
    DeconstructBuilding,
    RepairBuilding,
    MineableRock
}

internal readonly struct ConstructionAssistTarget
{
    public ConstructionAssistTarget(Thing target, ConstructionAssistWorkKind kind, IntVec3 anchorCell, int foreignClaimCount)
    {
        Target = target;
        Kind = kind;
        AnchorCell = anchorCell;
        ForeignClaimCount = foreignClaimCount;
    }

    public Thing Target { get; }
    public ConstructionAssistWorkKind Kind { get; }
    public IntVec3 AnchorCell { get; }
    public int ForeignClaimCount { get; }
    public bool HasForeignClaim => ForeignClaimCount > 0;
}

internal static class ConstructionAssistTargeting
{
    public const string AllowQualityBuildingsParamKey = "module.constructionBeam.allowQualityBuildings";
    public const string AllowDeconstructionParamKey = "module.constructionBeam.allowDeconstruction";
    public const string AllowRepairParamKey = "module.constructionBeam.allowRepair";
    public const string AllowMiningParamKey = "module.constructionBeam.allowMining";
    public const string WorkSpeedPercentParamKey = "module.constructionBeam.workSpeedPercent";

    private const float TieEps = 0.01f;
    private const float RepairWorkPerHitPoint = 60f;

    public readonly struct ConstructionBeamSettings
    {
        public ConstructionBeamSettings(
            bool allowQualityBuildings,
            bool allowDeconstruction,
            bool allowRepair,
            bool allowMining,
            float workSpeedPercent
        )
        {
            AllowQualityBuildings = allowQualityBuildings;
            AllowDeconstruction = allowDeconstruction;
            AllowRepair = allowRepair;
            AllowMining = allowMining;
            WorkSpeedPercent = workSpeedPercent;
        }

        public bool AllowQualityBuildings { get; }
        public bool AllowDeconstruction { get; }
        public bool AllowRepair { get; }
        public bool AllowMining { get; }
        public float WorkSpeedPercent { get; }
    }

    public static ConstructionBeamSettings ResolveBeamSettings(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        ExecuteModuleConfig config =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec)?.Config;
        return new ConstructionBeamSettings(
            GetModuleBool(config, AllowQualityBuildingsParamKey, false),
            GetModuleBool(config, AllowDeconstructionParamKey, false),
            GetModuleBool(config, AllowRepairParamKey, false),
            GetModuleBool(config, AllowMiningParamKey, false),
            Mathf.Clamp(GetModuleFloat(config, WorkSpeedPercentParamKey, 100f), 100f, 200f)
        );
    }

    public static bool TryResolveConstructionTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out ConstructionAssistTarget resolved
    )
    {
        resolved = default;
        Map map = context?.Map;
        ThingWithComps drone = context?.DroneThing;
        if (map == null || drone == null)
        {
            return false;
        }

        int nowTick = context.CurrentTick();
        DecisionUnitConstructionRuntimeParams construction = spec?.RuntimeParams.Construction
            ?? new DecisionUnitConstructionRuntimeParams(null, null);
        float maxDistance = construction.MaxCandidateDistanceCells;
        float maxDistanceSq = maxDistance * maxDistance;
        int anchorSearchRadius = construction.AnchorSearchRadiusCells;
        float minAnchorDistance = construction.MinAnchorDistanceCells;
        ConstructionBeamSettings beamSettings = ResolveBeamSettings(context, spec);
        bool requiresLineOfSight = ResolveRequiresLineOfSight(context, spec);
        Faction referenceFaction = context.GetReferenceFaction();
        IntVec3 origin = context.GetDroneLogicCell();
        int selfDroneThingId = drone.thingIDNumber;
        Thing bestTarget = null;
        ConstructionAssistWorkKind bestKind = ConstructionAssistWorkKind.BuildFrame;
        IntVec3 bestAnchor = IntVec3.Invalid;
        int bestForeignClaimCount = 0;
        float bestDistance = float.MaxValue;
        float bestWork = float.MaxValue;

        List<Thing> frames = map.listerThings?.ThingsInGroup(ThingRequestGroup.BuildingFrame);
        if (frames != null)
        {
            for (int i = 0; i < frames.Count; i++)
            {
                if (frames[i] is not Frame frame
                    || !IsValidConstructionFrame(context, frame, referenceFaction, beamSettings.AllowQualityBuildings)
                    || AutoSeekTargetBlacklist.IsBlacklisted(drone, frame, nowTick))
                {
                    continue;
                }

                float distanceSq = DistanceSquared(origin, frame.Position);
                if (distanceSq > maxDistanceSq)
                {
                    continue;
                }

                if (!TryFindConstructionAnchor(map, origin, frame, anchorSearchRadius, minAnchorDistance, requiresLineOfSight, out IntVec3 anchorCell))
                {
                    AutoSeekTargetBlacklist.AddBlacklist(drone, frame, nowTick + 90);
                    continue;
                }

                float distance = Mathf.Sqrt(distanceSq);
                float workLeft = Mathf.Max(0f, frame.WorkLeft);
                int foreignClaimCount = ConstructionAssistClaimRegistry.CountForeignClaims(
                    map,
                    frame.thingIDNumber,
                    selfDroneThingId,
                    nowTick
                );
                if (bestTarget == null
                    || foreignClaimCount < bestForeignClaimCount
                    || foreignClaimCount == bestForeignClaimCount && distance < bestDistance - TieEps
                    || foreignClaimCount == bestForeignClaimCount && Mathf.Abs(distance - bestDistance) <= TieEps && workLeft < bestWork)
                {
                    bestTarget = frame;
                    bestKind = ConstructionAssistWorkKind.BuildFrame;
                    bestAnchor = anchorCell;
                    bestForeignClaimCount = foreignClaimCount;
                    bestDistance = distance;
                    bestWork = workLeft;
                }
            }
        }

        if (beamSettings.AllowDeconstruction)
        {
            IEnumerable<Designation> deconstructDesignations =
                map.designationManager?.SpawnedDesignationsOfDef(DesignationDefOf.Deconstruct);
            if (deconstructDesignations != null)
            {
                foreach (Designation designation in deconstructDesignations)
                {
                    Thing target = designation?.target.Thing;
                    if (target is not Building building
                        || building is Frame
                        || !IsValidDeconstructBuilding(context, building, referenceFaction)
                        || AutoSeekTargetBlacklist.IsBlacklisted(drone, building, nowTick))
                    {
                        continue;
                    }

                    float distanceSq = DistanceSquared(origin, building.Position);
                    if (distanceSq > maxDistanceSq)
                    {
                        continue;
                    }

                    if (!TryFindConstructionAnchor(map, origin, building, anchorSearchRadius, minAnchorDistance, requiresLineOfSight, out IntVec3 anchorCell))
                    {
                        AutoSeekTargetBlacklist.AddBlacklist(drone, building, nowTick + 90);
                        continue;
                    }

                    float distance = Mathf.Sqrt(distanceSq);
                    float work = EstimateDeconstructWork(building);
                    int foreignClaimCount = ConstructionAssistClaimRegistry.CountForeignClaims(
                        map,
                        building.thingIDNumber,
                        selfDroneThingId,
                        nowTick
                    );
                    if (IsBetterCandidate(bestTarget, foreignClaimCount, bestForeignClaimCount, distance, bestDistance, work, bestWork))
                    {
                        bestTarget = building;
                        bestKind = ConstructionAssistWorkKind.DeconstructBuilding;
                        bestAnchor = anchorCell;
                        bestForeignClaimCount = foreignClaimCount;
                        bestDistance = distance;
                        bestWork = work;
                    }
                }
            }
        }

        if (beamSettings.AllowRepair && context.OwnerPawn != null && referenceFaction != null)
        {
            List<Thing> repairables = map.listerBuildingsRepairable?.RepairableBuildings(referenceFaction);
            if (repairables != null)
            {
                for (int i = 0; i < repairables.Count; i++)
                {
                    if (repairables[i] is not Building building
                        || !IsValidRepairBuilding(context, building, referenceFaction)
                        || AutoSeekTargetBlacklist.IsBlacklisted(drone, building, nowTick))
                    {
                        continue;
                    }

                    float distanceSq = DistanceSquared(origin, building.Position);
                    if (distanceSq > maxDistanceSq)
                    {
                        continue;
                    }

                    if (!TryFindConstructionAnchor(map, origin, building, anchorSearchRadius, minAnchorDistance, requiresLineOfSight, out IntVec3 anchorCell))
                    {
                        AutoSeekTargetBlacklist.AddBlacklist(drone, building, nowTick + 90);
                        continue;
                    }

                    float distance = Mathf.Sqrt(distanceSq);
                    float work = EstimateRepairWork(building);
                    int foreignClaimCount = ConstructionAssistClaimRegistry.CountForeignClaims(
                        map,
                        building.thingIDNumber,
                        selfDroneThingId,
                        nowTick
                    );
                    if (IsBetterCandidate(bestTarget, foreignClaimCount, bestForeignClaimCount, distance, bestDistance, work, bestWork))
                    {
                        bestTarget = building;
                        bestKind = ConstructionAssistWorkKind.RepairBuilding;
                        bestAnchor = anchorCell;
                        bestForeignClaimCount = foreignClaimCount;
                        bestDistance = distance;
                        bestWork = work;
                    }
                }
            }
        }

        if (beamSettings.AllowMining && context.OwnerPawn != null)
        {
            ConsiderMiningDesignations(map.designationManager?.SpawnedDesignationsOfDef(DesignationDefOf.Mine));
            ConsiderMiningDesignations(map.designationManager?.SpawnedDesignationsOfDef(DesignationDefOf.MineVein));
        }

        if (bestTarget == null)
        {
            return false;
        }

        resolved = new ConstructionAssistTarget(bestTarget, bestKind, bestAnchor, bestForeignClaimCount);
        return true;

        void ConsiderMiningDesignations(IEnumerable<Designation> miningDesignations)
        {
            if (miningDesignations == null)
            {
                return;
            }

            foreach (Designation designation in miningDesignations)
            {
                if (designation == null)
                {
                    continue;
                }

                Mineable mineable = designation.target.Cell.GetFirstMineable(map);
                if (!IsValidMiningTarget(context, mineable)
                    || AutoSeekTargetBlacklist.IsBlacklisted(drone, mineable, nowTick))
                {
                    continue;
                }

                float distanceSq = DistanceSquared(origin, mineable.Position);
                if (distanceSq > maxDistanceSq)
                {
                    continue;
                }

                if (!TryFindConstructionAnchor(map, origin, mineable, anchorSearchRadius, minAnchorDistance, requiresLineOfSight, out IntVec3 anchorCell))
                {
                    AutoSeekTargetBlacklist.AddBlacklist(drone, mineable, nowTick + 90);
                    continue;
                }

                float distance = Mathf.Sqrt(distanceSq);
                float work = Mathf.Max(0f, mineable.HitPoints);
                int foreignClaimCount = ConstructionAssistClaimRegistry.CountForeignClaims(
                    map,
                    mineable.thingIDNumber,
                    selfDroneThingId,
                    nowTick
                );
                if (IsBetterCandidate(bestTarget, foreignClaimCount, bestForeignClaimCount, distance, bestDistance, work, bestWork))
                {
                    bestTarget = mineable;
                    bestKind = ConstructionAssistWorkKind.MineableRock;
                    bestAnchor = anchorCell;
                    bestForeignClaimCount = foreignClaimCount;
                    bestDistance = distance;
                    bestWork = work;
                }
            }
        }
    }

    public static bool TryResolveManualConstructionTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        Thing target,
        out ConstructionAssistTarget resolved
    )
    {
        resolved = default;
        Map map = context?.Map;
        ThingWithComps drone = context?.DroneThing;
        if (map == null || drone == null || target == null)
        {
            return false;
        }

        ConstructionBeamSettings beamSettings = ResolveBeamSettings(context, spec);
        Faction referenceFaction = context.GetReferenceFaction();
        ConstructionAssistWorkKind kind;
        if (target is Frame frame && IsValidConstructionFrame(context, frame, referenceFaction, beamSettings.AllowQualityBuildings))
        {
            kind = ConstructionAssistWorkKind.BuildFrame;
        }
        else if (target is Mineable mineable && IsValidMiningTarget(context, mineable))
        {
            kind = ConstructionAssistWorkKind.MineableRock;
        }
        else
        {
            return false;
        }

        DecisionUnitConstructionRuntimeParams construction = spec?.RuntimeParams.Construction
            ?? new DecisionUnitConstructionRuntimeParams(null, null);
        if (!TryFindConstructionAnchor(
                map,
                context.GetDroneLogicCell(),
                target,
                construction.AnchorSearchRadiusCells,
                construction.MinAnchorDistanceCells,
                ResolveRequiresLineOfSight(context, spec),
                out IntVec3 anchorCell))
        {
            return false;
        }

        int foreignClaimCount = ConstructionAssistClaimRegistry.CountForeignClaims(
            map,
            target.thingIDNumber,
            drone.thingIDNumber,
            context.CurrentTick()
        );
        resolved = new ConstructionAssistTarget(target, kind, anchorCell, foreignClaimCount);
        return true;
    }

    public static bool IsValidManualConstructionTarget(
        DroneRuntimeContext context,
        Thing target,
        ConstructionAssistWorkKind kind,
        ConstructionBeamSettings? settings = null
    )
    {
        ConstructionBeamSettings beamSettings = settings ?? ResolveBeamSettings(context, null);
        return kind switch
        {
            ConstructionAssistWorkKind.BuildFrame =>
                target is Frame frame && IsValidConstructionFrame(context, frame, allowQualityBuildings: beamSettings.AllowQualityBuildings),
            ConstructionAssistWorkKind.MineableRock =>
                target is Mineable mineable && IsValidMiningTarget(context, mineable),
            _ => false
        };
    }

    public static bool IsValidConstructionTarget(
        DroneRuntimeContext context,
        Thing target,
        ConstructionAssistWorkKind kind,
        Faction referenceFaction = null,
        ConstructionBeamSettings? settings = null
    )
    {
        ConstructionBeamSettings beamSettings = settings ?? ResolveBeamSettings(context, null);
        return kind switch
        {
            ConstructionAssistWorkKind.BuildFrame =>
                target is Frame frame && IsValidConstructionFrame(context, frame, referenceFaction, beamSettings.AllowQualityBuildings),
            ConstructionAssistWorkKind.DeconstructBuilding =>
                beamSettings.AllowDeconstruction && target is Building building && IsValidDeconstructBuilding(context, building, referenceFaction),
            ConstructionAssistWorkKind.RepairBuilding =>
                beamSettings.AllowRepair && target is Building building && IsValidRepairBuilding(context, building, referenceFaction),
            ConstructionAssistWorkKind.MineableRock =>
                beamSettings.AllowMining && target is Mineable mineable && IsValidMiningTarget(context, mineable),
            _ => false
        };
    }

    public static bool IsValidConstructionFrame(
        DroneRuntimeContext context,
        Frame frame,
        Faction referenceFaction = null,
        bool allowQualityBuildings = false
    )
    {
        Map map = context?.Map;
        if (map == null || frame == null || frame.Destroyed || !frame.Spawned || frame.Map != map)
        {
            return false;
        }

        if (frame.WorkLeft <= 0.01f)
        {
            return false;
        }

        if (!frame.IsCompleted())
        {
            return false;
        }

        if (!allowQualityBuildings && FrameBuildsQualityBuilding(frame))
        {
            return false;
        }

        referenceFaction ??= context.GetReferenceFaction();
        return referenceFaction == null || frame.Faction == null || frame.Faction == referenceFaction;
    }

    public static bool IsValidDeconstructBuilding(DroneRuntimeContext context, Building building, Faction referenceFaction = null)
    {
        Map map = context?.Map;
        if (map == null || building == null || building.Destroyed || !building.Spawned || building.Map != map)
        {
            return false;
        }

        if (map.designationManager?.DesignationOn(building, DesignationDefOf.Deconstruct) == null)
        {
            return false;
        }

        referenceFaction ??= context.GetReferenceFaction();
        return referenceFaction == null || building.Faction == null || building.Faction == referenceFaction;
    }

    public static bool IsValidRepairBuilding(DroneRuntimeContext context, Building building, Faction referenceFaction = null)
    {
        Map map = context?.Map;
        Pawn ownerPawn = context?.OwnerPawn;
        if (map == null || ownerPawn == null || building == null || building.Destroyed || !building.Spawned || building.Map != map)
        {
            return false;
        }

        referenceFaction ??= context.GetReferenceFaction();
        if (referenceFaction == null || building.Faction != referenceFaction || ownerPawn.Faction != referenceFaction)
        {
            return false;
        }

        return RepairUtility.PawnCanRepairNow(ownerPawn, building);
    }

    public static bool IsValidMiningTarget(DroneRuntimeContext context, Mineable mineable)
    {
        Map map = context?.Map;
        if (map == null
            || context?.OwnerPawn == null
            || mineable == null
            || mineable.Destroyed
            || !mineable.Spawned
            || mineable.Map != map
            || mineable.def?.mineable != true)
        {
            return false;
        }

        return map.designationManager?.DesignationAt(mineable.Position, DesignationDefOf.Mine) != null
            || map.designationManager?.DesignationAt(mineable.Position, DesignationDefOf.MineVein) != null;
    }

    public static float EstimateDeconstructWork(Building building)
    {
        return Mathf.Clamp(building?.GetStatValue(StatDefOf.WorkToBuild) ?? 0f, 20f, 3000f);
    }

    public static float EstimateRepairWork(Building building)
    {
        if (building == null)
        {
            return float.MaxValue;
        }

        return Mathf.Max(0f, building.MaxHitPoints - building.HitPoints) * RepairWorkPerHitPoint;
    }

    public static bool TryFindConstructionAnchor(
        Map map,
        IntVec3 origin,
        Thing target,
        int radius,
        float minAnchorDistance,
        bool requiresLineOfSight,
        out IntVec3 anchorCell
    )
    {
        anchorCell = IntVec3.Invalid;
        if (map == null || target == null)
        {
            return false;
        }

        float bestDistanceSq = float.MaxValue;
        float minAnchorDistanceSq = minAnchorDistance * minAnchorDistance;
        foreach (IntVec3 cell in GenRadial.RadialCellsAround(target.Position, radius, true))
        {
            if (!cell.InBounds(map) || cell == target.Position || !cell.Standable(map))
            {
                continue;
            }

            if (DistanceSquared(target.Position, cell) < minAnchorDistanceSq)
            {
                continue;
            }

            if (requiresLineOfSight && !GenSight.LineOfSight(cell, target.Position, map))
            {
                continue;
            }

            float distanceSq = origin.IsValid ? DistanceSquared(origin, cell) : DistanceSquared(target.Position, cell);
            if (!anchorCell.IsValid || distanceSq < bestDistanceSq)
            {
                anchorCell = cell;
                bestDistanceSq = distanceSq;
            }
        }

        return anchorCell.IsValid;
    }

    private static bool ResolveRequiresLineOfSight(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        ExecuteModuleInstance executeModule =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec);
        return executeModule?.Config?.requiresLineOfSight ?? true;
    }

    private static bool IsBetterCandidate(
        Thing bestTarget,
        int foreignClaimCount,
        int bestForeignClaimCount,
        float distance,
        float bestDistance,
        float work,
        float bestWork
    )
    {
        return bestTarget == null
            || foreignClaimCount < bestForeignClaimCount
            || foreignClaimCount == bestForeignClaimCount && distance < bestDistance - TieEps
            || foreignClaimCount == bestForeignClaimCount && Mathf.Abs(distance - bestDistance) <= TieEps && work < bestWork;
    }

    private static bool GetModuleBool(ExecuteModuleConfig config, string key, bool fallback)
    {
        if (config?.parameters == null || string.IsNullOrWhiteSpace(key))
        {
            return fallback;
        }

        for (int i = 0; i < config.parameters.Count; i++)
        {
            DecisionParamEntry entry = config.parameters[i];
            if (string.Equals(entry?.key, key, System.StringComparison.OrdinalIgnoreCase)
                && bool.TryParse(entry.value, out bool parsed))
            {
                return parsed;
            }
        }

        return fallback;
    }

    private static float GetModuleFloat(ExecuteModuleConfig config, string key, float fallback)
    {
        if (config?.parameters == null || string.IsNullOrWhiteSpace(key))
        {
            return fallback;
        }

        for (int i = 0; i < config.parameters.Count; i++)
        {
            DecisionParamEntry entry = config.parameters[i];
            if (string.Equals(entry?.key, key, System.StringComparison.OrdinalIgnoreCase)
                && float.TryParse(entry.value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsed))
            {
                return parsed;
            }
        }

        return fallback;
    }

    private static bool FrameBuildsQualityBuilding(Frame frame)
    {
        if (frame?.def?.entityDefToBuild is not ThingDef thingDef || thingDef.comps == null)
        {
            return false;
        }

        for (int i = 0; i < thingDef.comps.Count; i++)
        {
            if (thingDef.comps[i]?.compClass == typeof(CompQuality))
            {
                return true;
            }
        }

        return false;
    }

    private static int DistanceSquared(IntVec3 a, IntVec3 b)
    {
        int dx = a.x - b.x;
        int dz = a.z - b.z;
        return dx * dx + dz * dz;
    }
}
