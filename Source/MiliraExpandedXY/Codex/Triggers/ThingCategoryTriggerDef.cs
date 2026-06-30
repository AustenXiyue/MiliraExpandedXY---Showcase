using RimWorld;
using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 根据 thingCategories 是否包含指定 ThingCategoryDef 判断。
/// </summary>
public class ThingCategoryTriggerDef : CodexCategoryTriggerDef
{
    /// <summary>要匹配的 ThingCategoryDef（如 Animals）。</summary>
    public ThingCategoryDef thingCategory;

    public override bool Matches(Def def)
    {
        if (thingCategory == null)
        {
            return false;
        }

        ThingDef race = null;
        if (def is ThingDef td)
        {
            race = td;
        }
        else if (def is PawnKindDef pk && pk.race != null)
        {
            race = pk.race;
        }

        if (race?.thingCategories == null || race.thingCategories.Count == 0)
        {
            return false;
        }

        return race.thingCategories.Contains(thingCategory);
    }
}
