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

internal sealed class AoeHediffSettings
{
    private const string ParamPrefix = "module.aoeHediff.";
    internal const float BaseApplySeverity = 0.5f;

    public string HediffDefName = "MEXY_VisualDisruption";
    public HediffDef HediffDef;
    public float ApplySeverity = 0.5f;
    public float AoeRadiusCells = 1.8f;
    public float SeverityThreshold = 0.5f;
    public float MaxSeverity = -1f;
    public string FleckDefName = "MEXY_InstantFlash";
    public FleckDef FleckDef;
    public int WarmupTicks = 30;
    public int FadeOutMinTicks = 15;
    public int FadeOutMaxTicks = 15;
    public float BeamWidth = 0.35f;
    public float WarmupStartAlpha = 0.2f;
    public float FullAlpha = 0.95f;
    public float TargetHaloScale = 3f;
    public float TargetHaloMaxAlpha = 0.25f;

    public float EffectiveMaxSeverity =>
        MaxSeverity > 0f ? MaxSeverity : (HediffDef?.maxSeverity > 0f ? HediffDef.maxSeverity : float.MaxValue);

    public static AoeHediffSettings FromConfig(ExecuteModuleConfig config)
    {
        AoeHediffSettings settings = new();
        if (config?.parameters != null)
        {
            for (int i = 0; i < config.parameters.Count; i++)
            {
                DecisionParamEntry entry = config.parameters[i];
                string key = entry?.key?.Trim();
                string value = entry?.value?.Trim();
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value)
                    || !key.StartsWith(ParamPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                settings.ApplyParam(key.Substring(ParamPrefix.Length), value);
            }
        }

        settings.ApplySeverity = Mathf.Max(0f, settings.ApplySeverity);
        settings.AoeRadiusCells = Mathf.Max(0.1f, settings.AoeRadiusCells);
        settings.SeverityThreshold = Mathf.Max(0f, settings.SeverityThreshold);
        settings.WarmupTicks = Mathf.Max(1, settings.WarmupTicks);
        settings.FadeOutMinTicks = Mathf.Max(1, settings.FadeOutMinTicks);
        settings.FadeOutMaxTicks = Mathf.Max(settings.FadeOutMinTicks, settings.FadeOutMaxTicks);
        settings.BeamWidth = Mathf.Max(0.01f, settings.BeamWidth);
        settings.WarmupStartAlpha = Mathf.Clamp01(settings.WarmupStartAlpha);
        settings.FullAlpha = Mathf.Clamp01(settings.FullAlpha);
        settings.TargetHaloScale = Mathf.Max(0f, settings.TargetHaloScale);
        settings.TargetHaloMaxAlpha = Mathf.Clamp01(settings.TargetHaloMaxAlpha);
        settings.HediffDef = DefDatabase<HediffDef>.GetNamedSilentFail(settings.HediffDefName);
        settings.FleckDef = DefDatabase<FleckDef>.GetNamedSilentFail(settings.FleckDefName);
        return settings;
    }

    public bool IsEligible(Pawn pawn, out Hediff existing)
    {
        existing = null;
        if (pawn?.health?.hediffSet == null || HediffDef == null)
        {
            return false;
        }

        existing = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDef);
        if (existing == null)
        {
            return true;
        }

        return existing.Severity < SeverityThreshold;
    }

    private void ApplyParam(string name, string value)
    {
        switch (name.ToLowerInvariant())
        {
            case "hediffdef":
                HediffDefName = value;
                break;
            case "applyseverity":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedApplySeverity))
                {
                    ApplySeverity = parsedApplySeverity;
                }
                break;
            case "applyseveritypercent":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedApplySeverityPercent))
                {
                    ApplySeverity = BaseApplySeverity * Mathf.Clamp(parsedApplySeverityPercent, 100f, 200f) / 100f;
                }
                break;
            case "aoeradiuscells":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedRadius))
                {
                    AoeRadiusCells = parsedRadius;
                }
                break;
            case "severitythreshold":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedThreshold))
                {
                    SeverityThreshold = parsedThreshold;
                }
                break;
            case "maxseverity":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedMaxSeverity))
                {
                    MaxSeverity = parsedMaxSeverity;
                }
                break;
            case "fleckdef":
                FleckDefName = value;
                break;
            case "warmupticks":
                if (int.TryParse(value, out int parsedWarmupTicks))
                {
                    WarmupTicks = parsedWarmupTicks;
                }
                break;
            case "fadeoutminticks":
                if (int.TryParse(value, out int parsedFadeOutMinTicks))
                {
                    FadeOutMinTicks = parsedFadeOutMinTicks;
                }
                break;
            case "fadeoutmaxticks":
                if (int.TryParse(value, out int parsedFadeOutMaxTicks))
                {
                    FadeOutMaxTicks = parsedFadeOutMaxTicks;
                }
                break;
            case "beamwidth":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedBeamWidth))
                {
                    BeamWidth = parsedBeamWidth;
                }
                break;
            case "warmupstartalpha":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedWarmupStartAlpha))
                {
                    WarmupStartAlpha = parsedWarmupStartAlpha;
                }
                break;
            case "fullalpha":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedFullAlpha))
                {
                    FullAlpha = parsedFullAlpha;
                }
                break;
            case "targethaloscale":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedTargetHaloScale))
                {
                    TargetHaloScale = parsedTargetHaloScale;
                }
                break;
            case "targethalomaxalpha":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedTargetHaloMaxAlpha))
                {
                    TargetHaloMaxAlpha = parsedTargetHaloMaxAlpha;
                }
                break;
        }
    }
}

[StaticConstructorOnStartup]
internal sealed class AoeHediffExecuteModule : ExecuteModuleBase, IDrawableExecuteModule
{
    private enum BeamState
    {
        Idle,
        Warmup,
        FadeOut
    }

    private static readonly MaterialPropertyBlock PropertyBlock = new();

    private AoeHediffSettings settings = new();
    private BeamState beamState = BeamState.Idle;
    private IntVec3 lockedCenterCell = IntVec3.Invalid;
    private Vector3 lockedCenterPos;
    private int stateStartTick;
    private int fadeOutTicks;
    private bool beamApplied;

    public AoeHediffExecuteModule()
        : base("AoeHediff") { }

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        settings = AoeHediffSettings.FromConfig(instance?.Config);
        ResetBeamState();
    }

    public override void ResetExecutionState()
    {
        base.ResetExecutionState();
        ResetBeamState();
    }

    public override bool CanExecute(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec = null)
    {
        return base.CanExecute(context, target, spec)
            && settings.HediffDef != null
            && settings.ApplySeverity > 0f
            && settings.AoeRadiusCells > 0f;
    }

    public override bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    )
    {
        if (!CanExecute(context, target, spec))
        {
            return false;
        }

        return TryExecuteAtCell(context, drone, caster, target.Position, spec);
    }

    public bool TickWarmupBeam(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        IntVec3 center,
        Vector3 centerWorldPos,
        DecisionUnitSpec spec,
        out bool applied
    )
    {
        applied = beamApplied;
        if (context?.DroneThing == null || context.Map == null || !center.IsValid || !center.InBounds(context.Map))
        {
            ResetBeamState();
            return true;
        }

        int nowTick = Find.TickManager?.TicksGame ?? 0;
        if (beamState == BeamState.Idle)
        {
            if (Instance != null && nowTick < Instance.NextExecuteTick)
            {
                return true;
            }

            if (settings.HediffDef == null || settings.ApplySeverity <= 0f || settings.AoeRadiusCells <= 0f)
            {
                return true;
            }

            lockedCenterCell = center;
            lockedCenterPos = centerWorldPos;
            lockedCenterPos.y = 0f;
            stateStartTick = nowTick;
            fadeOutTicks = 0;
            beamApplied = false;
            beamState = BeamState.Warmup;
        }

        if (beamState == BeamState.Warmup)
        {
            int elapsed = Mathf.Max(0, nowTick - stateStartTick);
            if (elapsed < settings.WarmupTicks)
            {
                return false;
            }

            beamApplied = TryExecuteAtCell(context, drone, caster, lockedCenterCell, spec, false);
            applied = beamApplied;
            fadeOutTicks = Rand.RangeInclusive(settings.FadeOutMinTicks, settings.FadeOutMaxTicks);
            stateStartTick = nowTick;
            beamState = BeamState.FadeOut;
            return false;
        }

        applied = beamApplied;
        if (beamState == BeamState.FadeOut
            && nowTick - stateStartTick >= Mathf.Max(1, fadeOutTicks))
        {
            if (beamApplied && Instance != null)
            {
                int cooldownStartTick = stateStartTick + Mathf.Max(1, fadeOutTicks);
                Instance.NextExecuteTick = cooldownStartTick + Mathf.Max(1, Instance.Config?.cooldownTicks ?? 0);
            }

            ResetBeamState();
            return true;
        }

        return false;
    }

    public void DrawExecutionOverlay(DroneRuntimeContext context)
    {
        if (beamState == BeamState.Idle || context?.Map == null || !lockedCenterCell.IsValid)
        {
            return;
        }

        int nowTick = Find.TickManager?.TicksGame ?? 0;
        float alpha = ResolveBeamAlpha(nowTick);
        if (alpha <= 0f)
        {
            return;
        }

        Vector3 start = BeamStart(context);
        Vector3 end = BeamEnd();
        float drawBeamWidth = settings.BeamWidth * 0.5f;
        Color droneColor = context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.Props?.droneColor
            ?? new Color(0.4f, 0.851f, 1f, 1f);
        Color subBeamColor = droneColor;
        subBeamColor.a = alpha;
        GenDraw_MEXY.DrawBeamPlane(start, end, drawBeamWidth, subBeamColor, MaterialLib.droneBeamMaterial, PropertyBlock);

        Color color = Color.white;
        color.a = alpha;
        Quaternion rot = GenDraw_MEXY.DrawBeamPlane(start, end, drawBeamWidth, color, MaterialLib.droneBeamMaterial, PropertyBlock);

        if (settings.TargetHaloScale <= 0f || settings.TargetHaloMaxAlpha <= 0f)
        {
            return;
        }

        Color haloColor = droneColor;
        haloColor.a = ResolveHaloAlpha(nowTick);
        if (haloColor.a <= 0f)
        {
            return;
        }

        GenDraw_MEXY.DrawTargetHaloPlane(end, rot, settings.TargetHaloScale, haloColor, MaterialLib.droneTargetHaloMaterial, PropertyBlock);
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        if (rows == null)
        {
            return;
        }

        float ReadFloat(string key, float fallback)
        {
            string value = context?.ResolveParamValue?.Invoke(key, fallback.ToString(CultureInfo.InvariantCulture));
            return !string.IsNullOrWhiteSpace(value)
                && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                ? parsed
                : fallback;
        }

        float ReadInitialFloat(string key, float fallback)
        {
            string value = context?.ResolveInitialParamValue?.Invoke(key, fallback.ToString(CultureInfo.InvariantCulture));
            return !string.IsNullOrWhiteSpace(value)
                && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                ? parsed
                : fallback;
        }

        float ReadDefaultFloat(string key, float fallback)
        {
            string value = context?.ResolveDefaultParamValue?.Invoke(key, fallback.ToString(CultureInfo.InvariantCulture));
            return !string.IsNullOrWhiteSpace(value)
                && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                ? parsed
                : fallback;
        }

        string ReadString(string key, string fallback)
        {
            string value = context?.ResolveParamValue?.Invoke(key, fallback);
            return string.IsNullOrWhiteSpace(value) ? fallback : value;
        }

        float applySeverityPercent = Mathf.Clamp(ReadFloat("module.aoeHediff.applySeverityPercent", 100f), 100f, 200f);
        float initialApplySeverityPercent = Mathf.Clamp(ReadInitialFloat("module.aoeHediff.applySeverityPercent", 100f), 100f, 200f);
        float defaultApplySeverityPercent = Mathf.Clamp(ReadDefaultFloat("module.aoeHediff.applySeverityPercent", 100f), 100f, 200f);
        float baseApplySeverity = AoeHediffSettings.BaseApplySeverity * applySeverityPercent / 100f;
        float nonDamageEfficiency = Mathf.Max(0f, context?.NonDamageEfficiency ?? 1f);
        float actualApplySeverity = baseApplySeverity * nonDamageEfficiency;
        float initialApplySeverity = AoeHediffSettings.BaseApplySeverity * initialApplySeverityPercent / 100f * nonDamageEfficiency;
        float defaultApplySeverity = AoeHediffSettings.BaseApplySeverity * defaultApplySeverityPercent / 100f * nonDamageEfficiency;
        float aoeRadius = Mathf.Max(0.1f, ReadFloat("module.aoeHediff.aoeRadiusCells", 1.8f));
        float severityThreshold = Mathf.Max(0f, ReadFloat("module.aoeHediff.severityThreshold", 0.5f));
        float initialSeverityThreshold = Mathf.Max(0f, ReadInitialFloat("module.aoeHediff.severityThreshold", 0.5f));
        float defaultSeverityThreshold = Mathf.Max(0f, ReadDefaultFloat("module.aoeHediff.severityThreshold", 0.5f));
        float maxSeverity = ReadFloat("module.aoeHediff.maxSeverity", 1f);
        string hediffDefName = ReadString("module.aoeHediff.hediffDef", "MEXY_VisualDisruption");
        HediffDef hediffDef = DefDatabase<HediffDef>.GetNamedSilentFail(hediffDefName);
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_AoeHediff_Hediff_Label",
            description = "MEXY_DroneEditor_Info_AoeHediff_Hediff_Description",
            value = hediffDef?.LabelCap.ToString() ?? hediffDefName
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_ApplySeverity_Label",
            description = "MEXY_DroneEditorParameter_ApplySeverity_Description",
            value = actualApplySeverity.ToString("0.###", CultureInfo.InvariantCulture)
                + " (base "
                + baseApplySeverity.ToString("0.###", CultureInfo.InvariantCulture)
                + ")",
            valueForColor = actualApplySeverity,
            initialValueForColor = initialApplySeverity,
            defaultValueForColor = defaultApplySeverity
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_AoeRadius_Label",
            description = "MEXY_DroneEditorParameter_AoeRadius_Description",
            value = aoeRadius.ToString("0.##", CultureInfo.InvariantCulture)
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_SeverityThreshold_Label",
            description = "MEXY_DroneEditorParameter_SeverityThreshold_Description",
            value = severityThreshold.ToString("0.###", CultureInfo.InvariantCulture),
            valueForColor = severityThreshold,
            initialValueForColor = initialSeverityThreshold,
            defaultValueForColor = defaultSeverityThreshold
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_MaxSeverity_Label",
            description = "MEXY_DroneEditorParameter_MaxSeverity_Description",
            value = maxSeverity > 0f
                ? maxSeverity.ToString("0.###", CultureInfo.InvariantCulture)
                : "MEXY_DroneEditor_Info_AoeHediff_HediffMax_Value".Translate()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_AoeHediff_TargetRule_Label",
            description = "MEXY_DroneEditor_Info_AoeHediff_TargetRule_Description",
            value = "MEXY_DroneEditor_Info_AoeHediff_TargetRule_Value".Translate()
        });
    }

    public bool TryExecuteAtCell(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        IntVec3 center,
        DecisionUnitSpec spec = null,
        bool armCooldown = true
    )
    {
        if (context?.DroneThing == null || context.Map == null || !center.IsValid || !center.InBounds(context.Map))
        {
            return false;
        }

        int ticksGame = Find.TickManager?.TicksGame ?? 0;
        if (Instance != null && ticksGame < Instance.NextExecuteTick)
        {
            return false;
        }

        if (settings.HediffDef == null || settings.ApplySeverity <= 0f || settings.AoeRadiusCells <= 0f)
        {
            return false;
        }

        Map map = context.Map;
        Faction refFaction = context.GetReferenceFaction();
        if (map == null || refFaction == null)
        {
            return false;
        }

        float nonDamageEfficiency = Mathf.Max(0f, drone?.TryGetComp<Comp_DemoDroneRuntime>()?.NonDamageEfficiency ?? 1f);
        float effectiveApplySeverity = settings.ApplySeverity * nonDamageEfficiency;
        if (effectiveApplySeverity <= 0f)
        {
            return false;
        }

        int appliedCount = 0;
        foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, settings.AoeRadiusCells, true))
        {
            if (!cell.InBounds(map))
            {
                continue;
            }

            List<Thing> things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is not Pawn pawn
                    || pawn.Dead
                    || !pawn.Spawned
                    || pawn.Map != map
                    || !pawn.HostileTo(refFaction)
                    || !context.IsPawnAttackable(pawn)
                    || !settings.IsEligible(pawn, out Hediff existing)
                    || existing != null && existing.Severity >= settings.EffectiveMaxSeverity - 0.01f)
                {
                    continue;
                }

                ApplyOrRefreshHediff(pawn, existing, effectiveApplySeverity);
                appliedCount++;
            }
        }

        if (appliedCount <= 0)
        {
            return false;
        }

        if (settings.FleckDef != null)
        {
            FleckMaker.Static(center, map, settings.FleckDef);
        }

        DroneCarrierUtility.ConsumeExecuteModuleEnergy(
            context,
            drone,
            new ExecuteModuleConfig { energyCost = (Instance?.Config?.energyCost ?? 0f) * appliedCount },
            spec
        );
        if (armCooldown)
        {
            ArmCooldown();
        }
        return true;
    }

    private void ApplyOrRefreshHediff(Pawn pawn, Hediff existing, float applySeverity)
    {
        float maxSeverity = settings.EffectiveMaxSeverity;
        if (existing == null)
        {
            Hediff created = HediffMaker.MakeHediff(settings.HediffDef, pawn);
            created.Severity = Mathf.Min(maxSeverity, applySeverity);
            pawn.health.AddHediff(created);
            return;
        }

        existing.Severity = Mathf.Min(maxSeverity, existing.Severity + applySeverity);
    }

    private float ResolveBeamAlpha(int nowTick)
    {
        int elapsed = Mathf.Max(0, nowTick - stateStartTick);
        if (beamState == BeamState.Warmup)
        {
            return Mathf.Lerp(
                settings.WarmupStartAlpha,
                settings.FullAlpha,
                Mathf.Clamp01(elapsed / (float)settings.WarmupTicks)
            );
        }

        return beamState == BeamState.FadeOut
            ? Mathf.Lerp(settings.FullAlpha, 0f, Mathf.Clamp01(elapsed / (float)Mathf.Max(1, fadeOutTicks)))
            : 0f;
    }

    private float ResolveHaloAlpha(int nowTick)
    {
        int elapsed = Mathf.Max(0, nowTick - stateStartTick);
        if (beamState == BeamState.Warmup)
        {
            return Mathf.Lerp(
                settings.WarmupStartAlpha,
                settings.TargetHaloMaxAlpha,
                Mathf.Clamp01(elapsed / (float)settings.WarmupTicks)
            );
        }

        return beamState == BeamState.FadeOut
            ? Mathf.Lerp(settings.TargetHaloMaxAlpha, 0f, Mathf.Clamp01(elapsed / (float)Mathf.Max(1, fadeOutTicks)))
            : 0f;
    }

    private Vector3 BeamStart(DroneRuntimeContext context)
    {
        Vector3 start = context?.DroneThing?.DrawPos ?? context?.GetDroneLogicCell().ToVector3Shifted() ?? Vector3.zero;
        start.y = AltitudeLayer.MetaOverlays.AltitudeFor();
        return start;
    }

    private Vector3 BeamEnd()
    {
        Vector3 end = lockedCenterPos;
        end.y = AltitudeLayer.MetaOverlays.AltitudeFor();
        return end;
    }

    private void ResetBeamState()
    {
        beamState = BeamState.Idle;
        lockedCenterCell = IntVec3.Invalid;
        lockedCenterPos = Vector3.zero;
        stateStartTick = 0;
        fadeOutTicks = 0;
        beamApplied = false;
    }
}
