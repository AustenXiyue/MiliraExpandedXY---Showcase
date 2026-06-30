namespace MiliraExpandedXY.Drone.Enums;

/// <summary>
/// Directional 模式下转向率随角度误差变化的曲线形状（影响转弯手感）。
/// </summary>
/// <remarks>
/// 由 <see cref="Core.FlightKinematicsProfile.DirectionalVelocityHeadingTurnRateCurve"/> 配置；用于定向模式下**水平速度方向**每 tick 转角上限随速插值（与机身绘制偏航步长无关）。
/// </remarks>
public enum DroneTurnRateCurveType
{
    /// <summary>线性插值。</summary>
    Linear,

    /// <summary>二次曲线。</summary>
    Quadratic,

    /// <summary>平滑阶跃（SmoothStep）。</summary>
    SmoothStep
}
