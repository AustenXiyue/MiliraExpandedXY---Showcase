using System;
using System.Collections.Generic;
using System.Globalization;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Enums;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Demo;

/// <summary>开发 UI：编辑 <see cref="ProfileTestSettingStorage"/> 中四套 <see cref="FlightKinematicsProfile"/> 并保存到模组 XML。</summary>
public class Dialog_FlightProfileEditor : Window
{
    /// <summary>0 = DefaultProfile，1 = PiercingPrep，2 = PiercingRun</summary>
    private int editSlot;

    private readonly Pawn boundPawn;
    private Vector2 scrollPos;
    private readonly Dictionary<string, string> textBuffers = new();

    private const float RowHeight = 28f;
    private const float SectionHeaderHeight = 32f;
    private const float LabelRatio = 0.55f;
    private const float BottomBarHeight = 72f;

    /// <summary>与当前编辑槽对应的 mod 内置静态模板（用于「是否与默认不一致」高亮）。</summary>
    private FlightKinematicsProfile StaticTemplateForEditSlot =>
        editSlot switch
        {
            1 => FlightKinematicsProfile.PiercingPrep,
            2 => FlightKinematicsProfile.PiercingRun,
            _ => FlightKinematicsProfile.DefaultProfile
        };

    private static readonly Color ModifiedFieldColor = new(1f, 0.92f, 0.28f);

    private FlightKinematicsProfile EditedProfile =>
        editSlot switch
        {
            1 => ProfileTestSettingStorage.LivePiercingPrep,
            2 => ProfileTestSettingStorage.LivePiercingRun,
            _ => ProfileTestSettingStorage.LiveDefault
        };

    /// <summary>打开窗口；<paramref name="pawn"/> 用于标题显示（可选上下文）。</summary>
    public Dialog_FlightProfileEditor(Pawn pawn)
    {
        boundPawn = pawn;
        draggable = true;
        doCloseButton = false;
        doCloseX = true;
        absorbInputAroundWindow = false;
        closeOnClickedOutside = false;
        resizeable = true;

        ProfileTestSettingStorage.LoadOrCreate();
        RefreshTextBuffers();
    }

    public override void PostClose()
    {
        if (ProfileTestSettingStorage.IsDirty())
        {
            ProfileTestSettingStorage.Save();
        }

        base.PostClose();
    }

    public override Vector2 InitialSize => new(620f, 780f);
    protected override float Margin => 12f;

    public override void DoWindowContents(Rect inRect)
    {
        float y = inRect.y;

        // --- Title ---
        Text.Font = GameFont.Medium;
        Rect titleRect = new(inRect.x, y, inRect.width, 30f);
        Widgets.Label(titleRect, "Flight Profile Editor (ProfileTestSetting)");
        Text.Font = GameFont.Small;
        y += 34f;

        // --- 编辑槽 ---
        const float slotGap = 4f;
        int slotCount = 5;
        float slotW = (inRect.width - slotGap * (slotCount - 1)) / slotCount;
        float slotX = inRect.x;
        if (Widgets.ButtonText(new Rect(slotX, y, slotW, 30f), "Default", drawBackground: true, doMouseoverSound: true, active: editSlot != 0))
        {
            editSlot = 0;
            RefreshTextBuffers();
        }

        slotX += slotW + slotGap;
        if (Widgets.ButtonText(new Rect(slotX, y, slotW, 30f), "PiercingPrep", drawBackground: true, doMouseoverSound: true, active: editSlot != 1))
        {
            editSlot = 1;
            RefreshTextBuffers();
        }

        slotX += slotW + slotGap;
        if (Widgets.ButtonText(new Rect(slotX, y, slotW, 30f), "PiercingRun", drawBackground: true, doMouseoverSound: true, active: editSlot != 2))
        {
            editSlot = 2;
            RefreshTextBuffers();
        }


        y += 34f;

        // --- 恢复 mod 静态默认到当前槽 ---
        if (Widgets.ButtonText(new Rect(inRect.x, y, inRect.width, 30f), "恢复当前槽为 mod 内置默认（未立即写盘，可点保存）"))
        {
            RevertCurrentSlotFromStaticTemplate();
        }

        y += 34f;

        // --- Info line ---
        List<Thing> drones = DemoDronePawnCommandUtility.FindOwnedSpawnedDemoDrones(boundPawn);
        string info = $"编辑: {EditedProfile.ProfileId} | Pawn: {boundPawn?.LabelShort ?? "?"} | Drones: {drones.Count}";
        Rect infoRect = new(inRect.x, y, inRect.width, 22f);
        Widgets.Label(infoRect, info);
        y += 26f;

        // --- Scrollable parameter area ---
        Rect scrollOuterRect = new(inRect.x, y, inRect.width, inRect.yMax - y - BottomBarHeight);
        float innerHeight = EstimateInnerHeight();
        Rect scrollInnerRect = new(0f, 0f, scrollOuterRect.width - 16f, innerHeight);

        Widgets.BeginScrollView(scrollOuterRect, ref scrollPos, scrollInnerRect);

        Listing_Standard listing = new();
        listing.Begin(scrollInnerRect);

        FlightKinematicsProfile p = EditedProfile;

        // ====== ProfileId & coast / entry brake ======
        DrawSectionHeader(listing, "ProfileId & coast / entry brake");
        DrawStringRow(listing, "ProfileId", "ProfileId", () => p.ProfileId, v => p.ProfileId = v, t => t.ProfileId);
        DrawFloatRow(
            listing,
            "CoastAndDirectionalEntryDecelCellsPerSecondSq",
            "CoastAndDirectionalEntryDecelCellsPerSecondSq (cells/s²)",
            () => p.CoastAndDirectionalEntryDecelCellsPerSecondSq,
            v => p.CoastAndDirectionalEntryDecelCellsPerSecondSq = v,
            t => t.CoastAndDirectionalEntryDecelCellsPerSecondSq
        );
        DrawBoolRow(
            listing,
            "BodyYawUseStepLimitedTurn",
            () => p.BodyYawUseStepLimitedTurn,
            v => p.BodyYawUseStepLimitedTurn = v,
            t => t.BodyYawUseStepLimitedTurn
        );
        DrawFloatRow(
            listing,
            "BodyYawMaxTurnStepDegPerTick",
            "BodyYawMaxTurnStepDegPerTick (deg/tick)",
            () => p.BodyYawMaxTurnStepDegPerTick,
            v => p.BodyYawMaxTurnStepDegPerTick = v,
            t => t.BodyYawMaxTurnStepDegPerTick
        );

        // ====== Draw / hover visual ======
        DrawSectionHeader(listing, "Draw / hover visual");
        DrawBoolRow(listing, "UseHoverBobbing", () => p.UseHoverBobbing, v => p.UseHoverBobbing = v, t => t.UseHoverBobbing);
        DrawFloatRow(listing, "HoverBase", "HoverBase", () => p.HoverBase, v => p.HoverBase = v, t => t.HoverBase);
        DrawFloatRow(listing, "HoverAmplitude", "HoverAmplitude", () => p.HoverAmplitude, v => p.HoverAmplitude = v, t => t.HoverAmplitude);
        DrawFloatRow(listing, "HoverBobSpeed", "HoverBobSpeed (Hz)", () => p.HoverBobSpeed, v => p.HoverBobSpeed = v, t => t.HoverBobSpeed);
        DrawIntRow(listing, "HoverSyncFrequencyKey", "HoverSyncFrequencyKey", () => p.HoverSyncFrequencyKey, v => p.HoverSyncFrequencyKey = v, t => t.HoverSyncFrequencyKey);
        DrawBoolRow(listing, "UseHoverXBobbing", () => p.UseHoverXBobbing, v => p.UseHoverXBobbing = v, t => t.UseHoverXBobbing);
        DrawFloatRow(listing, "HoverXBase", "HoverXBase", () => p.HoverXBase, v => p.HoverXBase = v, t => t.HoverXBase);
        DrawFloatRow(listing, "HoverXAmplitude", "HoverXAmplitude", () => p.HoverXAmplitude, v => p.HoverXAmplitude = v, t => t.HoverXAmplitude);
        DrawFloatRow(listing, "HoverXBobSpeed", "HoverXBobSpeed (Hz)", () => p.HoverXBobSpeed, v => p.HoverXBobSpeed = v, t => t.HoverXBobSpeed);
        DrawFloatRow(listing, "JetMainSizeMultiplier", "JetMainSizeMultiplier", () => p.JetMainSizeMultiplier, v => p.JetMainSizeMultiplier = v, t => t.JetMainSizeMultiplier);
        DrawFloatRow(listing, "JetRcsSizeMultiplier", "JetRcsSizeMultiplier", () => p.JetRcsSizeMultiplier, v => p.JetRcsSizeMultiplier = v, t => t.JetRcsSizeMultiplier);
        DrawFloatRow(listing, "JetRcsOmniPowerMultiplier", "JetRcsOmniPowerMultiplier", () => p.JetRcsOmniPowerMultiplier, v => p.JetRcsOmniPowerMultiplier = v, t => t.JetRcsOmniPowerMultiplier);
        DrawFloatRow(listing, "JetMainGrowResponsePerSecond", "JetMainGrowResponsePerSecond", () => p.JetMainGrowResponsePerSecond, v => p.JetMainGrowResponsePerSecond = v, t => t.JetMainGrowResponsePerSecond);
        DrawFloatRow(listing, "JetMainShrinkResponsePerSecond", "JetMainShrinkResponsePerSecond", () => p.JetMainShrinkResponsePerSecond, v => p.JetMainShrinkResponsePerSecond = v, t => t.JetMainShrinkResponsePerSecond);
        DrawFloatRow(listing, "JetRcsGrowResponsePerSecond", "JetRcsGrowResponsePerSecond", () => p.JetRcsGrowResponsePerSecond, v => p.JetRcsGrowResponsePerSecond = v, t => t.JetRcsGrowResponsePerSecond);
        DrawFloatRow(listing, "JetRcsShrinkResponsePerSecond", "JetRcsShrinkResponsePerSecond", () => p.JetRcsShrinkResponsePerSecond, v => p.JetRcsShrinkResponsePerSecond = v, t => t.JetRcsShrinkResponsePerSecond);

        // ====== Target velocity estimate & snap ======
        DrawSectionHeader(listing, "Target velocity estimate & snap");
        DrawFloatRow(listing, "TargetVelocityLerp", "TargetVelocityLerp", () => p.TargetVelocityLerp, v => p.TargetVelocityLerp = v, t => t.TargetVelocityLerp);
        DrawFloatRow(listing, "TargetVelocityDeadzonePerTick", "TargetVelocityDeadzonePerTick (/tick)", () => p.TargetVelocityDeadzonePerTick, v => p.TargetVelocityDeadzonePerTick = v, t => t.TargetVelocityDeadzonePerTick);
        DrawFloatRow(listing, "SnapDistance", "SnapDistance (cells)", () => p.SnapDistance, v => p.SnapDistance = v, t => t.SnapDistance);
        DrawFloatRow(listing, "SnapSpeedPerTick", "SnapSpeedPerTick (/tick)", () => p.SnapSpeedPerTick, v => p.SnapSpeedPerTick = v, t => t.SnapSpeedPerTick);
        DrawFloatRow(listing, "SnapTargetSpeedPerTick", "SnapTargetSpeedPerTick (/tick)", () => p.SnapTargetSpeedPerTick, v => p.SnapTargetSpeedPerTick = v, t => t.SnapTargetSpeedPerTick);

        // ====== Safety caps ======
        DrawSectionHeader(listing, "Safety caps");
        DrawFloatRow(listing, "SafetyAccelCapCellsPerSecondSq", "SafetyAccelCapCellsPerSecondSq (cells/s²)", () => p.SafetyAccelCapCellsPerSecondSq, v => p.SafetyAccelCapCellsPerSecondSq = v, t => t.SafetyAccelCapCellsPerSecondSq);

        // ====== Omni horizontal dynamics ======
        DrawSectionHeader(listing, "Omni horizontal dynamics");
        DrawFloatRow(listing, "SpringFrequencyHz", "SpringFrequencyHz (Hz)", () => p.SpringFrequencyHz, v => p.SpringFrequencyHz = v, t => t.SpringFrequencyHz);
        DrawFloatRow(listing, "DampingRatio", "DampingRatio", () => p.DampingRatio, v => p.DampingRatio = v, t => t.DampingRatio);
        DrawFloatRow(listing, "RelativeVelocityDamping", "RelativeVelocityDamping", () => p.RelativeVelocityDamping, v => p.RelativeVelocityDamping = v, t => t.RelativeVelocityDamping);
        DrawFloatRow(listing, "LinearDrag", "LinearDrag", () => p.LinearDrag, v => p.LinearDrag = v, t => t.LinearDrag);
        DrawFloatRow(listing, "OmniMaxSpeedCellsPerSecond", "OmniMaxSpeedCellsPerSecond (cells/s)", () => p.OmniMaxSpeedCellsPerSecond, v => p.OmniMaxSpeedCellsPerSecond = v, t => t.OmniMaxSpeedCellsPerSecond);
        DrawFloatRow(listing, "OmniMaxAccelCellsPerSecondSq", "OmniMaxAccelCellsPerSecondSq (cells/s²)", () => p.OmniMaxAccelCellsPerSecondSq, v => p.OmniMaxAccelCellsPerSecondSq = v, t => t.OmniMaxAccelCellsPerSecondSq);

        // ====== Directional thrust & drag ======
        DrawSectionHeader(listing, "Directional thrust & drag");
        DrawBoolRow(
            listing,
            "DirectionalClampVelocityHeadingTurnRate",
            () => p.DirectionalClampVelocityHeadingTurnRate,
            v => p.DirectionalClampVelocityHeadingTurnRate = v,
            t => t.DirectionalClampVelocityHeadingTurnRate
        );
        DrawBoolRow(listing, "DirectionalEnableVelocitySteering", () => p.DirectionalEnableVelocitySteering, v => p.DirectionalEnableVelocitySteering = v, t => t.DirectionalEnableVelocitySteering);
        DrawFloatRow(listing, "DirectionalVelocitySteeringAccelCellsPerSecondSq", "DirectionalVelocitySteeringAccelCellsPerSecondSq (cells/s²)", () => p.DirectionalVelocitySteeringAccelCellsPerSecondSq, v => p.DirectionalVelocitySteeringAccelCellsPerSecondSq = v, t => t.DirectionalVelocitySteeringAccelCellsPerSecondSq);
        DrawFloatRow(listing, "DirectionalVelocitySteeringMinSpeedCellsPerSecond", "DirectionalVelocitySteeringMinSpeedCellsPerSecond (cells/s)", () => p.DirectionalVelocitySteeringMinSpeedCellsPerSecond, v => p.DirectionalVelocitySteeringMinSpeedCellsPerSecond = v, t => t.DirectionalVelocitySteeringMinSpeedCellsPerSecond);
        DrawFloatRow(listing, "DirectionalVelocitySteeringWeight", "DirectionalVelocitySteeringWeight", () => p.DirectionalVelocitySteeringWeight, v => p.DirectionalVelocitySteeringWeight = v, t => t.DirectionalVelocitySteeringWeight);
        DrawFloatRow(listing, "DirectionalVelocitySteeringSpeedPreserve", "DirectionalVelocitySteeringSpeedPreserve", () => p.DirectionalVelocitySteeringSpeedPreserve, v => p.DirectionalVelocitySteeringSpeedPreserve = v, t => t.DirectionalVelocitySteeringSpeedPreserve);
        DrawBoolRow(listing, "DirectionalVelocitySteeringDisableInArrivalBrake", () => p.DirectionalVelocitySteeringDisableInArrivalBrake, v => p.DirectionalVelocitySteeringDisableInArrivalBrake = v, t => t.DirectionalVelocitySteeringDisableInArrivalBrake);
        DrawFloatRow(listing, "DirectionalForwardAccelCellsPerSecondSq", "DirectionalForwardAccelCellsPerSecondSq (cells/s²)", () => p.DirectionalForwardAccelCellsPerSecondSq, v => p.DirectionalForwardAccelCellsPerSecondSq = v, t => t.DirectionalForwardAccelCellsPerSecondSq);
        DrawFloatRow(listing, "DirectionalForwardDecelCellsPerSecondSq", "DirectionalForwardDecelCellsPerSecondSq (cells/s²)", () => p.DirectionalForwardDecelCellsPerSecondSq, v => p.DirectionalForwardDecelCellsPerSecondSq = v, t => t.DirectionalForwardDecelCellsPerSecondSq);
        DrawFloatRow(listing, "DirectionalDragLinear", "DirectionalDragLinear", () => p.DirectionalDragLinear, v => p.DirectionalDragLinear = v, t => t.DirectionalDragLinear);
        DrawBoolRow(listing, "DirectionalHasHardSpeedCap", () => p.DirectionalHasHardSpeedCap, v => p.DirectionalHasHardSpeedCap = v, t => t.DirectionalHasHardSpeedCap);
        DrawFloatRow(listing, "DirectionalMaxSpeedCellsPerSecond", "DirectionalMaxSpeedCellsPerSecond (cells/s)", () => p.DirectionalMaxSpeedCellsPerSecond, v => p.DirectionalMaxSpeedCellsPerSecond = v, t => t.DirectionalMaxSpeedCellsPerSecond);
        DrawFloatRow(listing, "DirectionalBrakePlanningSafetyFactor", "DirectionalBrakePlanningSafetyFactor", () => p.DirectionalBrakePlanningSafetyFactor, v => p.DirectionalBrakePlanningSafetyFactor = v, t => t.DirectionalBrakePlanningSafetyFactor);

        DrawSectionHeader(listing, "Directional angle gating");
        DrawEditorNote(
            listing,
            "Align cone × misalign suppress scales forward thrust; coast brake uses align cone. See DroneHorizontalFlightSolver.ComputeDirectionalAngleGating."
        );
        DrawBoolRow(listing, "DirectionalEnableAlignConeThrustScaling", () => p.DirectionalEnableAlignConeThrustScaling, v => p.DirectionalEnableAlignConeThrustScaling = v, t => t.DirectionalEnableAlignConeThrustScaling);
        DrawBoolRow(listing, "DirectionalEnableMisalignmentSlowdown", () => p.DirectionalEnableMisalignmentSlowdown, v => p.DirectionalEnableMisalignmentSlowdown = v, t => t.DirectionalEnableMisalignmentSlowdown);
        {
            bool guiPrev = GUI.enabled;
            try
            {
                GUI.enabled = guiPrev && p.DirectionalEnableAlignConeThrustScaling;
                DrawFloatRow(listing, "DirectionalEnterAccelAngleDeg", "DirectionalEnterAccelAngleDeg (deg)", () => p.DirectionalEnterAccelAngleDeg, v => p.DirectionalEnterAccelAngleDeg = v, t => t.DirectionalEnterAccelAngleDeg);
                DrawFloatRow(listing, "DirectionalAlignThrustExponent", "DirectionalAlignThrustExponent", () => p.DirectionalAlignThrustExponent, v => p.DirectionalAlignThrustExponent = v, t => t.DirectionalAlignThrustExponent);

                GUI.enabled = guiPrev && p.DirectionalEnableMisalignmentSlowdown;
                DrawFloatRow(listing, "DirectionalMisalignCoastBrake", "DirectionalMisalignCoastBrake", () => p.DirectionalMisalignCoastBrake, v => p.DirectionalMisalignCoastBrake = v, t => t.DirectionalMisalignCoastBrake);
                DrawFloatRow(listing, "DirectionalMisalignSuppressAngleDeg", "DirectionalMisalignSuppressAngleDeg (deg)", () => p.DirectionalMisalignSuppressAngleDeg, v => p.DirectionalMisalignSuppressAngleDeg = v, t => t.DirectionalMisalignSuppressAngleDeg);
                DrawFloatRow(listing, "DirectionalMisalignSuppressMaxAngleDeg", "DirectionalMisalignSuppressMaxAngleDeg (deg)", () => p.DirectionalMisalignSuppressMaxAngleDeg, v => p.DirectionalMisalignSuppressMaxAngleDeg = v, t => t.DirectionalMisalignSuppressMaxAngleDeg);
                DrawFloatRow(listing, "DirectionalMisalignThrustScaleAtMax", "DirectionalMisalignThrustScaleAtMax", () => p.DirectionalMisalignThrustScaleAtMax, v => p.DirectionalMisalignThrustScaleAtMax = v, t => t.DirectionalMisalignThrustScaleAtMax);
                DrawFloatRow(listing, "DirectionalMisalignExtraBrakeMultiplier", "DirectionalMisalignExtraBrakeMultiplier", () => p.DirectionalMisalignExtraBrakeMultiplier, v => p.DirectionalMisalignExtraBrakeMultiplier = v, t => t.DirectionalMisalignExtraBrakeMultiplier);
                DrawFloatRow(listing, "DirectionalMisalignExtraDragMultiplier", "DirectionalMisalignExtraDragMultiplier", () => p.DirectionalMisalignExtraDragMultiplier, v => p.DirectionalMisalignExtraDragMultiplier = v, t => t.DirectionalMisalignExtraDragMultiplier);

                DrawFloatRow(listing, "DirectionalHardStopAngleDeg", "DirectionalHardStopAngleDeg (deg)", () => p.DirectionalHardStopAngleDeg, v => p.DirectionalHardStopAngleDeg = v, t => t.DirectionalHardStopAngleDeg);
                DrawFloatRow(listing, "DirectionalHardStopDecelMultiplier", "DirectionalHardStopDecelMultiplier", () => p.DirectionalHardStopDecelMultiplier, v => p.DirectionalHardStopDecelMultiplier = v, t => t.DirectionalHardStopDecelMultiplier);
                DrawFloatRow(listing, "DirectionalHardStopDragMultiplier", "DirectionalHardStopDragMultiplier", () => p.DirectionalHardStopDragMultiplier, v => p.DirectionalHardStopDragMultiplier = v, t => t.DirectionalHardStopDragMultiplier);
                DrawBoolRow(listing, "DirectionalHardStopDisableThrust", () => p.DirectionalHardStopDisableThrust, v => p.DirectionalHardStopDisableThrust = v, t => t.DirectionalHardStopDisableThrust);
            }
            finally
            {
                GUI.enabled = guiPrev;
            }
        }

        // ====== Directional→Omni handoff corridor ======
        DrawSectionHeader(listing, "Directional→Omni handoff corridor");
        DrawBoolRow(
            listing,
            "EnableDirectionalToOmniHandoffSpeedCap",
            () => p.EnableDirectionalToOmniHandoffSpeedCap,
            v => p.EnableDirectionalToOmniHandoffSpeedCap = v,
            t => t.EnableDirectionalToOmniHandoffSpeedCap
        );
        DrawIntRow(
            listing,
            "DirectionalToOmniHandoffReachTicks",
            "DirectionalToOmniHandoffReachTicks (ticks)",
            () => p.DirectionalToOmniHandoffReachTicks,
            v => p.DirectionalToOmniHandoffReachTicks = v,
            t => t.DirectionalToOmniHandoffReachTicks
        );
        DrawFloatRow(
            listing,
            "DirectionalToOmniHandoffMaxSpeedCellsPerSecond",
            "DirectionalToOmniHandoffMaxSpeedCellsPerSecond (cells/s)",
            () => p.DirectionalToOmniHandoffMaxSpeedCellsPerSecond,
            v => p.DirectionalToOmniHandoffMaxSpeedCellsPerSecond = v,
            t => t.DirectionalToOmniHandoffMaxSpeedCellsPerSecond
        );

        // ====== Path speed constraint ======
        DrawSectionHeader(listing, "Path speed constraint");
        DrawBoolRow(listing, "EnablePathSpeedConstraintPlanner", () => p.EnablePathSpeedConstraintPlanner, v => p.EnablePathSpeedConstraintPlanner = v, t => t.EnablePathSpeedConstraintPlanner);
        DrawBoolRow(listing, "EnablePathLegProjectionAdvance", () => p.EnablePathLegProjectionAdvance, v => p.EnablePathLegProjectionAdvance = v, t => t.EnablePathLegProjectionAdvance);

        // ====== Path arrival defaults ======
        DrawSectionHeader(listing, "Path arrival defaults");
        DrawFloatRow(
            listing,
            "DefaultArrivalTargetSpeedCellsPerSecond",
            "DefaultArrivalTargetSpeedCellsPerSecond (cells/s)",
            () => p.DefaultArrivalTargetSpeedCellsPerSecond,
            v => p.DefaultArrivalTargetSpeedCellsPerSecond = v,
            t => t.DefaultArrivalTargetSpeedCellsPerSecond
        );
        DrawEnumRow(listing, "DefaultArrivalApproachMode", () => p.DefaultArrivalApproachMode, v => p.DefaultArrivalApproachMode = v, t => t.DefaultArrivalApproachMode);

        // ====== Predictive approach (path + handoff shared) ======
        DrawSectionHeader(listing, "Predictive approach (path + handoff shared)");
        DrawEditorNote(
            listing,
            "PredictiveSpeedCapThrustHeadroomGain / PredictiveOverspeedBrakeBand: used in any Predictive zone in DroneHorizontalFlightSolver; path lookahead and Directional→Omni handoff share these."
        );
        DrawFloatRow(
            listing,
            "PredictiveApproachBufferCells",
            "PredictiveApproachBufferCells (cells)",
            () => p.PredictiveApproachBufferCells,
            v => p.PredictiveApproachBufferCells = v,
            t => t.PredictiveApproachBufferCells
        );
        DrawFloatRow(
            listing,
            "PredictiveSpeedCapThrustHeadroomGain",
            "PredictiveSpeedCapThrustHeadroomGain",
            () => p.PredictiveSpeedCapThrustHeadroomGain,
            v => p.PredictiveSpeedCapThrustHeadroomGain = v,
            t => t.PredictiveSpeedCapThrustHeadroomGain
        );
        DrawFloatRow(
            listing,
            "PredictiveOverspeedBrakeBand",
            "PredictiveOverspeedBrakeBand (rel. to cap)",
            () => p.PredictiveOverspeedBrakeBand,
            v => p.PredictiveOverspeedBrakeBand = v,
            t => t.PredictiveOverspeedBrakeBand
        );

        // ====== HardBrake approach buffer ======
        DrawSectionHeader(listing, "HardBrake approach buffer");
        DrawFloatRow(
            listing,
            "ArrivalStopDistanceCells",
            "ArrivalStopDistanceCells (cells)",
            () => p.ArrivalStopDistanceCells,
            v => p.ArrivalStopDistanceCells = v,
            t => t.ArrivalStopDistanceCells
        );

        // ====== Arrival lateral damping ======
        DrawSectionHeader(listing, "Arrival lateral damping");
        DrawFloatRow(
            listing,
            "ArrivalOvershootCorrectionGain",
            "ArrivalOvershootCorrectionGain",
            () => p.ArrivalOvershootCorrectionGain,
            v => p.ArrivalOvershootCorrectionGain = v,
            t => t.ArrivalOvershootCorrectionGain
        );

        // ====== Directional velocity heading turn ======
        DrawSectionHeader(listing, "Directional velocity heading turn");
        DrawFloatRow(
            listing,
            "DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed",
            "DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed (deg/60t)",
            () => p.DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed,
            v => p.DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed = v,
            t => t.DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed
        );
        DrawFloatRow(
            listing,
            "DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed",
            "DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed (deg/60t)",
            () => p.DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed,
            v => p.DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed = v,
            t => t.DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed
        );
        DrawFloatRow(
            listing,
            "DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond",
            "DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond (cells/s)",
            () => p.DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond,
            v => p.DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond = v,
            t => t.DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond
        );
        DrawFloatRow(
            listing,
            "DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier",
            "DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier",
            () => p.DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier,
            v => p.DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier = v,
            t => t.DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier
        );
        DrawEnumRow(
            listing,
            "DirectionalVelocityHeadingTurnRateCurve",
            () => p.DirectionalVelocityHeadingTurnRateCurve,
            v => p.DirectionalVelocityHeadingTurnRateCurve = v,
            t => t.DirectionalVelocityHeadingTurnRateCurve
        );

        // ====== Debug ======
        DrawSectionHeader(listing, "Debug");
        DrawBoolRow(listing, "DebugShowModeTransitions", () => p.DebugShowModeTransitions, v => p.DebugShowModeTransitions = v, t => t.DebugShowModeTransitions);
        DrawBoolRow(listing, "DebugShowTurnRate", () => p.DebugShowTurnRate, v => p.DebugShowTurnRate = v, t => t.DebugShowTurnRate);
        DrawBoolRow(listing, "DebugShowBrakingPlan", () => p.DebugShowBrakingPlan, v => p.DebugShowBrakingPlan = v, t => t.DebugShowBrakingPlan);

        listing.End();
        Widgets.EndScrollView();

        float bottomY = inRect.yMax - BottomBarHeight;
        if (Widgets.ButtonText(new Rect(inRect.x, bottomY, inRect.width, 30f), "保存到 ProfileTestSetting.xml"))
        {
            ProfileTestSettingStorage.Save();
        }

        if (Widgets.ButtonText(new Rect(inRect.x, bottomY + 34f, inRect.width, 30f), "将当前槽飞控套用到所有演示无人机"))
        {
            ApplyCurrentSlotToDemoDrones();
        }

        if (GUI.changed)
        {
            ProfileTestSettingStorage.MarkDirty();
        }
    }

    private void RevertCurrentSlotFromStaticTemplate()
    {
        FlightKinematicsProfile src = editSlot switch
        {
            1 => FlightKinematicsProfile.PiercingPrep,
            2 => FlightKinematicsProfile.PiercingRun,
            _ => FlightKinematicsProfile.DefaultProfile
        };
        EditedProfile.CopyValuesFrom(src);
        RefreshTextBuffers();
        ProfileTestSettingStorage.MarkDirty();
    }

    // ───────── Section header ─────────

    private static void DrawSectionHeader(Listing_Standard listing, string label)
    {
        listing.GapLine(8f);
        Text.Font = GameFont.Small;
        GUI.color = new Color(1f, 0.85f, 0.4f);
        listing.Label($"── {label} ──");
        GUI.color = Color.white;
    }

    private static void DrawEditorNote(Listing_Standard listing, string text)
    {
        listing.Gap(4f);
        GameFont prev = Text.Font;
        Text.Font = GameFont.Tiny;
        Color prevC = GUI.color;
        GUI.color = new Color(0.72f, 0.72f, 0.72f);
        listing.Label(text);
        GUI.color = prevC;
        Text.Font = prev;
    }

    // ───────── Bool row ─────────

    private void DrawBoolRow(
        Listing_Standard listing,
        string label,
        Func<bool> getter,
        Action<bool> setter,
        Func<FlightKinematicsProfile, bool> templateField
    )
    {
        bool modified = getter() != templateField(StaticTemplateForEditSlot);
        Color prevColor = GUI.color;
        if (modified)
        {
            GUI.color = ModifiedFieldColor;
        }

        try
        {
            Rect row = listing.GetRect(RowHeight);
            bool before = getter();
            bool val = before;
            Widgets.CheckboxLabeled(row, label, ref val);
            if (val != before)
            {
                setter(val);
            }
        }
        finally
        {
            GUI.color = prevColor;
        }
    }

    // ───────── Float row ─────────

    private void DrawFloatRow(
        Listing_Standard listing,
        string key,
        string label,
        Func<float> getter,
        Action<float> setter,
        Func<FlightKinematicsProfile, float> templateField
    )
    {
        bool modified = !Mathf.Approximately(getter(), templateField(StaticTemplateForEditSlot));
        Color prevColor = GUI.color;
        if (modified)
        {
            GUI.color = ModifiedFieldColor;
        }

        try
        {
            Rect row = listing.GetRect(RowHeight);
            float labelW = row.width * LabelRatio;
            Rect labelRect = new(row.x, row.y, labelW, row.height);
            Rect fieldRect = new(row.x + labelW + 4f, row.y, row.width - labelW - 4f, row.height);

            Widgets.Label(labelRect, label);

            if (!textBuffers.ContainsKey(key))
            {
                textBuffers[key] = getter().ToString("G", CultureInfo.InvariantCulture);
            }

            string prev = textBuffers[key];
            string next = Widgets.TextField(fieldRect, prev);
            if (next != prev)
            {
                textBuffers[key] = next;
                if (float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
                {
                    setter(parsed);
                }
            }
        }
        finally
        {
            GUI.color = prevColor;
        }
    }

    // ───────── Int row ─────────

    private void DrawIntRow(
        Listing_Standard listing,
        string key,
        string label,
        Func<int> getter,
        Action<int> setter,
        Func<FlightKinematicsProfile, int> templateField
    )
    {
        bool modified = getter() != templateField(StaticTemplateForEditSlot);
        Color prevColor = GUI.color;
        if (modified)
        {
            GUI.color = ModifiedFieldColor;
        }

        try
        {
            Rect row = listing.GetRect(RowHeight);
            float labelW = row.width * LabelRatio;
            Rect labelRect = new(row.x, row.y, labelW, row.height);
            Rect fieldRect = new(row.x + labelW + 4f, row.y, row.width - labelW - 4f, row.height);

            Widgets.Label(labelRect, label);

            if (!textBuffers.ContainsKey(key))
            {
                textBuffers[key] = getter().ToString(CultureInfo.InvariantCulture);
            }

            string prev = textBuffers[key];
            string next = Widgets.TextField(fieldRect, prev);
            if (next != prev)
            {
                textBuffers[key] = next;
                if (int.TryParse(next, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                {
                    setter(parsed);
                }
            }
        }
        finally
        {
            GUI.color = prevColor;
        }
    }

    // ───────── String row ─────────

    private void DrawStringRow(
        Listing_Standard listing,
        string key,
        string label,
        Func<string> getter,
        Action<string> setter,
        Func<FlightKinematicsProfile, string> templateField
    )
    {
        string cur = getter() ?? "";
        string def = templateField(StaticTemplateForEditSlot) ?? "";
        bool modified = !string.Equals(cur, def, StringComparison.Ordinal);
        Color prevColor = GUI.color;
        if (modified)
        {
            GUI.color = ModifiedFieldColor;
        }

        try
        {
            Rect row = listing.GetRect(RowHeight);
            float labelW = row.width * LabelRatio;
            Rect labelRect = new(row.x, row.y, labelW, row.height);
            Rect fieldRect = new(row.x + labelW + 4f, row.y, row.width - labelW - 4f, row.height);

            Widgets.Label(labelRect, label);

            if (!textBuffers.ContainsKey(key))
            {
                textBuffers[key] = getter() ?? "";
            }

            string prev = textBuffers[key];
            string next = Widgets.TextField(fieldRect, prev);
            if (next != prev)
            {
                textBuffers[key] = next;
                setter(next);
            }
        }
        finally
        {
            GUI.color = prevColor;
        }
    }

    // ───────── Enum row ─────────

    private void DrawEnumRow<T>(
        Listing_Standard listing,
        string label,
        Func<T> getter,
        Action<T> setter,
        Func<FlightKinematicsProfile, T> templateField
    )
        where T : Enum
    {
        T current = getter();
        bool modified = !EqualityComparer<T>.Default.Equals(current, templateField(StaticTemplateForEditSlot));
        Color prevColor = GUI.color;
        if (modified)
        {
            GUI.color = ModifiedFieldColor;
        }

        try
        {
            Rect row = listing.GetRect(RowHeight);
            float labelW = row.width * LabelRatio;
            Widgets.Label(new Rect(row.x, row.y, labelW, row.height), label);

            T[] values = (T[])Enum.GetValues(typeof(T));
            float btnArea = row.width - labelW - 4f;
            float btnW = btnArea / values.Length;

            for (int i = 0; i < values.Length; i++)
            {
                Rect btnRect = new(row.x + labelW + 4f + btnW * i, row.y, btnW, row.height);
                bool selected = current.Equals(values[i]);
                if (Widgets.ButtonText(btnRect, values[i].ToString(), drawBackground: true, doMouseoverSound: true, active: !selected))
                {
                    if (!selected)
                    {
                        setter(values[i]);
                    }
                }

                if (selected)
                {
                    Widgets.DrawHighlight(btnRect);
                }
            }
        }
        finally
        {
            GUI.color = prevColor;
        }
    }

    // ───────── Text buffer refresh ─────────

    private void RefreshTextBuffers()
    {
        FlightKinematicsProfile p = EditedProfile;
        textBuffers.Clear();

        SetBuf("ProfileId", p.ProfileId);
        SetBuf("CoastAndDirectionalEntryDecelCellsPerSecondSq", p.CoastAndDirectionalEntryDecelCellsPerSecondSq);
        SetBuf("BodyYawMaxTurnStepDegPerTick", p.BodyYawMaxTurnStepDegPerTick);
        SetBuf("HoverBase", p.HoverBase);
        SetBuf("HoverAmplitude", p.HoverAmplitude);
        SetBuf("HoverBobSpeed", p.HoverBobSpeed);
        SetBuf("HoverSyncFrequencyKey", p.HoverSyncFrequencyKey);
        SetBuf("HoverXBase", p.HoverXBase);
        SetBuf("HoverXAmplitude", p.HoverXAmplitude);
        SetBuf("HoverXBobSpeed", p.HoverXBobSpeed);
        SetBuf("JetMainSizeMultiplier", p.JetMainSizeMultiplier);
        SetBuf("JetRcsSizeMultiplier", p.JetRcsSizeMultiplier);
        SetBuf("JetRcsOmniPowerMultiplier", p.JetRcsOmniPowerMultiplier);
        SetBuf("JetMainGrowResponsePerSecond", p.JetMainGrowResponsePerSecond);
        SetBuf("JetMainShrinkResponsePerSecond", p.JetMainShrinkResponsePerSecond);
        SetBuf("JetRcsGrowResponsePerSecond", p.JetRcsGrowResponsePerSecond);
        SetBuf("JetRcsShrinkResponsePerSecond", p.JetRcsShrinkResponsePerSecond);
        SetBuf("TargetVelocityLerp", p.TargetVelocityLerp);
        SetBuf("TargetVelocityDeadzonePerTick", p.TargetVelocityDeadzonePerTick);
        SetBuf("SnapDistance", p.SnapDistance);
        SetBuf("SnapSpeedPerTick", p.SnapSpeedPerTick);
        SetBuf("SnapTargetSpeedPerTick", p.SnapTargetSpeedPerTick);
        SetBuf("SafetyAccelCapCellsPerSecondSq", p.SafetyAccelCapCellsPerSecondSq);
        SetBuf("SpringFrequencyHz", p.SpringFrequencyHz);
        SetBuf("DampingRatio", p.DampingRatio);
        SetBuf("RelativeVelocityDamping", p.RelativeVelocityDamping);
        SetBuf("LinearDrag", p.LinearDrag);
        SetBuf("OmniMaxSpeedCellsPerSecond", p.OmniMaxSpeedCellsPerSecond);
        SetBuf("OmniMaxAccelCellsPerSecondSq", p.OmniMaxAccelCellsPerSecondSq);
        SetBuf("DirectionalVelocitySteeringAccelCellsPerSecondSq", p.DirectionalVelocitySteeringAccelCellsPerSecondSq);
        SetBuf("DirectionalVelocitySteeringMinSpeedCellsPerSecond", p.DirectionalVelocitySteeringMinSpeedCellsPerSecond);
        SetBuf("DirectionalVelocitySteeringWeight", p.DirectionalVelocitySteeringWeight);
        SetBuf("DirectionalVelocitySteeringSpeedPreserve", p.DirectionalVelocitySteeringSpeedPreserve);
        SetBuf("DirectionalForwardAccelCellsPerSecondSq", p.DirectionalForwardAccelCellsPerSecondSq);
        SetBuf("DirectionalForwardDecelCellsPerSecondSq", p.DirectionalForwardDecelCellsPerSecondSq);
        SetBuf("DirectionalDragLinear", p.DirectionalDragLinear);
        SetBuf("DirectionalMaxSpeedCellsPerSecond", p.DirectionalMaxSpeedCellsPerSecond);
        SetBuf("DirectionalBrakePlanningSafetyFactor", p.DirectionalBrakePlanningSafetyFactor);
        SetBuf("DirectionalEnterAccelAngleDeg", p.DirectionalEnterAccelAngleDeg);
        SetBuf("DirectionalAlignThrustExponent", p.DirectionalAlignThrustExponent);
        SetBuf("DirectionalMisalignCoastBrake", p.DirectionalMisalignCoastBrake);
        SetBuf("DirectionalMisalignSuppressAngleDeg", p.DirectionalMisalignSuppressAngleDeg);
        SetBuf("DirectionalMisalignSuppressMaxAngleDeg", p.DirectionalMisalignSuppressMaxAngleDeg);
        SetBuf("DirectionalMisalignThrustScaleAtMax", p.DirectionalMisalignThrustScaleAtMax);
        SetBuf("DirectionalMisalignExtraBrakeMultiplier", p.DirectionalMisalignExtraBrakeMultiplier);
        SetBuf("DirectionalMisalignExtraDragMultiplier", p.DirectionalMisalignExtraDragMultiplier);
        SetBuf("DirectionalHardStopAngleDeg", p.DirectionalHardStopAngleDeg);
        SetBuf("DirectionalHardStopDecelMultiplier", p.DirectionalHardStopDecelMultiplier);
        SetBuf("DirectionalHardStopDragMultiplier", p.DirectionalHardStopDragMultiplier);
        SetBuf("DirectionalToOmniHandoffMaxSpeedCellsPerSecond", p.DirectionalToOmniHandoffMaxSpeedCellsPerSecond);
        SetBuf("PredictiveSpeedCapThrustHeadroomGain", p.PredictiveSpeedCapThrustHeadroomGain);
        SetBuf("PredictiveOverspeedBrakeBand", p.PredictiveOverspeedBrakeBand);
        SetBuf("DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed", p.DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed);
        SetBuf("DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed", p.DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed);
        SetBuf("DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond", p.DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond);
        SetBuf("DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier", p.DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier);
        SetBuf("DirectionalToOmniHandoffReachTicks", p.DirectionalToOmniHandoffReachTicks);
        SetBuf("DefaultArrivalTargetSpeedCellsPerSecond", p.DefaultArrivalTargetSpeedCellsPerSecond);
        SetBuf("PredictiveApproachBufferCells", p.PredictiveApproachBufferCells);
        SetBuf("ArrivalStopDistanceCells", p.ArrivalStopDistanceCells);
        SetBuf("ArrivalOvershootCorrectionGain", p.ArrivalOvershootCorrectionGain);
    }

    private void SetBuf(string key, float val) => textBuffers[key] = val.ToString("G", CultureInfo.InvariantCulture);
    private void SetBuf(string key, int val) => textBuffers[key] = val.ToString(CultureInfo.InvariantCulture);
    private void SetBuf(string key, string val) => textBuffers[key] = val ?? "";

    // ───────── Apply to drones ─────────

    private void ApplyCurrentSlotToDemoDrones()
    {
        if (boundPawn == null || !boundPawn.Spawned)
        {
            return;
        }

        List<Thing> drones = DemoDronePawnCommandUtility.FindOwnedSpawnedDemoDrones(boundPawn);
        for (int i = 0; i < drones.Count; i++)
        {
            Comp_DemoDroneRuntime comp = drones[i].TryGetComp<Comp_DemoDroneRuntime>();
            comp?.OverrideFlightProfile(EditedProfile);
        }
    }

    // ───────── Height estimation ─────────

    private static float EstimateInnerHeight()
    {
        // 15 section headers（角度门控合并对准锥/未对准/硬刹为一栏）+ ~63 控件行 + 说明行 + gap
        return 15 * (SectionHeaderHeight + 12f) + 63 * RowHeight + 60f;
    }
}
