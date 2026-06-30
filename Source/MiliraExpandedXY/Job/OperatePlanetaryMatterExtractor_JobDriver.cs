using System.Collections.Generic;
using MiliraExpandedXY.Buildings;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY;

public class OperatePlanetaryMatterExtractor_JobDriver : JobDriver
{
    private const int RecheckTicks = 150;

    private Building Extractor => job.GetTarget(TargetIndex.A).Thing as Building;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.GetTarget(TargetIndex.A), job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => Extractor == null);
        this.FailOn(() =>
        {
            PlanetaryMatterExtractor_ThingComp comp = Extractor?.GetComp<PlanetaryMatterExtractor_ThingComp>();
            return comp == null || !comp.CanBeOperatedNowBy(pawn);
        });

        yield return Toils_Goto.GotoCell(TargetIndex.B, PathEndMode.OnCell);

        Toil operate = Toils_General.Wait(RecheckTicks);
        operate.defaultCompleteMode = ToilCompleteMode.Delay;
        operate.handlingFacing = true;
        operate.tickAction = delegate
        {
            if (Extractor == null)
            {
                return;
            }

            pawn.rotationTracker.FaceCell(Extractor.Position);
            PlanetaryMatterExtractor_ThingComp comp = Extractor.GetComp<PlanetaryMatterExtractor_ThingComp>();
            comp?.Notify_OperatedBy(pawn);
        };
        operate.WithProgressBarToilDelay(TargetIndex.A, false, -0.5f);
        yield return operate;

        yield return Toils_Jump.Jump(operate);
    }
}
