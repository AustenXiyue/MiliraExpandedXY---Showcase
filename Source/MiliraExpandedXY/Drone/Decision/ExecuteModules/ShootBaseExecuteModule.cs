using System;
using System.Collections.Generic;
using System.Globalization;
using MiliraExpandedXY;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.Tactics;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

internal sealed class ShootBaseExecuteModule : ExecuteModuleBase, IExecuteModuleTargetFilter, IExecuteModuleThingTarget, IExecuteModuleRoundCompletionStatus
{
    private const string ParamPrefix = "module.shootBase.";
    private const string SimpleParamPrefix = "module.simpleHit.";
    private const string LongbowArmorPiercingProjectileDefName = "MEXY_DroneBullet_LongbowAPIII";
    private const string LongbowArmorPiercingSensitizedProjectileDefName = "MEXY_DroneBullet_LongbowAPSpecialized";
    private const string SkyfallLongSkyArrowProjectileDefName = "MEXY_DroneBullet_SkyfallLongSkyArrow";
    private const int FacingIntentActiveTicks = 30;

    private ThingDef projectileDef;
    private string projectileDefName = "MEXY_Bullet_AnniStorm";
    private DroneProjectileUtility.SimpleShotProfile simpleProfile;
    private int shotsPerRound = 3;
    private int shotIntervalTicks = 10;
    private int shotsFiredInRound;
    private int roundTargetThingId = -1;
    private bool hasDamageAmountBaseOverride;
    private bool hasArmorPenetrationBaseOverride;
    private bool hasStoppingPowerOverride;
    private float damageAmountBaseOverride;
    private float armorPenetrationBaseOverride;
    private float stoppingPowerOverride;
    private float speedMultiplier = 1f;
    private float damageMultiplier = 1f;
    private float armorPenetrationMultiplier = 1f;
    private float accuracyMultiplier = 1f;
    private float implosionDamagePoolMultiplier = 1f;
    private float gravityTrailBudgetMultiplier = 1f;
    private bool longbowIdealTargetingEnabled = true;
    private bool longbowSensitizedEnabled;
    private bool requireAlignedToTargetBeforeFire;
    private float fireAlignmentToleranceDegrees = 10f;
    private bool isCombatEfficiencyFirepowerModule;
    private bool isSonicSuppressionModule;

    public bool LastExecutionCompletedRound { get; private set; } = true;

    public ShootBaseExecuteModule()
        : base("ShootBase") { }

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        projectileDef = null;
        projectileDefName = "MEXY_Bullet_AnniStorm";
        simpleProfile = new DroneProjectileUtility.SimpleShotProfile();
        shotsPerRound = 3;
        shotIntervalTicks = 10;
        shotsFiredInRound = 0;
        roundTargetThingId = -1;
        LastExecutionCompletedRound = true;
        hasDamageAmountBaseOverride = false;
        hasArmorPenetrationBaseOverride = false;
        hasStoppingPowerOverride = false;
        damageAmountBaseOverride = 0f;
        armorPenetrationBaseOverride = 0f;
        stoppingPowerOverride = 0f;
        speedMultiplier = 1f;
        damageMultiplier = 1f;
        armorPenetrationMultiplier = 1f;
        accuracyMultiplier = 1f;
        implosionDamagePoolMultiplier = 1f;
        gravityTrailBudgetMultiplier = 1f;
        longbowIdealTargetingEnabled = true;
        longbowSensitizedEnabled = false;
        requireAlignedToTargetBeforeFire = true;
        fireAlignmentToleranceDegrees = 10f;
        isCombatEfficiencyFirepowerModule =
            string.Equals(instance?.Id, "ShootBase", StringComparison.OrdinalIgnoreCase)
            || string.Equals(instance?.Id, "ShootBase_Rapid", StringComparison.OrdinalIgnoreCase)
            || string.Equals(instance?.Id, "ShootBase_SonicSuppression", StringComparison.OrdinalIgnoreCase)
            || string.Equals(instance?.Id, "ShootBase_LongbowAP", StringComparison.OrdinalIgnoreCase);
        isSonicSuppressionModule = string.Equals(instance?.Id, "ShootBase_SonicSuppression", StringComparison.OrdinalIgnoreCase);

        if (instance?.Config?.parameters != null)
        {
            for (int i = 0; i < instance.Config.parameters.Count; i++)
            {
                DecisionParamEntry entry = instance.Config.parameters[i];
                string key = entry?.key?.Trim();
                if (string.IsNullOrWhiteSpace(key))
                {
                    continue;
                }

                string value = entry.value?.Trim();
                if (string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                if (key.StartsWith(SimpleParamPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    switch (key.Substring(SimpleParamPrefix.Length).ToLowerInvariant())
                    {
                        case "canmiss":
                            if (bool.TryParse(value, out bool parsedCanMiss))
                            {
                                simpleProfile.canMiss = parsedCanMiss;
                            }
                            break;
                        case "basehitchance":
                            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedBaseHitChance))
                            {
                                simpleProfile.baseHitChance = Mathf.Clamp01(parsedBaseHitChance);
                            }
                            break;
                        case "forcedmissradius":
                            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedSimpleForcedMissRadius))
                            {
                                simpleProfile.forcedMissRadius = Math.Max(0f, parsedSimpleForcedMissRadius);
                            }
                            break;
                        case "forcedmissevendispersal":
                            if (bool.TryParse(value, out bool parsedSimpleForcedMissEvenDispersal))
                            {
                                simpleProfile.forcedMissEvenDispersal = parsedSimpleForcedMissEvenDispersal;
                            }
                            break;
                        case "canhitnontargetpawns":
                            if (bool.TryParse(value, out bool parsedSimpleCanHitNonTargetPawns))
                            {
                                simpleProfile.canHitNonTargetPawns = parsedSimpleCanHitNonTargetPawns;
                            }
                            break;
                        case "preventfriendlyfire":
                            if (bool.TryParse(value, out bool parsedSimplePreventFriendlyFire))
                            {
                                simpleProfile.preventFriendlyFire = parsedSimplePreventFriendlyFire;
                            }
                            break;
                    }

                    continue;
                }

                if (!key.StartsWith(ParamPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                switch (key.Substring(ParamPrefix.Length).ToLowerInvariant())
                {
                    case "projectiledef":
                        projectileDefName = value;
                        break;
                    case "damageamountbase":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDamageAmountBase))
                        {
                            hasDamageAmountBaseOverride = true;
                            damageAmountBaseOverride = Mathf.Max(0f, parsedDamageAmountBase);
                        }
                        break;
                    case "armorpenetrationbase":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedArmorPenetrationBase))
                        {
                            hasArmorPenetrationBaseOverride = true;
                            armorPenetrationBaseOverride = Mathf.Max(0f, parsedArmorPenetrationBase);
                        }
                        break;
                    case "stoppingpower":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedStoppingPower))
                        {
                            hasStoppingPowerOverride = true;
                            stoppingPowerOverride = Mathf.Max(0f, parsedStoppingPower);
                        }
                        break;
                    case "speed":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedSpeed))
                        {
                            speedMultiplier = Mathf.Max(0f, parsedSpeed);
                        }
                        break;
                    case "shotsperround":
                        if (int.TryParse(value, out int parsedShotsPerRound))
                        {
                            shotsPerRound = Math.Max(1, parsedShotsPerRound);
                        }
                        break;
                    case "shotintervalticks":
                        if (int.TryParse(value, out int parsedShotIntervalTicks))
                        {
                            shotIntervalTicks = Math.Max(1, parsedShotIntervalTicks);
                        }
                        break;
                    case "damagemultiplierpercent":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDamageMultiplier))
                        {
                            damageMultiplier = Mathf.Clamp(parsedDamageMultiplier, 50f, 200f) / 100f;
                        }
                        break;
                    case "armorpenetrationmultiplierpercent":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedArmorPenetrationMultiplier))
                        {
                            armorPenetrationMultiplier = Mathf.Clamp(parsedArmorPenetrationMultiplier, 50f, 200f) / 100f;
                        }
                        break;
                    case "accuracymultiplierpercent":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedAccuracyMultiplier))
                        {
                            accuracyMultiplier = Mathf.Clamp(parsedAccuracyMultiplier, 75f, 150f) / 100f;
                        }
                        break;
                    case "implosiondamagepoolmultiplierpercent":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedImplosionDamagePoolMultiplier))
                        {
                            implosionDamagePoolMultiplier = Mathf.Clamp(parsedImplosionDamagePoolMultiplier, 50f, 150f) / 100f;
                        }
                        break;
                    case "gravitytrailbudgetmultiplierpercent":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedGravityTrailBudgetMultiplier))
                        {
                            gravityTrailBudgetMultiplier = Mathf.Clamp(parsedGravityTrailBudgetMultiplier, 50f, 150f) / 100f;
                        }
                        break;
                    case "longbowidealtargetingenabled":
                        if (bool.TryParse(value, out bool parsedLongbowIdealTargetingEnabled))
                        {
                            longbowIdealTargetingEnabled = parsedLongbowIdealTargetingEnabled;
                        }
                        break;
                    case "longbowsensitizedenabled":
                        if (bool.TryParse(value, out bool parsedLongbowSensitizedEnabled))
                        {
                            longbowSensitizedEnabled = parsedLongbowSensitizedEnabled;
                        }
                        break;
                    case "requirealignedtotargetbeforefire":
                        if (bool.TryParse(value, out bool parsedRequireAligned))
                        {
                            requireAlignedToTargetBeforeFire = parsedRequireAligned;
                        }
                        break;
                    case "firealignmenttolerancedegrees":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedFireAlignmentTolerance))
                        {
                            fireAlignmentToleranceDegrees = Math.Max(0f, parsedFireAlignmentTolerance);
                        }
                        break;
                }
            }
        }

        if (simpleProfile != null)
        {
            simpleProfile.baseHitChance = DroneProjectileUtility.ApplyDiminishingHitChanceMultiplier(simpleProfile.baseHitChance, accuracyMultiplier);
        }

        if (longbowSensitizedEnabled
            && string.Equals(projectileDefName, LongbowArmorPiercingProjectileDefName, StringComparison.OrdinalIgnoreCase))
        {
            projectileDefName = LongbowArmorPiercingSensitizedProjectileDefName;
        }

        projectileDef = DefDatabase<ThingDef>.GetNamedSilentFail(projectileDefName) ?? ThingDef.Named("MEXY_Bullet_AnniStorm");
        if (projectileDef?.projectile?.damageDef?.workerClass == typeof(LongbowArmorPiercing_DamageWorker_AddInjury))
        {
            shotsPerRound = 1;
            damageMultiplier = 1f;
        }
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        if (rows == null)
        {
            return;
        }

        string Resolve(string key, string fallback) =>
            context?.ResolveParamValue?.Invoke(key, fallback) ?? fallback;
        string ResolveInitial(string key, string fallback) =>
            context?.ResolveInitialParamValue?.Invoke(key, fallback) ?? fallback;
        string ResolveDefault(string key, string fallback) =>
            context?.ResolveDefaultParamValue?.Invoke(key, fallback) ?? fallback;

        string projectileDefName = Resolve("module.shootBase.projectileDef", "MEXY_Bullet_AnniStorm");
        ThingDef projectileDef = DefDatabase<ThingDef>.GetNamedSilentFail(projectileDefName);
        ProjectileProperties projectile = projectileDef?.projectile;
        bool isSkyfallLongSkyArrow = string.Equals(projectileDefName, SkyfallLongSkyArrowProjectileDefName, StringComparison.OrdinalIgnoreCase);
        bool isLongbowArmorPiercing = projectile?.damageDef?.workerClass == typeof(LongbowArmorPiercing_DamageWorker_AddInjury);
        bool isCombatEfficiencyFirepowerModule =
            string.Equals(context?.ModuleId, "ShootBase", StringComparison.OrdinalIgnoreCase)
            || string.Equals(context?.ModuleId, "ShootBase_Rapid", StringComparison.OrdinalIgnoreCase)
            || string.Equals(context?.ModuleId, "ShootBase_SonicSuppression", StringComparison.OrdinalIgnoreCase)
            || string.Equals(context?.ModuleId, "ShootBase_LongbowAP", StringComparison.OrdinalIgnoreCase);
        bool isSonicSuppressionModule = string.Equals(context?.ModuleId, "ShootBase_SonicSuppression", StringComparison.OrdinalIgnoreCase);
        float combatEfficiency = isCombatEfficiencyFirepowerModule
            ? Mathf.Max(0f, context?.CombatEfficiency ?? 1f)
            : 1f;
        const string damageAmountBaseKey = "module.shootBase.damageAmountBase";
        const string armorPenetrationBaseKey = "module.shootBase.armorPenetrationBase";
        const string damageMultiplierKey = "module.shootBase.damageMultiplierPercent";
        const string armorPenetrationMultiplierKey = "module.shootBase.armorPenetrationMultiplierPercent";
        const string accuracyMultiplierKey = "module.shootBase.accuracyMultiplierPercent";
        const string implosionDamagePoolMultiplierKey = "module.shootBase.implosionDamagePoolMultiplierPercent";
        const string gravityTrailBudgetMultiplierKey = "module.shootBase.gravityTrailBudgetMultiplierPercent";
        bool editorLongbowSensitizedEnabled = bool.TryParse(
            Resolve("module.shootBase.longbowSensitizedEnabled", bool.FalseString),
            out bool parsedLongbowSensitizedEnabled
        ) && parsedLongbowSensitizedEnabled;
        if (editorLongbowSensitizedEnabled
            && string.Equals(projectileDefName, LongbowArmorPiercingProjectileDefName, StringComparison.OrdinalIgnoreCase))
        {
            projectileDef = DefDatabase<ThingDef>.GetNamedSilentFail(LongbowArmorPiercingSensitizedProjectileDefName);
            projectile = projectileDef?.projectile;
            isLongbowArmorPiercing = projectile?.damageDef?.workerClass == typeof(LongbowArmorPiercing_DamageWorker_AddInjury);
        }

        float damageMultiplier = isLongbowArmorPiercing
            ? 1f
            : ResolvePercentMultiplier(Resolve(damageMultiplierKey, "100"), 100f, 50f, 200f);
        float initialDamageMultiplier = isLongbowArmorPiercing
            ? 1f
            : ResolvePercentMultiplier(ResolveInitial(damageMultiplierKey, "100"), 100f, 50f, 200f);
        float defaultDamageMultiplier = isLongbowArmorPiercing
            ? 1f
            : ResolvePercentMultiplier(ResolveDefault(damageMultiplierKey, "100"), 100f, 50f, 200f);
        float armorPenetrationMultiplier = ResolvePercentMultiplier(Resolve(armorPenetrationMultiplierKey, "100"), 100f, 50f, 200f);
        float initialArmorPenetrationMultiplier = ResolvePercentMultiplier(ResolveInitial(armorPenetrationMultiplierKey, "100"), 100f, 50f, 200f);
        float defaultArmorPenetrationMultiplier = ResolvePercentMultiplier(ResolveDefault(armorPenetrationMultiplierKey, "100"), 100f, 50f, 200f);
        float accuracyMultiplier = ResolvePercentMultiplier(Resolve(accuracyMultiplierKey, "100"), 100f, 75f, 150f);
        float initialAccuracyMultiplier = ResolvePercentMultiplier(ResolveInitial(accuracyMultiplierKey, "100"), 100f, 75f, 150f);
        float defaultAccuracyMultiplier = ResolvePercentMultiplier(ResolveDefault(accuracyMultiplierKey, "100"), 100f, 75f, 150f);
        float implosionDamagePoolMultiplier = ResolvePercentMultiplier(Resolve(implosionDamagePoolMultiplierKey, "100"), 100f, 50f, 150f);
        float initialImplosionDamagePoolMultiplier = ResolvePercentMultiplier(ResolveInitial(implosionDamagePoolMultiplierKey, "100"), 100f, 50f, 150f);
        float defaultImplosionDamagePoolMultiplier = ResolvePercentMultiplier(ResolveDefault(implosionDamagePoolMultiplierKey, "100"), 100f, 50f, 150f);
        float gravityTrailBudgetMultiplier = ResolvePercentMultiplier(Resolve(gravityTrailBudgetMultiplierKey, "100"), 100f, 50f, 150f);
        float initialGravityTrailBudgetMultiplier = ResolvePercentMultiplier(ResolveInitial(gravityTrailBudgetMultiplierKey, "100"), 100f, 50f, 150f);
        float defaultGravityTrailBudgetMultiplier = ResolvePercentMultiplier(ResolveDefault(gravityTrailBudgetMultiplierKey, "100"), 100f, 50f, 150f);

        if (!isSonicSuppressionModule)
        {
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditor_Info_DamageType_Label",
                description = "MEXY_DroneEditor_Info_DamageType_Description",
                value = projectile?.damageDef?.LabelCap.ToString() ?? "-"
            });
        }

        float effectiveDamage = 0f;
        float initialEffectiveDamage = 0f;
        float defaultEffectiveDamage = 0f;
        float moduleEffectiveDamage = 0f;
        float effectiveArmorPenetration = 0f;
        float initialEffectiveArmorPenetration = 0f;
        float defaultEffectiveArmorPenetration = 0f;
        if (projectile != null)
        {
            float xmlDamage = projectile.GetDamageAmount(null);
            float rawDamage = ResolveFloat(Resolve(damageAmountBaseKey, xmlDamage.ToString(CultureInfo.InvariantCulture)), xmlDamage, 0f, 999999f);
            float initialRawDamage = ResolveFloat(ResolveInitial(damageAmountBaseKey, xmlDamage.ToString(CultureInfo.InvariantCulture)), xmlDamage, 0f, 999999f);
            float defaultRawDamage = ResolveFloat(ResolveDefault(damageAmountBaseKey, xmlDamage.ToString(CultureInfo.InvariantCulture)), xmlDamage, 0f, 999999f);
            effectiveDamage = Mathf.Max(0f, rawDamage * damageMultiplier * combatEfficiency);
            initialEffectiveDamage = Mathf.Max(0f, initialRawDamage * initialDamageMultiplier * combatEfficiency);
            defaultEffectiveDamage = Mathf.Max(0f, defaultRawDamage * defaultDamageMultiplier * combatEfficiency);
            moduleEffectiveDamage = Mathf.Max(0f, rawDamage * damageMultiplier);
            float xmlArmorPenetration = Mathf.Max(0f, projectile.GetArmorPenetration(null));
            float rawArmorPenetration = ResolveFloat(Resolve(armorPenetrationBaseKey, xmlArmorPenetration.ToString(CultureInfo.InvariantCulture)), xmlArmorPenetration, 0f, 999999f);
            float initialRawArmorPenetration = ResolveFloat(ResolveInitial(armorPenetrationBaseKey, xmlArmorPenetration.ToString(CultureInfo.InvariantCulture)), xmlArmorPenetration, 0f, 999999f);
            float defaultRawArmorPenetration = ResolveFloat(ResolveDefault(armorPenetrationBaseKey, xmlArmorPenetration.ToString(CultureInfo.InvariantCulture)), xmlArmorPenetration, 0f, 999999f);
            effectiveArmorPenetration = Mathf.Max(0f, rawArmorPenetration * armorPenetrationMultiplier);
            initialEffectiveArmorPenetration = Mathf.Max(0f, initialRawArmorPenetration * initialArmorPenetrationMultiplier);
            defaultEffectiveArmorPenetration = Mathf.Max(0f, defaultRawArmorPenetration * defaultArmorPenetrationMultiplier);
            if (!isLongbowArmorPiercing && !isSonicSuppressionModule && !isSkyfallLongSkyArrow)
            {
                rows.Add(new ExecuteModuleEditorInfoRow
                {
                    label = "MEXY_DroneEditor_Info_Damage_Label",
                    description = "MEXY_DroneEditor_Info_Damage_Description",
                    value = FormatEffectiveRaw(effectiveDamage, moduleEffectiveDamage),
                    valueForColor = effectiveDamage,
                    initialValueForColor = initialEffectiveDamage,
                    defaultValueForColor = defaultEffectiveDamage,
                    invertColorDirection = true
                });
            }
            if (!isSonicSuppressionModule && !isSkyfallLongSkyArrow)
            {
                rows.Add(new ExecuteModuleEditorInfoRow
                {
                    label = "MEXY_DroneEditor_Info_Penetration_Label",
                    description = "MEXY_DroneEditor_Info_Penetration_Description",
                    value = FormatEffectiveRawPercent(effectiveArmorPenetration, defaultEffectiveArmorPenetration),
                    valueForColor = effectiveArmorPenetration,
                    initialValueForColor = initialEffectiveArmorPenetration,
                    defaultValueForColor = defaultEffectiveArmorPenetration,
                    invertColorDirection = true
                });
            }
            if (isLongbowArmorPiercing)
            {
                LongbowArmorPiercingDamage_ModExtension longbowExt =
                    projectile.damageDef.GetModExtension<LongbowArmorPiercingDamage_ModExtension>();
                float implosionDamagePoolBase = Mathf.Max(0f, longbowExt?.idealExtraDamagePoolBase ?? 150f);
                bool fixedImplosionDamagePoolBase = implosionDamagePoolBase > 0f;
                float implosionDamagePoolCombatMultiplier = fixedImplosionDamagePoolBase ? combatEfficiency : 1f;
                float fallbackImplosionDamagePoolMultiplier = Mathf.Max(0f, longbowExt?.idealExtraDamagePoolMultiplier ?? 1.35f);
                float effectiveImplosionDamagePoolBase = fixedImplosionDamagePoolBase
                    ? implosionDamagePoolBase
                    : effectiveDamage * fallbackImplosionDamagePoolMultiplier;
                float initialImplosionDamagePoolBase = fixedImplosionDamagePoolBase
                    ? implosionDamagePoolBase
                    : initialEffectiveDamage * fallbackImplosionDamagePoolMultiplier;
                float defaultImplosionDamagePoolBase = fixedImplosionDamagePoolBase
                    ? implosionDamagePoolBase
                    : defaultEffectiveDamage * fallbackImplosionDamagePoolMultiplier;

                float effectiveImplosionDamagePool = effectiveImplosionDamagePoolBase * implosionDamagePoolMultiplier * implosionDamagePoolCombatMultiplier;
                float initialImplosionDamagePool = initialImplosionDamagePoolBase * initialImplosionDamagePoolMultiplier * implosionDamagePoolCombatMultiplier;
                float defaultImplosionDamagePool = defaultImplosionDamagePoolBase * defaultImplosionDamagePoolMultiplier * implosionDamagePoolCombatMultiplier;
                float originalImplosionDamagePool = (fixedImplosionDamagePoolBase
                    ? implosionDamagePoolBase
                    : moduleEffectiveDamage * fallbackImplosionDamagePoolMultiplier)
                    * implosionDamagePoolMultiplier;
                float noPierceThreshold = effectiveArmorPenetration * 1.5f;
                float initialNoPierceThreshold = initialEffectiveArmorPenetration * 1.5f;
                float defaultNoPierceThreshold = defaultEffectiveArmorPenetration * 1.5f;
                rows.Add(new ExecuteModuleEditorInfoRow
                {
                    label = "MEXY_DroneEditor_Info_ImplosionDamagePool_Label",
                    value = FormatEffectiveRaw(effectiveImplosionDamagePool, originalImplosionDamagePool),
                    valueForColor = effectiveImplosionDamagePool,
                    initialValueForColor = initialImplosionDamagePool,
                    defaultValueForColor = defaultImplosionDamagePool,
                    invertColorDirection = true
                });
                rows.Add(new ExecuteModuleEditorInfoRow
                {
                    label = "MEXY_DroneEditor_Info_NoPierceThreshold_Label",
                    value = "> " + noPierceThreshold.ToString("0.###", CultureInfo.InvariantCulture),
                    valueForColor = noPierceThreshold,
                    initialValueForColor = initialNoPierceThreshold,
                    defaultValueForColor = defaultNoPierceThreshold,
                    invertColorDirection = true
                });
                bool overpenetrationEnabled = !editorLongbowSensitizedEnabled && (longbowExt?.enableOverpenetration ?? true);
                if (overpenetrationEnabled)
                {
                    float overpenetrationThreshold = effectiveArmorPenetration * 0.5f;
                    float initialOverpenetrationThreshold = initialEffectiveArmorPenetration * 0.5f;
                    float defaultOverpenetrationThreshold = defaultEffectiveArmorPenetration * 0.5f;
                    rows.Add(new ExecuteModuleEditorInfoRow
                    {
                        label = "MEXY_DroneEditor_Info_OverpenetrationThreshold_Label",
                        value = "<= " + overpenetrationThreshold.ToString("0.###", CultureInfo.InvariantCulture),
                        valueForColor = overpenetrationThreshold,
                        initialValueForColor = initialOverpenetrationThreshold,
                        defaultValueForColor = defaultOverpenetrationThreshold
                    });
                }
                else
                {
                    rows.Add(new ExecuteModuleEditorInfoRow
                    {
                        label = "MEXY_DroneEditor_Info_OverpenetrationThreshold_Label",
                        value = "MEXY_DroneEditor_Info_Disabled".Translate().ToString()
                    });
                }
            }
            if (projectileDef?.thingClass != null
                && typeof(GravityWellTrailProjectile).IsAssignableFrom(projectileDef.thingClass))
            {
                CustomProjectile_ModExtension ext = projectileDef.GetModExtension<CustomProjectile_ModExtension>();
                float programmedMultiplier = ext?.gravityTrailProgrammedSingleHit == true
                    ? Mathf.Max(0f, ext.gravityTrailProgrammedDamagePoolMultiplier)
                    : 1f;
                float baseBudget = Mathf.Max(0f, ext?.gravityTrailPenetrationBudget ?? 0f);
                float effectiveBudget = baseBudget * programmedMultiplier * gravityTrailBudgetMultiplier;
                float initialEffectiveBudget = baseBudget * programmedMultiplier * initialGravityTrailBudgetMultiplier;
                float defaultEffectiveBudget = baseBudget * programmedMultiplier * defaultGravityTrailBudgetMultiplier;
                rows.Add(new ExecuteModuleEditorInfoRow
                {
                    label = "MEXY_DroneEditor_Info_GravityTrailPool_Label",
                    value = FormatEffectiveRaw(effectiveBudget, defaultEffectiveBudget),
                    valueForColor = effectiveBudget,
                    initialValueForColor = initialEffectiveBudget,
                    defaultValueForColor = defaultEffectiveBudget,
                    invertColorDirection = true
                });
            }
        }
        else if (!isLongbowArmorPiercing)
        {
            rows.Add(new ExecuteModuleEditorInfoRow { label = "MEXY_DroneEditor_Info_Damage_Label", description = "MEXY_DroneEditor_Info_Damage_Description", value = "-" });
            rows.Add(new ExecuteModuleEditorInfoRow { label = "MEXY_DroneEditor_Info_Penetration_Label", description = "MEXY_DroneEditor_Info_Penetration_Description", value = "-" });
        }

        int shotsPerRound = ResolveEditorShotsPerRound(Resolve);
        int initialShotsPerRound = ResolveEditorShotsPerRound(ResolveInitial);
        int defaultShotsPerRound = ResolveEditorShotsPerRound(ResolveDefault);
        const string shotIntervalKey = "module.shootBase.shotIntervalTicks";
        int shotIntervalTicks = ResolveInt(Resolve(shotIntervalKey, "10"), 10, 1, 999999);
        int initialShotIntervalTicks = ResolveInt(ResolveInitial(shotIntervalKey, "10"), 10, 1, 999999);
        int defaultShotIntervalTicks = ResolveInt(ResolveDefault(shotIntervalKey, "10"), 10, 1, 999999);
        int cooldownTicks = ResolveInt(Resolve("module.cooldownTicks", "18"), 18, 0, 999999);
        int initialCooldownTicks = ResolveInt(ResolveInitial("module.cooldownTicks", "18"), 18, 0, 999999);
        int defaultCooldownTicks = ResolveInt(ResolveDefault("module.cooldownTicks", "18"), 18, 0, 999999);
        if (!isLongbowArmorPiercing)
        {
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditor_Info_ShotsPerRound_Label",
                description = "MEXY_DroneEditor_Info_ShotsPerRound_Description",
                value = shotsPerRound.ToString(),
                valueForColor = shotsPerRound,
                initialValueForColor = initialShotsPerRound,
                defaultValueForColor = defaultShotsPerRound,
                invertColorDirection = true
            });
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditor_Info_ShotInterval_Label",
                description = "MEXY_DroneEditor_Info_ShotInterval_Description",
                value = FormatTicks(context, shotIntervalTicks),
                valueForColor = shotIntervalTicks,
                initialValueForColor = initialShotIntervalTicks,
                defaultValueForColor = defaultShotIntervalTicks
            });
        }
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_Cooldown_Label",
            description = "MEXY_DroneEditor_Info_Cooldown_Description",
            value = FormatTicks(context, cooldownTicks),
            valueForColor = cooldownTicks,
            initialValueForColor = initialCooldownTicks,
            defaultValueForColor = defaultCooldownTicks
        });

        DroneProjectileUtility.SimpleShotProfile defaultSimpleProfile = new();
        float dpsHitChance = 1f;
        float initialDpsHitChance = 1f;
        float defaultDpsHitChance = 1f;
        float fallbackBaseHitChance = defaultSimpleProfile.baseHitChance;
        string fallbackBaseHitChanceText = fallbackBaseHitChance.ToString(CultureInfo.InvariantCulture);
        string fallbackCanMiss = defaultSimpleProfile.canMiss ? "true" : "false";
        bool canMiss = bool.TryParse(Resolve("module.simpleHit.canMiss", fallbackCanMiss), out bool parsedCanMiss)
            ? parsedCanMiss
            : defaultSimpleProfile.canMiss;
        bool initialCanMiss = bool.TryParse(ResolveInitial("module.simpleHit.canMiss", fallbackCanMiss), out bool parsedInitialCanMiss)
            ? parsedInitialCanMiss
            : defaultSimpleProfile.canMiss;
        bool defaultCanMiss = bool.TryParse(ResolveDefault("module.simpleHit.canMiss", fallbackCanMiss), out bool parsedDefaultCanMiss)
            ? parsedDefaultCanMiss
            : defaultSimpleProfile.canMiss;
        float baseHitChance = ResolveFloat(Resolve("module.simpleHit.baseHitChance", fallbackBaseHitChanceText), fallbackBaseHitChance, 0f, 1f);
        float initialBaseHitChance = ResolveFloat(ResolveInitial("module.simpleHit.baseHitChance", fallbackBaseHitChanceText), fallbackBaseHitChance, 0f, 1f);
        float defaultBaseHitChance = ResolveFloat(ResolveDefault("module.simpleHit.baseHitChance", fallbackBaseHitChanceText), fallbackBaseHitChance, 0f, 1f);
        float effectiveHitChance = canMiss ? DroneProjectileUtility.ApplyDiminishingHitChanceMultiplier(baseHitChance, accuracyMultiplier) : 1f;
        float initialEffectiveHitChance = initialCanMiss ? DroneProjectileUtility.ApplyDiminishingHitChanceMultiplier(initialBaseHitChance, initialAccuracyMultiplier) : 1f;
        float defaultEffectiveHitChance = defaultCanMiss ? DroneProjectileUtility.ApplyDiminishingHitChanceMultiplier(defaultBaseHitChance, defaultAccuracyMultiplier) : 1f;
        dpsHitChance = effectiveHitChance;
        initialDpsHitChance = initialEffectiveHitChance;
        defaultDpsHitChance = defaultEffectiveHitChance;
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_HitChance_Label",
            description = "MEXY_DroneEditor_Info_HitChance_Description",
            value = canMiss ? FormatEffectiveRawPercent(effectiveHitChance, baseHitChance) : "MEXY_DroneEditor_Info_NeverMisses".Translate().ToString(),
            valueForColor = effectiveHitChance,
            initialValueForColor = initialEffectiveHitChance,
            defaultValueForColor = defaultEffectiveHitChance,
            invertColorDirection = true
        });

        if (isSonicSuppressionModule)
        {
            float directSeverity = 0.25f * combatEfficiency;
            float trailSeverity = 0.10f * combatEfficiency;
            string directText = "MEXY_DroneEditor_Info_SonicSuppression_Direct".Translate().ToString();
            string trailText = "MEXY_DroneEditor_Info_SonicSuppression_Trail".Translate().ToString();
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditor_Info_SonicSuppression_HediffSeverity_Label",
                description = "MEXY_DroneEditor_Info_SonicSuppression_HediffSeverity_Description",
                value = FormatEffectiveRawPercent(directSeverity, 0.25f)
                    + " "
                    + directText
                    + " / "
                    + FormatEffectiveRawPercent(trailSeverity, 0.10f)
                    + " "
                    + trailText,
                valueForColor = directSeverity,
                initialValueForColor = directSeverity,
                defaultValueForColor = directSeverity,
                invertColorDirection = true
            });
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditor_Info_SonicSuppression_PsyfocusReduction_Label",
                description = "MEXY_DroneEditor_Info_SonicSuppression_PsyfocusReduction_Description",
                value = "5%-10% "
                    + directText
                    + " / 1.67%-3.33% "
                    + trailText
            });
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditor_Info_SonicSuppression_EntropyGain_Label",
                description = "MEXY_DroneEditor_Info_SonicSuppression_EntropyGain_Description",
                value = "10%-20% "
                    + directText
                    + " / 3.33%-6.67% "
                    + trailText
            });
        }

        if (projectile != null && !isLongbowArmorPiercing && !isSonicSuppressionModule && !isSkyfallLongSkyArrow)
        {
            float roundTicks = Mathf.Max(1, cooldownTicks + Mathf.Max(0, shotsPerRound - 1) * shotIntervalTicks);
            float initialRoundTicks = Mathf.Max(1, initialCooldownTicks + Mathf.Max(0, initialShotsPerRound - 1) * initialShotIntervalTicks);
            float defaultRoundTicks = Mathf.Max(1, defaultCooldownTicks + Mathf.Max(0, defaultShotsPerRound - 1) * defaultShotIntervalTicks);
            float estimatedDps = effectiveDamage * shotsPerRound * dpsHitChance * 60f / roundTicks;
            float initialEstimatedDps = initialEffectiveDamage * initialShotsPerRound * initialDpsHitChance * 60f / initialRoundTicks;
            float defaultEstimatedDps = defaultEffectiveDamage * defaultShotsPerRound * defaultDpsHitChance * 60f / defaultRoundTicks;
            float moduleEstimatedDps = moduleEffectiveDamage * shotsPerRound * dpsHitChance * 60f / roundTicks;
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditor_Info_EstimatedDps_Label",
                description = "MEXY_DroneEditor_Info_EstimatedDps_Description",
                value = FormatEffectiveRaw(estimatedDps, moduleEstimatedDps),
                valueForColor = estimatedDps,
                initialValueForColor = initialEstimatedDps,
                defaultValueForColor = defaultEstimatedDps,
                invertColorDirection = true
            });
        }
        else if (!isLongbowArmorPiercing && !isSonicSuppressionModule && !isSkyfallLongSkyArrow)
        {
            rows.Add(new ExecuteModuleEditorInfoRow { label = "MEXY_DroneEditor_Info_EstimatedDps_Label", description = "MEXY_DroneEditor_Info_EstimatedDps_Description", value = "-" });
        }

    }

    private static int ResolveEditorShotsPerRound(Func<string, string, string> resolve)
    {
        string value = resolve("module.shootBase.shotsPerRound", null);
        if (int.TryParse(value, out int parsedShotsPerRound))
        {
            return Math.Max(1, parsedShotsPerRound);
        }

        return 3;
    }

    private static int ResolveInt(string raw, int fallback, int min, int max) =>
        int.TryParse(raw, out int parsed)
            ? Mathf.Clamp(parsed, min, max)
            : fallback;

    private static float ResolveFloat(string raw, float fallback, float min, float max) =>
        TryParseFloat(raw, out float parsed)
            ? Mathf.Clamp(parsed, min, max)
            : fallback;

    private static float ResolvePercentMultiplier(string raw, float fallbackPercent, float minPercent, float maxPercent) =>
        ResolveFloat(raw, fallbackPercent, minPercent, maxPercent) / 100f;

    private static bool TryParseFloat(string raw, out float value)
    {
        if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        return float.TryParse(raw, out value);
    }

    private static string FormatEffectiveRaw(float effectiveValue, float baselineValue)
    {
        string effectiveText = effectiveValue.ToString("0.##", CultureInfo.InvariantCulture);
        if (Mathf.Approximately(effectiveValue, baselineValue))
        {
            return effectiveText;
        }

        return effectiveText + " (" + baselineValue.ToString("0.##", CultureInfo.InvariantCulture) + ")";
    }

    private static string FormatEffectiveRawPercent(float effectiveValue, float baselineValue)
    {
        string effectiveText = FormatPercent(effectiveValue);
        if (Mathf.Approximately(effectiveValue, baselineValue))
        {
            return effectiveText;
        }

        return effectiveText + " (" + FormatPercent(baselineValue) + ")";
    }

    private static string FormatPercent(float value) =>
        (value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";

    private static string FormatTicks(ExecuteModuleEditorInfoContext context, int ticks) =>
        context?.FormatTicks?.Invoke(ticks) ?? ticks.ToString() + "t";

    public override void ResetExecutionState()
    {
        base.ResetExecutionState();
        shotsFiredInRound = 0;
        roundTargetThingId = -1;
        LastExecutionCompletedRound = true;
    }

    public bool AllowsTargetCandidate(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec)
    {
        if (isSonicSuppressionModule)
        {
            if (target == null)
            {
                return false;
            }

            SonicSuppressionTargetingSettings settings = SonicSuppressionTargetingSettings.FromSpec(spec);
            return (!settings.RequirePsylink || target.GetPsylinkLevel() >= 1)
                && SonicSuppressionTargetingUtility.GetSonicSuppressionSeverity(target) < settings.SmartSeverityThreshold;
        }

        ProjectileProperties projectile = projectileDef?.projectile;
        if (target == null
            || !longbowIdealTargetingEnabled
            || projectile?.damageDef?.workerClass != typeof(LongbowArmorPiercing_DamageWorker_AddInjury))
        {
            return true;
        }

        float effectiveArmorPenetration = Mathf.Max(
            0f,
            (hasArmorPenetrationBaseOverride
                ? armorPenetrationBaseOverride
                : projectile.GetArmorPenetration(null))
            * armorPenetrationMultiplier
        );
        return LongbowArmorPiercingUtility.IsIdealLongbowTarget(
            target,
            projectileDef,
            out _,
            out _,
            effectiveArmorPenetration
        );
    }

    public override bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    )
    {
        return TryExecuteThingTarget(context, drone, caster, target, spec);
    }

    public bool CanExecuteThingTarget(DroneRuntimeContext context, Thing target, DecisionUnitSpec spec = null)
    {
        return CanExecuteHostileThingTarget(context, target, spec);
    }

    public bool TryExecuteThingTarget(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Thing target,
        DecisionUnitSpec spec = null
    )
    {
        LastExecutionCompletedRound = false;
        if (!CanExecuteThingTarget(context, target, spec))
        {
            return false;
        }

        if (requireAlignedToTargetBeforeFire)
        {
            context.SetCombatFacingIntentWorldPos(target.DrawPos, context.CurrentTick() + FacingIntentActiveTicks, true);
        }

        int targetThingId = target.thingIDNumber;
        if (shotsFiredInRound > 0 && roundTargetThingId != targetThingId)
        {
            shotsFiredInRound = 0;
        }

        float combatEfficiency = isCombatEfficiencyFirepowerModule
            ? Mathf.Max(0f, drone?.TryGetComp<Comp_DemoDroneRuntime>()?.CombatEfficiency ?? 1f)
            : 1f;
        float effectiveDamageMultiplier = damageMultiplier * combatEfficiency;
        bool isLongbowArmorPiercing = projectileDef?.projectile?.damageDef?.workerClass == typeof(LongbowArmorPiercing_DamageWorker_AddInjury);
        LongbowArmorPiercingDamage_ModExtension longbowExt =
            projectileDef?.projectile?.damageDef?.GetModExtension<LongbowArmorPiercingDamage_ModExtension>();
        float effectiveImplosionDamagePoolMultiplier = implosionDamagePoolMultiplier
            * (isLongbowArmorPiercing && (longbowExt?.idealExtraDamagePoolBase ?? 150f) > 0f ? combatEfficiency : 1f);
        CustomProjectile_ModExtension projectileExtension = projectileDef?.GetModExtension<CustomProjectile_ModExtension>();
        float? speedForShot = ResolveProjectileSpeed(projectileExtension);
        float drawScaleForShot = projectileExtension?.scaleDrawSizeWithDamageMultiplier == true
            ? ComputeProjectileSizeScale(damageMultiplier)
            : 1f;

        if (!DroneProjectileUtility.TryLaunchAtTarget(
                context,
                drone,
                caster,
                target,
                projectileDef,
                simpleProfile,
                requireAlignedToTargetBeforeFire,
                fireAlignmentToleranceDegrees,
                projectile =>
                {
                    if (projectile is IDroneProjectileStatOverride statOverrideProjectile)
                    {
                        statOverrideProjectile.SetStatOverrides(
                            hasDamageAmountBaseOverride ? (float?)damageAmountBaseOverride : null,
                            hasArmorPenetrationBaseOverride ? (float?)armorPenetrationBaseOverride : null,
                            hasStoppingPowerOverride ? (float?)stoppingPowerOverride : null,
                            speedForShot,
                            effectiveDamageMultiplier,
                            armorPenetrationMultiplier,
                            implosionDamagePoolMultiplier: effectiveImplosionDamagePoolMultiplier
                        );
                    }
                    else if (projectile is IDroneProjectileStatMultiplier scaledProjectile)
                    {
                        scaledProjectile.SetStatMultipliers(
                            effectiveDamageMultiplier,
                            armorPenetrationMultiplier,
                            implosionDamagePoolMultiplier: effectiveImplosionDamagePoolMultiplier
                        );
                    }

                    if (isSonicSuppressionModule && projectile is SonicSuppressionDroneBullet sonicProjectile)
                    {
                        sonicProjectile.SetSuppressionSeverityMultiplier(combatEfficiency);
                    }

                    if (projectile is IDroneProjectileDrawScale drawScaleProjectile)
                    {
                        drawScaleProjectile.SetDrawScaleMultiplier(drawScaleForShot);
                    }

                    if (projectile is IDroneGravityTrailBudgetMultiplier gravityTrailProjectile)
                    {
                        gravityTrailProjectile.SetGravityTrailBudgetMultiplier(gravityTrailBudgetMultiplier);
                    }
                }
            ))
        {
            return false;
        }

        DroneCarrierUtility.ConsumeExecuteModuleEnergy(context, drone, Instance?.Config, spec);
        roundTargetThingId = targetThingId;
        shotsFiredInRound++;

        int ticksGame = Find.TickManager?.TicksGame ?? 0;
        if (shotsFiredInRound >= shotsPerRound)
        {
            LastExecutionCompletedRound = true;
            shotsFiredInRound = 0;
            roundTargetThingId = -1;
            ArmCooldown();
        }
        else if (Instance != null)
        {
            Instance.NextExecuteTick = ticksGame + shotIntervalTicks;
        }

        return true;
    }

    private float? ResolveProjectileSpeed(CustomProjectile_ModExtension projectileExtension)
    {
        float baseSpeed = projectileDef?.projectile?.speed ?? 0f;
        if (baseSpeed <= 0f)
        {
            return null;
        }

        float speed = baseSpeed * speedMultiplier;
        return projectileExtension?.scaleSpeedWithArmorPenetrationMultiplier == true
            ? speed * ComputeProjectileSpeedScale(armorPenetrationMultiplier)
            : speed;
    }

    private static float ComputeProjectileSizeScale(float damageMultiplier) =>
        damageMultiplier <= 1f
            ? 1f
            : (float)DiminishingUtility.Compute(damageMultiplier, 1.0, 1.0, 2.0);

    private static float ComputeProjectileSpeedScale(float armorPenetrationMultiplier) =>
        armorPenetrationMultiplier <= 1f
            ? 1f
            : (float)DiminishingUtility.Compute(armorPenetrationMultiplier, 1.0, 0.4, 2.0);
}

internal sealed class PrecisionDoubleTapExecuteModule : ExecuteModuleBase
{
    private const string ShootParamPrefix = "module.shootBase.";
    private const string DoubleTapParamPrefix = "module.precisionDoubleTap.";
    private const int ImpactTimeoutTicks = 180;
    private const int SecondShotDelayTicks = 30;
    private const string LegacyPrecisionProjectileDefName = "MEXY_DroneBullet_Precision";
    private const string PrecisionCalibrationProjectileDefName = "MEXY_DroneBullet_Precision_Calibration";
    private const string PrecisionRailProjectileDefName = "MEXY_DroneBullet_Precision_Rail";

    private ThingDef projectileDef;
    private ThingDef secondShotProjectileDef;
    private string projectileDefName = "MEXY_DroneBullet_Base";
    private string secondShotProjectileDefName;
    private bool hasStoppingPowerOverride;
    private float stoppingPowerOverride;
    private float speedMultiplier = 1f;
    private float damageMultiplier = 1f;
    private float armorPenetrationMultiplier = 1f;
    private float firstShotDamageAmountBase = 2f;
    private float firstShotArmorPenetrationBase = 0.3f;
    private float secondShotDamageAmountBase = 80f;
    private float secondShotArmorPenetrationBase = 2f;
    private float firstShotHitChance = 0.6f;
    private bool smartChargeEnabled;
    private float ticksPerDouble = 240f;
    private float maxPenMultiplier = 2f;
    private int targetRecalcIntervalTicks = 30;
    private float chargeTicksAccumulated;
    private float desiredPenetrationMultiplier = 1f;
    private int lastChargeTick = -1;
    private int lastArmorCalcTick = -999999;
    private float baseSmartArmorPenetration = 0.01f;
    private float activeSmartPenetrationMultiplier = 1f;
    private bool requireAlignedToTargetBeforeFire;
    private float fireAlignmentToleranceDegrees = 10f;
    private int lockedTargetThingId = -1;
    private bool waitingForFirstImpact;
    private bool firstImpactResolved;
    private bool firstShotActualHit;
    private int firstShotLaunchTick = -1;
    private int firstImpactResolvedTick = -1;
    private int sequenceId;
    private float secondShotHeadChance = 1f;


    public PrecisionDoubleTapExecuteModule()
        : base("PrecisionDoubleTap") { }

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        projectileDef = null;
        secondShotProjectileDef = null;
        projectileDefName = "MEXY_DroneBullet_Base";
        secondShotProjectileDefName = null;
        hasStoppingPowerOverride = false;
        stoppingPowerOverride = 0f;
        speedMultiplier = 1f;
        damageMultiplier = 1f;
        armorPenetrationMultiplier = 1f;
        firstShotDamageAmountBase = 2f;
        firstShotArmorPenetrationBase = 0.3f;
        secondShotDamageAmountBase = 80f;
        secondShotArmorPenetrationBase = 2f;
        firstShotHitChance = 0.6f;
        smartChargeEnabled = false;
        ticksPerDouble = 240f;
        maxPenMultiplier = 2f;
        targetRecalcIntervalTicks = 30;
        baseSmartArmorPenetration = 0.01f;
        activeSmartPenetrationMultiplier = 1f;
        requireAlignedToTargetBeforeFire = true;
        fireAlignmentToleranceDegrees = 10f;
        ResetDoubleTapState();

        if (instance?.Config?.parameters != null)
        {
            for (int i = 0; i < instance.Config.parameters.Count; i++)
            {
                DecisionParamEntry entry = instance.Config.parameters[i];
                string key = entry?.key?.Trim();
                string value = entry?.value?.Trim();
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                if (key.StartsWith(ShootParamPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    switch (key.Substring(ShootParamPrefix.Length).ToLowerInvariant())
                    {
                        case "projectiledef":
                            projectileDefName = value;
                            break;
                        case "stoppingpower":
                            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedStoppingPower))
                            {
                                hasStoppingPowerOverride = true;
                                stoppingPowerOverride = Mathf.Max(0f, parsedStoppingPower);
                            }
                            break;
                        case "speed":
                            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedSpeed))
                            {
                                speedMultiplier = Mathf.Max(0f, parsedSpeed);
                            }
                            break;
                        case "damagemultiplierpercent":
                            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDamageMultiplier))
                            {
                                damageMultiplier = Mathf.Clamp(parsedDamageMultiplier, 50f, 200f) / 100f;
                            }
                            break;
                        case "armorpenetrationmultiplierpercent":
                            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedArmorPenetrationMultiplier))
                            {
                                armorPenetrationMultiplier = Mathf.Clamp(parsedArmorPenetrationMultiplier, 50f, 200f) / 100f;
                            }
                            break;
                        case "requirealignedtotargetbeforefire":
                            if (bool.TryParse(value, out bool parsedRequireAligned))
                            {
                                requireAlignedToTargetBeforeFire = parsedRequireAligned;
                            }
                            break;
                        case "firealignmenttolerancedegrees":
                            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedFireAlignmentTolerance))
                            {
                                fireAlignmentToleranceDegrees = Math.Max(0f, parsedFireAlignmentTolerance);
                            }
                            break;
                    }

                    continue;
                }

                if (!key.StartsWith(DoubleTapParamPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                switch (key.Substring(DoubleTapParamPrefix.Length).ToLowerInvariant())
                {
                    case "secondshotprojectiledef":
                        secondShotProjectileDefName = value;
                        break;
                    case "firstshotdamageamountbase":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedFirstShotDamage))
                        {
                            firstShotDamageAmountBase = Mathf.Max(0f, parsedFirstShotDamage);
                        }
                        break;
                    case "firstshotarmorpenetrationbase":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedFirstShotPenetration))
                        {
                            firstShotArmorPenetrationBase = Mathf.Max(0f, parsedFirstShotPenetration);
                        }
                        break;
                    case "secondshotdamageamountbase":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedSecondShotDamage))
                        {
                            secondShotDamageAmountBase = Mathf.Max(0f, parsedSecondShotDamage);
                        }
                        break;
                    case "secondshotarmorpenetrationbase":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedSecondShotPenetration))
                        {
                            secondShotArmorPenetrationBase = Mathf.Max(0f, parsedSecondShotPenetration);
                        }
                        break;
                    case "firstshothitchance":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedFirstHitChance))
                        {
                            firstShotHitChance = Mathf.Clamp01(parsedFirstHitChance);
                        }
                        break;
                    case "secondshotmisshitchance":
                        break;
                    case "smartchargeenabled":
                        if (bool.TryParse(value, out bool parsedSmartChargeEnabled))
                        {
                            smartChargeEnabled = parsedSmartChargeEnabled;
                        }
                        break;
                    case "ticksperdouble":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedTicksPerDouble))
                        {
                            ticksPerDouble = Mathf.Max(1f, parsedTicksPerDouble);
                        }
                        break;
                    case "maxpenmultiplier":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedMaxPenMultiplier))
                        {
                            maxPenMultiplier = Mathf.Max(1f, parsedMaxPenMultiplier);
                        }
                        break;
                    case "targetrecalcintervalticks":
                        if (int.TryParse(value, out int parsedTargetRecalcIntervalTicks))
                        {
                            targetRecalcIntervalTicks = Math.Max(1, parsedTargetRecalcIntervalTicks);
                        }
                        break;
                }
            }
        }

        if (string.Equals(projectileDefName, LegacyPrecisionProjectileDefName, StringComparison.OrdinalIgnoreCase))
        {
            projectileDefName = PrecisionCalibrationProjectileDefName;
            secondShotProjectileDefName ??= PrecisionRailProjectileDefName;
        }

        if (!string.IsNullOrWhiteSpace(secondShotProjectileDefName))
        {
            speedMultiplier = Mathf.Max(0f, speedMultiplier);
        }

        projectileDef = DefDatabase<ThingDef>.GetNamedSilentFail(projectileDefName) ?? ThingDef.Named("MEXY_DroneBullet_Base");
        secondShotProjectileDef = !string.IsNullOrWhiteSpace(secondShotProjectileDefName)
            ? DefDatabase<ThingDef>.GetNamedSilentFail(secondShotProjectileDefName) ?? projectileDef
            : projectileDef;
        baseSmartArmorPenetration = Mathf.Max(
            0.01f,
            secondShotArmorPenetrationBase * armorPenetrationMultiplier
        );
    }

    public override void ResetExecutionState()
    {
        base.ResetExecutionState();
        ResetDoubleTapState();
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        if (rows == null)
        {
            return;
        }

        string Resolve(string key, string fallback) =>
            context?.ResolveParamValue?.Invoke(key, fallback) ?? fallback;
        string ResolveInitial(string key, string fallback) =>
            context?.ResolveInitialParamValue?.Invoke(key, fallback) ?? fallback;
        string ResolveDefault(string key, string fallback) =>
            context?.ResolveDefaultParamValue?.Invoke(key, fallback) ?? fallback;
        float combatEfficiency = Mathf.Max(0f, context?.CombatEfficiency ?? 1f);

        string projectileDefName = Resolve("module.shootBase.projectileDef", "MEXY_DroneBullet_Base");
        ThingDef projectileDef = DefDatabase<ThingDef>.GetNamedSilentFail(projectileDefName);
        ProjectileProperties projectile = projectileDef?.projectile;
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_DamageType_Label",
            description = "MEXY_DroneEditor_Info_DamageType_Description",
            value = projectile?.damageDef?.LabelCap.ToString() ?? "-"
        });

        const string damageMultiplierKey = "module.shootBase.damageMultiplierPercent";
        const string armorPenetrationMultiplierKey = "module.shootBase.armorPenetrationMultiplierPercent";
        const string firstShotDamageAmountBaseKey = "module.precisionDoubleTap.firstShotDamageAmountBase";
        const string firstShotArmorPenetrationBaseKey = "module.precisionDoubleTap.firstShotArmorPenetrationBase";
        const string secondShotDamageAmountBaseKey = "module.precisionDoubleTap.secondShotDamageAmountBase";
        const string secondShotArmorPenetrationBaseKey = "module.precisionDoubleTap.secondShotArmorPenetrationBase";
        float damageMultiplier = ResolvePercentMultiplier(Resolve(damageMultiplierKey, "100"), 100f, 50f, 200f);
        float initialDamageMultiplier = ResolvePercentMultiplier(ResolveInitial(damageMultiplierKey, "100"), 100f, 50f, 200f);
        float defaultDamageMultiplier = ResolvePercentMultiplier(ResolveDefault(damageMultiplierKey, "100"), 100f, 50f, 200f);
        float armorPenetrationMultiplier = ResolvePercentMultiplier(Resolve(armorPenetrationMultiplierKey, "100"), 100f, 50f, 200f);
        float initialArmorPenetrationMultiplier = ResolvePercentMultiplier(ResolveInitial(armorPenetrationMultiplierKey, "100"), 100f, 50f, 200f);
        float defaultArmorPenetrationMultiplier = ResolvePercentMultiplier(ResolveDefault(armorPenetrationMultiplierKey, "100"), 100f, 50f, 200f);
        bool smartCharge = bool.TryParse(Resolve("module.precisionDoubleTap.smartChargeEnabled", bool.FalseString), out bool parsedSmartCharge)
            && parsedSmartCharge;

        if (projectile != null)
        {
            AppendProjectileRows(
                rows,
                "Projectile 1",
                ResolveFloat(Resolve(firstShotDamageAmountBaseKey, "2"), 2f, 0f, 999999f),
                ResolveFloat(ResolveInitial(firstShotDamageAmountBaseKey, "2"), 2f, 0f, 999999f),
                ResolveFloat(ResolveDefault(firstShotDamageAmountBaseKey, "2"), 2f, 0f, 999999f),
                ResolveFloat(Resolve(firstShotArmorPenetrationBaseKey, "0.3"), 0.3f, 0f, 999999f),
                ResolveFloat(ResolveInitial(firstShotArmorPenetrationBaseKey, "0.3"), 0.3f, 0f, 999999f),
                ResolveFloat(ResolveDefault(firstShotArmorPenetrationBaseKey, "0.3"), 0.3f, 0f, 999999f),
                damageMultiplier * combatEfficiency,
                initialDamageMultiplier * combatEfficiency,
                defaultDamageMultiplier * combatEfficiency,
                damageMultiplier,
                armorPenetrationMultiplier,
                initialArmorPenetrationMultiplier,
                defaultArmorPenetrationMultiplier
            );
            AppendProjectileRows(
                rows,
                "Projectile 2",
                ResolveFloat(Resolve(secondShotDamageAmountBaseKey, "80"), 80f, 0f, 999999f),
                ResolveFloat(ResolveInitial(secondShotDamageAmountBaseKey, "80"), 80f, 0f, 999999f),
                ResolveFloat(ResolveDefault(secondShotDamageAmountBaseKey, "80"), 80f, 0f, 999999f),
                ResolveFloat(Resolve(secondShotArmorPenetrationBaseKey, "2"), 2f, 0f, 999999f),
                ResolveFloat(ResolveInitial(secondShotArmorPenetrationBaseKey, "2"), 2f, 0f, 999999f),
                ResolveFloat(ResolveDefault(secondShotArmorPenetrationBaseKey, "2"), 2f, 0f, 999999f),
                damageMultiplier * combatEfficiency,
                initialDamageMultiplier * combatEfficiency,
                defaultDamageMultiplier * combatEfficiency,
                damageMultiplier,
                armorPenetrationMultiplier,
                initialArmorPenetrationMultiplier,
                defaultArmorPenetrationMultiplier
            );
        }
        else
        {
            rows.Add(new ExecuteModuleEditorInfoRow { label = "MEXY_DroneEditor_Info_Projectile1Damage_Label", description = "MEXY_DroneEditor_Info_Damage_Description", value = "-" });
            rows.Add(new ExecuteModuleEditorInfoRow { label = "MEXY_DroneEditor_Info_Projectile1Penetration_Label", description = "MEXY_DroneEditor_Info_Penetration_Description", value = "-" });
            rows.Add(new ExecuteModuleEditorInfoRow { label = "MEXY_DroneEditor_Info_Projectile2Damage_Label", description = "MEXY_DroneEditor_Info_Damage_Description", value = "-" });
            rows.Add(new ExecuteModuleEditorInfoRow { label = "MEXY_DroneEditor_Info_Projectile2Penetration_Label", description = "MEXY_DroneEditor_Info_Penetration_Description", value = "-" });
        }

        int cooldownTicks = ResolveInt(Resolve("module.cooldownTicks", "42"), 42, 0, 999999);
        int initialCooldownTicks = ResolveInt(ResolveInitial("module.cooldownTicks", "42"), 42, 0, 999999);
        int defaultCooldownTicks = ResolveInt(ResolveDefault("module.cooldownTicks", "42"), 42, 0, 999999);
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_Cooldown_Label",
            description = "MEXY_DroneEditor_Info_Cooldown_Description",
            value = FormatTicks(context, cooldownTicks),
            valueForColor = cooldownTicks,
            initialValueForColor = initialCooldownTicks,
            defaultValueForColor = defaultCooldownTicks
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_SmartCharge_Label",
            description = "MEXY_DroneEditorParameter_PrecisionDoubleTap_SmartCharge_Description",
            value = smartCharge
                ? "MEXY_DroneEditor_Info_SwitchOn".Translate().ToString()
                : "MEXY_DroneEditor_Info_SwitchOff".Translate().ToString()
        });
    }

    public override bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    )
    {
        int ticksGame = Find.TickManager?.TicksGame ?? 0;
        float combatEfficiency = Mathf.Max(0f, drone?.TryGetComp<Comp_DemoDroneRuntime>()?.CombatEfficiency ?? 1f);
        float effectiveDamageMultiplier = damageMultiplier * combatEfficiency;
        if (waitingForFirstImpact)
        {
            if (context == null
                || target == null
                || !context.IsPawnAttackable(target)
                || target.thingIDNumber != lockedTargetThingId
                || ticksGame - firstShotLaunchTick > ImpactTimeoutTicks)
            {
                ResetDoubleTapState();
                ArmCooldown();
                return true;
            }

            if (!firstImpactResolved)
            {
                if (Instance != null)
                {
                    Instance.NextExecuteTick = ticksGame + 1;
                }

                return false;
            }

            int secondShotReadyTick = firstImpactResolvedTick + SecondShotDelayTicks;
            if (ticksGame < secondShotReadyTick)
            {
                if (Instance != null)
                {
                    Instance.NextExecuteTick = secondShotReadyTick;
                }

                return false;
            }

            if (!CanExecute(context, target, spec))
            {
                ResetDoubleTapState();
                ArmCooldown();
                return true;
            }

            bool forceSecondShotHeadHit = firstShotActualHit && Rand.Chance(secondShotHeadChance);
            bool launchedSecond = DroneProjectileUtility.TryLaunchAtTarget(
                context,
                drone,
                caster,
                target,
                secondShotProjectileDef,
                new DroneProjectileUtility.SimpleShotProfile
                {
                    canMiss = false,
                    baseHitChance = 1f
                },
                requireAlignedToTargetBeforeFire,
                fireAlignmentToleranceDegrees,
                projectile =>
                {
                    if (projectile is IDroneProjectileStatOverride statOverrideProjectile)
                    {
                        statOverrideProjectile.SetStatOverrides(
                            secondShotDamageAmountBase,
                            secondShotArmorPenetrationBase,
                            hasStoppingPowerOverride ? (float?)stoppingPowerOverride : null,
                            secondShotProjectileDef?.projectile?.speed * speedMultiplier,
                            effectiveDamageMultiplier,
                            armorPenetrationMultiplier,
                            activeSmartPenetrationMultiplier
                        );
                    }
                    else if (projectile is IDroneProjectileStatMultiplier scaledProjectile)
                    {
                        float baseDamage = Math.Max(0.01f, secondShotProjectileDef?.projectile?.GetDamageAmount(null) ?? secondShotDamageAmountBase);
                        float baseArmorPenetration = Math.Max(0.01f, secondShotProjectileDef?.projectile?.GetArmorPenetration(null) ?? secondShotArmorPenetrationBase);
                        scaledProjectile.SetStatMultipliers(
                            effectiveDamageMultiplier * secondShotDamageAmountBase / baseDamage,
                            armorPenetrationMultiplier * secondShotArmorPenetrationBase / baseArmorPenetration,
                            activeSmartPenetrationMultiplier
                        );
                    }

                    if (forceSecondShotHeadHit && projectile is IDroneProjectileForceHeadHit forceHeadHitProjectile)
                    {
                        forceHeadHitProjectile.SetForceHeadHit();
                    }
                }
            );
            ResetDoubleTapState();
            ArmCooldown();
            if (launchedSecond)
            {
                DroneCarrierUtility.ConsumeExecuteModuleEnergy(context, drone, Instance?.Config, spec);
            }

            return launchedSecond;
        }

        if (target == null)
        {
            ResetDoubleTapState();
            return false;
        }

        if (!CanExecute(context, target, spec))
        {
            return false;
        }

        float shotSmartPenetrationMultiplier = 1f;
        if (smartChargeEnabled)
        {
            if (lockedTargetThingId != target.thingIDNumber)
            {
                chargeTicksAccumulated *= 0.5f;
                lockedTargetThingId = target.thingIDNumber;
                desiredPenetrationMultiplier = ComputeDesiredPenetrationMultiplier(target);
                lastArmorCalcTick = ticksGame;
            }
            else
            {
                if (lastChargeTick >= 0)
                {
                    chargeTicksAccumulated += Math.Max(0, ticksGame - lastChargeTick);
                }

                if (ticksGame - lastArmorCalcTick >= targetRecalcIntervalTicks)
                {
                    desiredPenetrationMultiplier = ComputeDesiredPenetrationMultiplier(target);
                    lastArmorCalcTick = ticksGame;
                }
            }

            lastChargeTick = ticksGame;
            shotSmartPenetrationMultiplier = CurrentPenetrationMultiplier;
            if (shotSmartPenetrationMultiplier + 0.0001f < desiredPenetrationMultiplier
                && shotSmartPenetrationMultiplier + 0.0001f < maxPenMultiplier)
            {
                return false;
            }
        }

        int nextSequenceId = sequenceId + 1;
        int capturedTargetThingId = target.thingIDNumber;
        bool launchedFirst = DroneProjectileUtility.TryLaunchAtTarget(
            context,
            drone,
            caster,
            target,
            projectileDef,
            new DroneProjectileUtility.SimpleShotProfile
            {
                canMiss = true,
                baseHitChance = firstShotHitChance
            },
            requireAlignedToTargetBeforeFire,
            fireAlignmentToleranceDegrees,
            out _,
            projectile =>
            {
                if (projectile is IDroneProjectileStatOverride statOverrideProjectile)
                {
                    statOverrideProjectile.SetStatOverrides(
                        firstShotDamageAmountBase,
                        firstShotArmorPenetrationBase,
                        hasStoppingPowerOverride ? (float?)stoppingPowerOverride : null,
                        projectileDef?.projectile?.speed * speedMultiplier,
                        effectiveDamageMultiplier,
                        armorPenetrationMultiplier,
                        shotSmartPenetrationMultiplier
                    );
                }
                else if (projectile is IDroneProjectileStatMultiplier scaledProjectile)
                {
                    float baseDamage = Math.Max(0.01f, projectileDef?.projectile?.GetDamageAmount(null) ?? firstShotDamageAmountBase);
                    float baseArmorPenetration = Math.Max(0.01f, projectileDef?.projectile?.GetArmorPenetration(null) ?? firstShotArmorPenetrationBase);
                    scaledProjectile.SetStatMultipliers(
                        effectiveDamageMultiplier * firstShotDamageAmountBase / baseDamage,
                        armorPenetrationMultiplier * firstShotArmorPenetrationBase / baseArmorPenetration,
                        shotSmartPenetrationMultiplier
                    );
                }

                if (projectile is IDroneProjectileImpactCallback impactProjectile)
                {
                    int capturedSequenceId = nextSequenceId;
                    impactProjectile.SetImpactCallback((hitThing, blockedByShield) =>
                    {
                        if (waitingForFirstImpact && sequenceId == capturedSequenceId)
                        {
                            firstImpactResolved = true;
                            firstShotActualHit = !blockedByShield
                                && hitThing != null
                                && hitThing.thingIDNumber == capturedTargetThingId;
                            firstImpactResolvedTick = Find.TickManager?.TicksGame ?? 0;
                        }
                    });
                }

            }
        );
        if (!launchedFirst)
        {
            return false;
        }

        DroneCarrierUtility.ConsumeExecuteModuleEnergy(context, drone, Instance?.Config, spec);
        sequenceId = nextSequenceId;
        lockedTargetThingId = target.thingIDNumber;
        activeSmartPenetrationMultiplier = shotSmartPenetrationMultiplier;
        firstShotActualHit = false;
        firstShotLaunchTick = ticksGame;
        firstImpactResolvedTick = -1;
        waitingForFirstImpact = true;
        firstImpactResolved = false;
        if (Instance != null)
        {
            Instance.NextExecuteTick = ticksGame + 1;
        }

        return true;
    }

    private void ResetDoubleTapState()
    {
        lockedTargetThingId = -1;
        waitingForFirstImpact = false;
        firstImpactResolved = false;
        firstShotActualHit = false;
        firstShotLaunchTick = -1;
        firstImpactResolvedTick = -1;
        chargeTicksAccumulated = 0f;
        desiredPenetrationMultiplier = 1f;
        lastChargeTick = -1;
        lastArmorCalcTick = -999999;
        activeSmartPenetrationMultiplier = 1f;
        sequenceId++;
    }

    private float CurrentPenetrationMultiplier =>
        Mathf.Min(maxPenMultiplier, Mathf.Pow(2f, chargeTicksAccumulated / Mathf.Max(1f, ticksPerDouble)));

    private float ComputeDesiredPenetrationMultiplier(Pawn target)
    {
        float desiredPenetration = Mathf.Max(
            baseSmartArmorPenetration,
            PrecisionArmorUtility.ComputeDesiredArmor(target, baseSmartArmorPenetration)
        );
        return Mathf.Min(maxPenMultiplier, Mathf.Max(1f, desiredPenetration / Mathf.Max(0.01f, baseSmartArmorPenetration)));
    }

    private static void AppendProjectileRows(
        List<ExecuteModuleEditorInfoRow> rows,
        string prefix,
        float rawDamage,
        float initialRawDamage,
        float defaultRawDamage,
        float rawArmorPenetration,
        float initialRawArmorPenetration,
        float defaultRawArmorPenetration,
        float damageMultiplier,
        float initialDamageMultiplier,
        float defaultDamageMultiplier,
        float moduleDamageMultiplier,
        float armorPenetrationMultiplier,
        float initialArmorPenetrationMultiplier,
        float defaultArmorPenetrationMultiplier
    )
    {
        float effectiveDamage = Mathf.Max(0f, rawDamage * damageMultiplier);
        float initialEffectiveDamage = Mathf.Max(0f, initialRawDamage * initialDamageMultiplier);
        float defaultEffectiveDamage = Mathf.Max(0f, defaultRawDamage * defaultDamageMultiplier);
        float moduleEffectiveDamage = Mathf.Max(0f, rawDamage * moduleDamageMultiplier);
        float effectiveArmorPenetration = Mathf.Max(0f, rawArmorPenetration * armorPenetrationMultiplier);
        float initialEffectiveArmorPenetration = Mathf.Max(0f, initialRawArmorPenetration * initialArmorPenetrationMultiplier);
        float defaultEffectiveArmorPenetration = Mathf.Max(0f, defaultRawArmorPenetration * defaultArmorPenetrationMultiplier);

        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = string.Equals(prefix, "Projectile 1", StringComparison.Ordinal)
                ? "MEXY_DroneEditor_Info_Projectile1Damage_Label"
                : "MEXY_DroneEditor_Info_Projectile2Damage_Label",
            description = "MEXY_DroneEditor_Info_Damage_Description",
            value = FormatEffectiveRaw(effectiveDamage, moduleEffectiveDamage),
            valueForColor = effectiveDamage,
            initialValueForColor = initialEffectiveDamage,
            defaultValueForColor = defaultEffectiveDamage,
            invertColorDirection = true
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = string.Equals(prefix, "Projectile 1", StringComparison.Ordinal)
                ? "MEXY_DroneEditor_Info_Projectile1Penetration_Label"
                : "MEXY_DroneEditor_Info_Projectile2Penetration_Label",
            description = "MEXY_DroneEditor_Info_Penetration_Description",
            value = FormatEffectiveRawPercent(effectiveArmorPenetration, defaultEffectiveArmorPenetration),
            valueForColor = effectiveArmorPenetration,
            initialValueForColor = initialEffectiveArmorPenetration,
            defaultValueForColor = defaultEffectiveArmorPenetration,
            invertColorDirection = true
        });
    }

    private static int ResolveInt(string raw, int fallback, int min, int max) =>
        int.TryParse(raw, out int parsed)
            ? Mathf.Clamp(parsed, min, max)
            : fallback;

    private static float ResolveFloat(string raw, float fallback, float min, float max) =>
        TryParseFloat(raw, out float parsed)
            ? Mathf.Clamp(parsed, min, max)
            : fallback;

    private static float ResolvePercentMultiplier(string raw, float fallbackPercent, float minPercent, float maxPercent) =>
        ResolveFloat(raw, fallbackPercent, minPercent, maxPercent) / 100f;

    private static bool TryParseFloat(string raw, out float value)
    {
        if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        return float.TryParse(raw, out value);
    }

    private static string FormatEffectiveRaw(float effectiveValue, float baselineValue)
    {
        string effectiveText = effectiveValue.ToString("0.##", CultureInfo.InvariantCulture);
        if (Mathf.Approximately(effectiveValue, baselineValue))
        {
            return effectiveText;
        }

        return effectiveText + " (" + baselineValue.ToString("0.##", CultureInfo.InvariantCulture) + ")";
    }

    private static string FormatEffectiveRawPercent(float effectiveValue, float baselineValue)
    {
        string effectiveText = FormatPercent(effectiveValue);
        if (Mathf.Approximately(effectiveValue, baselineValue))
        {
            return effectiveText;
        }

        return effectiveText + " (" + FormatPercent(baselineValue) + ")";
    }

    private static string FormatPercent(float value) =>
        (value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";

    private static string FormatTicks(ExecuteModuleEditorInfoContext context, int ticks) =>
        context?.FormatTicks?.Invoke(ticks) ?? ticks.ToString() + "t";
}

internal static class PrecisionArmorUtility
{
    internal static float ComputeDesiredArmor(Pawn target, float fallbackArmorPenetration)
    {
        if (target?.RaceProps?.body?.AllParts == null || target.health?.hediffSet == null)
        {
            return fallbackArmorPenetration;
        }

        float naturalArmor = Mathf.Max(0f, target.GetStatValue(StatDefOf.ArmorRating_Sharp, true));
        float weightedArmorSum = 0f;
        float coverageSum = 0f;
        float maxArmor = naturalArmor;

        for (int i = 0; i < target.RaceProps.body.AllParts.Count; i++)
        {
            BodyPartRecord part = target.RaceProps.body.AllParts[i];
            if (part == null || part.coverage <= 0f || target.health.hediffSet.PartIsMissing(part))
            {
                continue;
            }

            float partArmor = naturalArmor;
            if (target.apparel?.WornApparel != null)
            {
                for (int j = 0; j < target.apparel.WornApparel.Count; j++)
                {
                    Apparel apparel = target.apparel.WornApparel[j];
                    if (apparel?.def?.apparel?.CoversBodyPart(part) == true)
                    {
                        partArmor += Mathf.Max(0f, apparel.GetStatValue(StatDefOf.ArmorRating_Sharp, true));
                    }
                }
            }

            weightedArmorSum += partArmor * part.coverage;
            coverageSum += part.coverage;
            if (partArmor > maxArmor)
            {
                maxArmor = partArmor;
            }
        }

        float avgArmor = coverageSum > 0.0001f ? weightedArmorSum / coverageSum : naturalArmor;
        return Mathf.Max(avgArmor, Mathf.Lerp(avgArmor, maxArmor, 0.6f));
    }
}
