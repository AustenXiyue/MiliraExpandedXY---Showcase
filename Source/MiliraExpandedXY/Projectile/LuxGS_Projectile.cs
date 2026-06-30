using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class LuxGS_Projectile : MeshDraw_Main_Projectile
{
    internal override bool keepTrackingTarget => false;
    internal int explosionCount = 0;
    internal float cachedExplosionRadius;
    public override Vector3 ExactPosition => origin.Yto0() + Vector3.up * def.Altitude;
    private int localTickCount;
    private int firstExplodeTickCache = -1;

    public override void Launch(
        Thing launcher,
        Vector3 origin,
        LocalTargetInfo usedTarget,
        LocalTargetInfo intendedTarget,
        ProjectileHitFlags hitFlags,
        bool preventFriendlyFire = false,
        Thing equipment = null,
        ThingDef targetCoverDef = null
    )
    {
        base.Launch(
            launcher,
            origin,
            usedTarget,
            intendedTarget,
            hitFlags,
            preventFriendlyFire,
            equipment,
            targetCoverDef
        );
        drawTargetMarker = false;
        localTickCount = 0;
        firstExplodeTickCache = -1;
    }

    protected override void Tick()
    {
        base.Tick();
        localTickCount++;
    }

    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        if (cachedExplosionRadius == 0)
            cachedExplosionRadius = explosionRadius;
        forcedRotation ??= Quaternion.LookRotation((destination - effectivePosCache).Yto0());
        base.Impact(hitThing, blockedByShield);
    }

    protected override void Explode()
    {
        // 第一次爆炸
        if (explosionCount == 0)
        {
            firstExplodeTickCache = localTickCount;
            DoExplosion(); // 抽成方法执行一次实际爆炸
            explosionCount++;
            return;
        }

        // 后续爆炸：用 (localTickCount - firstExplodeTickCache) 取模
        int interval = customProjectile.multiExplodeInterval;
        if ((localTickCount - firstExplodeTickCache) % interval == 0)
        {
            if (explosionCount >= customProjectile.multiExplodeCount)
            {
                Destroy();
                return;
            }

            DoExplosion();
            explosionCount++;
        }
    }

    private List<Vector3> explosionRecord = new();

    private void DoExplosion()
    {
        if (!effectivePos.InBounds(Map))
        {
            return;
        }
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
            effectivePos.ToIntVec3(),
            Map,
            cachedExplosionRadius,
            def.projectile.damageDef,
            launcher,
            (int)settingExplosiveDamage,
            settingExplosivePenetration,
            settingExplosivePenetrationCE,
            def.projectile.soundExplode,
            doSoundEffects: true,
            weapon: equipmentDef,
            ignoredThings: ignoreList
        );

        landingExplosionImpactedThings = RadialSearchUtilities.FindAllThingsOfTypeInRadius<Thing>(
            effectivePos.ToIntVec3(),
            Map,
            cachedExplosionRadius
        );
        for (int i = 0; i < landingExplosionImpactedThings.Count; i++)
        {
            if (landingExplosionImpactedThings[i] is Pawn)
            {
                Pawn pawn = landingExplosionImpactedThings[i] as Pawn;
                if (pawn.Faction != launcher.Faction && !pawn.Downed)
                {
                    DamageRouter.ApplyDamage(
                        pawn,
                        DamageDefOf.Stun,
                        settingExplosiveDamage * stunRatioExplosion,
                        settingExplosivePenetration,
                        settingExplosivePenetrationCE,
                        launcher,
                        null
                    );
                }
            }
            if (landingExplosionImpactedThings[i] is Building)
            {
                DamageRouter.ApplyDamage(
                    landingExplosionImpactedThings[i],
                    Defof_MEXY.MEXY_Heliolysis,
                    settingExplosiveDamage * buildingDamageScaleExplosion,
                    settingExplosivePenetration,
                    settingExplosivePenetrationCE,
                    launcher,
                    null
                );
            }
        }
        explosionRecord.Add(effectivePos.ToIntVec3().ToVector3Shifted());
        cachedExplosionRadius -= explosionRadius * customProjectile.multiExplodeRangeDecayPercent;
    }
}
