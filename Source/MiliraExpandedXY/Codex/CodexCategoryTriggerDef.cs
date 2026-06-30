using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 图鉴分类用触发器基类。子类在 Matches(Def) 中实现具体判定逻辑。
/// </summary>
public abstract class CodexCategoryTriggerDef : Def
{
    /// <summary>
    /// 对给定 Def（ThingDef 或 PawnKindDef）判断是否满足本触发器。
    /// </summary>
    public abstract bool Matches(Def def);
}
