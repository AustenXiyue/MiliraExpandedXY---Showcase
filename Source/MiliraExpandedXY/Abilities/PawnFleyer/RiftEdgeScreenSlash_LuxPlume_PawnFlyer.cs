using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using MiliraExpandedXY.Effects;
using MiliraExpandedXY.Weapons;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities;

public class RiftEdgeScreenSlash_LuxPlume_PawnFlyer : MEXYSkill_PawnFlyer
{
    private const int SlashIntervalTicks = 4;
    private const int DamageDelayAfterLastSlashTicks = 30;
    private const int SpaceSlashIntensityRampLeadTicks = 4;
    private const int SpaceSlashIntensityRampTicks = 4;
    private const int SpaceSlashExtraFadeOutTicks = 30;
    private const float TargetRadius = 20f;
    private const int MaxTargets = 5;
    private const float SlashLengthViewDiagonalScale = 1.5f;
    private const float MinSlashLength = 120f;

    private readonly List<RiftEdgeSlashTargetRecord> slashTargets = new();
    private int damageTick;
    private bool damageApplied;
    private bool mainSoundPlayed;
    private ThingDef bluePierceDef;

    internal override IntVec3 dropOfPos => startVec.ToIntVec3();

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);

        slashTargets.Clear();
        damageApplied = false;
        mainSoundPlayed = false;
        bluePierceDef = DefDatabase<ThingDef>.GetNamedSilentFail("MEXY_Mote_ScythePierceLine_Blue");

        var riftEdgePawns = RadialSearchUtilities
            .FindAllPawnsInRadius(
                target.Cell,
                map,
                TargetRadius,
                p => !p.Dead && !p.Downed && p.Faction != FlyingPawn.Faction
            )
            .OrderBy(p => p.Position.DistanceToSquared(target.Cell))
            .Take(MaxTargets)
            .ToList();

        int currentTick = SlashIntervalTicks;
        int lastSlashTick = 0;
        CellRect viewRect = Find.CameraDriver.CurrentViewRect;
        float viewDiagonal = Mathf.Sqrt(
            (viewRect.Width * viewRect.Width) + (viewRect.Height * viewRect.Height)
        );
        float slashLength = Mathf.Max(viewDiagonal * SlashLengthViewDiagonalScale, MinSlashLength);

        for (int i = 0; i < riftEdgePawns.Count; i++)
        {
            Pawn targetPawn = riftEdgePawns[i];
            var preventMoveHediff = targetPawn.health.hediffSet.GetFirstHediffOfDef(
                Defof_MEXY.MEXY_ScytheChain_PreventMove
            );
            if (preventMoveHediff != null)
            {
                targetPawn.health.RemoveHediff(preventMoveHediff);
            }
            targetPawn.health.AddHediff(Defof_MEXY.MEXY_ScytheChain_PreventMove);

            Vector3 center = targetPawn.DrawPos.Yto0();
            Vector3 direction = Quaternion.Euler(0f, Rand.Range(0f, 360f), 0f) * Vector3.forward;
            Vector3 halfLine = direction * (slashLength * 0.5f);
            slashTargets.Add(
                new RiftEdgeSlashTargetRecord
                {
                    TargetPawn = targetPawn,
                    SlashTick = currentTick,
                    Start = center - halfLine,
                    End = center + halfLine,
                }
            );

            lastSlashTick = currentTick;
            currentTick += SlashIntervalTicks;
        }

        for (int i = 0; i < slashTargets.Count; i++)
        {
            RiftEdgeSlashTargetRecord record = slashTargets[i];
            record.IntensityRampStartAgeTick = Mathf.Max(
                0,
                lastSlashTick
                    + DamageDelayAfterLastSlashTicks
                    - SpaceSlashIntensityRampLeadTicks
                    - record.SlashTick
            );
            slashTargets[i] = record;
        }

        damageTick = slashTargets.Count > 0 ? lastSlashTick + DamageDelayAfterLastSlashTicks : 0;
        ticksFlightTime = Mathf.Max(damageTick + SpaceSlashExtraFadeOutTicks, 1);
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
        for (int i = 0; i < slashTargets.Count; i++)
        {
            RiftEdgeSlashTargetRecord record = slashTargets[i];
            if (record.Spawned || ticksFlying < record.SlashTick)
            {
                continue;
            }

            Vector3 center = (record.Start + record.End) * 0.5f;
            center.y = 0f;
            if (Map != null && center.InBounds(Map))
            {
                if (bluePierceDef != null)
                {
                    record.BlueMote = ThingMaker.MakeThing(bluePierceDef) as PierceEffectLine_Mote;
                    if (record.BlueMote != null)
                    {
                        record.BlueMote.Initialize(record.Start, record.End, manualFadeOut: true);
                        record.BlueMote.ConfigurePierceLineWidthScale(0.4f);
                        GenSpawn.Spawn(record.BlueMote, center.ToIntVec3(), Map);
                    }
                }

                PierceEffectLine_Mote spaceSlashMote = record.BlueMote;
                if (spaceSlashMote != null)
                {
                    spaceSlashMote.RandomizeSpaceSlashCut();
                    spaceSlashMote.ConfigureSpaceSlashCutIntensityRamp(
                        0,
                        SpaceSlashIntensityRampTicks,
                        0f,
                        0.5f
                    );
                    spaceSlashMote.ConfigureSpaceSlashCutSecondIntensityRamp(
                        record.IntensityRampStartAgeTick,
                        SpaceSlashIntensityRampTicks,
                        0.5f,
                        1f
                    );
                    bool driveOffsetPixels =
                        triggeringAbility
                            ?.comps?.OfType<CompProperties_RiftEdgeLux_CompAbilityEffect>()
                            .FirstOrDefault()
                            ?.spaceSlashRampDrivesOffsetPixels ?? false;
                    spaceSlashMote.ConfigureSpaceSlashCutRampTarget(driveOffsetPixels);
                    spaceSlashMote.ConfigureSpaceSlashCutOffsetPixelScale(2f);
                    spaceSlashMote.ConfigureSpaceSlashCutFadeOutDelay(SpaceSlashExtraFadeOutTicks);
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
            slashTargets[i] = record;
        }

        if (
            !mainSoundPlayed
            && !damageApplied
            && slashTargets.Count > 0
            && ticksFlying >= damageTick - 10
        )
        {
            Defof_MEXY.MEXY_ScytheChainMain.PlayOneShot(new TargetInfo(target.Cell, Map));
            mainSoundPlayed = true;
        }

        if (!damageApplied && ticksFlying >= damageTick)
        {
            for (int i = 0; i < slashTargets.Count; i++)
            {
                RiftEdgeSlashTargetRecord record = slashTargets[i];
                Pawn targetPawn = record.TargetPawn;
                if (
                    targetPawn != null
                    && !targetPawn.Destroyed
                    && !targetPawn.Dead
                    && targetPawn.Map == Map
                )
                {
                    for (int j = 0; j < 4 && !targetPawn.Dead; j++)
                    {
                        RiftEdgeBladeDamageUtility.ApplyBladeDamage(
                            targetPawn,
                            FlyingPawn,
                            FlyingPawn,
                            FlyingPawn.equipment?.Primary,
                            tool: null,
                            damageAmount: damageAmount,
                            forceSever: true,
                            consumeCharge: false
                        );
                    }
                }

                record.BlueMote?.BeginFadeOut();
            }

            damageApplied = true;
        }

        base.Tick();
    }

    private class RiftEdgeSlashTargetRecord
    {
        internal Pawn TargetPawn;
        internal int SlashTick;
        internal int IntensityRampStartAgeTick;
        internal Vector3 Start;
        internal Vector3 End;
        internal PierceEffectLine_Mote BlueMote;
        internal bool Spawned;
    }
}
