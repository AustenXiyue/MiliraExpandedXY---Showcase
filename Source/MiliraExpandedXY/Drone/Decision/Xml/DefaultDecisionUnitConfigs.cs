using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Decision;

namespace MiliraExpandedXY.Drone.Decision.Xml;

/// <summary>鏈湪 ThingDef 閰嶇疆 decisionUnits 鏃朵娇鐢ㄧ殑鍐呭缓鍐崇瓥鍗曞厓琛ㄣ€?/summary>
internal static class DefaultDecisionUnitConfigs
{
    internal const string IntrinsicIdleTacticId = "IdleWanderNearOwner";
    internal const string IntrinsicNoneExecuteModuleId = "None";
    internal const string ReturnHomeTacticId = "ReturnHome";
    internal const string ForcedReturnHomeBehaviorId = "ForcedReturnHome";
    internal const string SoftReturnHomeBehaviorId = "SoftReturnHome";
    internal const int IdleTier = 0;
    internal const int MinEditableTier = 1;
    internal const int DefaultEditableTier = 50;
    internal const int MaxTier = 99;

    /// <summary>杩斿洖妗舵壂浼樺厛銆佽窡鎵撴涔嬨€佸緟鏈烘父鑽＄殑榛樿缁勫悎锛堟棤绌垮埡銆佹棤鍗垗锛夈€?/summary>
    internal static List<DecisionUnitConfig> Build()
    {
        return new List<DecisionUnitConfig>
        {
            new DecisionUnitConfig
            {
                behaviorId = IntrinsicIdleTacticId,
                tacticDef = IntrinsicIdleTacticId,
                primaryExecuteModuleId = IntrinsicNoneExecuteModuleId,
                tier = IdleTier,
                editorOrder = int.MaxValue,
                parameters = new List<DecisionParamEntry>()
            },
        };
    }

    internal static bool IsIntrinsicDefaultExecuteModuleId(string executeModuleId)
    {
        return string.Equals(
            executeModuleId?.Trim(),
            IntrinsicNoneExecuteModuleId,
            StringComparison.OrdinalIgnoreCase
        );
    }

    internal static bool IsIntrinsicDefaultDecisionUnit(DecisionUnitConfig config)
    {
        return config != null
            && IsIntrinsicDefaultExecuteModuleId(config.primaryExecuteModuleId)
            && (
                string.Equals(config.tacticDef?.Trim(), IntrinsicIdleTacticId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(config.tacticDef?.Trim(), ReturnHomeTacticId, StringComparison.OrdinalIgnoreCase)
            );
    }

    internal static bool IsIntrinsicIdleDecisionUnit(DecisionUnitConfig config)
    {
        return config != null
            && IsIntrinsicDefaultExecuteModuleId(config.primaryExecuteModuleId)
            && string.Equals(config.tacticDef?.Trim(), IntrinsicIdleTacticId, StringComparison.OrdinalIgnoreCase);
    }

    internal static void NormalizeDecisionUnitConfig(DecisionUnitConfig config, int fallbackEditorOrder)
    {
        if (config == null)
        {
            return;
        }

        config.tier = ResolveTier(config);
        if (IsIntrinsicIdleDecisionUnit(config))
        {
            config.editorOrder = int.MaxValue;
            return;
        }

        if (config.editorOrder < 0)
        {
            config.editorOrder = fallbackEditorOrder < 0 ? int.MaxValue : fallbackEditorOrder;
        }
    }

    internal static int ResolveTier(DecisionUnitConfig config)
    {
        if (config == null)
        {
            return IdleTier;
        }

        if (IsIntrinsicIdleDecisionUnit(config))
        {
            return IdleTier;
        }

        return config.tier >= 0 ? ClampEditableTier(config.tier) : DefaultEditableTier;
    }

    internal static int ClampEditableTier(int value)
    {
        if (value < MinEditableTier)
        {
            return MinEditableTier;
        }

        return value > MaxTier ? MaxTier : value;
    }

    internal static DecisionUnitSpec BuildForcedReturnHomeSpec() =>
        new(
            ForcedReturnHomeBehaviorId,
            ReturnHomeTacticId,
            IntrinsicNoneExecuteModuleId,
            Array.Empty<string>(),
            MaxTier,
            0,
            new Dictionary<string, string>
            {
                { "tactic.returnHome.arrivalRadiusCells", "1.5" },
                { "tactic.returnHome.timeoutTicks", "3600" }
            },
            0f,
            1f
        );

    internal static DecisionUnitSpec BuildSoftReturnHomeSpec() =>
        new(
            SoftReturnHomeBehaviorId,
            ReturnHomeTacticId,
            IntrinsicNoneExecuteModuleId,
            Array.Empty<string>(),
            1,
            int.MaxValue - 1,
            new Dictionary<string, string>
            {
                { "tactic.returnHome.arrivalRadiusCells", "1.5" },
                { "tactic.returnHome.timeoutTicks", "1800" }
            },
            0f,
            1f
        );
}
