using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Buildings;

public class WorkGiver_OperatePlanetaryMatterExtractor : WorkGiver_Scanner
{
    public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

    public override bool Prioritized => true;

    public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
    {
        if (pawn?.MapHeld == null)
        {
            yield break;
        }

        if (Defof_MEXY.MiliraExpandedXY_AutoMatterExtractor != null)
        {
            List<Thing> things = pawn.MapHeld.listerThings.ThingsOfDef(Defof_MEXY.MiliraExpandedXY_AutoMatterExtractor);
            for (int i = 0; i < things.Count; i++)
            {
                yield return things[i];
            }
        }
    }

    public override bool ShouldSkip(Pawn pawn, bool forced = false)
    {
        return pawn?.MapHeld == null
            || Defof_MEXY.MiliraExpandedXY_AutoMatterExtractor == null;
    }

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (pawn == null
            || t is not Building building
            || building.def != Defof_MEXY.MiliraExpandedXY_AutoMatterExtractor)
        {
            return false;
        }

        PlanetaryMatterExtractor_ThingComp comp = building.GetComp<PlanetaryMatterExtractor_ThingComp>();
        if (comp == null || !comp.CanBeOperatedNowBy(pawn))
        {
            return false;
        }

        if (!pawn.CanReserveAndReach(building, PathEndMode.InteractionCell, Danger.Some, 1, -1, null, forced))
        {
            return false;
        }

        return !building.Position.IsForbidden(pawn);
    }

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (!HasJobOnThing(pawn, t, forced))
        {
            return null;
        }

        Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_OperatePlanetaryMatterExtractor, t, t.InteractionCell);
        job.expiryInterval = -1;
        job.checkOverrideOnExpire = true;
        return job;
    }

    public override float GetPriority(Pawn pawn, TargetInfo t)
    {
        if (t.Thing is not Building building)
        {
            return 0f;
        }

        PlanetaryMatterExtractor_ThingComp comp = building.GetComp<PlanetaryMatterExtractor_ThingComp>();
        return comp != null && comp.CanBeOperatedNowBy(pawn) ? 9f : 0f;
    }
}
