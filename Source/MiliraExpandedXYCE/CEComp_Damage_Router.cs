using System.Collections.Generic;
using CombatExtended;
using Verse;

namespace MiliraExpandedXY;

[StaticConstructorOnStartup]
public static class CEDamageRelayPatcher
{
    static CEDamageRelayPatcher()
    {
        DamageRouter.Instance = new CEDamageRelay();
    }
}

public class CEDamageRelay : IDamageRelay
{
    public void ApplyDamage(
        Thing target,
        DamageDef def,
        float amount,
        float armorPenetration = 0f,
        float armorPenetrationCE = 0f,
        Thing instigator = null,
        ThingDef weaponDef = null
    )
    {
        target.TakeDamage(
            new DamageInfo(def, amount, armorPenetrationCE, -1f, instigator, null, weaponDef)
        );
    }

    public void GenerateExplosion(
        IntVec3 center,
        Map map,
        float radius,
        DamageDef damType,
        Thing instigator,
        int damAmount = -1,
        float armorPenetration = -1f,
        float armorPenetrationCE = 0f,
        SoundDef explosionSound = null,
        ThingDef weapon = null,
        ThingDef projectile = null,
        Thing intendedTarget = null,
        ThingDef postExplosionSpawnThingDef = null,
        float postExplosionSpawnChance = 0f,
        int postExplosionSpawnThingCount = 1,
        GasType? postExplosionGasType = null,
        float? postExplosionGasRadiusOverride = null,
        int postExplosionGasAmount = 255,
        bool applyDamageToExplosionCellsNeighbors = false,
        ThingDef preExplosionSpawnThingDef = null,
        float preExplosionSpawnChance = 0f,
        int preExplosionSpawnThingCount = 1,
        float chanceToStartFire = 0f,
        bool damageFalloff = false,
        float? direction = null,
        List<Thing> ignoredThings = null,
        FloatRange? affectedAngle = null,
        bool doVisualEffects = true,
        float propagationSpeed = 1f,
        float excludeRadius = 0f,
        bool doSoundEffects = true,
        ThingDef postExplosionSpawnThingDefWater = null,
        float screenShakeFactor = 1f,
        SimpleCurve flammabilityChanceCurve = null,
        List<IntVec3> overrideCells = null,
        ThingDef postExplosionSpawnSingleThingDef = null,
        ThingDef preExplosionSpawnSingleThingDef = null
    )
    {
        GenExplosionCE.DoExplosion(
            center,
            map,
            radius,
            damType,
            instigator,
            damAmount,
            armorPenetrationCE,
            explosionSound,
            weapon,
            projectile,
            intendedTarget,
            postExplosionSpawnThingDef,
            postExplosionSpawnChance,
            postExplosionSpawnThingCount,
            postExplosionGasType,
            postExplosionGasRadiusOverride,
            postExplosionGasAmount,
            applyDamageToExplosionCellsNeighbors,
            preExplosionSpawnThingDef,
            preExplosionSpawnChance,
            preExplosionSpawnThingCount,
            chanceToStartFire,
            damageFalloff,
            direction,
            ignoredThings,
            affectedAngle,
            doVisualEffects,
            propagationSpeed,
            excludeRadius,
            doSoundEffects,
            postExplosionSpawnThingDefWater,
            screenShakeFactor,
            flammabilityChanceCurve,
            overrideCells,
            postExplosionSpawnSingleThingDef,
            preExplosionSpawnSingleThingDef
        );
    }
}
