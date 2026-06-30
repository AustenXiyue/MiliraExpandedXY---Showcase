using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 判断植物是否可播种：plant.sowTags != null 且非空。
/// </summary>
public class PlantSowTagsTriggerDef : CodexCategoryTriggerDef
{
    /// <summary>true = 无 sowTags 时通过；false = 有 sowTags 时通过。</summary>
    public bool inverse = false;

    public override bool Matches(Def def)
    {
        if (def is not ThingDef td || td.plant == null)
        {
            return inverse;
        }

        bool hasSowTags = td.plant.sowTags != null && td.plant.sowTags.Count > 0;
        return inverse ? !hasSowTags : hasSowTags;
    }
}
