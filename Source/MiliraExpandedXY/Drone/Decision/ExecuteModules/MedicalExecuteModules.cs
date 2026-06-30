using System.Collections.Generic;
using System;
using System.Globalization;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

internal interface IMedicalTreatmentBeamVisualModule
{
    void SetTreatmentBeamActive(Pawn target);

    void ClearTreatmentBeam();
}

internal static class MedicalExecuteTargetUtility
{
    public static bool CanExecuteFriendlyTreatmentTarget(
        DroneRuntimeContext context,
        Pawn target,
        ExecuteModuleInstance instance,
        bool ignoreFaction = false
    )
    {
        if (context?.DroneThing == null || target == null || !context.IsPawnAttackable(target))
        {
            return false;
        }

        int ticksGame = Find.TickManager?.TicksGame ?? 0;
        if (instance != null && ticksGame < instance.NextExecuteTick)
        {
            return false;
        }

        if (!ignoreFaction)
        {
            Faction refFaction = context.GetReferenceFaction();
            if (refFaction == null || target.HostileTo(refFaction))
            {
                return false;
            }

            if (target.Faction != refFaction
                && (target.Faction == null || target.Faction.RelationKindWith(refFaction) != FactionRelationKind.Ally))
            {
                return false;
            }
        }

        if (instance?.Config?.requiresLineOfSight == true
            && !GenSight.LineOfSight(context.GetDroneLogicCell(), target.Position, context.Map))
        {
            return false;
        }

        return true;
    }
}

[StaticConstructorOnStartup]
internal sealed class MedicalTreatmentBeamVisualState
{
    private const float BeamWidth = 0.075f;
    private const float BeamCoreWidthMultiplier = 0.45f;
    private const float BeamAlpha = 0.82f;
    private const float BeamCoreAlpha = 0.58f;

    private static readonly MaterialPropertyBlock PropertyBlock = new();
    private static readonly Color BeamColor = new(0.12f, 1f, 0.58f, BeamAlpha);
    private static readonly Color BeamCoreColor = new(0.78f, 1f, 0.88f, BeamCoreAlpha);

    private Pawn target;
    private int targetThingId = -1;

    public void SetActive(Pawn pawn)
    {
        if (pawn == null)
        {
            Clear();
            return;
        }

        target = pawn;
        targetThingId = pawn.thingIDNumber;
    }

    public void Clear()
    {
        target = null;
        targetThingId = -1;
    }

    public void Draw(DroneRuntimeContext context)
    {
        if (context?.Map == null || target == null || target.thingIDNumber != targetThingId || !context.IsPawnAttackable(target))
        {
            Clear();
            return;
        }

        Vector3 start = context.DroneThing?.DrawPos ?? context.GetDroneLogicWorldPos();
        start.y = AltitudeLayer.MetaOverlays.AltitudeFor();
        Vector3 end = target.DrawPos;
        end.y = start.y;
        GenDraw_MEXY.DrawBeamPlane(start, end, BeamWidth, BeamColor, MaterialLib.droneBeamMaterial, PropertyBlock);
        GenDraw_MEXY.DrawBeamPlane(start, end, BeamWidth * BeamCoreWidthMultiplier, BeamCoreColor, MaterialLib.droneBeamMaterial, PropertyBlock);
    }
}

internal sealed class MedicalTendExecuteModule : ExecuteModuleBase, ITimedTreatmentExecuteModule, IDrawableExecuteModule, IMedicalTreatmentBeamVisualModule
{
    private const string ParamPrefix = "module.medicalTend.";
    private const float InitialTendQualityMin = 0.1f;
    private const float InitialTendQualityMax = 0.5f;

    private readonly List<Hediff> tmpRetendTargets = new();
    private readonly List<Hediff> tmpUntendedTargets = new();
    private readonly MedicalTreatmentBeamVisualState beamVisual = new();

    private int treatmentTicks = 600;
    private float targetQuality = 1f;
    private float retendQualityIncreaseMin = 0.1f;
    private float retendQualityIncreaseMax = 0.2f;
    private float retendQualityBoostMultiplier = 1f;
    private int maxRetendPerExecution = 1;

    public MedicalTendExecuteModule()
        : base("MedicalTend") { }

    public int RequiredTreatmentTicks => treatmentTicks;

    public override void ResetExecutionState()
    {
        base.ResetExecutionState();
        beamVisual.Clear();
    }

    public void SetTreatmentBeamActive(Pawn target)
    {
        beamVisual.SetActive(target);
    }

    public void ClearTreatmentBeam()
    {
        beamVisual.Clear();
    }

    public void DrawExecutionOverlay(DroneRuntimeContext context)
    {
        beamVisual.Draw(context);
    }

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        beamVisual.Clear();
        treatmentTicks = 600;
        targetQuality = 1f;
        retendQualityIncreaseMin = 0.1f;
        retendQualityIncreaseMax = 0.2f;
        retendQualityBoostMultiplier = 1f;
        maxRetendPerExecution = 1;

        if (instance?.Config?.parameters == null)
        {
            return;
        }

        for (int i = 0; i < instance.Config.parameters.Count; i++)
        {
            DecisionParamEntry entry = instance.Config.parameters[i];
            string key = entry?.key?.Trim();
            if (string.IsNullOrWhiteSpace(key) || !key.StartsWith(ParamPrefix, System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string value = entry.value?.Trim();
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            switch (key.Substring(ParamPrefix.Length).ToLowerInvariant())
            {
                case "targetqualitypercent":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedTargetQualityPercent))
                    {
                        targetQuality = Mathf.Clamp(parsedTargetQualityPercent, 80f, 150f) / 100f;
                    }
                    break;
                case "targetquality":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedTargetQuality))
                    {
                        targetQuality = Mathf.Clamp(parsedTargetQuality, 0.8f, 1.5f);
                    }
                    break;
                case "retendqualityincreasemin":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedIncreaseMin))
                    {
                        retendQualityIncreaseMin = Mathf.Max(0f, parsedIncreaseMin);
                    }
                    break;
                case "retendqualityincreasemax":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedIncreaseMax))
                    {
                        retendQualityIncreaseMax = Mathf.Max(0f, parsedIncreaseMax);
                    }
                    break;
                case "treatmentticks":
                    if (int.TryParse(value, out int parsedTreatmentTicks))
                    {
                        treatmentTicks = Mathf.Max(1, parsedTreatmentTicks);
                    }
                    break;
                case "maxretendperexecution":
                    if (int.TryParse(value, out int parsedMaxRetend))
                    {
                        maxRetendPerExecution = Mathf.Max(0, parsedMaxRetend);
                    }
                    break;
                case "retendqualityboostpercent":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedRetendQualityBoostPercent))
                    {
                        retendQualityBoostMultiplier = Mathf.Clamp(parsedRetendQualityBoostPercent, 100f, 150f) / 100f;
                    }
                    break;
            }
        }

        if (retendQualityIncreaseMax < retendQualityIncreaseMin)
        {
            (retendQualityIncreaseMin, retendQualityIncreaseMax) = (retendQualityIncreaseMax, retendQualityIncreaseMin);
        }
    }

    public override bool CanExecute(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec = null)
    {
        bool manualTarget =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.IsManualModuleTarget(spec?.PrimaryExecuteModuleId ?? Id, target) == true;
        if (!MedicalExecuteTargetUtility.CanExecuteFriendlyTreatmentTarget(context, target, Instance, manualTarget))
        {
            return false;
        }

        return TendWoundedAllyUtility.HasMedicalTendWork(target, targetQuality);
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

        CollectMedicalTendTargets(target, tmpUntendedTargets, tmpRetendTargets);
        if (tmpUntendedTargets.Count == 0 && tmpRetendTargets.Count == 0)
        {
            return false;
        }

        int processedCount = 0;
        for (int i = 0; i < tmpUntendedTargets.Count; i++)
        {
            if (TryApplyInitialTreatment(drone, tmpUntendedTargets[i], i))
            {
                DroneCarrierUtility.ConsumeExecuteModuleEnergy(context, drone, Instance?.Config, spec);
                processedCount++;
            }
        }

        for (int i = 0; i < tmpRetendTargets.Count; i++)
        {
            if (TryApplyRetendQualityRoll(drone, tmpRetendTargets[i], tmpUntendedTargets.Count + i))
            {
                DroneCarrierUtility.ConsumeExecuteModuleEnergy(context, drone, Instance?.Config, spec);
                processedCount++;
            }
        }

        if (processedCount > 0)
        {
            ApplySimulatedDoTendSideEffects(context.OwnerPawn, target);
        }

        ArmCooldown();
        return true;
    }

    private void CollectMedicalTendTargets(Pawn target, List<Hediff> outUntended, List<Hediff> outRetend)
    {
        outUntended?.Clear();
        outRetend?.Clear();
        if (outUntended == null || outRetend == null || target?.health?.hediffSet?.hediffs == null || maxRetendPerExecution <= 0)
        {
            return;
        }

        for (int i = 0; i < target.health.hediffSet.hediffs.Count; i++)
        {
            Hediff hediff = target.health.hediffSet.hediffs[i];
            if (TendWoundedAllyUtility.IsMedicalUntendedTarget(hediff))
            {
                outUntended.Add(hediff);
            }
            else if (TendWoundedAllyUtility.IsMedicalRetendTarget(hediff, targetQuality))
            {
                outRetend.Add(hediff);
            }

            if (outUntended.Count + outRetend.Count >= maxRetendPerExecution)
            {
                return;
            }
        }
    }

    private bool TryApplyInitialTreatment(ThingWithComps drone, Hediff hediff, int batchPosition)
    {
        if (!TendWoundedAllyUtility.IsMedicalUntendedTarget(hediff))
        {
            return false;
        }

        float nonDamageEfficiency = Mathf.Max(0f, drone?.TryGetComp<Comp_DemoDroneRuntime>()?.NonDamageEfficiency ?? 1f);
        MedicalTendQualityUtility.ResolveEffectiveQualityRange(
            InitialTendQualityMin,
            InitialTendQualityMax,
            nonDamageEfficiency,
            out float effectiveMinQuality,
            out float effectiveMaxQuality
        );
        float tendQuality = Rand.Range(effectiveMinQuality, effectiveMaxQuality);
        MedicalTendQualityUtility.ApplyTendWithFinalQuality(hediff, tendQuality, tendQuality, batchPosition);
        return true;
    }

    private bool TryApplyRetendQualityRoll(ThingWithComps drone, Hediff hediff, int batchPosition)
    {
        if (!TendWoundedAllyUtility.IsMedicalRetendTarget(hediff, targetQuality))
        {
            return false;
        }

        HediffComp_TendDuration tendComp = hediff.TryGetComp<HediffComp_TendDuration>();
        float currentQuality = Mathf.Max(0f, tendComp?.tendQuality ?? 0f);
        float nonDamageEfficiency = Mathf.Max(1f, drone?.TryGetComp<Comp_DemoDroneRuntime>()?.NonDamageEfficiency ?? 1f);
        float combatBoost = Mathf.Clamp((float)DiminishingUtility.Compute(nonDamageEfficiency, 1.0, 0.5, 1.3), 1f, 1.5f);
        float editorBoost = Mathf.Clamp(retendQualityBoostMultiplier, 1f, 1.5f);
        float combinedBoost = Mathf.Clamp(1f + (combatBoost - 1f) + (editorBoost - 1f), 1f, 2f);
        float qualityIncrease = Rand.Range(retendQualityIncreaseMin, retendQualityIncreaseMax) * combinedBoost;
        float newQuality = Mathf.Min(targetQuality, currentQuality + qualityIncrease);

        MedicalTendQualityUtility.ApplyTendWithFinalQuality(hediff, Mathf.Max(currentQuality, newQuality), targetQuality, batchPosition);
        return true;
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        if (rows == null)
        {
            return;
        }

        int displayTreatmentTicks = Mathf.Max(
            1,
            MedicalTendQualityUtility.ResolveIntParam(context, "module.medicalTend.treatmentTicks", treatmentTicks)
        );
        float displayTargetQuality = Mathf.Clamp(
            MedicalTendQualityUtility.ResolveFloatParam(context, "module.medicalTend.targetQualityPercent", targetQuality * 100f),
            80f,
            150f
        ) / 100f;
        float displayRetendMin = Mathf.Max(
            0f,
            MedicalTendQualityUtility.ResolveFloatParam(context, "module.medicalTend.retendQualityIncreaseMin", retendQualityIncreaseMin)
        );
        float displayRetendMax = Mathf.Max(
            0f,
            MedicalTendQualityUtility.ResolveFloatParam(context, "module.medicalTend.retendQualityIncreaseMax", retendQualityIncreaseMax)
        );
        if (displayRetendMax < displayRetendMin)
        {
            (displayRetendMin, displayRetendMax) = (displayRetendMax, displayRetendMin);
        }

        float displayRetendBoost = Mathf.Clamp(
            MedicalTendQualityUtility.ResolveFloatParam(context, "module.medicalTend.retendQualityBoostPercent", retendQualityBoostMultiplier * 100f),
            100f,
            150f
        ) / 100f;
        int displayWoundsPerUse = Mathf.Max(
            0,
            MedicalTendQualityUtility.ResolveIntParam(context, "module.medicalTend.maxRetendPerExecution", maxRetendPerExecution)
        );
        float nonDamageEfficiency = Mathf.Max(0f, context?.NonDamageEfficiency ?? 1f);
        MedicalTendQualityUtility.ResolveEffectiveQualityRange(
            InitialTendQualityMin,
            InitialTendQualityMax,
            nonDamageEfficiency,
            out float effectiveInitialMin,
            out float effectiveInitialMax
        );

        float combatRetendBoost = Mathf.Clamp(
            (float)DiminishingUtility.Compute(Mathf.Max(1f, nonDamageEfficiency), 1.0, 0.5, 1.3),
            1f,
            1.5f
        );
        float combinedRetendBoost = Mathf.Clamp(1f + (combatRetendBoost - 1f) + (displayRetendBoost - 1f), 1f, 2f);
        float effectiveRetendMin = displayRetendMin * combinedRetendBoost;
        float effectiveRetendMax = displayRetendMax * combinedRetendBoost;

        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_TreatmentTime_Label",
            description = "MEXY_DroneEditor_Info_TreatmentTime_Description",
            value = MedicalTendQualityUtility.FormatTicks(context, displayTreatmentTicks)
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_WoundsPerUse_Label",
            description = "MEXY_DroneEditor_Info_WoundsPerUse_Description",
            value = displayWoundsPerUse.ToString(CultureInfo.InvariantCulture)
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_TargetQuality_Label",
            description = "MEXY_DroneEditor_Info_TargetQuality_Description",
            value = displayTargetQuality.ToStringPercent()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_InitialQuality_Label",
            description = "MEXY_DroneEditor_Info_InitialQuality_Description",
            value = "MEXY_DroneEditor_Info_QualityAtCombat_Value".Translate(
                effectiveInitialMin.ToStringPercent(),
                effectiveInitialMax.ToStringPercent(),
                nonDamageEfficiency.ToStringPercent()
            ).ToString()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_RetendBaseGain_Label",
            description = "MEXY_DroneEditor_Info_RetendBaseGain_Description",
            value = $"{displayRetendMin.ToStringPercent()} - {displayRetendMax.ToStringPercent()}"
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_RetendBoost_Label",
            description = "MEXY_DroneEditor_Info_RetendBoost_Description",
            value = "MEXY_DroneEditor_Info_RetendBoost_Value".Translate(
                combinedRetendBoost.ToStringPercent(),
                combatRetendBoost.ToStringPercent(),
                displayRetendBoost.ToStringPercent()
            ).ToString()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_RetendGain_Label",
            description = "MEXY_DroneEditor_Info_RetendGain_Description",
            value = $"{effectiveRetendMin.ToStringPercent()} - {effectiveRetendMax.ToStringPercent()}"
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_EnergyPerWound_Label",
            description = "MEXY_DroneEditor_Info_EnergyPerWound_Description",
            value = Mathf.Max(0f, context?.BaseEnergyCost ?? 0f).ToString("0.###", CultureInfo.InvariantCulture)
        });
    }

    private static void ApplySimulatedDoTendSideEffects(Pawn doctor, Pawn patient)
    {
        if (patient == null)
        {
            return;
        }

        if (doctor != null
            && doctor.Faction == Faction.OfPlayer
            && patient.Faction != doctor.Faction
            && !patient.IsPrisoner
            && patient.Faction != null)
        {
            patient.mindState.timesGuestTendedToByPlayer++;
        }

        if (doctor != null
            && doctor.RaceProps.Humanlike
            && patient.RaceProps.Animal
            && patient.RaceProps.playerCanChangeMaster
            && RelationsUtility.TryDevelopBondRelation(doctor, patient, 0.004f)
            && doctor.Faction != null
            && doctor.Faction != patient.Faction)
        {
            InteractionWorker_RecruitAttempt.DoRecruit(doctor, patient, useAudiovisualEffects: false);
        }

        patient.records?.Increment(RecordDefOf.TimesTendedTo);
        doctor?.records?.Increment(RecordDefOf.TimesTendedOther);

        if (doctor == patient && doctor != null && !doctor.Dead)
        {
            doctor.mindState.Notify_SelfTended();
        }

        if (ModsConfig.IdeologyActive && doctor?.Ideo != null)
        {
            Precept_Role role = doctor.Ideo.GetRole(doctor);
            if (role?.def.roleEffects != null)
            {
                foreach (RoleEffect roleEffect in role.def.roleEffects)
                {
                    roleEffect.Notify_Tended(doctor, patient);
                }
            }
        }

        if (doctor != null && doctor.Faction == Faction.OfPlayer && doctor != patient)
        {
            QuestUtility.SendQuestTargetSignals(patient.questTags, "PlayerTended", patient.Named("SUBJECT"));
        }
    }
}

internal sealed class MedicalBandageSingleExecuteModule : ExecuteModuleBase, ITimedTreatmentExecuteModule, IDrawableExecuteModule, IMedicalTreatmentBeamVisualModule
{
    private const string ParamPrefix = "module.bandage.";

    private readonly MedicalTreatmentBeamVisualState beamVisual = new();

    private float tendQualityMin = 0.1f;
    private float tendQualityMax = 0.5f;
    private int treatmentTicks = 180;
    private float treatmentSpeedMultiplier = 1f;
    private float treatmentQualityMultiplier = 1f;

    public MedicalBandageSingleExecuteModule()
        : base("MedicalBandageSingle") { }

    public int RequiredTreatmentTicks => Mathf.Max(1, Mathf.RoundToInt(treatmentTicks / Mathf.Max(0.01f, treatmentSpeedMultiplier)));

    public override void ResetExecutionState()
    {
        base.ResetExecutionState();
        beamVisual.Clear();
    }

    public void SetTreatmentBeamActive(Pawn target)
    {
        beamVisual.SetActive(target);
    }

    public void ClearTreatmentBeam()
    {
        beamVisual.Clear();
    }

    public void DrawExecutionOverlay(DroneRuntimeContext context)
    {
        beamVisual.Draw(context);
    }

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        beamVisual.Clear();
        tendQualityMin = 0.1f;
        tendQualityMax = 0.5f;
        treatmentTicks = 180;
        treatmentSpeedMultiplier = 1f;
        treatmentQualityMultiplier = 1f;

        if (instance?.Config?.parameters == null)
        {
            return;
        }

        for (int i = 0; i < instance.Config.parameters.Count; i++)
        {
            DecisionParamEntry entry = instance.Config.parameters[i];
            string key = entry?.key?.Trim();
            if (string.IsNullOrWhiteSpace(key) || !key.StartsWith(ParamPrefix, System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string value = entry.value?.Trim();
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            switch (key.Substring(ParamPrefix.Length).ToLowerInvariant())
            {
                case "tendqualitymin":
                    if (float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedMin))
                    {
                        tendQualityMin = parsedMin;
                    }
                    break;
                case "tendqualitymax":
                    if (float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedMax))
                    {
                        tendQualityMax = parsedMax;
                    }
                    break;
                case "treatmentticks":
                    if (int.TryParse(value, out int parsedTreatmentTicks))
                    {
                        treatmentTicks = Mathf.Max(1, parsedTreatmentTicks);
                    }
                    break;
                case "treatmentspeedpercent":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedTreatmentSpeedPercent))
                    {
                        treatmentSpeedMultiplier = Mathf.Clamp(parsedTreatmentSpeedPercent / 100f, 1f, 3f);
                    }
                    break;
                case "treatmentqualityboostpercent":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedTreatmentQualityBoostPercent))
                    {
                        treatmentQualityMultiplier = Mathf.Clamp(parsedTreatmentQualityBoostPercent / 100f, 1f, 1.5f);
                    }
                    break;
            }
        }

        if (tendQualityMax < tendQualityMin)
        {
            (tendQualityMin, tendQualityMax) = (tendQualityMax, tendQualityMin);
        }
    }

    public override bool CanExecute(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec = null)
    {
        bool manualTarget =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.IsManualModuleTarget(spec?.PrimaryExecuteModuleId ?? Id, target) == true;
        if (!MedicalExecuteTargetUtility.CanExecuteFriendlyTreatmentTarget(context, target, Instance, manualTarget))
        {
            return false;
        }

        return TendWoundedAllyUtility.TryGetBestUntendedInjury(target, out _);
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

        if (!TendWoundedAllyUtility.TryGetBestUntendedInjury(target, out Hediff_Injury injury))
        {
            return false;
        }

        float nonDamageEfficiency = Mathf.Max(0f, drone?.TryGetComp<Comp_DemoDroneRuntime>()?.NonDamageEfficiency ?? 1f);
        float treatmentQualityEfficiency = Mathf.Max(0f, nonDamageEfficiency + treatmentQualityMultiplier - 1f);
        MedicalTendQualityUtility.ResolveEffectiveQualityRange(tendQualityMin, tendQualityMax, treatmentQualityEfficiency, out float effectiveMinQuality, out float effectiveMaxQuality);
        float tendQuality = Rand.Range(effectiveMinQuality, effectiveMaxQuality);
        MedicalTendQualityUtility.ApplyTendWithFinalQuality(injury, tendQuality, tendQuality);
        DroneCarrierUtility.ConsumeExecuteModuleEnergy(context, drone, Instance?.Config, spec);
        ArmCooldown();
        return true;
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        if (rows == null)
        {
            return;
        }

        int displayTreatmentTicks = Mathf.Max(1, MedicalTendQualityUtility.ResolveIntParam(context, "module.bandage.treatmentTicks", treatmentTicks));
        float displayTreatmentSpeedMultiplier = Mathf.Clamp(MedicalTendQualityUtility.ResolveFloatParam(context, "module.bandage.treatmentSpeedPercent", treatmentSpeedMultiplier * 100f) / 100f, 1f, 3f);
        float displayTreatmentQualityMultiplier = Mathf.Clamp(MedicalTendQualityUtility.ResolveFloatParam(context, "module.bandage.treatmentQualityBoostPercent", treatmentQualityMultiplier * 100f) / 100f, 1f, 1.5f);
        float displayMinQuality = MedicalTendQualityUtility.ResolveFloatParam(context, "module.bandage.tendQualityMin", tendQualityMin);
        float displayMaxQuality = MedicalTendQualityUtility.ResolveFloatParam(context, "module.bandage.tendQualityMax", tendQualityMax);
        if (displayMaxQuality < displayMinQuality)
        {
            (displayMinQuality, displayMaxQuality) = (displayMaxQuality, displayMinQuality);
        }

        float nonDamageEfficiency = Mathf.Max(0f, context?.NonDamageEfficiency ?? 1f);
        float treatmentQualityEfficiency = Mathf.Max(0f, nonDamageEfficiency + displayTreatmentQualityMultiplier - 1f);
        int effectiveTreatmentTicks = Mathf.Max(1, Mathf.RoundToInt(displayTreatmentTicks / Mathf.Max(0.01f, displayTreatmentSpeedMultiplier)));
        MedicalTendQualityUtility.ResolveEffectiveQualityRange(displayMinQuality, displayMaxQuality, treatmentQualityEfficiency, out float effectiveMinQuality, out float effectiveMaxQuality);
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_TreatmentSpeed_Label",
            description = "MEXY_DroneEditor_Info_TreatmentSpeed_Description",
            value = displayTreatmentSpeedMultiplier.ToStringPercent()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_TreatmentTime_Label",
            description = "MEXY_DroneEditor_Info_TreatmentTime_Description",
            value = MedicalTendQualityUtility.FormatTicks(context, effectiveTreatmentTicks)
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_WoundsPerUse_Label",
            description = "MEXY_DroneEditor_Info_WoundsPerUse_Description",
            value = "1"
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_QualityBoost_Label",
            description = "MEXY_DroneEditor_Info_QualityBoost_Description",
            value = displayTreatmentQualityMultiplier.ToStringPercent()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_BaseQuality_Label",
            description = "MEXY_DroneEditor_Info_BaseQuality_Description",
            value = "MEXY_DroneEditor_Info_BaseQuality_Value".Translate(
                displayMinQuality.ToStringPercent(),
                displayMaxQuality.ToStringPercent(),
                MedicalTendQualityUtility.BaselineTendQuality.ToStringPercent()
            ).ToString()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_EffectiveQuality_Label",
            description = "MEXY_DroneEditor_Info_EffectiveQuality_Description",
            value = "MEXY_DroneEditor_Info_EffectiveQuality_Value".Translate(
                effectiveMinQuality.ToStringPercent(),
                effectiveMaxQuality.ToStringPercent(),
                nonDamageEfficiency.ToStringPercent(),
                displayTreatmentQualityMultiplier.ToStringPercent()
            ).ToString()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_EnergyPerWound_Label",
            description = "MEXY_DroneEditor_Info_EnergyPerWound_Description",
            value = Mathf.Max(0f, context?.BaseEnergyCost ?? 0f).ToString("0.###", CultureInfo.InvariantCulture)
        });
    }

}

internal static class MedicalTendQualityUtility
{
    public const float BaselineTendQuality = 0.3f;

    public static void ResolveEffectiveQualityRange(
        float baseMinQuality,
        float baseMaxQuality,
        float combatEfficiency,
        out float effectiveMinQuality,
        out float effectiveMaxQuality
    )
    {
        float efficiencyBonus = Mathf.Max(0f, combatEfficiency) - 1f;
        effectiveMinQuality = Mathf.Clamp(baseMinQuality * (1f + efficiencyBonus * 4f), 0f, BaselineTendQuality);
        effectiveMaxQuality = Mathf.Max(
            effectiveMinQuality,
            Mathf.Max(0f, baseMaxQuality * (1f + efficiencyBonus / 3f))
        );
    }

    public static int ResolveIntParam(ExecuteModuleEditorInfoContext context, string key, int fallback)
    {
        string raw = context?.ResolveParamValue?.Invoke(key, fallback.ToString(CultureInfo.InvariantCulture));
        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : fallback;
    }

    public static float ResolveFloatParam(ExecuteModuleEditorInfoContext context, string key, float fallback)
    {
        string raw = context?.ResolveParamValue?.Invoke(key, fallback.ToString(CultureInfo.InvariantCulture));
        return float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
            ? parsed
            : fallback;
    }

    public static string FormatTicks(ExecuteModuleEditorInfoContext context, int ticks) =>
        context?.FormatTicks?.Invoke(ticks) ?? ticks.ToString(CultureInfo.InvariantCulture) + " ticks";

    public static void ApplyTendWithFinalQuality(Hediff hediff, float finalQuality, float maxQuality, int batchPosition = 0)
    {
        if (hediff == null)
        {
            return;
        }

        float clampedQuality = Mathf.Clamp(finalQuality, 0f, maxQuality);
        hediff.Tended(clampedQuality, maxQuality, batchPosition == 0 ? 1 : batchPosition);

        HediffComp_TendDuration tendComp = hediff.TryGetComp<HediffComp_TendDuration>();
        if (tendComp != null && !Mathf.Approximately(tendComp.tendQuality, clampedQuality))
        {
            tendComp.tendQuality = clampedQuality;
            hediff.pawn?.health?.Notify_HediffChanged(hediff);
        }

        if (batchPosition == 0 && hediff.pawn?.Spawned == true)
        {
            string text = "TextMote_Tended".Translate(hediff.Label).CapitalizeFirst() + "\n"
                + "Quality".Translate() + " " + clampedQuality.ToStringPercent();
            MoteMaker.ThrowText(hediff.pawn.DrawPos, hediff.pawn.Map, text, Color.white, 3.65f);
        }
    }
}

internal sealed class PersonalShieldExecuteModule : ExecuteModuleBase, ITimedTreatmentExecuteModule
{
    public const string PsychicShroudEnabledParamKey = "module.personalShield.psychicShroudEnabled";
    public const string AllowPsylinkTargetWithPsychicShroudParamKey = "module.personalShield.allowPsylinkTargetWithPsychicShroud";
    public const string HardeningEnabledParamKey = "module.personalShield.hardeningEnabled";
    public const int DefaultRefreshIntervalTicks = 30;
    public const int DefaultShieldLifetimeTicks = 32;

    private bool psychicShroudEnabled;
    private bool allowPsylinkTargetWithPsychicShroud;
    private bool hardeningEnabled;

    public PersonalShieldExecuteModule()
        : base("PersonalShield") { }

    public int RequiredTreatmentTicks => DefaultRefreshIntervalTicks;

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        psychicShroudEnabled = false;
        allowPsylinkTargetWithPsychicShroud = false;
        hardeningEnabled = false;

        if (instance?.Config?.parameters == null)
        {
            return;
        }

        for (int i = 0; i < instance.Config.parameters.Count; i++)
        {
            DecisionParamEntry entry = instance.Config.parameters[i];
            string key = entry?.key?.Trim();
            string value = entry?.value?.Trim();
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            if (string.Equals(key, PsychicShroudEnabledParamKey, StringComparison.OrdinalIgnoreCase)
                && bool.TryParse(value, out bool parsedPsychicShroud))
            {
                psychicShroudEnabled = parsedPsychicShroud;
            }
            else if (string.Equals(key, AllowPsylinkTargetWithPsychicShroudParamKey, StringComparison.OrdinalIgnoreCase)
                && bool.TryParse(value, out bool parsedAllowPsylink))
            {
                allowPsylinkTargetWithPsychicShroud = parsedAllowPsylink;
            }
            else if (string.Equals(key, HardeningEnabledParamKey, StringComparison.OrdinalIgnoreCase)
                && bool.TryParse(value, out bool parsedHardening))
            {
                hardeningEnabled = parsedHardening;
            }
        }
    }

    public override bool CanExecute(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec = null)
    {
        if (!base.CanExecute(context, target, spec) || target?.health == null)
        {
            return false;
        }

        return !psychicShroudEnabled
            || allowPsylinkTargetWithPsychicShroud
            || target.GetPsylinkLevel() <= 0;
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

        int lifetimeTicks = Mathf.Max(
            DefaultShieldLifetimeTicks,
            spec?.GetInt("tactic.shield.hediffLifetimeTicks", DefaultShieldLifetimeTicks) ?? DefaultShieldLifetimeTicks
        );
        Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(Defof_MEXY.MEXY_DronePersonalShield);
        if (existing == null)
        {
            Hediff created = HediffMaker.MakeHediff(Defof_MEXY.MEXY_DronePersonalShield, target);
            if (created is not Hediff_DamageAbsorber absorber)
            {
                return false;
            }

            ConfigureShieldAbsorber(absorber, context, drone);
            target.health.AddHediff(absorber);
            RefreshDuration(absorber, lifetimeTicks);
        }
        else if (existing is Hediff_DamageAbsorber existingAbsorber)
        {
            ConfigureShieldAbsorber(existingAbsorber, context, drone);
            RefreshDuration(existingAbsorber, lifetimeTicks);
        }
        else
        {
            return false;
        }

        if (psychicShroudEnabled)
        {
            ApplyOrRefreshPsychicShroud(target, lifetimeTicks);
        }

        ArmCooldown();
        return true;
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        if (rows == null)
        {
            return;
        }

        bool sameFactionOnly = ResolveBool(context, "tactic.shield.sameFactionOnly", true);
        bool prioritizeDowned = ResolveBool(context, "tactic.shield.prioritizeDownedTargets", true);
        bool allowDownedRetarget = ResolveBool(context, "tactic.shield.allowDownedRetarget", true);
        bool showPsychicShroud = ResolveBool(context, PsychicShroudEnabledParamKey, false);
        bool showAllowPsylink = ResolveBool(context, AllowPsylinkTargetWithPsychicShroudParamKey, false);
        bool showHardening = ResolveBool(context, HardeningEnabledParamKey, false);
        bool initialPsychicShroud = ResolveBool(context, PsychicShroudEnabledParamKey, false, context?.ResolveInitialParamValue);
        bool defaultPsychicShroud = ResolveBool(context, PsychicShroudEnabledParamKey, false, context?.ResolveDefaultParamValue);
        bool initialHardening = ResolveBool(context, HardeningEnabledParamKey, false, context?.ResolveInitialParamValue);
        bool defaultHardening = ResolveBool(context, HardeningEnabledParamKey, false, context?.ResolveDefaultParamValue);

        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_TargetScope_Label",
            description = "MEXY_DroneEditor_Info_TargetScope_Description",
            value = (sameFactionOnly ? "MEXY_DroneEditor_Info_TargetScope_SameFaction" : "MEXY_DroneEditor_Info_TargetScope_Friendly").Translate().ToString()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_DownedPriority_Label",
            description = "MEXY_DroneEditor_Info_DownedPriority_Description",
            value = FormatOnOff(prioritizeDowned)
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_DownedRetarget_Label",
            description = "MEXY_DroneEditor_Info_DownedRetarget_Description",
            value = FormatOnOff(allowDownedRetarget)
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_PsychicShroud_Label",
            description = "MEXY_DroneEditor_Info_PsychicShroud_Description",
            value = FormatOnOff(showPsychicShroud),
            valueForColor = showPsychicShroud ? 1f : 0f,
            initialValueForColor = initialPsychicShroud ? 1f : 0f,
            defaultValueForColor = defaultPsychicShroud ? 1f : 0f,
            invertColorDirection = true
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_PsylinkTargets_Label",
            description = "MEXY_DroneEditor_Info_PsylinkTargets_Description",
            value = (showPsychicShroud && !showAllowPsylink ? "MEXY_DroneEditor_Info_PsylinkTargets_Excluded" : "MEXY_DroneEditor_Info_PsylinkTargets_Allowed").Translate().ToString()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_ShieldHardening_Label",
            description = "MEXY_DroneEditor_Info_ShieldHardening_Description",
            value = FormatOnOff(showHardening),
            valueForColor = showHardening ? 1f : 0f,
            initialValueForColor = initialHardening ? 1f : 0f,
            defaultValueForColor = defaultHardening ? 1f : 0f,
            invertColorDirection = true
        });
        if (showHardening)
        {
            float hardeningCap = Hediff_DronePersonalShield.HardenedMaxBillableDamagePerHit;
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditor_Info_HardeningBillableDamageCap_Label",
                description = "MEXY_DroneEditor_Info_HardeningBillableDamageCap_Description",
                value = hardeningCap.ToString("0.##", CultureInfo.InvariantCulture),
                valueForColor = hardeningCap,
                initialValueForColor = hardeningCap,
                defaultValueForColor = hardeningCap
            });
        }
    }

    private void ConfigureShieldAbsorber(Hediff_DamageAbsorber absorber, DroneRuntimeContext context, ThingWithComps drone)
    {
        absorber.invincible = true;
        absorber.suppressAbsorbText = true;
        absorber.maxAbsorption = Mathf.Max(absorber.maxAbsorption, 999999999f);
        absorber.remainingAbsorption = absorber.maxAbsorption;
        if (absorber is Hediff_DronePersonalShield droneShield)
        {
            droneShield.hardeningEnabled = hardeningEnabled;
            droneShield.maintainerOwnerPawnId = context?.OwnerPawn?.thingIDNumber ?? -1;
            droneShield.maintainerDroneThingId = drone?.thingIDNumber ?? -1;
            droneShield.maintainerCombatEfficiency = Mathf.Max(
                0.01f,
                drone?.TryGetComp<Comp_DemoDroneRuntime>()?.NonDamageEfficiency ?? 1f
            );
        }
    }

    private static void ApplyOrRefreshPsychicShroud(Pawn target, int lifetimeTicks)
    {
        if (target?.health?.hediffSet == null || Defof_MEXY.MEXY_DronePsychicShroud == null)
        {
            return;
        }

        Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(Defof_MEXY.MEXY_DronePsychicShroud);
        if (existing == null)
        {
            existing = HediffMaker.MakeHediff(Defof_MEXY.MEXY_DronePsychicShroud, target);
            target.health.AddHediff(existing);
        }

        RefreshDuration(existing, lifetimeTicks);
    }

    private static void RefreshDuration(Hediff hediff, int lifetimeTicks)
    {
        HediffComp_Disappears disappears = hediff?.TryGetComp<HediffComp_Disappears>();
        if (disappears != null)
        {
            disappears.ticksToDisappear = Mathf.Max(1, lifetimeTicks);
        }
    }

    private static bool ResolveBool(
        ExecuteModuleEditorInfoContext context,
        string key,
        bool fallback,
        Func<string, string, string> resolver = null
    )
    {
        string raw = (resolver ?? context?.ResolveParamValue)?.Invoke(key, fallback ? bool.TrueString : bool.FalseString);
        return bool.TryParse(raw, out bool parsed) ? parsed : fallback;
    }

    private static string FormatOnOff(bool value) =>
        (value ? "MEXY_DroneEditor_Info_SwitchOn" : "MEXY_DroneEditor_Info_SwitchOff").Translate().ToString();
}
