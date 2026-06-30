using RimWorld;
using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 判断植物用途：plant.purpose 与指定值匹配（如 Beauty、Misc、Food、Health）。
/// </summary>
public class PlantPurposeTriggerDef : CodexCategoryTriggerDef
{
    /// <summary>要匹配的用途（如 Beauty, Misc, Food, Health）。</summary>
    public string purpose;

    /// <summary>true = 不匹配时通过；false = 匹配时通过。</summary>
    public bool inverse = false;

    public override bool Matches(Def def)
    {
        if (def is not ThingDef td || td.plant == null || purpose.NullOrEmpty())
        {
            return inverse;
        }

        bool matched = td.plant.purpose.ToString() == purpose;
        return inverse ? !matched : matched;
    }
}
