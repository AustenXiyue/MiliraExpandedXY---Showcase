using System;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Linq;
using MiliraExpandedXY.Abilities;
using MiliraExpandedXY.Effects;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public static class MEXY_Utilities
{
    public static Vector3 CalculatePivotedOffset(
        Vector3 targetPosition,
        Vector3 localPivot,
        float angleDeg,
        Vector3 positionOffset = new(),
        bool planeFliped = false
    )
    {
        if (planeFliped)
        {
            localPivot = new Vector3(-localPivot.x, localPivot.y, localPivot.z);
        }
        Quaternion rotation = Quaternion.Euler(0, angleDeg, 0);
        Vector3 rotatedPivotOffset = rotation * localPivot;
        Vector3 pivotedPosition = targetPosition - rotatedPivotOffset + positionOffset;
        return pivotedPosition;
    }

    public static List<Pawn> GetMapPawns(
        Map map,
        Faction faction,
        bool includeSameFaction,
        bool includeAlly,
        bool includeHostile,
        bool includeNeutral
    )
    {
        if (map == null)
        {
            return new List<Pawn>();
        }
        if (faction == null)
        {
            return new List<Pawn>();
        }

        List<Pawn> tempList = new();

        foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
        {
            if (
                FactionalValidator(
                    faction,
                    includeSameFaction,
                    includeAlly,
                    includeHostile,
                    includeNeutral
                )(pawn)
            )
            {
                tempList.Add(pawn);
            }
        }

        return tempList;
    }
    public static Predicate<Thing> FactionalValidator(
        Faction targetFaction,
        bool includeSame,
        bool includeAlly,
        bool includeHostile,
        bool includeNeutral
    )
    {
        return thing =>
        {
            // 先做空引用保�?
            if (thing == null)
                return false;
            var thingFaction = thing.Faction;
            if (thingFaction == null || targetFaction == null)
            {
                // 没有派系时，视作“中立”或直接跳过
                return includeNeutral;
            }

            // 完全相同派系
            if (thingFaction == targetFaction)
                return includeSame;

            // 不同派系时再按关系判�?
            switch (thingFaction.RelationKindWith(targetFaction))
            {
                case FactionRelationKind.Ally:
                    return includeAlly;
                case FactionRelationKind.Hostile:
                    return includeHostile;
                case FactionRelationKind.Neutral:
                    return includeNeutral;
                default:
                    return false;
            }
        };
    }

    public static bool IsCloseEnough(
        Vector3 a,
        Vector3 b,
        float epsilon = 0.0001f,
        float distance = 0.01f
    )
    {
        return Vector3.SqrMagnitude(a - b) < epsilon * epsilon || Vector3.Distance(a, b) < distance;
    }

    public static ExplosionGenerator_MoteAttached DetonationExplosionAttachedMote(
        Vector3 originalLoc,
        Thing targetThing,
        Map map,
        float forceExistForTicks,
        float radius,
        DamageDef damType,
        Thing instigator,
        int damAmount,
        float armorPenetration,
        SoundDef explosionSound,
        ThingDef weapon,
        float chanceToStartFire,
        bool doSoundEffects,
        bool damageFalloff,
        List<Thing> ignoredThings,
        bool applyDamageToExplosionCellsNeighbors,
        float explosionTicksRange,
        bool attachToTarget = false,
        float cameraShakeFactor = 0f
    )
    {
        ExplosionGenerator_MoteAttached explosionMote =
            (ExplosionGenerator_MoteAttached)ForceMakeStaticMote(
                originalLoc,
                map,
                Defof_MEXY.MEXY_Mote_ExplosionGenerator,
                1f,
                makeOffscreen: true
            );
        if (attachToTarget && targetThing != null)
            explosionMote.Attach(targetThing);
        explosionMote.forceExistForTicks = forceExistForTicks;
        explosionMote.map = map;
        explosionMote.radius = radius;
        explosionMote.explosionTicksRange = explosionTicksRange;
        explosionMote.damType = damType;
        explosionMote.instigator = instigator;
        explosionMote.damAmount = damAmount;
        explosionMote.armorPenetration = armorPenetration;
        explosionMote.explosionSound = explosionSound;
        explosionMote.weapon = weapon;
        explosionMote.chanceToStartFire = chanceToStartFire;
        explosionMote.doSoundEffects = doSoundEffects;
        explosionMote.damageFalloff = damageFalloff;
        explosionMote.ignoredThings = ignoredThings;
        explosionMote.applyDamageToExplosionCellsNeighbors = applyDamageToExplosionCellsNeighbors;
        explosionMote.cameraShakeFactor = cameraShakeFactor;
        return explosionMote;
    }

    public static bool MatchesFactionRelations(
        Pawn pawn,
        Faction referenceFaction,
        bool includeSame = false,
        bool includeAlly = false,
        bool includeHostile = false,
        bool includeNeutral = false,
        bool includeNoneFaction = false
    )
    {
        if (pawn == null || referenceFaction == null)
            return false;

        if (pawn.Faction == null)
        {
            if (pawn.HostileTo(referenceFaction))
                return includeHostile;

            return includeNoneFaction;
        }

        if (pawn.HostileTo(referenceFaction))
            return includeHostile;

        if (pawn.Faction == referenceFaction)
            return includeSame;

        switch (pawn.Faction.RelationKindWith(referenceFaction))
        {
            case FactionRelationKind.Ally:
                return includeAlly;
            case FactionRelationKind.Neutral:
                return includeNeutral;
            default:
                return false;
        }
    }

    public static Predicate<Pawn> RelationFilter(
        Faction referenceFaction,
        bool includeSame = false,
        bool includeAlly = false,
        bool includeHostile = false,
        bool includeNeutral = false,
        bool includeNoneFaction = false
    )
    {
        return pawn =>
            MatchesFactionRelations(
                pawn,
                referenceFaction,
                includeSame,
                includeAlly,
                includeHostile,
                includeNeutral,
                includeNoneFaction
            );
    }

    public static Mote ForceMakeStaticMote(
        Vector3 loc,
        Map map,
        ThingDef moteDef,
        float scale = 1f,
        bool makeOffscreen = false,
        float exactRot = 0f
    )
    {
        if (!makeOffscreen)
        {
            if (!loc.ShouldSpawnMotesAt(map))
            {
                return null;
            }
        }
        else if (!loc.InBounds(map))
        {
            return null;
        }

        Mote obj = (Mote)ThingMaker.MakeThing(moteDef);
        obj.exactPosition = loc;
        obj.Scale = scale;
        obj.exactRotation = exactRot;
        GenSpawn.Spawn(obj, loc.ToIntVec3(), map);
        return obj;
    }

    public static List<T> ApplyLineSwingDamage<T>(
        Vector3 center,
        float angleDeg,
        float length,
        Map map,
        Thing instigator,
        HashSet<IntVec3> visitedCells,
        DamageDef damageDef,
        float damageAmount = 1f,
        float armorPenetration = 1f,
        float armorPenetrationCE = 0f,
        Predicate<T> validator = null,
        bool visualFleck = false,
        bool applyDamage = true
    )
        where T : Thing
    {
        List<T> hitThings = new List<T>();

        Vector3 dir = Quaternion.Euler(0f, angleDeg + 180f, 0f) * Vector3.forward;
        Vector3 end = center - dir * length;

        foreach (
            IntVec3 mainCell in GenSight.PointsOnLineOfSight(center.ToIntVec3(), end.ToIntVec3())
        )
        {
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(mainCell, 2f, true))
            {
                if (!cell.InBounds(map))
                    continue;
                if (!visitedCells.Add(cell))
                    continue;
                if (cell.DistanceTo(center.ToIntVec3()) > length)
                    continue;

                if (visualFleck)
                    FleckUtilities.SpawnFleck(
                        Defof_MEXY.MEXY_WingEffect_Thrown_Particle_Big,
                        cell.ToVector3Shifted(),
                        map
                    );

                foreach (Thing t in cell.GetThingList(map).ToList())
                {
                    if (t is T thing)
                    {
                        if (
                            applyDamage
                            && (thing is not Pawn p || (!p.Dead && !p.Downed))
                            && (validator == null || validator(thing))
                        )
                        {
                            DamageRouter.ApplyDamage(
                                thing,
                                damageDef,
                                damageAmount,
                                armorPenetration,
                                armorPenetrationCE,
                                instigator: instigator
                            );
                            hitThings.Add(thing);
                        }
                    }
                }
            }
        }

        return hitThings;
    }

    public static List<T> ApplyRadialDamage<T>(
        Vector3 center,
        float radius,
        Map map,
        Thing instigator,
        HashSet<IntVec3> visitedCells,
        DamageDef damageDef,
        float damageAmount = 1f,
        float armorPenetration = 1f,
        float armorPenetrationCE = 0f,
        Predicate<T> validator = null,
        bool visualFleck = false,
        bool applyDamage = true
    )
        where T : Thing
    {
        List<T> hitThings = new();

        foreach (IntVec3 cell in GenRadial.RadialCellsAround(center.ToIntVec3(), radius, true))
        {
            if (!cell.InBounds(map))
                continue;
            if (!visitedCells.Add(cell))
                continue;
            if (typeof(T) == typeof(Pawn) && !cell.Walkable(map))
                continue;

            if (visualFleck)
                FleckUtilities.SpawnFleck(
                    Defof_MEXY.MEXY_WingEffect_Thrown_Particle_Big,
                    cell.ToVector3Shifted(),
                    map
                );

            foreach (Thing t in cell.GetThingList(map).ToList())
            {
                if (t is T thing)
                {
                    if (
                        applyDamage
                        && (thing is not Pawn p || (!p.Dead && !p.Downed))
                        && (validator == null || validator(thing))
                    )
                    {
                        //thing.TakeDamage(
                        //    new DamageInfo(
                        //        damageDef,
                        //        damageAmount,
                        //        armorPenetration,
                        //        instigator: instigator
                        //    )
                        //);
                        DamageRouter.ApplyDamage(
                            thing,
                            damageDef,
                            damageAmount,
                            armorPenetration,
                            armorPenetrationCE,
                            instigator: instigator
                        );
                        hitThings.Add(thing);
                    }
                }
            }
        }

        return hitThings;
    }
}
