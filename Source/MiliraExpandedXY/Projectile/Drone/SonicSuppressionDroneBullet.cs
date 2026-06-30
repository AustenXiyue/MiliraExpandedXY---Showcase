using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class SonicSuppressionDroneBullet : ScalableDroneBullet
{
    private const float DirectSeverity = 0.25f;
    private const float TrailSeverity = 0.10f;
    private const float TrailRadiusCells = 1.5f;
    private const float TrailPsyEffectMultiplier = 1f / 3f;

    private static readonly HashSet<Pawn> AffectedPawns = new();
    private static readonly HashSet<IntVec3> ScannedCells = new();
    private static HediffDef sonicSuppressionDef;
    private float suppressionSeverityMultiplier = 1f;

    private static HediffDef SonicSuppressionDef =>
        sonicSuppressionDef ??= DefDatabase<HediffDef>.GetNamedSilentFail("MEXY_SonicSuppression");

    public void SetSuppressionSeverityMultiplier(float multiplier)
    {
        suppressionSeverityMultiplier = Mathf.Max(0f, multiplier);
    }

    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        if (landed)
        {
            return;
        }

        if (blockedByShield)
        {
            base.Impact(hitThing, blockedByShield);
            return;
        }

        AffectedPawns.Clear();
        Map impactMap = Map;
        Faction referenceFaction = launcher?.Faction
            ?? (launcher as ThingWithComps)?.TryGetComp<Comp_DemoDroneRuntime>()?.OwnerThing?.Faction;
        if (hitThing is Pawn directPawn && IsEligibleEnemyPawn(directPawn, impactMap, referenceFaction))
        {
            ApplySuppression(directPawn, DirectSeverity, 1f);
            AffectedPawns.Add(directPawn);
        }

        ApplyTrailSuppression(impactMap, referenceFaction);
        AffectedPawns.Clear();

        Action<Thing, bool> callback = impactCallback;
        impactCallback = null;
        landed = true;
        Destroy(DestroyMode.Vanish);
        callback?.Invoke(hitThing, blockedByShield);
    }

    private void ApplyTrailSuppression(Map impactMap, Faction referenceFaction)
    {
        if (impactMap == null || referenceFaction == null)
        {
            return;
        }

        Vector3 start = origin.Yto0();
        Vector3 end = destination.Yto0();
        float maxDistanceSquared = TrailRadiusCells * TrailRadiusCells;
        ScannedCells.Clear();
        foreach (IntVec3 pathCell in GenSight.PointsOnLineOfSight(origin.ToIntVec3(), destination.ToIntVec3()))
        {
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(pathCell, TrailRadiusCells, true))
            {
                if (!ScannedCells.Add(cell) || !cell.InBounds(impactMap))
                {
                    continue;
                }

                List<Thing> things = cell.GetThingList(impactMap);
                for (int i = 0; i < things.Count; i++)
                {
                    if (things[i] is not Pawn pawn
                        || AffectedPawns.Contains(pawn)
                        || !IsEligibleEnemyPawn(pawn, impactMap, referenceFaction)
                        || DistanceToSegmentSquared(pawn.DrawPos.Yto0(), start, end) > maxDistanceSquared)
                    {
                        continue;
                    }

                    ApplySuppression(pawn, TrailSeverity, TrailPsyEffectMultiplier);
                    AffectedPawns.Add(pawn);
                }
            }
        }

        ScannedCells.Clear();
    }

    private static bool IsEligibleEnemyPawn(Pawn pawn, Map impactMap, Faction referenceFaction)
    {
        return pawn != null
            && !pawn.Dead
            && pawn.Spawned
            && pawn.Map == impactMap
            && referenceFaction != null
            && pawn.HostileTo(referenceFaction);
    }

    private void ApplySuppression(Pawn pawn, float severityOffset, float psyEffectMultiplier)
    {
        HediffDef hediffDef = SonicSuppressionDef;
        if (pawn?.health?.hediffSet == null || hediffDef == null)
        {
            return;
        }

        Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(hediffDef);
        float maxSeverity = hediffDef.maxSeverity > 0f ? hediffDef.maxSeverity : 1f;
        if (hediff == null)
        {
            hediff = HediffMaker.MakeHediff(hediffDef, pawn);
            hediff.Severity = 0f;
            pawn.health.AddHediff(hediff);
        }

        hediff.Severity = Mathf.Min(
            maxSeverity,
            hediff.Severity + Mathf.Max(0f, severityOffset * suppressionSeverityMultiplier)
        );

        Pawn_PsychicEntropyTracker entropy = pawn.psychicEntropy;
        if (entropy == null || pawn.GetPsylinkLevel() <= 0)
        {
            return;
        }

        float entropyGain = entropy.MaxEntropy * Rand.Range(0.10f, 0.20f) * psyEffectMultiplier;
        if (entropy.limitEntropyAmount)
        {
            PsychicTunerUtil.SetEntropyDirectly(entropy, Mathf.Min(entropy.MaxEntropy, entropy.EntropyValue + entropyGain));
        }
        else
        {
            PsychicTunerUtil.OffsetEntropyDirectly(entropy, entropyGain);
        }

        entropy.OffsetPsyfocusDirectly(-Rand.Range(0.05f, 0.10f) * psyEffectMultiplier);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref suppressionSeverityMultiplier, "suppressionSeverityMultiplier", 1f);
    }

    private static float DistanceToSegmentSquared(Vector3 point, Vector3 start, Vector3 end)
    {
        Vector3 segment = end - start;
        float segmentLengthSquared = segment.sqrMagnitude;
        if (segmentLengthSquared <= 0.0001f)
        {
            return (point - start).sqrMagnitude;
        }

        float t = Mathf.Clamp01(Vector3.Dot(point - start, segment) / segmentLengthSquared);
        Vector3 closest = start + segment * t;
        return (point - closest).sqrMagnitude;
    }
}
