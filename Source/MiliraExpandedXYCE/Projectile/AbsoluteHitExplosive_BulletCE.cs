using System;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY;
using MiliraExpandedXY.Library;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;
using CombatExtended;

namespace MiliraExpandedXYCE
{
    public class AbsoluteHitExplosive_BulletCE : AbsoluteHit_BulletCE
    {
        public override void Impact(Thing hitThing)
        {
            ext.landingEffecterDef?
                .Spawn()
                .Trigger(
                    new TargetInfo(new Vector3(Destination.x, 0f, Destination.y).ToIntVec3(), Map),
                    launcher
                );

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
                intendedTarget.Cell,
                Map,
                def.projectile.explosionRadius,
                Defof_MEXY.MEXY_Heliolysis,
                launcher,
                (int)DamageAmount,
                PenetrationAmount,
                PenetrationAmount,
                def.projectile.soundExplode,
                doSoundEffects: true,
                weapon: equipmentDef,
                ignoredThings: ignoreList
            );

            float dangerRadius = def.projectile.explosionRadius;
            float dangerAmount = DamageAmount *
                                 ((def.projectile as ProjectilePropertiesCE)?.dangerFactor ?? 0f);
            var dangerTracker = Map.GetDangerTracker();
            if (dangerAmount > 0f)
            {
                dangerTracker.Notify_DangerRadiusAt(intendedTarget.Cell, dangerRadius, dangerAmount);
            }

            var suppressRadius = def.projectile.explosionRadius + 3f;
            var pawns = intendedTarget.Cell
                .GetThingList(Map)
                .OfType<Pawn>()
                .Concat(intendedTarget.Cell.GetRegion(Map)
                    .Neighbors
                    .SelectMany(reg => reg.ListerThings.ThingsInGroup(ThingRequestGroup.Pawn))
                    .OfType<Pawn>())
                .Distinct()
                .Where(p => p.Position.DistanceTo(intendedTarget.Cell) <= suppressRadius)
                .Where(p => !ignoreList.Contains(p))
                .ToList();

            foreach (var pawn in pawns)
            {
                var compSuppressable = pawn.TryGetComp<CompSuppressable>();
                if (compSuppressable != null && pawn.Faction != launcher.Faction)
                {
                    float baseDamage = DamageAmount;
                    float suppressionFactor = (def.projectile as ProjectilePropertiesCE)?.suppressionFactor ?? 0f;
                    float amount = baseDamage * suppressionFactor;
                    compSuppressable.AddSuppression(amount, intendedTarget.Cell);
                }
            }

            Destroy();
        }
    }
}
