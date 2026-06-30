using System;
using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY.Effects;

public class ExplosionGenerator_MoteAttached : MoteAttached
{
    internal float cameraShakeFactor = 1f;
    private bool effectEnacted = false;
    private float totalTicks = 0;
    internal float forceExistForTicks = 0;
    private bool explosionStarted = false;
    private bool explosionEnded = false;
    private float explosionTicksCount = 0;
    internal float explosionTicksRange = 0; //All explosion should be done in this range since the explosion started
    private List<(IntVec3, float delayTicks)> explosionCells = null;
    private readonly HashSet<Thing> directlyDamagedThings = new();
    internal IntVec3 targetPosition = default;
    internal Map map;
    internal float radius;
    internal DamageDef damType;
    internal Thing instigator;
    internal int damAmount = -1;
    internal float armorPenetration = -1f;
    internal SoundDef explosionSound = null;
    internal ThingDef weapon = null;
    internal ThingDef projectile = null;
    internal Thing intendedTarget = null;
    internal ThingDef postExplosionSpawnThingDef = null;
    internal float postExplosionSpawnChance = 0f;
    internal int postExplosionSpawnThingCount = 1;
    internal GasType? postExplosionGasType = null;
    internal bool applyDamageToExplosionCellsNeighbors = false;
    internal ThingDef preExplosionSpawnThingDef = null;
    internal float preExplosionSpawnChance = 0f;
    internal int preExplosionSpawnThingCount = 1;
    internal float chanceToStartFire = 0f;
    internal bool damageFalloff = false;
    internal float? direction = null;
    internal List<Thing> ignoredThings = null;
    internal FloatRange? affectedAngle = null;
    internal bool doVisualEffects = true;
    internal bool doCellVisualEffects = true;
    internal bool useDirectCellDamage = false;
    internal float excludeRadius = 0f;
    internal bool doSoundEffects = true;
    internal ThingDef postExplosionSpawnThingDefWater = null;
    internal float screenShakeFactor = 1f;
    internal SimpleCurve flammabilityChanceCurve = null;
    internal List<IntVec3> overrideCells = null;

    //protected override bool EndOfLife => forceExistForTicks > 0 ? false : base.EndOfLife;
    protected override bool EndOfLife
    {
        get
        {
            if (totalTicks > forceExistForTicks + explosionTicksRange + 10f)
            {
                return true;
            }
            if (forceExistForTicks > totalTicks)
            {
                return false;
            }
            if (!explosionStarted)
            {
                explosionStarted = true;

                PlayExplosionSound(explosionSound);
            }
            return explosionEnded && base.EndOfLife;
        }
    }

    protected override void Tick()
    {
        totalTicks++;
        base.Tick();
    }

    IntVec3 explosionLocationCache = default;

    protected override void TimeInterval(float deltaTime)
    {
        if (!explosionStarted || explosionEnded || Destroyed || damType == null || map == null)
        {
            base.TimeInterval(deltaTime);
            return;
        }
        //find the closest cell that doesn't have thin or thick roof
        if (explosionLocationCache == default)
        {
            explosionLocationCache =
                link1.Linked ? link1.Target.Cell
                : targetPosition == default ? Position
                : targetPosition;
            IntVec3 closestCell = RadialSearchUtilities.FindFirstUnroofed(
                explosionLocationCache,
                map
            );
            link1.UpdateTarget(new TargetInfo(closestCell, map), Vector3.zero);
        }
        targetPosition = explosionLocationCache;

        if (explosionCells == null)
        {
            List<(IntVec3, float distance)> cells = AffectedCells(targetPosition);
            explosionCells = new List<(IntVec3, float delayTicks)>();
            foreach ((IntVec3 cell, float distance) in cells)
            {
                float delayTicks = Mathf.InverseLerp(0, radius, distance) * explosionTicksRange;
                explosionCells.Add((cell, delayTicks));
            }
            explosionCells = explosionCells.OrderByDescending(x => x.delayTicks).ToList();
        }

        explosionTicksCount += deltaTime * 60;

        CameraShaker shaker = Find.CameraDriver.shaker;
        shaker.DoShake(cameraShakeFactor, (int)(explosionTicksRange / 2));

        for (int i = explosionCells.Count - 1; i >= 0; i--)
        {
            var (cell, delayTicks) = explosionCells[i];
            if (explosionTicksCount >= delayTicks)
            {
                if (useDirectCellDamage)
                {
                    ApplyDirectDamageToCell(cell);
                }
                else
                {
                    GenExplosion.DoExplosion(
                        center: cell,
                        map: map,
                        radius: 0.8f,
                        damType: damType,
                        instigator: instigator,
                        damAmount: damAmount,
                        armorPenetration: armorPenetration,
                        explosionSound: explosionSound,
                        weapon: weapon,
                        projectile: projectile,
                        intendedTarget: intendedTarget,
                        postExplosionSpawnThingDef: postExplosionSpawnThingDef,
                        postExplosionSpawnChance: postExplosionSpawnChance,
                        postExplosionSpawnThingCount: postExplosionSpawnThingCount,
                        postExplosionGasType: postExplosionGasType,
                        postExplosionGasRadiusOverride: null,
                        postExplosionGasAmount: 255,
                        applyDamageToExplosionCellsNeighbors: applyDamageToExplosionCellsNeighbors,
                        preExplosionSpawnThingDef: preExplosionSpawnThingDef,
                        preExplosionSpawnChance: preExplosionSpawnChance,
                        preExplosionSpawnThingCount: preExplosionSpawnThingCount,
                        chanceToStartFire: chanceToStartFire,
                        damageFalloff: damageFalloff,
                        direction: direction,
                        ignoredThings: ignoredThings,
                        affectedAngle: affectedAngle,
                        doVisualEffects: doCellVisualEffects,
                        propagationSpeed: 1f,
                        excludeRadius: excludeRadius,
                        doSoundEffects: false,
                        postExplosionSpawnThingDefWater: postExplosionSpawnThingDefWater,
                        screenShakeFactor: 0, //TODO
                        flammabilityChanceCurve: flammabilityChanceCurve ?? new SimpleCurve(),
                        overrideCells: new List<IntVec3>(),
                        postExplosionSpawnSingleThingDef : null, //TODO
                        preExplosionSpawnSingleThingDef : null //TODO
                    );
                }
                explosionCells.RemoveAt(i);
            }
        }

        if (explosionCells.Count == 0)
            explosionEnded = true;

        if (doVisualEffects && !effectEnacted)
        {
            ExplosionVisualEffect();
        }
        base.TimeInterval(deltaTime);
    }

    private List<(IntVec3, float distance)> AffectedCells(IntVec3 target)
    {
        List<(IntVec3, float distance)> cells = new List<(IntVec3, float distance)>();
        if (overrideCells != null && overrideCells.Count > 0)
        {
            foreach (IntVec3 cell in overrideCells)
            {
                if (cell.IsValid && cell.InBounds(map))
                {
                    float distance = (cell - target).LengthHorizontal;
                    cells.Add((cell, distance));
                }
            }
            return cells;
        }

        foreach (IntVec3 cell in GenRadial.RadialCellsAround(target, radius, true))
        {
            if (cell.IsValid && cell.InBounds(map))
            {
                float distance = (cell - target).LengthHorizontal;
                cells.Add((cell, distance));
            }
        }
        return cells;
    }

    private void ApplyDirectDamageToCell(IntVec3 cell)
    {
        foreach (Thing thing in cell.GetThingList(map).ToList())
        {
            if (
                thing.Destroyed
                || thing == instigator
                || (ignoredThings != null && ignoredThings.Contains(thing))
                || !directlyDamagedThings.Add(thing)
            )
            {
                continue;
            }

            DamageRouter.ApplyDamage(
                thing,
                damType,
                damAmount,
                armorPenetration,
                instigator: instigator,
                weaponDef: weapon
            );
        }
    }

    private void PlayExplosionSound(SoundDef explosionSound)
    {
        if (doSoundEffects)
        {
            if ((!Prefs.DevMode) ? (!explosionSound.NullOrUndefined()) : (explosionSound != null))
            {
                explosionSound.PlayOneShot(new TargetInfo(base.Position, base.Map));
            }
            else
            {
                damType.soundExplosion.PlayOneShot(new TargetInfo(base.Position, base.Map));
            }
        }
    }

    protected virtual void ExplosionVisualEffect()
    {
        effectEnacted = true;
        FleckMaker.WaterSplash(targetPosition.ToVector3Shifted(), map, radius * 6f, 20f);
        FleckMaker.Static(targetPosition, map, FleckDefOf.ExplosionFlash, radius * 6f);
        if (map == Find.CurrentMap)
        {
            float magnitude = (targetPosition.ToVector3Shifted() - Find.Camera.transform.position)
                .Yto0()
                .magnitude;
            Find.CameraDriver.shaker.DoShake(4f * radius * screenShakeFactor / magnitude);
        }
        for (int i = 0; i < 4; i++)
        {
            FleckMaker.ThrowSmoke(
                targetPosition.ToVector3Shifted() + Gen.RandomHorizontalVector(radius * 0.7f),
                map,
                radius * 0.6f
            );
        }
        if (damType.explosionCenterFleck != null)
        {
            FleckMaker.Static(targetPosition.ToVector3Shifted(), map, damType.explosionCenterFleck);
        }
        else if (damType.explosionCenterMote != null)
        {
            MoteMaker.MakeStaticMote(
                targetPosition.ToVector3Shifted(),
                map,
                damType.explosionCenterMote
            );
        }
        if (damType.explosionCenterEffecter != null)
        {
            damType.explosionCenterEffecter.Spawn(targetPosition, map, Vector3.zero);
        }
        if (
            damType.explosionInteriorMote == null
            && damType.explosionInteriorFleck == null
            && damType.explosionInteriorEffecter == null
        )
        {
            return;
        }
        int num = Mathf.RoundToInt(
            (float)Math.PI * radius * radius / 6f * damType.explosionInteriorCellCountMultiplier
        );
        for (int j = 0; j < num; j++)
        {
            Vector3 vector = Gen.RandomHorizontalVector(
                radius * damType.explosionInteriorCellDistanceMultiplier
            );
            if (damType.explosionInteriorEffecter != null)
            {
                Vector3 vect = targetPosition.ToVector3Shifted() + vector;
                damType.explosionInteriorEffecter.Spawn(targetPosition, vect.ToIntVec3(), map);
            }
            else if (damType.explosionInteriorFleck != null)
            {
                FleckMaker.ThrowExplosionInterior(
                    targetPosition.ToVector3Shifted() + vector,
                    map,
                    damType.explosionInteriorFleck
                );
            }
            else
            {
                MoteMaker.ThrowExplosionInteriorMote(
                    targetPosition.ToVector3Shifted() + vector,
                    map,
                    damType.explosionInteriorMote
                );
            }
        }
    }
}
