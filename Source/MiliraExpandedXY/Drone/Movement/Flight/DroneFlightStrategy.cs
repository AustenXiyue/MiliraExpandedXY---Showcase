namespace MiliraExpandedXY.Drone.Core;

/// <summary>
/// 飞行策略数据：全局 Omni/Directional 切换、入口过渡与动力学参数的高层开关。
/// </summary>
/// <remarks>
/// 通常作为 <see cref="FlightKinematicsProfile"/> 的一部分或通过
/// <see cref="Movement.DroneMovementRuntime"/> 的活动策略引用。
/// </remarks>
internal sealed partial class DroneFlightStrategy
{
    internal static readonly DroneFlightStrategy Default = new() { StrategyId = "Default" };

    #region 标识

    /// <summary>策略标识，用于预设、存档与调试。</summary>
    internal string StrategyId { get; set; } = "Default";

    #endregion

    internal bool CanOmniMobility { get; set; } = true;
    internal bool CanDirectionalMobility { get; set; } = true;

    /// <summary>
    /// 当 <see cref="MobilityOmniModeReachTicks"/> 小于等于 0 时用于 Omni/Directional 模式分界。
    /// 中心距离为 <c>OmniMaxSpeedCellsPerSecond * (本值 / 60)</c>。
    /// </summary>
    internal int MobilityOmniDirectionalReachTicks { get; set; } = 120;

    /// <summary>
    /// 大于 0 时，Omni/Directional 模式切换与预对齐改用本 tick 数。
    /// </summary>
    internal int MobilityOmniModeReachTicks { get; set; } = 30;

    internal float ModeSwitchHysteresisCells { get; set; } = 1f;
    internal int MinModeHoldTicks { get; set; } = 5;

    /// <summary>Directional 入口判定“已对齐”时允许的角度偏差。</summary>
    internal float DirectionalEntryAlignToleranceDeg { get; set; } = 12f;

    /// <summary>Directional 入口态最长持续 tick 数，超时后强制进入 Directional 推进。</summary>
    internal int DirectionalEntryMaxAlignTicks { get; set; } = 24;

    /// <summary>入口对齐阶段的水平速度衰减强度倍数。</summary>
    internal float DirectionalEntryBrakeDecelScale { get; set; } = 1f;

    /// <summary>入口刹车对齐阶段保留的最小水平速度。</summary>
    internal float DirectionalEntryMinSpeedCs { get; set; } = 0f;

    /// <summary>
    /// 仅在 Directional 模式下生效：将 Omni 弹簧项按权重叠加后再做指向性解算。
    /// </summary>
    internal float DirectionalOmniBlend { get; set; } = 0f;

    /// <summary>深拷贝当前策略字段，用于运行时切换预设而不污染模板。</summary>
    internal DroneFlightStrategy Clone()
    {
        return new DroneFlightStrategy
        {
            StrategyId = StrategyId,
            CanOmniMobility = CanOmniMobility,
            CanDirectionalMobility = CanDirectionalMobility,
            MobilityOmniDirectionalReachTicks = MobilityOmniDirectionalReachTicks,
            MobilityOmniModeReachTicks = MobilityOmniModeReachTicks,
            ModeSwitchHysteresisCells = ModeSwitchHysteresisCells,
            MinModeHoldTicks = MinModeHoldTicks,
            DirectionalEntryAlignToleranceDeg = DirectionalEntryAlignToleranceDeg,
            DirectionalEntryMaxAlignTicks = DirectionalEntryMaxAlignTicks,
            DirectionalEntryBrakeDecelScale = DirectionalEntryBrakeDecelScale,
            DirectionalEntryMinSpeedCs = DirectionalEntryMinSpeedCs,
            DirectionalOmniBlend = DirectionalOmniBlend,
        };
    }
}
