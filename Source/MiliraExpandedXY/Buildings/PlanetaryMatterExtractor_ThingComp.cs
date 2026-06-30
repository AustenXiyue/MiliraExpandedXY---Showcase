using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Buildings;

public class PlanetaryMatterExtractor_ThingComp : ThingComp
{
    private const float TicksPerDay = GenDate.TicksPerDay;
    private const int OperatorGraceTicks = 2;
    private const float MultiplierToPercentThreshold = 10f;

    private float outputProgress;
    private Pawn currentOperator;
    private int lastOperatedTick = -999999;

    private static StatDef cachedDeepDrillingSpeedStat;
    private static ThingDef cachedOutputThingDef;

    private CompPowerTrader PowerComp => parent.GetComp<CompPowerTrader>();
    private CompFlickable FlickComp => parent.GetComp<CompFlickable>();
    public CompProperties_PlanetaryMatterExtractor Props => (CompProperties_PlanetaryMatterExtractor)props;

    public override void CompTick()
    {
        base.CompTick();
        if (!CanProduceNow())
        {
            return;
        }

        float speedPercent = CurrentSpeedPercent();
        float outputPerDay = Props.baseOutputPerDay * speedPercent / 100f;
        outputProgress += outputPerDay / TicksPerDay;
        TrySpawnCompletedOutput();
    }

    public override string CompInspectStringExtra()
    {
        float speedPercent = CurrentSpeedPercent();
        float outputPerDay = Props.baseOutputPerDay * speedPercent / 100f;
        bool operated = IsActivelyOperated(out Pawn operatorPawn);

        List<string> lines = new List<string>
        {
            operated
                ? "MEXY_PlanetaryExtractor_ModeManual".Translate(operatorPawn?.LabelShortCap ?? "—")
                : "MEXY_PlanetaryExtractor_ModeAuto".Translate(),
            "MEXY_PlanetaryExtractor_SpeedPercent".Translate(speedPercent.ToString("F0")),
            "MEXY_PlanetaryExtractor_OutputPerDay".Translate(outputPerDay.ToString("F2")),
            "MEXY_PlanetaryExtractor_Progress".Translate((outputProgress * 100f).ToString("F0"))
        };

        return string.Join("\n", lines);
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref outputProgress, "outputProgress", 0f);
        Scribe_References.Look(ref currentOperator, "currentOperator");
        Scribe_Values.Look(ref lastOperatedTick, "lastOperatedTick", -999999);
    }

    public void Notify_OperatedBy(Pawn pawn)
    {
        if (pawn == null || pawn.Dead || pawn.Destroyed)
        {
            return;
        }

        currentOperator = pawn;
        lastOperatedTick = Find.TickManager.TicksGame;
    }

    public bool CanBeOperatedNowBy(Pawn pawn)
    {
        if (pawn == null || pawn.Dead || pawn.MapHeld != parent.MapHeld)
        {
            return false;
        }

        if (parent.IsForbidden(pawn))
        {
            return false;
        }

        return CanProduceNow();
    }

    private bool CanProduceNow()
    {
        if (FlickComp is { SwitchIsOn: false })
        {
            return false;
        }

        if (PowerComp != null && !PowerComp.PowerOn)
        {
            return false;
        }

        return parent.Spawned && parent.MapHeld != null;
    }

    private float CurrentSpeedPercent()
    {
        if (!IsActivelyOperated(out Pawn operatorPawn))
        {
            return 100f;
        }

        StatDef deepDrillingStat = DeepDrillingSpeedStat;
        float deepDrillingSpeedPercent = 100f;
        if (deepDrillingStat != null)
        {
            float raw = operatorPawn.GetStatValue(deepDrillingStat, applyPostProcess: true);
            deepDrillingSpeedPercent = raw <= MultiplierToPercentThreshold ? raw * 100f : raw;
        }

        float boosted = deepDrillingSpeedPercent * Props.manualBoostFactor;
        return Mathf.Clamp(boosted, Props.minManualSpeedPercent, Props.maxManualSpeedPercent);
    }

    private bool IsActivelyOperated(out Pawn operatorPawn)
    {
        operatorPawn = currentOperator;
        if (operatorPawn == null || operatorPawn.Destroyed || operatorPawn.Dead || !operatorPawn.Spawned)
        {
            return false;
        }

        if (operatorPawn.CurJob == null || operatorPawn.CurJob.targetA.Thing != parent)
        {
            return false;
        }

        int ticksSinceOperate = Find.TickManager.TicksGame - lastOperatedTick;
        return ticksSinceOperate >= 0 && ticksSinceOperate <= OperatorGraceTicks;
    }

    private void TrySpawnCompletedOutput()
    {
        ThingDef outputDef = OutputThingDef;
        if (outputDef == null)
        {
            return;
        }

        int completed = Mathf.FloorToInt(outputProgress);
        if (completed <= 0)
        {
            return;
        }

        outputProgress -= completed;
        Map map = parent.MapHeld;
        if (map == null)
        {
            return;
        }

        IntVec3 dropCell = parent.InteractionCell;
        for (int remaining = completed; remaining > 0;)
        {
            Thing stack = ThingMaker.MakeThing(outputDef);
            int count = Mathf.Min(remaining, outputDef.stackLimit);
            stack.stackCount = count;
            GenPlace.TryPlaceThing(stack, dropCell, map, ThingPlaceMode.Near);
            remaining -= count;
        }
    }

    private static StatDef DeepDrillingSpeedStat
    {
        get
        {
            cachedDeepDrillingSpeedStat ??= DefDatabase<StatDef>.GetNamedSilentFail("DeepDrillingSpeed");
            return cachedDeepDrillingSpeedStat;
        }
    }

    private ThingDef OutputThingDef
    {
        get
        {
            if (Props.outputThingDef != null)
            {
                return Props.outputThingDef;
            }

            cachedOutputThingDef ??= DefDatabase<ThingDef>.GetNamedSilentFail("MEXY_StandardMatterUnit");
            return cachedOutputThingDef;
        }
    }
}

public class CompProperties_PlanetaryMatterExtractor : CompProperties
{
    public float baseOutputPerDay = 5f;
    public float manualBoostFactor = 2f;
    public float minManualSpeedPercent = 110f;
    public float maxManualSpeedPercent = 500f;
    public ThingDef outputThingDef;

    public CompProperties_PlanetaryMatterExtractor()
    {
        compClass = typeof(PlanetaryMatterExtractor_ThingComp);
    }
}
