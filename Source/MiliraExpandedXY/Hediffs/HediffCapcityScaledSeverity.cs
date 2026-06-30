using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using Verse;

namespace MiliraExpandedXY.Hediffs;

public class HediffCapcityScaledSeverity : HediffWithSeverityLabel
{
    public override float PainOffset
    {
        get
        {
            if (CurStage != null && !causesNoPain)
            {
                float severityPercentage = Severity / def.maxSeverity;
                return CurStage.painOffset * severityPercentage;
            }

            return 0f;
        }
    }

    public override void Tick()
    {
        base.Tick();
        if (pawn.Dead)
            return;
        if (Find.TickManager.TicksGame % 60 == 0)
        {
            pawn.health.CheckForStateChange(null, null);
        }
        if (Find.TickManager.TicksGame % 10 == 0)
        {
            pawn.health.capacities.Notify_CapacityLevelsDirty();
            pawn.health.hediffSet.DirtyPainCache();
        }
    }
}
