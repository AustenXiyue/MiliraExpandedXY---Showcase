using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

[StaticConstructorOnStartup]
internal sealed class CraftingBeamExecuteModule : ExecuteModuleBase, IExecuteModuleThingTarget, IDrawableExecuteModule
{
    private const string ParamPrefix = "module.craftingBeam.";
    private static readonly MaterialPropertyBlock PropertyBlock = new();
    private static readonly AccessTools.FieldRef<JobDriver_DoBill, float> DriverWorkLeftRef;
    private static readonly AccessTools.FieldRef<UnfinishedThing, float> UnfinishedWorkLeftRef;
    private const int DefaultWorkIntervalTicks = 1;
    private const float DefaultWorkPerTick = 2f;
    private const float QualityWorkOwnerSpeedFactor = 0.25f;

    private enum BeamState
    {
        Idle,
        Warmup,
        Firing,
        FadeOut,
        Cooldown
    }

    private BeamState state = BeamState.Idle;
    private CraftingAssistTarget lockedCraftingTarget;
    private Thing lockedBeamTarget;
    private int lockedBeamTargetThingId = -1;
    private int stateStartTick;
    private int lastWorkTick = -999999;
    private int warmupTicks = 30;
    private int fadeOutTicks = 15;
    private int workIntervalTicks = DefaultWorkIntervalTicks;
    private float workPerTick = DefaultWorkPerTick;
    private bool enableQualityWork;
    private float beamWidth = 0.225f;
    private float warmupStartAlpha = 0.2f;
    private float fullAlpha = 0.85f;
    private float targetHaloScale = 2f;
    private float targetHaloMaxAlpha = 0.2f;
    private Vector3 lockedBeamEndPos;

    internal bool QualityWorkEnabled => enableQualityWork;

    static CraftingBeamExecuteModule()
    {
        try
        {
            DriverWorkLeftRef = AccessTools.FieldRefAccess<JobDriver_DoBill, float>("workLeft");
            UnfinishedWorkLeftRef = AccessTools.FieldRefAccess<UnfinishedThing, float>("workLeft");
        }
        catch (Exception)
        {
            DriverWorkLeftRef = null;
            UnfinishedWorkLeftRef = null;
        }
    }

    public CraftingBeamExecuteModule()
        : base("CraftingBeam") { }

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        state = BeamState.Idle;
        lockedCraftingTarget = default;
        lockedBeamTarget = null;
        lockedBeamTargetThingId = -1;
        lockedBeamEndPos = Vector3.zero;
        stateStartTick = 0;
        lastWorkTick = -999999;
        warmupTicks = 30;
        fadeOutTicks = 15;
        workIntervalTicks = DefaultWorkIntervalTicks;
        workPerTick = DefaultWorkPerTick;
        enableQualityWork = false;
        beamWidth = 0.225f;
        warmupStartAlpha = 0.2f;
        fullAlpha = 0.85f;
        targetHaloScale = 2f;
        targetHaloMaxAlpha = 0.2f;

        if (instance?.Config?.parameters == null)
        {
            return;
        }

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
                case "workintervalticks":
                    if (int.TryParse(value, out int parsedWorkIntervalTicks))
                    {
                        workIntervalTicks = Math.Max(1, parsedWorkIntervalTicks);
                    }
                    break;
                case "workpertick":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedWorkPerTick))
                    {
                        workPerTick = Math.Max(0f, parsedWorkPerTick);
                    }
                    break;
                case "enablequalitywork":
                    if (bool.TryParse(value, out bool parsedEnableQualityWork))
                    {
                        enableQualityWork = parsedEnableQualityWork;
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
                case "targethaloscale":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedTargetHaloScale))
                    {
                        targetHaloScale = Math.Max(0.01f, parsedTargetHaloScale);
                    }
                    break;
                case "targethalomaxalpha":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedTargetHaloMaxAlpha))
                    {
                        targetHaloMaxAlpha = Mathf.Clamp01(parsedTargetHaloMaxAlpha);
                    }
                    break;
            }
        }
    }

    public override void ResetExecutionState()
    {
        base.ResetExecutionState();
        state = BeamState.Idle;
        lockedCraftingTarget = default;
        lockedBeamTarget = null;
        lockedBeamTargetThingId = -1;
        lockedBeamEndPos = Vector3.zero;
        stateStartTick = 0;
        lastWorkTick = -999999;
    }

    public override bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    )
    {
        return false;
    }

    public bool CanExecuteThingTarget(DroneRuntimeContext context, Thing target, DecisionUnitSpec spec = null)
    {
        if (context?.DroneThing == null || target == null)
        {
            return false;
        }

        if (DriverWorkLeftRef == null || UnfinishedWorkLeftRef == null)
        {
            return false;
        }

        if (!CraftingAssistTargeting.TryResolveOwnerCraftingTarget(context, out CraftingAssistTarget craftingTarget))
        {
            return false;
        }

        if (craftingTarget.BeamTarget == null || target.thingIDNumber != craftingTarget.BeamTarget.thingIDNumber)
        {
            return false;
        }

        if (enableQualityWork && !CraftingAssistTargeting.CanReceiveQualityWork(craftingTarget))
        {
            return false;
        }

        if (Instance?.Config?.rangeCells > 0f
            && context.HorizontalDistanceToDrawPos(craftingTarget.BeamTarget) > Instance.Config.rangeCells + 0.1f)
        {
            return false;
        }

        if (Instance?.Config?.requiresLineOfSight == true
            && !GenSight.LineOfSight(context.GetDroneLogicCell(), craftingTarget.BeamTarget.Position, context.Map))
        {
            return false;
        }

        int ticksGame = Find.TickManager?.TicksGame ?? 0;
        return Instance == null || ticksGame >= Instance.NextExecuteTick;
    }

    public bool TryExecuteThingTarget(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Thing target,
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

        if (state == BeamState.Cooldown && Instance != null && nowTick >= Instance.NextExecuteTick)
        {
            state = BeamState.Idle;
        }

        if (state == BeamState.Warmup || state == BeamState.Firing)
        {
            if (target == null || target.thingIDNumber != lockedBeamTargetThingId)
            {
                EnterFadeOut(nowTick);
                return false;
            }

            lockedBeamEndPos = CraftingAssistTargeting.BeamTargetDrawPos(lockedCraftingTarget);
            TickActiveBeam(context, nowTick, spec);
            return true;
        }

        if (!CanExecuteThingTarget(context, target, spec))
        {
            return false;
        }

        CraftingAssistTargeting.TryResolveOwnerCraftingTarget(context, out lockedCraftingTarget);
        lockedBeamTarget = lockedCraftingTarget.BeamTarget;
        lockedBeamTargetThingId = lockedBeamTarget.thingIDNumber;
        lockedBeamEndPos = CraftingAssistTargeting.BeamTargetDrawPos(lockedCraftingTarget);
        state = BeamState.Warmup;
        stateStartTick = nowTick;
        lastWorkTick = nowTick - workIntervalTicks;
        TickActiveBeam(context, nowTick, spec);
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
            ?? new Color(0.78f, 1f, 0.84f, 1f);
        droneColor.a = alpha;
        GenDraw_MEXY.DrawBeamPlane(start, end, drawBeamWidth, droneColor, MaterialLib.droneBeamMaterial, PropertyBlock);

        Color color = Color.white;
        color.a = alpha;
        Quaternion rot = GenDraw_MEXY.DrawBeamPlane(start, end, drawBeamWidth, color, MaterialLib.droneBeamMaterial, PropertyBlock);

        if (targetHaloScale > 0f && targetHaloMaxAlpha > 0f)
        {
            Color haloColor = droneColor;
            haloColor.a = state == BeamState.Warmup
                ? Mathf.Lerp(warmupStartAlpha, targetHaloMaxAlpha, Mathf.Clamp01(elapsed / (float)warmupTicks))
                : state == BeamState.FadeOut
                    ? Mathf.Lerp(targetHaloMaxAlpha, 0f, Mathf.Clamp01(elapsed / (float)fadeOutTicks))
                : targetHaloMaxAlpha;
            GenDraw_MEXY.DrawTargetHaloPlane(end, rot, targetHaloScale, haloColor, MaterialLib.droneTargetHaloMaterial, PropertyBlock);
        }
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        if (rows == null)
        {
            return;
        }

        float displayedWorkPerTick = workPerTick;
        string workPerTickText = context?.ResolveParamValue?.Invoke("module.craftingBeam.workPerTick", workPerTick.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(workPerTickText)
            && float.TryParse(workPerTickText, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedWorkPerTick))
        {
            displayedWorkPerTick = Math.Max(0f, parsedWorkPerTick);
        }

        bool displayedQualityMode = enableQualityWork;
        string qualityModeText = context?.ResolveParamValue?.Invoke("module.craftingBeam.enableQualityWork", enableQualityWork.ToString());
        if (!string.IsNullOrWhiteSpace(qualityModeText)
            && bool.TryParse(qualityModeText, out bool parsedQualityMode))
        {
            displayedQualityMode = parsedQualityMode;
        }

        float nonDamageEfficiency = Mathf.Max(0f, context?.NonDamageEfficiency ?? 1f);
        float displayedActualWorkPerTick = displayedWorkPerTick * nonDamageEfficiency;
        float energyPerWork = Mathf.Max(0f, context?.BaseEnergyCost ?? Instance?.Config?.energyCost ?? 0f);
        float displayedBaseWorkPerSecond = displayedWorkPerTick * 60f;
        float displayedActualWorkPerSecond = displayedActualWorkPerTick * 60f;
        float displayedEnergyPerSecond = displayedBaseWorkPerSecond * energyPerWork;
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_WorkBonusPerSecond_Label",
            description = "MEXY_DroneEditor_Info_WorkBonusPerSecond_Description",
            value = "MEXY_DroneEditor_Info_WorkBonusPerSecond_Value".Translate(
                displayedActualWorkPerSecond.ToString("0.##", CultureInfo.InvariantCulture),
                displayedBaseWorkPerSecond.ToString("0.##", CultureInfo.InvariantCulture)
            ).ToString(),
            valueForColor = displayedActualWorkPerSecond,
            initialValueForColor = displayedActualWorkPerSecond,
            defaultValueForColor = displayedActualWorkPerSecond,
            invertColorDirection = true
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_OperationEnergyPerSec_Label",
            description = "MEXY_DroneEditor_Info_OperationEnergyPerSec_Description",
            value = displayedEnergyPerSecond.ToString("0.###", CultureInfo.InvariantCulture)
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditor_Info_Mode_Label",
            description = "MEXY_DroneEditor_Info_CraftingMode_Description",
            value = (displayedQualityMode
                ? "MEXY_DroneEditor_Info_CraftingMode_QualityWork"
                : "MEXY_DroneEditor_Info_CraftingMode_SpeedWork").Translate().ToString()
        });
    }

    private void TickActiveBeam(DroneRuntimeContext context, int nowTick, DecisionUnitSpec spec)
    {
        int elapsed = Math.Max(0, nowTick - stateStartTick);
        if (state == BeamState.Warmup)
        {
            if (elapsed >= warmupTicks)
            {
                state = BeamState.Firing;
                stateStartTick = nowTick;
                lastWorkTick = nowTick;
            }

            return;
        }

        if (nowTick - lastWorkTick >= workIntervalTicks)
        {
            int elapsedWorkTicks = nowTick - lastWorkTick;
            if (!LockedTargetStillValid(context))
            {
                EnterFadeOut(nowTick);
                return;
            }

            ApplyCraftingWork(context, elapsedWorkTicks, spec);
            lastWorkTick = nowTick;
        }
    }

    private void ApplyCraftingWork(DroneRuntimeContext context, int elapsedTicks, DecisionUnitSpec spec)
    {
        elapsedTicks = Math.Max(1, elapsedTicks);
        if (enableQualityWork)
        {
            if (!CraftingAssistTargeting.CanReceiveQualityWork(lockedCraftingTarget))
            {
                EnterFadeOut(Find.TickManager?.TicksGame ?? 0);
                return;
            }

            ApplyQualityWork(context, elapsedTicks, spec);
            return;
        }

        float baseWork = workPerTick * elapsedTicks;
        float nonDamageEfficiency = Mathf.Max(0f, context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.NonDamageEfficiency ?? 1f);
        float actualWork = baseWork * nonDamageEfficiency;
        if (baseWork <= 0f || actualWork <= 0f)
        {
            return;
        }

        JobDriver_DoBill driver = lockedCraftingTarget.Driver;
        float current = DriverWorkLeftRef(driver);
        if (current <= 0.01f)
        {
            EnterFadeOut(Find.TickManager?.TicksGame ?? 0);
            return;
        }

        float delta = Mathf.Min(current, actualWork);
        ConsumeWorkEnergy(context, baseWork * (delta / actualWork), spec);
        DriverWorkLeftRef(driver) = Mathf.Max(0f, current - delta);

        UnfinishedThing unfinishedThing = lockedCraftingTarget.UnfinishedThing;
        if (unfinishedThing != null && !unfinishedThing.Destroyed)
        {
            float unfinishedCurrent = UnfinishedWorkLeftRef(unfinishedThing);
            UnfinishedWorkLeftRef(unfinishedThing) = Mathf.Max(0f, unfinishedCurrent - delta);
        }

        if (DriverWorkLeftRef(driver) <= 0.01f)
        {
            EnterFadeOut(Find.TickManager?.TicksGame ?? 0);
        }
    }

    private void ApplyQualityWork(DroneRuntimeContext context, int elapsedTicks, DecisionUnitSpec spec)
    {
        UnfinishedThing unfinishedThing = lockedCraftingTarget.UnfinishedThing;
        RecipeDef recipe = unfinishedThing?.Recipe;
        Pawn owner = context?.OwnerPawn;
        if (unfinishedThing == null || recipe == null || owner == null)
        {
            return;
        }

        Comp_CraftingQualityWork comp = unfinishedThing.TryGetComp<Comp_CraftingQualityWork>();
        if (comp == null)
        {
            return;
        }

        float ownerWorkPerTick = recipe.workSpeedStat == null ? 1f : owner.GetStatValue(recipe.workSpeedStat);
        if (recipe.workTableSpeedStat != null && lockedCraftingTarget.Driver?.BillGiver is Building_WorkTable workTable)
        {
            ownerWorkPerTick *= workTable.GetStatValue(recipe.workTableSpeedStat);
        }

        float baseWork = ownerWorkPerTick * QualityWorkOwnerSpeedFactor * elapsedTicks;
        float nonDamageEfficiency = Mathf.Max(0f, context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.NonDamageEfficiency ?? 1f);
        float actualWork = baseWork * nonDamageEfficiency;
        float maxWork = Comp_CraftingQualityWork.MaxQualityWork(unfinishedThing);
        if (baseWork <= 0f || actualWork <= 0f || maxWork <= 0f)
        {
            return;
        }

        if (comp.TryAddQualityWork(actualWork, maxWork, out float acceptedActualWork))
        {
            ConsumeWorkEnergy(context, baseWork * (acceptedActualWork / actualWork), spec);
        }
    }

    private void ConsumeWorkEnergy(DroneRuntimeContext context, float chargedBaseWork, DecisionUnitSpec spec)
    {
        if (chargedBaseWork <= 0f || context?.DroneThing == null)
        {
            return;
        }

        DroneCarrierUtility.ConsumeExecuteModuleEnergy(
            context,
            context.DroneThing,
            new ExecuteModuleConfig { energyCost = chargedBaseWork * Mathf.Max(0f, Instance?.Config?.energyCost ?? 0f) },
            spec
        );
    }

    private bool LockedTargetStillValid(DroneRuntimeContext context)
    {
        if (!CraftingAssistTargeting.TryResolveOwnerCraftingTarget(context, out CraftingAssistTarget current)
            || !CraftingAssistTargeting.MatchesLockedTarget(current, lockedCraftingTarget))
        {
            return false;
        }

        lockedCraftingTarget = current;
        lockedBeamTarget = current.BeamTarget;
        return lockedBeamTarget != null
            && !lockedBeamTarget.Destroyed
            && lockedBeamTarget.Spawned
            && (!enableQualityWork || CraftingAssistTargeting.CanReceiveQualityWork(current))
            && (Instance?.Config?.rangeCells <= 0f
                || context.HorizontalDistanceToDrawPos(lockedBeamTarget) <= Instance.Config.rangeCells + 0.1f)
            && (Instance?.Config?.requiresLineOfSight != true
                || GenSight.LineOfSight(context.GetDroneLogicCell(), lockedBeamTarget.Position, context.Map));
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
            : lockedBeamTarget != null ? CraftingAssistTargeting.BeamTargetDrawPos(lockedCraftingTarget) : lockedBeamEndPos;
        end.y = AltitudeLayer.MetaOverlays.AltitudeFor();
        return end;
    }

    private void EnterFadeOut(int nowTick)
    {
        if (lockedBeamTarget != null)
        {
            lockedBeamEndPos = CraftingAssistTargeting.BeamTargetDrawPos(lockedCraftingTarget);
        }

        lockedCraftingTarget = default;
        lockedBeamTarget = null;
        lockedBeamTargetThingId = -1;
        state = BeamState.FadeOut;
        stateStartTick = nowTick;
    }

    private void EnterCooldown(int cooldownStartTick)
    {
        lockedCraftingTarget = default;
        lockedBeamTarget = null;
        lockedBeamTargetThingId = -1;
        state = BeamState.Cooldown;
        stateStartTick = cooldownStartTick;
        if (Instance != null)
        {
            Instance.NextExecuteTick = cooldownStartTick + Math.Max(1, Instance.Config?.cooldownTicks ?? 0);
        }
    }

}
