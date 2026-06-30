using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Decision.Xml;

namespace MiliraExpandedXY.Drone.Decision;

public static class DecisionUnitAllowlist
{
    public static bool IsUnitAllowed(
        DecisionUnitSpec spec,
        IReadOnlyList<string> installedExecuteModuleIds
    )
    {
        if (spec == null)
        {
            return false;
        }

        if (!IsTacticAllowedForExecuteModule(spec.PrimaryExecuteModuleId, spec.TacticId))
        {
            return false;
        }

        if (installedExecuteModuleIds != null && installedExecuteModuleIds.Count > 0
            && !ContainsId(installedExecuteModuleIds, spec.PrimaryExecuteModuleId))
        {
            return false;
        }

        return true;
    }

    public static bool IsTacticAllowedForExecuteModule(string executeModuleId, string tacticId)
    {
        return DroneExecuteModuleDefLookup.IsTacticAllowed(executeModuleId, tacticId);
    }

    private static bool ContainsId(IReadOnlyList<string> list, string id)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i]?.Trim(), id, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
