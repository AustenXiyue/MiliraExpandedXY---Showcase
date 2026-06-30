using System;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Library;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY;

public class AbsoluteHitExplosive_Bullet : AbsoluteHit_Bullet
{
    protected override void DrawAt(Vector3 drawLoc, bool flip = false) { }

    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        if (landed)
            return;
        Props
            .landingEffecterDef?.Spawn()
            .Trigger(new TargetInfo(destination.ToIntVec3(), launcher.Map), launcher);
        GenExplosion.NotifyNearbyPawnsOfDangerousExplosive(
            this,
            def.projectile.damageDef,
            launcher.Faction,
            launcher
        );
        Explode();

        landed = true;
    }

    protected virtual void Explode()
    {
        List<Thing> ignoreList = MEXY_Utilities
            .GetMapPawns(
                Map,
                launcher.Faction,
                includeSameFaction: true,
                includeAlly: true,
                includeHostile: false,
                includeNeutral: false
            )
            .Cast<Thing>()
            .ToList();
        ignoreList.Add(launcher);
        DamageRouter.GenerateExplosion(
            usedTarget.Cell,
            Map,
            def.projectile.explosionRadius,
            Defof_MEXY.MEXY_Heliolysis,
            launcher,
            DamageAmount,
            ArmorPenetration,
            ArmorPenetration,
            def.projectile.soundExplode,
            doSoundEffects: true,
            weapon: equipmentDef,
            ignoredThings: ignoreList
        );

        Destroy();
    }
}
