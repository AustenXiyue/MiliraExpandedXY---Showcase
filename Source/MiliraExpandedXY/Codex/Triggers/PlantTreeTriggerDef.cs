using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 判断是否为树木：plant.IsTree。
/// </summary>
public class PlantTreeTriggerDef : CodexCategoryTriggerDef
{
    /// <summary>true = 非树木时通过；false = 树木时通过。</summary>
    public bool inverse = false;

    public override bool Matches(Def def)
    {
        if (def is not ThingDef td || td.plant == null)
        {
            return inverse;
        }

        bool isTree = td.plant.IsTree;
        return inverse ? !isTree : isTree;
    }
}
