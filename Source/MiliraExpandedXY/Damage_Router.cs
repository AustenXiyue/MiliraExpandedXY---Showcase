using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public interface IDamageRelay
{
    void ApplyDamage(
        Thing target,
        DamageDef def,
        float amount,
        float armorPenetration = 0f,
        float armorPenetrationCE = 0f,
        Thing instigator = null,
        ThingDef weaponDef = null
    );
    void GenerateExplosion(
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
    );
}

public class VanillaDamageRelay : IDamageRelay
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
            new DamageInfo(def, amount, armorPenetration, -1f, instigator, null, weaponDef)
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
        GenExplosion.DoExplosion(
            center: center,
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
            screenShakeFactor: screenShakeFactor, //TODO
            flammabilityChanceCurve: flammabilityChanceCurve ?? new SimpleCurve(),
            overrideCells: overrideCells ?? new List<IntVec3>(),
            postExplosionSpawnSingleThingDef: null, //TODO
            preExplosionSpawnSingleThingDef: null //TODO
        );
    }
}

[StaticConstructorOnStartup]
public static class DamageRouter
{
    public static IDamageRelay Instance = new VanillaDamageRelay();

    public static void ApplyDamage(
        Thing target,
        DamageDef def,
        float amount,
        float armorPenetration = 0f,
        float armorPenetrationCE = 0f,
        Thing instigator = null,
        ThingDef weaponDef = null
    )
    {
        Instance.ApplyDamage(
            target,
            def,
            amount,
            armorPenetration,
            armorPenetrationCE,
            instigator,
            weaponDef
        );
    }

    public static void GenerateExplosion(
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
        Instance.GenerateExplosion(
            center,
            map,
            radius,
            damType,
            instigator,
            damAmount,
            armorPenetration,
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
            ignoredThings ?? new List<Thing>(),
            affectedAngle ?? null,
            doVisualEffects,
            propagationSpeed,
            excludeRadius,
            doSoundEffects,
            postExplosionSpawnThingDefWater,
            screenShakeFactor,
            flammabilityChanceCurve ?? new SimpleCurve(),
            overrideCells ?? new List<IntVec3>(),
            postExplosionSpawnSingleThingDef,
            preExplosionSpawnSingleThingDef
        );
    }
}
