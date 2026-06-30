using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Xml;

/// <summary>把 XML <see cref="DecisionUnitConfig"/> 过滤并转换为运行时 <see cref="MiliraExpandedXY.Drone.Decision.DecisionUnitSpec"/>。</summary>
internal static class DecisionUnitSpecFactory
{
    /// <summary>按已安装模块与注册表校验后返回规格列表。</summary>
    internal static List<DecisionUnitSpec> BuildSpecs(
        List<DecisionUnitConfig> cfgs,
        List<string> installedExecuteModuleIds
    )
    {
        cfgs ??= new List<DecisionUnitConfig>();
        List<DecisionUnitSpec> specs = new(cfgs.Count);
        for (int i = 0; i < cfgs.Count; i++)
        {
            DefaultDecisionUnitConfigs.NormalizeDecisionUnitConfig(cfgs[i], i);
            DecisionUnitSpec spec = ToSpec(cfgs[i], i);
            if (!DecisionUnitAllowlist.IsUnitAllowed(spec, installedExecuteModuleIds))
            {
                continue;
            }

            if (DroneTacticRegistry.TryResolve(spec.TacticId) == null)
            {
                continue;
            }

            ExecuteModuleConfig primaryModuleConfig = ExecuteModuleRegistry.CreateDefaultConfig(spec.PrimaryExecuteModuleId);
            string primaryLogicId =
                string.IsNullOrWhiteSpace(primaryModuleConfig?.logicId)
                    ? spec.PrimaryExecuteModuleId
                    : primaryModuleConfig.logicId;
            if (!ExecuteModuleRegistry.Contains(primaryLogicId))
            {
                continue;
            }

            specs.Add(spec);
        }

        return specs;
    }

    /// <summary>单行配置 → 规格；补全默认 behavior/action Id。</summary>
    private static DecisionUnitSpec ToSpec(DecisionUnitConfig c, int index)
    {
        string primaryExecuteModuleId = c.primaryExecuteModuleId?.Trim() ?? "None";
        string tacticId = c.tacticDef?.Trim() ?? string.Empty;
        if (!DecisionUnitAllowlist.IsTacticAllowedForExecuteModule(primaryExecuteModuleId, tacticId)
            && DroneExecuteModuleDefLookup.TryResolveBoundTacticId(primaryExecuteModuleId, out string boundTacticId))
        {
            tacticId = boundTacticId;
        }

        string bid =
            string.IsNullOrEmpty(c.behaviorId)
                ? $"Mod_{tacticId}_{primaryExecuteModuleId}_{index}"
                : c.behaviorId;
        List<string> secondaryExecuteModuleIds =
            c.secondaryExecuteModuleIds != null && c.secondaryExecuteModuleIds.Count > 0
                ? new List<string>(c.secondaryExecuteModuleIds)
                : new List<string>();

        Dictionary<string, string> p = BuildParamsDict(c.parameters, bid);
        return new DecisionUnitSpec(
            bid,
            tacticId,
            primaryExecuteModuleId,
            secondaryExecuteModuleIds,
            DefaultDecisionUnitConfigs.ResolveTier(c),
            c.editorOrder,
            p,
            ResolveComputeConsumption(c),
            ResolveExecutePowerCostMultiplier(c),
            DroneExecuteModuleDefLookup.ResolveOwnerDraftRequirement(primaryExecuteModuleId)
        );
    }

    private static Dictionary<string, string> BuildParamsDict(List<DecisionParamEntry> entries, string behaviorId)
    {
        Dictionary<string, string> p = new(StringComparer.OrdinalIgnoreCase);
        if (entries == null || entries.Count == 0)
        {
            return p;
        }

        for (int i = 0; i < entries.Count; i++)
        {
            DecisionParamEntry e = entries[i];
            string key = e?.key?.Trim();
            if (string.IsNullOrEmpty(key))
            {
                continue;
            }

            string value = e?.value?.Trim();
            if (string.IsNullOrEmpty(value))
            {
                continue;
            }

            p[key] = value;
        }

        return p;
    }

    private static float ResolveComputeConsumption(DecisionUnitConfig config)
    {
        if (config == null)
        {
            return 0f;
        }

        float executeModuleLoad = 1f;
        float tacticLoad = 1f;
        return executeModuleLoad * tacticLoad;
    }

    private static float ResolveExecutePowerCostMultiplier(DecisionUnitConfig config)
    {
        if (config == null
            || float.IsNaN(config.executePowerCostMultiplier)
            || float.IsInfinity(config.executePowerCostMultiplier))
        {
            return 1f;
        }

        return Math.Max(0f, config.executePowerCostMultiplier);
    }
}
