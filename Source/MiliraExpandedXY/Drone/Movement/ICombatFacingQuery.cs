using UnityEngine;

namespace MiliraExpandedXY.Drone.Movement;

/// <summary>
/// 飞控朝向对战斗黑板的只读查询，由 <see cref="MiliraExpandedXY.Drone.Core.DroneRuntimeContext"/> 实现。
/// </summary>
public interface ICombatFacingQuery
{
    /// <summary>优先 CurrentAttackTarget，其次 TempTarget，再次宿主战斗焦点。</summary>
    /// <remarks><see cref="DroneMovementRuntime"/> 在 <c>FaceTarget</c> 模式下逐 tick 查询。</remarks>
    bool TryGetCombatTargetFacingYaw(Vector3 visualPos, out float yaw);
}
