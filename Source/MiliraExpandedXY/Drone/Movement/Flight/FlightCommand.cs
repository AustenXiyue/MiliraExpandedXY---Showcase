using UnityEngine;

namespace MiliraExpandedXY.Drone.Core;

/// <summary>
/// 发给 <see cref="Movement.DroneMovementRuntime"/> 的瞬时位移意图：水平目标点 + 调试分类标签。
/// </summary>
/// <remarks>
/// 战术会话（风筝、跟随、穿刺等）通过 <c>ApplyFlightCommand</c> 或等价 API 提交；无效命令表示不覆盖当前飞控状态。
/// </remarks>
internal sealed class FlightCommand
{
    /// <summary>无效占位命令，不触发位移更新。</summary>
    internal static FlightCommand None => new() { IsValid = false };

    /// <summary>是否为有效命令。</summary>
    internal bool IsValid { get; set; } = true;

    /// <summary>水平目标世界坐标（Y 会被归零）。</summary>
    internal Vector3 TargetPosition { get; set; }

    /// <summary>调试/Gizmo 用命令种类字符串。</summary>
    internal string DebugKind { get; set; } = "Translate";

    /// <summary>构造平移到 <paramref name="targetPos"/> 的命令。</summary>
    internal static FlightCommand CreateTranslate(Vector3 targetPos, string debugKind = "Translate")
    {
        targetPos.y = 0f;
        return new FlightCommand
        {
            IsValid = true,
            TargetPosition = targetPos,
            DebugKind = debugKind
        };
    }
}
