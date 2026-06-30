using RimWorld;
using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 判断 Def 是否为掠食者（race.predator）。
/// </summary>
public class PredatorTriggerDef : CodexCategoryTriggerDef
{
    /// <summary>true = 非掠食者时通过；false = 掠食者时通过。</summary>
    public bool inverse = false;

    public override bool Matches(Def def)
    {
        ThingDef race = null;
        if (def is ThingDef td && td.race != null)
        {
            race = td;
        }
        else if (def is PawnKindDef pk && pk.race != null)
        {
            race = pk.race;
        }

        bool isPredator = race?.race?.predator ?? false;
        return inverse ? !isPredator : isPredator;
    }
}
