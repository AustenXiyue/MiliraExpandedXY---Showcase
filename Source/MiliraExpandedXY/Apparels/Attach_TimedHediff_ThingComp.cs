using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Apparels;

public class Attach_TimedHediff_ThingComp : ThingComp
{
    public CompProperties_Attach_TimedHediff_ThingComp Props => (CompProperties_Attach_TimedHediff_ThingComp)props;

    Pawn pawn
    {
        get
        {
            if (parent is Apparel apparel)
            {
                return apparel.Wearer;
            }
            else if (parent is Pawn pawn)
            {
                return pawn;
            }
            return null;
        }
    }

    public override void CompTick()
    {
        if (!parent.IsHashIntervalTick(Props.checkInterval) || parent is not ThingWithComps thingWithComps)
        {
            return;
        }
        if (pawn == null)
        {
            return;
        }
        Hediff existingHediff = pawn.health.hediffSet.GetFirstHediffOfDef(Props.hediff);

        if (existingHediff == null)
        {
            BodyPartRecord part = pawn.RaceProps.body.AllParts[0];
            if (part != null)
            {
                existingHediff = pawn.health.AddHediff(Props.hediff, part);
            }
        }

        if (existingHediff != null)
        {
            existingHediff.Severity = 1f;

            existingHediff.TryGetComp<HediffComp_Disappears>()?.SetDuration(Props.checkInterval + 5);
        }

    }

}

public class CompProperties_Attach_TimedHediff_ThingComp : CompProperties
{

    public HediffDef hediff;

    public int checkInterval = 360;

    public CompProperties_Attach_TimedHediff_ThingComp()
    {
        this.compClass = typeof(Attach_TimedHediff_ThingComp);
    }
}
