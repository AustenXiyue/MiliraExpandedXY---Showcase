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

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

[StaticConstructorOnStartup]
internal sealed class ConstructionBeamExecuteModule : ExecuteModuleBase, IExecuteModuleThingTarget, IDrawableExecuteModule
{
    private const string ParamPrefix = "module.constructionBeam.";
    private const int BaseTicksBetweenMiningHits = 100;
    private const int BaseMiningDamageNaturalRock = 80;
    private const int BaseMiningDamageNotNaturalRock = 40;
    private static readonly MaterialPropertyBlock PropertyBlock = new();
    private static readonly AccessTools.FieldRef<Frame, float> WorkDoneRef;
    private static readonly AccessTools.FieldRef<Mineable, float> MiningYieldPctRef;

    private enum BeamState
    {
        Idle,
        Warmup,
        Firing,
        FadeOut,
        Cooldown
    }

    private BeamState state = BeamState.Idle;
    private Thing lockedTarget;
    private ConstructionAssistWorkKind lockedKind;
    private int lockedTargetThingId = -1;
    private int stateStartTick;
    private int lastWorkTick = -999999;
    private float deconstructWorkDone;
    private float repairWorkDone;
    private float miningProgressTicks;
    private int warmupTicks = 30;
    private int fadeOutTicks = 15;
    private int workIntervalTicks = 1;
    private float workPerTick = 1f;
    private float workSpeedPercent = 100f;
    private float beamWidth = 0.45f;
    private float warmupStartAlpha = 0.2f;
    private float fullAlpha = 0.85f;
    private float targetHaloScale = 3f;
    private float targetHaloMaxAlpha = 0.25f;
    private Vector3 lockedBeamEndPos;

    static ConstructionBeamExecuteModule()
    {
        try
        {
            WorkDoneRef = AccessTools.FieldRefAccess<Frame, float>("workDone");
        }
        catch (Exception)
        {
            WorkDoneRef = null;
        }

        try
        {
            MiningYieldPctRef = AccessTools.FieldRefAccess<Mineable, float>("yieldPct");
        }
        catch (Exception)
        {
            MiningYieldPctRef = null;
        }
    }

    public ConstructionBeamExecuteModule()
        : base("ConstructionBeam") { }

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        state = BeamState.Idle;
        lockedTarget = null;
        lockedKind = ConstructionAssistWorkKind.BuildFrame;
        lockedTargetThingId = -1;
        lockedBeamEndPos = Vector3.zero;
        stateStartTick = 0;
        lastWorkTick = -999999;
        deconstructWorkDone = 0f;
        repairWorkDone = 0f;
        miningProgressTicks = 0f;
        warmupTicks = 30;
        fadeOutTicks = 15;
        workIntervalTicks = 1;
        workPerTick = 1f;
        workSpeedPercent = 100f;
        beamWidth = 0.45f;
        warmupStartAlpha = 0.2f;
        fullAlpha = 0.85f;
        targetHaloScale = 3f;
        targetHaloMaxAlpha = 0.25f;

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
                case "workspeedpercent":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedWorkSpeedPercent))
                    {
                        workSpeedPercent = Mathf.Clamp(parsedWorkSpeedPercent, 100f, 200f);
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
        lockedTarget = null;
        lockedKind = ConstructionAssistWorkKind.BuildFrame;
        lockedTargetThingId = -1;
        lockedBeamEndPos = Vector3.zero;
        stateStartTick = 0;
        lastWorkTick = -999999;
        deconstructWorkDone = 0f;
        repairWorkDone = 0f;
        miningProgressTicks = 0f;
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

        if (!TryResolveTargetKind(context, target, spec, out ConstructionAssistWorkKind kind))
        {
            return false;
        }

        if ((kind == ConstructionAssistWorkKind.BuildFrame || kind == ConstructionAssistWorkKind.MineableRock)
            && context.OwnerPawn == null)
        {
            return false;
        }

        if (Instance?.Config?.rangeCells > 0f
            && context.HorizontalDistanceToDrawPos(target) > Instance.Config.rangeCells + 0.1f)
        {
            return false;
        }

        if (Instance?.Config?.requiresLineOfSight == true
            && !GenSight.LineOfSight(context.GetDroneLogicCell(), target.Position, context.Map))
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
            if (target == null || target.thingIDNumber != lockedTargetThingId || !LockedTargetStillValid(context, spec))
            {
                EnterFadeOut(nowTick);
                return false;
            }

            lockedBeamEndPos = lockedTarget.DrawPos;
            TickActiveBeam(context, nowTick, spec);
            return true;
        }

        if (!CanExecuteThingTarget(context, target, spec))
        {
            return false;
        }

        if (target is Frame && WorkDoneRef == null)
        {
            return false;
        }

        TryResolveTargetKind(context, target, spec, out lockedKind);
        lockedTarget = target;
        lockedTargetThingId = lockedTarget.thingIDNumber;
        lockedBeamEndPos = lockedTarget.DrawPos;
        deconstructWorkDone = 0f;
        repairWorkDone = 0f;
        miningProgressTicks = 0f;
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
        string workPerTickText = context?.ResolveParamValue?.Invoke("module.constructionBeam.workPerTick", workPerTick.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(workPerTickText)
            && float.TryParse(workPerTickText, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedWorkPerTick))
        {
            displayedWorkPerTick = Math.Max(0f, parsedWorkPerTick);
        }

        float displayedWorkSpeedPercent = workSpeedPercent;
        string workSpeedText = context?.ResolveParamValue?.Invoke("module.constructionBeam.workSpeedPercent", workSpeedPercent.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(workSpeedText)
            && float.TryParse(workSpeedText, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedWorkSpeedPercent))
        {
            displayedWorkSpeedPercent = Mathf.Clamp(parsedWorkSpeedPercent, 100f, 200f);
        }

        float displayedBaseWorkPerTick = displayedWorkPerTick * displayedWorkSpeedPercent / 100f;
        float displayedActualWorkPerTick = displayedBaseWorkPerTick * Mathf.Max(0f, context?.NonDamageEfficiency ?? 1f);
        float displayedBaseWorkPerSecond = displayedBaseWorkPerTick * 60f;
        float displayedActualWorkPerSecond = displayedActualWorkPerTick * 60f;
        float energyPerWork = Mathf.Max(0f, context?.BaseEnergyCost ?? Instance?.Config?.energyCost ?? 0f);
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
                lastWorkTick = nowTick - workIntervalTicks;
            }

            return;
        }

        if (nowTick - lastWorkTick >= workIntervalTicks)
        {
            ApplyConstructionWork(context, nowTick, spec);
            lastWorkTick = nowTick;
        }
    }

    private void ApplyConstructionWork(DroneRuntimeContext context, int nowTick, DecisionUnitSpec spec)
    {
        if (!LockedTargetStillValid(context, spec))
        {
            return;
        }

        if (lockedKind == ConstructionAssistWorkKind.MineableRock)
        {
            ApplyMiningWork(context, nowTick, spec);
            return;
        }

        float baseWork = workPerTick * Mathf.Clamp(workSpeedPercent, 100f, 200f) / 100f;
        float nonDamageEfficiency = Mathf.Max(0f, context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.NonDamageEfficiency ?? 1f);
        float actualWork = baseWork * nonDamageEfficiency;
        if (baseWork <= 0f || actualWork <= 0f)
        {
            return;
        }

        if (lockedKind == ConstructionAssistWorkKind.BuildFrame)
        {
            ApplyFrameConstructionWork(context, nowTick, baseWork, actualWork, spec);
            return;
        }

        if (lockedKind == ConstructionAssistWorkKind.RepairBuilding)
        {
            ApplyBuildingRepairWork(context, nowTick, baseWork, actualWork, spec);
            return;
        }

        ApplyBuildingDeconstructionWork(context, nowTick, baseWork, actualWork, spec);
    }

    private void ApplyFrameConstructionWork(DroneRuntimeContext context, int nowTick, float baseWork, float actualWork, DecisionUnitSpec spec)
    {
        if (WorkDoneRef == null || context?.OwnerPawn == null || lockedTarget is not Frame frame)
        {
            return;
        }

        float current = WorkDoneRef(frame);
        float appliedActualWork = Mathf.Min(actualWork, Mathf.Max(0f, frame.WorkToBuild - current));
        if (appliedActualWork <= 0f)
        {
            return;
        }

        ConsumeWorkEnergy(context, baseWork * (appliedActualWork / actualWork), spec);
        float next = Mathf.Min(frame.WorkToBuild, current + appliedActualWork);
        WorkDoneRef(frame) = next;
        if (frame.WorkLeft <= 0.01f || next >= frame.WorkToBuild - 0.01f)
        {
            EnterFadeOut(nowTick);
            frame.CompleteConstruction(context.OwnerPawn);
        }
    }

    private void ApplyBuildingDeconstructionWork(DroneRuntimeContext context, int nowTick, float baseWork, float actualWork, DecisionUnitSpec spec)
    {
        if (lockedTarget is not Building building)
        {
            return;
        }

        float workNeeded = ConstructionAssistTargeting.EstimateDeconstructWork(building);
        float appliedActualWork = Mathf.Min(actualWork, Mathf.Max(0f, workNeeded - deconstructWorkDone));
        if (appliedActualWork <= 0f)
        {
            return;
        }

        ConsumeWorkEnergy(context, baseWork * (appliedActualWork / actualWork), spec);
        deconstructWorkDone += appliedActualWork;
        if (deconstructWorkDone < workNeeded)
        {
            return;
        }

        Map map = building.Map;
        map?.designationManager?.TryRemoveDesignationOn(building, DesignationDefOf.Deconstruct);
        EnterFadeOut(nowTick);
        if (!building.Destroyed)
        {
            building.Destroy(DestroyMode.Deconstruct);
        }
    }

    private void ApplyBuildingRepairWork(DroneRuntimeContext context, int nowTick, float baseWork, float actualWork, DecisionUnitSpec spec)
    {
        if (context?.Map == null || lockedTarget is not Building building)
        {
            return;
        }

        float workNeeded = Mathf.Max(0f, building.MaxHitPoints - building.HitPoints) * 60f - repairWorkDone;
        float appliedActualWork = Mathf.Min(actualWork, Mathf.Max(0f, workNeeded));
        if (appliedActualWork <= 0f)
        {
            return;
        }

        ConsumeWorkEnergy(context, baseWork * (appliedActualWork / actualWork), spec);
        repairWorkDone += appliedActualWork;
        while (repairWorkDone >= 60f && building.HitPoints < building.MaxHitPoints)
        {
            repairWorkDone -= 60f;
            building.HitPoints++;
            building.HitPoints = Mathf.Min(building.HitPoints, building.MaxHitPoints);
            context.Map.listerBuildingsRepairable.Notify_BuildingRepaired(building);
        }

        if (building.HitPoints >= building.MaxHitPoints)
        {
            EnterFadeOut(nowTick);
        }
    }

    private void ApplyMiningWork(DroneRuntimeContext context, int nowTick, DecisionUnitSpec spec)
    {
        if (context?.Map == null || lockedTarget is not Mineable mineable)
        {
            return;
        }

        int elapsedTicks = Mathf.Max(1, workIntervalTicks);
        float baseMiningTicks = elapsedTicks * Mathf.Clamp(workSpeedPercent, 100f, 200f) / 100f;
        float nonDamageEfficiency = Mathf.Max(0f, context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.NonDamageEfficiency ?? 1f);
        float actualMiningTicks = baseMiningTicks * nonDamageEfficiency;
        if (baseMiningTicks <= 0f || actualMiningTicks <= 0f)
        {
            return;
        }

        ConsumeWorkEnergy(context, baseMiningTicks, spec);
        miningProgressTicks += actualMiningTicks;
        while (miningProgressTicks >= BaseTicksBetweenMiningHits
            && lockedTarget is Mineable currentMineable
            && !currentMineable.Destroyed)
        {
            miningProgressTicks -= BaseTicksBetweenMiningHits;
            if (!ApplyMiningHit(context, nowTick, currentMineable))
            {
                break;
            }
        }
    }

    private bool ApplyMiningHit(DroneRuntimeContext context, int nowTick, Mineable mineable)
    {
        Pawn miner = context?.OwnerPawn;
        if (context?.Map == null || miner == null || !ConstructionAssistTargeting.IsValidMiningTarget(context, mineable))
        {
            return false;
        }

        int damage = mineable.def?.building?.isNaturalRock == true
            ? BaseMiningDamageNaturalRock
            : BaseMiningDamageNotNaturalRock;
        if (mineable.HitPoints <= 0)
        {
            return false;
        }

        if (mineable.HitPoints > damage)
        {
            mineable.Notify_TookMiningDamage(damage, null);
            mineable.TakeDamage(new DamageInfo(DamageDefOf.Mining, damage, 0f, -1f, context.DroneThing));
            return true;
        }

        Map map = mineable.Map;
        IntVec3 mineablePos = mineable.Position;
        ThingDef mineableDef = mineable.def;
        var buildingProps = mineableDef?.building;
        bool wasMineVein = map?.designationManager?.DesignationAt(mineablePos, DesignationDefOf.MineVein) != null;
        mineable.Notify_TookMiningDamage(mineable.HitPoints, null);
        float yieldPct = MiningYieldPctRef != null ? Mathf.Max(0f, MiningYieldPctRef(mineable)) : 1f;
        mineable.HitPoints = 0;
        EnterFadeOut(nowTick);
        mineable.Destroy(DestroyMode.Vanish);
        if (map != null && buildingProps?.mineableThing != null && !(Rand.Value > buildingProps.mineableDropChance))
        {
            int stackCount = Mathf.Max(1, buildingProps.EffectiveMineableYield);
            if (buildingProps.mineableYieldWasteable)
            {
                stackCount = Mathf.Max(1, GenMath.RoundRandom(stackCount * yieldPct));
            }

            Thing yieldThing = ThingMaker.MakeThing(buildingProps.mineableThing);
            yieldThing.stackCount = stackCount;
            GenPlace.TryPlaceThing(
                yieldThing,
                mineablePos,
                map,
                ThingPlaceMode.Near,
                (thing, _) =>
                {
                    if ((miner == null || miner.Faction != Faction.OfPlayer) && thing.def.EverHaulable && !thing.def.designateHaulable)
                    {
                        thing.SetForbidden(true, false);
                    }
                }
            );
        }

        if (miner != null)
        {
            Find.HistoryEventsManager.RecordEvent(new HistoryEvent(HistoryEventDefOf.Mined, miner.Named(HistoryEventArgsNames.Doer)));
        }

        if (wasMineVein && map != null && mineableDef != null)
        {
            IntVec3[] adjacentCells = GenAdj.AdjacentCells;
            for (int i = 0; i < adjacentCells.Length; i++)
            {
                Designator_MineVein.FloodFillDesignations(mineablePos + adjacentCells[i], map, mineableDef);
            }
        }

        return false;
    }

    private bool LockedTargetStillValid(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if ((lockedKind == ConstructionAssistWorkKind.BuildFrame || lockedKind == ConstructionAssistWorkKind.MineableRock)
            && context?.OwnerPawn == null)
        {
            return false;
        }

        bool manualTarget =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.IsManualModuleTarget(spec?.PrimaryExecuteModuleId ?? Id, lockedTarget) == true;
        ConstructionAssistTargeting.ConstructionBeamSettings settings =
            ConstructionAssistTargeting.ResolveBeamSettings(context, spec);
        bool validTarget = manualTarget
            ? ConstructionAssistTargeting.IsValidManualConstructionTarget(context, lockedTarget, lockedKind, settings)
            : IsValidEngineeringTarget(context, lockedTarget, lockedKind, settings);
        return validTarget
            && (Instance?.Config?.rangeCells <= 0f
                || context.HorizontalDistanceToDrawPos(lockedTarget) <= Instance.Config.rangeCells + 0.1f)
            && (Instance?.Config?.requiresLineOfSight != true
                || GenSight.LineOfSight(context.GetDroneLogicCell(), lockedTarget.Position, context.Map));
    }

    private static bool TryResolveTargetKind(
        DroneRuntimeContext context,
        Thing target,
        DecisionUnitSpec spec,
        out ConstructionAssistWorkKind kind
    )
    {
        kind = ConstructionAssistWorkKind.BuildFrame;
        ConstructionAssistTargeting.ConstructionBeamSettings settings =
            ConstructionAssistTargeting.ResolveBeamSettings(context, spec);
        bool manualTarget =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.IsManualModuleTarget(spec?.PrimaryExecuteModuleId ?? "ConstructionBeam", target) == true;
        if (manualTarget)
        {
            if (target is Frame manualFrame
                && ConstructionAssistTargeting.IsValidManualConstructionTarget(context, manualFrame, ConstructionAssistWorkKind.BuildFrame, settings))
            {
                return true;
            }

            if (target is Mineable manualMineable
                && ConstructionAssistTargeting.IsValidManualConstructionTarget(context, manualMineable, ConstructionAssistWorkKind.MineableRock, settings))
            {
                kind = ConstructionAssistWorkKind.MineableRock;
                return true;
            }

            return false;
        }

        if (target is Frame frame
            && IsValidEngineeringTarget(context, frame, ConstructionAssistWorkKind.BuildFrame, settings))
        {
            return true;
        }

        if (target is Mineable mineable
            && IsValidEngineeringTarget(context, mineable, ConstructionAssistWorkKind.MineableRock, settings))
        {
            kind = ConstructionAssistWorkKind.MineableRock;
            return true;
        }

        if (target is Building building
            && IsValidEngineeringTarget(context, building, ConstructionAssistWorkKind.DeconstructBuilding, settings))
        {
            kind = ConstructionAssistWorkKind.DeconstructBuilding;
            return true;
        }

        if (target is Building repairBuilding
            && IsValidEngineeringTarget(context, repairBuilding, ConstructionAssistWorkKind.RepairBuilding, settings))
        {
            kind = ConstructionAssistWorkKind.RepairBuilding;
            return true;
        }

        return false;
    }

    private static bool IsValidEngineeringTarget(
        DroneRuntimeContext context,
        Thing target,
        ConstructionAssistWorkKind kind,
        ConstructionAssistTargeting.ConstructionBeamSettings settings
    )
    {
        return ConstructionAssistTargeting.IsValidConstructionTarget(
            context,
            target,
            kind,
            settings: settings
        );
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
        lockedKind = ConstructionAssistWorkKind.BuildFrame;
        lockedTargetThingId = -1;
        deconstructWorkDone = 0f;
        repairWorkDone = 0f;
        miningProgressTicks = 0f;
        state = BeamState.FadeOut;
        stateStartTick = nowTick;
    }

    private void EnterCooldown(int cooldownStartTick)
    {
        lockedTarget = null;
        lockedKind = ConstructionAssistWorkKind.BuildFrame;
        lockedTargetThingId = -1;
        deconstructWorkDone = 0f;
        repairWorkDone = 0f;
        miningProgressTicks = 0f;
        state = BeamState.Cooldown;
        stateStartTick = cooldownStartTick;
        if (Instance != null)
        {
            Instance.NextExecuteTick = cooldownStartTick + Math.Max(1, Instance.Config?.cooldownTicks ?? 0);
        }
    }
}
