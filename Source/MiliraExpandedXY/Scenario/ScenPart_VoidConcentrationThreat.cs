using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class ScenPart_VoidConcentrationThreat : ScenPart
{
    private const int CheckIntervalTicks = 2500;
    private const float GrowthPerDay = 0.10f;
    private const float NaturalIncidentRelief = 0.20f;
    private const int NaturalIncidentPauseTicks = GenDate.TicksPerDay;
    private const float ThreatPointsMultiplier = 1.5f;
    private const float MechTrackingMinGrowthPerDay = 0.01f;
    private const float MechTrackingGrowthRangePerDay = 0.09f;
    private const float MechTrackingHalfPowerWatts = 10000f;
    private const string LogPrefix = "[MEXY VoidConcentrationThreat]";

    private float voidConcentration;
    private int pausedUntilTick = -1;
    private float mechTrackingProgress;
    private float mechPowerSignalToday;
    private int mechPowerSignalSamples;
    private int nextMechTrackingSettlementTick = -1;
    private Dictionary<IncidentDef, int> customLastFireTicks = new();
    private List<IncidentDef> tmpCustomCooldownKeys;
    private List<int> tmpCustomCooldownValues;
    private readonly List<IncidentDef> tmpIncidentDefs = new();
    private readonly List<IncidentDef> tmpTierIncidentDefs = new();
    private Alert_VoidConcentrationThreat alert;

    internal float VoidConcentration => Mathf.Clamp01(voidConcentration);

    internal bool GrowthPaused => Find.TickManager != null && Find.TickManager.TicksGame < pausedUntilTick;

    internal int PauseTicksRemaining => Mathf.Max(0, pausedUntilTick - Find.TickManager.TicksGame);

    internal float MechTrackingProgress => Mathf.Clamp01(mechTrackingProgress);

    internal float MechPowerSignalAverageToday => mechPowerSignalSamples > 0 ? mechPowerSignalToday / mechPowerSignalSamples : 0f;

    internal float MechTrackingGrowthPerDayNow => MechTrackingGrowthForPower(MechPowerSignalAverageToday);

    internal void DebugOffsetProgress(bool mechTracking, float offset)
    {
        if (mechTracking)
        {
            mechTrackingProgress = Mathf.Clamp01(mechTrackingProgress + offset);
        }
        else
        {
            voidConcentration = Mathf.Clamp01(voidConcentration + offset);
        }
    }

    internal int EstimatedTicksToFull
    {
        get
        {
            int pauseTicks = GrowthPaused ? PauseTicksRemaining : 0;
            if (voidConcentration >= 1f)
            {
                return pauseTicks;
            }

            return pauseTicks + Mathf.CeilToInt((1f - VoidConcentration) / GrowthPerDay * GenDate.TicksPerDay);
        }
    }

    internal int EstimatedTicksToMechRaid
    {
        get
        {
            if (mechTrackingProgress >= 1f)
            {
                return 0;
            }

            return Mathf.CeilToInt((1f - MechTrackingProgress) / MechTrackingGrowthPerDayNow * GenDate.TicksPerDay);
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref voidConcentration, "voidConcentration", 0f);
        Scribe_Values.Look(ref pausedUntilTick, "pausedUntilTick", -1);
        Scribe_Values.Look(ref mechTrackingProgress, "mechTrackingProgress", 0f);
        Scribe_Values.Look(ref mechPowerSignalToday, "mechPowerSignalToday", 0f);
        Scribe_Values.Look(ref mechPowerSignalSamples, "mechPowerSignalSamples", 0);
        Scribe_Values.Look(ref nextMechTrackingSettlementTick, "nextMechTrackingSettlementTick", -1);
        Scribe_Collections.Look(ref customLastFireTicks, "customLastFireTicks", LookMode.Def, LookMode.Value, ref tmpCustomCooldownKeys, ref tmpCustomCooldownValues);
        if (Scribe.mode == LoadSaveMode.PostLoadInit && customLastFireTicks == null)
        {
            customLastFireTicks = new Dictionary<IncidentDef, int>();
        }
    }

    public override string Summary(Scenario scen) => "MEXY_VoidConcentrationThreat_Summary".Translate();

    public override void Tick()
    {
        if (!ModsConfig.AnomalyActive || Find.TickManager.TicksGame % CheckIntervalTicks != 0)
        {
            return;
        }

        Map map = Find.AnyPlayerHomeMap;
        if (map == null)
        {
            return;
        }

        if (!GrowthPaused)
        {
            voidConcentration = Mathf.Min(1f, voidConcentration + GrowthPerDay * CheckIntervalTicks / GenDate.TicksPerDay);
            if (voidConcentration >= 1f && TryFireAnomalyThreat(map))
            {
                voidConcentration = 0f;
            }
        }

        SampleMechPowerSignal();
        SettleMechTrackingIfNeeded(map);
    }

    private void SampleMechPowerSignal()
    {
        mechPowerSignalToday += TotalPositivePowerOutputNow();
        mechPowerSignalSamples++;
    }

    private void SettleMechTrackingIfNeeded(Map targetMap)
    {
        int ticksGame = Find.TickManager.TicksGame;
        if (nextMechTrackingSettlementTick < 0)
        {
            nextMechTrackingSettlementTick = ticksGame + GenDate.TicksPerDay;
        }

        if (ticksGame < nextMechTrackingSettlementTick)
        {
            return;
        }

        mechTrackingProgress = Mathf.Min(1f, mechTrackingProgress + MechTrackingGrowthForPower(MechPowerSignalAverageToday));
        mechPowerSignalToday = 0f;
        mechPowerSignalSamples = 0;
        while (nextMechTrackingSettlementTick <= ticksGame)
        {
            nextMechTrackingSettlementTick += GenDate.TicksPerDay;
        }

        if (mechTrackingProgress >= 1f && TryFireMechanoidTrackingRaid(targetMap))
        {
            mechTrackingProgress = 0f;
        }
    }

    public override IEnumerable<Alert> GetAlerts()
    {
        if (!ModsConfig.AnomalyActive)
        {
            yield break;
        }

        yield return alert ??= new Alert_VoidConcentrationThreat(this);
    }

    public void Notify_NaturalAnomalyIncidentFired()
    {
        int ticksGame = Find.TickManager.TicksGame;
        voidConcentration = Mathf.Max(0f, voidConcentration - NaturalIncidentRelief);
        pausedUntilTick = Mathf.Max(pausedUntilTick, ticksGame + NaturalIncidentPauseTicks);
    }

    public static void NotifyNaturalAnomalyIncidentFiredForScenario()
    {
        if (!ModsConfig.AnomalyActive || Current.Game == null || Find.Scenario == null)
        {
            return;
        }

        foreach (ScenPart part in Find.Scenario.AllParts)
        {
            if (part is ScenPart_VoidConcentrationThreat voidThreat)
            {
                voidThreat.Notify_NaturalAnomalyIncidentFired();
                return;
            }
        }
    }

    private bool TryFireAnomalyThreat(Map map)
    {
        float currentThreatPoints = StorytellerUtility.DefaultThreatPointsNow(map);
        float multipliedThreatPoints = currentThreatPoints * ThreatPointsMultiplier;
        return TryFireAnomalyThreat(map, IncidentCategoryDefOf.ThreatBig, currentThreatPoints, multipliedThreatPoints)
            || TryFireAnomalyThreat(map, IncidentCategoryDefOf.ThreatSmall, currentThreatPoints, multipliedThreatPoints);
    }

    private bool TryFireMechanoidTrackingRaid(Map map)
    {
        float currentThreatPoints = StorytellerUtility.DefaultThreatPointsNow(map);
        float multipliedThreatPoints = currentThreatPoints * ThreatPointsMultiplier;
        Faction mechFaction = Faction.OfMechanoids;
        if (mechFaction == null)
        {
            Log.Message($"{LogPrefix} Mechanoid tracking raid trigger: type=MechanoidTracking, incident=RaidEnemy, currentPoints={currentThreatPoints:F1}, multiplier={ThreatPointsMultiplier:F2}, multipliedPoints={multipliedThreatPoints:F1}, finalPoints=0.0, canFire=False, success=False, reason=Mechanoid faction missing.");
            return false;
        }

        IncidentDef raidDef = IncidentDefOf.RaidEnemy;
        float minPoints = Mathf.Max(
            raidDef.minThreatPoints,
            mechFaction.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat));
        float finalPoints = Mathf.Max(minPoints, multipliedThreatPoints);
        IncidentParms parms = new()
        {
            target = map,
            faction = mechFaction,
            points = finalPoints,
            forced = false,
            pawnGroupKind = PawnGroupKindDefOf.Combat,
            raidStrategy = RaidStrategyDefOf.ImmediateAttack,
            raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn
        };

        bool canFire = raidDef.Worker.CanFireNow(parms);
        bool success = canFire && raidDef.Worker.TryExecute(parms);
        Log.Message($"{LogPrefix} Mechanoid tracking raid trigger: type=MechanoidTracking, incident={raidDef.defName}, faction={mechFaction.def.defName}, currentPoints={currentThreatPoints:F1}, multiplier={ThreatPointsMultiplier:F2}, multipliedPoints={multipliedThreatPoints:F1}, finalPoints={finalPoints:F1}, minPoints={FormatThreatPoints(minPoints)}, canFire={canFire}, success={success}.");
        if (success)
        {
            Find.LetterStack.ReceiveLetter(
                "MEXY_VoidConcentrationThreat_MechLetterTitle".Translate(),
                "MEXY_VoidConcentrationThreat_MechLetterText".Translate(),
                LetterDefOf.ThreatBig,
                new TargetInfo(map.Center, map));
        }

        return success;
    }

    private static string FormatThreatPoints(float points)
    {
        return float.IsNegativeInfinity(points) || points <= -1e30f ? "unset" : points.ToString("F1");
    }

    private static float MechTrackingGrowthForPower(float powerW)
    {
        return MechTrackingMinGrowthPerDay + MechTrackingGrowthRangePerDay * Mathf.Max(0f, powerW) / (Mathf.Max(0f, powerW) + MechTrackingHalfPowerWatts);
    }

    private static float TotalPositivePowerOutputNow()
    {
        float total = 0f;
        List<Map> maps = Find.Maps;
        for (int i = 0; i < maps.Count; i++)
        {
            Map map = maps[i];
            if (!map.IsPlayerHome)
            {
                continue;
            }

            List<PowerNet> powerNets = map.powerNetManager.AllNetsListForReading;
            for (int j = 0; j < powerNets.Count; j++)
            {
                List<CompPowerTrader> powerComps = powerNets[j].powerComps;
                for (int k = 0; k < powerComps.Count; k++)
                {
                    CompPowerTrader powerComp = powerComps[k];
                    if (powerComp.PowerOutput > 0f)
                    {
                        total += powerComp.PowerOutput;
                    }
                }
            }
        }

        return total;
    }

    private bool TryFireAnomalyThreat(Map map, IncidentCategoryDef category, float currentThreatPoints, float multipliedThreatPoints)
    {
        tmpIncidentDefs.Clear();
        tmpTierIncidentDefs.Clear();

        float basePoints = multipliedThreatPoints;
        IncidentParms parms = new()
        {
            target = map,
            forced = false
        };

        int bestTier = -1;
        List<IncidentDef> allDefs = DefDatabase<IncidentDef>.AllDefsListForReading;
        for (int i = 0; i < allDefs.Count; i++)
        {
            IncidentDef incident = allDefs[i];
            if (!incident.IsAnomalyIncident || incident.category != category || incident.Worker.BaseChanceThisGame <= 0f || CustomFiredTooRecently(incident))
            {
                continue;
            }

            parms.points = Mathf.Max(basePoints, incident.minThreatPoints);
            if (!incident.Worker.CanFireNow(parms))
            {
                continue;
            }

            tmpIncidentDefs.Add(incident);
            if (incident.minAnomalyThreatLevel > bestTier)
            {
                bestTier = incident.minAnomalyThreatLevel;
            }
        }

        if (tmpIncidentDefs.Count == 0)
        {
            Log.Message($"{LogPrefix} Void anomaly threat trigger: type=VoidAnomaly, category={category.defName}, incident=none, currentPoints={currentThreatPoints:F1}, multiplier={ThreatPointsMultiplier:F2}, multipliedPoints={multipliedThreatPoints:F1}, finalPoints=0.0, candidateCount=0, canFire=False, success=False, reason=No valid incident passed filters or CanFireNow.");
            return false;
        }

        for (int i = 0; i < tmpIncidentDefs.Count; i++)
        {
            if (tmpIncidentDefs[i].minAnomalyThreatLevel == bestTier)
            {
                tmpTierIncidentDefs.Add(tmpIncidentDefs[i]);
            }
        }

        if (!tmpTierIncidentDefs.TryRandomElementByWeight(incident => Mathf.Max(0f, incident.Worker.BaseChanceThisGame), out IncidentDef selected))
        {
            Log.Message($"{LogPrefix} Void anomaly threat trigger: type=VoidAnomaly, category={category.defName}, incident=none, currentPoints={currentThreatPoints:F1}, multiplier={ThreatPointsMultiplier:F2}, multipliedPoints={multipliedThreatPoints:F1}, finalPoints=0.0, bestTier={bestTier}, candidateCount={tmpIncidentDefs.Count}, tierCandidateCount={tmpTierIncidentDefs.Count}, canFire=True, success=False, reason=Weighted selection failed.");
            return false;
        }

        parms.points = Mathf.Max(basePoints, selected.minThreatPoints);
        bool success = selected.Worker.TryExecute(parms);
        Log.Message($"{LogPrefix} Void anomaly threat trigger: type=VoidAnomaly, category={category.defName}, incident={selected.defName}, currentPoints={currentThreatPoints:F1}, multiplier={ThreatPointsMultiplier:F2}, multipliedPoints={multipliedThreatPoints:F1}, finalPoints={parms.points:F1}, minPoints={FormatThreatPoints(selected.minThreatPoints)}, bestTier={bestTier}, candidateCount={tmpIncidentDefs.Count}, tierCandidateCount={tmpTierIncidentDefs.Count}, canFire=True, success={success}.");
        if (!success)
        {
            return false;
        }

        Find.LetterStack.ReceiveLetter(
            "MEXY_VoidConcentrationThreat_VoidLetterTitle".Translate(),
            "MEXY_VoidConcentrationThreat_VoidLetterText".Translate(selected.LabelCap),
            LetterDefOf.ThreatBig,
            new TargetInfo(map.Center, map));
        customLastFireTicks[selected] = Find.TickManager.TicksGame;
        return true;
    }

    private bool CustomFiredTooRecently(IncidentDef incident)
    {
        if (incident.minRefireDays <= 0f)
        {
            return false;
        }

        int ticksGame = Find.TickManager.TicksGame;
        if (customLastFireTicks.TryGetValue(incident, out int lastTick)
            && (float)(ticksGame - lastTick) / GenDate.TicksPerDay < incident.minRefireDays)
        {
            return true;
        }

        List<IncidentDef> refireCheckIncidents = incident.RefireCheckIncidents;
        if (refireCheckIncidents == null)
        {
            return false;
        }

        for (int i = 0; i < refireCheckIncidents.Count; i++)
        {
            if (customLastFireTicks.TryGetValue(refireCheckIncidents[i], out lastTick)
                && (float)(ticksGame - lastTick) / GenDate.TicksPerDay < incident.minRefireDays)
            {
                return true;
            }
        }

        return false;
    }

    private sealed class Alert_VoidConcentrationThreat : Alert_Scenario
    {
        private readonly ScenPart_VoidConcentrationThreat parent;

        public Alert_VoidConcentrationThreat(ScenPart_VoidConcentrationThreat parent)
        {
            this.parent = parent;
            defaultPriority = AlertPriority.Medium;
            requireAnomaly = true;
        }

        public override AlertReport GetReport()
        {
            return ModsConfig.AnomalyActive && Find.AnyPlayerHomeMap != null;
        }

        public override string GetLabel()
        {
            return "MEXY_VoidConcentrationThreat_AlertLabel".Translate(
                parent.VoidConcentration.ToStringPercent("F0"),
                parent.MechTrackingProgress.ToStringPercent("F0"));
        }

        public override TaggedString GetExplanation()
        {
            string status = parent.GrowthPaused
                ? "MEXY_VoidConcentrationThreat_StatusPaused".Translate(parent.PauseTicksRemaining.ToStringTicksToPeriod())
                : "MEXY_VoidConcentrationThreat_StatusGrowing".Translate();
            return "MEXY_VoidConcentrationThreat_AlertDesc".Translate(
                parent.VoidConcentration.ToStringPercent("F0"),
                status,
                parent.EstimatedTicksToFull.ToStringTicksToPeriod(),
                parent.MechTrackingProgress.ToStringPercent("F0"),
                parent.MechPowerSignalAverageToday.ToString("F0"),
                parent.MechTrackingGrowthPerDayNow.ToStringPercent("F1"),
                parent.EstimatedTicksToMechRaid.ToStringTicksToPeriod());
        }
    }
}
