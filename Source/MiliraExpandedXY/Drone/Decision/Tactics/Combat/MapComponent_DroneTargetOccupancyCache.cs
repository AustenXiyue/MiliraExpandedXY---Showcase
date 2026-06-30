using System;
using System.Collections.Generic;
using System.Globalization;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Demo;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Combat;

public sealed class MapComponent_DroneTargetOccupancyCache : MapComponent
{
    private const int RefreshIntervalTicks = 30;

    private readonly Dictionary<int, List<TargetOccupancyEntry>> entriesByTargetId = new();
    private int nextRefreshTick;
    private bool hasRefreshed;

    public MapComponent_DroneTargetOccupancyCache(Map map)
        : base(map) { }

    public float GetOccupiedScore(Thing target, int selfDroneThingId)
    {
        if (target == null || target.thingIDNumber <= 0)
        {
            return 0f;
        }

        EnsureFresh();
        if (!entriesByTargetId.TryGetValue(target.thingIDNumber, out List<TargetOccupancyEntry> entries))
        {
            return 0f;
        }

        float score = 0f;
        for (int i = 0; i < entries.Count; i++)
        {
            TargetOccupancyEntry entry = entries[i];
            if (entry.DroneThingId != selfDroneThingId)
            {
                score += entry.Cost;
            }
        }

        return score;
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
        entriesByTargetId.Clear();
        List<Thing> things = map?.listerThings?.AllThings;
        if (things != null)
        {
            for (int i = 0; i < things.Count; i++)
            {
                ThingWithComps droneThing = things[i] as ThingWithComps;
                Comp_DemoDroneRuntime runtime = droneThing?.TryGetComp<Comp_DemoDroneRuntime>();
                Pawn target = runtime?.CurrentWeaponTargetForOccupancy;
                if (runtime == null
                    || droneThing == null
                    || droneThing.Destroyed
                    || !droneThing.Spawned
                    || target == null
                    || target.thingIDNumber <= 0)
                {
                    continue;
                }

                float cost = runtime.CurrentTargetOccupancyCost;
                if (cost <= 0f)
                {
                    continue;
                }

                if (!entriesByTargetId.TryGetValue(target.thingIDNumber, out List<TargetOccupancyEntry> entries))
                {
                    entries = new List<TargetOccupancyEntry>();
                    entriesByTargetId[target.thingIDNumber] = entries;
                }

                entries.Add(new TargetOccupancyEntry(droneThing.thingIDNumber, cost));
            }
        }

        hasRefreshed = true;
        nextRefreshTick = tick + RefreshIntervalTicks;
    }

    private readonly struct TargetOccupancyEntry
    {
        public TargetOccupancyEntry(int droneThingId, float cost)
        {
            DroneThingId = droneThingId;
            Cost = cost;
        }

        public int DroneThingId { get; }

        public float Cost { get; }
    }
}

internal static class DroneTargetOccupancyUtility
{
    public const string CostKey = "module.targetOccupancyCost";
    public const string AllowanceKey = "module.targetOccupancyAllowance";
    public const float DefaultCost = 1f;
    public const float DefaultAllowance = 0f;
    public const float OwnerFollowDefaultAllowance = 9999f;

    public static float ResolveCost(ExecuteModuleConfig config) =>
        Mathf.Max(0f, ResolveConfigFloat(config, CostKey, DefaultCost));

    public static float ResolveCost(ExecuteModuleInstance executeModule) =>
        executeModule == null ? DefaultCost : executeModule.RuntimeParams.TargetOccupancyCost;

    public static float ResolveAllowance(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        float fallback = AutoSeekBasicTacticModule.IsOwnerFollowTargetPriorityEnabled(spec)
            ? OwnerFollowDefaultAllowance
            : DefaultAllowance;
        ExecuteModuleInstance executeModule = context
            ?.DroneThing
            ?.TryGetComp<Comp_DemoDroneRuntime>()
            ?.ResolveExecuteModule(spec);
        if (executeModule == null || !executeModule.RuntimeParams.HasTargetOccupancyAllowance)
        {
            return fallback;
        }

        return executeModule.RuntimeParams.TargetOccupancyAllowance;
    }

    public static float GetOccupiedScore(DroneRuntimeContext context, Thing target)
    {
        if (context?.Map == null || target == null)
        {
            return 0f;
        }

        return context.Map
            .GetComponent<MapComponent_DroneTargetOccupancyCache>()
            ?.GetOccupiedScore(target, context.DroneThing?.thingIDNumber ?? -1) ?? 0f;
    }

    private static float ResolveConfigFloat(ExecuteModuleConfig config, string key, float fallback)
    {
        if (config?.parameters == null || string.IsNullOrWhiteSpace(key))
        {
            return fallback;
        }

        for (int i = 0; i < config.parameters.Count; i++)
        {
            DecisionParamEntry entry = config.parameters[i];
            if (!string.Equals(entry?.key?.Trim(), key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string raw = entry.value?.Trim();
            if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                || float.TryParse(raw, out parsed))
            {
                return float.IsNaN(parsed) || float.IsInfinity(parsed) ? fallback : parsed;
            }
        }

        return fallback;
    }
}
