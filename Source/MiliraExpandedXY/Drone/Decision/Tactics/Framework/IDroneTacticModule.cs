using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Framework;

/// <summary>
/// 战术插件：负责「是否选中」与「启动会话」；不直接执行效果（效果由 ExecuteModule 负责）。
/// </summary>
/// <remarks>具体实现注册在 <see cref="DroneTacticRegistry"/>；由运行时控制器直接调用。</remarks>
internal interface IDroneTacticModule
{
    /// <summary>与 <see cref="DecisionUnitSpec.TacticId"/> 及注册表键一致。</summary>
    string Id { get; }

    /// <summary>返回非正表示本战术当前不适用；正数参与与同类决策单元的权重比较（具体比较方式见战术模块）。</summary>
    int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec);

    /// <summary>构造一次战术会话；失败返回 null（无有效目标等）。</summary>
    IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec);
}
