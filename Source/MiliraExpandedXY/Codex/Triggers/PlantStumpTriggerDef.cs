using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 判断是否为树桩：plant.isStump == true。
/// inverse=true 时可作为「非树桩」条件，用于根分类排除树桩。
/// </summary>
public class PlantStumpTriggerDef : CodexCategoryTriggerDef
{
    /// <summary>true = 非树桩时通过；false = 树桩时通过。</summary>
    public bool inverse = false;

    public override bool Matches(Def def)
    {
        if (def is not ThingDef td || td.plant == null)
        {
            return inverse;
        }

        bool isStump = td.plant.isStump;
        return inverse ? !isStump : isStump;
    }
}
