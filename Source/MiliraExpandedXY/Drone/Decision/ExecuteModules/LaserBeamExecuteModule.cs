using System;
using System.Collections.Generic;
using System.Globalization;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

[StaticConstructorOnStartup]
internal sealed class LaserBeamExecuteModule : ExecuteModuleBase, IDrawableExecuteModule
{
    private const string ParamPrefix = "module.laserBeam.";
    private static readonly MaterialPropertyBlock PropertyBlock = new();

    private enum BeamState
    {
        Idle,
        Warmup,
        Firing,
        FadeOut,
        Cooldown
    }

    private BeamState state = BeamState.Idle;
    private Pawn lockedTarget;
    private int lockedTargetThingId = -1;
    private int stateStartTick;
    private int lastDamageTick = -999999;
    private DamageDef damageDef;
    private string damageDefName = "MEXY_StellarErosion";
    private int warmupTicks = 30;
    private int fadeOutTicks = 15;
    private int damageIntervalTicks = 20;
    private float damageAmount = 12f;
    private float armorPenetration = 0.4f;
    private float damageMultiplier = 1f;
    private float armorPenetrationMultiplier = 1f;
    private float beamWidth = 0.5f;
    private float warmupStartAlpha = 0.2f;
    private float fullAlpha = 0.95f;
    private float targetHaloScale = 10f;
    private float targetHaloMaxAlpha = 0.5f;
    private bool enableDiffraction;
    private bool drawDiffractionRing;
    private float diffractionRingScale = 10f;
    private float diffractionRingMaxAlpha = 0.5f;
    private float diffractionRadius;
    private float diffractionDamageAmount;
    private float diffractionArmorPenetration = 0.4f;
    private Vector3 lockedBeamEndPos;

    public LaserBeamExecuteModule()
        : base("LaserBeam") { }

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        state = BeamState.Idle;
        lockedTarget = null;
        lockedTargetThingId = -1;
        lockedBeamEndPos = Vector3.zero;
        stateStartTick = 0;
        lastDamageTick = -999999;
        damageDefName = "MEXY_StellarErosion";
        warmupTicks = 30;
        fadeOutTicks = 15;
        damageIntervalTicks = 20;
        damageAmount = 12f;
        armorPenetration = 0.4f;
        damageMultiplier = 1f;
        armorPenetrationMultiplier = 1f;
        beamWidth = 0.35f;
        warmupStartAlpha = 0.2f;
        fullAlpha = 0.95f;
        targetHaloScale = 10f;
        targetHaloMaxAlpha = 0.5f;
        enableDiffraction = false;
        drawDiffractionRing = false;
        diffractionRingScale = 10f;
        diffractionRingMaxAlpha = 0.5f;
        diffractionRadius = 0f;
        diffractionDamageAmount = 0f;
        diffractionArmorPenetration = 0.4f;

        if (instance?.Config?.parameters != null)
        {
            for (int i = 0; i < instance.Config.parameters.Count; i++)
            {
                DecisionParamEntry entry = instance.Config.parameters[i];
                string key = entry?.key?.Trim();
                string value = entry?.value?.Trim();
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value)
                    || !key.StartsWith(ParamPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                switch (key.Substring(ParamPrefix.Length).ToLowerInvariant())
                {
                    case "warmupticks":
                        if (int.TryParse(value, out int parsedWarmupTicks))
                        {
                            warmupTicks = Math.Max(1, parsedWarmupTicks);
                        }
                        break;
                    case "fadeoutticks":
                        if (int.TryParse(value, out int parsedFadeOutTicks))
                        {
                            fadeOutTicks = Math.Max(1, parsedFadeOutTicks);
                        }
                        break;
                    case "damageintervalticks":
                        if (int.TryParse(value, out int parsedDamageIntervalTicks))
                        {
                            damageIntervalTicks = Math.Max(1, parsedDamageIntervalTicks);
                        }
                        break;
                    case "damagedef":
                        damageDefName = value;
                        break;
                    case "damageamount":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDamageAmount))
                        {
                            damageAmount = Math.Max(0f, parsedDamageAmount);
                        }
                        break;
                    case "armorpenetration":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedArmorPenetration))
                        {
                            armorPenetration = Math.Max(0f, parsedArmorPenetration);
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
                    case "beamwidth":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedBeamWidth))
                        {
                            beamWidth = Math.Max(0.01f, parsedBeamWidth);
                        }
                        break;
                    case "warmupstartalpha":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedWarmupStartAlpha))
                        {
                            warmupStartAlpha = Mathf.Clamp01(parsedWarmupStartAlpha);
                        }
                        break;
                    case "fullalpha":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedFullAlpha))
                        {
                            fullAlpha = Mathf.Clamp01(parsedFullAlpha);
                        }
                        break;
                    case "drawdiffractionhalo":
                        break;
                    case "targethaloscale":
                    case "diffractionhaloscale":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDiffractionHaloScale))
                        {
                            targetHaloScale = Math.Max(0.01f, parsedDiffractionHaloScale);
                        }
                        break;
                    case "targethalomaxalpha":
                    case "diffractionhalomaxalpha":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDiffractionHaloMaxAlpha))
                        {
                            targetHaloMaxAlpha = Mathf.Clamp01(parsedDiffractionHaloMaxAlpha);
                        }
                        break;
                    case "enablediffraction":
                        if (bool.TryParse(value, out bool parsedEnableDiffraction))
                        {
                            enableDiffraction = parsedEnableDiffraction;
                        }
                        break;
                    case "drawdiffractionring":
                        if (bool.TryParse(value, out bool parsedDrawDiffractionRing))
                        {
                            drawDiffractionRing = parsedDrawDiffractionRing;
                        }
                        break;
                    case "diffractionringscale":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDiffractionRingScale))
                        {
                            diffractionRingScale = Math.Max(0.01f, parsedDiffractionRingScale);
                        }
                        break;
                    case "diffractionringmaxalpha":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDiffractionRingMaxAlpha))
                        {
                            diffractionRingMaxAlpha = Mathf.Clamp01(parsedDiffractionRingMaxAlpha);
                        }
                        break;
                    case "diffractionradius":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDiffractionRadius))
                        {
                            diffractionRadius = Math.Max(0f, parsedDiffractionRadius);
                        }
                        break;
                    case "diffractiondamageamount":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDiffractionDamageAmount))
                        {
                            diffractionDamageAmount = Math.Max(0f, parsedDiffractionDamageAmount);
                        }
                        break;
                    case "diffractionarmorpenetration":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDiffractionArmorPenetration))
                        {
                            diffractionArmorPenetration = Math.Max(0f, parsedDiffractionArmorPenetration);
                        }
                        break;
                }
            }
        }

        damageDef = DefDatabase<DamageDef>.GetNamedSilentFail(damageDefName);
    }

    public override void ResetExecutionState()
    {
        base.ResetExecutionState();
        state = BeamState.Idle;
        lockedTarget = null;
        lockedTargetThingId = -1;
        lockedBeamEndPos = Vector3.zero;
        stateStartTick = 0;
        lastDamageTick = -999999;
    }

    public override bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    )
    {
        int nowTick = Find.TickManager?.TicksGame ?? 0;
        if (state == BeamState.FadeOut)
        {
            if (nowTick - stateStartTick >= fadeOutTicks)
            {
                EnterCooldown(stateStartTick + fadeOutTicks);
            }

            return false;
        }

        if (state == BeamState.Cooldown)
        {
            if (Instance != null && nowTick >= Instance.NextExecuteTick)
            {
                state = BeamState.Idle;
            }
            else
            {
                return false;
            }
        }

        if (state == BeamState.Warmup || state == BeamState.Firing)
        {
            if (target == null || target.thingIDNumber != lockedTargetThingId || !LockedTargetStillValid(context))
            {
                EnterFadeOut(nowTick);
                return false;
            }

            lockedBeamEndPos = lockedTarget.DrawPos;
            TickActiveBeam(context, drone, caster, spec, nowTick);
            return true;
        }

        if (!CanExecute(context, target, spec))
        {
            return false;
        }

        if (damageDef == null)
        {
            return false;
        }

        lockedTarget = target;
        lockedTargetThingId = target.thingIDNumber;
        lockedBeamEndPos = target.DrawPos;
        state = BeamState.Warmup;
        stateStartTick = nowTick;
        lastDamageTick = nowTick - damageIntervalTicks;
        TickActiveBeam(context, drone, caster, spec, nowTick);
        return true;
    }

    public void DrawExecutionOverlay(DroneRuntimeContext context)
    {
        int nowTick = Find.TickManager?.TicksGame ?? 0;
        if (state == BeamState.FadeOut && nowTick - stateStartTick >= fadeOutTicks)
        {
            EnterCooldown(stateStartTick + fadeOutTicks);
            return;
        }

        if ((state != BeamState.Warmup && state != BeamState.Firing && state != BeamState.FadeOut) || context?.Map == null)
        {
            return;
        }

        int elapsed = Math.Max(0, nowTick - stateStartTick);
        float alpha = state == BeamState.Warmup
            ? Mathf.Lerp(warmupStartAlpha, fullAlpha, Mathf.Clamp01(elapsed / (float)warmupTicks))
            : state == BeamState.FadeOut
                ? Mathf.Lerp(fullAlpha, 0f, Mathf.Clamp01(elapsed / (float)fadeOutTicks))
                : fullAlpha;
        if (alpha <= 0f)
        {
            return;
        }

        Vector3 start = BeamStart(context);
        Vector3 end = BeamEnd();
        float drawBeamWidth = beamWidth * 0.5f;
        Color droneColor = context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.Props?.droneColor
            ?? new Color(1f, 0.961f, 0.84f, 1f);
        droneColor.a = alpha;
        GenDraw_MEXY.DrawBeamPlane(start, end, drawBeamWidth, droneColor, MaterialLib.droneBeamMaterial, PropertyBlock);

        Color color = Color.white;
        color.a = alpha;
        Quaternion rot = GenDraw_MEXY.DrawBeamPlane(start, end, drawBeamWidth, color, MaterialLib.droneBeamMaterial, PropertyBlock);

        if (targetHaloScale > 0f && targetHaloMaxAlpha > 0f)
        {
            Color haloColor = new(1f, 0.961f, 0.84f, state == BeamState.Warmup
                ? Mathf.Lerp(warmupStartAlpha, targetHaloMaxAlpha, Mathf.Clamp01(elapsed / (float)warmupTicks))
                : state == BeamState.FadeOut
                    ? Mathf.Lerp(targetHaloMaxAlpha, 0f, Mathf.Clamp01(elapsed / (float)fadeOutTicks))
                : targetHaloMaxAlpha);
            GenDraw_MEXY.DrawTargetHaloPlane(end, rot, targetHaloScale, haloColor, MaterialLib.droneTargetHaloMaterial, PropertyBlock);
        }

        if (enableDiffraction && drawDiffractionRing && diffractionRingScale > 0f && diffractionRingMaxAlpha > 0f)
        {
            Color ringColor = new(1f, 0.961f, 0.84f, state == BeamState.Warmup
                ? Mathf.Lerp(warmupStartAlpha, diffractionRingMaxAlpha, Mathf.Clamp01(elapsed / (float)warmupTicks))
                : state == BeamState.FadeOut
                    ? Mathf.Lerp(diffractionRingMaxAlpha, 0f, Mathf.Clamp01(elapsed / (float)fadeOutTicks))
                : diffractionRingMaxAlpha);
            GenDraw_MEXY.DrawTargetHaloPlane(end, rot, diffractionRingScale, ringColor, MaterialLib.droneDiffractionRingMaterial, PropertyBlock);
        }
    }

    private void TickActiveBeam(DroneRuntimeContext context, ThingWithComps drone, Thing caster, DecisionUnitSpec spec, int nowTick)
    {
        int elapsed = Math.Max(0, nowTick - stateStartTick);

        if (state == BeamState.Warmup)
        {
            if (elapsed >= warmupTicks)
            {
                state = BeamState.Firing;
                stateStartTick = nowTick;
                lastDamageTick = nowTick - damageIntervalTicks;
            }

            return;
        }

        if (nowTick - lastDamageTick >= damageIntervalTicks)
        {
            float combatEfficiency = Mathf.Max(0f, drone?.TryGetComp<Comp_DemoDroneRuntime>()?.CombatEfficiency ?? 1f);
            float effectiveDamageAmount = Mathf.Max(0f, damageAmount * damageMultiplier * combatEfficiency);
            float effectiveArmorPenetration = Mathf.Max(0f, armorPenetration * armorPenetrationMultiplier);
            DamageRouter.ApplyDamage(
                lockedTarget,
                damageDef,
                effectiveDamageAmount,
                effectiveArmorPenetration,
                effectiveArmorPenetration,
                caster ?? drone
            );
            DroneCarrierUtility.ConsumeExecuteModuleEnergy(context, drone, Instance?.Config, spec);
            if (enableDiffraction)
            {
                ApplyDiffractionDamage(context, drone, caster, spec);
            }
            lastDamageTick = nowTick;
        }
    }

    private void ApplyDiffractionDamage(DroneRuntimeContext context, ThingWithComps drone, Thing caster, DecisionUnitSpec spec)
    {
        if (!enableDiffraction || diffractionRadius <= 0f || diffractionDamageAmount <= 0f || context?.Map == null || lockedTarget == null)
        {
            return;
        }

        Faction refFaction = context.GetReferenceFaction();
        if (refFaction == null)
        {
            return;
        }

        bool hitAnyPawn = false;
        float combatEfficiency = Mathf.Max(0f, drone?.TryGetComp<Comp_DemoDroneRuntime>()?.CombatEfficiency ?? 1f);
        float effectiveDiffractionDamageAmount = Mathf.Max(0f, diffractionDamageAmount * damageMultiplier * combatEfficiency);
        float effectiveDiffractionArmorPenetration = Mathf.Max(0f, diffractionArmorPenetration * armorPenetrationMultiplier);
        foreach (IntVec3 cell in GenRadial.RadialCellsAround(lockedTarget.Position, diffractionRadius, true))
        {
            if (!cell.InBounds(context.Map))
            {
                continue;
            }

            List<Thing> things = cell.GetThingList(context.Map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is not Pawn pawn || pawn == lockedTarget || pawn.Dead || !pawn.Spawned
                    || pawn.Map != context.Map || !pawn.HostileTo(refFaction))
                {
                    continue;
                }

                DamageRouter.ApplyDamage(
                    pawn,
                    damageDef,
                    effectiveDiffractionDamageAmount,
                    effectiveDiffractionArmorPenetration,
                    effectiveDiffractionArmorPenetration,
                    caster ?? drone
                );
                hitAnyPawn = true;
            }
        }

        if (hitAnyPawn)
        {
            DroneCarrierUtility.ConsumeExecuteModuleEnergy(context, drone, Instance?.Config, spec);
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
        float ResolveFloat(string raw, float fallback, float min, float max) =>
            float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                ? Mathf.Clamp(parsed, min, max)
                : fallback;
        int ResolveInt(string raw, int fallback, int min, int max) =>
            int.TryParse(raw, out int parsed)
                ? Mathf.Clamp(parsed, min, max)
                : fallback;
        string FormatNumber(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        string FormatPercent(float value) => (value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";

        const string damageAmountKey = "module.laserBeam.damageAmount";
        const string armorPenetrationKey = "module.laserBeam.armorPenetration";
        const string damageDefKey = "module.laserBeam.damageDef";
        const string damageMultiplierKey = "module.laserBeam.damageMultiplierPercent";
        const string armorPenetrationMultiplierKey = "module.laserBeam.armorPenetrationMultiplierPercent";
        const string damageIntervalTicksKey = "module.laserBeam.damageIntervalTicks";
        const string enableDiffractionKey = "module.laserBeam.enableDiffraction";
        const string diffractionRadiusKey = "module.laserBeam.diffractionRadius";
        const string diffractionDamageAmountKey = "module.laserBeam.diffractionDamageAmount";
        const string diffractionArmorPenetrationKey = "module.laserBeam.diffractionArmorPenetration";

        float combatEfficiency = Mathf.Max(0f, context?.CombatEfficiency ?? 1f);
        string currentDamageDefName = Resolve(damageDefKey, "MEXY_StellarErosion")?.Trim();
        DamageDef currentDamageDef = DefDatabase<DamageDef>.GetNamedSilentFail(currentDamageDefName);
        string damageTypeText = currentDamageDef?.LabelCap.ToString();
        if (string.IsNullOrWhiteSpace(damageTypeText))
        {
            damageTypeText = !string.IsNullOrWhiteSpace(currentDamageDefName) ? currentDamageDefName : "-";
        }

        string armorTypeText = currentDamageDef?.armorCategory?.LabelCap.ToString();
        if (string.IsNullOrWhiteSpace(armorTypeText))
        {
            armorTypeText = currentDamageDef?.armorCategory?.defName ?? "-";
        }

        float currentRawDamage = ResolveFloat(Resolve(damageAmountKey, "12"), 12f, 0f, 999999f)
            * ResolveFloat(Resolve(damageMultiplierKey, "100"), 100f, 50f, 200f) / 100f;
        float initialRawDamage = ResolveFloat(ResolveInitial(damageAmountKey, "12"), 12f, 0f, 999999f)
            * ResolveFloat(ResolveInitial(damageMultiplierKey, "100"), 100f, 50f, 200f) / 100f;
        float defaultRawDamage = ResolveFloat(ResolveDefault(damageAmountKey, "12"), 12f, 0f, 999999f)
            * ResolveFloat(ResolveDefault(damageMultiplierKey, "100"), 100f, 50f, 200f) / 100f;
        float currentDamage = currentRawDamage * combatEfficiency;
        float initialDamage = initialRawDamage * combatEfficiency;
        float defaultDamage = defaultRawDamage * combatEfficiency;
        float currentArmorPenetration = ResolveFloat(Resolve(armorPenetrationKey, "1"), 1f, 0f, 999999f)
            * ResolveFloat(Resolve(armorPenetrationMultiplierKey, "100"), 100f, 50f, 200f) / 100f;
        float initialArmorPenetration = ResolveFloat(ResolveInitial(armorPenetrationKey, "1"), 1f, 0f, 999999f)
            * ResolveFloat(ResolveInitial(armorPenetrationMultiplierKey, "100"), 100f, 50f, 200f) / 100f;
        float defaultArmorPenetration = ResolveFloat(ResolveDefault(armorPenetrationKey, "1"), 1f, 0f, 999999f)
            * ResolveFloat(ResolveDefault(armorPenetrationMultiplierKey, "100"), 100f, 50f, 200f) / 100f;
        int currentDamageIntervalTicks = ResolveInt(Resolve(damageIntervalTicksKey, "20"), 20, 1, 999999);
        int initialDamageIntervalTicks = ResolveInt(ResolveInitial(damageIntervalTicksKey, "20"), 20, 1, 999999);
        int defaultDamageIntervalTicks = ResolveInt(ResolveDefault(damageIntervalTicksKey, "20"), 20, 1, 999999);
        float currentDps = currentDamage * 60f / currentDamageIntervalTicks;
        float initialDps = initialDamage * 60f / initialDamageIntervalTicks;
        float defaultDps = defaultDamage * 60f / defaultDamageIntervalTicks;

        rows.Add(new ExecuteModuleEditorInfoRow { label = "MEXY_DroneEditor_Info_DamageType_Label", value = damageTypeText });
        rows.Add(new ExecuteModuleEditorInfoRow { label = "MEXY_DroneEditor_Info_ArmorType_Label", value = armorTypeText });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_BeamDamage_Label",
            value = FormatNumber(currentDamage) + " (" + FormatNumber(currentRawDamage) + ")",
            valueForColor = currentDamage,
            initialValueForColor = initialDamage,
            defaultValueForColor = defaultDamage,
            invertColorDirection = true
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_BeamPenetration_Label",
            value = FormatPercent(currentArmorPenetration),
            valueForColor = currentArmorPenetration,
            initialValueForColor = initialArmorPenetration,
            defaultValueForColor = defaultArmorPenetration,
            invertColorDirection = true
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_BeamDps_Label",
            value = FormatNumber(currentDps),
            valueForColor = currentDps,
            initialValueForColor = initialDps,
            defaultValueForColor = defaultDps,
            invertColorDirection = true
        });

        bool currentEnableDiffraction = bool.TryParse(Resolve(enableDiffractionKey, "False"), out bool parsedCurrentEnableDiffraction)
            && parsedCurrentEnableDiffraction;
        float currentDiffractionRadius = ResolveFloat(Resolve(diffractionRadiusKey, "0"), 0f, 0f, 999999f);
        float currentDiffractionDamageBase = ResolveFloat(Resolve(diffractionDamageAmountKey, "0"), 0f, 0f, 999999f);
        if (!currentEnableDiffraction || currentDiffractionRadius <= 0f || currentDiffractionDamageBase <= 0f)
        {
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditor_Info_Diffraction_Label",
                value = "MEXY_DroneEditor_Info_SwitchOff".Translate().ToString()
            });
            return;
        }

        float initialDiffractionRadius = ResolveFloat(ResolveInitial(diffractionRadiusKey, "0"), 0f, 0f, 999999f);
        float defaultDiffractionRadius = ResolveFloat(ResolveDefault(diffractionRadiusKey, "0"), 0f, 0f, 999999f);
        float currentRawDiffractionDamage = currentDiffractionDamageBase
            * ResolveFloat(Resolve(damageMultiplierKey, "100"), 100f, 50f, 200f) / 100f;
        float initialRawDiffractionDamage = ResolveFloat(ResolveInitial(diffractionDamageAmountKey, "0"), 0f, 0f, 999999f)
            * ResolveFloat(ResolveInitial(damageMultiplierKey, "100"), 100f, 50f, 200f) / 100f;
        float defaultRawDiffractionDamage = ResolveFloat(ResolveDefault(diffractionDamageAmountKey, "0"), 0f, 0f, 999999f)
            * ResolveFloat(ResolveDefault(damageMultiplierKey, "100"), 100f, 50f, 200f) / 100f;
        float currentDiffractionDamage = currentRawDiffractionDamage * combatEfficiency;
        float initialDiffractionDamage = initialRawDiffractionDamage * combatEfficiency;
        float defaultDiffractionDamage = defaultRawDiffractionDamage * combatEfficiency;
        float currentDiffractionArmorPenetration = ResolveFloat(Resolve(diffractionArmorPenetrationKey, "1"), 1f, 0f, 999999f)
            * ResolveFloat(Resolve(armorPenetrationMultiplierKey, "100"), 100f, 50f, 200f) / 100f;
        float initialDiffractionArmorPenetration = ResolveFloat(ResolveInitial(diffractionArmorPenetrationKey, "1"), 1f, 0f, 999999f)
            * ResolveFloat(ResolveInitial(armorPenetrationMultiplierKey, "100"), 100f, 50f, 200f) / 100f;
        float defaultDiffractionArmorPenetration = ResolveFloat(ResolveDefault(diffractionArmorPenetrationKey, "1"), 1f, 0f, 999999f)
            * ResolveFloat(ResolveDefault(armorPenetrationMultiplierKey, "100"), 100f, 50f, 200f) / 100f;
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_DiffractionRadius_Label",
            value = FormatNumber(currentDiffractionRadius),
            valueForColor = currentDiffractionRadius,
            initialValueForColor = initialDiffractionRadius,
            defaultValueForColor = defaultDiffractionRadius,
            invertColorDirection = true
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_DiffractionDamage_Label",
            value = FormatNumber(currentDiffractionDamage) + " (" + FormatNumber(currentRawDiffractionDamage) + ")",
            valueForColor = currentDiffractionDamage,
            initialValueForColor = initialDiffractionDamage,
            defaultValueForColor = defaultDiffractionDamage,
            invertColorDirection = true
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_DiffractionPenetration_Label",
            value = FormatPercent(currentDiffractionArmorPenetration),
            valueForColor = currentDiffractionArmorPenetration,
            initialValueForColor = initialDiffractionArmorPenetration,
            defaultValueForColor = defaultDiffractionArmorPenetration,
            invertColorDirection = true
        });
    }

    private bool LockedTargetStillValid(DroneRuntimeContext context)
    {
        if (context?.Map == null || lockedTarget == null || lockedTarget.Destroyed || lockedTarget.Dead
            || !lockedTarget.Spawned || lockedTarget.Map != context.Map || !context.IsPawnAttackable(lockedTarget))
        {
            return false;
        }

        if (Instance?.Config?.rangeCells > 0f
            && context.HorizontalDistanceToDrawPos(lockedTarget) > Instance.Config.rangeCells + 0.1f)
        {
            return false;
        }

        return Instance?.Config?.requiresLineOfSight != true
            || GenSight.LineOfSight(context.GetDroneLogicCell(), lockedTarget.Position, context.Map);
    }

    private Vector3 BeamStart(DroneRuntimeContext context)
    {
        Vector3 start = context?.DroneThing?.DrawPos ?? context?.GetDroneLogicCell().ToVector3Shifted() ?? Vector3.zero;
        start.y = AltitudeLayer.MetaOverlays.AltitudeFor();
        return start;
    }

    private Vector3 BeamEnd()
    {
        Vector3 end = state == BeamState.FadeOut
            ? lockedBeamEndPos
            : lockedTarget?.DrawPos ?? lockedBeamEndPos;
        end.y = AltitudeLayer.MetaOverlays.AltitudeFor();
        return end;
    }

    private void EnterFadeOut(int nowTick)
    {
        if (lockedTarget != null)
        {
            lockedBeamEndPos = lockedTarget.DrawPos;
        }

        lockedTarget = null;
        lockedTargetThingId = -1;
        state = BeamState.FadeOut;
        stateStartTick = nowTick;
        lastDamageTick = -999999;
    }

    private void EnterCooldown(int cooldownStartTick)
    {
        state = BeamState.Cooldown;
        stateStartTick = cooldownStartTick;
        lastDamageTick = -999999;
        if (Instance != null)
        {
            Instance.NextExecuteTick = cooldownStartTick + Math.Max(1, Instance.Config?.cooldownTicks ?? 0);
        }
    }
}
