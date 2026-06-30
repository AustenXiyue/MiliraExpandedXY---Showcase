using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public interface IDroneProjectileStatMultiplier
{
    void SetStatMultipliers(
        float damageMultiplier,
        float armorPenetrationMultiplier,
        float extraArmorPenetrationMultiplier = 1f,
        float implosionDamagePoolMultiplier = 1f
    );
}

public interface IDroneProjectileStatOverride : IDroneProjectileStatMultiplier
{
    void SetStatOverrides(
        float? damageAmountBase,
        float? armorPenetrationBase,
        float? stoppingPower,
        float? speed,
        float damageMultiplier,
        float armorPenetrationMultiplier,
        float extraArmorPenetrationMultiplier = 1f,
        float implosionDamagePoolMultiplier = 1f
    );
}

public interface IDroneProjectileImpactCallback
{
    void SetImpactCallback(Action<Thing, bool> callback);
}

public interface IDroneProjectileDrawScale
{
    void SetDrawScaleMultiplier(float multiplier);
}

public interface IDroneProjectileForceHeadHit
{
    void SetForceHeadHit();
}

[StaticConstructorOnStartup]
public class ScalableDroneBullet : Bullet, IDroneProjectileStatOverride, IDroneProjectileImpactCallback, IDroneProjectileDrawScale, IDroneProjectileForceHeadHit
{
    private static readonly Color ForceHeadHitDrawColor = new(0.25f, 0.95f, 1f, 1f);
    private static readonly MaterialPropertyBlock ForceHeadHitPropertyBlock = new();

    private bool hasDamageAmountBaseOverride;
    private bool hasArmorPenetrationBaseOverride;
    private bool hasStoppingPowerOverride;
    private bool hasSpeedOverride;
    private float damageAmountBaseOverride;
    private float armorPenetrationBaseOverride;
    private float stoppingPowerOverride;
    private float speedOverride;
    private float damageMultiplier = 1f;
    private float armorPenetrationMultiplier = 1f;
    private float extraArmorPenetrationMultiplier = 1f;
    private float drawScaleMultiplier = 1f;
    private int customStartingTicksToImpact = -1;
    private bool forceHeadHit;
    protected Action<Thing, bool> impactCallback;

    public override int DamageAmount =>
        Mathf.Max(0, Mathf.RoundToInt((hasDamageAmountBaseOverride ? damageAmountBaseOverride : base.DamageAmount) * damageMultiplier));

    public override float ArmorPenetration =>
        Mathf.Max(0f, (hasArmorPenetrationBaseOverride ? armorPenetrationBaseOverride : base.ArmorPenetration)
            * armorPenetrationMultiplier
            * extraArmorPenetrationMultiplier);

    public override Vector3 ExactPosition
    {
        get
        {
            if (customStartingTicksToImpact <= 0)
            {
                return base.ExactPosition;
            }

            float progress = Mathf.Clamp01(1f - ticksToImpact / (float)customStartingTicksToImpact);
            return origin + (destination - origin) * progress + Vector3.up * def.Altitude;
        }
    }

    public void SetStatMultipliers(
        float damageMultiplier,
        float armorPenetrationMultiplier,
        float extraArmorPenetrationMultiplier = 1f,
        float implosionDamagePoolMultiplier = 1f
    ) =>
        SetStatOverrides(
            null,
            null,
            null,
            null,
            damageMultiplier,
            armorPenetrationMultiplier,
            extraArmorPenetrationMultiplier,
            implosionDamagePoolMultiplier
        );

    public void SetStatOverrides(
        float? damageAmountBase,
        float? armorPenetrationBase,
        float? stoppingPower,
        float? speed,
        float damageMultiplier,
        float armorPenetrationMultiplier,
        float extraArmorPenetrationMultiplier = 1f,
        float implosionDamagePoolMultiplier = 1f
    )
    {
        hasDamageAmountBaseOverride = damageAmountBase.HasValue;
        hasArmorPenetrationBaseOverride = armorPenetrationBase.HasValue;
        hasStoppingPowerOverride = stoppingPower.HasValue;
        hasSpeedOverride = speed.HasValue;
        damageAmountBaseOverride = Mathf.Max(0f, damageAmountBase ?? 0f);
        armorPenetrationBaseOverride = Mathf.Max(0f, armorPenetrationBase ?? 0f);
        stoppingPowerOverride = Mathf.Max(0f, stoppingPower ?? 0f);
        speedOverride = Mathf.Max(0f, speed ?? 0f);
        this.damageMultiplier = Mathf.Max(0f, damageMultiplier);
        this.armorPenetrationMultiplier = Mathf.Max(0f, armorPenetrationMultiplier);
        this.extraArmorPenetrationMultiplier = extraArmorPenetrationMultiplier < 1f ? 1f : extraArmorPenetrationMultiplier;
    }

    public void SetImpactCallback(Action<Thing, bool> callback)
    {
        impactCallback = callback;
    }

    public void SetDrawScaleMultiplier(float multiplier)
    {
        drawScaleMultiplier = Mathf.Max(0.01f, multiplier);
    }

    public void SetForceHeadHit()
    {
        forceHeadHit = true;
    }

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
        base.Launch(launcher, origin, usedTarget, intendedTarget, hitFlags, preventFriendlyFire, equipment, targetCoverDef);
        if (hasStoppingPowerOverride)
        {
            stoppingPower = stoppingPowerOverride;
        }

        if (hasSpeedOverride && speedOverride > 0f)
        {
            float speedTilesPerTick = def.projectile.speed > 0f
                ? def.projectile.SpeedTilesPerTick * (speedOverride / def.projectile.speed)
                : speedOverride / 100f;
            ticksToImpact = Mathf.Max(1, Mathf.RoundToInt((destination - origin).Yto0().magnitude / Mathf.Max(0.0001f, speedTilesPerTick)));
            customStartingTicksToImpact = ticksToImpact;
        }
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (!forceHeadHit && Mathf.Approximately(drawScaleMultiplier, 1f))
        {
            base.DrawAt(drawLoc, flip);
            return;
        }

        Mesh mesh = MeshPool.GridPlane(def.graphicData.drawSize * drawScaleMultiplier);
        if (!forceHeadHit)
        {
            Graphics.DrawMesh(mesh, drawLoc, ExactRotation, DrawMat, 0);
            return;
        }

        ForceHeadHitPropertyBlock.Clear();
        ForceHeadHitPropertyBlock.SetColor(ShaderPropertyIDs.Color, ForceHeadHitDrawColor);
        ForceHeadHitPropertyBlock.SetColor("_Color", ForceHeadHitDrawColor);
        Graphics.DrawMesh(mesh, drawLoc, ExactRotation, DrawMat, 0, null, 0, ForceHeadHitPropertyBlock);
    }

    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        if (landed)
        {
            return;
        }

        Action<Thing, bool> callback = impactCallback;
        impactCallback = null;

        if (forceHeadHit && !blockedByShield && hitThing is Pawn pawn && pawn.RaceProps?.body?.AllParts != null)
        {
            BodyPartRecord headPart = null;
            for (int i = 0; i < pawn.RaceProps.body.AllParts.Count; i++)
            {
                BodyPartRecord part = pawn.RaceProps.body.AllParts[i];
                if (part?.groups != null
                    && part.groups.Contains(BodyPartGroupDefOf.FullHead)
                    && pawn.health?.hediffSet?.PartIsMissing(part) == false)
                {
                    headPart = part;
                    break;
                }
            }

            if (headPart == null)
            {
                BodyPartGroupDef headAttackToolGroup = DefDatabase<BodyPartGroupDef>.GetNamedSilentFail("HeadAttackTool");
                if (headAttackToolGroup != null)
                {
                    for (int i = 0; i < pawn.RaceProps.body.AllParts.Count; i++)
                    {
                        BodyPartRecord part = pawn.RaceProps.body.AllParts[i];
                        if (part?.groups != null
                            && part.groups.Contains(headAttackToolGroup)
                            && pawn.health?.hediffSet?.PartIsMissing(part) == false)
                        {
                            headPart = part;
                            break;
                        }
                    }
                }
            }

            if (headPart != null)
            {
                DamageInfo dinfo = new(
                    def.projectile.damageDef,
                    DamageAmount,
                    ArmorPenetration,
                    ExactRotation.eulerAngles.y,
                    launcher,
                    headPart,
                    equipmentDef
                );
                pawn.TakeDamage(dinfo);
                landed = true;
                Destroy(DestroyMode.Vanish);
                callback?.Invoke(hitThing, blockedByShield);
                return;
            }
        }

        base.Impact(hitThing, blockedByShield);
        callback?.Invoke(hitThing, blockedByShield);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref hasDamageAmountBaseOverride, "hasDamageAmountBaseOverride", false);
        Scribe_Values.Look(ref hasArmorPenetrationBaseOverride, "hasArmorPenetrationBaseOverride", false);
        Scribe_Values.Look(ref hasStoppingPowerOverride, "hasStoppingPowerOverride", false);
        Scribe_Values.Look(ref hasSpeedOverride, "hasSpeedOverride", false);
        Scribe_Values.Look(ref damageAmountBaseOverride, "damageAmountBaseOverride", 0f);
        Scribe_Values.Look(ref armorPenetrationBaseOverride, "armorPenetrationBaseOverride", 0f);
        Scribe_Values.Look(ref stoppingPowerOverride, "stoppingPowerOverride", 0f);
        Scribe_Values.Look(ref speedOverride, "speedOverride", 0f);
        Scribe_Values.Look(ref damageMultiplier, "damageMultiplier", 1f);
        Scribe_Values.Look(ref armorPenetrationMultiplier, "armorPenetrationMultiplier", 1f);
        Scribe_Values.Look(ref extraArmorPenetrationMultiplier, "extraArmorPenetrationMultiplier", 1f);
        Scribe_Values.Look(ref drawScaleMultiplier, "drawScaleMultiplier", 1f);
        Scribe_Values.Look(ref customStartingTicksToImpact, "customStartingTicksToImpact", -1);
        Scribe_Values.Look(ref forceHeadHit, "forceHeadHit", false);
    }
}

public class LongbowArmorPiercing_Bullet : Bullet, IDroneProjectileStatOverride
{
    private const float CellExplosionRadius = 0.5f;
    private const int CellExplosionDamage = 0;
    private const float CellExplosionArmorPenetration = 0f;
    private bool hasDamageAmountBaseOverride;
    private bool hasArmorPenetrationBaseOverride;
    private bool hasStoppingPowerOverride;
    private bool hasSpeedOverride;
    private float damageAmountBaseOverride;
    private float armorPenetrationBaseOverride;
    private float stoppingPowerOverride;
    private float speedOverride;
    private float damageMultiplier = 1f;
    private float armorPenetrationMultiplier = 1f;
    private float implosionDamagePoolMultiplier = 1f;
    private int customStartingTicksToImpact = -1;

    public override int DamageAmount =>
        Mathf.Max(0, Mathf.RoundToInt((hasDamageAmountBaseOverride ? damageAmountBaseOverride : base.DamageAmount) * damageMultiplier));

    public override float ArmorPenetration =>
        Mathf.Max(0f, (hasArmorPenetrationBaseOverride ? armorPenetrationBaseOverride : base.ArmorPenetration) * armorPenetrationMultiplier);

    public override Vector3 ExactPosition
    {
        get
        {
            if (customStartingTicksToImpact <= 0)
            {
                return base.ExactPosition;
            }

            float progress = Mathf.Clamp01(1f - ticksToImpact / (float)customStartingTicksToImpact);
            return origin + (destination - origin) * progress + Vector3.up * def.Altitude;
        }
    }

    public void SetStatMultipliers(
        float damageMultiplier,
        float armorPenetrationMultiplier,
        float extraArmorPenetrationMultiplier = 1f,
        float implosionDamagePoolMultiplier = 1f
    ) =>
        SetStatOverrides(
            null,
            null,
            null,
            null,
            damageMultiplier,
            armorPenetrationMultiplier,
            extraArmorPenetrationMultiplier,
            implosionDamagePoolMultiplier
        );

    public void SetStatOverrides(
        float? damageAmountBase,
        float? armorPenetrationBase,
        float? stoppingPower,
        float? speed,
        float damageMultiplier,
        float armorPenetrationMultiplier,
        float extraArmorPenetrationMultiplier = 1f,
        float implosionDamagePoolMultiplier = 1f
    )
    {
        hasDamageAmountBaseOverride = damageAmountBase.HasValue;
        hasArmorPenetrationBaseOverride = armorPenetrationBase.HasValue;
        hasStoppingPowerOverride = stoppingPower.HasValue;
        hasSpeedOverride = speed.HasValue;
        damageAmountBaseOverride = Mathf.Max(0f, damageAmountBase ?? 0f);
        armorPenetrationBaseOverride = Mathf.Max(0f, armorPenetrationBase ?? 0f);
        stoppingPowerOverride = Mathf.Max(0f, stoppingPower ?? 0f);
        speedOverride = Mathf.Max(0f, speed ?? 0f);
        this.damageMultiplier = Mathf.Max(0f, damageMultiplier);
        this.armorPenetrationMultiplier = Mathf.Max(0f, armorPenetrationMultiplier);
        this.implosionDamagePoolMultiplier = Mathf.Max(0f, implosionDamagePoolMultiplier);
    }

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
        base.Launch(launcher, origin, usedTarget, intendedTarget, hitFlags, preventFriendlyFire, equipment, targetCoverDef);
        if (hasStoppingPowerOverride)
        {
            stoppingPower = stoppingPowerOverride;
        }

        if (hasSpeedOverride && speedOverride > 0f)
        {
            float speedTilesPerTick = def.projectile.speed > 0f
                ? def.projectile.SpeedTilesPerTick * (speedOverride / def.projectile.speed)
                : speedOverride / 100f;
            ticksToImpact = Mathf.Max(1, Mathf.RoundToInt((destination - origin).Yto0().magnitude / Mathf.Max(0.0001f, speedTilesPerTick)));
            customStartingTicksToImpact = ticksToImpact;
        }
    }

    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        if (landed)
        {
            return;
        }

        if (blockedByShield)
        {
            base.Impact(hitThing, blockedByShield);
            return;
        }

        if (hitThing != null)
        {
            using (LongbowArmorPiercing_DamageWorker_AddInjury.PushImplosionDamagePoolMultiplier(implosionDamagePoolMultiplier))
            {
                hitThing.TakeDamage(
                    new DamageInfo(
                        def.projectile.damageDef,
                        DamageAmount,
                        ArmorPenetration,
                        ExactRotation.eulerAngles.y,
                        launcher,
                        null,
                        equipmentDef
                    )
                );
            }
        }

        IntVec3 explosionCell = GetExplosionCell(hitThing);
        if (hitThing != null && Map != null && explosionCell.IsValid)
        {
            List<Thing> ignoredThings = new();
            if (hitThing != null)
            {
                ignoredThings.Add(hitThing);
            }

            if (launcher != null)
            {
                ignoredThings.Add(launcher);
            }

            DamageRouter.GenerateExplosion(
                explosionCell,
                Map,
                CellExplosionRadius,
                Defof_MEXY.MEXY_Heliolysis,
                launcher,
                CellExplosionDamage,
                CellExplosionArmorPenetration,
                CellExplosionArmorPenetration,
                def.projectile.soundExplode,
                weapon: equipmentDef,
                projectile: def,
                intendedTarget: hitThing,
                ignoredThings: ignoredThings
            );
        }

        landed = true;
        Destroy(DestroyMode.Vanish);
    }

    private IntVec3 GetExplosionCell(Thing hitThing)
    {
        if (hitThing == null)
        {
            return IntVec3.Invalid;
        }

        Vector3 approach = hitThing.Position.ToVector3Shifted() - origin.Yto0();
        IntVec3 offset = new(
            approach.x.CompareTo(0f),
            0,
            approach.z.CompareTo(0f)
        );

        return offset == IntVec3.Zero ? hitThing.Position : hitThing.Position - offset;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref hasDamageAmountBaseOverride, "hasDamageAmountBaseOverride", false);
        Scribe_Values.Look(ref hasArmorPenetrationBaseOverride, "hasArmorPenetrationBaseOverride", false);
        Scribe_Values.Look(ref hasStoppingPowerOverride, "hasStoppingPowerOverride", false);
        Scribe_Values.Look(ref hasSpeedOverride, "hasSpeedOverride", false);
        Scribe_Values.Look(ref damageAmountBaseOverride, "damageAmountBaseOverride", 0f);
        Scribe_Values.Look(ref armorPenetrationBaseOverride, "armorPenetrationBaseOverride", 0f);
        Scribe_Values.Look(ref stoppingPowerOverride, "stoppingPowerOverride", 0f);
        Scribe_Values.Look(ref speedOverride, "speedOverride", 0f);
        Scribe_Values.Look(ref damageMultiplier, "damageMultiplier", 1f);
        Scribe_Values.Look(ref armorPenetrationMultiplier, "armorPenetrationMultiplier", 1f);
        Scribe_Values.Look(ref implosionDamagePoolMultiplier, "implosionDamagePoolMultiplier", 1f);
        Scribe_Values.Look(ref customStartingTicksToImpact, "customStartingTicksToImpact", -1);
    }
}

public class LongbowHighExplosive_Bullet : Bullet, IDroneProjectileStatOverride
{
    private bool hasDamageAmountBaseOverride;
    private bool hasArmorPenetrationBaseOverride;
    private bool hasStoppingPowerOverride;
    private bool hasSpeedOverride;
    private float damageAmountBaseOverride;
    private float armorPenetrationBaseOverride;
    private float stoppingPowerOverride;
    private float speedOverride;
    private float damageMultiplier = 1f;
    private float armorPenetrationMultiplier = 1f;
    private float explosionRadius = 2.2f;
    private bool identifyFriendliesEnabled = true;
    private Faction referenceFaction;
    private int customStartingTicksToImpact = -1;

    public override int DamageAmount =>
        Mathf.Max(0, Mathf.RoundToInt((hasDamageAmountBaseOverride ? damageAmountBaseOverride : base.DamageAmount) * damageMultiplier));

    public override float ArmorPenetration =>
        Mathf.Max(0f, (hasArmorPenetrationBaseOverride ? armorPenetrationBaseOverride : base.ArmorPenetration) * armorPenetrationMultiplier);

    public override Vector3 ExactPosition
    {
        get
        {
            if (customStartingTicksToImpact <= 0)
            {
                return base.ExactPosition;
            }

            float progress = Mathf.Clamp01(1f - ticksToImpact / (float)customStartingTicksToImpact);
            return origin + (destination - origin) * progress + Vector3.up * def.Altitude;
        }
    }

    public void SetExplosionSettings(float radius, bool identifyFriendlies, Faction referenceFaction)
    {
        explosionRadius = Mathf.Max(0.1f, radius);
        identifyFriendliesEnabled = identifyFriendlies;
        this.referenceFaction = referenceFaction;
    }

    public void SetStatMultipliers(
        float damageMultiplier,
        float armorPenetrationMultiplier,
        float extraArmorPenetrationMultiplier = 1f,
        float implosionDamagePoolMultiplier = 1f
    ) =>
        SetStatOverrides(
            null,
            null,
            null,
            null,
            damageMultiplier,
            armorPenetrationMultiplier,
            extraArmorPenetrationMultiplier,
            implosionDamagePoolMultiplier
        );

    public void SetStatOverrides(
        float? damageAmountBase,
        float? armorPenetrationBase,
        float? stoppingPower,
        float? speed,
        float damageMultiplier,
        float armorPenetrationMultiplier,
        float extraArmorPenetrationMultiplier = 1f,
        float implosionDamagePoolMultiplier = 1f
    )
    {
        hasDamageAmountBaseOverride = damageAmountBase.HasValue;
        hasArmorPenetrationBaseOverride = armorPenetrationBase.HasValue;
        hasStoppingPowerOverride = stoppingPower.HasValue;
        hasSpeedOverride = speed.HasValue;
        damageAmountBaseOverride = Mathf.Max(0f, damageAmountBase ?? 0f);
        armorPenetrationBaseOverride = Mathf.Max(0f, armorPenetrationBase ?? 0f);
        stoppingPowerOverride = Mathf.Max(0f, stoppingPower ?? 0f);
        speedOverride = Mathf.Max(0f, speed ?? 0f);
        this.damageMultiplier = Mathf.Max(0f, damageMultiplier);
        this.armorPenetrationMultiplier = Mathf.Max(0f, armorPenetrationMultiplier);
    }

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
        base.Launch(launcher, origin, usedTarget, intendedTarget, hitFlags, preventFriendlyFire, equipment, targetCoverDef);
        if (hasStoppingPowerOverride)
        {
            stoppingPower = stoppingPowerOverride;
        }

        if (hasSpeedOverride && speedOverride > 0f)
        {
            float speedTilesPerTick = def.projectile.speed > 0f
                ? def.projectile.SpeedTilesPerTick * (speedOverride / def.projectile.speed)
                : speedOverride / 100f;
            ticksToImpact = Mathf.Max(1, Mathf.RoundToInt((destination - origin).Yto0().magnitude / Mathf.Max(0.0001f, speedTilesPerTick)));
            customStartingTicksToImpact = ticksToImpact;
        }
    }

    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        if (landed)
        {
            return;
        }

        if (!blockedByShield && Map != null)
        {
            IntVec3 explosionCell = destination.ToIntVec3();
            if (!explosionCell.IsValid || !explosionCell.InBounds(Map))
            {
                explosionCell = Position;
            }

            List<Thing> ignoredThings = new();
            if (launcher != null)
            {
                ignoredThings.Add(launcher);
            }

            if (identifyFriendliesEnabled && referenceFaction != null)
            {
                int cellCount = GenRadial.NumCellsInRadius(explosionRadius);
                for (int i = 0; i < cellCount; i++)
                {
                    IntVec3 c = explosionCell + GenRadial.RadialPattern[i];
                    if (!c.InBounds(Map))
                    {
                        continue;
                    }

                    List<Thing> things = c.GetThingList(Map);
                    for (int j = 0; j < things.Count; j++)
                    {
                        if (things[j] is Pawn pawn
                            && pawn.Spawned
                            && !pawn.Dead
                            && pawn.Map == Map
                            && !pawn.HostileTo(referenceFaction)
                            && !ignoredThings.Contains(pawn))
                        {
                            ignoredThings.Add(pawn);
                        }
                    }
                }
            }

            DamageRouter.GenerateExplosion(
                explosionCell,
                Map,
                explosionRadius,
                def.projectile.damageDef,
                launcher,
                DamageAmount,
                ArmorPenetration,
                ArmorPenetration,
                def.projectile.soundExplode,
                weapon: equipmentDef,
                projectile: def,
                intendedTarget: hitThing,
                ignoredThings: ignoredThings
            );
        }

        landed = true;
        Destroy(DestroyMode.Vanish);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref hasDamageAmountBaseOverride, "hasDamageAmountBaseOverride", false);
        Scribe_Values.Look(ref hasArmorPenetrationBaseOverride, "hasArmorPenetrationBaseOverride", false);
        Scribe_Values.Look(ref hasStoppingPowerOverride, "hasStoppingPowerOverride", false);
        Scribe_Values.Look(ref hasSpeedOverride, "hasSpeedOverride", false);
        Scribe_Values.Look(ref damageAmountBaseOverride, "damageAmountBaseOverride", 0f);
        Scribe_Values.Look(ref armorPenetrationBaseOverride, "armorPenetrationBaseOverride", 0f);
        Scribe_Values.Look(ref stoppingPowerOverride, "stoppingPowerOverride", 0f);
        Scribe_Values.Look(ref speedOverride, "speedOverride", 0f);
        Scribe_Values.Look(ref damageMultiplier, "damageMultiplier", 1f);
        Scribe_Values.Look(ref armorPenetrationMultiplier, "armorPenetrationMultiplier", 1f);
        Scribe_Values.Look(ref explosionRadius, "explosionRadius", 2.2f);
        Scribe_Values.Look(ref identifyFriendliesEnabled, "identifyFriendliesEnabled", true);
        Scribe_References.Look(ref referenceFaction, "referenceFaction");
        Scribe_Values.Look(ref customStartingTicksToImpact, "customStartingTicksToImpact", -1);
    }
}

public class LongbowCluster_Bullet : Bullet, IDroneProjectileStatOverride
{
    private const float PrimaryExplosionRadius = 0.5f;
    private const int PrimaryExplosionDamage = 2;
    private const float PrimaryExplosionArmorPenetration = 0.05f;
    private const float SubExplosionRadius = 1f;
    private const int CenterReservedSubExplosionCount = 2;
    private const float CenterReservedRadius = 2f;
    private const int BatchCount = 12;

    private bool hasDamageAmountBaseOverride;
    private bool hasArmorPenetrationBaseOverride;
    private bool hasStoppingPowerOverride;
    private bool hasSpeedOverride;
    private float damageAmountBaseOverride;
    private float armorPenetrationBaseOverride;
    private float stoppingPowerOverride;
    private float speedOverride;
    private float damageMultiplier = 1f;
    private float armorPenetrationMultiplier = 1f;
    private float spreadRadius = 7f;
    private int subExplosionCount = 12;
    private bool identifyFriendliesEnabled = true;
    private Faction referenceFaction;
    private int customStartingTicksToImpact = -1;
    private bool clusterDetonationActive;
    private int clusterDetonationTicks;
    private int nextSubExplosionIndex;
    private List<IntVec3> subExplosionCells;
    private List<Thing> clusterIgnoredThings;
    private IntVec3 clusterCenter = IntVec3.Invalid;
    private Thing clusterIntendedTarget;

    public override int DamageAmount =>
        Mathf.Max(0, Mathf.RoundToInt((hasDamageAmountBaseOverride ? damageAmountBaseOverride : base.DamageAmount) * damageMultiplier));

    public override float ArmorPenetration =>
        Mathf.Max(0f, (hasArmorPenetrationBaseOverride ? armorPenetrationBaseOverride : base.ArmorPenetration) * armorPenetrationMultiplier);

    private int TotalDetonationTicks => Math.Max(1, subExplosionCount);

    private int BatchIntervalTicks => Math.Max(1, Mathf.CeilToInt(TotalDetonationTicks / (float)BatchCount));

    public override Vector3 ExactPosition
    {
        get
        {
            if (customStartingTicksToImpact <= 0)
            {
                return base.ExactPosition;
            }

            float progress = Mathf.Clamp01(1f - ticksToImpact / (float)customStartingTicksToImpact);
            return origin + (destination - origin) * progress + Vector3.up * def.Altitude;
        }
    }

    public void SetClusterSettings(float spreadRadius, int subExplosionCount, bool identifyFriendlies, Faction referenceFaction)
    {
        this.spreadRadius = Mathf.Max(0.1f, spreadRadius);
        this.subExplosionCount = Math.Max(1, subExplosionCount);
        identifyFriendliesEnabled = identifyFriendlies;
        this.referenceFaction = referenceFaction;
    }

    public void SetStatMultipliers(
        float damageMultiplier,
        float armorPenetrationMultiplier,
        float extraArmorPenetrationMultiplier = 1f,
        float implosionDamagePoolMultiplier = 1f
    ) =>
        SetStatOverrides(
            null,
            null,
            null,
            null,
            damageMultiplier,
            armorPenetrationMultiplier,
            extraArmorPenetrationMultiplier,
            implosionDamagePoolMultiplier
        );

    public void SetStatOverrides(
        float? damageAmountBase,
        float? armorPenetrationBase,
        float? stoppingPower,
        float? speed,
        float damageMultiplier,
        float armorPenetrationMultiplier,
        float extraArmorPenetrationMultiplier = 1f,
        float implosionDamagePoolMultiplier = 1f
    )
    {
        hasDamageAmountBaseOverride = damageAmountBase.HasValue;
        hasArmorPenetrationBaseOverride = armorPenetrationBase.HasValue;
        hasStoppingPowerOverride = stoppingPower.HasValue;
        hasSpeedOverride = speed.HasValue;
        damageAmountBaseOverride = Mathf.Max(0f, damageAmountBase ?? 0f);
        armorPenetrationBaseOverride = Mathf.Max(0f, armorPenetrationBase ?? 0f);
        stoppingPowerOverride = Mathf.Max(0f, stoppingPower ?? 0f);
        speedOverride = Mathf.Max(0f, speed ?? 0f);
        this.damageMultiplier = Mathf.Max(0f, damageMultiplier);
        this.armorPenetrationMultiplier = Mathf.Max(0f, armorPenetrationMultiplier);
    }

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
        base.Launch(launcher, origin, usedTarget, intendedTarget, hitFlags, preventFriendlyFire, equipment, targetCoverDef);
        if (hasStoppingPowerOverride)
        {
            stoppingPower = stoppingPowerOverride;
        }

        if (hasSpeedOverride && speedOverride > 0f)
        {
            float speedTilesPerTick = def.projectile.speed > 0f
                ? def.projectile.SpeedTilesPerTick * (speedOverride / def.projectile.speed)
                : speedOverride / 100f;
            ticksToImpact = Mathf.Max(1, Mathf.RoundToInt((destination - origin).Yto0().magnitude / Mathf.Max(0.0001f, speedTilesPerTick)));
            customStartingTicksToImpact = ticksToImpact;
        }
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (!clusterDetonationActive)
        {
            base.DrawAt(drawLoc, flip);
        }
    }

    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        if (landed)
        {
            return;
        }

        if (!blockedByShield && Map != null)
        {
            clusterCenter = destination.ToIntVec3();
            if (!clusterCenter.IsValid || !clusterCenter.InBounds(Map))
            {
                clusterCenter = Position;
            }

            clusterIgnoredThings = new List<Thing>();
            if (launcher != null)
            {
                clusterIgnoredThings.Add(launcher);
            }

            if (identifyFriendliesEnabled && referenceFaction != null)
            {
                int cellCount = GenRadial.NumCellsInRadius(spreadRadius + SubExplosionRadius);
                for (int i = 0; i < cellCount; i++)
                {
                    IntVec3 c = clusterCenter + GenRadial.RadialPattern[i];
                    if (!c.InBounds(Map))
                    {
                        continue;
                    }

                    List<Thing> things = c.GetThingList(Map);
                    for (int j = 0; j < things.Count; j++)
                    {
                        if (things[j] is Pawn pawn
                            && pawn.Spawned
                            && !pawn.Dead
                            && pawn.Map == Map
                            && !pawn.HostileTo(referenceFaction)
                            && !clusterIgnoredThings.Contains(pawn))
                        {
                            clusterIgnoredThings.Add(pawn);
                        }
                    }
                }
            }

            clusterIntendedTarget = hitThing;
            DamageRouter.GenerateExplosion(
                clusterCenter,
                Map,
                PrimaryExplosionRadius,
                def.projectile.damageDef,
                launcher,
                PrimaryExplosionDamage,
                PrimaryExplosionArmorPenetration,
                PrimaryExplosionArmorPenetration,
                def.projectile.soundExplode,
                weapon: equipmentDef,
                projectile: def,
                intendedTarget: hitThing,
                ignoredThings: clusterIgnoredThings
            );

            subExplosionCells = BuildSubExplosionCells(clusterCenter);
            clusterDetonationActive = subExplosionCells.Count > 0;
            clusterDetonationTicks = 0;
            nextSubExplosionIndex = 0;
        }

        landed = true;
        if (!clusterDetonationActive)
        {
            Destroy(DestroyMode.Vanish);
        }
    }

    protected override void Tick()
    {
        if (!clusterDetonationActive)
        {
            base.Tick();
            return;
        }

        if (Destroyed || Map == null)
        {
            return;
        }

        clusterDetonationTicks++;
        int dueBatch = Mathf.Clamp(clusterDetonationTicks / BatchIntervalTicks, 0, BatchCount);
        int dueCount = Mathf.Min(
            subExplosionCells?.Count ?? 0,
            Mathf.CeilToInt(dueBatch * subExplosionCount / (float)BatchCount)
        );
        while (nextSubExplosionIndex < dueCount)
        {
            IntVec3 cell = subExplosionCells[nextSubExplosionIndex++];
            if (cell.InBounds(Map))
            {
                DamageRouter.GenerateExplosion(
                    cell,
                    Map,
                    SubExplosionRadius,
                    def.projectile.damageDef,
                    launcher,
                    DamageAmount,
                    ArmorPenetration,
                    ArmorPenetration,
                    def.projectile.soundExplode,
                    weapon: equipmentDef,
                    projectile: def,
                    intendedTarget: clusterIntendedTarget,
                    ignoredThings: clusterIgnoredThings,
                    doSoundEffects: false
                );
            }
        }

        if (nextSubExplosionIndex >= (subExplosionCells?.Count ?? 0)
            || clusterDetonationTicks >= TotalDetonationTicks)
        {
            Destroy(DestroyMode.Vanish);
        }
    }

    private List<IntVec3> BuildSubExplosionCells(IntVec3 center)
    {
        List<IntVec3> cells = new(subExplosionCount);
        List<IntVec3> centerCells = new();
        int centerCellCount = GenRadial.NumCellsInRadius(CenterReservedRadius);
        for (int i = 0; i < centerCellCount; i++)
        {
            IntVec3 cell = center + GenRadial.RadialPattern[i];
            if (cell.InBounds(Map))
            {
                centerCells.Add(cell);
            }
        }

        int reservedCenterCount = Math.Min(CenterReservedSubExplosionCount, subExplosionCount);
        for (int i = 0; i < reservedCenterCount && centerCells.Count > 0; i++)
        {
            int index = Rand.Range(0, centerCells.Count);
            cells.Add(centerCells[index]);
            centerCells.RemoveAt(index);
        }

        List<IntVec3>[] sectors =
        {
            new(),
            new(),
            new(),
            new()
        };

        int cellCount = GenRadial.NumCellsInRadius(spreadRadius);
        for (int i = 0; i < cellCount; i++)
        {
            IntVec3 cell = center + GenRadial.RadialPattern[i];
            if (!cell.InBounds(Map))
            {
                continue;
            }

            IntVec3 offset = cell - center;
            int sector =
                offset.x >= 0 && offset.z >= 0 ? 0
                : offset.x < 0 && offset.z >= 0 ? 1
                : offset.x < 0 && offset.z < 0 ? 2
                : 3;
            sectors[sector].Add(cell);
        }

        int sectorExplosionCount = subExplosionCount - cells.Count;
        int basePerSector = sectorExplosionCount / sectors.Length;
        int remainder = sectorExplosionCount % sectors.Length;
        for (int sector = 0; sector < sectors.Length; sector++)
        {
            List<IntVec3> sectorCells = sectors[sector];
            int targetCount = basePerSector + (sector < remainder ? 1 : 0);
            for (int i = 0; i < targetCount && sectorCells.Count > 0; i++)
            {
                int index = Rand.Range(0, sectorCells.Count);
                cells.Add(sectorCells[index]);
                sectorCells.RemoveAt(index);
            }
        }

        cells.Shuffle();
        return cells;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref hasDamageAmountBaseOverride, "hasDamageAmountBaseOverride", false);
        Scribe_Values.Look(ref hasArmorPenetrationBaseOverride, "hasArmorPenetrationBaseOverride", false);
        Scribe_Values.Look(ref hasStoppingPowerOverride, "hasStoppingPowerOverride", false);
        Scribe_Values.Look(ref hasSpeedOverride, "hasSpeedOverride", false);
        Scribe_Values.Look(ref damageAmountBaseOverride, "damageAmountBaseOverride", 0f);
        Scribe_Values.Look(ref armorPenetrationBaseOverride, "armorPenetrationBaseOverride", 0f);
        Scribe_Values.Look(ref stoppingPowerOverride, "stoppingPowerOverride", 0f);
        Scribe_Values.Look(ref speedOverride, "speedOverride", 0f);
        Scribe_Values.Look(ref damageMultiplier, "damageMultiplier", 1f);
        Scribe_Values.Look(ref armorPenetrationMultiplier, "armorPenetrationMultiplier", 1f);
        Scribe_Values.Look(ref spreadRadius, "spreadRadius", 7f);
        Scribe_Values.Look(ref subExplosionCount, "subExplosionCount", 12);
        Scribe_Values.Look(ref identifyFriendliesEnabled, "identifyFriendliesEnabled", true);
        Scribe_References.Look(ref referenceFaction, "referenceFaction");
        Scribe_Values.Look(ref customStartingTicksToImpact, "customStartingTicksToImpact", -1);
        Scribe_Values.Look(ref clusterDetonationActive, "clusterDetonationActive", false);
        Scribe_Values.Look(ref clusterDetonationTicks, "clusterDetonationTicks", 0);
        Scribe_Values.Look(ref nextSubExplosionIndex, "nextSubExplosionIndex", 0);
        Scribe_Collections.Look(ref subExplosionCells, "subExplosionCells", LookMode.Value);
        Scribe_Collections.Look(ref clusterIgnoredThings, "clusterIgnoredThings", LookMode.Reference);
        Scribe_Values.Look(ref clusterCenter, "clusterCenter", IntVec3.Invalid);
        Scribe_References.Look(ref clusterIntendedTarget, "clusterIntendedTarget");
    }
}
