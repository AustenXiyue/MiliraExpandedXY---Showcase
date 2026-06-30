using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY;

public class ResurrectMiracle_JobDriver : JobDriver
{
    private Mote warmupMote;
    private Mote warmupMote1;
    //private Effecter warmupEffecter;

    private Corpse Corpse => (Corpse)job.GetTarget(TargetIndex.A).Thing;

    private Thing Item => job.GetTarget(TargetIndex.B).Thing;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        if (pawn.Reserve(Corpse, job, 1, -1, null, errorOnFailed))
        {
            return pawn.Reserve(Item, job, 1, -1, null, errorOnFailed);
        }
        return false;
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        yield return Toils_Goto
            .GotoThing(TargetIndex.B, PathEndMode.Touch)
            .FailOnDespawnedOrNull(TargetIndex.B)
            .FailOnDespawnedOrNull(TargetIndex.A);
        yield return Toils_Haul.StartCarryThing(TargetIndex.B);
        yield return Toils_Goto
            .GotoThing(TargetIndex.A, PathEndMode.Touch)
            .FailOnDespawnedOrNull(TargetIndex.A);
        Toil toil = Toils_General.Wait(600);
        toil.WithProgressBarToilDelay(TargetIndex.A);
        toil.FailOnDespawnedOrNull(TargetIndex.A);
        toil.FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch);
        toil.tickAction = delegate
        {
            warmupMote ??= MoteMaker.MakeAttachedOverlay(
                    Corpse,
                    Defof_MEXY.MEXY_Mote_ResurrectWarmupOracle,
                    Vector3.zero
                );
            warmupMote1 ??= MoteMaker.MakeAttachedOverlay(
                    Corpse,
                    Defof_MEXY.Mote_MEXY_ResurrectSilhouetteOracle,
                    Vector3.zero
                );
            warmupMote?.Maintain();
            warmupMote1?.Maintain();
        };
        yield return toil;
        yield return Toils_General.Do(Resurrect);
    }

    private void Resurrect()
    {
        warmupMote?.Destroy();
        warmupMote = null;
        warmupMote1?.Destroy();
        warmupMote1 = null;
        // 执行复活（与 JobDriver 原逻辑一致，移动到 Helper）
        if (ResurrectionHelper.TryDoResurrection(Corpse))
        {
            // 成功后才消耗道具
            Item.SplitOff(1).Destroy();
        }
    }
}
