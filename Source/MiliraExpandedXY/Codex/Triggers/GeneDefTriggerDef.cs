using RimWorld;
using Verse;

namespace MiliraExpandedXY;

public class GeneDefTriggerDef : CodexCategoryTriggerDef
{
    public bool inverse = false;

    public override bool Matches(Def def)
    {
        bool matched = def is GeneDef;
        return inverse ? !matched : matched;
    }
}
