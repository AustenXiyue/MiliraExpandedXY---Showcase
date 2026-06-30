using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY.Effects;

public class SubEffecter_GroupedChance_OneOnly : SubEffecter_GroupedChance
{


    public SubEffecter_GroupedChance_OneOnly(SubEffecterDef subDef, Effecter parent)
        : base(subDef, parent)
    {
    }


    public override void SubTrigger(
        TargetInfo A,
        TargetInfo B,
        int overrideSpawnTick = -1,
        bool force = false
    )
    {
        if (!def.subTriggerOnSpawn && Find.TickManager.TicksGame == parent.spawnTick)
        {
            return;
        }

        if (children.Count > 0)
        {
            SubEffecter chosen = children.RandomElement();
            chosen.SubTrigger(A, B, overrideSpawnTick, force);
        }
    }
}
