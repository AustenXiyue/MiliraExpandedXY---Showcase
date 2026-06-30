using RimWorld;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Buildings;

public class WorkGiver_DoBill_MatterRecompose : WorkGiver_DoBill
{
    public override bool HasJobOnThing(Pawn pawn, Thing thing, bool forced = false)
    {
        if (!base.HasJobOnThing(pawn, thing, forced))
        {
            return false;
        }

        return HasFuelForAnyRunnableRecomposeBill(thing);
    }

    public override Job JobOnThing(Pawn pawn, Thing thing, bool forced = false)
    {
        if (!HasFuelForAnyRunnableRecomposeBill(thing))
        {
            return null;
        }

        return base.JobOnThing(pawn, thing, forced);
    }

    private static bool HasFuelForAnyRunnableRecomposeBill(Thing thing)
    {
        if (thing is not IBillGiver billGiver)
        {
            return false;
        }

        CompRefuelable refuelable = (thing as ThingWithComps)?.GetComp<CompRefuelable>();
        if (refuelable == null)
        {
            return false;
        }

        bool hasAnyRecomposeBill = false;
        var bills = billGiver.BillStack?.Bills;
        if (bills == null)
        {
            return false;
        }

        for (int i = 0; i < bills.Count; i++)
        {
            if (bills[i] is not Bill_Production bill || bill.suspended || !bill.ShouldDoNow())
            {
                continue;
            }

            MatterRecomposeRecipeExtension ext =
                bill.recipe?.GetModExtension<MatterRecomposeRecipeExtension>();
            if (ext == null)
            {
                continue;
            }

            hasAnyRecomposeBill = true;
            float required = ext.requiredMatterUnits <= 0f ? 0.001f : ext.requiredMatterUnits;
            if (refuelable.Fuel + 0.0001f >= required)
            {
                return true;
            }
        }

        // 没有任何重组账单时，不阻止其他账单逻辑；有重组账单但燃料都不足时阻止派工。
        return !hasAnyRecomposeBill;
    }
}
