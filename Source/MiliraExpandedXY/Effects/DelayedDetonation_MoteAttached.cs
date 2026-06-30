using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY.Effects;

public class DelayedDetonation_MoteAttached : MoteAttached
{
    internal float forceExistForTicks = 0;
    internal IntVec3 targetPosition;
    internal Map map = null;
    internal float radius = 0f;
    internal DamageDef damType = null;
    internal Thing instigator = null;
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
    internal float excludeRadius = 0f;
    internal bool doSoundEffects = true;
    internal ThingDef postExplosionSpawnThingDefWater = null;
    internal float screenShakeFactor = 1f;
    internal SimpleCurve flammabilityChanceCurve = null;
    internal List<IntVec3> overrideCells = null;

    protected override bool EndOfLife => forceExistForTicks <= 0 && base.EndOfLife;

    protected override void Tick()
    {
        if (forceExistForTicks > 0)
        {
            forceExistForTicks--;
        }
        base.Tick();
    }

    protected override void TimeInterval(float deltaTime)
    {
        if (EndOfLife && !base.Destroyed)
        {
            targetPosition = targetPosition == new IntVec3(0, 0, 0) ? Position : targetPosition;
            GenExplosion.DoExplosion(
                center: targetPosition,
                map: map,
                radius: radius,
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
                doVisualEffects: doVisualEffects,
                propagationSpeed: 1f,
                excludeRadius: excludeRadius,
                doSoundEffects: doSoundEffects,
                postExplosionSpawnThingDefWater: postExplosionSpawnThingDefWater,
                screenShakeFactor: 0, //TODO
                flammabilityChanceCurve: flammabilityChanceCurve ?? new SimpleCurve(),
                overrideCells: overrideCells ?? new List<IntVec3>(),
                postExplosionSpawnSingleThingDef: null, //TODO
                preExplosionSpawnSingleThingDef: null //TODO
            );
        }

        base.TimeInterval(deltaTime);
    }
}
