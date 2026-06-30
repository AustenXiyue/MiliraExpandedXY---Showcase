using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Xml;

/// <summary>ThingDef XML锛氬喅绛栧崟鍏冧竴琛岄厤缃紙瑙ｆ瀽涓?<see cref="MiliraExpandedXY.Drone.Decision.DecisionUnitSpec"/>锛夈€?/summary>
/// <remarks>鐢?<see cref="DecisionUnitSpecFactory"/> 璇诲彇锛涘瓧娈靛悕涓?RimWorld Scribe/XML 鑺傜偣瀵瑰簲銆?/remarks>
public sealed class DecisionUnitConfig : IExposable
{
    public string behaviorId;
    public string tacticDef;
    public string primaryExecuteModuleId;
    public List<string> secondaryExecuteModuleIds;
    public int tier = -1;
    public int editorOrder = -1;
    public float executePowerCostMultiplier = 1f;
    public List<DecisionParamEntry> parameters;

    public void ExposeData()
    {
        Scribe_Values.Look(ref behaviorId, "behaviorId");
        Scribe_Values.Look(ref tacticDef, "tacticDef");
        Scribe_Values.Look(ref primaryExecuteModuleId, "primaryExecuteModuleId");
        Scribe_Collections.Look(ref secondaryExecuteModuleIds, "secondaryExecuteModuleIds", LookMode.Value);
        Scribe_Values.Look(ref tier, "tier", -1);
        Scribe_Values.Look(ref editorOrder, "editorOrder", -1);
        Scribe_Values.Look(ref executePowerCostMultiplier, "executePowerCostMultiplier", 1f);
        Scribe_Collections.Look(ref parameters, "parameters", LookMode.Deep);
    }

    public DecisionUnitConfig Clone()
    {
        List<string> clonedSecondary = null;
        if (secondaryExecuteModuleIds != null && secondaryExecuteModuleIds.Count > 0)
        {
            clonedSecondary = new List<string>(secondaryExecuteModuleIds);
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

        return new DecisionUnitConfig
        {
            behaviorId = behaviorId,
            tacticDef = tacticDef,
            primaryExecuteModuleId = primaryExecuteModuleId,
            secondaryExecuteModuleIds = clonedSecondary,
            tier = tier,
            editorOrder = editorOrder,
            executePowerCostMultiplier = executePowerCostMultiplier,
            parameters = clonedParameters
        };
    }
}
