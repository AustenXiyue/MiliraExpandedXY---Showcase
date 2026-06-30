namespace MiliraExpandedXY.Drone.Path;

/// <summary>飞控在接近该路径节点时采用的策略（模块化「到达/途经」语义）。</summary>
internal enum DronePathApproachStyle
{
    /// <summary>完整接近：Omni/Directional 分带、Handoff 减速、到达制动、贴目标 Snap 均按 profile 生效。</summary>
    Default,

    /// <summary>
    /// 途经点：抑制 Omni 过早接管与 Handoff/到达制动，并避免 Snap 吸到该点，便于连续飞向下一节点。
    /// 仅对「非路径最后一节」有意义；最后一节应使用 <see cref="Default"/>。
    /// </summary>
    Transit
}
