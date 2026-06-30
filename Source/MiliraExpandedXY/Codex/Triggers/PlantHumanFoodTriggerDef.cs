using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 判断植物是否为人食：plant.humanFoodPlant == true。
/// </summary>
public class PlantHumanFoodTriggerDef : CodexCategoryTriggerDef
{
    /// <summary>true = 非人食时通过；false = 人食时通过。</summary>
    public bool inverse = false;

    public override bool Matches(Def def)
    {
        if (def is not ThingDef td || td.plant == null)
        {
            return inverse;
        }

        bool isHumanFood = td.plant.humanFoodPlant;
        return inverse ? !isHumanFood : isHumanFood;
    }
}
