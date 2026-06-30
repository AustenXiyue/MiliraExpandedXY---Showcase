using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 判断是否为洞穴植物：plant.cavePlant == true。
/// </summary>
public class PlantCaveTriggerDef : CodexCategoryTriggerDef
{
    /// <summary>true = 非洞穴植物时通过；false = 洞穴植物时通过。</summary>
    public bool inverse = false;

    public override bool Matches(Def def)
    {
        if (def is not ThingDef td || td.plant == null)
        {
            return inverse;
        }

        bool isCave = td.plant.cavePlant;
        return inverse ? !isCave : isCave;
    }
}
