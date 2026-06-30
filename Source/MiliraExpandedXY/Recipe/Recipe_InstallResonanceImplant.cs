using RimWorld;
using Verse;

namespace MiliraExpandedXY
{
    public class Recipe_InstallResonanceImplant : Recipe_AddHediff
    {
        public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null)
        {
            return base.AvailableOnNow(thing, part)
                && thing is Pawn pawn
                && pawn.GetPsylinkLevel() >= 1;
        }
    }
}
