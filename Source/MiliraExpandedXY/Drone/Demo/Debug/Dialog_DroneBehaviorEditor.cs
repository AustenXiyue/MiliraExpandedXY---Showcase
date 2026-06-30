using System;
using System.Collections.Generic;
using System.Globalization;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics;
using MiliraExpandedXY.Drone.Decision.Xml;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Drone.Demo;

[StaticConstructorOnStartup]
public sealed class Dialog_DroneBehaviorEditor : Window
{
    private const float ContentInsetX = 48f;
    private const float ContentInsetTop = 96f;
    private const float ContentInsetBottom = 48f;
    private const float RegionGap = 12f;
    private const float BoxPadding = 6f;
    private const float ScrollContentRightInset = 24f;
    private const float AreaBorderThickness = 2f;
    private const float AreaCornerLength = 14f;
    private const float AreaCornerThickness = 2f;
    private const string CodexBackgroundTexPath = "MiliraExpandedXY/UI/CodexBackground";
    private const string CountrySymbolTexPath = "MiliraExpandedXY/UI/Symbol/CountrySymbol";
    private const float CountrySymbolAlpha = 0.12f;
    private const float CountrySymbolScale = 1.35f;

    private static readonly Color ColorDivider = new(51f / 255f, 65f / 255f, 85f / 255f, 0.5f);
    private static readonly Color ColorPanelBorder = new(51f / 255f, 65f / 255f, 85f / 255f, 0.5f);
    private static readonly Color ColorPanelFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.5f);
    private static readonly Color ColorToolbarFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.5f);
    private static readonly Color ColorBorderHover = new(31f / 255f, 190f / 255f, 214f / 255f, 0.5f);
    private static readonly Color ColorCornerTrimFixed = new(31f / 255f, 190f / 255f, 214f / 255f, 0.6f);
    private static readonly Color ColorHeaderAccent = new(34f / 255f, 211f / 255f, 238f / 255f, 1f);
    private static readonly Color ColorHeaderSubtitle = new(144f / 255f, 161f / 255f, 185f / 255f, 1f);
    private static readonly Color ColorSelectedAreaFill = new(34f / 255f, 211f / 255f, 238f / 255f, 0.2f);
    private static readonly Color ColorHoverAreaFill = new(34f / 255f, 211f / 255f, 238f / 255f, 0.08f);
    private static readonly Color ColorScrollNativeMask = new(2f / 255f, 6f / 255f, 23f / 255f, 1f);
    private static readonly Color ColorScrollTrackFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.65f);
    private static readonly Color ColorScrollThumbFill = new(34f / 255f, 211f / 255f, 238f / 255f, 0.35f);
    private static readonly Color ColorChangeAdd = new(74f / 255f, 222f / 255f, 128f / 255f, 1f);
    private static readonly Color ColorChangeModify = new(250f / 255f, 204f / 255f, 21f / 255f, 1f);
    private static readonly Color ColorChangeDelete = new(248f / 255f, 113f / 255f, 113f / 255f, 1f);

    private static Texture2D codexBackgroundTex;
    private static Texture2D countrySymbolTex;
    private static GUIStyle styledTextFieldStyle;
    private static DroneEditorConfigSnapshot droneSettingsClipboard;
    private static ExecuteModuleClipboard executeModuleClipboard;
    private static DecisionUnitClipboard decisionUnitClipboard;
    private static DroneInfoClipboard droneInfoClipboard;

    private readonly Pawn platformPawn;
    private readonly IDroneCarrier selectedCarrier;
    private readonly ITacticalGear selectedTacticalGear;
    private readonly Building editorStation;
    private readonly List<DroneEditorDraftEntry> initialDroneDrafts = new();
    private readonly List<DroneEditorDraftEntry> droneDrafts = new();
    private readonly List<TacticalModuleDef> sustainedTacticalModuleDefs = new();
    private readonly List<TacticalModuleDef> activeTacticalModuleDefs = new();
    private readonly List<string> initialSustainedTacticalModuleIds = new();
    private readonly List<string> initialActiveTacticalModuleIds = new();
    private readonly List<string> sustainedTacticalModuleIds = new();
    private readonly List<string> activeTacticalModuleIds = new();
    private DroneEditorDraftEntry selectedDroneDraft;
    private Vector2 platformDroneScroll;
    private Vector2 executeModuleScroll;
    private Vector2 decisionUnitScroll;
    private Vector2 decisionUnitInfoScroll;
    private Vector2 sustainedTacticalInfoScroll;
    private Vector2 activeTacticalInfoScroll;
    private Vector2 changeCostScroll;
    private Vector2 changeSummaryScroll;
    private string selectedExecuteModuleId;
    private int selectedDecisionUnitIndex = -1;
    private string selectedSustainedTacticalModuleId;
    private string selectedActiveTacticalModuleId;
    private bool platformDroneDeleteMode;
    private bool executeModuleDeleteMode;

    private Comp_DemoDroneRuntime selectedDroneComp => selectedDroneDraft?.RuntimeComp;
    private bool IsTacticalMode => selectedTacticalGear != null;

    public Dialog_DroneBehaviorEditor(Comp_DemoDroneRuntime droneComp)
    {
        platformPawn = droneComp?.OwnerThing as Pawn;
        InitializeWindow();
        CaptureInitialDrafts(droneComp);
        ResetDraftsToInitial(droneComp);
    }

    public Dialog_DroneBehaviorEditor(Pawn platformPawn)
    {
        this.platformPawn = platformPawn;
        InitializeWindow();
        CaptureInitialDrafts(null);
        ResetDraftsToInitial(null);
    }

    public Dialog_DroneBehaviorEditor(Pawn platformPawn, IDroneCarrier selectedCarrier, Building editorStation = null)
    {
        this.platformPawn = platformPawn;
        this.selectedCarrier = selectedCarrier;
        this.editorStation = editorStation;
        InitializeWindow();
        CaptureInitialDrafts(null);
        ResetDraftsToInitial(null);
    }

    public Dialog_DroneBehaviorEditor(Pawn platformPawn, ITacticalGear selectedTacticalGear, Building editorStation = null)
    {
        this.platformPawn = platformPawn;
        this.selectedTacticalGear = selectedTacticalGear;
        this.editorStation = editorStation;
        InitializeWindow();
        sustainedTacticalModuleDefs.AddRange(TacticalGearUtility.BuildEditorModuleDefs(TacticalModuleKind.Sustained));
        activeTacticalModuleDefs.AddRange(TacticalGearUtility.BuildEditorModuleDefs(TacticalModuleKind.Active));
        CaptureInitialTacticalDrafts();
        ResetTacticalDraftsToInitial();
    }

    private void InitializeWindow()
    {
        draggable = false;
        doCloseX = true;
        doWindowBackground = false;
        drawShadow = false;
        absorbInputAroundWindow = false;
        closeOnClickedOutside = false;
        resizeable = false;
    }

    private static void PauseGameIfRunning()
    {
        Find.TickManager?.Pause();
    }

    public override Vector2 InitialSize => new(UI.screenWidth, UI.screenHeight);
    protected override float Margin => 0f;

    public override void PreOpen()
    {
        base.PreOpen();
        PauseGameIfRunning();
    }

    public override void DoWindowContents(Rect inRect)
    {
        if (IsTacticalMode)
        {
            DrawTacticalWindowContents(inRect);
            return;
        }

        if (selectedDroneComp?.parent != null)
        {
            selectedDroneComp.RefreshComputeStats();
        }

        DrawCodexBackground();
        Rect layoutRect = new(
            inRect.x + ContentInsetX,
            inRect.y + ContentInsetTop,
            inRect.width - ContentInsetX * 2f,
            inRect.height - ContentInsetTop - ContentInsetBottom
        );
        DrawCodexHeader(
            inRect,
            layoutRect,
            "MEXY_DroneEditor_Title".Translate(),
            ResolveHeaderSubtitle()
        );
        DrawCountrySymbol(layoutRect);

        float gap = RegionGap;
        float arrowWidth = 40f;
        float statusHeight = Mathf.Clamp(layoutRect.height * 0.16f, 92f, 128f);
        float platformWidth = Mathf.Clamp(layoutRect.width * 0.19f, 220f, 260f);
        float changesWidth = Mathf.Clamp(layoutRect.width * 0.19f, 220f, 290f);
        float leftWidth = layoutRect.width - changesWidth - gap;
        Rect statusRect = new(layoutRect.x, layoutRect.y, leftWidth, statusHeight);
        Rect bodyRect = new(layoutRect.x, statusRect.yMax + gap, leftWidth, layoutRect.height - statusHeight - gap);
        float behaviorWidth = bodyRect.width - platformWidth - gap * 3f - arrowWidth;
        float columnWidth = behaviorWidth / 2f;
        Rect platformRect = new(bodyRect.x, bodyRect.y, platformWidth, bodyRect.height);
        Rect executeRect = new(platformRect.xMax + gap, bodyRect.y, columnWidth, bodyRect.height);
        Rect arrowRect = new(executeRect.xMax + gap, bodyRect.y + 48f, arrowWidth, 36f);
        Rect decisionRect = new(arrowRect.xMax + gap, bodyRect.y, columnWidth, bodyRect.height);
        Rect changesRect = new(layoutRect.xMax - changesWidth, layoutRect.y, changesWidth, layoutRect.height);

        Color prev = GUI.color;
        GUI.color = ColorDivider;
        Widgets.DrawLineHorizontal(bodyRect.x, statusRect.yMax + gap * 0.5f, bodyRect.width);
        Widgets.DrawLineVertical(platformRect.xMax + gap * 0.5f, bodyRect.y, bodyRect.height);
        Widgets.DrawLineVertical(executeRect.xMax + gap * 0.5f, bodyRect.y, bodyRect.height);
        Widgets.DrawLineVertical(decisionRect.xMax + gap * 0.5f, layoutRect.y, layoutRect.height);
        GUI.color = prev;

        DrawDroneStatusDashboard(statusRect);
        DrawPlatformDronePanel(platformRect);
        DrawExecuteModulePanel(executeRect);
        DrawArrowButton(arrowRect);
        DrawDecisionUnitPanel(decisionRect);
        DrawChangesPanel(changesRect);
    }

    private void DrawTacticalWindowContents(Rect inRect)
    {
        DrawCodexBackground();
        Rect layoutRect = new(
            inRect.x + ContentInsetX,
            inRect.y + ContentInsetTop,
            inRect.width - ContentInsetX * 2f,
            inRect.height - ContentInsetTop - ContentInsetBottom
        );
        DrawCodexHeader(
            inRect,
            layoutRect,
            "MEXY_TacticalGear_EditorTitle".Translate(),
            ResolveTacticalHeaderSubtitle()
        );
        DrawCountrySymbol(layoutRect);

        float gap = RegionGap;
        Rect bodyRect = layoutRect;
        float summaryWidth = Mathf.Clamp(bodyRect.width * 0.24f, 260f, 340f);
        float changesWidth = Mathf.Clamp(bodyRect.width * 0.22f, 260f, 320f);
        float moduleWidth = bodyRect.width - summaryWidth - changesWidth - gap * 2f;
        Rect summaryRect = new(bodyRect.x, bodyRect.y, summaryWidth, bodyRect.height);
        Rect moduleRect = new(summaryRect.xMax + gap, bodyRect.y, moduleWidth, bodyRect.height);
        Rect changesRect = new(moduleRect.xMax + gap, bodyRect.y, changesWidth, bodyRect.height);
        float sustainedHeight = Mathf.Clamp(moduleRect.height * 0.5f, 220f, moduleRect.height - 240f);
        Rect sustainedRect = new(moduleRect.x, moduleRect.y, moduleRect.width, sustainedHeight);
        Rect activeRect = new(moduleRect.x, sustainedRect.yMax + gap, moduleRect.width, moduleRect.height - sustainedHeight - gap);

        Color prev = GUI.color;
        GUI.color = ColorDivider;
        Widgets.DrawLineVertical(summaryRect.xMax + gap * 0.5f, bodyRect.y, bodyRect.height);
        Widgets.DrawLineVertical(moduleRect.xMax + gap * 0.5f, bodyRect.y, bodyRect.height);
        GUI.color = prev;

        DrawTacticalDashboardPanel(summaryRect);
        DrawTacticalModulePanel(
            sustainedRect,
            TacticalModuleKind.Sustained,
            "MEXY_TacticalGear_SustainedModules".Translate(),
            sustainedTacticalModuleIds,
            initialSustainedTacticalModuleIds,
            sustainedTacticalModuleDefs,
            TacticalGearState.MaxSustainedModuleCount,
            ref executeModuleScroll,
            ref sustainedTacticalInfoScroll,
            ref selectedSustainedTacticalModuleId
        );
        DrawTacticalModulePanel(
            activeRect,
            TacticalModuleKind.Active,
            "MEXY_TacticalGear_ActiveModules".Translate(),
            activeTacticalModuleIds,
            initialActiveTacticalModuleIds,
            activeTacticalModuleDefs,
            TacticalGearState.MaxActiveModuleCount,
            ref decisionUnitScroll,
            ref activeTacticalInfoScroll,
            ref selectedActiveTacticalModuleId
        );
        DrawChangesPanel(changesRect);
    }

    private void CaptureInitialTacticalDrafts()
    {
        initialSustainedTacticalModuleIds.Clear();
        initialActiveTacticalModuleIds.Clear();
        CopyTacticalModuleIds(selectedTacticalGear?.State?.sustainedModuleIds, initialSustainedTacticalModuleIds, TacticalGearState.MaxSustainedModuleCount);
        CopyTacticalModuleIds(selectedTacticalGear?.State?.activeModuleIds, initialActiveTacticalModuleIds, TacticalGearState.MaxActiveModuleCount);
    }

    private void ResetTacticalDraftsToInitial()
    {
        sustainedTacticalModuleIds.Clear();
        activeTacticalModuleIds.Clear();
        CopyTacticalModuleIds(initialSustainedTacticalModuleIds, sustainedTacticalModuleIds, TacticalGearState.MaxSustainedModuleCount);
        CopyTacticalModuleIds(initialActiveTacticalModuleIds, activeTacticalModuleIds, TacticalGearState.MaxActiveModuleCount);
        selectedSustainedTacticalModuleId = FirstTacticalModuleId(sustainedTacticalModuleIds);
        selectedActiveTacticalModuleId = FirstTacticalModuleId(activeTacticalModuleIds);
        platformDroneScroll = Vector2.zero;
        executeModuleScroll = Vector2.zero;
        decisionUnitScroll = Vector2.zero;
        changeCostScroll = Vector2.zero;
        changeSummaryScroll = Vector2.zero;
        sustainedTacticalInfoScroll = Vector2.zero;
        activeTacticalInfoScroll = Vector2.zero;
    }

    private static void CopyTacticalModuleIds(List<string> source, List<string> target, int maxCount = int.MaxValue)
    {
        if (source == null || target == null)
        {
            return;
        }

        for (int i = 0; i < source.Count; i++)
        {
            string id = NormalizeTacticalModuleId(source[i]);
            if (!id.NullOrEmpty() && !ContainsTacticalModuleId(target, id))
            {
                if (target.Count >= maxCount)
                {
                    return;
                }

                target.Add(id);
            }
        }
    }

    private static string FirstTacticalModuleId(List<string> moduleIds)
    {
        if (moduleIds == null)
        {
            return null;
        }

        for (int i = 0; i < moduleIds.Count; i++)
        {
            string id = NormalizeTacticalModuleId(moduleIds[i]);
            if (!id.NullOrEmpty())
            {
                return id;
            }
        }

        return null;
    }

    private void DrawDroneStatusDashboard(Rect rect)
    {
        DrawPanelFrame(rect);
        Rect inner = rect.ContractedBy(10f);
        Rect metricRect = new(inner.x, inner.y + 6f, inner.width, inner.height - 12f);

        int usedDroneSlots = CountVisibleDroneDrafts();
        int maxDroneSlots = selectedCarrier?.State == null
            ? Mathf.Max(usedDroneSlots, 1)
            : Mathf.Max(0, selectedCarrier.State.capacity);
        DroneCarrierUtility.ResolveDisplayEnergy(selectedCarrier, out float currentEnergy, out float maxEnergy);

        const float metricGap = 8f;
        float metricWidth = Mathf.Max(64f, (metricRect.width - metricGap) * 0.5f);
        Rect energyRect = new(metricRect.x, metricRect.y, metricWidth, metricRect.height);
        Rect slotRect = new(energyRect.xMax + metricGap, metricRect.y, metricRect.xMax - energyRect.xMax - metricGap, metricRect.height);
        DrawTacticalMetricBar(
            energyRect,
            "MEXY_DroneEditor_StatusEnergy".Translate(),
            $"{currentEnergy:0}/{maxEnergy:0}",
            maxEnergy > 0f ? Mathf.Clamp01(currentEnergy / maxEnergy) : 0f,
            ColorHeaderAccent
        );
        DrawTacticalMetricBar(
            slotRect,
            "MEXY_DroneEditor_StatusDroneSlots".Translate(),
            $"{usedDroneSlots}/{maxDroneSlots}",
            maxDroneSlots > 0 ? Mathf.Clamp01((float)usedDroneSlots / maxDroneSlots) : 0f,
            ColorChangeAdd
        );
    }

    private void DrawTacticalStatusDashboard(Rect rect)
    {
        DrawPanelFrame(rect);
        Rect inner = rect.ContractedBy(10f);
        float buttonWidth = 92f;
        float titleWidth = Mathf.Clamp(inner.width * 0.25f, 220f, 320f);
        Rect titleRect = new(inner.x, inner.y, titleWidth, inner.height);
        Rect buttonRow = new(inner.xMax - buttonWidth * 2f - 8f, inner.y + 4f, buttonWidth * 2f + 8f, 28f);
        Rect metricRect = new(titleRect.xMax + 12f, inner.y + 6f, buttonRow.x - titleRect.xMax - 24f, inner.height - 12f);

        Color prevColor = GUI.color;
        GameFont prevFont = Text.Font;
        GUI.color = ColorHeaderAccent;
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(titleRect.x, titleRect.y, titleRect.width, 30f), "MEXY_TacticalGear_StatusTitle".Translate());
        GUI.color = ColorHeaderSubtitle;
        Text.Font = GameFont.Small;
        Widgets.Label(new Rect(titleRect.x, titleRect.y + 32f, titleRect.width, 24f), selectedTacticalGear?.Label ?? "MEXY_TacticalGear_MissingGear".Translate().ToString());
        Widgets.Label(new Rect(titleRect.x, titleRect.y + 56f, titleRect.width, 24f), ResolveTacticalHeaderSubtitle());
        Text.Font = prevFont;
        GUI.color = prevColor;

        Rect resetRect = new(buttonRow.x, buttonRow.y, buttonWidth, buttonRow.height);
        Rect confirmRect = new(resetRect.xMax + 8f, buttonRow.y, buttonWidth, buttonRow.height);
        if (DrawStyledButton(resetRect, "MEXY_DroneEditor_Reset".Translate()))
        {
            ResetTacticalDraftsToInitial();
        }

        if (DrawStyledButton(confirmRect, "MEXY_DroneEditor_Confirm".Translate()))
        {
            ApplyDraftsAndClose();
        }

        float energyMax = Mathf.Max(1f, selectedTacticalGear?.MaxEnergy ?? 1f);
        DrawTacticalMetricBar(
            metricRect,
            "MEXY_TacticalGear_StatusEnergy".Translate(),
            $"{(selectedTacticalGear?.CurrentEnergy ?? 0f):0}/{energyMax:0}",
            Mathf.Clamp01((selectedTacticalGear?.CurrentEnergy ?? 0f) / energyMax),
            ColorHeaderAccent
        );
    }

    private void DrawTacticalDashboardPanel(Rect rect)
    {
        DrawPanelFrame(rect);
        Rect inner = rect.ContractedBy(8f);
        GUI.color = ColorHeaderAccent;
        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), "MEXY_TacticalGear_DashboardTitle".Translate());
        GUI.color = Color.white;

        float y = inner.y + 30f;
        float energyMax = Mathf.Max(1f, selectedTacticalGear?.MaxEnergy ?? 1f);
        float energyCurrent = selectedTacticalGear?.CurrentEnergy ?? 0f;
        Rect energyLabelRect = new(inner.x, y, inner.width, 18f);
        Rect energyValueRect = new(inner.x, y + 24f, Mathf.Min(82f, inner.width * 0.36f), 18f);
        Rect energyBarRect = new(energyValueRect.xMax + 8f, y + 27f, inner.xMax - energyValueRect.xMax - 8f, 12f);
        Color prevColor = GUI.color;
        TextAnchor prevAnchor = Text.Anchor;
        GUI.color = ColorHeaderSubtitle;
        Widgets.Label(energyLabelRect, "MEXY_TacticalGear_StatusEnergy".Translate());
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(energyValueRect, $"{energyCurrent:0}/{energyMax:0}");
        Text.Anchor = prevAnchor;
        if (energyBarRect.width > 12f)
        {
            Widgets.DrawRectFast(energyBarRect, ColorScrollTrackFill);
            Widgets.DrawRectFast(
                new Rect(energyBarRect.x, energyBarRect.y, energyBarRect.width * Mathf.Clamp01(energyCurrent / energyMax), energyBarRect.height),
                ColorHeaderAccent
            );
        }

        GUI.color = prevColor;
        y += 54f;

        Widgets.Label(new Rect(inner.x, y, inner.width, 24f), "MEXY_TacticalGear_MaxSustainedDuration".Translate(ResolveTacticalMaxSustainedDuration()));
        y += 32f;

        Rect listOuter = new(inner.x, y, inner.width, inner.yMax - y);
        float sustainedRowsHeight = sustainedTacticalModuleIds.Count == 0 ? 32f : sustainedTacticalModuleIds.Count * 88f;
        float activeRowsHeight = activeTacticalModuleIds.Count == 0 ? 32f : activeTacticalModuleIds.Count * 132f;
        Rect listInner = new(0f, 0f, listOuter.width - ScrollContentRightInset, Mathf.Max(40f, sustainedRowsHeight + activeRowsHeight + 64f));
        Widgets.BeginScrollView(listOuter, ref platformDroneScroll, listInner);
        float localY = 0f;
        DrawTacticalDashboardSectionRows(listInner, ref localY, "MEXY_TacticalGear_SustainedModules".Translate(), sustainedTacticalModuleIds, TacticalModuleKind.Sustained);
        localY += 8f;
        DrawTacticalDashboardSectionRows(listInner, ref localY, "MEXY_TacticalGear_ActiveModules".Translate(), activeTacticalModuleIds, TacticalModuleKind.Active);
        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(listOuter, platformDroneScroll.y, listInner.height);
    }

    private void DrawTacticalDashboardSectionRows(Rect listInner, ref float y, string title, List<string> moduleIds, TacticalModuleKind kind)
    {
        GUI.color = ColorHeaderAccent;
        Widgets.Label(new Rect(0f, y, listInner.width, 24f), title);
        GUI.color = Color.white;
        y += 28f;

        if (moduleIds == null || moduleIds.Count == 0)
        {
            Widgets.Label(new Rect(0f, y, listInner.width, 24f), "MEXY_TacticalGear_NoModulesInstalled".Translate());
            y += 32f;
            return;
        }

        for (int i = 0; i < moduleIds.Count; i++)
        {
            string id = NormalizeTacticalModuleId(moduleIds[i]);
            TacticalModuleDef def = ResolveTacticalModuleDef(id);
            float rowHeight = kind == TacticalModuleKind.Active ? 124f : 80f;
            Rect rowRect = new(0f, y, listInner.width, rowHeight);
            DrawStyledRowBackground(rowRect, false);
            DrawColoredLabel(new Rect(rowRect.x + 8f, rowRect.y + 6f, rowRect.width - 16f, 22f), ResolveTacticalModuleLabel(id), ResolveTacticalModuleChangeKind(kind, id));
            string stats = BuildTacticalDashboardRowText(def, kind);
            Widgets.Label(new Rect(rowRect.x + 8f, rowRect.y + 30f, rowRect.width - 16f, rowRect.height - 36f), stats);
            y += rowHeight + 8f;
        }
    }

    private static void DrawTacticalMetricBar(Rect rect, string label, string value, float fillPct, Color color)
    {
        DrawPanelFrame(rect);
        Rect inner = rect.ContractedBy(6f);
        Color prevColor = GUI.color;
        TextAnchor prevAnchor = Text.Anchor;
        GUI.color = ColorHeaderSubtitle;
        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 18f), label);
        Rect barRect = new(inner.x, inner.y + 22f, inner.width, 12f);
        Widgets.DrawRectFast(barRect, ColorScrollTrackFill);
        Widgets.DrawRectFast(new Rect(barRect.x, barRect.y, barRect.width * Mathf.Clamp01(fillPct), barRect.height), color);
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.MiddleCenter;
        Widgets.Label(new Rect(inner.x, inner.y + 36f, inner.width, inner.height - 36f), value);
        Text.Anchor = prevAnchor;
        GUI.color = prevColor;
    }

    private void DrawTacticalModuleInfoBlock(Rect rect, string title, string body, ref Vector2 scroll)
    {
        DrawPanelFrame(rect);
        Rect inner = rect.ContractedBy(8f);
        Color prevColor = GUI.color;
        GameFont prevFont = Text.Font;
        bool prevWrap = Text.WordWrap;

        GUI.color = ColorHeaderAccent;
        Text.Font = GameFont.Small;
        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), title);

        GUI.color = Color.white;
        Text.WordWrap = true;
        Rect scrollOuter = new(inner.x, inner.y + 28f, inner.width, inner.height - 28f);
        float contentHeight = Mathf.Max(scrollOuter.height, Text.CalcHeight(body, scrollOuter.width - ScrollContentRightInset) + 8f);
        Rect scrollInner = new(0f, 0f, scrollOuter.width - ScrollContentRightInset, contentHeight);
        Widgets.BeginScrollView(scrollOuter, ref scroll, scrollInner);
        Widgets.Label(new Rect(0f, 0f, scrollInner.width, contentHeight), body);
        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(scrollOuter, scroll.y, scrollInner.height);

        Text.WordWrap = prevWrap;
        Text.Font = prevFont;
        GUI.color = prevColor;
    }

    private void DrawTacticalSummaryPanel(Rect rect)
    {
        DrawPanelFrame(rect);
        GUI.color = ColorHeaderAccent;
        Widgets.Label(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, 24f), "MEXY_TacticalGear_ModuleSummary".Translate());
        GUI.color = Color.white;

        Rect listOuter = new(rect.x + 6f, rect.y + 36f, rect.width - 12f, rect.height - 42f);
        int rowCount = Mathf.Max(1, sustainedTacticalModuleIds.Count + activeTacticalModuleIds.Count + 2);
        Rect listInner = new(0f, 0f, listOuter.width - ScrollContentRightInset, Mathf.Max(32f, rowCount * 56f));
        Widgets.BeginScrollView(listOuter, ref platformDroneScroll, listInner);

        float y = 0f;
        DrawTacticalSummarySection(
            listInner,
            ref y,
            "MEXY_TacticalGear_SustainedModules".Translate(),
            sustainedTacticalModuleIds,
            TacticalModuleKind.Sustained
        );
        y += 8f;
        DrawTacticalSummarySection(
            listInner,
            ref y,
            "MEXY_TacticalGear_ActiveModules".Translate(),
            activeTacticalModuleIds,
            TacticalModuleKind.Active
        );

        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(listOuter, platformDroneScroll.y, listInner.height);
    }

    private void DrawTacticalSummarySection(Rect listInner, ref float y, string title, List<string> moduleIds, TacticalModuleKind kind)
    {
        GUI.color = ColorHeaderAccent;
        Widgets.Label(new Rect(0f, y, listInner.width, 24f), title);
        GUI.color = Color.white;
        y += 28f;

        if (moduleIds == null || moduleIds.Count == 0)
        {
            Widgets.Label(new Rect(0f, y, listInner.width, 24f), "MEXY_TacticalGear_NoModulesInstalled".Translate());
            y += 32f;
            return;
        }

        for (int i = 0; i < moduleIds.Count; i++)
        {
            string id = NormalizeTacticalModuleId(moduleIds[i]);
            TacticalModuleDef def = ResolveTacticalModuleDef(id);
            Rect rowRect = new(0f, y, listInner.width, 52f);
            DrawStyledRowBackground(rowRect, false);
            DrawColoredLabel(
                new Rect(rowRect.x + 6f, rowRect.y + 4f, rowRect.width - 12f, 22f),
                ResolveTacticalModuleLabel(id),
                ResolveTacticalModuleChangeKind(kind, id)
            );
            Widgets.Label(
                new Rect(rowRect.x + 6f, rowRect.y + 26f, rowRect.width - 12f, 22f),
                "MEXY_TacticalGear_SummaryRow".Translate(ResolveTacticalModuleEnergy(def), FormatTacticalModuleMaterials(def))
            );
            y += 56f;
        }
    }

    private void DrawTacticalModulePanel(
        Rect rect,
        TacticalModuleKind kind,
        string title,
        List<string> moduleIds,
        List<string> initialModuleIds,
        List<TacticalModuleDef> availableDefs,
        int maxModules,
        ref Vector2 scroll,
        ref Vector2 infoScroll,
        ref string selectedModuleId
    )
    {
        DrawPanelFrame(rect);
        GUI.color = ColorHeaderAccent;
        int moduleCount = moduleIds?.Count ?? 0;
        Widgets.Label(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 42f, 24f), $"{title} ({moduleCount}/{maxModules})");
        GUI.color = Color.white;

        Rect addRect = new(rect.xMax - 32f, rect.y + 6f, 22f, 22f);
        bool canAdd = moduleCount < maxModules;
        bool oldEnabled = GUI.enabled;
        GUI.enabled = canAdd;
        if (DrawStyledButton(addRect, "+"))
        {
            OpenAddTacticalModuleMenu(kind, moduleIds, availableDefs, maxModules, ref selectedModuleId);
        }
        GUI.enabled = oldEnabled;
        if (!canAdd)
        {
            TooltipHandler.TipRegion(addRect, "MEXY_TacticalGear_ModuleLimitReached".Translate(ResolveTacticalModuleKindLabel(kind), moduleCount, maxModules));
        }

        const float splitGap = 8f;
        const float moduleCardMinHeight = 58f;
        const float moduleCardGap = 8f;
        const float moduleNarrativeTop = 28f;
        const float moduleCardBottomPadding = 6f;
        Rect contentRect = new(rect.x + 6f, rect.y + 36f, rect.width - 12f, rect.height - 42f);
        float splitHeight = Mathf.Max(48f, (contentRect.height - splitGap) * 0.55f);
        Rect listOuter = new(contentRect.x, contentRect.y, contentRect.width, splitHeight);
        Rect infoRect = new(contentRect.x, listOuter.yMax + splitGap, contentRect.width, contentRect.yMax - listOuter.yMax - splitGap);
        float listInnerWidth = listOuter.width - ScrollContentRightInset;
        float listInnerHeight = 32f;
        if (moduleIds != null && moduleIds.Count > 0)
        {
            bool prevMeasureWordWrap = Text.WordWrap;
            Text.WordWrap = true;
            listInnerHeight = 0f;
            for (int i = 0; i < moduleIds.Count; i++)
            {
                string id = NormalizeTacticalModuleId(moduleIds[i]);
                TacticalModuleDef def = ResolveTacticalModuleDef(id);
                string narrative = BuildTacticalModuleCardNarrative(id, def, kind);
                float narrativeWidth = Mathf.Max(1f, listInnerWidth - 50f);
                float narrativeHeight = Text.CalcHeight(narrative, narrativeWidth);
                listInnerHeight += Mathf.Max(moduleCardMinHeight, moduleNarrativeTop + narrativeHeight + moduleCardBottomPadding) + moduleCardGap;
            }

            Text.WordWrap = prevMeasureWordWrap;
        }

        Rect listInner = new(0f, 0f, listInnerWidth, Mathf.Max(32f, listInnerHeight));
        Widgets.BeginScrollView(listOuter, ref scroll, listInner);

        bool prevListWordWrap = Text.WordWrap;
        Text.WordWrap = true;
        float y = 0f;
        for (int i = 0; moduleIds != null && i < moduleIds.Count; i++)
        {
            string id = NormalizeTacticalModuleId(moduleIds[i]);
            TacticalModuleDef def = ResolveTacticalModuleDef(id);
            string narrative = BuildTacticalModuleCardNarrative(id, def, kind);
            float narrativeHeight = Text.CalcHeight(narrative, Mathf.Max(1f, listInner.width - 50f));
            float rowHeight = Mathf.Max(moduleCardMinHeight, moduleNarrativeTop + narrativeHeight + moduleCardBottomPadding);
            Rect rowRect = new(0f, y, listInner.width, rowHeight);
            bool selected = string.Equals(selectedModuleId, id, StringComparison.OrdinalIgnoreCase);
            DrawStyledRowBackground(rowRect, selected);

            Rect deleteRect = new(rowRect.x + 6f, rowRect.y + (rowRect.height - 22f) * 0.5f, 24f, 22f);
            if (DrawStyledButton(deleteRect, "X"))
            {
                moduleIds.RemoveAt(i);
                if (string.Equals(selectedModuleId, id, StringComparison.OrdinalIgnoreCase))
                {
                    selectedModuleId = FirstTacticalModuleId(moduleIds);
                }

                Widgets.EndScrollView();
                Text.WordWrap = prevListWordWrap;
                return;
            }

            Rect buttonRect = new(rowRect.x + 36f, rowRect.y, rowRect.width - 42f, rowRect.height);
            if (Widgets.ButtonInvisible(buttonRect))
            {
                selectedModuleId = id;
            }

            string moduleLabel = ResolveTacticalModuleLabel(id);
            Rect nameRect = new(buttonRect.x + 4f, buttonRect.y + 4f, buttonRect.width - 8f, 24f);
            if (kind == TacticalModuleKind.Active && def?.maxCharges > 0)
            {
                int currentCharges = 0;
                List<TacticalModuleChargeEntry> charges = selectedTacticalGear?.State?.activeModuleCharges;
                for (int j = 0; charges != null && j < charges.Count; j++)
                {
                    TacticalModuleChargeEntry entry = charges[j];
                    if (string.Equals(entry?.moduleId, id, StringComparison.OrdinalIgnoreCase))
                    {
                        currentCharges = Mathf.Clamp(entry.charges, 0, def.maxCharges);
                        break;
                    }
                }

                string chargeText = $"{currentCharges}/{def.maxCharges}";
                float chargeTextWidth = Mathf.Ceil(Text.CalcSize(chargeText).x) + 6f;
                float maxNameWidth = Mathf.Max(40f, buttonRect.width - chargeTextWidth - 152f);
                nameRect.width = Mathf.Min(Mathf.Ceil(Text.CalcSize(moduleLabel).x) + 8f, maxNameWidth);
                Rect chargeTextRect = new(nameRect.xMax + 4f, buttonRect.y + 4f, chargeTextWidth, 24f);
                Rect chargeRect = new(chargeTextRect.xMax + 8f, buttonRect.y + 9f, buttonRect.xMax - chargeTextRect.xMax - 18f, 12f);
                if (chargeRect.width > 12f)
                {
                    Widgets.DrawRectFast(chargeRect, ColorScrollTrackFill);
                    Widgets.DrawRectFast(
                        new Rect(chargeRect.x, chargeRect.y, chargeRect.width * Mathf.Clamp01(currentCharges / (float)Mathf.Max(1, def.maxCharges)), chargeRect.height),
                        ColorChangeAdd
                    );
                }

                TextAnchor prevAnchor = Text.Anchor;
                Color prevColor = GUI.color;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = Color.white;
                Widgets.Label(chargeTextRect, chargeText);
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }

            DrawColoredLabel(
                nameRect,
                moduleLabel,
                ContainsTacticalModuleId(initialModuleIds, id) ? StagedChangeKind.None : StagedChangeKind.Add
            );
            Widgets.Label(new Rect(buttonRect.x + 4f, buttonRect.y + moduleNarrativeTop, buttonRect.width - 8f, rowRect.height - moduleNarrativeTop - moduleCardBottomPadding), narrative);
            y += rowHeight + moduleCardGap;
        }

        if (moduleIds == null || moduleIds.Count == 0)
        {
            Widgets.Label(new Rect(0f, 0f, listInner.width, 24f), "MEXY_TacticalGear_NoModulesInstalled".Translate());
        }

        Text.WordWrap = prevListWordWrap;
        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(listOuter, scroll.y, listInner.height);

        TacticalModuleDef selectedDef = ResolveTacticalModuleDef(selectedModuleId);
        string body = selectedDef == null
            ? "MEXY_TacticalGear_NoModuleSelectedDetails".Translate()
            : BuildTacticalModuleDetailText(selectedDef, kind);
        DrawTacticalModuleInfoBlock(infoRect, "MEXY_TacticalGear_ModuleInfo".Translate(), body, ref infoScroll);
    }

    private static void DrawTacticalArrowPlaceholder(Rect rect)
    {
        bool oldEnabled = GUI.enabled;
        GUI.enabled = false;
        DrawStyledButton(rect, ">");
        GUI.enabled = oldEnabled;
    }

    private void CaptureInitialDrafts(Comp_DemoDroneRuntime requestedSelection)
    {
        initialDroneDrafts.Clear();
        if (selectedCarrier?.State?.drones != null)
        {
            List<DroneCarrierDroneEntry> entries = selectedCarrier.State.drones;
            for (int i = 0; i < entries.Count; i++)
            {
                DroneCarrierDroneEntry entry = entries[i];
                if (entry?.droneDef == null)
                {
                    continue;
                }

                Thing drone = DroneCarrierUtility.FindSpawnedDroneById(platformPawn, entry.droneThingId);
                Comp_DemoDroneRuntime comp = drone?.TryGetComp<Comp_DemoDroneRuntime>();
                initialDroneDrafts.Add(DroneEditorDraftEntry.FromCarrierEntry(entry, drone, comp));
            }
        }
        else if (platformPawn != null)
        {
            List<Thing> drones = DemoDronePawnCommandUtility.FindOwnedSpawnedDemoDrones(platformPawn);
            for (int i = 0; i < drones.Count; i++)
            {
                Thing drone = drones[i];
                Comp_DemoDroneRuntime comp = drone?.TryGetComp<Comp_DemoDroneRuntime>();
                if (comp != null)
                {
                    initialDroneDrafts.Add(DroneEditorDraftEntry.FromExisting(drone, comp));
                }
            }
        }
        else if (requestedSelection?.parent != null && !requestedSelection.parent.Destroyed)
        {
            initialDroneDrafts.Add(DroneEditorDraftEntry.FromExisting(requestedSelection.parent, requestedSelection));
        }
    }

    private void ResetDraftsToInitial(Comp_DemoDroneRuntime requestedSelection)
    {
        droneDrafts.Clear();
        for (int i = 0; i < initialDroneDrafts.Count; i++)
        {
            droneDrafts.Add(initialDroneDrafts[i].CloneForEditing());
        }

        selectedDroneDraft = null;
        if (requestedSelection != null)
        {
            for (int i = 0; i < droneDrafts.Count; i++)
            {
                if (droneDrafts[i].RuntimeComp == requestedSelection)
                {
                    SetSelectedDrone(droneDrafts[i]);
                    return;
                }
            }
        }

        SetSelectedDrone(FirstVisibleDraft());
    }

    private DroneEditorDraftEntry FirstVisibleDraft()
    {
        for (int i = 0; i < droneDrafts.Count; i++)
        {
            if (!droneDrafts[i].Deleted)
            {
                return droneDrafts[i];
            }
        }

        return null;
    }

    private void SetSelectedDrone(DroneEditorDraftEntry draft)
    {
        selectedDroneDraft = draft;
        selectedExecuteModuleId = null;
        if (draft != null)
        {
            for (int i = 0; i < draft.Snapshot.InstalledExecuteModuleIds.Count; i++)
            {
                string executeModuleId = draft.Snapshot.InstalledExecuteModuleIds[i];
                if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(executeModuleId))
                {
                    selectedExecuteModuleId = executeModuleId;
                    break;
                }
            }
        }

        executeModuleDeleteMode = false;
        executeModuleScroll = Vector2.zero;
        decisionUnitScroll = Vector2.zero;
        decisionUnitInfoScroll = Vector2.zero;
        selectedDecisionUnitIndex = -1;
    }

    private void DrawPlatformDronePanel(Rect rect)
    {
        DrawPanelFrame(rect);
        Rect labelRect = new(rect.x + 8f, rect.y + 8f, rect.width - 116f, 24f);
        GUI.color = ColorHeaderAccent;
        Widgets.Label(labelRect, ResolvePlatformDronePanelTitle());
        GUI.color = Color.white;

        bool oldEnabled = GUI.enabled;
        GUI.enabled = oldEnabled && selectedDroneDraft != null;
        Rect copyRect = new(rect.xMax - 106f, rect.y + 6f, 22f, 22f);
        if (DrawStyledButton(copyRect, "C"))
        {
            CopyDroneSettings();
        }

        GUI.enabled = oldEnabled && selectedDroneDraft != null && droneSettingsClipboard != null;
        Rect pasteRect = new(rect.xMax - 80f, rect.y + 6f, 22f, 22f);
        if (DrawStyledButton(pasteRect, "P"))
        {
            PasteDroneSettings();
        }

        Rect addRect = new(rect.xMax - 54f, rect.y + 6f, 22f, 22f);
        GUI.enabled = oldEnabled && platformPawn?.Map != null && platformPawn.Spawned && HasCarrierDroneCapacity();
        if (DrawStyledButton(addRect, "+"))
        {
            OpenAddPlatformDroneMenu();
        }

        GUI.enabled = oldEnabled && CountVisibleDroneDrafts() > 0;
        Rect removeRect = new(rect.xMax - 28f, rect.y + 6f, 22f, 22f);
        if (DrawStyledButton(removeRect, platformDroneDeleteMode ? "x" : "-", platformDroneDeleteMode))
        {
            platformDroneDeleteMode = !platformDroneDeleteMode;
        }
        GUI.enabled = oldEnabled;

        const float splitGap = 8f;
        Rect contentRect = new(rect.x + 6f, rect.y + 36f, rect.width - 12f, rect.height - 42f);
        float splitHeight = Mathf.Max(48f, (contentRect.height - splitGap) * 0.5f);
        Rect listOuter = new(contentRect.x, contentRect.y, contentRect.width, splitHeight);
        Rect infoRect = new(contentRect.x, listOuter.yMax + splitGap, contentRect.width, contentRect.yMax - listOuter.yMax - splitGap);
        int visibleDroneCount = CountVisibleDroneDrafts();
        Rect listInner = new(0f, 0f, listOuter.width - ScrollContentRightInset, Mathf.Max(32f, visibleDroneCount * 36f));
        Widgets.BeginScrollView(listOuter, ref platformDroneScroll, listInner);

        float y = 0f;
        for (int i = 0; i < droneDrafts.Count; i++)
        {
            DroneEditorDraftEntry draft = droneDrafts[i];
            if (draft.Deleted)
            {
                continue;
            }

            Rect rowRect = new(0f, y, listInner.width, 32f);
            bool selected = draft == selectedDroneDraft;
            DrawStyledRowBackground(rowRect, selected);

            if (platformDroneDeleteMode)
            {
                Rect deleteRect = new(rowRect.x, rowRect.y + 5f, 24f, 22f);
                if (DrawStyledButton(deleteRect, "X"))
                {
                    DeleteDraftDrone(draft);
                    Widgets.EndScrollView();
                    return;
                }
            }

            Rect buttonRect = platformDroneDeleteMode
                ? new(rowRect.x + 28f, rowRect.y, rowRect.width - 28f, rowRect.height)
                : rowRect;
            if (Widgets.ButtonInvisible(buttonRect))
            {
                SetSelectedDrone(draft);
            }

            DrawColoredLabel(
                new Rect(buttonRect.x + 4f, buttonRect.y + 4f, buttonRect.width - 8f, 24f),
                draft.DisplayLabel,
                ResolveDroneChangeKind(draft)
            );
            y += 36f;
        }

        if (visibleDroneCount == 0)
        {
            Widgets.Label(new Rect(0f, 0f, listInner.width, 24f), "MEXY_DroneEditor_NoDroneOnPlatform".Translate());
        }

        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(listOuter, platformDroneScroll.y, listInner.height);
        DrawDroneInfoPlaceholderBlock(infoRect);
    }

    private int CountVisibleDroneDrafts()
    {
        int count = 0;
        for (int i = 0; i < droneDrafts.Count; i++)
        {
            if (!droneDrafts[i].Deleted)
            {
                count++;
            }
        }

        return count;
    }

    private void DeleteDraftDrone(DroneEditorDraftEntry draft)
    {
        if (draft == null)
        {
            return;
        }

        if (draft.IsNew)
        {
            droneDrafts.Remove(draft);
        }
        else
        {
            draft.Deleted = true;
        }

        if (selectedDroneDraft == draft)
        {
            SetSelectedDrone(FirstVisibleDraft());
        }
    }

    private void DrawDroneInfoPlaceholderBlock(Rect rect)
    {
        DrawPanelFrame(rect);
        Rect labelRect = new(rect.x + 8f, rect.y + 8f, rect.width - 68f, 24f);
        GUI.color = ColorHeaderAccent;
        Widgets.Label(labelRect, "MEXY_DroneEditor_DroneInfo".Translate());
        GUI.color = Color.white;
        bool oldEnabled = GUI.enabled;
        GUI.enabled = oldEnabled && selectedDroneDraft != null;
        if (DrawStyledButton(new Rect(rect.xMax - 54f, rect.y + 6f, 22f, 22f), "C"))
        {
            CopyDroneInfoSettings();
        }

        GUI.enabled = oldEnabled && selectedDroneDraft != null && droneInfoClipboard != null;
        if (DrawStyledButton(new Rect(rect.xMax - 28f, rect.y + 6f, 22f, 22f), "P"))
        {
            PasteDroneInfoSettings();
        }

        GUI.enabled = oldEnabled;

        Rect contentRect = new(rect.x + 8f, rect.y + 36f, rect.width - 16f, rect.height - 44f);
        Listing_Standard listing = new();
        listing.Begin(contentRect);

        if (selectedDroneDraft == null)
        {
            listing.Label("MEXY_DroneEditor_NoDroneSelected".Translate());
            listing.End();
            return;
        }

        listing.Label("MEXY_DroneEditor_Selected".Translate(selectedDroneDraft.DisplayLabel));
        listing.Label("MEXY_DroneEditor_PowerEfficiency".Translate(
            selectedDroneDraft.CombatEfficiency.ToString("0.###"),
            selectedDroneDraft.UpgradePowerCostMultiplier.ToString("0.###"),
            selectedDroneDraft.EnergyConsumptionMultiplier.ToString("0.###")
        ));
        listing.Gap(8f);
        bool autoReleaseOnDrafted = selectedDroneDraft.Snapshot.AutoReleaseOnDrafted;
        bool draftedAutoReturnEnabled = selectedDroneDraft.Snapshot.DraftedAutoReturnEnabled;
        int draftedDelaySeconds = selectedDroneDraft.Snapshot.DraftedIdleAutoReturnDelaySeconds;
        bool undraftedAutoReturnEnabled = selectedDroneDraft.Snapshot.UndraftedAutoReturnEnabled;
        int undraftedDelaySeconds = selectedDroneDraft.Snapshot.UndraftedIdleAutoReturnDelaySeconds;

        Color prevInfoColor = GUI.color;
        GUI.color = ResolveChangeColor(
            selectedDroneDraft.InitialSnapshot.AutoReleaseOnDrafted != selectedDroneDraft.Snapshot.AutoReleaseOnDrafted
                ? StagedChangeKind.Modify
                : StagedChangeKind.None,
            prevInfoColor
        );
        listing.CheckboxLabeled("MEXY_DroneEditor_AutoReleaseWhenDrafted".Translate(), ref autoReleaseOnDrafted);
        GUI.color = prevInfoColor;

        prevInfoColor = GUI.color;
        GUI.color = ResolveChangeColor(
            selectedDroneDraft.InitialSnapshot.DraftedAutoReturnEnabled != selectedDroneDraft.Snapshot.DraftedAutoReturnEnabled
                ? StagedChangeKind.Modify
                : StagedChangeKind.None,
            prevInfoColor
        );
        listing.CheckboxLabeled("MEXY_DroneEditor_AutoReturnWhileDrafted".Translate(), ref draftedAutoReturnEnabled);
        GUI.color = prevInfoColor;
        DrawDelayRow(
            listing,
            "MEXY_DroneEditor_DraftedIdleReturnDelay".Translate(),
            ref draftedDelaySeconds,
            selectedDroneDraft.InitialSnapshot.DraftedIdleAutoReturnDelaySeconds != selectedDroneDraft.Snapshot.DraftedIdleAutoReturnDelaySeconds
                ? StagedChangeKind.Modify
                : StagedChangeKind.None
        );

        prevInfoColor = GUI.color;
        GUI.color = ResolveChangeColor(
            selectedDroneDraft.InitialSnapshot.UndraftedAutoReturnEnabled != selectedDroneDraft.Snapshot.UndraftedAutoReturnEnabled
                ? StagedChangeKind.Modify
                : StagedChangeKind.None,
            prevInfoColor
        );
        listing.CheckboxLabeled("MEXY_DroneEditor_AutoReturnWhileUndrafted".Translate(), ref undraftedAutoReturnEnabled);
        GUI.color = prevInfoColor;
        DrawDelayRow(
            listing,
            "MEXY_DroneEditor_UndraftedIdleReturnDelay".Translate(),
            ref undraftedDelaySeconds,
            selectedDroneDraft.InitialSnapshot.UndraftedIdleAutoReturnDelaySeconds != selectedDroneDraft.Snapshot.UndraftedIdleAutoReturnDelaySeconds
                ? StagedChangeKind.Modify
                : StagedChangeKind.None
        );
        selectedDroneDraft.Snapshot.SetAutoReturnSettings(
            autoReleaseOnDrafted,
            draftedAutoReturnEnabled,
            draftedDelaySeconds,
            undraftedAutoReturnEnabled,
            undraftedDelaySeconds
        );

        listing.End();
    }

    private void DrawDelayRow(Listing_Standard listing, string label, ref int delaySeconds, StagedChangeKind changeKind = StagedChangeKind.None)
    {
        Rect labelRect = listing.GetRect(24f);
        DrawColoredLabel(labelRect, label, changeKind);
        Rect controlRect = listing.GetRect(28f);
        DrawColoredLabel(new Rect(controlRect.x, controlRect.y + 4f, controlRect.width - 62f, 24f), "MEXY_DroneEditor_CurrentSeconds".Translate(delaySeconds), changeKind);
        if (DrawStyledButton(new Rect(controlRect.xMax - 58f, controlRect.y + 3f, 26f, 22f), "-"))
        {
            delaySeconds = Mathf.Max(5, delaySeconds - 5);
        }

        if (DrawStyledButton(new Rect(controlRect.xMax - 28f, controlRect.y + 3f, 26f, 22f), "+"))
        {
            delaySeconds = Mathf.Min(600, delaySeconds + 5);
        }
    }

    private void CopyDroneSettings()
    {
        if (selectedDroneDraft == null)
        {
            return;
        }

        droneSettingsClipboard = selectedDroneDraft.Snapshot.Clone();
        ShowEditorMessage("MEXY_DroneEditor_CopiedDroneSettings".Translate(), MessageTypeDefOf.TaskCompletion);
    }

    private void PasteDroneSettings()
    {
        if (selectedDroneDraft == null || droneSettingsClipboard == null)
        {
            return;
        }

        DroneEditorConfigSnapshot source = droneSettingsClipboard.Clone();
        int moduleCount = CountEditableExecuteModules(source);
        if (moduleCount > selectedDroneDraft.ExecuteModuleOptimizationSlots)
        {
            ShowEditorMessage(
                "MEXY_DroneEditor_ExemodCapacityInsufficient".Translate(moduleCount, selectedDroneDraft.ExecuteModuleOptimizationSlots),
                MessageTypeDefOf.RejectInput
            );
            return;
        }

        int copiedDecisionCount = CountEditableDecisionUnits(source);
        if (copiedDecisionCount > selectedDroneDraft.DecisionOptimizationSlots)
        {
            ShowEditorMessage(
                "MEXY_DroneEditor_DecisionUnitCapacityInsufficient".Translate(copiedDecisionCount, selectedDroneDraft.DecisionOptimizationSlots),
                MessageTypeDefOf.RejectInput
            );
            return;
        }

        List<DecisionUnitConfig> decisions = new(source.DecisionUnitConfigs.Count);
        AddClonedIntrinsicDecisionUnits(decisions, source.DecisionUnitConfigs);
        decisions.AddRange(BuildValidDecisionUnitClones(source.DecisionUnitConfigs, source, out List<string> skipped));
        selectedDroneDraft.Snapshot = new DroneEditorConfigSnapshot(
            source.InstalledExecuteModuleIds,
            source.InstalledExecuteModuleConfigs,
            decisions,
            source.NextDecisionUnitOrdinal,
            source.AutoReleaseOnDrafted,
            source.DraftedAutoReturnEnabled,
            source.DraftedIdleAutoReturnDelaySeconds,
            source.UndraftedAutoReturnEnabled,
            source.UndraftedIdleAutoReturnDelaySeconds
        );
        RefreshSelectedExecuteModuleAfterModuleChange();
        ShowDecisionUnitDetailMessage("MEXY_DroneEditor_SkippedDecisionUnitWhilePastingDroneSettings".Translate(), skipped);
        ShowEditorMessage("MEXY_DroneEditor_PastedDroneSettings".Translate(), MessageTypeDefOf.TaskCompletion);
    }

    private void CopyExecuteModules()
    {
        if (selectedDroneDraft == null)
        {
            return;
        }

        executeModuleClipboard = ExecuteModuleClipboard.FromSnapshot(selectedDroneDraft.Snapshot);
        ShowEditorMessage("MEXY_DroneEditor_CopiedExemodSettings".Translate(), MessageTypeDefOf.TaskCompletion);
    }

    private void PasteExecuteModules()
    {
        if (selectedDroneDraft == null || executeModuleClipboard == null)
        {
            return;
        }

        if (executeModuleClipboard.InstalledExecuteModuleIds.Count > selectedDroneDraft.ExecuteModuleOptimizationSlots)
        {
            ShowEditorMessage(
                "MEXY_DroneEditor_ExemodCapacityInsufficient".Translate(executeModuleClipboard.InstalledExecuteModuleIds.Count, selectedDroneDraft.ExecuteModuleOptimizationSlots),
                MessageTypeDefOf.RejectInput
            );
            return;
        }

        DroneEditorConfigSnapshot snapshot = selectedDroneDraft.Snapshot;
        for (int i = snapshot.InstalledExecuteModuleIds.Count - 1; i >= 0; i--)
        {
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(snapshot.InstalledExecuteModuleIds[i]))
            {
                snapshot.InstalledExecuteModuleIds.RemoveAt(i);
            }
        }

        for (int i = snapshot.InstalledExecuteModuleConfigs.Count - 1; i >= 0; i--)
        {
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(snapshot.InstalledExecuteModuleConfigs[i]?.id))
            {
                snapshot.InstalledExecuteModuleConfigs.RemoveAt(i);
            }
        }

        List<string> copiedIds = executeModuleClipboard.CloneModuleIds();
        for (int i = 0; i < copiedIds.Count; i++)
        {
            if (!snapshot.HasInstalledExecuteModule(copiedIds[i]))
            {
                snapshot.InstalledExecuteModuleIds.Add(copiedIds[i]);
            }
        }

        List<ExecuteModuleConfig> copiedConfigs = executeModuleClipboard.CloneModuleConfigs();
        for (int i = 0; i < copiedConfigs.Count; i++)
        {
            if (copiedConfigs[i] != null)
            {
                snapshot.InstalledExecuteModuleConfigs.Add(copiedConfigs[i]);
            }
        }

        for (int i = 0; i < copiedIds.Count; i++)
        {
            snapshot.ResolveExecuteModuleConfig(copiedIds[i]);
        }

        RemoveDecisionUnitsWithMissingExecuteModules(snapshot, out List<string> removed);
        snapshot.SortDecisionUnitConfigs();
        RefreshSelectedExecuteModuleAfterModuleChange();
        ShowDecisionUnitDetailMessage("MEXY_DroneEditor_RemovedDecisionUnitAfterExemodPaste".Translate(), removed);
        ShowEditorMessage("MEXY_DroneEditor_PastedExemodSettings".Translate(), MessageTypeDefOf.TaskCompletion);
    }

    private void CopyDecisionUnits()
    {
        if (selectedDroneDraft == null)
        {
            return;
        }

        decisionUnitClipboard = DecisionUnitClipboard.FromSnapshot(selectedDroneDraft.Snapshot);
        ShowEditorMessage("MEXY_DroneEditor_CopiedDecisionUnitSettings".Translate(), MessageTypeDefOf.TaskCompletion);
    }

    private void PasteDecisionUnits()
    {
        if (selectedDroneDraft == null || decisionUnitClipboard == null)
        {
            return;
        }

        List<DecisionUnitConfig> validDecisions = BuildValidDecisionUnitClones(
            decisionUnitClipboard.DecisionUnitConfigs,
            selectedDroneDraft.Snapshot,
            out List<string> skipped
        );
        if (validDecisions.Count > selectedDroneDraft.DecisionOptimizationSlots)
        {
            ShowEditorMessage(
                "MEXY_DroneEditor_DecisionUnitCapacityInsufficient".Translate(validDecisions.Count, selectedDroneDraft.DecisionOptimizationSlots),
                MessageTypeDefOf.RejectInput
            );
            return;
        }

        List<DecisionUnitConfig> decisions = new(selectedDroneDraft.Snapshot.DecisionUnitConfigs.Count + validDecisions.Count);
        AddClonedIntrinsicDecisionUnits(decisions, selectedDroneDraft.Snapshot.DecisionUnitConfigs);
        decisions.AddRange(validDecisions);
        selectedDroneDraft.Snapshot = new DroneEditorConfigSnapshot(
            selectedDroneDraft.Snapshot.InstalledExecuteModuleIds,
            selectedDroneDraft.Snapshot.InstalledExecuteModuleConfigs,
            decisions,
            selectedDroneDraft.Snapshot.NextDecisionUnitOrdinal,
            selectedDroneDraft.Snapshot.AutoReleaseOnDrafted,
            selectedDroneDraft.Snapshot.DraftedAutoReturnEnabled,
            selectedDroneDraft.Snapshot.DraftedIdleAutoReturnDelaySeconds,
            selectedDroneDraft.Snapshot.UndraftedAutoReturnEnabled,
            selectedDroneDraft.Snapshot.UndraftedIdleAutoReturnDelaySeconds
        );
        selectedDroneDraft.Snapshot.SortDecisionUnitConfigs();
        ShowDecisionUnitDetailMessage("MEXY_DroneEditor_SkippedDecisionUnitWhilePasting".Translate(), skipped);
        ShowEditorMessage("MEXY_DroneEditor_PastedDecisionUnitSettings".Translate(), MessageTypeDefOf.TaskCompletion);
    }

    private void CopyDroneInfoSettings()
    {
        if (selectedDroneDraft == null)
        {
            return;
        }

        droneInfoClipboard = DroneInfoClipboard.FromSnapshot(selectedDroneDraft.Snapshot);
        ShowEditorMessage("MEXY_DroneEditor_CopiedDroneInfoSettings".Translate(), MessageTypeDefOf.TaskCompletion);
    }

    private void PasteDroneInfoSettings()
    {
        if (selectedDroneDraft == null || droneInfoClipboard == null)
        {
            return;
        }

        droneInfoClipboard.ApplyTo(selectedDroneDraft.Snapshot);
        ShowEditorMessage("MEXY_DroneEditor_PastedDroneInfoSettings".Translate(), MessageTypeDefOf.TaskCompletion);
    }

    private void DrawExecuteModulePanel(Rect rect)
    {
        DrawPanelFrame(rect);
        Rect labelRect = new(rect.x + 8f, rect.y + 8f, rect.width - 116f, 24f);
        GUI.color = ColorHeaderAccent;
        Widgets.Label(
            labelRect,
            selectedDroneDraft == null
                ? "MEXY_DroneEditor_Exemod".Translate()
                : "MEXY_DroneEditor_ExemodSlots".Translate(selectedDroneDraft.Snapshot.UsedExecuteModuleOptimizationSlots, selectedDroneDraft.ExecuteModuleOptimizationSlots)
        );
        GUI.color = Color.white;

        bool oldEnabled = GUI.enabled;
        GUI.enabled = oldEnabled && selectedDroneDraft != null;
        Rect copyRect = new(rect.xMax - 106f, rect.y + 6f, 22f, 22f);
        if (DrawStyledButton(copyRect, "C"))
        {
            CopyExecuteModules();
        }

        GUI.enabled = oldEnabled && selectedDroneDraft != null && executeModuleClipboard != null;
        Rect pasteRect = new(rect.xMax - 80f, rect.y + 6f, 22f, 22f);
        if (DrawStyledButton(pasteRect, "P"))
        {
            PasteExecuteModules();
        }

        Rect addRect = new(rect.xMax - 54f, rect.y + 6f, 22f, 22f);
        GUI.enabled = oldEnabled && selectedDroneDraft != null;
        if (DrawStyledButton(addRect, "+"))
        {
            OpenAddExecuteModuleMenu();
        }

        Rect removeRect = new(rect.xMax - 28f, rect.y + 6f, 22f, 22f);
        if (DrawStyledButton(removeRect, executeModuleDeleteMode ? "x" : "-", executeModuleDeleteMode))
        {
            executeModuleDeleteMode = !executeModuleDeleteMode;
        }
        GUI.enabled = oldEnabled;

        const float splitGap = 8f;
        Rect contentRect = new(rect.x + 6f, rect.y + 36f, rect.width - 12f, rect.height - 42f);
        float splitHeight = Mathf.Max(48f, (contentRect.height - splitGap) * 0.5f);
        Rect listOuter = new(contentRect.x, contentRect.y, contentRect.width, splitHeight);
        Rect infoRect = new(contentRect.x, listOuter.yMax + splitGap, contentRect.width, contentRect.yMax - listOuter.yMax - splitGap);
        if (selectedDroneDraft == null)
        {
            DrawInfoPlaceholderBlock(listOuter, "MEXY_DroneEditor_Exemod".Translate(), "MEXY_DroneEditor_NoDroneSelected".Translate());
            DrawInfoPlaceholderBlock(infoRect, "MEXY_DroneEditor_ExemodInfo".Translate(), "MEXY_DroneEditor_NoExecuteModuleSelectedDetails".Translate());
            return;
        }

        int visibleExecuteModuleCount = 0;
        for (int i = 0; i < selectedDroneDraft.Snapshot.InstalledExecuteModuleIds.Count; i++)
        {
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(selectedDroneDraft.Snapshot.InstalledExecuteModuleIds[i]))
            {
                visibleExecuteModuleCount++;
            }
        }

        Rect listInner = new(0f, 0f, listOuter.width - ScrollContentRightInset, Mathf.Max(32f, visibleExecuteModuleCount * 32f));
        Widgets.BeginScrollView(listOuter, ref executeModuleScroll, listInner);

        float y = 0f;
        for (int i = 0; i < selectedDroneDraft.Snapshot.InstalledExecuteModuleIds.Count; i++)
        {
            string executeModuleId = selectedDroneDraft.Snapshot.InstalledExecuteModuleIds[i];
            if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(executeModuleId))
            {
                continue;
            }

            Rect rowRect = new(0f, y, listInner.width, 28f);
            bool selected = string.Equals(selectedExecuteModuleId, executeModuleId, StringComparison.OrdinalIgnoreCase);
            DrawStyledRowBackground(rowRect, selected);

            if (executeModuleDeleteMode)
            {
                Rect deleteRect = new(rowRect.x, rowRect.y + 3f, 24f, 22f);
                if (DrawStyledButton(deleteRect, "X"))
                {
                    selectedDroneDraft.Snapshot.TryRemoveInstalledExecuteModule(executeModuleId);
                    if (string.Equals(selectedExecuteModuleId, executeModuleId, StringComparison.OrdinalIgnoreCase))
                    {
                        selectedExecuteModuleId = null;
                        for (int j = 0; j < selectedDroneDraft.Snapshot.InstalledExecuteModuleIds.Count; j++)
                        {
                            string nextExecuteModuleId = selectedDroneDraft.Snapshot.InstalledExecuteModuleIds[j];
                            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(nextExecuteModuleId))
                            {
                                selectedExecuteModuleId = nextExecuteModuleId;
                                break;
                            }
                        }

                    }

                    Widgets.EndScrollView();
                    return;
                }
            }

            Rect buttonRect = executeModuleDeleteMode
                ? new(rowRect.x + 28f, rowRect.y, rowRect.width - 28f, rowRect.height)
                : rowRect;
            if (Widgets.ButtonInvisible(buttonRect))
            {
                selectedExecuteModuleId = executeModuleId;
            }

            DrawColoredLabel(
                new Rect(buttonRect.x + 4f, buttonRect.y + 4f, buttonRect.width - 8f, 24f),
                ResolveExecuteModuleLabel(executeModuleId),
                ResolveExecuteModuleChangeKind(selectedDroneDraft, executeModuleId)
            );
            y += 32f;
        }

        if (visibleExecuteModuleCount == 0)
        {
            Widgets.Label(new Rect(0f, 0f, listInner.width, 24f), "MEXY_DroneEditor_NoExecuteModuleInstalled".Translate());
        }

        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(listOuter, executeModuleScroll.y, listInner.height);
        DrawInfoPlaceholderBlock(
            infoRect,
            "MEXY_DroneEditor_ExemodInfo".Translate(),
            selectedExecuteModuleId.NullOrEmpty()
                ? "MEXY_DroneEditor_NoExecuteModuleSelectedDetails".Translate()
                : "MEXY_DroneEditor_SelectedDetails".Translate(
                    ResolveExecuteModuleLabel(selectedExecuteModuleId),
                    NormalizeExecuteModuleId(selectedExecuteModuleId),
                    ResolveExecuteModuleDescription(selectedExecuteModuleId)
                )
        );
    }

    private void DrawArrowButton(Rect rect)
    {
        DroneTacticEditorDef editorDef = null;
        if (!string.IsNullOrWhiteSpace(selectedExecuteModuleId)
            && DroneExecuteModuleDefLookup.TryResolveBoundTacticId(selectedExecuteModuleId, out string tacticId))
        {
            editorDef = DroneTacticEditorDefDatabase.TryGetForTactic(tacticId);
        }

        bool enabled =
            selectedDroneDraft != null
            && selectedDroneDraft.Snapshot.UsedDecisionOptimizationSlots < selectedDroneDraft.DecisionOptimizationSlots
            && !string.IsNullOrWhiteSpace(selectedExecuteModuleId)
            && editorDef != null;
        bool oldEnabled = GUI.enabled;
        GUI.enabled = enabled;
        if (DrawStyledButton(rect, ">"))
        {
            if (editorDef != null && selectedDroneDraft != null)
            {
                Find.WindowStack.Add(new Dialog_DroneDecisionUnitEditor(selectedDroneDraft, selectedExecuteModuleId, editorDef));
            }
        }

        GUI.enabled = oldEnabled;
    }

    private void DrawDecisionUnitPanel(Rect rect)
    {
        DrawPanelFrame(rect);
        Rect labelRect = new(rect.x + 8f, rect.y + 8f, rect.width - 68f, 24f);
        GUI.color = ColorHeaderAccent;
        Widgets.Label(
            labelRect,
            selectedDroneDraft == null
                ? "MEXY_DroneEditor_DecisionUnit".Translate()
                : "MEXY_DroneEditor_DecisionUnitSlots".Translate(selectedDroneDraft.Snapshot.UsedDecisionOptimizationSlots, selectedDroneDraft.DecisionOptimizationSlots)
        );
        GUI.color = Color.white;
        bool oldEnabled = GUI.enabled;
        GUI.enabled = oldEnabled && selectedDroneDraft != null;
        if (DrawStyledButton(new Rect(rect.xMax - 54f, rect.y + 6f, 22f, 22f), "C"))
        {
            CopyDecisionUnits();
        }

        GUI.enabled = oldEnabled && selectedDroneDraft != null && decisionUnitClipboard != null;
        if (DrawStyledButton(new Rect(rect.xMax - 28f, rect.y + 6f, 22f, 22f), "P"))
        {
            PasteDecisionUnits();
        }

        GUI.enabled = oldEnabled;
        if (selectedDroneDraft == null)
        {
            Rect placeholderRect = new(rect.x + 6f, rect.y + 36f, rect.width - 12f, rect.height - 42f);
            DrawInfoPlaceholderBlock(placeholderRect, "MEXY_DroneEditor_DecisionUnit".Translate(), "MEXY_DroneEditor_NoDroneSelected".Translate());
            return;
        }

        Rect contentRect = new(rect.x + 6f, rect.y + 36f, rect.width - 12f, rect.height - 42f);
        float infoGap = 8f;
        float listHeight = Mathf.Max(96f, (contentRect.height - infoGap) * 0.5f);
        Rect listOuter = new(contentRect.x, contentRect.y, contentRect.width, listHeight);
        Rect infoOuter = new(contentRect.x, listOuter.yMax + infoGap, contentRect.width, contentRect.yMax - listOuter.yMax - infoGap);
        int visibleDecisionUnitCount = 0;
        int firstVisibleDecisionUnitIndex = -1;
        for (int i = 0; i < selectedDroneDraft.Snapshot.DecisionUnitConfigs.Count; i++)
        {
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(selectedDroneDraft.Snapshot.DecisionUnitConfigs[i]))
            {
                if (firstVisibleDecisionUnitIndex < 0)
                {
                    firstVisibleDecisionUnitIndex = i;
                }

                visibleDecisionUnitCount++;
            }
        }

        if (selectedDecisionUnitIndex < 0
            || selectedDecisionUnitIndex >= selectedDroneDraft.Snapshot.DecisionUnitConfigs.Count
            || DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(selectedDroneDraft.Snapshot.DecisionUnitConfigs[selectedDecisionUnitIndex]))
        {
            selectedDecisionUnitIndex = firstVisibleDecisionUnitIndex;
            decisionUnitInfoScroll = Vector2.zero;
        }

        Rect listInner = new(0f, 0f, listOuter.width - ScrollContentRightInset, Mathf.Max(32f, visibleDecisionUnitCount * 74f));
        Widgets.BeginScrollView(listOuter, ref decisionUnitScroll, listInner);

        int removeIndex = -1;
        int moveIndex = -1;
        int moveDirection = 0;
        float y = 0f;
        for (int i = 0; i < selectedDroneDraft.Snapshot.DecisionUnitConfigs.Count; i++)
        {
            DecisionUnitConfig config = selectedDroneDraft.Snapshot.DecisionUnitConfigs[i];
            if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(config))
            {
                continue;
            }

            Rect rowRect = new(0f, y, listInner.width, 70f);
            DrawStyledRowBackground(rowRect, i == selectedDecisionUnitIndex);

            Rect unitLabelRect = new(rowRect.x + 6f, rowRect.y + 4f, rowRect.width - 118f, 22f);
            StagedChangeKind decisionChangeKind = ResolveDecisionUnitChangeKind(selectedDroneDraft, config);
            DrawColoredLabel(unitLabelRect, FormatDecisionUnitLabel(config), decisionChangeKind);
            Rect infoRect = new(rowRect.x + 6f, rowRect.y + 26f, rowRect.width - 118f, 22f);
            DrawColoredLabel(
                infoRect,
                "MEXY_DroneEditor_DecisionUnitStats".Translate(DefaultDecisionUnitConfigs.ResolveTier(config)),
                decisionChangeKind
            );
            Rect loadRect = new(rowRect.x + 6f, rowRect.y + 46f, rowRect.width - 118f, 20f);
            DrawColoredLabel(loadRect, "MEXY_DroneEditor_ComputeUse".Translate(ResolveDecisionUnitComputeConsumption(config).ToString("0.##")), decisionChangeKind);

            Rect selectRect = new(rowRect.x, rowRect.y, rowRect.width - 112f, rowRect.height);
            if (Widgets.ButtonInvisible(selectRect) && selectedDecisionUnitIndex != i)
            {
                selectedDecisionUnitIndex = i;
                decisionUnitInfoScroll = Vector2.zero;
            }

            Rect editRect = new(rowRect.xMax - 106f, rowRect.y + 8f, 22f, 22f);
            if (DrawStyledButton(editRect, "E"))
            {
                if (selectedDecisionUnitIndex != i)
                {
                    selectedDecisionUnitIndex = i;
                    decisionUnitInfoScroll = Vector2.zero;
                }

                DroneTacticEditorDef editorDef = DroneTacticEditorDefDatabase.TryGetForTactic(config.tacticDef);
                if (editorDef != null)
                {
                    Find.WindowStack.Add(new Dialog_DroneDecisionUnitEditor(selectedDroneDraft, config.primaryExecuteModuleId, editorDef, i, config));
                }
                else
                {
                    Messages.Message("MEXY_DroneEditor_MessagePrefix".Translate("MEXY_DroneEditor_MissingTactic".Translate()), MessageTypeDefOf.RejectInput, false);
                }
            }

            Rect upRect = new(rowRect.xMax - 80f, rowRect.y + 8f, 22f, 22f);
            if (DrawStyledButton(upRect, "^"))
            {
                moveIndex = i;
                moveDirection = -1;
            }

            Rect downRect = new(rowRect.xMax - 54f, rowRect.y + 8f, 22f, 22f);
            if (DrawStyledButton(downRect, "v"))
            {
                moveIndex = i;
                moveDirection = 1;
            }

            Rect deleteRect = new(rowRect.xMax - 28f, rowRect.y + 8f, 22f, 22f);
            if (DrawStyledButton(deleteRect, "X"))
            {
                removeIndex = i;
            }

            y += 74f;
        }

        if (visibleDecisionUnitCount == 0)
        {
            Widgets.Label(new Rect(0f, 0f, listInner.width, 24f), "MEXY_DroneEditor_NoDecisionUnitConfigured".Translate());
        }

        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(listOuter, decisionUnitScroll.y, listInner.height);

        DecisionUnitConfig selectedConfig = selectedDecisionUnitIndex >= 0
            && selectedDecisionUnitIndex < selectedDroneDraft.Snapshot.DecisionUnitConfigs.Count
            ? selectedDroneDraft.Snapshot.DecisionUnitConfigs[selectedDecisionUnitIndex]
            : null;
        DrawDecisionUnitInfoPanel(infoOuter, selectedConfig);

        if (removeIndex >= 0)
        {
            selectedDroneDraft.Snapshot.TryRemoveDecisionUnitAt(removeIndex);
            if (removeIndex == selectedDecisionUnitIndex)
            {
                selectedDecisionUnitIndex = -1;
                decisionUnitInfoScroll = Vector2.zero;
            }
            else if (removeIndex < selectedDecisionUnitIndex)
            {
                selectedDecisionUnitIndex--;
            }
        }
        else if (moveIndex >= 0)
        {
            if (selectedDroneDraft.Snapshot.TryMoveDecisionUnitAt(moveIndex, moveDirection))
            {
                if (moveIndex == selectedDecisionUnitIndex)
                {
                    selectedDecisionUnitIndex = Mathf.Clamp(selectedDecisionUnitIndex + moveDirection, 0, selectedDroneDraft.Snapshot.DecisionUnitConfigs.Count - 1);
                }
                else if (moveDirection < 0 && selectedDecisionUnitIndex == moveIndex - 1)
                {
                    selectedDecisionUnitIndex++;
                }
                else if (moveDirection > 0 && selectedDecisionUnitIndex == moveIndex + 1)
                {
                    selectedDecisionUnitIndex--;
                }
            }
        }
    }

    private void DrawDecisionUnitInfoPanel(Rect rect, DecisionUnitConfig config)
    {
        if (config == null)
        {
            DrawInfoPlaceholderBlock(
                rect,
                "MEXY_DroneEditor_DecisionUnit".Translate().ToString() + " " + "MEXY_DroneEditor_Parameters".Translate().ToString(),
                "MEXY_DroneEditor_NoDecisionUnitConfigured".Translate()
            );
            return;
        }

        DrawPanelFrame(rect);
        Rect inner = rect.ContractedBy(8f);
        Color prevColor = GUI.color;
        GameFont prevFont = Text.Font;
        bool prevWrap = Text.WordWrap;
        TextAnchor prevAnchor = Text.Anchor;

        GUI.color = ColorHeaderAccent;
        Text.Font = GameFont.Small;
        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 22f), "MEXY_DroneEditor_DecisionUnit".Translate().ToString() + " " + "MEXY_DroneEditor_Parameters".Translate().ToString());
        GUI.color = ColorHeaderSubtitle;
        Widgets.Label(new Rect(inner.x, inner.y + 22f, inner.width, 22f), FormatDecisionUnitLabel(config));

        DroneTacticEditorDef editorDef = DroneTacticEditorDefDatabase.TryGetForTactic(config.tacticDef);
        DroneExecuteModuleDef executeModuleDef = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(NormalizeExecuteModuleId(config.primaryExecuteModuleId));
        DecisionUnitConfig initialConfig = FindDecisionUnitByIdentity(selectedDroneDraft?.InitialSnapshot.DecisionUnitConfigs, config);
        List<DroneTacticEditorFieldDef> fields = new();
        HashSet<string> fieldKeys = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> executeModuleFieldKeys = new(StringComparer.OrdinalIgnoreCase);

        if (editorDef != null)
        {
            foreach (DroneTacticEditorFieldDef field in editorDef.EffectiveFields)
            {
                if (field == null || string.IsNullOrWhiteSpace(field.key))
                {
                    continue;
                }

                if (field.isDecisionField || !IsExecuteModuleField(field))
                {
                    AddInfoField(field);
                }
            }

            if (executeModuleDef?.editorFields != null)
            {
                for (int i = 0; i < executeModuleDef.editorFields.Count; i++)
                {
                    DroneTacticEditorFieldDef field = executeModuleDef.editorFields[i];
                    if (field == null || string.IsNullOrWhiteSpace(field.key) || !executeModuleFieldKeys.Add(field.key))
                    {
                        continue;
                    }

                    if (!field.isVisible && !IsExecuteModuleField(field))
                    {
                        for (int j = fields.Count - 1; j >= 0; j--)
                        {
                            if (string.Equals(fields[j]?.key, field.key, StringComparison.OrdinalIgnoreCase))
                            {
                                fieldKeys.Remove(fields[j].key);
                                fields.RemoveAt(j);
                            }
                        }

                        continue;
                    }

                    AddInfoField(field);
                }
            }

            foreach (DroneTacticEditorFieldDef field in editorDef.ParamFields)
            {
                if (field == null
                    || string.IsNullOrWhiteSpace(field.key)
                    || !IsExecuteModuleField(field)
                    || !executeModuleFieldKeys.Add(field.key))
                {
                    continue;
                }

                AddInfoField(field);
            }
        }

        Rect listOuter = new(inner.x, inner.y + 48f, inner.width, inner.height - 48f);
        float rowHeight = 28f;
        float contentHeight = Mathf.Max(listOuter.height, fields.Count == 0 ? 28f : fields.Count * (rowHeight + 4f));
        Rect listInner = new(0f, 0f, listOuter.width - ScrollContentRightInset, contentHeight);
        Widgets.BeginScrollView(listOuter, ref decisionUnitInfoScroll, listInner);

        if (fields.Count == 0)
        {
            GUI.color = Color.white;
            Widgets.Label(new Rect(0f, 0f, listInner.width, 24f), "MEXY_DroneEditor_NoField".Translate());
        }
        else
        {
            float y = 0f;
            for (int i = 0; i < fields.Count; i++)
            {
                DroneTacticEditorFieldDef field = fields[i];
                string currentValue = ResolveInfoFieldValue(field, config, executeModuleDef);
                string initialValue = initialConfig == null
                    ? currentValue
                    : ResolveInfoFieldValue(field, initialConfig, executeModuleDef);
                bool modified = !string.Equals(NormalizeInfoFieldValue(field, currentValue), NormalizeInfoFieldValue(field, initialValue), StringComparison.OrdinalIgnoreCase);
                Rect rowRect = new(0f, y, listInner.width, rowHeight);
                DrawStyledRowBackground(rowRect, false);

                Rect labelRect = new(rowRect.x + 6f, rowRect.y + 4f, rowRect.width * 0.48f - 8f, 20f);
                Rect valueRect = new(labelRect.xMax + 8f, rowRect.y + 4f, rowRect.xMax - labelRect.xMax - 14f, 20f);
                GUI.color = ColorHeaderSubtitle;
                Widgets.Label(labelRect, ResolveFieldLabel(field));
                GUI.color = modified ? ColorChangeModify : Color.white;
                Widgets.Label(valueRect, FormatInfoFieldValue(field, currentValue) + (modified ? " *" : string.Empty));
                y += rowHeight + 4f;
            }
        }

        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(listOuter, decisionUnitInfoScroll.y, listInner.height);

        Text.Anchor = prevAnchor;
        Text.WordWrap = prevWrap;
        Text.Font = prevFont;
        GUI.color = prevColor;

        void AddInfoField(DroneTacticEditorFieldDef field)
        {
            if (field == null || string.IsNullOrWhiteSpace(field.key) || !fieldKeys.Add(field.key))
            {
                return;
            }

            fields.Add(field);
        }

        static bool TryFindParamValue(List<DecisionParamEntry> parameters, string key, out string value)
        {
            value = null;
            if (parameters == null || string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            for (int i = 0; i < parameters.Count; i++)
            {
                DecisionParamEntry entry = parameters[i];
                if (string.Equals(entry?.key, key, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(entry.value))
                {
                    value = entry.value;
                    return true;
                }
            }

            return false;
        }

        static bool IsExecuteModuleField(DroneTacticEditorFieldDef field)
        {
            if (field == null || field.isDecisionField)
            {
                return false;
            }

            switch (field.scope)
            {
                case DroneTacticEditorFieldScope.ExecuteModule:
                    return true;
                case DroneTacticEditorFieldScope.DecisionUnit:
                case DroneTacticEditorFieldScope.Tactic:
                    return false;
                default:
                    return !string.IsNullOrWhiteSpace(field.key)
                        && field.key.StartsWith("module.", StringComparison.OrdinalIgnoreCase);
            }
        }

        static string ResolveDefaultValue(DroneTacticEditorFieldDef field)
        {
            if (field == null)
            {
                return string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(field.defaultValue))
            {
                return field.defaultValue;
            }

            return field.key switch
            {
                "tier" => DefaultDecisionUnitConfigs.DefaultEditableTier.ToString(),
                _ when field.fieldType == DroneTacticEditorFieldType.Bool => bool.FalseString,
                _ => string.Empty
            };
        }

        static string ResolveInfoFieldValue(
            DroneTacticEditorFieldDef field,
            DecisionUnitConfig sourceConfig,
            DroneExecuteModuleDef moduleDef
        )
        {
            if (field == null || string.IsNullOrWhiteSpace(field.key))
            {
                return string.Empty;
            }

            if (field.isDecisionField)
            {
                return field.key switch
                {
                    "tier" => DefaultDecisionUnitConfigs.ResolveTier(sourceConfig).ToString(),
                    _ => ResolveDefaultValue(field)
                };
            }

            if (IsExecuteModuleField(field))
            {
                if (TryFindParamValue(sourceConfig?.parameters, field.key, out string sourceModuleValue))
                {
                    return sourceModuleValue;
                }

                if (TryFindParamValue(moduleDef?.parameters, field.key, out string defaultModuleValue))
                {
                    return defaultModuleValue;
                }

                return ResolveDefaultValue(field);
            }

            if (TryFindParamValue(sourceConfig?.parameters, field.key, out string sourceValue))
            {
                return sourceValue;
            }

            return ResolveDefaultValue(field);
        }

        static string NormalizeInfoFieldValue(DroneTacticEditorFieldDef field, string value)
        {
            if (field == null)
            {
                return value ?? string.Empty;
            }

            if (field.fieldType == DroneTacticEditorFieldType.Bool)
            {
                return string.Equals(value, bool.TrueString, StringComparison.OrdinalIgnoreCase)
                    ? bool.TrueString
                    : bool.FalseString;
            }

            if (field.fieldType == DroneTacticEditorFieldType.Int
                && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int intValue))
            {
                return intValue.ToString(CultureInfo.InvariantCulture);
            }

            if (field.fieldType == DroneTacticEditorFieldType.Float
                && (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float floatValue)
                    || float.TryParse(value, out floatValue)))
            {
                return floatValue.ToString("0.###", CultureInfo.InvariantCulture);
            }

            return value ?? string.Empty;
        }

        static string FormatInfoFieldValue(DroneTacticEditorFieldDef field, string value)
        {
            if (field?.fieldType == DroneTacticEditorFieldType.Bool)
            {
                return string.Equals(value, bool.TrueString, StringComparison.OrdinalIgnoreCase)
                    ? "MEXY_DroneEditor_Info_SwitchOn".Translate().ToString()
                    : "MEXY_DroneEditor_Info_SwitchOff".Translate().ToString();
            }

            return string.IsNullOrWhiteSpace(value)
                ? "MEXY_DroneEditor_NoneValue".Translate().ToString()
                : value;
        }
    }

    private static float ResolveDecisionUnitComputeConsumption(DecisionUnitConfig config)
    {
        if (config == null
            || float.IsNaN(config.executePowerCostMultiplier)
            || float.IsInfinity(config.executePowerCostMultiplier))
        {
            return 1f;
        }

        return Mathf.Max(0f, config.executePowerCostMultiplier);
    }

    private void OpenAddPlatformDroneMenu()
    {
        if (platformPawn?.Map == null || !platformPawn.Spawned)
        {
            return;
        }

        List<ThingDef> defs = DemoDronePawnCommandUtility.EditorAddableDemoDroneThingDefs();
        List<FloatMenuOption> options = new();
        if (!HasCarrierDroneCapacity())
        {
            options.Add(new FloatMenuOption("MEXY_DroneEditor_NoDroneCapacityAvailable".Translate(), null));
            Find.WindowStack.Add(new FloatMenu(options));
            return;
        }

        for (int i = 0; i < defs.Count; i++)
        {
            ThingDef def = defs[i];
            if (def == null)
            {
                continue;
            }

            if (selectedCarrier != null && !DroneCarrierUtility.CanCarrierAcceptDrone(selectedCarrier, def))
            {
                continue;
            }

            ThingDef capturedDef = def;
            options.Add(
                new FloatMenuOption(
                    capturedDef.LabelCap,
                    () =>
                    {
                        DroneEditorDraftEntry draft = DroneEditorDraftEntry.FromNew(capturedDef);
                        droneDrafts.Add(draft);
                        SetSelectedDrone(draft);
                    }
                )
            );
        }

        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption("MEXY_DroneEditor_NoEditorAddableDronePreset".Translate(), null));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private void OpenAddExecuteModuleMenu()
    {
        if (selectedDroneDraft == null)
        {
            return;
        }

        List<FloatMenuOption> options = new();
        DroneEditorDraftEntry targetDraft = selectedDroneDraft;
        if (targetDraft.Snapshot.UsedExecuteModuleOptimizationSlots >= targetDraft.ExecuteModuleOptimizationSlots)
        {
            options.Add(new FloatMenuOption("MEXY_DroneEditor_NoExemodSlotAvailable".Translate(), null));
            Find.WindowStack.Add(new FloatMenu(options));
            return;
        }

        List<ExecuteModuleConfig> configs = DroneExecuteModuleDefLookup.BuildAllConfigs();
        for (int i = 0; i < configs.Count; i++)
        {
            string id = configs[i]?.id?.Trim();
            if (string.IsNullOrWhiteSpace(id)
                || DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(id)
                || targetDraft.Snapshot.HasInstalledExecuteModule(id))
            {
                continue;
            }

            string capturedId = id;
            options.Add(
                new FloatMenuOption(
                    ResolveExecuteModuleLabel(capturedId),
                    () =>
                    {
                        if (targetDraft.Snapshot.TryAddInstalledExecuteModule(capturedId, targetDraft.ExecuteModuleOptimizationSlots)
                            && targetDraft == selectedDroneDraft)
                        {
                            selectedExecuteModuleId = capturedId;
                        }
                        else
                        {
                            Messages.Message("MEXY_DroneEditor_MessagePrefix".Translate("MEXY_DroneEditor_NoExemodSlotAvailable".Translate()), MessageTypeDefOf.RejectInput, false);
                        }
                    }
                )
            );
        }

        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption("MEXY_DroneEditor_NoMoreExemodAvailable".Translate(), null));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private void OpenAddTacticalModuleMenu(
        TacticalModuleKind kind,
        List<string> moduleIds,
        List<TacticalModuleDef> availableDefs,
        int maxModules,
        ref string selectedModuleId
    )
    {
        List<FloatMenuOption> options = new();
        if ((moduleIds?.Count ?? 0) >= maxModules)
        {
            options.Add(new FloatMenuOption("MEXY_TacticalGear_ModuleLimitReached".Translate(ResolveTacticalModuleKindLabel(kind), moduleIds?.Count ?? 0, maxModules), null));
            Find.WindowStack.Add(new FloatMenu(options));
            return;
        }

        for (int i = 0; availableDefs != null && i < availableDefs.Count; i++)
        {
            TacticalModuleDef def = availableDefs[i];
            string id = def?.defName?.Trim();
            if (id.NullOrEmpty() || ContainsTacticalModuleId(moduleIds, id))
            {
                continue;
            }

            string capturedId = id;
            options.Add(
                new FloatMenuOption(
                    ResolveTacticalModuleLabel(capturedId),
                    () =>
                    {
                        if ((moduleIds?.Count ?? 0) >= maxModules)
                        {
                            Messages.Message("MEXY_TacticalGear_ModuleLimitReached".Translate(ResolveTacticalModuleKindLabel(kind), moduleIds?.Count ?? 0, maxModules), MessageTypeDefOf.RejectInput, false);
                            return;
                        }

                        moduleIds.Add(capturedId);
                        if (kind == TacticalModuleKind.Sustained)
                        {
                            selectedSustainedTacticalModuleId = capturedId;
                        }
                        else
                        {
                            selectedActiveTacticalModuleId = capturedId;
                        }
                    }
                )
            );
        }

        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption("MEXY_TacticalGear_NoMoreModulesAvailable".Translate(), null));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private void DrawChangesPanel(Rect rect)
    {
        DrawPanelFrame(rect);
        GUI.color = ColorHeaderAccent;
        Widgets.Label(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, 24f), "MEXY_DroneEditor_Changes".Translate());
        GUI.color = Color.white;

        Rect buttonRow = new(rect.x + 6f, rect.yMax - 34f, rect.width - 12f, 28f);
        Rect contentRect = new(rect.x + 6f, rect.y + 36f, rect.width - 12f, buttonRow.y - rect.y - 42f);
        float splitGap = 8f;
        float changesHeight = Mathf.Max(72f, (contentRect.height - splitGap) * 0.45f);
        Rect changesOuter = new(contentRect.x, contentRect.y, contentRect.width, changesHeight);
        Rect materialOuter = new(contentRect.x, changesOuter.yMax + splitGap, contentRect.width, contentRect.yMax - changesOuter.yMax - splitGap);
        DrawChangeSummaryPreview(changesOuter);
        DrawCostPreview(materialOuter);

        float gap = 6f;
        float buttonWidth = (buttonRow.width - gap * 2f) / 3f;
        Rect resetRect = new(buttonRow.x, buttonRow.y, buttonWidth, buttonRow.height);
        Rect confirmRect = new(resetRect.xMax + gap, buttonRow.y, buttonWidth, buttonRow.height);
        Rect cancelRect = new(confirmRect.xMax + gap, buttonRow.y, buttonWidth, buttonRow.height);
        if (DrawStyledButton(resetRect, "MEXY_DroneEditor_Reset".Translate()))
        {
            if (IsTacticalMode)
            {
                ResetTacticalDraftsToInitial();
            }
            else
            {
                ResetDraftsToInitial(selectedDroneComp);
            }
        }

        if (DrawStyledButton(confirmRect, "MEXY_DroneEditor_Confirm".Translate()))
        {
            ApplyDraftsAndClose();
        }

        if (DrawStyledButton(cancelRect, "MEXY_DroneEditor_Cancel".Translate()))
        {
            Close();
        }
    }

    private void DrawChangeSummaryPreview(Rect rect)
    {
        DrawPanelFrame(rect);
        List<StagedChangeEntry> changes = BuildStagedChangeSummary();
        Rect innerRect = rect.ContractedBy(8f);
        GUI.color = ColorHeaderAccent;
        Widgets.Label(new Rect(innerRect.x, innerRect.y, innerRect.width, 24f), "MEXY_DroneEditor_StagedChanges".Translate());
        GUI.color = Color.white;

        Rect listOuter = new(innerRect.x, innerRect.y + 28f, innerRect.width, innerRect.height - 28f);
        const float minRowHeight = 28f;
        float listWidth = listOuter.width - ScrollContentRightInset;
        float contentHeight = minRowHeight;
        for (int i = 0; i < changes.Count; i++)
        {
            contentHeight += Mathf.Max(minRowHeight, Text.CalcHeight(changes[i].Label, listWidth) + 4f);
        }

        Rect listInner = new(0f, 0f, listWidth, contentHeight);
        Widgets.BeginScrollView(listOuter, ref changeSummaryScroll, listInner);
        if (changes.Count == 0)
        {
            Widgets.Label(new Rect(0f, 0f, listInner.width, 24f), "MEXY_DroneEditor_NoStagedChanges".Translate());
        }
        else
        {
            float y = 0f;
            for (int i = 0; i < changes.Count; i++)
            {
                float labelHeight = Mathf.Max(minRowHeight, Text.CalcHeight(changes[i].Label, listInner.width) + 4f);
                Rect labelRect = new(0f, y, listInner.width, labelHeight);
                DrawColoredLabel(labelRect, changes[i].Label, changes[i].Kind);
                TooltipHandler.TipRegion(labelRect, changes[i].Label);
                y += labelHeight;
            }
        }

        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(listOuter, changeSummaryScroll.y, listInner.height);
    }

    private void DrawCostPreview(Rect rect)
    {
        DrawPanelFrame(rect);
        Dictionary<ThingDef, int> costs = BuildStagedCostSummary();
        Dictionary<ThingDef, int> refunds = BuildStagedRefundSummary();
        Rect innerRect = rect.ContractedBy(8f);
        GUI.color = ColorHeaderAccent;
        Widgets.Label(new Rect(innerRect.x, innerRect.y, innerRect.width, 24f), "MEXY_DroneEditor_MaterialChanges".Translate());
        GUI.color = Color.white;

        Rect listOuter = new(innerRect.x, innerRect.y + 28f, innerRect.width, innerRect.height - 28f);
        float rowHeight = 28f;
        float sectionGap = 8f;
        float requiredRows = Mathf.Max(1, costs.Count);
        float refundRows = Mathf.Max(1, refunds.Count);
        Rect listInner = new(
            0f,
            0f,
            listOuter.width - ScrollContentRightInset,
            Mathf.Max(28f, rowHeight * (2f + requiredRows + refundRows) + sectionGap)
        );
        Widgets.BeginScrollView(listOuter, ref changeCostScroll, listInner);
        float y = 0f;
        GUI.color = ColorHeaderAccent;
        Widgets.Label(new Rect(0f, y, listInner.width, 24f), "MEXY_DroneEditor_RequiredMaterials".Translate());
        GUI.color = Color.white;
        y += rowHeight;

        if (costs.Count == 0)
        {
            Widgets.Label(new Rect(0f, y, listInner.width, 24f), "MEXY_DroneEditor_NoStagedMaterialCost".Translate());
            y += rowHeight;
        }
        else
        {
            foreach (KeyValuePair<ThingDef, int> cost in costs)
            {
                string label = cost.Key == null ? "MEXY_DroneEditor_MissingDef".Translate().ToString() : cost.Key.LabelCap.ToString();
                Widgets.Label(new Rect(0f, y, listInner.width, 24f), "MEXY_DroneEditor_MaterialCount".Translate(label, cost.Value));
                y += rowHeight;
            }
        }

        y += sectionGap;
        GUI.color = ColorHeaderAccent;
        Widgets.Label(new Rect(0f, y, listInner.width, 24f), "MEXY_DroneEditor_RefundedMaterials".Translate());
        GUI.color = Color.white;
        y += rowHeight;

        if (refunds.Count == 0)
        {
            Widgets.Label(new Rect(0f, y, listInner.width, 24f), "MEXY_DroneEditor_NoStagedMaterialRefund".Translate());
        }
        else
        {
            foreach (KeyValuePair<ThingDef, int> refund in refunds)
            {
                string label = refund.Key == null ? "MEXY_DroneEditor_MissingDef".Translate().ToString() : refund.Key.LabelCap.ToString();
                Widgets.Label(new Rect(0f, y, listInner.width, 24f), "MEXY_DroneEditor_MaterialCount".Translate(label, refund.Value));
                y += rowHeight;
            }
        }

        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(listOuter, changeCostScroll.y, listInner.height);
    }

    private Dictionary<ThingDef, int> BuildStagedCostSummary()
    {
        if (IsTacticalMode)
        {
            return BuildTacticalStagedCostSummary();
        }

        Dictionary<ThingDef, int> costs = new();
        for (int i = 0; i < droneDrafts.Count; i++)
        {
            DroneEditorDraftEntry draft = droneDrafts[i];
            if (draft.Deleted)
            {
                continue;
            }

            if (draft.IsNew)
            {
                AddCostList(costs, draft.Props?.ResolveEditorBuildCostList());
            }

            for (int j = 0; j < draft.Snapshot.InstalledExecuteModuleIds.Count; j++)
            {
                string moduleId = draft.Snapshot.InstalledExecuteModuleIds[j];
                if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(moduleId)
                    || (!draft.IsNew && draft.InitialSnapshot.HasInstalledExecuteModule(moduleId)))
                {
                    continue;
                }

                DroneExecuteModuleDef moduleDef = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(moduleId);
                AddCostList(costs, moduleDef?.ResolveEditorBuildCostList());
            }

        }

        return costs;
    }

    private List<StagedChangeEntry> BuildStagedChangeSummary()
    {
        if (IsTacticalMode)
        {
            return BuildTacticalStagedChangeSummary();
        }

        List<StagedChangeEntry> changes = new();
        for (int i = 0; i < droneDrafts.Count; i++)
        {
            DroneEditorDraftEntry draft = droneDrafts[i];
            if (draft == null)
            {
                continue;
            }

            string droneLabel = draft.DisplayLabel;
            if (draft.IsNew)
            {
                changes.Add(new StagedChangeEntry("MEXY_DroneEditor_ChangeAddDrone".Translate(droneLabel), StagedChangeKind.Add));
            }
            else if (draft.Deleted)
            {
                changes.Add(new StagedChangeEntry("MEXY_DroneEditor_ChangeDestroyDrone".Translate(droneLabel), StagedChangeKind.Delete));
                continue;
            }

            if (!draft.IsNew && HasAutoReturnSettingsChanged(draft))
            {
                changes.Add(new StagedChangeEntry("MEXY_DroneEditor_ChangeUpdateAutoReturnSettings".Translate(droneLabel), StagedChangeKind.Modify));
            }

            for (int j = 0; j < draft.Snapshot.InstalledExecuteModuleIds.Count; j++)
            {
                string moduleId = draft.Snapshot.InstalledExecuteModuleIds[j];
                if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(moduleId)
                    || (!draft.IsNew && draft.InitialSnapshot.HasInstalledExecuteModule(moduleId)))
                {
                    continue;
                }

                changes.Add(new StagedChangeEntry("MEXY_DroneEditor_ChangeInstallExemod".Translate(ResolveExecuteModuleLabel(moduleId), droneLabel), StagedChangeKind.Add));
            }

            if (!draft.IsNew)
            {
                for (int j = 0; j < draft.Snapshot.InstalledExecuteModuleIds.Count; j++)
                {
                    string moduleId = draft.Snapshot.InstalledExecuteModuleIds[j];
                    if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(moduleId)
                        || !draft.InitialSnapshot.HasInstalledExecuteModule(moduleId)
                        || !IsExecuteModuleConfigModified(draft, moduleId))
                    {
                        continue;
                    }

                    changes.Add(new StagedChangeEntry("MEXY_DroneEditor_ChangeUpdateExemod".Translate(ResolveExecuteModuleLabel(moduleId), droneLabel), StagedChangeKind.Modify));
                }
            }

            if (!draft.IsNew)
            {
                for (int j = 0; j < draft.InitialSnapshot.InstalledExecuteModuleIds.Count; j++)
                {
                    string moduleId = draft.InitialSnapshot.InstalledExecuteModuleIds[j];
                    if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(moduleId)
                        || draft.Snapshot.HasInstalledExecuteModule(moduleId))
                    {
                        continue;
                    }

                    changes.Add(new StagedChangeEntry("MEXY_DroneEditor_ChangeUninstallExemod".Translate(ResolveExecuteModuleLabel(moduleId), droneLabel), StagedChangeKind.Delete));
                }
            }

            for (int j = 0; j < draft.Snapshot.DecisionUnitConfigs.Count; j++)
            {
                DecisionUnitConfig config = draft.Snapshot.DecisionUnitConfigs[j];
                if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(config) || !IsDecisionUnitNewByIdentity(draft, config))
                {
                    continue;
                }

                changes.Add(new StagedChangeEntry(
                    "MEXY_DroneEditor_ChangeAddDecision".Translate(
                        ResolveTacticLabel(config?.tacticDef),
                        ResolveExecuteModuleLabel(config?.primaryExecuteModuleId),
                        droneLabel
                    ),
                    StagedChangeKind.Add
                ));
            }

            if (!draft.IsNew)
            {
                for (int j = 0; j < draft.Snapshot.DecisionUnitConfigs.Count; j++)
                {
                    DecisionUnitConfig config = draft.Snapshot.DecisionUnitConfigs[j];
                    if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(config)
                        || IsDecisionUnitNewByIdentity(draft, config)
                        || !IsDecisionUnitConfigModified(draft, config))
                    {
                        continue;
                    }

                    changes.Add(new StagedChangeEntry(
                        "MEXY_DroneEditor_ChangeUpdateDecision".Translate(
                            ResolveTacticLabel(config?.tacticDef),
                            ResolveExecuteModuleLabel(config?.primaryExecuteModuleId),
                            droneLabel
                        ),
                        StagedChangeKind.Modify
                    ));
                }
            }

            if (!draft.IsNew)
            {
                for (int j = 0; j < draft.InitialSnapshot.DecisionUnitConfigs.Count; j++)
                {
                    DecisionUnitConfig config = draft.InitialSnapshot.DecisionUnitConfigs[j];
                    if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(config) || HasCurrentDecisionUnitByIdentity(draft, config))
                    {
                        continue;
                    }

                    changes.Add(new StagedChangeEntry(
                        "MEXY_DroneEditor_ChangeRemoveDecision".Translate(
                            ResolveTacticLabel(config?.tacticDef),
                            ResolveExecuteModuleLabel(config?.primaryExecuteModuleId),
                            droneLabel
                        ),
                        StagedChangeKind.Delete
                    ));
                }
            }
        }

        return changes;
    }

    private Dictionary<ThingDef, int> BuildStagedRefundSummary()
    {
        if (IsTacticalMode)
        {
            return BuildTacticalStagedRefundSummary();
        }

        Dictionary<ThingDef, int> refunds = new();
        for (int i = 0; i < droneDrafts.Count; i++)
        {
            DroneEditorDraftEntry draft = droneDrafts[i];
            if (draft == null || draft.IsNew)
            {
                continue;
            }

            if (draft.Deleted)
            {
                AddCostList(refunds, draft.Props?.ResolveEditorRefundList());
                for (int j = 0; j < draft.InitialSnapshot.InstalledExecuteModuleIds.Count; j++)
                {
                    string moduleId = draft.InitialSnapshot.InstalledExecuteModuleIds[j];
                    if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(moduleId))
                    {
                        continue;
                    }

                    DroneExecuteModuleDef moduleDef = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(moduleId);
                    AddCostList(refunds, moduleDef?.ResolveEditorRefundList());
                }

                continue;
            }

            for (int j = 0; j < draft.InitialSnapshot.InstalledExecuteModuleIds.Count; j++)
            {
                string moduleId = draft.InitialSnapshot.InstalledExecuteModuleIds[j];
                if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(moduleId)
                    || draft.Snapshot.HasInstalledExecuteModule(moduleId))
                {
                    continue;
                }

                DroneExecuteModuleDef moduleDef = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(moduleId);
                AddCostList(refunds, moduleDef?.ResolveEditorRefundList());
            }
        }

        return refunds;
    }

    private Dictionary<ThingDef, int> BuildTacticalStagedCostSummary()
    {
        Dictionary<ThingDef, int> costs = new();
        AddTacticalStagedCosts(costs, sustainedTacticalModuleIds, initialSustainedTacticalModuleIds);
        AddTacticalStagedCosts(costs, activeTacticalModuleIds, initialActiveTacticalModuleIds);
        return costs;
    }

    private Dictionary<ThingDef, int> BuildTacticalStagedRefundSummary()
    {
        Dictionary<ThingDef, int> refunds = new();
        AddTacticalStagedRefunds(refunds, sustainedTacticalModuleIds, initialSustainedTacticalModuleIds);
        AddTacticalStagedRefunds(refunds, activeTacticalModuleIds, initialActiveTacticalModuleIds);
        return refunds;
    }

    private static void AddTacticalStagedCosts(Dictionary<ThingDef, int> costs, List<string> currentIds, List<string> initialIds)
    {
        if (currentIds == null)
        {
            return;
        }

        for (int i = 0; i < currentIds.Count; i++)
        {
            string id = NormalizeTacticalModuleId(currentIds[i]);
            if (id.NullOrEmpty() || ContainsTacticalModuleId(initialIds, id))
            {
                continue;
            }

            AddCostList(costs, ResolveTacticalModuleDef(id)?.ResolveEditorBuildCostList());
        }
    }

    private static void AddTacticalStagedRefunds(Dictionary<ThingDef, int> refunds, List<string> currentIds, List<string> initialIds)
    {
        if (initialIds == null)
        {
            return;
        }

        for (int i = 0; i < initialIds.Count; i++)
        {
            string id = NormalizeTacticalModuleId(initialIds[i]);
            if (id.NullOrEmpty() || ContainsTacticalModuleId(currentIds, id))
            {
                continue;
            }

            AddCostList(refunds, ResolveTacticalModuleDef(id)?.ResolveEditorRefundList());
        }
    }

    private List<StagedChangeEntry> BuildTacticalStagedChangeSummary()
    {
        List<StagedChangeEntry> changes = new();
        AddTacticalModuleChanges(
            changes,
            sustainedTacticalModuleIds,
            initialSustainedTacticalModuleIds,
            "MEXY_TacticalGear_SustainedModules".Translate()
        );
        AddTacticalModuleChanges(
            changes,
            activeTacticalModuleIds,
            initialActiveTacticalModuleIds,
            "MEXY_TacticalGear_ActiveModules".Translate()
        );
        return changes;
    }

    private static void AddTacticalModuleChanges(
        List<StagedChangeEntry> changes,
        List<string> currentIds,
        List<string> initialIds,
        string kindLabel
    )
    {
        if (currentIds != null)
        {
            for (int i = 0; i < currentIds.Count; i++)
            {
                string id = NormalizeTacticalModuleId(currentIds[i]);
                if (!id.NullOrEmpty() && !ContainsTacticalModuleId(initialIds, id))
                {
                    changes.Add(new StagedChangeEntry("MEXY_TacticalGear_ChangeInstallModule".Translate(kindLabel, ResolveTacticalModuleLabel(id)), StagedChangeKind.Add));
                }
            }
        }

        if (initialIds == null)
        {
            return;
        }

        for (int i = 0; i < initialIds.Count; i++)
        {
            string id = NormalizeTacticalModuleId(initialIds[i]);
            if (!id.NullOrEmpty() && !ContainsTacticalModuleId(currentIds, id))
            {
                changes.Add(new StagedChangeEntry("MEXY_TacticalGear_ChangeUninstallModule".Translate(kindLabel, ResolveTacticalModuleLabel(id)), StagedChangeKind.Delete));
            }
        }
    }

    private static bool HasAutoReturnSettingsChanged(DroneEditorDraftEntry draft)
    {
        return draft?.InitialSnapshot != null
            && draft.Snapshot != null
            && (draft.InitialSnapshot.AutoReleaseOnDrafted != draft.Snapshot.AutoReleaseOnDrafted
                || draft.InitialSnapshot.DraftedAutoReturnEnabled != draft.Snapshot.DraftedAutoReturnEnabled
                || draft.InitialSnapshot.DraftedIdleAutoReturnDelaySeconds != draft.Snapshot.DraftedIdleAutoReturnDelaySeconds
                || draft.InitialSnapshot.UndraftedAutoReturnEnabled != draft.Snapshot.UndraftedAutoReturnEnabled
                || draft.InitialSnapshot.UndraftedIdleAutoReturnDelaySeconds != draft.Snapshot.UndraftedIdleAutoReturnDelaySeconds);
    }

    private static void AddCostList(Dictionary<ThingDef, int> costs, List<ThingDefCountClass> costList)
    {
        if (costList == null)
        {
            return;
        }

        for (int i = 0; i < costList.Count; i++)
        {
            ThingDefCountClass cost = costList[i];
            AddCost(costs, cost?.thingDef, cost?.count ?? 0);
        }
    }

    private static void AddCost(Dictionary<ThingDef, int> costs, ThingDef thingDef, int count)
    {
        if (thingDef == null || count <= 0)
        {
            return;
        }

        costs.TryGetValue(thingDef, out int existing);
        costs[thingDef] = existing + count;
    }

    private static void BuildNetMaterialChange(
        Dictionary<ThingDef, int> costs,
        Dictionary<ThingDef, int> refunds,
        Dictionary<ThingDef, int> netCosts,
        Dictionary<ThingDef, int> netRefunds
    )
    {
        if (costs != null)
        {
            foreach (KeyValuePair<ThingDef, int> cost in costs)
            {
                if (cost.Key == null || cost.Value <= 0)
                {
                    continue;
                }

                int refund = 0;
                refunds?.TryGetValue(cost.Key, out refund);
                int net = cost.Value - refund;
                if (net > 0)
                {
                    netCosts[cost.Key] = net;
                }
                else if (net < 0)
                {
                    netRefunds[cost.Key] = -net;
                }
            }
        }

        if (refunds == null)
        {
            return;
        }

        foreach (KeyValuePair<ThingDef, int> refund in refunds)
        {
            if (refund.Key == null || refund.Value <= 0 || costs?.ContainsKey(refund.Key) == true)
            {
                continue;
            }

            netRefunds[refund.Key] = refund.Value;
        }
    }

    private bool TryConsumeStagedMaterials(out Dictionary<ThingDef, int> netRefunds)
    {
        netRefunds = new Dictionary<ThingDef, int>();
        Dictionary<ThingDef, int> netCosts = new();
        BuildNetMaterialChange(BuildStagedCostSummary(), BuildStagedRefundSummary(), netCosts, netRefunds);
        if (netCosts.Count == 0)
        {
            return true;
        }

        Map map = platformPawn?.Map;
        List<string> missing = new();
        foreach (KeyValuePair<ThingDef, int> cost in netCosts)
        {
            int available = CountAvailableEditorMaterial(map, cost.Key);
            if (available < cost.Value)
            {
                missing.Add(FormatEditorMaterialAvailability(cost.Key, available, cost.Value));
            }
        }

        if (missing.Count > 0)
        {
            Messages.Message("MEXY_DroneEditor_NotEnoughMaterials".Translate(string.Join(", ", missing)), MessageTypeDefOf.RejectInput, false);
            return false;
        }

        foreach (KeyValuePair<ThingDef, int> cost in netCosts)
        {
            ConsumeEditorMaterial(map, cost.Key, cost.Value);
        }

        return true;
    }

    private int CountAvailableEditorMaterial(Map map, ThingDef thingDef)
    {
        if (map == null || thingDef == null)
        {
            return 0;
        }

        int total = 0;
        List<Thing> things = map.listerThings.ThingsOfDef(thingDef);
        for (int i = 0; i < things.Count; i++)
        {
            Thing thing = things[i];
            if (IsUsableEditorMaterial(thing))
            {
                total += thing.stackCount;
            }
        }

        return total;
    }

    private bool IsUsableEditorMaterial(Thing thing)
    {
        return platformPawn?.Map != null
            && thing?.Spawned == true
            && !thing.Destroyed
            && thing.stackCount > 0
            && !thing.IsForbidden(platformPawn)
            && platformPawn.CanReserveAndReach(thing, PathEndMode.ClosestTouch, Danger.Some);
    }

    private void ConsumeEditorMaterial(Map map, ThingDef thingDef, int count)
    {
        if (map == null || thingDef == null || count <= 0)
        {
            return;
        }

        int remaining = count;
        List<Thing> things = new(map.listerThings.ThingsOfDef(thingDef));
        for (int i = 0; i < things.Count && remaining > 0; i++)
        {
            Thing thing = things[i];
            if (!IsUsableEditorMaterial(thing))
            {
                continue;
            }

            int take = Mathf.Min(remaining, thing.stackCount);
            thing.SplitOff(take).Destroy(DestroyMode.Vanish);
            remaining -= take;
        }
    }

    private void DropEditorMaterialRefunds(Dictionary<ThingDef, int> refunds)
    {
        if (refunds == null || refunds.Count == 0)
        {
            return;
        }

        Map map = editorStation?.Map ?? platformPawn?.Map;
        IntVec3 dropCell = editorStation?.Position ?? platformPawn?.Position ?? IntVec3.Invalid;
        if (map == null || !dropCell.IsValid || !dropCell.InBounds(map))
        {
            return;
        }

        foreach (KeyValuePair<ThingDef, int> refund in refunds)
        {
            if (refund.Key == null || refund.Value <= 0)
            {
                continue;
            }

            int remaining = refund.Value;
            int stackLimit = Mathf.Max(1, refund.Key.stackLimit);
            while (remaining > 0)
            {
                int stackCount = Mathf.Min(remaining, stackLimit);
                Thing thing = ThingMaker.MakeThing(refund.Key);
                thing.stackCount = stackCount;
                GenPlace.TryPlaceThing(thing, dropCell, map, ThingPlaceMode.Near);
                remaining -= stackCount;
            }
        }
    }

    private static string FormatEditorMaterialAvailability(ThingDef thingDef, int available, int required)
    {
        string label = thingDef == null ? "MEXY_DroneEditor_MissingDef".Translate().ToString() : thingDef.LabelCap.ToString();
        return "MEXY_DroneEditor_MaterialAvailability".Translate(label, available, required).ToString();
    }

    private void ApplyDraftsAndClose()
    {
        Dictionary<ThingDef, int> netRefunds;
        if (Prefs.DevMode && DebugSettings.godMode)
        {
            netRefunds = new Dictionary<ThingDef, int>();
            Messages.Message("MEXY_DroneEditor_DebugBypassMaterials".Translate(), MessageTypeDefOf.TaskCompletion, false);
        }
        else if (!TryConsumeStagedMaterials(out netRefunds))
        {
            return;
        }

        if (IsTacticalMode)
        {
            ApplyTacticalDraftsAndClose();
            DropEditorMaterialRefunds(netRefunds);
            return;
        }

        if (selectedCarrier != null)
        {
            ApplyCarrierDraftsAndClose();
            DropEditorMaterialRefunds(netRefunds);
            return;
        }

        for (int i = 0; i < droneDrafts.Count; i++)
        {
            DroneEditorDraftEntry draft = droneDrafts[i];
            if (draft.IsNew || !draft.Deleted || draft.DroneThing == null || draft.DroneThing.Destroyed)
            {
                continue;
            }

            draft.DroneThing.Destroy(DestroyMode.Vanish);
        }

        for (int i = 0; i < droneDrafts.Count; i++)
        {
            DroneEditorDraftEntry draft = droneDrafts[i];
            if (draft.Deleted)
            {
                continue;
            }

            Comp_DemoDroneRuntime comp = draft.RuntimeComp;
            if (draft.IsNew)
            {
                Thing spawned = DemoDronePawnCommandUtility.SpawnDemoDroneNear(platformPawn, draft.DroneDef);
                comp = spawned?.TryGetComp<Comp_DemoDroneRuntime>();
            }

            if (comp?.parent != null && !comp.parent.Destroyed)
            {
                comp.ApplyEditorConfigSnapshot(draft.Snapshot);
            }
        }

        if (platformPawn != null && DemoDronePawnCommandUtility.FindOwnedSpawnedDemoDrones(platformPawn).Count == 0)
        {
            DemoDronePawnCommandUtility.RemoveDebugDroneCommandLinkIfPresent(platformPawn);
        }

        Close();
        DropEditorMaterialRefunds(netRefunds);
    }

    private void ApplyTacticalDraftsAndClose()
    {
        TacticalGearState state = selectedTacticalGear?.State;
        if (state != null)
        {
            state.sustainedModuleIds = new List<string>();
            state.activeModuleIds = new List<string>();
            CopyTacticalModuleIds(sustainedTacticalModuleIds, state.sustainedModuleIds, TacticalGearState.MaxSustainedModuleCount);
            CopyTacticalModuleIds(activeTacticalModuleIds, state.activeModuleIds, TacticalGearState.MaxActiveModuleCount);
            state.EnforceModuleLimits();
            if (selectedTacticalGear is Comp_TacticalGearApparel apparelGear)
            {
                apparelGear.NotifyModuleConfigurationChanged();
            }
        }

        Close();
    }

    private void ApplyCarrierDraftsAndClose()
    {
        DroneCarrierState state = selectedCarrier?.State;
        if (platformPawn?.Map == null || state == null)
        {
            Close();
            return;
        }

        if (CountVisibleDroneDrafts() > state.capacity)
        {
            ShowEditorMessage("MEXY_DroneEditor_NoDroneCapacityAvailable".Translate(), MessageTypeDefOf.RejectInput);
            return;
        }

        for (int i = 0; i < droneDrafts.Count; i++)
        {
            DroneEditorDraftEntry draft = droneDrafts[i];
            if (!draft.Deleted && !DroneCarrierUtility.CanCarrierAcceptDrone(selectedCarrier, draft.DroneDef))
            {
                ShowEditorMessage("MEXY_DroneEditor_DroneNotAllowedByCarrier".Translate(draft.DisplayLabel), MessageTypeDefOf.RejectInput);
                return;
            }
        }

        List<DroneCarrierDroneEntry> savedEntries = new();
        for (int i = 0; i < droneDrafts.Count; i++)
        {
            DroneEditorDraftEntry draft = droneDrafts[i];
            if (draft.Deleted)
            {
                if (draft.DroneThing != null && !draft.DroneThing.Destroyed)
                {
                    draft.DroneThing.Destroy(DestroyMode.Vanish);
                }

                continue;
            }

            Thing droneThing = draft.DroneThing;
            Comp_DemoDroneRuntime comp = draft.RuntimeComp;
            if (droneThing == null || droneThing.Destroyed || comp == null)
            {
                if (draft.DroneDef != null)
                {
                    savedEntries.Add(new DroneCarrierDroneEntry(draft.DroneDef, 0, draft.Snapshot));
                }

                continue;
            }

            if (comp?.parent == null || comp.parent.Destroyed)
            {
                continue;
            }

            comp.ApplyEditorConfigSnapshot(draft.Snapshot);
            savedEntries.Add(new DroneCarrierDroneEntry(comp.parent.def, comp.parent.thingIDNumber, draft.Snapshot));
        }

        state.drones = savedEntries;
        Close();
    }

    private string ResolveHeaderSubtitle()
    {
        string pawnText = platformPawn == null
            ? "MEXY_DroneEditor_PlatformUnknownPawn".Translate().ToString()
            : "MEXY_DroneEditor_PlatformPawn".Translate(platformPawn.LabelCap, platformPawn.thingIDNumber);
        if (selectedCarrier?.State == null)
        {
            return pawnText;
        }

        DroneCarrierUtility.ResolveDisplayEnergy(selectedCarrier, out float currentEnergy, out float maxEnergy);
        return "MEXY_DroneEditor_HeaderCarrier".Translate(pawnText, selectedCarrier.Label, currentEnergy.ToString("0"), maxEnergy.ToString("0"));
    }

    private string ResolveTacticalHeaderSubtitle()
    {
        string pawnText = platformPawn == null
            ? "MEXY_DroneEditor_PlatformUnknownPawn".Translate().ToString()
            : "MEXY_DroneEditor_PlatformPawn".Translate(platformPawn.LabelCap, platformPawn.thingIDNumber);
        return "MEXY_TacticalGear_HeaderGear".Translate(
            pawnText,
            selectedTacticalGear?.Label ?? "MEXY_TacticalGear_MissingGear".Translate().ToString(),
            (selectedTacticalGear?.CurrentEnergy ?? 0f).ToString("0"),
            (selectedTacticalGear?.MaxEnergy ?? 0f).ToString("0")
        );
    }

    private string ResolvePlatformDronePanelTitle()
    {
        if (selectedCarrier?.State == null)
        {
            return "MEXY_DroneEditor_Drone".Translate();
        }

        return "MEXY_DroneEditor_DroneSlots".Translate(CountVisibleDroneDrafts(), selectedCarrier.State.capacity);
    }

    private bool HasCarrierDroneCapacity() =>
        selectedCarrier?.State == null || CountVisibleDroneDrafts() < selectedCarrier.State.capacity;

    private static StagedChangeKind ResolveDroneChangeKind(DroneEditorDraftEntry draft)
    {
        if (draft == null)
        {
            return StagedChangeKind.None;
        }

        if (draft.Deleted)
        {
            return StagedChangeKind.Delete;
        }

        if (draft.IsNew)
        {
            return StagedChangeKind.Add;
        }

        return HasDroneStagedChange(draft) ? StagedChangeKind.Modify : StagedChangeKind.None;
    }

    private static StagedChangeKind ResolveExecuteModuleChangeKind(DroneEditorDraftEntry draft, string executeModuleId)
    {
        if (draft == null || DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(executeModuleId))
        {
            return StagedChangeKind.None;
        }

        if (IsExecuteModuleNew(draft, executeModuleId))
        {
            return StagedChangeKind.Add;
        }

        return IsExecuteModuleConfigModified(draft, executeModuleId) ? StagedChangeKind.Modify : StagedChangeKind.None;
    }

    private static StagedChangeKind ResolveDecisionUnitChangeKind(DroneEditorDraftEntry draft, DecisionUnitConfig config)
    {
        if (draft == null || config == null || DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(config))
        {
            return StagedChangeKind.None;
        }

        if (IsDecisionUnitNewByIdentity(draft, config))
        {
            return StagedChangeKind.Add;
        }

        return IsDecisionUnitConfigModified(draft, config) ? StagedChangeKind.Modify : StagedChangeKind.None;
    }

    private StagedChangeKind ResolveTacticalModuleChangeKind(TacticalModuleKind kind, string moduleId)
    {
        List<string> initialIds = kind == TacticalModuleKind.Active
            ? initialActiveTacticalModuleIds
            : initialSustainedTacticalModuleIds;
        return ContainsTacticalModuleId(initialIds, moduleId) ? StagedChangeKind.None : StagedChangeKind.Add;
    }

    private static bool HasDroneStagedChange(DroneEditorDraftEntry draft)
    {
        if (draft == null || draft.IsNew || draft.Deleted)
        {
            return draft?.IsNew == true || draft?.Deleted == true;
        }

        if (HasAutoReturnSettingsChanged(draft))
        {
            return true;
        }

        for (int i = 0; i < draft.Snapshot.InstalledExecuteModuleIds.Count; i++)
        {
            string moduleId = draft.Snapshot.InstalledExecuteModuleIds[i];
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(moduleId)
                && (IsExecuteModuleNew(draft, moduleId) || IsExecuteModuleConfigModified(draft, moduleId)))
            {
                return true;
            }
        }

        for (int i = 0; i < draft.InitialSnapshot.InstalledExecuteModuleIds.Count; i++)
        {
            string moduleId = draft.InitialSnapshot.InstalledExecuteModuleIds[i];
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(moduleId)
                && !draft.Snapshot.HasInstalledExecuteModule(moduleId))
            {
                return true;
            }
        }

        for (int i = 0; i < draft.Snapshot.DecisionUnitConfigs.Count; i++)
        {
            DecisionUnitConfig config = draft.Snapshot.DecisionUnitConfigs[i];
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(config)
                && (IsDecisionUnitNewByIdentity(draft, config) || IsDecisionUnitConfigModified(draft, config)))
            {
                return true;
            }
        }

        for (int i = 0; i < draft.InitialSnapshot.DecisionUnitConfigs.Count; i++)
        {
            DecisionUnitConfig config = draft.InitialSnapshot.DecisionUnitConfigs[i];
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(config)
                && !HasCurrentDecisionUnitByIdentity(draft, config))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsExecuteModuleNew(DroneEditorDraftEntry draft, string executeModuleId) =>
        draft != null
        && !DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(executeModuleId)
        && (draft.IsNew || !draft.InitialSnapshot.HasInstalledExecuteModule(executeModuleId));

    private static bool IsExecuteModuleConfigModified(DroneEditorDraftEntry draft, string executeModuleId)
    {
        if (draft == null || draft.IsNew || !draft.InitialSnapshot.HasInstalledExecuteModule(executeModuleId))
        {
            return false;
        }

        return !ExecuteModuleConfigsEquivalent(
            FindExecuteModuleConfig(draft.InitialSnapshot, executeModuleId),
            FindExecuteModuleConfig(draft.Snapshot, executeModuleId)
        );
    }

    private static bool IsDecisionUnitConfigModified(DroneEditorDraftEntry draft, DecisionUnitConfig config)
    {
        if (draft == null || draft.IsNew || config == null || IsDecisionUnitNewByIdentity(draft, config))
        {
            return false;
        }

        DecisionUnitConfig initial = FindDecisionUnitByIdentity(draft.InitialSnapshot.DecisionUnitConfigs, config);
        return initial != null && !DecisionUnitConfigsEquivalent(initial, config);
    }

    private static bool IsDecisionUnitNewByIdentity(DroneEditorDraftEntry draft, DecisionUnitConfig config) =>
        draft != null
        && config != null
        && (draft.IsNew || FindDecisionUnitByIdentity(draft.InitialSnapshot.DecisionUnitConfigs, config) == null);

    private static bool HasCurrentDecisionUnitByIdentity(DroneEditorDraftEntry draft, DecisionUnitConfig config) =>
        draft != null && FindDecisionUnitByIdentity(draft.Snapshot.DecisionUnitConfigs, config) != null;

    private static ExecuteModuleConfig FindExecuteModuleConfig(DroneEditorConfigSnapshot snapshot, string executeModuleId)
    {
        if (snapshot?.InstalledExecuteModuleConfigs == null)
        {
            return null;
        }

        string key = NormalizeExecuteModuleId(executeModuleId);
        for (int i = 0; i < snapshot.InstalledExecuteModuleConfigs.Count; i++)
        {
            ExecuteModuleConfig config = snapshot.InstalledExecuteModuleConfigs[i];
            if (string.Equals(NormalizeExecuteModuleId(config?.id), key, StringComparison.OrdinalIgnoreCase))
            {
                return config;
            }
        }

        return null;
    }

    private static DecisionUnitConfig FindDecisionUnitByIdentity(List<DecisionUnitConfig> configs, DecisionUnitConfig target)
    {
        if (configs == null || target == null)
        {
            return null;
        }

        for (int i = 0; i < configs.Count; i++)
        {
            DecisionUnitConfig config = configs[i];
            if (config == null)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(target.behaviorId) || !string.IsNullOrWhiteSpace(config.behaviorId))
            {
                if (string.Equals(target.behaviorId, config.behaviorId, StringComparison.OrdinalIgnoreCase))
                {
                    return config;
                }

                continue;
            }

            if (string.Equals(target.tacticDef, config.tacticDef, StringComparison.OrdinalIgnoreCase)
                && string.Equals(NormalizeExecuteModuleId(target.primaryExecuteModuleId), NormalizeExecuteModuleId(config.primaryExecuteModuleId), StringComparison.OrdinalIgnoreCase))
            {
                return config;
            }
        }

        return null;
    }

    private static bool ExecuteModuleConfigsEquivalent(ExecuteModuleConfig a, ExecuteModuleConfig b)
    {
        if (a == null || b == null)
        {
            return a == null && b == null;
        }

        return string.Equals(NormalizeExecuteModuleId(a.id), NormalizeExecuteModuleId(b.id), StringComparison.OrdinalIgnoreCase)
            && string.Equals(a.logicId, b.logicId, StringComparison.OrdinalIgnoreCase)
            && Mathf.Approximately(a.rangeCells, b.rangeCells)
            && a.cooldownTicks == b.cooldownTicks
            && Mathf.Approximately(a.energyCost, b.energyCost)
            && a.requiresLineOfSight == b.requiresLineOfSight
            && string.Equals(a.targetKind, b.targetKind, StringComparison.OrdinalIgnoreCase)
            && StringListsEquivalent(a.tags, b.tags)
            && DecisionParamListsEquivalent(a.parameters, b.parameters);
    }

    private static bool DecisionUnitConfigsEquivalent(DecisionUnitConfig a, DecisionUnitConfig b)
    {
        if (a == null || b == null)
        {
            return a == null && b == null;
        }

        return string.Equals(a.behaviorId, b.behaviorId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(a.tacticDef, b.tacticDef, StringComparison.OrdinalIgnoreCase)
            && string.Equals(NormalizeExecuteModuleId(a.primaryExecuteModuleId), NormalizeExecuteModuleId(b.primaryExecuteModuleId), StringComparison.OrdinalIgnoreCase)
            && StringListsEquivalent(a.secondaryExecuteModuleIds, b.secondaryExecuteModuleIds)
            && DefaultDecisionUnitConfigs.ResolveTier(a) == DefaultDecisionUnitConfigs.ResolveTier(b)
            && a.editorOrder == b.editorOrder
            && DecisionParamListsEquivalent(a.parameters, b.parameters);
    }

    private static bool StringListsEquivalent(List<string> a, List<string> b)
    {
        int countA = a?.Count ?? 0;
        int countB = b?.Count ?? 0;
        if (countA != countB)
        {
            return false;
        }

        for (int i = 0; i < countA; i++)
        {
            if (!string.Equals(a[i], b[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static bool DecisionParamListsEquivalent(List<DecisionParamEntry> a, List<DecisionParamEntry> b)
    {
        int countA = a?.Count ?? 0;
        int countB = b?.Count ?? 0;
        if (countA != countB)
        {
            return false;
        }

        for (int i = 0; i < countA; i++)
        {
            DecisionParamEntry entryA = a[i];
            DecisionParamEntry entryB = b[i];
            if (!string.Equals(entryA?.key, entryB?.key, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(entryA?.value, entryB?.value, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private void RefreshSelectedExecuteModuleAfterModuleChange()
    {
        if (selectedDroneDraft == null)
        {
            selectedExecuteModuleId = null;
            return;
        }

        if (!selectedExecuteModuleId.NullOrEmpty()
            && selectedDroneDraft.Snapshot.HasInstalledExecuteModule(selectedExecuteModuleId)
            && !DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(selectedExecuteModuleId))
        {
            return;
        }

        selectedExecuteModuleId = null;
        for (int i = 0; i < selectedDroneDraft.Snapshot.InstalledExecuteModuleIds.Count; i++)
        {
            string executeModuleId = selectedDroneDraft.Snapshot.InstalledExecuteModuleIds[i];
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(executeModuleId))
            {
                selectedExecuteModuleId = executeModuleId;
                break;
            }
        }
    }

    private static int CountEditableExecuteModules(DroneEditorConfigSnapshot snapshot)
    {
        int count = 0;
        if (snapshot?.InstalledExecuteModuleIds == null)
        {
            return count;
        }

        for (int i = 0; i < snapshot.InstalledExecuteModuleIds.Count; i++)
        {
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(snapshot.InstalledExecuteModuleIds[i]))
            {
                count++;
            }
        }

        return count;
    }

    private static int CountEditableDecisionUnits(DroneEditorConfigSnapshot snapshot)
    {
        int count = 0;
        if (snapshot?.DecisionUnitConfigs == null)
        {
            return count;
        }

        for (int i = 0; i < snapshot.DecisionUnitConfigs.Count; i++)
        {
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(snapshot.DecisionUnitConfigs[i]))
            {
                count++;
            }
        }

        return count;
    }

    private static void AddClonedIntrinsicDecisionUnits(List<DecisionUnitConfig> target, List<DecisionUnitConfig> source)
    {
        if (target == null || source == null)
        {
            return;
        }

        for (int i = 0; i < source.Count; i++)
        {
            DecisionUnitConfig config = source[i];
            if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(config))
            {
                target.Add(config.Clone());
            }
        }
    }

    private static List<DecisionUnitConfig> BuildValidDecisionUnitClones(
        List<DecisionUnitConfig> source,
        DroneEditorConfigSnapshot targetSnapshot,
        out List<string> skipped
    )
    {
        skipped = new List<string>();
        List<DecisionUnitConfig> valid = new(source?.Count ?? 0);
        if (source == null)
        {
            return valid;
        }

        for (int i = 0; i < source.Count; i++)
        {
            DecisionUnitConfig config = source[i];
            if (config == null || DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(config))
            {
                continue;
            }

            if (TryFindMissingExecuteModule(config, targetSnapshot, out string missingExecuteModuleId))
            {
                skipped.Add("MEXY_DroneEditor_DecisionUnitMissingExemod".Translate(FormatDecisionUnitLabel(config), ResolveExecuteModuleLabel(missingExecuteModuleId)));
                continue;
            }

            DecisionUnitConfig cloned = config.Clone();
            if (DroneEditorConfigSnapshot.WouldConflictShieldNodeRole(valid, cloned))
            {
                skipped.Add("Shield node hub/subgroup conflict: " + FormatDecisionUnitLabel(config));
                continue;
            }

            valid.Add(cloned);
        }

        return valid;
    }

    private static void RemoveDecisionUnitsWithMissingExecuteModules(
        DroneEditorConfigSnapshot snapshot,
        out List<string> removed
    )
    {
        removed = new List<string>();
        if (snapshot?.DecisionUnitConfigs == null)
        {
            return;
        }

        for (int i = snapshot.DecisionUnitConfigs.Count - 1; i >= 0; i--)
        {
            DecisionUnitConfig config = snapshot.DecisionUnitConfigs[i];
            if (config == null || DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(config))
            {
                continue;
            }

            if (TryFindMissingExecuteModule(config, snapshot, out string missingExecuteModuleId))
            {
                removed.Add("MEXY_DroneEditor_DecisionUnitMissingExemod".Translate(FormatDecisionUnitLabel(config), ResolveExecuteModuleLabel(missingExecuteModuleId)));
                snapshot.DecisionUnitConfigs.RemoveAt(i);
            }
        }
    }

    private static bool TryFindMissingExecuteModule(
        DecisionUnitConfig config,
        DroneEditorConfigSnapshot snapshot,
        out string missingExecuteModuleId
    )
    {
        missingExecuteModuleId = null;
        if (config == null || snapshot == null)
        {
            return false;
        }

        string primaryId = NormalizeExecuteModuleId(config.primaryExecuteModuleId);
        if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(primaryId)
            && !snapshot.HasInstalledExecuteModule(primaryId))
        {
            missingExecuteModuleId = primaryId;
            return true;
        }

        if (config.secondaryExecuteModuleIds == null)
        {
            return false;
        }

        for (int i = 0; i < config.secondaryExecuteModuleIds.Count; i++)
        {
            string secondaryId = NormalizeExecuteModuleId(config.secondaryExecuteModuleIds[i]);
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(secondaryId)
                && !snapshot.HasInstalledExecuteModule(secondaryId))
            {
                missingExecuteModuleId = secondaryId;
                return true;
            }
        }

        return false;
    }

    private static string NormalizeExecuteModuleId(string executeModuleId) =>
        string.IsNullOrWhiteSpace(executeModuleId) ? "None" : executeModuleId.Trim();

    private static string ResolveExecuteModuleLabel(string executeModuleId)
    {
        string id = NormalizeExecuteModuleId(executeModuleId);
        DroneExecuteModuleDef def = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(id);
        return def == null || def.label.NullOrEmpty() ? id : LocalizeEditorText(def.label, id);
    }

    private static string ResolveExecuteModuleDescription(string executeModuleId)
    {
        string id = NormalizeExecuteModuleId(executeModuleId);
        DroneExecuteModuleDef def = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(id);
        return def == null || def.description.NullOrEmpty()
            ? "MEXY_DroneEditor_NoDescription".Translate().ToString()
            : LocalizeEditorText(def.description);
    }

    private static string NormalizeTacticalModuleId(string moduleId) =>
        moduleId.NullOrEmpty() ? string.Empty : moduleId.Trim();

    private static TacticalModuleDef ResolveTacticalModuleDef(string moduleId)
    {
        string id = NormalizeTacticalModuleId(moduleId);
        return id.NullOrEmpty() ? null : DefDatabase<TacticalModuleDef>.GetNamedSilentFail(id);
    }

    private static string ResolveTacticalModuleLabel(string moduleId)
    {
        string id = NormalizeTacticalModuleId(moduleId);
        TacticalModuleDef def = ResolveTacticalModuleDef(id);
        return def == null || def.label.NullOrEmpty()
            ? (id.NullOrEmpty() ? "MEXY_TacticalGear_MissingModule".Translate().ToString() : id)
            : LocalizeEditorText(def.label, id);
    }

    private static string ResolveTacticalModuleDescription(string moduleId)
    {
        TacticalModuleDef def = ResolveTacticalModuleDef(moduleId);
        return def == null || def.description.NullOrEmpty()
            ? "MEXY_DroneEditor_NoDescription".Translate().ToString()
            : LocalizeEditorText(def.description);
    }

    private static string ResolveTacticalModuleEnergy(TacticalModuleDef def)
    {
        float energyCost = def?.energyCost ?? 0f;
        if (float.IsNaN(energyCost) || float.IsInfinity(energyCost) || energyCost < 0f)
        {
            energyCost = 0f;
        }

        return energyCost.ToString("0.##");
    }

    private string ResolveTacticalMaxSustainedDuration()
    {
        float totalEnergyPerCycle = 0f;
        int intervalTicks = 60;
        for (int i = 0; i < sustainedTacticalModuleIds.Count; i++)
        {
            TacticalModuleDef def = ResolveTacticalModuleDef(sustainedTacticalModuleIds[i]);
            if (def == null)
            {
                continue;
            }

            totalEnergyPerCycle += Mathf.Max(0f, def.energyCost);
            intervalTicks = Mathf.Max(1, def.refreshIntervalTicks);
        }

        if (totalEnergyPerCycle <= 0f)
        {
            return "MEXY_TacticalGear_MaxSustainedDurationNone".Translate().ToString();
        }

        int ticks = Mathf.FloorToInt(Mathf.Max(0f, selectedTacticalGear?.MaxEnergy ?? 0f) / totalEnergyPerCycle * intervalTicks);
        return Mathf.Max(0, ticks).ToStringTicksToPeriod();
    }

    private static string BuildTacticalDashboardRowText(TacticalModuleDef def, TacticalModuleKind kind)
    {
        if (kind == TacticalModuleKind.Active)
        {
            return "MEXY_TacticalGear_ActiveDashboardDetails".Translate(
                FormatTacticalModuleMaxCharges(def),
                FormatTacticalModuleReloadCost(def),
                FormatTacticalModuleMaterials(def)
            ).ToString();
        }

        return "MEXY_TacticalGear_DashboardSustainedRow".Translate(
            ResolveTacticalModuleEnergy(def),
            Mathf.Max(1, def?.refreshIntervalTicks ?? 60).ToStringTicksToPeriod(),
            FormatTacticalModuleMaterials(def)
        ).ToString();
    }

    private static string BuildTacticalModuleCardNarrative(string moduleId, TacticalModuleDef def, TacticalModuleKind kind)
    {
        if (def == null)
        {
            return "MEXY_TacticalGear_MissingModule".Translate().ToString();
        }

        if (kind == TacticalModuleKind.Sustained)
        {
            return ResolveTacticalSustainedEffectNarrative(def);
        }

        string description = ResolveTacticalModuleDescription(moduleId);
        return description.NullOrEmpty()
            ? "MEXY_TacticalGear_ActiveEffectFallback".Translate().ToString()
            : description;
    }

    private static string FormatTacticalModuleMaxCharges(TacticalModuleDef def)
    {
        return Mathf.Max(0, def?.maxCharges ?? 0).ToString();
    }

    private string BuildTacticalModuleDetailText(TacticalModuleDef def, TacticalModuleKind kind)
    {
        string detail = def?.editorDetail.NullOrEmpty() == false
            ? def.editorDetail.Translate().ToString()
            : null;
        if (kind == TacticalModuleKind.Sustained)
        {
            return detail.NullOrEmpty() ? ResolveTacticalSustainedEffectNarrative(def) : detail;
        }

        string summary = "MEXY_TacticalGear_ModuleActiveNumericDetails".Translate(
            def?.range.ToString("0.#") ?? "0",
            def?.effectRadius.ToString("0.#") ?? "0",
            Mathf.Max(1, def?.warmupTicks ?? 120).ToStringTicksToPeriod()
        ).ToString();

        return detail.NullOrEmpty() ? summary : detail + "\n\n" + summary;
    }

    private static string ResolveTacticalSustainedEffectNarrative(TacticalModuleDef def)
    {
        if (def?.runtimeEffect == TacticalModuleRuntimeEffect.Detector)
        {
            return "MEXY_TacticalGear_SustainedNarrativeDetector".Translate().ToString();
        }

        if (def?.runtimeEffect == TacticalModuleRuntimeEffect.RefractiveField)
        {
            return "MEXY_TacticalGear_SustainedNarrativeRefractive".Translate().ToString();
        }

        if (def?.hediffDef != null)
        {
            return "MEXY_TacticalGear_SustainedNarrativeHediff".Translate(def.hediffDef.LabelCap).ToString();
        }

        return "MEXY_TacticalGear_SustainedNarrativeGeneric".Translate().ToString();
    }

    private static string FormatTacticalModuleReloadCost(TacticalModuleDef def)
    {
        List<ThingDefCountClass> costList = def?.reloadCostList;
        if (costList == null || costList.Count == 0)
        {
            return "MEXY_TacticalGear_NoMaterialCost".Translate().ToString();
        }

        List<string> parts = new();
        for (int i = 0; i < costList.Count; i++)
        {
            ThingDefCountClass cost = costList[i];
            if (cost?.thingDef == null || cost.count <= 0)
            {
                continue;
            }

            parts.Add("MEXY_DroneEditor_MaterialCount".Translate(cost.thingDef.LabelCap, cost.count));
        }

        return parts.Count == 0 ? "MEXY_TacticalGear_NoMaterialCost".Translate().ToString() : string.Join(", ", parts);
    }

    private static string FormatTacticalModuleMaterials(TacticalModuleDef def)
    {
        List<ThingDefCountClass> costList = def?.ResolveEditorBuildCostList();
        if (costList == null || costList.Count == 0)
        {
            return "MEXY_TacticalGear_NoMaterialCost".Translate().ToString();
        }

        List<string> parts = new();
        for (int i = 0; i < costList.Count; i++)
        {
            ThingDefCountClass cost = costList[i];
            if (cost?.thingDef == null || cost.count <= 0)
            {
                continue;
            }

            parts.Add("MEXY_DroneEditor_MaterialCount".Translate(cost.thingDef.LabelCap, cost.count));
        }

        return parts.Count == 0 ? "MEXY_TacticalGear_NoMaterialCost".Translate().ToString() : string.Join(", ", parts);
    }

    private static string ResolveTacticalModuleKindLabel(TacticalModuleKind kind) =>
        (kind == TacticalModuleKind.Active
            ? "MEXY_TacticalGear_ActiveModules"
            : "MEXY_TacticalGear_SustainedModules").Translate().ToString();

    private static string ResolveTacticLabel(string tacticId)
    {
        if (string.IsNullOrWhiteSpace(tacticId))
        {
            return "MEXY_DroneEditor_MissingTactic".Translate().ToString();
        }

        DroneTacticEditorDef def = DroneTacticEditorDefDatabase.TryGetForTactic(tacticId);
        return def == null || def.label.NullOrEmpty() ? tacticId.Trim() : def.LabelCap.ToString();
    }

    private static string ResolveTacticDescription(string tacticId)
    {
        if (string.IsNullOrWhiteSpace(tacticId))
        {
            return "MEXY_DroneEditor_NoDescription".Translate().ToString();
        }

        DroneTacticEditorDef def = DroneTacticEditorDefDatabase.TryGetForTactic(tacticId);
        return def == null || def.description.NullOrEmpty()
            ? "MEXY_DroneEditor_NoDescription".Translate().ToString()
            : def.description;
    }

    private static string ResolveFieldLabel(DroneTacticEditorFieldDef field) =>
        LocalizeEditorText(field?.label, field?.key ?? string.Empty);

    private static string ResolveFieldDescription(DroneTacticEditorFieldDef field) =>
        LocalizeEditorText(field?.description);

    private static string LocalizeEditorText(string value, string fallback = null)
    {
        if (value.NullOrEmpty())
        {
            return fallback ?? string.Empty;
        }

        return value.StartsWith("MEXY_", StringComparison.Ordinal)
            ? value.Translate().ToString()
            : value;
    }

    private static bool ContainsExecuteModuleId(List<string> moduleIds, string executeModuleId)
    {
        string key = NormalizeExecuteModuleId(executeModuleId);
        if (moduleIds == null)
        {
            return false;
        }

        for (int i = 0; i < moduleIds.Count; i++)
        {
            if (string.Equals(NormalizeExecuteModuleId(moduleIds[i]), key, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsTacticalModuleId(List<string> moduleIds, string moduleId)
    {
        string key = NormalizeTacticalModuleId(moduleId);
        if (key.NullOrEmpty() || moduleIds == null)
        {
            return false;
        }

        for (int i = 0; i < moduleIds.Count; i++)
        {
            if (string.Equals(NormalizeTacticalModuleId(moduleIds[i]), key, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string FormatDecisionUnitLabel(DecisionUnitConfig config) =>
        $"{ResolveTacticLabel(config?.tacticDef)} + {ResolveExecuteModuleLabel(config?.primaryExecuteModuleId)}";

    private static void ShowDecisionUnitDetailMessage(string prefix, List<string> details)
    {
        if (details == null || details.Count == 0)
        {
            return;
        }

        ShowEditorMessage("MEXY_DroneEditor_DetailMessage".Translate(prefix, string.Join("; ", details)), MessageTypeDefOf.RejectInput);
    }

    private static void ShowEditorMessage(string message, MessageTypeDef messageType)
    {
        Messages.Message("MEXY_DroneEditor_MessagePrefix".Translate(message), messageType, false);
    }

    private static void DrawCodexBackground()
    {
        if (codexBackgroundTex == null)
        {
            codexBackgroundTex = ContentFinder<Texture2D>.Get(CodexBackgroundTexPath, reportFailure: false);
        }

        if (codexBackgroundTex != null)
        {
            GUI.DrawTexture(new Rect(0f, 0f, UI.screenWidth, UI.screenHeight), codexBackgroundTex, ScaleMode.StretchToFill);
        }
    }

    private static void DrawCountrySymbol(Rect rect)
    {
        if (countrySymbolTex == null)
        {
            countrySymbolTex = ContentFinder<Texture2D>.Get(CountrySymbolTexPath, reportFailure: false);
        }

        if (countrySymbolTex == null || countrySymbolTex.width <= 0 || countrySymbolTex.height <= 0)
        {
            return;
        }

        float fitScale = Mathf.Min(rect.width / countrySymbolTex.width, rect.height / countrySymbolTex.height);
        float drawW = countrySymbolTex.width * fitScale * CountrySymbolScale;
        float drawH = countrySymbolTex.height * fitScale * CountrySymbolScale;
        Rect centeredRect = new(rect.center.x - drawW * 0.5f, rect.center.y - drawH * 0.5f, drawW, drawH);
        Color prev = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, CountrySymbolAlpha);
        GUI.DrawTexture(centeredRect, countrySymbolTex, ScaleMode.StretchToFill);
        GUI.color = prev;
    }

    private static void DrawCodexHeader(Rect inRect, Rect layoutRect, string title, string subtitle)
    {
        float blockX = layoutRect.x + BoxPadding + 4f;
        float blockY = inRect.y + 26f;
        Widgets.DrawRectFast(new Rect(blockX, blockY, 3f, 44f), ColorHeaderAccent);

        Color prev = GUI.color;
        GameFont prevFont = Text.Font;
        TextAnchor prevAnchor = Text.Anchor;
        Text.Anchor = TextAnchor.UpperLeft;
        GUI.color = ColorHeaderAccent;
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(blockX + 12f, blockY - 3f, 420f, 30f), title);
        GUI.color = ColorHeaderSubtitle;
        Text.Font = GameFont.Small;
        Widgets.Label(new Rect(blockX + 12f, blockY + 24f, 520f, 22f), subtitle);
        Text.Anchor = prevAnchor;
        Text.Font = prevFont;
        GUI.color = prev;
    }

    private static void DrawPanelFrame(Rect rect)
    {
        DrawAreaFrameWithCornerTrim(
            rect,
            ColorPanelFill,
            ColorPanelBorder,
            AreaBorderThickness,
            ColorCornerTrimFixed,
            AreaCornerLength,
            AreaCornerThickness
        );
    }

    private static void DrawAreaFrameWithCornerTrim(
        Rect rect,
        Color fillColor,
        Color borderColor,
        float borderThickness,
        Color cornerColor,
        float cornerLength,
        float cornerThickness
    )
    {
        if (rect.width <= 1f || rect.height <= 1f)
        {
            return;
        }

        Color effectiveBorderColor = Mouse.IsOver(rect) ? ColorBorderHover : borderColor;
        if (fillColor.a > 0f)
        {
            Widgets.DrawRectFast(rect, fillColor);
        }

        DrawRectStroke(rect, effectiveBorderColor, Mathf.Max(2f, borderThickness));
        if (rect.width <= 2f || rect.height <= 2f)
        {
            return;
        }

        float len = Mathf.Min(cornerLength, rect.width * 0.5f, rect.height * 0.5f);
        float thick = Mathf.Max(1f, cornerThickness);
        float stemLen = Mathf.Max(0f, len - thick);
        float xMin = rect.x;
        float yMin = rect.y;
        float xMax = rect.xMax;
        float yMax = rect.yMax;

        Widgets.DrawRectFast(new Rect(xMin, yMin, len, thick), cornerColor);
        if (stemLen > 0f)
        {
            Widgets.DrawRectFast(new Rect(xMin, yMin + thick, thick, stemLen), cornerColor);
        }

        Widgets.DrawRectFast(new Rect(xMax - len, yMin, len, thick), cornerColor);
        if (stemLen > 0f)
        {
            Widgets.DrawRectFast(new Rect(xMax - thick, yMin + thick, thick, stemLen), cornerColor);
        }

        Widgets.DrawRectFast(new Rect(xMin, yMax - thick, len, thick), cornerColor);
        if (stemLen > 0f)
        {
            Widgets.DrawRectFast(new Rect(xMin, yMax - len, thick, stemLen), cornerColor);
        }

        Widgets.DrawRectFast(new Rect(xMax - len, yMax - thick, len, thick), cornerColor);
        if (stemLen > 0f)
        {
            Widgets.DrawRectFast(new Rect(xMax - thick, yMax - len, thick, stemLen), cornerColor);
        }
    }

    private static bool DrawStyledButton(Rect rect, string label, bool selected = false)
    {
        bool enabled = GUI.enabled;
        Color fill = selected ? ColorSelectedAreaFill : ColorToolbarFill;
        if (!enabled)
        {
            fill = new Color(fill.r, fill.g, fill.b, fill.a * 0.45f);
        }

        DrawAreaFrameWithCornerTrim(rect, fill, ColorPanelBorder, AreaBorderThickness, ColorCornerTrimFixed, 10f, 2f);
        Color prev = GUI.color;
        TextAnchor prevAnchor = Text.Anchor;
        GUI.color = enabled ? Color.white : ColorHeaderSubtitle;
        Text.Anchor = TextAnchor.MiddleCenter;
        Widgets.Label(rect, label);
        Text.Anchor = prevAnchor;
        GUI.color = prev;
        return Widgets.ButtonInvisible(rect);
    }

    private static string DrawStyledTextField(Rect rect, string value, string controlName = null)
    {
        if (!controlName.NullOrEmpty())
        {
            GUI.SetNextControlName(controlName);
        }

        bool focused = !controlName.NullOrEmpty()
            && string.Equals(GUI.GetNameOfFocusedControl(), controlName, StringComparison.Ordinal);
        bool hovered = Mouse.IsOver(rect);
        Color lineColor = focused
            ? ColorHeaderAccent
            : hovered
                ? new Color(ColorHeaderAccent.r, ColorHeaderAccent.g, ColorHeaderAccent.b, 0.75f)
                : ColorCornerTrimFixed;
        Color fillColor = hovered || focused
            ? new Color(ColorPanelFill.r, ColorPanelFill.g, ColorPanelFill.b, 0.75f)
            : ColorPanelFill;

        Widgets.DrawRectFast(rect, fillColor);

        Rect frameRect = rect.ContractedBy(1f);
        float thick = 2f;
        float cornerLen = Mathf.Min(9f, frameRect.width * 0.18f, frameRect.height * 0.34f);
        float midHorizontalLen = Mathf.Min(22f, Mathf.Max(6f, frameRect.width * 0.24f));
        float midVerticalLen = Mathf.Min(10f, Mathf.Max(4f, frameRect.height * 0.32f));
        float xMin = frameRect.x;
        float xMax = frameRect.xMax;
        float yMin = frameRect.y;
        float yMax = frameRect.yMax;

        Widgets.DrawRectFast(new Rect(xMin, yMin, cornerLen, thick), lineColor);
        Widgets.DrawRectFast(new Rect(xMin, yMin, thick, cornerLen), lineColor);
        Widgets.DrawRectFast(new Rect(xMax - cornerLen, yMin, cornerLen, thick), lineColor);
        Widgets.DrawRectFast(new Rect(xMax - thick, yMin, thick, cornerLen), lineColor);
        Widgets.DrawRectFast(new Rect(xMin, yMax - thick, cornerLen, thick), lineColor);
        Widgets.DrawRectFast(new Rect(xMin, yMax - cornerLen, thick, cornerLen), lineColor);
        Widgets.DrawRectFast(new Rect(xMax - cornerLen, yMax - thick, cornerLen, thick), lineColor);
        Widgets.DrawRectFast(new Rect(xMax - thick, yMax - cornerLen, thick, cornerLen), lineColor);

        Widgets.DrawRectFast(new Rect(frameRect.center.x - midHorizontalLen * 0.5f, yMin, midHorizontalLen, thick), lineColor);
        Widgets.DrawRectFast(new Rect(frameRect.center.x - midHorizontalLen * 0.5f, yMax - thick, midHorizontalLen, thick), lineColor);
        Widgets.DrawRectFast(new Rect(xMin, frameRect.center.y - midVerticalLen * 0.5f, thick, midVerticalLen), lineColor);
        Widgets.DrawRectFast(new Rect(xMax - thick, frameRect.center.y - midVerticalLen * 0.5f, thick, midVerticalLen), lineColor);

        styledTextFieldStyle ??= new GUIStyle(Text.CurTextFieldStyle)
        {
            padding = new RectOffset(6, 6, 4, 3),
            border = new RectOffset(0, 0, 0, 0)
        };
        styledTextFieldStyle.normal.background = null;
        styledTextFieldStyle.hover.background = null;
        styledTextFieldStyle.focused.background = null;
        styledTextFieldStyle.active.background = null;
        styledTextFieldStyle.normal.textColor = Color.white;
        styledTextFieldStyle.hover.textColor = Color.white;
        styledTextFieldStyle.focused.textColor = Color.white;
        styledTextFieldStyle.active.textColor = Color.white;

        return GUI.TextField(rect, value ?? string.Empty, styledTextFieldStyle);
    }

    private static void DrawColoredLabel(Rect rect, string label, StagedChangeKind changeKind)
    {
        Color prev = GUI.color;
        GUI.color = ResolveChangeColor(changeKind, prev);
        Widgets.Label(rect, label);
        GUI.color = prev;
    }

    private static Color ResolveChangeColor(StagedChangeKind changeKind, Color fallback) =>
        changeKind switch
        {
            StagedChangeKind.Add => ColorChangeAdd,
            StagedChangeKind.Modify => ColorChangeModify,
            StagedChangeKind.Delete => ColorChangeDelete,
            _ => fallback
        };

    private static void DrawStyledRowBackground(Rect rect, bool selected)
    {
        Color fill = selected ? ColorSelectedAreaFill : (Mouse.IsOver(rect) ? ColorHoverAreaFill : ColorPanelFill);
        DrawAreaFrameWithCornerTrim(rect, fill, ColorPanelBorder, AreaBorderThickness, ColorCornerTrimFixed, 8f, 2f);
    }

    private static void DrawInfoPlaceholderBlock(Rect rect, string title, string body)
    {
        DrawPanelFrame(rect);
        Rect inner = rect.ContractedBy(8f);
        Color prevColor = GUI.color;
        GameFont prevFont = Text.Font;
        bool prevWrap = Text.WordWrap;

        GUI.color = ColorHeaderAccent;
        Text.Font = GameFont.Small;
        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), title);

        GUI.color = Color.white;
        Text.WordWrap = true;
        Widgets.Label(new Rect(inner.x, inner.y + 28f, inner.width, inner.height - 28f), body);

        Text.WordWrap = prevWrap;
        Text.Font = prevFont;
        GUI.color = prevColor;
    }

    private static void DrawStyledVerticalScrollbar(Rect scrollRect, float scrollY, float contentHeight)
    {
        if (scrollRect.height <= 2f)
        {
            return;
        }

        const float nativeCoverWidth = 18f;
        Rect nativeCoverRect = new(scrollRect.xMax - nativeCoverWidth, scrollRect.y, nativeCoverWidth, scrollRect.height);
        Widgets.DrawRectFast(nativeCoverRect, ColorScrollNativeMask);

        const float barWidth = 10f;
        Rect barRect = new(scrollRect.xMax - barWidth - 4f, scrollRect.y + 1f, barWidth, scrollRect.height - 2f);
        Widgets.DrawRectFast(barRect, ColorScrollTrackFill);
        DrawRectStroke(barRect, ColorPanelBorder, 2f);

        if (contentHeight <= scrollRect.height + 0.01f)
        {
            return;
        }

        float maxScroll = Mathf.Max(0f, contentHeight - scrollRect.height);
        float normalized = maxScroll > 0f ? Mathf.Clamp01(scrollY / maxScroll) : 0f;
        float thumbH = Mathf.Clamp(scrollRect.height / contentHeight * barRect.height, 18f, barRect.height);
        float thumbY = Mathf.Lerp(barRect.y, barRect.yMax - thumbH, normalized);
        Rect thumbRect = new(barRect.x + 1f, thumbY, barRect.width - 2f, thumbH);
        Widgets.DrawRectFast(thumbRect, ColorScrollThumbFill);
        DrawRectStroke(thumbRect, ColorHeaderAccent, 2f);
    }

    private static void DrawRectStroke(Rect rect, Color color, float thickness)
    {
        float t = Mathf.Max(1f, thickness);
        Widgets.DrawRectFast(new Rect(rect.x, rect.y, rect.width, t), color);
        Widgets.DrawRectFast(new Rect(rect.x, rect.yMax - t, rect.width, t), color);
        Widgets.DrawRectFast(new Rect(rect.x, rect.y, t, rect.height), color);
        Widgets.DrawRectFast(new Rect(rect.xMax - t, rect.y, t, rect.height), color);
    }

    private enum StagedChangeKind
    {
        None,
        Add,
        Modify,
        Delete
    }

    private readonly struct StagedChangeEntry
    {
        public readonly string Label;
        public readonly StagedChangeKind Kind;

        public StagedChangeEntry(string label, StagedChangeKind kind)
        {
            Label = label;
            Kind = kind;
        }
    }

    private sealed class ExecuteModuleClipboard
    {
        public readonly List<string> InstalledExecuteModuleIds;
        public readonly List<ExecuteModuleConfig> InstalledExecuteModuleConfigs;

        private ExecuteModuleClipboard(List<string> installedExecuteModuleIds, List<ExecuteModuleConfig> installedExecuteModuleConfigs)
        {
            InstalledExecuteModuleIds = installedExecuteModuleIds ?? new List<string>();
            InstalledExecuteModuleConfigs = installedExecuteModuleConfigs ?? new List<ExecuteModuleConfig>();
        }

        public static ExecuteModuleClipboard FromSnapshot(DroneEditorConfigSnapshot snapshot)
        {
            List<string> moduleIds = new();
            List<ExecuteModuleConfig> moduleConfigs = new();
            if (snapshot == null)
            {
                return new ExecuteModuleClipboard(moduleIds, moduleConfigs);
            }

            for (int i = 0; i < snapshot.InstalledExecuteModuleIds.Count; i++)
            {
                string id = NormalizeExecuteModuleId(snapshot.InstalledExecuteModuleIds[i]);
                if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(id)
                    || ContainsExecuteModuleId(moduleIds, id))
                {
                    continue;
                }

                moduleIds.Add(id);
                ExecuteModuleConfig config = FindExecuteModuleConfig(snapshot, id)?.Clone()
                    ?? ExecuteModuleRegistry.CreateDefaultConfig(id);
                if (config != null)
                {
                    config.id = id;
                    moduleConfigs.Add(config);
                }
            }

            return new ExecuteModuleClipboard(moduleIds, moduleConfigs);
        }

        private static ExecuteModuleConfig FindExecuteModuleConfig(DroneEditorConfigSnapshot snapshot, string executeModuleId)
        {
            if (snapshot?.InstalledExecuteModuleConfigs == null)
            {
                return null;
            }

            string key = NormalizeExecuteModuleId(executeModuleId);
            for (int i = 0; i < snapshot.InstalledExecuteModuleConfigs.Count; i++)
            {
                ExecuteModuleConfig config = snapshot.InstalledExecuteModuleConfigs[i];
                if (string.Equals(config?.id?.Trim(), key, StringComparison.OrdinalIgnoreCase))
                {
                    return config;
                }
            }

            return null;
        }

        public List<string> CloneModuleIds() => new(InstalledExecuteModuleIds);

        public List<ExecuteModuleConfig> CloneModuleConfigs()
        {
            List<ExecuteModuleConfig> cloned = new(InstalledExecuteModuleConfigs.Count);
            for (int i = 0; i < InstalledExecuteModuleConfigs.Count; i++)
            {
                ExecuteModuleConfig config = InstalledExecuteModuleConfigs[i]?.Clone();
                if (config != null)
                {
                    cloned.Add(config);
                }
            }

            return cloned;
        }
    }

    private sealed class DecisionUnitClipboard
    {
        public readonly List<DecisionUnitConfig> DecisionUnitConfigs;

        private DecisionUnitClipboard(List<DecisionUnitConfig> decisionUnitConfigs)
        {
            DecisionUnitConfigs = decisionUnitConfigs ?? new List<DecisionUnitConfig>();
        }

        public static DecisionUnitClipboard FromSnapshot(DroneEditorConfigSnapshot snapshot)
        {
            List<DecisionUnitConfig> decisionUnitConfigs = new();
            if (snapshot?.DecisionUnitConfigs == null)
            {
                return new DecisionUnitClipboard(decisionUnitConfigs);
            }

            for (int i = 0; i < snapshot.DecisionUnitConfigs.Count; i++)
            {
                DecisionUnitConfig config = snapshot.DecisionUnitConfigs[i];
                if (config != null && !DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(config))
                {
                    decisionUnitConfigs.Add(config.Clone());
                }
            }

            return new DecisionUnitClipboard(decisionUnitConfigs);
        }
    }

    private sealed class DroneInfoClipboard
    {
        private readonly bool autoReleaseOnDrafted;
        private readonly bool draftedAutoReturnEnabled;
        private readonly int draftedIdleAutoReturnDelaySeconds;
        private readonly bool undraftedAutoReturnEnabled;
        private readonly int undraftedIdleAutoReturnDelaySeconds;

        private DroneInfoClipboard(DroneEditorConfigSnapshot snapshot)
        {
            autoReleaseOnDrafted = snapshot?.AutoReleaseOnDrafted ?? true;
            draftedAutoReturnEnabled = snapshot?.DraftedAutoReturnEnabled ?? true;
            draftedIdleAutoReturnDelaySeconds =
                snapshot?.DraftedIdleAutoReturnDelaySeconds ?? Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds;
            undraftedAutoReturnEnabled = snapshot?.UndraftedAutoReturnEnabled ?? false;
            undraftedIdleAutoReturnDelaySeconds =
                snapshot?.UndraftedIdleAutoReturnDelaySeconds ?? Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds;
        }

        public static DroneInfoClipboard FromSnapshot(DroneEditorConfigSnapshot snapshot) => new(snapshot);

        public void ApplyTo(DroneEditorConfigSnapshot snapshot)
        {
            snapshot?.SetAutoReturnSettings(
                autoReleaseOnDrafted,
                draftedAutoReturnEnabled,
                draftedIdleAutoReturnDelaySeconds,
                undraftedAutoReturnEnabled,
                undraftedIdleAutoReturnDelaySeconds
            );
        }
    }

    private sealed class DroneEditorDraftEntry
    {
        public readonly Thing DroneThing;
        public readonly Comp_DemoDroneRuntime RuntimeComp;
        public readonly ThingDef DroneDef;
        public readonly DroneCarrierDroneEntry CarrierEntry;
        public readonly DroneEditorConfigSnapshot InitialSnapshot;
        public DroneEditorConfigSnapshot Snapshot;
        public bool IsNew;
        public bool Deleted;

        private DroneEditorDraftEntry(
            Thing droneThing,
            Comp_DemoDroneRuntime runtimeComp,
            ThingDef droneDef,
            DroneCarrierDroneEntry carrierEntry,
            DroneEditorConfigSnapshot initialSnapshot,
            bool isNew
        )
        {
            DroneThing = droneThing;
            RuntimeComp = runtimeComp;
            DroneDef = droneDef;
            CarrierEntry = carrierEntry;
            InitialSnapshot = initialSnapshot;
            Snapshot = initialSnapshot.Clone();
            IsNew = isNew;
        }

        public string DisplayLabel
        {
            get
            {
                string droneLabel = DroneCarrierUtility.ResolveDroneDisplayLabel(DroneDef, Snapshot?.InstalledExecuteModuleIds);
                if (IsNew)
                {
                    return "MEXY_DroneEditor_NewDroneLabel".Translate(droneLabel);
                }

                return DroneThing == null
                    ? "MEXY_DroneEditor_NotSpawnedDroneLabel".Translate(droneLabel)
                    : droneLabel;
            }
        }

        public CompProperties_DemoDroneRuntime Props =>
            RuntimeComp?.Props ?? ResolveProps(DroneDef);

        public float EnergyConsumptionMultiplier => Mathf.Max(0f, Props?.energyConsumptionMultiplier ?? 1f);
        public float CombatEfficiency => Mathf.Max(0f, Props?.combatEfficiency ?? 1f);
        public float NonDamageEfficiency => Comp_DemoDroneRuntime.ResolveNonDamageEfficiency(CombatEfficiency);
        public float UpgradePowerCostMultiplier => Mathf.Max(0f, Props?.upgradePowerCostMultiplier ?? 1f);
        public int ExecuteModuleOptimizationSlots => Mathf.Max(0, Props?.executeModuleOptimizationSlots ?? 0);
        public int DecisionOptimizationSlots => Mathf.Max(0, Props?.decisionOptimizationSlots ?? 0);

        public static DroneEditorDraftEntry FromExisting(Thing droneThing, Comp_DemoDroneRuntime runtimeComp) =>
            new(
                droneThing,
                runtimeComp,
                droneThing?.def,
                null,
                runtimeComp?.CreateEditorConfigSnapshot() ?? Comp_DemoDroneRuntime.CreateDefaultEditorConfigSnapshot(ResolveProps(droneThing?.def)),
                isNew: false
            );

        public static DroneEditorDraftEntry FromCarrierEntry(
            DroneCarrierDroneEntry entry,
            Thing droneThing,
            Comp_DemoDroneRuntime runtimeComp
        ) =>
            new(
                droneThing,
                runtimeComp,
                entry?.droneDef ?? droneThing?.def,
                entry,
                entry?.ToSnapshot()
                    ?? runtimeComp?.CreateEditorConfigSnapshot()
                    ?? Comp_DemoDroneRuntime.CreateDefaultEditorConfigSnapshot(ResolveProps(entry?.droneDef ?? droneThing?.def)),
                isNew: false
            );

        public static DroneEditorDraftEntry FromNew(ThingDef droneDef) =>
            new(
                null,
                null,
                droneDef,
                null,
                Comp_DemoDroneRuntime.CreateDefaultEditorConfigSnapshot(ResolveProps(droneDef)),
                isNew: true
            );

        public DroneEditorDraftEntry CloneForEditing()
        {
            DroneEditorDraftEntry cloned = new(DroneThing, RuntimeComp, DroneDef, CarrierEntry, InitialSnapshot.Clone(), IsNew);
            cloned.Snapshot = Snapshot.Clone();
            cloned.Deleted = Deleted;
            return cloned;
        }

        public bool IsNewDecisionUnit(DecisionUnitConfig config)
        {
            if (config == null || IsNew)
            {
                return config != null;
            }

            if (!string.IsNullOrWhiteSpace(config.behaviorId)
                && config.behaviorId.StartsWith(DroneEditorConfigSnapshot.DraftBehaviorIdPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            for (int i = 0; i < InitialSnapshot.DecisionUnitConfigs.Count; i++)
            {
                if (SameDecisionUnit(InitialSnapshot.DecisionUnitConfigs[i], config))
                {
                    return false;
                }
            }

            return true;
        }

        public bool HasCurrentDecisionUnit(DecisionUnitConfig config)
        {
            if (config == null)
            {
                return false;
            }

            for (int i = 0; i < Snapshot.DecisionUnitConfigs.Count; i++)
            {
                if (SameDecisionUnit(Snapshot.DecisionUnitConfigs[i], config))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool SameDecisionUnit(DecisionUnitConfig a, DecisionUnitConfig b)
        {
            if (a == null || b == null)
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(a.behaviorId) || !string.IsNullOrWhiteSpace(b.behaviorId))
            {
                return string.Equals(a.behaviorId, b.behaviorId, StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(a.tacticDef, b.tacticDef, StringComparison.OrdinalIgnoreCase)
                && string.Equals(a.primaryExecuteModuleId, b.primaryExecuteModuleId, StringComparison.OrdinalIgnoreCase)
                && DefaultDecisionUnitConfigs.ResolveTier(a) == DefaultDecisionUnitConfigs.ResolveTier(b)
                && a.editorOrder == b.editorOrder;
        }

        private static CompProperties_DemoDroneRuntime ResolveProps(ThingDef droneDef)
        {
            if (droneDef?.comps == null)
            {
                return null;
            }

            for (int i = 0; i < droneDef.comps.Count; i++)
            {
                if (droneDef.comps[i] is CompProperties_DemoDroneRuntime props)
                {
                    return props;
                }
            }

            return null;
        }
    }

    private sealed class Dialog_DroneDecisionUnitEditor : Window
    {
        private readonly DroneEditorDraftEntry draft;
        private readonly string executeModuleId;
        private readonly DroneTacticEditorDef editorDef;
        private readonly DroneExecuteModuleDef executeModuleDef;
        private readonly int editIndex;
        private readonly DecisionUnitConfig sourceConfig;
        private readonly List<DroneTacticEditorFieldDef> effectiveFields = new();
        private readonly List<DroneTacticEditorFieldDef> executeModuleFields = new();
        private readonly List<DroneTacticEditorFieldDef> tacticFields = new();
        private readonly Dictionary<string, string> textValues = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, bool> boolValues = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> enumValues = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> initialFieldValues = new(StringComparer.OrdinalIgnoreCase);
        private Vector2 executeModuleParamScroll;
        private Vector2 tacticParamScroll;
        private Vector2 baseInfoScroll;
        private string activeNumericSliderKey;

        public Dialog_DroneDecisionUnitEditor(DroneEditorDraftEntry draft, string executeModuleId, DroneTacticEditorDef editorDef)
            : this(draft, executeModuleId, editorDef, -1, null)
        {
        }

        public Dialog_DroneDecisionUnitEditor(
            DroneEditorDraftEntry draft,
            string executeModuleId,
            DroneTacticEditorDef editorDef,
            int editIndex,
            DecisionUnitConfig sourceConfig
        )
        {
            this.draft = draft;
            this.executeModuleId = executeModuleId;
            this.editorDef = editorDef;
            executeModuleDef = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(NormalizeExecuteModuleId(executeModuleId));
            this.editIndex = editIndex;
            this.sourceConfig = sourceConfig?.Clone();
            BuildEffectiveEditorFields();
            draggable = false;
            doCloseX = true;
            doWindowBackground = false;
            drawShadow = false;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            resizeable = false;
            SeedDefaults();
        }

        public override Vector2 InitialSize => new(UI.screenWidth, UI.screenHeight);
        protected override float Margin => 0f;

        public override void PreOpen()
        {
            base.PreOpen();
            PauseGameIfRunning();
        }

        public override void DoWindowContents(Rect inRect)
        {
            DrawCodexBackground();
            Rect layoutRect = new(
                inRect.x + ContentInsetX,
                inRect.y + ContentInsetTop,
                inRect.width - ContentInsetX * 2f,
                inRect.height - ContentInsetTop - ContentInsetBottom
            );
            DrawCodexHeader(inRect, layoutRect, editorDef.LabelCap, ResolveExecuteModuleLabel(executeModuleId));
            DrawCountrySymbol(layoutRect);

            float gap = RegionGap;
            float leftWidth = Mathf.Min(420f, layoutRect.width * 0.42f);
            Rect leftRect = new(layoutRect.x, layoutRect.y, leftWidth, layoutRect.height - 44f);
            Rect rightRect = new(leftRect.xMax + gap, layoutRect.y, layoutRect.width - leftWidth - gap, layoutRect.height - 44f);
            Rect baseStatsRect = leftRect;
            float rightSectionHeight = (rightRect.height - gap) * 0.5f;
            Rect executeModuleRect = new(rightRect.x, rightRect.y, rightRect.width, rightSectionHeight);
            Rect tacticRect = new(rightRect.x, executeModuleRect.yMax + gap, rightRect.width, rightRect.height - rightSectionHeight - gap);
            List<DroneTacticEditorFieldDef> tacticPanelFields = new();
            tacticPanelFields.AddRange(editorDef.DecisionFields);
            tacticPanelFields.AddRange(tacticFields);

            DrawBaseStatsPanel(baseStatsRect);
            DrawFieldColumn(
                executeModuleRect,
                executeModuleFields,
                ref executeModuleParamScroll,
                "MEXY_DroneEditor_Exemod".Translate().ToString() + " " + "MEXY_DroneEditor_Parameters".Translate().ToString(),
                true
            );
            DrawFieldColumn(
                tacticRect,
                tacticPanelFields,
                ref tacticParamScroll,
                "MEXY_DroneEditor_Tactic".Translate().ToString() + " " + "MEXY_DroneEditor_Parameters".Translate().ToString(),
                true
            );

            Rect confirmRect = new(layoutRect.x, layoutRect.yMax - 32f, layoutRect.width, 32f);
            if (DrawStyledButton(confirmRect, "MEXY_DroneEditor_Confirm".Translate()))
            {
                if (TryBuildDecisionUnitConfig(out DecisionUnitConfig config))
                {
                    if (draft.Snapshot.WouldConflictShieldNodeRole(config, sourceConfig == null ? -1 : editIndex))
                    {
                        Messages.Message("Shield node hub and subgroup tactics cannot be installed on the same drone.", MessageTypeDefOf.RejectInput, false);
                        return;
                    }

                    bool saved = sourceConfig == null
                        ? draft.Snapshot.AddDecisionUnitConfig(config, draft.DecisionOptimizationSlots, draft.ExecuteModuleOptimizationSlots)
                        : draft.Snapshot.TryUpdateDecisionUnitConfigAt(editIndex, config, draft.ExecuteModuleOptimizationSlots);
                    if (saved)
                    {
                        Close();
                    }
                    else
                    {
                        Messages.Message("MEXY_DroneEditor_MessagePrefix".Translate("MEXY_DroneEditor_NoDecisionUnitSlotAvailable".Translate()), MessageTypeDefOf.RejectInput, false);
                    }
                }
            }
        }

        private void BuildEffectiveEditorFields()
        {
            effectiveFields.Clear();
            executeModuleFields.Clear();
            tacticFields.Clear();
            HashSet<string> executeModuleFieldKeys = new(StringComparer.OrdinalIgnoreCase);

            foreach (DroneTacticEditorFieldDef field in editorDef.EffectiveFields)
            {
                if (field == null || string.IsNullOrWhiteSpace(field.key))
                {
                    continue;
                }

                if (field.isDecisionField)
                {
                    effectiveFields.Add(field);
                }
                else if (!IsExecuteModuleField(field))
                {
                    tacticFields.Add(field);
                }
            }

            if (executeModuleDef?.editorFields != null)
            {
                for (int i = 0; i < executeModuleDef.editorFields.Count; i++)
                {
                    DroneTacticEditorFieldDef field = executeModuleDef.editorFields[i];
                    if (field == null || string.IsNullOrWhiteSpace(field.key) || !executeModuleFieldKeys.Add(field.key))
                    {
                        continue;
                    }

                    if (!field.isVisible && !IsExecuteModuleField(field))
                    {
                        for (int j = tacticFields.Count - 1; j >= 0; j--)
                        {
                            if (string.Equals(tacticFields[j]?.key, field.key, StringComparison.OrdinalIgnoreCase))
                            {
                                tacticFields.RemoveAt(j);
                            }
                        }

                        continue;
                    }

                    executeModuleFields.Add(field);
                    effectiveFields.Add(field);
                }
            }

            foreach (DroneTacticEditorFieldDef field in editorDef.ParamFields)
            {
                if (field == null
                    || string.IsNullOrWhiteSpace(field.key)
                    || !IsExecuteModuleField(field)
                    || !executeModuleFieldKeys.Add(field.key))
                {
                    continue;
                }

                executeModuleFields.Add(field);
                effectiveFields.Add(field);
            }

            effectiveFields.AddRange(tacticFields);
        }

        private void SeedDefaults()
        {
            initialFieldValues.Clear();
            foreach (DroneTacticEditorFieldDef field in effectiveFields)
            {
                if (field == null || string.IsNullOrWhiteSpace(field.key))
                {
                    continue;
                }

                string seedValue = ResolveSeedValue(field);
                SetFieldValue(field, seedValue);
                initialFieldValues[field.key] = NormalizeFieldValue(field, seedValue);
            }
        }

        private static string ResolveDefaultValue(DroneTacticEditorFieldDef field)
        {
            if (!string.IsNullOrWhiteSpace(field.defaultValue))
            {
                return field.defaultValue;
            }

            return field.key switch
            {
                "tier" => DefaultDecisionUnitConfigs.DefaultEditableTier.ToString(),
                _ when field.fieldType == DroneTacticEditorFieldType.Bool => bool.FalseString,
                _ => string.Empty
            };
        }

        private string ResolveSeedValue(DroneTacticEditorFieldDef field)
        {
            if (field == null || string.IsNullOrWhiteSpace(field.key))
            {
                return string.Empty;
            }

            if (sourceConfig != null && field.isDecisionField)
            {
                return field.key switch
                {
                    "tier" => DefaultDecisionUnitConfigs.ResolveTier(sourceConfig).ToString(),
                    _ => ResolveDefaultValue(field)
                };
            }

            if (IsExecuteModuleField(field))
            {
                if (TryFindParamValue(sourceConfig?.parameters, field.key, out string sourceModuleValue))
                {
                    return sourceModuleValue;
                }

                if (TryFindParamValue(executeModuleDef?.parameters, field.key, out string defaultModuleValue))
                {
                    return defaultModuleValue;
                }
            }

            if (TryFindParamValue(sourceConfig?.parameters, field.key, out string sourceValue))
            {
                return sourceValue;
            }

            return ResolveDefaultValue(field);
        }

        private string ResolveFieldDefaultValue(DroneTacticEditorFieldDef field)
        {
            if (field == null || string.IsNullOrWhiteSpace(field.key))
            {
                return string.Empty;
            }

            if (IsExecuteModuleField(field)
                && TryFindParamValue(executeModuleDef?.parameters, field.key, out string defaultModuleValue))
            {
                return defaultModuleValue;
            }

            return ResolveDefaultValue(field);
        }

        private void SetFieldValue(DroneTacticEditorFieldDef field, string value)
        {
            if (field == null || string.IsNullOrWhiteSpace(field.key))
            {
                return;
            }

            string normalizedValue = NormalizeFieldValue(field, value);
            switch (field.fieldType)
            {
                case DroneTacticEditorFieldType.Bool:
                    boolValues[field.key] = string.Equals(normalizedValue, bool.TrueString, StringComparison.OrdinalIgnoreCase);
                    break;
                case DroneTacticEditorFieldType.Enum:
                    enumValues[field.key] = normalizedValue;
                    break;
                default:
                    textValues[field.key] = normalizedValue;
                    break;
            }
        }

        private static string NormalizeFieldValue(DroneTacticEditorFieldDef field, string value)
        {
            if (field == null)
            {
                return value ?? string.Empty;
            }

            if (field.fieldType == DroneTacticEditorFieldType.Bool)
            {
                return string.Equals(value, bool.TrueString, StringComparison.OrdinalIgnoreCase)
                    ? bool.TrueString
                    : bool.FalseString;
            }

            return value ?? string.Empty;
        }

        private void ResetFieldsToInitial(List<DroneTacticEditorFieldDef> fields)
        {
            if (fields == null)
            {
                return;
            }

            activeNumericSliderKey = null;
            for (int i = 0; i < fields.Count; i++)
            {
                DroneTacticEditorFieldDef field = fields[i];
                if (field == null || string.IsNullOrWhiteSpace(field.key))
                {
                    continue;
                }

                string initialValue = initialFieldValues.TryGetValue(field.key, out string cachedValue)
                    ? cachedValue
                    : ResolveSeedValue(field);
                SetFieldValue(field, initialValue);
            }
        }

        private string GetCurrentFieldValue(DroneTacticEditorFieldDef field)
        {
            if (field == null || string.IsNullOrWhiteSpace(field.key))
            {
                return string.Empty;
            }

            switch (field.fieldType)
            {
                case DroneTacticEditorFieldType.Bool:
                    return boolValues.TryGetValue(field.key, out bool boolValue) && boolValue
                        ? bool.TrueString
                        : bool.FalseString;
                case DroneTacticEditorFieldType.Enum:
                    return enumValues.TryGetValue(field.key, out string enumValue)
                        ? enumValue
                        : ResolveDefaultValue(field);
                default:
                    return textValues.TryGetValue(field.key, out string textValue)
                        ? textValue
                        : ResolveDefaultValue(field);
            }
        }

        private float ResolveCurrentExecutePowerCostMultiplier()
        {
            Dictionary<string, string> fieldValues = new(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < effectiveFields.Count; i++)
            {
                DroneTacticEditorFieldDef field = effectiveFields[i];
                if (field == null || string.IsNullOrWhiteSpace(field.key))
                {
                    continue;
                }

                fieldValues[field.key] = GetCurrentFieldValue(field);
            }

            return ApplyUpgradePowerCostMultiplier(
                ResolveExecutePowerCostMultiplier(effectiveFields, fieldValues),
                ResolveUpgradePowerCostMultiplier()
            );
        }

        private void DrawBaseStatsPanel(Rect rect)
        {
            DrawPanelFrame(rect);
            GUI.color = ColorHeaderAccent;
            Widgets.Label(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, 24f), "MEXY_DroneEditor_Info_BasicInfo_Label".Translate());
            GUI.color = Color.white;

            List<ExecuteModuleEditorInfoRow> rows = new();
            AppendBaseInfoRows(rows);
            AppendExecuteModuleInfoRows(rows);
            bool isShieldNodeProjection = string.Equals(executeModuleDef?.logicId, "ShieldNodeProjection", StringComparison.OrdinalIgnoreCase)
                || string.Equals(executeModuleId, "ShieldNodeProjection", StringComparison.OrdinalIgnoreCase);
            if (isShieldNodeProjection)
            {
                bool showHardening = false;
                bool initialHardening = false;
                bool defaultHardening = false;
                string hardeningText = ResolveCurrentModuleParamValue(
                    ShieldNodeProjectionExecuteModule.HardeningEnabledParamKey,
                    bool.FalseString
                );
                string initialHardeningText = ResolveInitialModuleParamValue(
                    ShieldNodeProjectionExecuteModule.HardeningEnabledParamKey,
                    bool.FalseString
                );
                string defaultHardeningText = ResolveDefaultModuleParamValue(
                    ShieldNodeProjectionExecuteModule.HardeningEnabledParamKey,
                    bool.FalseString
                );
                if (!string.IsNullOrWhiteSpace(hardeningText)
                    && bool.TryParse(hardeningText, out bool parsedHardening))
                {
                    showHardening = parsedHardening;
                }
                if (!string.IsNullOrWhiteSpace(initialHardeningText)
                    && bool.TryParse(initialHardeningText, out bool parsedInitialHardening))
                {
                    initialHardening = parsedInitialHardening;
                }
                if (!string.IsNullOrWhiteSpace(defaultHardeningText)
                    && bool.TryParse(defaultHardeningText, out bool parsedDefaultHardening))
                {
                    defaultHardening = parsedDefaultHardening;
                }

                rows.Add(new ExecuteModuleEditorInfoRow
                {
                    label = "MEXY_DroneEditor_Info_ShieldHardening_Label",
                    description = "MEXY_DroneEditor_Info_ShieldHardening_Description",
                    value = (showHardening ? "MEXY_DroneEditor_Info_SwitchOn" : "MEXY_DroneEditor_Info_SwitchOff").Translate().ToString(),
                    valueForColor = showHardening ? 1f : 0f,
                    initialValueForColor = initialHardening ? 1f : 0f,
                    defaultValueForColor = defaultHardening ? 1f : 0f,
                    invertColorDirection = true
                });
                if (showHardening)
                {
                    ExecuteModuleConfig currentModuleConfig = FindExecuteModuleConfig(draft?.Snapshot, executeModuleId);
                    ExecuteModuleConfig initialModuleConfig = FindExecuteModuleConfig(draft?.InitialSnapshot, executeModuleId);
                    string hardeningCapText;
                    if (!TryFindParamValue(currentModuleConfig?.parameters, ShieldNodeProjectionExecuteModule.HardeningBillableDamageCapParamKey, out hardeningCapText)
                        && TryFindParamValue(currentModuleConfig?.parameters, "module.shieldNode.hardeningMaxLossPerHit", out hardeningCapText)
                        && float.TryParse(hardeningCapText, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedLegacyHardeningMaxLoss)
                        && Mathf.Approximately(parsedLegacyHardeningMaxLoss, 30f))
                    {
                        hardeningCapText = ShieldNodeProjectionExecuteModule.DefaultHardeningBillableDamageCap.ToString(CultureInfo.InvariantCulture);
                    }

                    if (string.IsNullOrWhiteSpace(hardeningCapText))
                    {
                        hardeningCapText = ResolveCurrentModuleParamValue(
                            ShieldNodeProjectionExecuteModule.HardeningBillableDamageCapParamKey,
                            ShieldNodeProjectionExecuteModule.DefaultHardeningBillableDamageCap.ToString(CultureInfo.InvariantCulture)
                        );
                    }
                    string initialHardeningCapText;
                    if (!TryFindParamValue(initialModuleConfig?.parameters, ShieldNodeProjectionExecuteModule.HardeningBillableDamageCapParamKey, out initialHardeningCapText)
                        && TryFindParamValue(initialModuleConfig?.parameters, "module.shieldNode.hardeningMaxLossPerHit", out initialHardeningCapText)
                        && float.TryParse(initialHardeningCapText, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedInitialLegacyHardeningMaxLoss)
                        && Mathf.Approximately(parsedInitialLegacyHardeningMaxLoss, 30f))
                    {
                        initialHardeningCapText = ShieldNodeProjectionExecuteModule.DefaultHardeningBillableDamageCap.ToString(CultureInfo.InvariantCulture);
                    }
                    if (string.IsNullOrWhiteSpace(initialHardeningCapText))
                    {
                        initialHardeningCapText = ResolveInitialModuleParamValue(
                            ShieldNodeProjectionExecuteModule.HardeningBillableDamageCapParamKey,
                            ShieldNodeProjectionExecuteModule.DefaultHardeningBillableDamageCap.ToString(CultureInfo.InvariantCulture)
                        );
                    }
                    string defaultHardeningCapText = ResolveDefaultModuleParamValue(
                        ShieldNodeProjectionExecuteModule.HardeningBillableDamageCapParamKey,
                        ShieldNodeProjectionExecuteModule.DefaultHardeningBillableDamageCap.ToString(CultureInfo.InvariantCulture)
                    );

                    float hardeningCap = ShieldNodeProjectionExecuteModule.DefaultHardeningBillableDamageCap;
                    float initialHardeningCap = ShieldNodeProjectionExecuteModule.DefaultHardeningBillableDamageCap;
                    float defaultHardeningCap = ShieldNodeProjectionExecuteModule.DefaultHardeningBillableDamageCap;
                    if (!string.IsNullOrWhiteSpace(hardeningCapText)
                        && float.TryParse(hardeningCapText, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedHardeningCap))
                    {
                        hardeningCap = Mathf.Max(0f, parsedHardeningCap);
                    }
                    if (!string.IsNullOrWhiteSpace(initialHardeningCapText)
                        && float.TryParse(initialHardeningCapText, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedInitialHardeningCap))
                    {
                        initialHardeningCap = Mathf.Max(0f, parsedInitialHardeningCap);
                    }
                    if (!string.IsNullOrWhiteSpace(defaultHardeningCapText)
                        && float.TryParse(defaultHardeningCapText, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDefaultHardeningCap))
                    {
                        defaultHardeningCap = Mathf.Max(0f, parsedDefaultHardeningCap);
                    }

                    rows.Add(new ExecuteModuleEditorInfoRow
                    {
                        label = "MEXY_DroneEditor_Info_HardeningBillableDamageCap_Label",
                        description = "MEXY_DroneEditor_Info_HardeningBillableDamageCap_Description",
                        value = hardeningCap.ToString("0.##", CultureInfo.InvariantCulture),
                        valueForColor = hardeningCap,
                        initialValueForColor = initialHardeningCap,
                        defaultValueForColor = defaultHardeningCap
                    });
                }
            }

            const float minRowHeight = 24f;
            Rect outer = new(rect.x + 8f, rect.y + 38f, rect.width - 16f, rect.height - 46f);
            float innerWidth = outer.width - ScrollContentRightInset;
            float labelWidth = innerWidth * 0.46f;
            float valueWidth = innerWidth - labelWidth - 8f;
            List<float> rowHeights = new(rows.Count);
            float innerHeight = 0f;
            bool prevWordWrapForMeasure = Text.WordWrap;
            Text.WordWrap = true;
            for (int i = 0; i < rows.Count; i++)
            {
                string value = rows[i]?.value ?? "-";
                float valueHeight = Text.CalcHeight(value, valueWidth);
                float rowHeight = Mathf.Max(minRowHeight, valueHeight);
                rowHeights.Add(rowHeight);
                innerHeight += rowHeight;
            }
            Text.WordWrap = prevWordWrapForMeasure;

            Rect inner = new(0f, 0f, innerWidth, Mathf.Max(outer.height, innerHeight));
            Widgets.BeginScrollView(outer, ref baseInfoScroll, inner);

            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            bool prevWordWrap = Text.WordWrap;
            float y = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                ExecuteModuleEditorInfoRow row = rows[i];
                float rowHeight = rowHeights[i];
                Rect rowRect = new(0f, y, inner.width, rowHeight);
                Rect labelRect = new(rowRect.x, rowRect.y, labelWidth, rowRect.height);
                Rect valueRect = new(labelRect.xMax + 8f, rowRect.y, rowRect.width - labelRect.width - 8f, rowRect.height);
                Text.WordWrap = false;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = Color.white;
                string rowLabel = LocalizeEditorText(row?.label, string.Empty);
                string rowDescription = LocalizeEditorText(row?.description);
                Widgets.Label(labelRect, rowLabel);
                if (!rowDescription.NullOrEmpty())
                {
                    TooltipHandler.TipRegion(labelRect, rowDescription);
                }
                Text.WordWrap = true;
                Text.Anchor = rowHeight > minRowHeight ? TextAnchor.UpperRight : TextAnchor.MiddleRight;
                GUI.color = ResolveInfoRowValueColor(row);
                Widgets.Label(valueRect, row?.value ?? "-");
                y += rowHeight;
            }

            Text.WordWrap = prevWordWrap;
            Text.Anchor = prevAnchor;
            GUI.color = prevColor;
            Widgets.EndScrollView();
            DrawStyledVerticalScrollbar(outer, baseInfoScroll.y, inner.height);
        }

        private void AppendBaseInfoRows(List<ExecuteModuleEditorInfoRow> rows)
        {
            float executePowerCostMultiplier = ResolveCurrentExecutePowerCostMultiplier();
            float droneEnergyConsumptionMultiplier = draft?.EnergyConsumptionMultiplier ?? 1f;
            float baseEnergyCost = executeModuleDef?.energyCost ?? 0f;
            if (float.IsNaN(baseEnergyCost) || float.IsInfinity(baseEnergyCost) || baseEnergyCost < 0f)
            {
                baseEnergyCost = 0f;
            }

            Color executePowerCostColor = ResolveCurrentExecutePowerCostColor();
            bool showOperationEnergyPerSecond = string.Equals(executeModuleDef?.logicId, "ConstructionBeam", StringComparison.OrdinalIgnoreCase)
                || string.Equals(executeModuleId, "ConstructionBeam", StringComparison.OrdinalIgnoreCase);
            bool showDamageEnergyRatio = string.Equals(executeModuleDef?.logicId, "PersonalShield", StringComparison.OrdinalIgnoreCase)
                || string.Equals(executeModuleId, "PersonalShield", StringComparison.OrdinalIgnoreCase);
            bool showStrengthEnergyRatio = string.Equals(executeModuleDef?.logicId, "ShieldNodeProjection", StringComparison.OrdinalIgnoreCase)
                || string.Equals(executeModuleId, "ShieldNodeProjection", StringComparison.OrdinalIgnoreCase);
            bool hideRangeInfo = string.Equals(executeModuleDef?.logicId, "PersonalShield", StringComparison.OrdinalIgnoreCase)
                || string.Equals(executeModuleId, "PersonalShield", StringComparison.OrdinalIgnoreCase)
                || string.Equals(executeModuleDef?.logicId, "ShieldNodeProjection", StringComparison.OrdinalIgnoreCase)
                || string.Equals(executeModuleId, "ShieldNodeProjection", StringComparison.OrdinalIgnoreCase)
                || string.Equals(executeModuleDef?.logicId, "AoeHediff", StringComparison.OrdinalIgnoreCase)
                || string.Equals(executeModuleId, "AoeHediff_VisualDisruptionSustain", StringComparison.OrdinalIgnoreCase);
            if (showOperationEnergyPerSecond)
            {
                float constructionWorkPerTick = 1f;
                string constructionWorkPerTickText = ResolveCurrentModuleParamValue("module.constructionBeam.workPerTick", "1");
                if (!string.IsNullOrWhiteSpace(constructionWorkPerTickText)
                    && float.TryParse(constructionWorkPerTickText, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedConstructionWorkPerTick))
                {
                    constructionWorkPerTick = Mathf.Max(0f, parsedConstructionWorkPerTick);
                }

                float constructionWorkSpeedPercent = 100f;
                string constructionWorkSpeedText = ResolveCurrentModuleParamValue("module.constructionBeam.workSpeedPercent", "100");
                if (!string.IsNullOrWhiteSpace(constructionWorkSpeedText)
                    && float.TryParse(constructionWorkSpeedText, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedConstructionWorkSpeedPercent))
                {
                    constructionWorkSpeedPercent = Mathf.Clamp(parsedConstructionWorkSpeedPercent, 100f, 200f);
                }

                baseEnergyCost = constructionWorkPerTick * constructionWorkSpeedPercent / 100f * 60f / 300f;
            }

            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditor_Info_ExecutePower_Label",
                description = "MEXY_DroneEditor_Info_ExecutePower_Description",
                value = executePowerCostMultiplier.ToString("0.###", CultureInfo.InvariantCulture) + "x",
                valueColor = executePowerCostColor
            });
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditor_Info_DroneEnergy_Label",
                description = "MEXY_DroneEditor_Info_DroneEnergy_Description",
                value = droneEnergyConsumptionMultiplier.ToString("0.###", CultureInfo.InvariantCulture) + "x"
            });
            float finalEnergyMultiplier = Mathf.Max(0.01f, executePowerCostMultiplier * droneEnergyConsumptionMultiplier);
            float currentEnergyRatio = 0f;
            float initialEnergyRatio = 0f;
            float defaultEnergyRatio = 0f;
            if (showDamageEnergyRatio || showStrengthEnergyRatio)
            {
                Dictionary<string, string> initialValues = new(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, string> defaultValues = new(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < effectiveFields.Count; i++)
                {
                    DroneTacticEditorFieldDef field = effectiveFields[i];
                    if (field == null || string.IsNullOrWhiteSpace(field.key))
                    {
                        continue;
                    }

                    initialValues[field.key] = initialFieldValues.TryGetValue(field.key, out string initialValue)
                        ? initialValue
                        : ResolveSeedValue(field);
                    defaultValues[field.key] = ResolveFieldDefaultValue(field);
                }

                float upgradePowerCostMultiplier = ResolveUpgradePowerCostMultiplier();
                float initialFinalEnergyMultiplier = Mathf.Max(
                    0.01f,
                    ApplyUpgradePowerCostMultiplier(
                        ResolveExecutePowerCostMultiplier(effectiveFields, initialValues),
                        upgradePowerCostMultiplier
                    ) * droneEnergyConsumptionMultiplier
                );
                float defaultFinalEnergyMultiplier = Mathf.Max(
                    0.01f,
                    ApplyUpgradePowerCostMultiplier(
                        ResolveExecutePowerCostMultiplier(effectiveFields, defaultValues),
                        upgradePowerCostMultiplier
                    ) * droneEnergyConsumptionMultiplier
                );
                float baseEnergyRatio = showDamageEnergyRatio
                    ? Hediff_DronePersonalShield.DamagePerEnergy
                    : Comp_JointShieldNode.BaseEnergyToStrengthRatio;
                float nonDamageEfficiency = Mathf.Max(0.01f, draft?.NonDamageEfficiency ?? 1f);
                currentEnergyRatio = baseEnergyRatio * nonDamageEfficiency / finalEnergyMultiplier;
                initialEnergyRatio = baseEnergyRatio * nonDamageEfficiency / initialFinalEnergyMultiplier;
                defaultEnergyRatio = baseEnergyRatio * nonDamageEfficiency / defaultFinalEnergyMultiplier;
            }

            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = showDamageEnergyRatio
                    ? "MEXY_DroneEditor_Info_DamageEnergyRatio_Label"
                    : showStrengthEnergyRatio ? "MEXY_DroneEditor_Info_StrengthEnergyRatio_Label"
                    : showOperationEnergyPerSecond ? "MEXY_DroneEditor_Info_OperationEnergyPerSec_Label" : "MEXY_DroneEditor_Info_OperationEnergy_Label",
                description = showDamageEnergyRatio
                    ? "MEXY_DroneEditor_Info_DamageEnergyRatio_Description"
                    : showStrengthEnergyRatio ? "MEXY_DroneEditor_Info_StrengthEnergyRatio_Description"
                    : showOperationEnergyPerSecond ? "MEXY_DroneEditor_Info_OperationEnergyPerSec_Description" : "MEXY_DroneEditor_Info_OperationEnergy_Description",
                value = showDamageEnergyRatio
                    ? currentEnergyRatio.ToString("0.###", CultureInfo.InvariantCulture)
                        + ":1 ("
                        + initialEnergyRatio.ToString("0.###", CultureInfo.InvariantCulture)
                        + ":1)"
                    : showStrengthEnergyRatio
                        ? currentEnergyRatio.ToString("0.###", CultureInfo.InvariantCulture)
                            + ":1 ("
                            + initialEnergyRatio.ToString("0.###", CultureInfo.InvariantCulture)
                            + ":1)"
                    : (baseEnergyCost * executePowerCostMultiplier * droneEnergyConsumptionMultiplier).ToString("0.###", CultureInfo.InvariantCulture)
                        + " ("
                        + baseEnergyCost.ToString("0.###", CultureInfo.InvariantCulture)
                        + ")",
                valueForColor = showDamageEnergyRatio || showStrengthEnergyRatio ? currentEnergyRatio : null,
                initialValueForColor = showDamageEnergyRatio || showStrengthEnergyRatio ? initialEnergyRatio : null,
                defaultValueForColor = showDamageEnergyRatio || showStrengthEnergyRatio ? defaultEnergyRatio : null,
                invertColorDirection = showDamageEnergyRatio || showStrengthEnergyRatio,
                valueColor = showDamageEnergyRatio || showStrengthEnergyRatio ? (Color?)null : executePowerCostColor
            });
            if (!hideRangeInfo)
            {
                rows.Add(new ExecuteModuleEditorInfoRow
                {
                    label = "MEXY_DroneEditor_Info_Range_Label",
                    description = "MEXY_DroneEditor_Info_Range_Description",
                    value = (executeModuleDef?.rangeCells ?? 0).ToString(CultureInfo.InvariantCulture)
                });
            }
        }

        private void AppendExecuteModuleInfoRows(List<ExecuteModuleEditorInfoRow> rows)
        {
            string logicId = executeModuleDef?.logicId.NullOrEmpty() == false
                ? executeModuleDef.logicId
                : executeModuleId;
            IExecuteModule module = ExecuteModuleRegistry.CreateLogicModule(logicId);
            module?.AppendEditorInfoRows(
                new ExecuteModuleEditorInfoContext
                {
                    ModuleId = executeModuleId,
                    LogicId = logicId,
                    CombatEfficiency = Mathf.Max(0f, draft?.CombatEfficiency ?? 1f),
                    NonDamageEfficiency = Comp_DemoDroneRuntime.ResolveNonDamageEfficiency(draft?.CombatEfficiency ?? 1f),
                    BaseEnergyCost = Mathf.Max(0f, executeModuleDef?.energyCost ?? 0f),
                    ResolveParamValue = ResolveCurrentModuleParamValue,
                    ResolveInitialParamValue = ResolveInitialModuleParamValue,
                    ResolveDefaultParamValue = ResolveDefaultModuleParamValue,
                    FormatTicks = FormatTicks
                },
                rows
            );
        }

        private string ResolveCurrentModuleParamValue(string key, string fallback)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return fallback;
            }

            if (string.Equals(key, "module.cooldownTicks", StringComparison.OrdinalIgnoreCase))
            {
                ExecuteModuleConfig currentModuleConfig = FindExecuteModuleConfig(draft?.Snapshot, executeModuleId);
                return (currentModuleConfig?.cooldownTicks ?? executeModuleDef?.cooldownTicks ?? 18).ToString();
            }

            for (int i = 0; i < effectiveFields.Count; i++)
            {
                DroneTacticEditorFieldDef field = effectiveFields[i];
                if (string.Equals(field?.key, key, StringComparison.OrdinalIgnoreCase))
                {
                    string value = GetCurrentFieldValue(field);
                    return string.IsNullOrWhiteSpace(value) ? fallback : value;
                }
            }

            ExecuteModuleConfig executeModuleConfig = FindExecuteModuleConfig(draft?.Snapshot, executeModuleId);
            if (TryFindParamValue(executeModuleConfig?.parameters, key, out string configuredValue))
            {
                return configuredValue;
            }

            if (TryFindParamValue(executeModuleDef?.parameters, key, out string defaultValue))
            {
                return defaultValue;
            }

            return fallback;
        }

        private string ResolveInitialModuleParamValue(string key, string fallback)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return fallback;
            }

            if (string.Equals(key, "module.cooldownTicks", StringComparison.OrdinalIgnoreCase))
            {
                ExecuteModuleConfig initialModuleConfig = FindExecuteModuleConfig(draft?.InitialSnapshot, executeModuleId);
                return (initialModuleConfig?.cooldownTicks ?? executeModuleDef?.cooldownTicks ?? 18).ToString();
            }

            for (int i = 0; i < effectiveFields.Count; i++)
            {
                DroneTacticEditorFieldDef field = effectiveFields[i];
                if (string.Equals(field?.key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return initialFieldValues.TryGetValue(field.key, out string initialValue) && !string.IsNullOrWhiteSpace(initialValue)
                        ? initialValue
                        : fallback;
                }
            }

            ExecuteModuleConfig executeModuleConfig = FindExecuteModuleConfig(draft?.InitialSnapshot, executeModuleId);
            if (TryFindParamValue(executeModuleConfig?.parameters, key, out string configuredValue))
            {
                return configuredValue;
            }

            if (TryFindParamValue(executeModuleDef?.parameters, key, out string defaultValue))
            {
                return defaultValue;
            }

            return fallback;
        }

        private string ResolveDefaultModuleParamValue(string key, string fallback)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return fallback;
            }

            if (string.Equals(key, "module.cooldownTicks", StringComparison.OrdinalIgnoreCase))
            {
                return (executeModuleDef?.cooldownTicks ?? 18).ToString();
            }

            if (TryFindParamValue(executeModuleDef?.parameters, key, out string defaultValue))
            {
                return defaultValue;
            }

            for (int i = 0; i < effectiveFields.Count; i++)
            {
                DroneTacticEditorFieldDef field = effectiveFields[i];
                if (string.Equals(field?.key, key, StringComparison.OrdinalIgnoreCase))
                {
                    string resolvedDefault = ResolveFieldDefaultValue(field);
                    return string.IsNullOrWhiteSpace(resolvedDefault) ? fallback : resolvedDefault;
                }
            }

            return fallback;
        }

        private Color ResolveInfoRowValueColor(ExecuteModuleEditorInfoRow row)
        {
            if (row?.valueForColor == null
                || row.initialValueForColor == null
                || row.defaultValueForColor == null)
            {
                return row?.valueColor ?? ColorHeaderSubtitle;
            }

            float currentValue = row.valueForColor.Value;
            float initialValue = row.initialValueForColor.Value;
            if (currentValue > initialValue && !Mathf.Approximately(currentValue, initialValue))
            {
                return row.invertColorDirection ? ColorChangeAdd : ColorChangeDelete;
            }

            if (currentValue < initialValue && !Mathf.Approximately(currentValue, initialValue))
            {
                return row.invertColorDirection ? ColorChangeDelete : ColorChangeAdd;
            }

            if (!Mathf.Approximately(initialValue, row.defaultValueForColor.Value))
            {
                return ColorHeaderAccent;
            }

            return row.valueColor ?? ColorHeaderSubtitle;
        }

        private static string FormatTicks(int ticks)
        {
            float seconds = Mathf.Max(0, ticks) / 60f;
            return seconds.ToString(seconds < 10f ? "0.##" : "0.#", CultureInfo.InvariantCulture) + "s";
        }

        private Color ResolveCurrentExecutePowerCostColor()
        {
            Dictionary<string, string> currentValues = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> initialValues = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> defaultValues = new(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < effectiveFields.Count; i++)
            {
                DroneTacticEditorFieldDef field = effectiveFields[i];
                if (field == null || string.IsNullOrWhiteSpace(field.key))
                {
                    continue;
                }

                currentValues[field.key] = GetCurrentFieldValue(field);
                initialValues[field.key] = initialFieldValues.TryGetValue(field.key, out string initialValue)
                    ? initialValue
                    : ResolveSeedValue(field);
                defaultValues[field.key] = ResolveFieldDefaultValue(field);
            }

            float upgradePowerCostMultiplier = ResolveUpgradePowerCostMultiplier();
            float currentMultiplier = ApplyUpgradePowerCostMultiplier(
                ResolveExecutePowerCostMultiplier(effectiveFields, currentValues),
                upgradePowerCostMultiplier
            );
            float initialMultiplier = ApplyUpgradePowerCostMultiplier(
                ResolveExecutePowerCostMultiplier(effectiveFields, initialValues),
                upgradePowerCostMultiplier
            );
            if (currentMultiplier > initialMultiplier && !Mathf.Approximately(currentMultiplier, initialMultiplier))
            {
                return ColorChangeDelete;
            }

            if (currentMultiplier < initialMultiplier && !Mathf.Approximately(currentMultiplier, initialMultiplier))
            {
                return ColorChangeAdd;
            }

            float defaultMultiplier = ApplyUpgradePowerCostMultiplier(
                ResolveExecutePowerCostMultiplier(effectiveFields, defaultValues),
                upgradePowerCostMultiplier
            );
            if (!CurrentExecutePowerValuesChanged(initialValues)
                && !Mathf.Approximately(initialMultiplier, defaultMultiplier))
            {
                return ColorHeaderAccent;
            }

            return ColorHeaderSubtitle;
        }

        private bool CurrentExecutePowerValuesChanged(IReadOnlyDictionary<string, string> initialValues)
        {
            for (int i = 0; i < effectiveFields.Count; i++)
            {
                DroneTacticEditorFieldDef field = effectiveFields[i];
                if (field == null || string.IsNullOrWhiteSpace(field.key))
                {
                    continue;
                }

                initialValues.TryGetValue(field.key, out string initialValue);
                if (ValueChangedForPowerColor(field, GetCurrentFieldValue(field), initialValue))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryFindParamValue(List<DecisionParamEntry> parameters, string key, out string value)
        {
            value = null;
            if (parameters == null || string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            for (int i = 0; i < parameters.Count; i++)
            {
                DecisionParamEntry entry = parameters[i];
                if (string.Equals(entry?.key, key, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(entry.value))
                {
                    value = entry.value;
                    return true;
                }
            }

            return false;
        }

        private static bool IsExecuteModuleField(DroneTacticEditorFieldDef field)
        {
            if (field == null || field.isDecisionField)
            {
                return false;
            }

            switch (field.scope)
            {
                case DroneTacticEditorFieldScope.ExecuteModule:
                    return true;
                case DroneTacticEditorFieldScope.DecisionUnit:
                case DroneTacticEditorFieldScope.Tactic:
                    return false;
                default:
                    return !string.IsNullOrWhiteSpace(field.key)
                        && field.key.StartsWith("module.", StringComparison.OrdinalIgnoreCase);
            }
        }

        private void DrawFieldColumn(Rect rect, IEnumerable<DroneTacticEditorFieldDef> fields, ref Vector2 scroll, string title, bool drawUndoButton)
        {
            DrawPanelFrame(rect);
            GUI.color = ColorHeaderAccent;
            Widgets.Label(new Rect(rect.x + 8f, rect.y + 8f, rect.width - (drawUndoButton ? 74f : 16f), 24f), title);
            GUI.color = Color.white;

            List<DroneTacticEditorFieldDef> fieldList = new();
            foreach (DroneTacticEditorFieldDef field in fields)
            {
                if (field != null && field.isVisible)
                {
                    fieldList.Add(field);
                }
            }

            if (drawUndoButton && DrawStyledButton(new Rect(rect.xMax - 60f, rect.y + 6f, 52f, 22f), "Undo"))
            {
                ResetFieldsToInitial(fieldList);
            }

            Rect outer = new(rect.x + 6f, rect.y + 36f, rect.width - 12f, rect.height - 42f);
            Rect inner = new(0f, 0f, outer.width - ScrollContentRightInset, Mathf.Max(32f, fieldList.Count * 40f));
            Widgets.BeginScrollView(outer, ref scroll, inner);

            float y = 0f;
            for (int i = 0; i < fieldList.Count; i++)
            {
                DroneTacticEditorFieldDef field = fieldList[i];
                Rect rowRect = new(0f, y, inner.width, 34f);
                DrawField(rowRect, field);
                y += 40f;
            }

            if (fieldList.Count == 0)
            {
                Widgets.Label(new Rect(0f, 0f, inner.width, 24f), "MEXY_DroneEditor_NoField".Translate());
            }

            Widgets.EndScrollView();
            DrawStyledVerticalScrollbar(outer, scroll.y, inner.height);
        }

        private void DrawField(Rect rowRect, DroneTacticEditorFieldDef field)
        {
            DrawStyledRowBackground(rowRect, false);
            float resetButtonWidth = 22f;
            Rect resetRect = new(rowRect.xMax - resetButtonWidth - 4f, rowRect.y + 6f, resetButtonWidth, 22f);
            Rect fieldRect = new(rowRect.x, rowRect.y, Mathf.Max(1f, rowRect.width - resetButtonWidth - 8f), rowRect.height);
            float labelWidth = fieldRect.width * 0.38f;
            Rect labelRect = new(rowRect.x + 6f, rowRect.y + 6f, labelWidth - 6f, 24f);
            string fieldLabel = ResolveFieldLabel(field);
            string fieldDescription = ResolveFieldDescription(field);
            Widgets.Label(labelRect, fieldLabel);
            if (!fieldDescription.NullOrEmpty())
            {
                TooltipHandler.TipRegion(labelRect, fieldDescription);
            }

            Rect valueAreaRect = new(fieldRect.x + labelWidth + 4f, rowRect.y + 4f, fieldRect.width - labelWidth - 4f, 26f);
            float multiplierWidth = Mathf.Min(
                Mathf.Clamp(valueAreaRect.width * 0.34f, 72f, 116f),
                Mathf.Max(0f, valueAreaRect.width - 62f)
            );
            bool showPowerCostMultiplier = FieldHasPowerCostModifier(field);
            Rect multiplierRect = showPowerCostMultiplier
                ? new(valueAreaRect.x, valueAreaRect.y, multiplierWidth, valueAreaRect.height)
                : Rect.zero;
            Rect valueRect = showPowerCostMultiplier
                ? new(multiplierRect.xMax + 4f, valueAreaRect.y, Mathf.Max(1f, valueAreaRect.width - multiplierWidth - 4f), valueAreaRect.height)
                : valueAreaRect;
            switch (field.fieldType)
            {
                case DroneTacticEditorFieldType.Bool:
                    bool flag = boolValues.TryGetValue(field.key, out bool currentBool) && currentBool;
                    Widgets.CheckboxLabeled(valueRect, string.Empty, ref flag);
                    boolValues[field.key] = flag;
                    break;
                case DroneTacticEditorFieldType.Enum:
                    string currentEnum = enumValues.TryGetValue(field.key, out string enumValue) ? enumValue : ResolveDefaultValue(field);
                    if (DrawStyledButton(valueRect, currentEnum.NullOrEmpty() ? "MEXY_DroneEditor_NoneValue".Translate() : currentEnum))
                    {
                        OpenEnumMenu(field, currentEnum);
                    }

                    break;
                case DroneTacticEditorFieldType.Int:
                case DroneTacticEditorFieldType.Float:
                    if (!textValues.TryGetValue(field.key, out string numberText))
                    {
                        numberText = ResolveDefaultValue(field);
                    }

                    bool parsedNumber = float.TryParse(numberText, NumberStyles.Float, CultureInfo.InvariantCulture, out float currentNumber)
                        || float.TryParse(numberText, out currentNumber);
                    if (!parsedNumber)
                    {
                        string defaultText = ResolveDefaultValue(field);
                        parsedNumber = float.TryParse(defaultText, NumberStyles.Float, CultureInfo.InvariantCulture, out currentNumber)
                            || float.TryParse(defaultText, out currentNumber);
                    }

                    if (!parsedNumber)
                    {
                        currentNumber = Mathf.Clamp(0f, field.minValue, field.maxValue);
                    }

                    if (float.IsNaN(field.minValue)
                        || float.IsInfinity(field.minValue)
                        || float.IsNaN(field.maxValue)
                        || float.IsInfinity(field.maxValue)
                        || field.maxValue <= field.minValue)
                    {
                        textValues[field.key] = DrawStyledTextField(valueRect, numberText, "MEXY_DroneEditor_NumberFallbackInput_" + field.key);
                        break;
                    }

                    currentNumber = SnapFieldNumberToStep(field, currentNumber);
                    float inputWidth = Mathf.Clamp(valueRect.width * 0.34f, 54f, 86f);
                    float sliderWidth = Mathf.Max(24f, valueRect.width - inputWidth - 6f);
                    Rect inputRect = new(valueRect.x, valueRect.y, inputWidth, valueRect.height);
                    Rect sliderRect = new(inputRect.xMax + 6f, valueRect.y + 1f, sliderWidth, 24f);
                    string inputControlName = "MEXY_DroneEditor_NumberInput_" + field.key;
                    const float sliderTrackInset = 10f;
                    Rect trackRect = new(sliderRect.x + sliderTrackInset, sliderRect.center.y - 3f, sliderRect.width - sliderTrackInset * 2f, 6f);
                    float sliderValue = currentNumber;
                    Event evt = Event.current;
                    bool sliderActive = string.Equals(activeNumericSliderKey, field.key, StringComparison.OrdinalIgnoreCase);
                    if (evt != null)
                    {
                        if (evt.type == EventType.MouseDown && evt.button == 0 && sliderRect.Contains(evt.mousePosition))
                        {
                            activeNumericSliderKey = field.key;
                            float t = Mathf.Clamp01((evt.mousePosition.x - trackRect.x) / Mathf.Max(1f, trackRect.width));
                            sliderValue = SnapFieldNumberToStep(field, Mathf.Lerp(field.minValue, field.maxValue, t));
                            evt.Use();
                        }
                        else if (evt.type == EventType.MouseDrag && evt.button == 0 && sliderActive)
                        {
                            float t = Mathf.Clamp01((evt.mousePosition.x - trackRect.x) / Mathf.Max(1f, trackRect.width));
                            sliderValue = SnapFieldNumberToStep(field, Mathf.Lerp(field.minValue, field.maxValue, t));
                            evt.Use();
                        }
                        else if (evt.type == EventType.MouseUp && evt.button == 0 && sliderActive)
                        {
                            activeNumericSliderKey = null;
                            evt.Use();
                        }
                    }

                    float visualValue = SnapFieldNumberToStep(field, sliderValue);
                    float sliderT = Mathf.InverseLerp(field.minValue, field.maxValue, visualValue);
                    Widgets.DrawRectFast(trackRect, ColorScrollTrackFill);
                    float thumbW = 10f;
                    Rect thumbRect = new(
                        Mathf.Lerp(trackRect.x, trackRect.xMax, sliderT) - thumbW * 0.5f,
                        sliderRect.center.y - 8f,
                        thumbW,
                        16f
                    );
                    float filledWidth = Mathf.Max(0f, thumbRect.x - trackRect.x);
                    if (filledWidth > 0f)
                    {
                        Widgets.DrawRectFast(new Rect(trackRect.x, trackRect.y, filledWidth, trackRect.height), ColorScrollThumbFill);
                    }

                    DrawRectStroke(trackRect, ColorPanelBorder, 2f);
                    Widgets.DrawRectFast(thumbRect, ColorScrollThumbFill);
                    DrawRectStroke(thumbRect, ColorHeaderAccent, 2f);
                    if (!Mathf.Approximately(sliderValue, currentNumber))
                    {
                        numberText = field.fieldType == DroneTacticEditorFieldType.Int
                            ? Mathf.RoundToInt(visualValue).ToString()
                            : visualValue.ToString("0.###", CultureInfo.InvariantCulture);
                    }

                    numberText = DrawStyledTextField(inputRect, numberText, inputControlName);
                    if (!string.Equals(GUI.GetNameOfFocusedControl(), inputControlName, StringComparison.Ordinal))
                    {
                        bool parsedFinal = float.TryParse(numberText, NumberStyles.Float, CultureInfo.InvariantCulture, out float finalNumber)
                            || float.TryParse(numberText, out finalNumber);
                        if (!parsedFinal)
                        {
                            string defaultText = ResolveDefaultValue(field);
                            parsedFinal = float.TryParse(defaultText, NumberStyles.Float, CultureInfo.InvariantCulture, out finalNumber)
                                || float.TryParse(defaultText, out finalNumber);
                        }

                        if (!parsedFinal)
                        {
                            finalNumber = field.minValue;
                        }

                        finalNumber = SnapFieldNumberToStep(field, finalNumber);
                        numberText = field.fieldType == DroneTacticEditorFieldType.Int
                            ? Mathf.RoundToInt(finalNumber).ToString()
                            : finalNumber.ToString("0.###", CultureInfo.InvariantCulture);
                    }

                    textValues[field.key] = numberText;

                    break;
                default:
                    if (!textValues.TryGetValue(field.key, out string text))
                    {
                        text = ResolveDefaultValue(field);
                    }

                    textValues[field.key] = DrawStyledTextField(valueRect, text, "MEXY_DroneEditor_TextInput_" + field.key);
                    break;
            }

            if (showPowerCostMultiplier)
            {
                string currentPowerValue = GetCurrentFieldValue(field);
                float rawMultiplier = ResolveFieldPowerCostMultiplier(field, currentPowerValue);
                float adjustedMultiplier = ResolveAdjustedFieldPowerCostMultiplier(field, currentPowerValue);
                string multiplierText = (adjustedMultiplier * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
                if (!Mathf.Approximately(adjustedMultiplier, rawMultiplier))
                {
                    multiplierText += " ("
                        + (rawMultiplier * 100f).ToString("0.#", CultureInfo.InvariantCulture)
                        + "%)";
                }

                TextAnchor prevAnchor = Text.Anchor;
                Color prevColor = GUI.color;
                bool prevWordWrap = Text.WordWrap;
                Text.WordWrap = false;
                Text.Anchor = TextAnchor.MiddleRight;
                GUI.color = ResolveFieldPowerCostColor(field, currentPowerValue);
                Widgets.Label(multiplierRect, multiplierText);
                Text.WordWrap = prevWordWrap;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }

            if (DrawStyledButton(resetRect, "R"))
            {
                SetFieldValue(field, ResolveFieldDefaultValue(field));
                activeNumericSliderKey = null;
            }
        }

        private void OpenEnumMenu(DroneTacticEditorFieldDef field, string currentValue)
        {
            Type enumType = ResolveEnumType(field);
            if (enumType == null || !enumType.IsEnum)
            {
                Messages.Message("MEXY_DroneEditor_MessagePrefix".Translate("MEXY_DroneEditor_EnumTypeMissing".Translate(field.key)), MessageTypeDefOf.RejectInput, false);
                return;
            }

            Array values = Enum.GetValues(enumType);
            List<FloatMenuOption> options = new(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                string value = values.GetValue(i).ToString();
                options.Add(new FloatMenuOption(value, () => enumValues[field.key] = value));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static Type ResolveEnumType(DroneTacticEditorFieldDef field)
        {
            if (field.enumTypeName.NullOrEmpty())
            {
                return null;
            }

            Type enumType = GenTypes.GetTypeInAnyAssembly(field.enumTypeName);
            if (enumType != null)
            {
                return enumType;
            }

            return Type.GetType(field.enumTypeName, throwOnError: false);
        }

        private static float SnapFieldNumberToStep(DroneTacticEditorFieldDef field, float value)
        {
            if (field == null)
            {
                return value;
            }

            bool hasValidRange = !float.IsNaN(field.minValue)
                && !float.IsInfinity(field.minValue)
                && !float.IsNaN(field.maxValue)
                && !float.IsInfinity(field.maxValue)
                && field.maxValue > field.minValue;
            float result = hasValidRange ? Mathf.Clamp(value, field.minValue, field.maxValue) : value;
            if (hasValidRange
                && field.stepValue > 0f
                && !float.IsNaN(field.stepValue)
                && !float.IsInfinity(field.stepValue))
            {
                result = field.minValue + Mathf.Round((result - field.minValue) / field.stepValue) * field.stepValue;
                result = Mathf.Clamp(result, field.minValue, field.maxValue);
            }

            return field.fieldType == DroneTacticEditorFieldType.Int
                ? Mathf.Round(result)
                : result;
        }

        private bool TryBuildDecisionUnitConfig(out DecisionUnitConfig config)
        {
            config = sourceConfig?.Clone() ?? new DecisionUnitConfig
            {
                tacticDef = editorDef.tacticId,
                primaryExecuteModuleId = executeModuleId,
                parameters = new List<DecisionParamEntry>()
            };
            config.tacticDef = editorDef.tacticId;
            config.primaryExecuteModuleId = executeModuleId;
            config.parameters ??= new List<DecisionParamEntry>();
            Dictionary<string, string> fieldValues = new(StringComparer.OrdinalIgnoreCase);

            foreach (DroneTacticEditorFieldDef field in effectiveFields)
            {
                if (field == null || string.IsNullOrWhiteSpace(field.key))
                {
                    continue;
                }

                if (!TryReadFieldValue(field, out string value))
                {
                    return false;
                }

                fieldValues[field.key] = value;
                if (field.isDecisionField)
                {
                    if (!ApplyDecisionField(config, field.key, value))
                    {
                        Messages.Message("MEXY_DroneEditor_MessagePrefix".Translate("MEXY_DroneEditor_InvalidDecisionField".Translate(field.key)), MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                }
                else
                {
                    DecisionParamEntry entry = new()
                    {
                        key = field.key,
                        value = value
                    };
                    bool replaced = false;
                    for (int i = 0; i < config.parameters.Count; i++)
                    {
                        if (!string.Equals(config.parameters[i]?.key, entry.key, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        config.parameters[i] = entry;
                        replaced = true;
                        break;
                    }

                    if (!replaced)
                    {
                        config.parameters.Add(entry);
                    }
                }
            }

            config.executePowerCostMultiplier = ApplyUpgradePowerCostMultiplier(
                ResolveExecutePowerCostMultiplier(effectiveFields, fieldValues),
                ResolveUpgradePowerCostMultiplier()
            );
            DefaultDecisionUnitConfigs.NormalizeDecisionUnitConfig(config, config.editorOrder);
            return true;
        }

        private bool TryReadFieldValue(DroneTacticEditorFieldDef field, out string value)
        {
            value = null;
            switch (field.fieldType)
            {
                case DroneTacticEditorFieldType.Bool:
                    value = boolValues.TryGetValue(field.key, out bool boolValue) && boolValue ? bool.TrueString : bool.FalseString;
                    return true;
                case DroneTacticEditorFieldType.Enum:
                    value = enumValues.TryGetValue(field.key, out string enumValue) ? enumValue : ResolveDefaultValue(field);
                    return !string.IsNullOrWhiteSpace(value);
                case DroneTacticEditorFieldType.Int:
                    if (!textValues.TryGetValue(field.key, out string intText) || !int.TryParse(intText, out int intValue))
                    {
                        Messages.Message("MEXY_DroneEditor_MessagePrefix".Translate("MEXY_DroneEditor_RequiresInteger".Translate(ResolveFieldLabel(field))), MessageTypeDefOf.RejectInput, false);
                        return false;
                    }

                    intValue = Mathf.RoundToInt(SnapFieldNumberToStep(field, intValue));
                    value = intValue.ToString();
                    textValues[field.key] = value;
                    return true;
                case DroneTacticEditorFieldType.Float:
                    if (!textValues.TryGetValue(field.key, out string floatText) || !float.TryParse(floatText, out float floatValue))
                    {
                        Messages.Message("MEXY_DroneEditor_MessagePrefix".Translate("MEXY_DroneEditor_RequiresNumber".Translate(ResolveFieldLabel(field))), MessageTypeDefOf.RejectInput, false);
                        return false;
                    }

                    floatValue = SnapFieldNumberToStep(field, floatValue);
                    value = floatValue.ToString("0.###");
                    textValues[field.key] = value;
                    return true;
                default:
                    value = textValues.TryGetValue(field.key, out string textValue) ? textValue : ResolveDefaultValue(field);
                    return !string.IsNullOrWhiteSpace(value);
            }
        }

        private float ResolveUpgradePowerCostMultiplier()
        {
            return Mathf.Max(0f, draft?.UpgradePowerCostMultiplier ?? 1f);
        }

        private float ResolveAdjustedFieldPowerCostMultiplier(DroneTacticEditorFieldDef field, string currentValue)
        {
            return ApplyUpgradePowerCostMultiplier(
                ResolveFieldPowerCostMultiplier(field, currentValue),
                ResolveUpgradePowerCostMultiplier()
            );
        }

        private static float ApplyUpgradePowerCostMultiplier(float rawMultiplier, float upgradePowerCostMultiplier)
        {
            if (float.IsNaN(rawMultiplier) || float.IsInfinity(rawMultiplier) || rawMultiplier < 0f)
            {
                rawMultiplier = 1f;
            }

            if (float.IsNaN(upgradePowerCostMultiplier)
                || float.IsInfinity(upgradePowerCostMultiplier)
                || upgradePowerCostMultiplier < 0f)
            {
                upgradePowerCostMultiplier = 1f;
            }

            if (rawMultiplier <= 1f)
            {
                return rawMultiplier;
            }

            return Mathf.Max(0f, 1f + (rawMultiplier - 1f) * upgradePowerCostMultiplier);
        }

        private static float ResolveExecutePowerCostMultiplier(
            List<DroneTacticEditorFieldDef> fields,
            IReadOnlyDictionary<string, string> values
        )
        {
            if (fields == null || fields.Count == 0)
            {
                return 1f;
            }

            float result = 1f;
            for (int i = 0; i < fields.Count; i++)
            {
                DroneTacticEditorFieldDef field = fields[i];
                if (field == null || string.IsNullOrWhiteSpace(field.key))
                {
                    continue;
                }

                string currentValue = null;
                values?.TryGetValue(field.key, out currentValue);
                result *= ResolveFieldPowerCostMultiplier(field, currentValue);
            }

            return float.IsNaN(result) || float.IsInfinity(result) || result < 0f ? 1f : result;
        }

        private Color ResolveFieldPowerCostColor(DroneTacticEditorFieldDef field, string currentValue)
        {
            initialFieldValues.TryGetValue(field.key, out string initialValue);
            float currentMultiplier = ResolveAdjustedFieldPowerCostMultiplier(field, currentValue);
            float initialMultiplier = ResolveAdjustedFieldPowerCostMultiplier(field, initialValue);
            if (currentMultiplier > initialMultiplier && !Mathf.Approximately(currentMultiplier, initialMultiplier))
            {
                return ColorChangeDelete;
            }

            if (currentMultiplier < initialMultiplier && !Mathf.Approximately(currentMultiplier, initialMultiplier))
            {
                return ColorChangeAdd;
            }

            float defaultMultiplier = ResolveAdjustedFieldPowerCostMultiplier(field, ResolveDefaultValue(field));
            if (!ValueChangedForPowerColor(field, currentValue, initialValue)
                && !Mathf.Approximately(initialMultiplier, defaultMultiplier))
            {
                return ColorHeaderAccent;
            }

            return ColorHeaderSubtitle;
        }

        private static bool ValueChangedForPowerColor(DroneTacticEditorFieldDef field, string currentValue, string initialValue)
        {
            if (field == null)
            {
                return false;
            }

            switch (field.fieldType)
            {
                case DroneTacticEditorFieldType.Int:
                case DroneTacticEditorFieldType.Float:
                    bool currentParsed = float.TryParse(currentValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float currentNumber)
                        || float.TryParse(currentValue, out currentNumber);
                    bool initialParsed = float.TryParse(initialValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float initialNumber)
                        || float.TryParse(initialValue, out initialNumber);
                    return currentParsed != initialParsed
                        || currentParsed && !Mathf.Approximately(currentNumber, initialNumber);
                case DroneTacticEditorFieldType.Bool:
                case DroneTacticEditorFieldType.Enum:
                    return !string.Equals(currentValue, initialValue, StringComparison.OrdinalIgnoreCase);
                default:
                    return !string.Equals(currentValue, initialValue, StringComparison.Ordinal);
            }
        }

        private static bool FieldHasPowerCostModifier(DroneTacticEditorFieldDef field)
        {
            if (field == null)
            {
                return false;
            }

            float CleanMultiplier(float value, float fallback)
            {
                if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                {
                    return fallback;
                }

                return value;
            }

            float baseline = CleanMultiplier(field.powerCostMultiplier, 1f);
            if (!Mathf.Approximately(baseline, 1f))
            {
                return true;
            }

            if (!field.powerCostLinear)
            {
                return false;
            }

            switch (field.fieldType)
            {
                case DroneTacticEditorFieldType.Int:
                case DroneTacticEditorFieldType.Float:
                    return !Mathf.Approximately(CleanMultiplier(field.powerCostLowerMultiplier, baseline), baseline)
                        || !Mathf.Approximately(CleanMultiplier(field.powerCostUpperMultiplier, baseline), baseline);
                case DroneTacticEditorFieldType.Bool:
                case DroneTacticEditorFieldType.Enum:
                    return !Mathf.Approximately(CleanMultiplier(field.powerCostBoolChangedMultiplier, baseline), baseline);
                default:
                    return false;
            }
        }

        private static float ResolveFieldPowerCostMultiplier(DroneTacticEditorFieldDef field, string currentValue)
        {
            float CleanMultiplier(float value, float fallback)
            {
                if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                {
                    return fallback;
                }

                return value;
            }

            bool TryParseFloat(string raw, out float value)
            {
                if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                {
                    return true;
                }

                return float.TryParse(raw, out value);
            }

            if (field == null)
            {
                return 1f;
            }

            float baseline = CleanMultiplier(field.powerCostMultiplier, 1f);
            float fieldMultiplier = baseline;
            if (field.powerCostLinear)
            {
                switch (field.fieldType)
                {
                    case DroneTacticEditorFieldType.Int:
                    case DroneTacticEditorFieldType.Float:
                        if (TryParseFloat(currentValue, out float current)
                            && TryParseFloat(ResolveDefaultValue(field), out float defaultValue))
                        {
                            if (current < defaultValue && !Mathf.Approximately(defaultValue, field.minValue))
                            {
                                float t = Mathf.InverseLerp(defaultValue, field.minValue, current);
                                fieldMultiplier = Mathf.Lerp(
                                    baseline,
                                    CleanMultiplier(field.powerCostLowerMultiplier, baseline),
                                    t
                                );
                            }
                            else if (current > defaultValue && !Mathf.Approximately(defaultValue, field.maxValue))
                            {
                                float t = Mathf.InverseLerp(defaultValue, field.maxValue, current);
                                fieldMultiplier = Mathf.Lerp(
                                    baseline,
                                    CleanMultiplier(field.powerCostUpperMultiplier, baseline),
                                    t
                                );
                            }
                        }

                        break;
                    case DroneTacticEditorFieldType.Bool:
                        bool defaultBool = string.Equals(
                            ResolveDefaultValue(field),
                            bool.TrueString,
                            StringComparison.OrdinalIgnoreCase
                        );
                        bool currentBool = string.Equals(
                            currentValue,
                            bool.TrueString,
                            StringComparison.OrdinalIgnoreCase
                        );
                        fieldMultiplier = currentBool == defaultBool
                            ? baseline
                            : CleanMultiplier(field.powerCostBoolChangedMultiplier, baseline);
                        break;
                    case DroneTacticEditorFieldType.Enum:
                        fieldMultiplier = string.Equals(
                            currentValue,
                            ResolveDefaultValue(field),
                            StringComparison.OrdinalIgnoreCase
                        )
                            ? baseline
                            : CleanMultiplier(field.powerCostBoolChangedMultiplier, baseline);
                        break;
                }
            }

            return CleanMultiplier(fieldMultiplier, baseline);
        }

        private static bool ApplyDecisionField(DecisionUnitConfig config, string key, string value)
        {
            if (!int.TryParse(value, out int parsed))
            {
                return false;
            }

            switch (key)
            {
                case "tier":
                    config.tier = DefaultDecisionUnitConfigs.ClampEditableTier(parsed);
                    return true;
                default:
                    return false;
            }
        }
    }
}
