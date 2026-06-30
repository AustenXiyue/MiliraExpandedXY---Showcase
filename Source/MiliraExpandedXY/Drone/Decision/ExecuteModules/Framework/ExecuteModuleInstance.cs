using System;
using System.Collections.Generic;
using System.Globalization;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;

public sealed class ExecuteModuleInstance
{
    internal ExecuteModuleInstance(
        ThingWithComps drone,
        string id,
        string logicId,
        ExecuteModuleConfig config,
        ExecuteModuleTargetKind targetKind,
        IExecuteModule module
    )
    {
        Drone = drone;
        Id = id;
        LogicId = logicId;
        Config = config;
        TargetKind = targetKind;
        Module = module;
        ParametersByKey = BuildParametersByKey(config);
        RuntimeParams = new ExecuteModuleRuntimeParams(Id, ParametersByKey);
    }

    public ThingWithComps Drone { get; }

    public string Id { get; }

    public string LogicId { get; }

    public ExecuteModuleConfig Config { get; }

    public IReadOnlyDictionary<string, string> ParametersByKey { get; }

    internal ExecuteModuleRuntimeParams RuntimeParams { get; }

    internal ExecuteModuleTargetKind TargetKind { get; }

    internal IExecuteModule Module { get; }

    public int NextExecuteTick { get; set; }

    private static IReadOnlyDictionary<string, string> BuildParametersByKey(ExecuteModuleConfig config)
    {
        if (config?.parameters == null || config.parameters.Count == 0)
        {
            return new Dictionary<string, string>(0, StringComparer.OrdinalIgnoreCase);
        }

        Dictionary<string, string> result = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < config.parameters.Count; i++)
        {
            DecisionParamEntry entry = config.parameters[i];
            string key = entry?.key?.Trim();
            string value = entry?.value?.Trim();
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            result[key] = value;
        }

        return result;
    }
}

internal readonly struct ExecuteModuleRuntimeParams
{
    public ExecuteModuleRuntimeParams(string moduleId, IReadOnlyDictionary<string, string> parameters)
    {
        AutoSeekReposition = AutoSeekRepositionSettings.FromParameters(parameters, moduleId);
        TargetOccupancyCost = Math.Max(
            0f,
            GetFloat(moduleId, parameters, DroneTargetOccupancyUtility.CostKey, DroneTargetOccupancyUtility.DefaultCost)
        );
        HasTargetOccupancyAllowance = TryGetFloat(
            moduleId,
            parameters,
            DroneTargetOccupancyUtility.AllowanceKey,
            DroneTargetOccupancyUtility.DefaultAllowance,
            out float allowance
        );
        TargetOccupancyAllowance = Math.Max(0f, allowance);
    }

    public AutoSeekRepositionSettings AutoSeekReposition { get; }

    public float TargetOccupancyCost { get; }

    public bool HasTargetOccupancyAllowance { get; }

    public float TargetOccupancyAllowance { get; }

    private static float GetFloat(
        string moduleId,
        IReadOnlyDictionary<string, string> parameters,
        string key,
        float fallback
    )
    {
        return TryGetFloat(moduleId, parameters, key, fallback, out float value) ? value : fallback;
    }

    private static bool TryGetFloat(
        string moduleId,
        IReadOnlyDictionary<string, string> parameters,
        string key,
        float fallback,
        out float value
    )
    {
        value = fallback;
        if (parameters == null || string.IsNullOrWhiteSpace(key) || !parameters.TryGetValue(key, out string raw))
        {
            return false;
        }

        if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
            || float.TryParse(raw, out parsed))
        {
            if (!float.IsNaN(parsed) && !float.IsInfinity(parsed))
            {
                value = parsed;
                return true;
            }
        }

        return false;
    }
}
