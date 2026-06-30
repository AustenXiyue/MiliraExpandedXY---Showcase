namespace MiliraExpandedXY.Drone.Enums;

/// <summary>
/// Directional 下接近目标速度的方式：<see cref="Predictive"/> 为提前压速（推力 headroom + 超速拉回）；
/// <see cref="HardBrake"/> 为进入制动区后以减速度为主将水平速率拉到目标。
/// </summary>
/// <remarks>
/// 由 <see cref="Core.FlightKinematicsProfile"/> 等运动配置引用，在 <see cref="Movement.DroneMovementRuntime"/> 中参与限速决策。
/// </remarks>
public enum DroneSpeedApproachMode
{
    /// <summary>预测式平滑接近期望速率。</summary>
    Predictive,

    /// <summary>进入制动区后强减速对齐速率。</summary>
    HardBrake
}
