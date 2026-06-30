namespace MiliraExpandedXY.Drone.Enums;

/// <summary>
/// Session 运行中的机头朝向模式；idle 时不参与决策，统一固定朝上。
/// </summary>
/// <remarks>
/// 由 <see cref="Movement.DroneMovementRuntime.SetYawBasisPolicy"/> 设置，在
/// <see cref="Movement.DroneMovementRuntime"/> 的朝向求解中读取。
/// </remarks>
public enum DroneYawBasisPolicy
{
    /// <summary>Keep the current yaw; do not resolve a new facing target.</summary>
    HoldCurrent = 0,

    /// <summary>固定世界 yaw=0，用于悬停、等待、idle 等场景。</summary>
    FixedUp = 1,

    /// <summary>机头沿当前速度方向，用于 Directional 赶路。</summary>
    FaceVelocity = 2,

    /// <summary>机头朝向当前战斗/射击目标。</summary>
    FaceTarget = 3,

    /// <summary>机头沿路径 heading 或轨道切线方向。</summary>
    FollowPath = 4
}
