using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Movement;

namespace MiliraExpandedXY.Drone.Movement.Policies;

/// <summary>
/// 将当前路径节点与飞控状态解析为 <see cref="SegmentResolution"/>（段剖面、限速模板、是否抑制交接减速等）。
/// </summary>
/// <remarks><see cref="DroneMovementRuntime"/> 每 tick 通过 <see cref="DroneMovementRuntime.SetSegmentPolicy"/> 注入实现（默认 <see cref="DefaultSegmentPolicy"/>）。</remarks>
internal interface IDroneSegmentPolicy
{
    /// <summary>根据上下文返回本段飞控解析结果。</summary>
    SegmentResolution Resolve(in SegmentPolicyContext context);
}
