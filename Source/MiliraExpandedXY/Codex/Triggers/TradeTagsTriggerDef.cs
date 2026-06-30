using RimWorld;
using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 根据 tradeTags 是否包含/不包含指定标签判断。
/// </summary>
public class TradeTagsTriggerDef : CodexCategoryTriggerDef
{
    /// <summary>要匹配的 tradeTag（defName 或标签字符串）。</summary>
    public string matchTag;

    /// <summary>true = 不包含时通过；false = 包含时通过。</summary>
    public bool inverse = false;

    public override bool Matches(Def def)
    {
        if (matchTag.NullOrEmpty())
        {
            return false;
        }

        ThingDef thingDef = null;
        if (def is ThingDef td)
        {
            thingDef = td;
        }
        else if (def is PawnKindDef pk && pk.race != null)
        {
            thingDef = pk.race;
        }

        if (thingDef?.tradeTags == null)
        {
            return inverse;
        }

        bool contains = thingDef.tradeTags.Contains(matchTag);
        return inverse ? !contains : contains;
    }
}
