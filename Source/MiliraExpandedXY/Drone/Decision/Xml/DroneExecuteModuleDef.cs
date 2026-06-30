using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Xml;

public sealed class DroneExecuteModuleDef : Def
{
    public string logicId;
    public float rangeCells = 40f;
    public int cooldownTicks = 18;
    public float energyCost;
    public int editorOrder = 10000;
    public bool editorSelectable = true;
    public bool requiresLineOfSight = true;
    public string targetKind = nameof(ExecuteModuleTargetKind.HostilePawn);
    public DroneOwnerDraftRequirement ownerDraftRequirement = DroneOwnerDraftRequirement.Any;
    public string boundTacticId;
    public List<string> allowedTacticIds;
    public List<ResearchProjectDef> researchPrerequisites;
    public List<ThingDefCountClass> editorBuildCostList;
    public List<ThingDefCountClass> editorRefundList;
    public List<string> tags;
    public List<DecisionParamEntry> parameters;
    public List<DroneTacticEditorFieldDef> editorFields;

    internal ExecuteModuleConfig ToConfig()
    {
        return new ExecuteModuleConfig
        {
            id = defName?.Trim(),
            logicId = logicId?.Trim(),
            rangeCells = rangeCells,
            cooldownTicks = cooldownTicks,
            energyCost = energyCost,
            requiresLineOfSight = requiresLineOfSight,
            targetKind = targetKind?.Trim(),
            tags = tags != null ? new List<string>(tags) : null,
            parameters = CloneParameters(parameters)
        };
    }

    private static List<DecisionParamEntry> CloneParameters(List<DecisionParamEntry> source)
    {
        if (source == null || source.Count == 0)
        {
            return null;
        }

        List<DecisionParamEntry> cloned = new(source.Count);
        for (int i = 0; i < source.Count; i++)
        {
            DecisionParamEntry entry = source[i];
            if (entry == null)
            {
                continue;
            }

            cloned.Add(new DecisionParamEntry
            {
                key = entry.key,
                value = entry.value
            });
        }

        return cloned;
    }

    public List<ThingDefCountClass> ResolveEditorBuildCostList() =>
        editorBuildCostList != null && editorBuildCostList.Count > 0
            ? editorBuildCostList
            : new List<ThingDefCountClass> { new(ThingDefOf.Steel, 1) };

    public List<ThingDefCountClass> ResolveEditorRefundList() =>
        editorRefundList != null && editorRefundList.Count > 0
            ? editorRefundList
            : new List<ThingDefCountClass> { new(ThingDefOf.Steel, 1) };
}

internal static class DroneExecuteModuleDefLookup
{
    internal static DroneOwnerDraftRequirement ResolveOwnerDraftRequirement(string moduleId)
    {
        string id = moduleId?.Trim();
        if (string.IsNullOrWhiteSpace(id))
        {
            return DroneOwnerDraftRequirement.Any;
        }

        DroneExecuteModuleDef def = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(id);
        return def?.ownerDraftRequirement ?? DroneOwnerDraftRequirement.Any;
    }

    internal static bool TryResolveBoundTacticId(string moduleId, out string tacticId)
    {
        tacticId = null;
        string id = moduleId?.Trim();
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        DroneExecuteModuleDef def = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(id);
        if (def == null)
        {
            return false;
        }

        tacticId = def.boundTacticId?.Trim();
        if (!string.IsNullOrWhiteSpace(tacticId))
        {
            return true;
        }

        if (def.allowedTacticIds == null)
        {
            return false;
        }

        for (int i = 0; i < def.allowedTacticIds.Count; i++)
        {
            tacticId = def.allowedTacticIds[i]?.Trim();
            if (!string.IsNullOrWhiteSpace(tacticId))
            {
                return true;
            }
        }

        tacticId = null;
        return false;
    }

    internal static bool IsTacticAllowed(string moduleId, string tacticId)
    {
        string id = moduleId?.Trim();
        string tactic = tacticId?.Trim();
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(tactic))
        {
            return false;
        }

        DroneExecuteModuleDef def = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(id);
        if (def?.allowedTacticIds == null || def.allowedTacticIds.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < def.allowedTacticIds.Count; i++)
        {
            if (string.Equals(def.allowedTacticIds[i]?.Trim(), tactic, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool TryBuildConfig(string moduleId, out ExecuteModuleConfig config)
    {
        config = null;
        string id = moduleId?.Trim();
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        DroneExecuteModuleDef def = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(id);
        if (def == null)
        {
            return false;
        }

        config = def.ToConfig();
        return config != null && !string.IsNullOrWhiteSpace(config.id);
    }

    internal static List<ExecuteModuleConfig> BuildAllConfigs()
    {
        List<ExecuteModuleConfig> result = new();
        HashSet<string> seenIds = new(StringComparer.OrdinalIgnoreCase);
        List<DroneExecuteModuleDef> defs = new(DefDatabase<DroneExecuteModuleDef>.AllDefsListForReading);
        defs.Sort((a, b) =>
        {
            int orderA = a?.editorOrder ?? 10000;
            int orderB = b?.editorOrder ?? 10000;
            if (orderA != orderB)
            {
                return orderA.CompareTo(orderB);
            }

            return string.Compare(a?.defName, b?.defName, StringComparison.OrdinalIgnoreCase);
        });
        for (int i = 0; i < defs.Count; i++)
        {
            DroneExecuteModuleDef def = defs[i];
            if (def?.editorSelectable == false)
            {
                continue;
            }

            bool researchComplete = true;
            for (int j = 0; def?.researchPrerequisites != null && j < def.researchPrerequisites.Count; j++)
            {
                if (def.researchPrerequisites[j] != null && !def.researchPrerequisites[j].IsFinished)
                {
                    researchComplete = false;
                    break;
                }
            }

            if (!researchComplete)
            {
                continue;
            }

            ExecuteModuleConfig cfg = def?.ToConfig();
            string id = cfg?.id?.Trim();
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            if (!seenIds.Add(id))
            {
                continue;
            }

            result.Add(cfg);
        }

        return result;
    }
}
