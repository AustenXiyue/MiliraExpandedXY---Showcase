using System;
using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using MiliraExpandedXY.Library;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY;

public class CustomTrajectory_Projectile : Projectile
{
    protected override int MaxTickIntervalRate => 1;
    internal bool playedLaunchSound = false;
    internal float customDamageMultiplier = 1f;
    internal virtual bool keepTrackingTarget => true;
    internal virtual bool emitTrail => true;
    private ArcCurveTrailEmitter trailEmitter;
    private List<TrackFleckInfo> fleckInfos => customProjectile.trackFleckInfos;
    internal CustomProjectile_ModExtension customProjectile =>
        def.GetModExtension<CustomProjectile_ModExtension>();

    protected MEXY_ModSetting Settings => MiliraExpandedXY.Instance.MEXY_ModSetting;
    protected float FloatValue(string fieldId, float fallback = 0f, bool clamp = true) =>
        SettingsKeyUtility.GetFloat(Settings, def, fieldId, fallback, clamp);

    internal virtual float settingDamage =>
        FloatValue("projectileDirect_Damage", 0f) * customDamageMultiplier;

    internal virtual float settingArmorPenetration =>
        FloatValue("projectileDirect_Penetration", 0f) * customDamageMultiplier;

    internal virtual float settingArmorPenetrationCE =>
        FloatValue("projectileDirect_CEPenetration", settingArmorPenetration) * customDamageMultiplier;

    internal virtual float settingExplosiveDamage =>
        FloatValue("projectileExplosive_Damage", 0f) * customDamageMultiplier;

    internal virtual float settingExplosivePenetration =>
        FloatValue("projectileExplosive_Penetration", 0f) * customDamageMultiplier;

    internal virtual float settingExplosivePenetrationCE =>
        FloatValue("projectileExplosive_CEPenetration", settingExplosivePenetration)
        * customDamageMultiplier;
    internal virtual float explosionRadius => FloatValue("projectileExplosive_Range", 2f);
    internal virtual float directRadius => FloatValue("projectileDirect_Range", 8.7f);
    internal virtual float stunRatioDirectHit => FloatValue("projectileDirect_StunRatio", 0f);
    internal virtual float stunRatioExplosion => FloatValue("projectileExplosive_StunRatio", 0f);
    internal virtual float buildingDamageScaleDirectHit =>
        FloatValue("projectileDirect_BuildingScale", 0f);
    internal virtual float buildingDamageScaleExplosion =>
        FloatValue("projectileExplosive_BuildingScale", 0f);

    internal Vector3 linearScale = Vector3.one;
    internal int randomLifeoffset = 0;
    internal int speedMaxImpactTick = 0;
    internal bool drawTargetMarker = true;
    internal TargetMarker targetMarker;
    internal float targetMarkerFadeIn = 0.2f;
    internal int delayTicks = 0;
    internal virtual float flightProgress
    {
        get
        {
            float toreturn;
            if (customProjectile.useSpeed)
            {
                toreturn = 1 - (float)ticksToImpact / (float)speedMaxImpactTick;
            }
            else
            {
                toreturn =
                    1
                    - (float)ticksToImpact
                        / (float)(customProjectile.maxExpectedLifeTicks + randomLifeoffset);
            }
            //return Mathf.Clamp01(toreturn);
            return toreturn;
        }
    }
    internal int ticksToDetonation;
    internal Vector3 targetOffset = Vector3.zero;
    internal Vector3 presetTargetOffset = Vector3.zero;

    //public override Vector3 ExactPosition
    //{
    //    get
    //    {
    //        Vector3 vector = (destination - origin).Yto0() * flightProgress;
    //        return origin.Yto0() + vector + Vector3.up * def.Altitude;
    //    }
    //}
    public override Vector3 ExactPosition => origin.Yto0();
    internal Vector3? effectiveOrigin;
    internal Vector3 effectivePosCache;
    internal virtual Vector3 effectivePos
    {
        get
        {
            Vector3 originPos = effectiveOrigin ?? origin;
            Vector3 vector = (destination - originPos).Yto0() * flightProgress;
            effectivePosCache = originPos.Yto0() + vector + Vector3.up * def.Altitude;
            return originPos.Yto0() + vector + Vector3.up * def.Altitude;
        }
    }
    internal virtual Vector3 direction
    {
        get
        {
            Vector3 originalPos = effectiveOrigin ?? origin;
            Vector3 vector = (destination - originalPos).Yto0();
            vector.Normalize();
            return vector;
        }
    }

    internal List<Thing> landingExplosionImpactedThings = new List<Thing>();
    internal List<Thing> landingDirectlyImpactedThings = new List<Thing>();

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
        destination = usedTarget.CenterVector3 + targetOffset + presetTargetOffset;
        if (customProjectile.useRandomTargetOffset)
        {
            float rectRadius = customProjectile.randomTargetOffsetRange;
            float randomXOffset = Rand.Range(-rectRadius, rectRadius);
            float randomZOffset = Rand.Range(-rectRadius, rectRadius);
            targetOffset = new Vector3(randomXOffset, 0f, randomZOffset);
        }
        if (customProjectile.useRandomTimeOffset)
        {
            randomLifeoffset = Rand.Range(
                -customProjectile.randomTimeOffsetRange,
                customProjectile.randomTimeOffsetRange
            );
        }
        if (customProjectile.useSpeed)
        {
            Vector3 usedOrigin = effectiveOrigin ?? origin;
            float distance = (destination - usedOrigin).Yto0().magnitude;
            float num = distance / def.projectile.SpeedTilesPerTick;

            speedMaxImpactTick = Mathf.Max(1, Mathf.RoundToInt(num));
            ticksToImpact = speedMaxImpactTick;
        }
        else
        {
            int expectedTicks = customProjectile.maxExpectedLifeTicks + randomLifeoffset;
            if (expectedTicks <= 0)
            {
                randomLifeoffset = -customProjectile.maxExpectedLifeTicks + 1;
                expectedTicks = 1;
            }
            ticksToImpact = expectedTicks;
        }
        if (drawTargetMarker)
        {
            targetMarker = new TargetMarker(
                "MiliraExpandedXY/Effect/MagicCircle/Target Circle",
                ShaderDatabase.MoteGlow,
                null,
                null,
                Map,
                launcher.Faction
            );
            targetMarker.relocating = false;
        }
        if (emitTrail && fleckInfos != null && fleckInfos.Count > 0)
            trailEmitter = new ArcCurveTrailEmitter(fleckInfos, Map);
        float pawnPsyonicSensitivity = launcher?.GetStatValue(StatDefOf.PsychicSensitivity) ?? 1f;
        float fixedBonus = (float)
            DiminishingUtility.Compute(
                pawnPsyonicSensitivity,
                baseValue: 1f,
                maxIncrease: 2f,
                halfPoint: 3f
            );
        float overdriveUnitBonus =
            launcher?.GetStatValue(Defof_MEXY.MEXY_CognitionOverdriveBonus) ?? 0f;
        customDamageMultiplier *= fixedBonus * (1 + overdriveUnitBonus);
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (drawTargetMarker && targetMarker != null)
        {
            targetMarker.SetTarget(destination);
            float alpha =
                targetMarkerFadeIn > 0f ? Mathf.Clamp01(flightProgress / targetMarkerFadeIn) : 1f;
            targetMarker?.SetAlpha(alpha);
            targetMarker.Update();
            targetMarker.Draw();
        }
    }

    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        if (blockedByShield || def.projectile.explosionDelay == 0)
        {
            Explode();
            return;
        }
        landed = true;
        ticksToDetonation = def.projectile.explosionDelay;
        GenExplosion.NotifyNearbyPawnsOfDangerousExplosive(
            this,
            def.projectile.damageDef,
            launcher.Faction,
            launcher
        );
    }

    protected override void Tick()
    {
        PlayLaunchSound();
        if (keepTrackingTarget)
            destination = usedTarget.CenterVector3 + targetOffset + presetTargetOffset;
        if (emitTrail && trailEmitter != null)
            trailEmitter.UpdateTrail(effectivePos, direction);
        if (delayTicks > 0)
        {
            delayTicks--;
            return;
        }
        base.Tick();
    }

    protected override void TickInterval(int delta)
    {
        if (delayTicks > 0)
            return;
        base.TickInterval(delta);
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
            effectivePos.ToIntVec3(),
            Map,
            explosionRadius,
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
            destination.ToIntVec3(),
            Map,
            explosionRadius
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

        landingDirectlyImpactedThings = MEXY_Utilities.ApplyRadialDamage<Thing>(
            destination,
            directRadius,
            Map,
            launcher,
            new HashSet<IntVec3>(),
            Defof_MEXY.MEXY_Heliolysis,
            settingDamage,
            settingArmorPenetration,
            settingArmorPenetrationCE,
            t => t.Faction != launcher.Faction
        );
        for (int i = 0; i < landingDirectlyImpactedThings.Count; i++)
        {
            if (landingDirectlyImpactedThings[i] is Pawn)
            {
                Pawn pawn = landingDirectlyImpactedThings[i] as Pawn;
                if (pawn.Faction != launcher.Faction && !pawn.Downed)
                {
                    DamageRouter.ApplyDamage(
                        pawn,
                        DamageDefOf.Stun,
                        settingDamage * stunRatioDirectHit,
                        settingArmorPenetration,
                        settingArmorPenetrationCE,
                        launcher,
                        null
                    );
                }
            }
            if (landingDirectlyImpactedThings[i] is Building)
            {
                DamageRouter.ApplyDamage(
                    landingDirectlyImpactedThings[i],
                    Defof_MEXY.MEXY_Heliolysis,
                    settingDamage * buildingDamageScaleDirectHit,
                    settingArmorPenetration,
                    settingArmorPenetrationCE,
                    launcher,
                    null
                );
            }
        }

        Destroy();
    }

    public virtual void PlayLaunchSound()
    {
        if (playedLaunchSound)
            return;
        Defof_MEXY.MEXY_ProjectileLaunch_Long.PlayOneShot(
            new TargetInfo(effectivePos.ToIntVec3(), Map)
        );
        playedLaunchSound = true;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref ticksToDetonation, "ticksToDetonation", 0);
    }
}
