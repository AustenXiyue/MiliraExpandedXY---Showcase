using Verse;

namespace MiliraExpandedXY.Drone.Demo;

/// <summary>
/// 调试用：随 <see cref="Defof_MEXY.MEXY_DebugDroneCommandLink"/> 挂在殖民者身上，标记其曾通过 Dev 按钮生成过 Demo 无人机；
/// Gizmo 由 <see cref="MiliraExpandedXY.MEXY_Patch_PawnDebugDroneGizmo"/> 根据是否存在该 Hediff 追加（原版 HediffComp 无 Gizmo 钩子）。
/// </summary>
internal class HediffComp_DemoDroneCommandLink : HediffComp
{
}
