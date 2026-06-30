using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Hediffs;

public class ShieldCore_DebugRefill_HediffComp : HediffComp
{
    public override void CompPostTick(ref float severityAdjustment)
    {
        base.CompPostTick(ref severityAdjustment);
        if (Find.TickManager.TicksGame % 60 != 0)
        {
            return;
        }

        Pawn pawn = parent.pawn;
        List<Need> needs = pawn.needs?.AllNeeds;
        if (needs == null)
        {
            return;
        }

        for (int i = 0; i < needs.Count; i++)
        {
            needs[i].CurLevel = needs[i].MaxLevel;
        }
    }
}

public class CompProperties_ShieldCore_DebugRefill : HediffCompProperties
{
    public CompProperties_ShieldCore_DebugRefill()
    {
        this.compClass = typeof(ShieldCore_DebugRefill_HediffComp);
    }
}
