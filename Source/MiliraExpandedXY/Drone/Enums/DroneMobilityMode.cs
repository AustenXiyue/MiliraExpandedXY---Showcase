namespace MiliraExpandedXY.Drone.Enums;

/// <summary>
/// 无人机水平机动范式：全向漂移推进 vs 机头指向性推进。
/// </summary>
/// <remarks>
/// <see cref="Movement.DroneMovementRuntime"/> 根据距离、策略与滞回在两种模式间切换；战术会话通过 <see cref="Core.FlightCommand"/> 等驱动位移。
/// </remarks>
public enum DroneMobilityMode
{
    /// <summary>全向弹簧/漂移式移动。</summary>
    Omni,

    /// <summary>带转弯率约束的指向性移动。</summary>
    Directional
}
