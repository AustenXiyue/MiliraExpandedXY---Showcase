using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.Tactics;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Framework;

/// <summary>
/// 静态注册表：按 Id 解析 <see cref="IDroneTacticModule"/>（穿刺、游荡、桶扫、跟随等）。
/// </summary>
/// <remarks>在静态构造中注册内建模块；运行时控制器通过 <see cref="TryResolve"/> 查找。</remarks>
internal static class DroneTacticRegistry
{
    private static readonly Dictionary<string, IDroneTacticModule> ById =
        new(StringComparer.OrdinalIgnoreCase);

    internal static IEnumerable<IDroneTacticModule> AllModules => ById.Values;

    static DroneTacticRegistry()
    {
        Register(new IdleWanderNearOwnerTacticModule());
        Register(new GarrisonInnerTacticModule());
        Register(new GarrisonOuterTacticModule());
        Register(new AutoSeekBasicTacticModule());
        Register(new AutoSeekSonicSuppressionTacticModule());
        Register(new ConstructionAssistTacticModule());
        Register(new CraftingAssistTacticModule());
        Register(new OwnerFollowAttackTacticModule());
        Register(new ForceDecayShieldTacticModule());
        Register(new AutoPierceRunTactic());
        Register(new AoeHediffTacticModule());
        Register(new SustainedPierceTacticModule());
        Register(new TendWoundedAllyTacticModule());
        Register(new MaintainPersonalShieldTacticModule());
        Register(new MaintainOwnerInvisibilityTacticModule());
        Register(new ShieldNodeProjectionTacticModule());
        Register(new AutoShieldNodeProjectionTacticModule());
        Register(new ManualShieldNodeProjectionTacticModule());
        Register(new ReturnHomeTacticModule());
        Register(new LongSwordControlTacticModule());
    }

    /// <summary>向内部字典注册模块（忽略 null 或空 Id）。</summary>
    private static void Register(IDroneTacticModule module)
    {
        if (module?.Id == null)
        {
            return;
        }

        ById[module.Id] = module;
    }

    /// <summary>按 Id 查找战术模块；不存在则返回 null。</summary>
    internal static IDroneTacticModule TryResolve(string tacticId)
    {
        if (string.IsNullOrWhiteSpace(tacticId))
        {
            return null;
        }

        return ById.TryGetValue(tacticId.Trim(), out IDroneTacticModule m) ? m : null;
    }
}
