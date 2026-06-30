using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using MiliraExpandedXY.Apparels;
using MiliraExpandedXY.Effects;
using MiliraExpandedXY.Hediffs;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities;

public class ScytheChain_LuxPlume_PawnFlyer : MEXYSkill_PawnFlyer
{
    public const float focusCostPerTarget = 0.05f;
    internal override IntVec3 dropOfPos => startVec.ToIntVec3();

    private const int PierceIntervalTicks = 4;
    private const int DamageDelayAfterLastPierceTicks = 30;
    private const int SpaceSlashIntensityRampLeadTicks = 4;
    private const int SpaceSlashIntensityRampTicks = 4;
    private const int SpaceSlashExtraFadeOutTicks = 30;
    private const float MinPierceLength = 9f;
    private const float MaxPierceLength = 15f;

    private readonly List<PierceTargetRecord> pierceTargets = new();
    private int damageTick;
    private bool damageApplied;
    private bool mainSoundPlayed;
    private ThingDef goldPierceDef;
    private ThingDef redPierceDef;
    private ThingDef goldHitDef;
    private ThingDef redHitDef;

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);

        pierceTargets.Clear();
        damageApplied = false;
        mainSoundPlayed = false;

        var scythePawns = RadialSearchUtilities.FindAllPawnsInRadius(
            target.Cell,
            map,
            20f,
            p => !p.Dead && !p.Downed && p.Faction != FlyingPawn.Faction
        );

        PsyonicTuner_Main_ThingComp cachedTunerComp = null;
        cachedTunerComp = PawnCompCacheUtil.GetEquipmentCacheComp(
            FlyingPawn,
            ref cachedTunerComp
        );

        float currentCharge = cachedTunerComp?.Charge ?? 0;
        float currentPsyfocus = FlyingPawn.psychicEntropy.CurrentPsyfocus;
        int maxTarget = (int)(
            (currentCharge / focusCostPerTarget / 100) + (currentPsyfocus / focusCostPerTarget)
        );

        if (scythePawns.Count > maxTarget)
        {
            scythePawns = scythePawns.Take(maxTarget).ToList();
        }

        goldPierceDef = DefDatabase<ThingDef>.GetNamedSilentFail(
            "MEXY_Mote_ScythePierceLine_Gold"
        );
        redPierceDef = DefDatabase<ThingDef>.GetNamedSilentFail(
            "MEXY_Mote_ScythePierceLine_Red"
        );
        goldHitDef = DefDatabase<ThingDef>.GetNamedSilentFail("MEXY_Mote_AutoPierceHit_Gold");
        redHitDef = DefDatabase<ThingDef>.GetNamedSilentFail("MEXY_Mote_AutoPierceHit_Red");
        int currentTick = PierceIntervalTicks;
        int lastPierceTick = 0;

        for (int i = 0; i < scythePawns.Count; i++)
        {
            Pawn targetPawn = scythePawns[i];
            var scytheHediff = targetPawn.health.hediffSet.GetFirstHediffOfDef(
                Defof_MEXY.MEXY_ScytheMark
            );

            float severity;
            if (scytheHediff == null)
            {
                var newHediff = HediffMaker.MakeHediff(Defof_MEXY.MEXY_ScytheMark, targetPawn);
                newHediff.Severity = 1f;
                targetPawn.health.AddHediff(newHediff);
                severity = 1f;
            }
            else
            {
                scytheHediff.Severity = Mathf.Clamp(scytheHediff.Severity + 1f, 1f, 10f);
                severity = scytheHediff.Severity;
            }

            int markCount = Mathf.Clamp(Mathf.CeilToInt(severity), 1, 10);
            Hediff deathOmenHediff = targetPawn.health.hediffSet.GetFirstHediffOfDef(
                Defof_MEXY.MEXY_DeathOmen
            );
            float existingDeathOmenSeverity = deathOmenHediff?.Severity ?? 0f;
            int instantDeathMarkCount =
                markCount + Mathf.FloorToInt(existingDeathOmenSeverity / 10f);
            if (deathOmenHediff == null)
            {
                deathOmenHediff = HediffMaker.MakeHediff(Defof_MEXY.MEXY_DeathOmen, targetPawn);
                deathOmenHediff.Severity = 0f;
                targetPawn.health.AddHediff(deathOmenHediff);
            }

            deathOmenHediff.Severity = Mathf.Min(
                deathOmenHediff.Severity + markCount * 2f,
                Defof_MEXY.MEXY_DeathOmen.maxSeverity
            );
            if (deathOmenHediff is DeathOmen_Hediff deathOmen)
            {
                deathOmen.CheckDeathThreshold();
            }
            if (targetPawn.Dead || targetPawn.Destroyed)
            {
                continue;
            }

            var preventMoveHediff = targetPawn.health.hediffSet.GetFirstHediffOfDef(
                Defof_MEXY.MEXY_ScytheChain_PreventMove
            );
            if (preventMoveHediff != null)
            {
                targetPawn.health.RemoveHediff(preventMoveHediff);
            }
            targetPawn.health.AddHediff(Defof_MEXY.MEXY_ScytheChain_PreventMove);

            float pierceLength = Rand.Range(MinPierceLength, MaxPierceLength);
            Vector3 center = targetPawn.DrawPos.Yto0();
            Vector3 direction = Quaternion.Euler(0f, Rand.Range(0f, 360f), 0f) * Vector3.forward;
            Vector3 halfLine = direction * (pierceLength * 0.5f);

            pierceTargets.Add(
                new PierceTargetRecord
                {
                    TargetPawn = targetPawn,
                    MarkCount = markCount,
                    InstantDeathMarkCount = instantDeathMarkCount,
                    PierceTick = currentTick,
                    Start = center - halfLine,
                    End = center + halfLine,
                }
            );

            lastPierceTick = currentTick;
            currentTick += PierceIntervalTicks;
        }

        damageTick = pierceTargets.Count > 0
            ? lastPierceTick + DamageDelayAfterLastPierceTicks
            : 0;
        ticksFlightTime = Mathf.Max(damageTick, 1);
        destCell = startVec.ToIntVec3();
    }

    internal override void RecomputePosition()
    {
        if (positionLastComputedTick == ticksFlying)
        {
            return;
        }

        positionLastComputedTick = ticksFlying;
        groundPos = startVec;
        effectivePos = startVec + def.Altitude * new Vector3(0f, 1f, 0f);
    }

    protected override void Tick()
    {
        for (int i = 0; i < pierceTargets.Count; i++)
        {
            PierceTargetRecord record = pierceTargets[i];
            if (record.Spawned || ticksFlying < record.PierceTick)
            {
                continue;
            }

            Vector3 center = (record.Start + record.End) * 0.5f;
            center.y = 0f;
            if (Map != null && center.InBounds(Map))
            {
                if (goldPierceDef != null)
                {
                    record.GoldMote = ThingMaker.MakeThing(
                        goldPierceDef
                    ) as PierceEffectLine_Mote;
                    if (record.GoldMote != null)
                    {
                        record.GoldMote.Initialize(record.Start, record.End, manualFadeOut: true);
                        GenSpawn.Spawn(record.GoldMote, center.ToIntVec3(), Map);
                    }
                }

                if (redPierceDef != null)
                {
                    record.RedMote = ThingMaker.MakeThing(redPierceDef) as PierceEffectLine_Mote;
                    if (record.RedMote != null)
                    {
                        record.RedMote.Initialize(record.Start, record.End, manualFadeOut: true);
                        GenSpawn.Spawn(record.RedMote, center.ToIntVec3(), Map);
                    }
                }

                PierceEffectLine_Mote spaceSlashMote = record.GoldMote ?? record.RedMote;
                if (spaceSlashMote != null)
                {
                    spaceSlashMote.RandomizeSpaceSlashCut();
                    spaceSlashMote.ConfigureSpaceSlashCutIntensityRamp(
                        Mathf.Max(
                            0,
                            damageTick - SpaceSlashIntensityRampLeadTicks - record.PierceTick
                        ),
                        SpaceSlashIntensityRampTicks
                    );
                    spaceSlashMote.ConfigureSpaceSlashCutFadeOutDelay(
                        SpaceSlashExtraFadeOutTicks
                    );
                    spaceSlashMote.DrawSpaceSlashCut = true;
                }

                SoundDef slashSound = Rand.RangeInclusive(0, 2) switch
                {
                    0 => Defof_MEXY.MEXY_ShortSlashIII,
                    1 => Defof_MEXY.MEXY_ShortSlashIV,
                    _ => Defof_MEXY.MEXY_ShortSlashV,
                };
                slashSound.PlayOneShot(new TargetInfo(center.ToIntVec3(), Map));
            }

            record.Spawned = true;
            pierceTargets[i] = record;
        }

        if (
            !mainSoundPlayed
            && !damageApplied
            && pierceTargets.Count > 0
            && ticksFlying >= damageTick - 20
        )
        {
            Defof_MEXY.MEXY_ScytheSlash.PlayOneShot(new TargetInfo(target.Cell, Map));
            mainSoundPlayed = true;
        }

        if (!damageApplied && ticksFlying >= damageTick)
        {
            for (int i = 0; i < pierceTargets.Count; i++)
            {
                PierceTargetRecord record = pierceTargets[i];
                Pawn targetPawn = record.TargetPawn;

                if (
                    targetPawn != null
                    && !targetPawn.Destroyed
                    && !targetPawn.Dead
                    && targetPawn.Map == Map
                )
                {
                    Vector3 hitPos = targetPawn.DrawPos;
                    if (hitPos.InBounds(Map))
                    {
                        if (goldHitDef != null)
                        {
                            Mote goldHit = ThingMaker.MakeThing(goldHitDef) as Mote;
                            if (goldHit != null)
                            {
                                hitPos.y = goldHitDef.Altitude;
                                goldHit.exactPosition = hitPos;
                                goldHit.exactRotation = Rand.Range(0f, 360f);
                                GenSpawn.Spawn(goldHit, hitPos.ToIntVec3(), Map);
                            }
                        }

                        if (redHitDef != null)
                        {
                            Mote redHit = ThingMaker.MakeThing(redHitDef) as Mote;
                            if (redHit != null)
                            {
                                hitPos.y = redHitDef.Altitude;
                                redHit.exactPosition = hitPos;
                                redHit.exactRotation = Rand.Range(0f, 360f);
                                GenSpawn.Spawn(redHit, hitPos.ToIntVec3(), Map);
                            }
                        }
                    }

                    if (Rand.Chance(Mathf.Clamp01(record.InstantDeathMarkCount * 0.05f)))
                    {
                        Hediff deathOmenHediff = targetPawn.health.hediffSet.GetFirstHediffOfDef(
                            Defof_MEXY.MEXY_DeathOmen
                        );
                        if (deathOmenHediff == null)
                        {
                            deathOmenHediff = HediffMaker.MakeHediff(
                                Defof_MEXY.MEXY_DeathOmen,
                                targetPawn
                            );
                            deathOmenHediff.Severity = 0f;
                            targetPawn.health.AddHediff(deathOmenHediff);
                        }

                        deathOmenHediff.Severity = Defof_MEXY.MEXY_DeathOmen.maxSeverity;
                        if (deathOmenHediff is DeathOmen_Hediff deathOmen)
                        {
                            deathOmen.CheckDeathThreshold();
                        }
                    }

                    if (!targetPawn.Dead && !targetPawn.Destroyed)
                    {
                        DamageRouter.ApplyDamage(
                            targetPawn,
                            Defof_MEXY.MEXY_Heliolysis,
                            damageAmount * (record.MarkCount + 1) * 2,
                            armorPenetration: armorPenetration,
                            armorPenetrationCE: armorPenetrationCE,
                            instigator: FlyingPawn,
                            weaponDef: FlyingPawn.equipment.Primary?.def
                        );
                    }
                }

                if (targetPawn != null && !targetPawn.Destroyed)
                {
                    var scytheHediff = targetPawn.health.hediffSet.GetFirstHediffOfDef(
                        Defof_MEXY.MEXY_ScytheMark
                    );
                    if (scytheHediff != null)
                    {
                        targetPawn.health.RemoveHediff(scytheHediff);
                    }
                }

                record.GoldMote?.BeginFadeOut();
                record.RedMote?.BeginFadeOut();
            }

            damageApplied = true;
        }

        base.Tick();
    }

    private class PierceTargetRecord
    {
        internal Pawn TargetPawn;
        internal int MarkCount;
        internal int InstantDeathMarkCount;
        internal int PierceTick;
        internal Vector3 Start;
        internal Vector3 End;
        internal PierceEffectLine_Mote GoldMote;
        internal PierceEffectLine_Mote RedMote;
        internal bool Spawned;
    }
}
