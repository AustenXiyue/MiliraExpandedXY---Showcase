using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 判断是否为野生植物：有 wildClusterWeight &gt; 0 或无可播种标签（仅野生出现）。
/// </summary>
public class PlantWildTriggerDef : CodexCategoryTriggerDef
{
    /// <summary>true = 非野生时通过；false = 野生时通过。</summary>
    public bool inverse = false;

    public override bool Matches(Def def)
    {
        if (def is not ThingDef td || td.plant == null)
        {
            return inverse;
        }

        bool noSowTags = td.plant.sowTags == null || td.plant.sowTags.Count == 0;
        bool hasWildWeight = td.plant.wildClusterWeight > 0f;
        bool isWild = hasWildWeight || noSowTags;
        return inverse ? !isWild : isWild;
    }
}
