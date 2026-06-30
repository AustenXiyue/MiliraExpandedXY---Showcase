using Verse;

namespace MiliraExpandedXY.Drone.Movement;

/// <summary>
/// 飞控每 tick 所需的环境（扫描体、时间、身份）；由 <see cref="MiliraExpandedXY.Drone.Core.DroneRuntimeContext"/> 实现。
/// </summary>
public interface IDroneMovementTickHost
{
    /// <summary>无人机实体。</summary>
    ThingWithComps DroneThing { get; }

    /// <summary>宿主实体。</summary>
    Thing OwnerThing { get; }

    /// <summary>用于地图/派系查询的参考 Thing。</summary>
    Thing GetScannerThing();

    /// <summary>当前游戏 tick。</summary>
    int CurrentTick();
}
