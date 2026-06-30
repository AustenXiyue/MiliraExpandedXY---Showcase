using System.Collections.Generic;
using MiliraExpandedXY.Drone.Decision;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;

public sealed class ExecuteModuleConfig : IExposable
{
    public string id;
    public string logicId;
    public float rangeCells = 0;
    public int cooldownTicks = 0;
    public float energyCost = 0f;
    public bool requiresLineOfSight = false;
    public string targetKind = nameof(ExecuteModuleTargetKind.None);
    public List<string> tags;
    public List<DecisionParamEntry> parameters;

    public void ExposeData()
    {
        Scribe_Values.Look(ref id, "id");
        Scribe_Values.Look(ref logicId, "logicId");
        Scribe_Values.Look(ref rangeCells, "rangeCells", 0f);
        Scribe_Values.Look(ref cooldownTicks, "cooldownTicks", 0);
        Scribe_Values.Look(ref energyCost, "energyCost", 0f);
        Scribe_Values.Look(ref requiresLineOfSight, "requiresLineOfSight", false);
        Scribe_Values.Look(ref targetKind, "targetKind", nameof(ExecuteModuleTargetKind.None));
        Scribe_Collections.Look(ref tags, "tags", LookMode.Value);
        Scribe_Collections.Look(ref parameters, "parameters", LookMode.Deep);
    }

    public ExecuteModuleConfig Clone()
    {
        List<string> clonedTags = null;
        if (tags != null && tags.Count > 0)
        {
            clonedTags = new List<string>(tags);
        }

        List<DecisionParamEntry> clonedParameters = null;
        if (parameters != null && parameters.Count > 0)
        {
            clonedParameters = new List<DecisionParamEntry>(parameters.Count);
            for (int i = 0; i < parameters.Count; i++)
            {
                DecisionParamEntry entry = parameters[i];
                if (entry != null)
                {
                    clonedParameters.Add(entry.Clone());
                }
            }
        }

        return new ExecuteModuleConfig
        {
            id = id,
            logicId = logicId,
            rangeCells = rangeCells,
            cooldownTicks = cooldownTicks,
            energyCost = energyCost,
            requiresLineOfSight = requiresLineOfSight,
            targetKind = targetKind,
            tags = clonedTags,
            parameters = clonedParameters
        };
    }
}
