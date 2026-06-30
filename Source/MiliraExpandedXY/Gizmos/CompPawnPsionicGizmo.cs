// CompPawnPsionicGizmo.cs
// ────────────────────────────────────────────────────────────────────────────────
// 挂载对象：万能灵能调谐器（Psyonic Tuner）本体，而非 Pawn
//
// • 仍然为佩戴该 Tuner 的殖民者提供双行 Panel Gizmo：
//     - 左键 → 阈值滑条 / 模式菜单
//     - 右键 → 启停功能 / Draft 覆盖
// • 自动检测：武器充能、武器模式、护盾充能
// • 悬浮显示 Tooltip
// ────────────────────────────────────────────────────────────────────────────────

using System;
using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using MiliraExpandedXY.Apparels;
using MiliraExpandedXY.Weapons;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY
{
    public interface IMultiModeVerb
    {
        Pawn CasterPawn { get; }
        ThingWithComps EquipmentSource { get; }
        RangeWeaponModesExtension Extension { get; }
        int CurrentModeIndex { get; }
        void SetMode(int index);
    }

    /// <summary>
    /// 挂载在调谐器上的 Gizmo 组件 —— 佩戴者选中时显示面板
    /// </summary>
    public class CompPawnPsionicGizmo : ThingComp, IEquipmentChangeListener
    {
        /*──────── 缓存 ────────*/
        private IMultiModeVerb verbC;
        private int verbLastDetectTick = -1;
        private ShieldCore_Main_CompShield shieldC;
        private int shieldLastDetectTick = -1;

        /*──────── 便捷引用 ────────*/
        private Pawn Pawn => ResolvePawn();

        private PsyonicTuner_Main_ThingComp Tuner => parent.GetComp<PsyonicTuner_Main_ThingComp>();

        private ShieldCore_Main_CompShield Shield
        {
            get
            {
                int curTick = Find.TickManager.TicksGame;
                if (curTick - shieldLastDetectTick > 480)
                {
                    shieldC = PawnCompCacheUtil.GetEquipmentCacheComp(Pawn, ref shieldC);
                    shieldLastDetectTick = curTick;
                }
                return shieldC;
            }
        }

        private IMultiModeVerb Verb
        {
            get
            {
                if (Pawn == null)
                    return null;
                if (
                    verbC != null
                    && verbC.CasterPawn == Pawn
                    && Pawn.equipment?.Primary == verbC.EquipmentSource
                )
                {
                    return verbC;
                }
                int curTick = Find.TickManager.TicksGame;
                if (verbC == null || curTick - verbLastDetectTick > 480)
                {
                    verbLastDetectTick = curTick;
                    verbC = Pawn
                        .equipment?.AllEquipmentVerbs.OfType<IMultiModeVerb>()
                        .FirstOrDefault(v =>
                            v.Extension.modes.Count > 0
                            && Pawn.equipment.Primary == v.EquipmentSource
                        );
                }
                return verbC;
            }
        }

        public void Notify_EquipmentChanged(Pawn pawn)
        {
            shieldC = null;
            shieldLastDetectTick = -1;
            verbC = null;
            verbLastDetectTick = -1;
        }

        /*──────── Gizmo Main ────────*/
        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            // 只有当佩戴者存在且为玩家派系时才显示
            if (Pawn == null || Pawn.Faction != Faction.OfPlayer)
                yield break;
            if (Tuner == null) // 理论上同一父物体必定存在
                yield break;
            var shield = Shield;
            var verb = Verb;

            bool hasWCharge =
                Pawn.equipment?.Primary is ThingWithComps w
                && w.GetComp<CompWeaponCharge>() != null;
            bool hasWMode = verb != null;
            bool hasSCharge = shield != null;

            // 主面板
            yield return new Gizmo_Panel(
                Tuner,
                shield,
                verb,
                hasWCharge,
                hasWMode,
                hasSCharge,
                Pawn
            );

            //if current game is god mode, add, otherwise return
            if (!(Prefs.DevMode && DebugSettings.godMode))
                yield break;
            /*──────────────── 调试按钮 ────────────────*/
            yield return new Command_Action
            {
                defaultLabel = "+100",
                defaultDesc = "Add 100 charge to Psy-Tuner",
                icon = null,
                action = () =>
                {
                    Tuner.Charge = Mathf.Clamp(Tuner.Charge + 100f, 0f, Tuner.MaxCharge);
                },
            };
            yield return new Command_Action
            {
                defaultLabel = "-100",
                defaultDesc = "Remove 100 charge from Psy-Tuner",
                icon = null,
                action = () =>
                {
                    Tuner.Charge = Mathf.Clamp(Tuner.Charge - 100f, 0f, Tuner.MaxCharge);
                },
            };
            yield return new Command_Action
            {
                defaultLabel = "Max Tuning Level",
                defaultDesc = "Set Psy-Tuner to max tuning level",
                icon = null,
                action = () =>
                {
                    Tuner.wearedTicks = Tuner.maxLevelTicks;
                    Messages.Message(
                        "PsyonicTuner set to max tuning level.",
                        MessageTypeDefOf.PositiveEvent
                    );
                },
            };
            yield return new Command_Action
            {
                defaultLabel = "Reset Tuning Level",
                defaultDesc = "Reset Psy-Tuner tuning level to 0",
                icon = null,
                action = () =>
                {
                    Tuner.wearedTicks = 0;
                    Messages.Message(
                        "PsyonicTuner reset tuning level.",
                        MessageTypeDefOf.PositiveEvent
                    );
                },
            };
        }

        /*──────── Util ────────*/
        private Pawn ResolvePawn() =>
            parent switch
            {
                Apparel ap => ap.Wearer,
                ThingWithComps twc when twc.ParentHolder is Pawn_EquipmentTracker et => et.pawn,
                _ => null,
            };

        /*════════════════════════════════ Panel Gizmo ═════════════════════════════*/

        [StaticConstructorOnStartup]
        private class Gizmo_Panel : Gizmo
        {
            /*── 视觉常量 ──*/
            private const float CellW = 100f,
                CellH = 30f;
            private const float SpX = 10f,
                SpY = 6f;
            private const float IconW = 28f,
                IconH = 28f;
            private static readonly Color PressedColor = new(0.72f, 0.95f, 1f);
            private static readonly Color ColorPanelBorder = new(51f / 255f, 65f / 255f, 85f / 255f, 0.55f);
            private static readonly Color ColorPanelFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.72f);
            private static readonly Color ColorToolbarFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.55f);
            private static readonly Color ColorDisabledFill = new(15f / 255f, 23f / 255f, 42f / 255f, 0.55f);
            private static readonly Color ColorBorderHover = new(31f / 255f, 190f / 255f, 214f / 255f, 0.5f);
            private static readonly Color ColorCornerTrim = new(31f / 255f, 190f / 255f, 214f / 255f, 0.6f);
            private static readonly Color ColorHeaderAccent = new(34f / 255f, 211f / 255f, 238f / 255f, 1f);
            private static readonly Color ColorSelectedFill = new(34f / 255f, 211f / 255f, 238f / 255f, 0.2f);
            private static readonly Color ColorPressedFill = new(34f / 255f, 211f / 255f, 238f / 255f, 0.28f);
            private static readonly Texture2D ChargeFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.35f, 0.35f, 0.20f));
            private static readonly Texture2D SecondaryFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(31f / 255f, 190f / 255f, 214f / 255f, 0.55f));
            private static readonly Texture2D EmptyBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.9f));

            /*── 引用 / 状态 ──*/
            private readonly PsyonicTuner_Main_ThingComp tuner;
            private readonly ShieldCore_Main_CompShield shield;
            private readonly IMultiModeVerb verb;
            private readonly bool wCharge,
                wMode,
                sCharge;
            private readonly Pawn pawn;

            public Gizmo_Panel(
                PsyonicTuner_Main_ThingComp t,
                ShieldCore_Main_CompShield sc,
                IMultiModeVerb v,
                bool wc,
                bool wm,
                bool scg,
                Pawn pawn
            )
            {
                tuner = t;
                shield = sc;
                verb = v;
                wCharge = wc;
                wMode = wm;
                sCharge = scg;
                this.pawn = pawn;
                Order = -9999f;
            }

            private int ColCnt => 2 + ((wCharge || wMode) ? 1 : 0) + (sCharge ? 1 : 0);

            private string ShieldState =>
                shield.boostDuration > 0 ? "MEXY_PsiTuner_Term_Boosting".Translate()
                : shield.boostCooldown > 0 ? "MEXY_PsiTuner_Term_Cooldown".Translate()
                : "MEXY_PsiTuner_Term_Ready".Translate();

            public override float GetWidth(float _) => CellW * ColCnt + SpX * (ColCnt + 1);

            public override GizmoResult GizmoOnGUI(Vector2 top, float _, GizmoRenderParms __)
            {
                Rect panel = new(top.x, top.y, GetWidth(0), CellH * 2 + SpY * 3);
                DrawCodexFrame(panel, ColorPanelFill, ColorPanelBorder, ColorCornerTrim, 14f, 2f);

                int col = 0;

                /*──────── 列 0：调谐器&护盾充能条 ────────*/
                DrawBar(
                    panel,
                    col,
                    0,
                    tuner.Charge,
                    tuner.MaxCharge,
                    "PsyTuner",
                    "MEXY_PsiTuner_ChargeBar_Des",
                    ChargeFillTex,
                    false,
                    "MEXY_PsiTuner_Term_Cooldown",
                    "MEXY_PsyonicTuner".Translate(),
                    "MEXY_PsiTuner_Term_Charge".Translate(),
                    tuner.ChargeRate.ToString("0.#####")
                );
                if (sCharge)
                    DrawBar(
                        panel,
                        col,
                        1,
                        shield.Energy * 100f,
                        shield.EnergyMax * 100f,
                        "ShieldCore",
                        "MEXY_PsiTuner_ChargeBar_Des",
                        SecondaryFillTex,
                        shield.ShieldState != RimWorld.ShieldState.Active,
                        "MEXY_PsiTuner_Term_Cooldown",
                        "MEXY_SmartShieldCore".Translate(),
                        "MEXY_PsiTuner_Term_Charge".Translate(),
                        (shield.EnergyGainPerTick * 60f * 100).ToString("0.#####")
                    );
                col++;

                /*──────── 列 1：Psyfocus & Entropy ────────*/
                DrawCfg(
                    panel,
                    col,
                    0,
                    "Psyfocus",
                    "Psyfocus",
                    "MEXY_PsiTuner_ThresHold_Des",
                    () => tuner.regenThreshold,
                    v => tuner.regenThreshold = v,
                    () => tuner.enableRegen,
                    b => tuner.enableRegen = b,
                    "Psyfocus".Translate(),
                    "MEXY_PsiTuner_Term_Restore".Translate(),
                    tuner.Props.ratioPsyfocus.ToString("0.#####"),
                    "MEXY_PsiTuner_Term_Lower".Translate(),
                    tuner.regenThreshold.ToString("P1")
                );

                DrawCfg(
                    panel,
                    col,
                    1,
                    "Entropy",
                    "PsychicEntropy",
                    "MEXY_PsiTuner_ThresHold_Des",
                    () => tuner.entropyThreshold,
                    v => tuner.entropyThreshold = v,
                    () => tuner.enableEntropy,
                    b => tuner.enableEntropy = b,
                    "PsychicEntropy".Translate(),
                    "MEXY_PsiTuner_Term_Cleanse".Translate(),
                    tuner.Props.ratioEntropy.ToString("0.#####"),
                    "MEXY_PsiTuner_Term_Greater".Translate(),
                    tuner.entropyThreshold.ToString("P1")
                );
                col++;

                /*──────── 列 2：武器 ────────*/
                if (wCharge || wMode)
                {
                    if (wCharge)
                        DrawCfg(
                            panel,
                            col,
                            0,
                            "WeaponCharge",
                            "MEXY_WeaponCharge",
                            "MEXY_PsiTuner_ThresHold_Des",
                            () => tuner.weaponThreshold,
                            v => tuner.weaponThreshold = v,
                            () => tuner.enableWeapon,
                            b => tuner.enableWeapon = b,
                            "MEXY_WeaponCharge".Translate(),
                            "MEXY_PsiTuner_Term_Restore".Translate(),
                            tuner.weaponChargeRatioForDisplay.ToString("0.##"),
                            "MEXY_PsiTuner_Term_Lower".Translate(),
                            tuner.weaponThreshold.ToString("P1")
                        );
                    if (wMode && pawn.Drafted)
                        DrawMode(panel, col, 1, "WeaponMode", "MEXY_WeaponMode_Des");
                    col++;
                }

                /*──────── 列 3：护盾 ────────*/
                if (sCharge)
                {
                    DrawCfg(
                        panel,
                        col,
                        0,
                        "ShieldCharge",
                        "ShieldEnergy",
                        "MEXY_PsiTuner_ThresHold_Des",
                        () => tuner.shieldThreshold,
                        v => tuner.shieldThreshold = v,
                        () => tuner.enableShield,
                        b => tuner.enableShield = b,
                        "ShieldEnergy".Translate(),
                        "MEXY_PsiTuner_Term_Restore".Translate(),
                        (tuner.Props.ratioShield * 100).ToString("0.#####"),
                        "MEXY_PsiTuner_Term_Lower".Translate(),
                        tuner.shieldThreshold.ToString("P1")
                    );

                    if (pawn.Drafted)
                    {
                        string secondsText =
                            (shield.boostDuration / 60).ToString("F0")
                            + "MEXY_PsiTuner_Term_Seconds".Translate();
                        string displayText = shield.neuroLinked
                            ? $"{"MEXY_PsiTuner_Term_NeuroLink".Translate()}({secondsText})"
                            : secondsText;
                        DrawShieldBoostMode(
                            panel,
                            col,
                            1,
                            ShieldState,
                            displayText,
                            (shield.boostCooldown / 60).ToString("F0"),
                            (shield.Props.boostDurationTicks / 60).ToString("F0"),
                            (shield.Props.boostCooldownTicks / 60).ToString("F0")
                        );
                    }
                }

                return new GizmoResult(GizmoState.Clear);
            }

            /*──────── 元素绘制 ────────*/

            private string shieldState
            {
                get
                {
                    if (shield.boostDuration > 0)
                        return "MEXY_PsiTuner_Term_Boosting".Translate();
                    if (shield.boostCooldown > 0)
                        return "MEXY_PsiTuner_Term_Cooldown".Translate();
                    return "MEXY_PsiTuner_Term_Ready".Translate();
                }
            }

            private void DrawBar(
                Rect pan,
                int c,
                int r,
                float cur,
                float max,
                string iconKey,
                string descKey,
                Texture2D fillTex,
                bool disable,
                string disableString,
                params object[] descArgs
            )
            {
                Rect cell = Cell(pan, c, r);
                Widgets.DrawRectFast(cell, disable ? ColorDisabledFill : ColorToolbarFill);
                Widgets.FillableBar(
                    cell.ContractedBy(1f),
                    max > 0f ? Mathf.Clamp01(cur / max) : 0f,
                    fillTex,
                    EmptyBarTex,
                    doBorder: false
                );
                // 图标
                var ico = ContentFinder<Texture2D>.Get(
                    $"MiliraExpandedXY/UI/Widgets/{iconKey}",
                    false
                );
                if (ico != null)
                    GUI.DrawTexture(
                        new Rect(cell.x + 1f, cell.y + (CellH - IconH) / 2f, IconW, IconH),
                        ico
                    );

                // 数值
                using (var tb = new TextBlock(TextAnchor.MiddleRight, GameFont.Tiny))
                {
                    Rect actualCell = new(cell.x - 6f, cell.y, cell.width, cell.height);
                    if (disable)
                        Widgets.Label(actualCell, disableString.Translate());
                    else
                        Widgets.Label(actualCell, $"{cur:F0}/{max:F0}");
                }
                if (Mouse.IsOver(cell))
                {
                    TaggedString desc = TranslatorFormattedStringExtensions.Translate(
                        descKey,
                        descArgs.Select(arg => arg.Named("arg")).ToArray()
                    );
                    TooltipHandler.TipRegion(cell, desc);
                }
            }

            private void DrawCfg(
                Rect pan,
                int c,
                int r,
                string iconKey,
                string labelKey,
                string descKey,
                Func<float> getV,
                Action<float> setV,
                Func<bool> getO,
                Action<bool> setO,
                params object[] descArgs
            )
            {
                Rect cell = Cell(pan, c, r);

                bool clicked;
                clicked = HandleInteraction(
                    cell,
                    out bool hover,
                    out bool pressed,
                    out bool rightClick
                );

                // 视觉
                bool enabled = getO();
                DrawCodexFrame(
                    cell,
                    pressed ? ColorPressedFill : enabled ? ColorSelectedFill : ColorToolbarFill,
                    hover ? ColorBorderHover : ColorPanelBorder,
                    enabled ? ColorHeaderAccent : ColorCornerTrim,
                    8f,
                    2f
                );
                if (pressed)
                    GUI.color = PressedColor;

                // 图标
                var ico = ContentFinder<Texture2D>.Get(
                    $"MiliraExpandedXY/UI/Widgets/{iconKey}",
                    false
                );
                if (ico != null)
                    GUI.DrawTexture(
                        new Rect(cell.x + 3f, cell.y + (CellH - IconH) / 2f, IconW, IconH),
                        ico
                    );

                using (var tb = new TextBlock(TextAnchor.MiddleRight))
                {
                    Rect actualCell = new(cell.x - 3f, cell.y, cell.width, cell.height);
                    Widgets.Label(actualCell, $"{getV() * 100f:F0}%");
                }

                var chk = getO() ? Widgets.CheckboxOnTex : Widgets.CheckboxOffTex;
                GUI.DrawTexture(
                    new Rect(cell.x + 3f + IconW + 6f, cell.y + (CellH - 18f) / 2f, 18f, 18f),
                    chk
                );

                GUI.color = Color.white;
                if (hover)
                {
                    TaggedString desc = TranslatorFormattedStringExtensions.Translate(
                        descKey,
                        descArgs.Select(arg => arg.Named("arg")).ToArray()
                    );
                    TooltipHandler.TipRegion(cell, desc);
                }

                if (clicked)
                {
                    if (rightClick)
                        setO(!getO());
                    else
                        OpenSlider(labelKey.Translate(), getV(), setV);
                }
            }

            private void DrawMode(Rect pan, int c, int r, string iconKey, string descKey)
            {
                Rect cell = Cell(pan, c, r);

                bool hover,
                    pressed,
                    rightClick,
                    clicked;
                clicked = HandleInteraction(cell, out hover, out pressed, out rightClick);

                DrawCodexFrame(
                    cell,
                    pressed ? ColorPressedFill : ColorToolbarFill,
                    hover ? ColorBorderHover : ColorPanelBorder,
                    ColorCornerTrim,
                    8f,
                    2f
                );
                if (pressed)
                    GUI.color = PressedColor;

                var ico = ContentFinder<Texture2D>.Get(
                    $"MiliraExpandedXY/UI/Widgets/{iconKey}",
                    false
                );
                if (ico != null)
                    GUI.DrawTexture(
                        new Rect(cell.x + 3f, cell.y + (CellH - IconH) / 2f, IconW, IconH),
                        ico
                    );

                using (var tb = new TextBlock(TextAnchor.MiddleRight))
                {
                    Rect actualCell = new(cell.x - 6f, cell.y, cell.width, cell.height);
                    Widgets.Label(
                        actualCell,
                        verb.Extension.modes[verb.CurrentModeIndex].Tag.Translate()
                    );
                }

                GUI.color = Color.white;

                if (hover)
                {
                    TooltipHandler.TipRegion(cell, descKey.Translate());
                }

                if (clicked && !rightClick)
                {
                    var opts = verb
                        .Extension.modes.Select(
                            (m, i) =>
                                new FloatMenuOption(
                                    $"{m.Label.Translate()}[{m.Tag.Translate()}]",
                                    () => verb.SetMode(i)
                                )
                        )
                        .ToList();
                    Find.WindowStack.Add(new FloatMenu(opts));
                }
            }

            private void DrawPlaceholder(Rect pan, int c, int r, string txt)
            {
                Rect cell = Cell(pan, c, r);
                bool hover = Mouse.IsOver(cell);
                DrawCodexFrame(
                    cell,
                    ColorToolbarFill,
                    hover ? ColorBorderHover : ColorPanelBorder,
                    ColorCornerTrim,
                    8f,
                    2f
                );
                Widgets.Label(cell, txt);
            }

            private const int IdShieldBoostTip = 0x57E8A32;

            private static bool HandleInteraction(
                Rect cell,
                out bool isHover,
                out bool isPressed,
                out bool isRightClick
            )
            {
                Event e = Event.current;

                // 鼠标悬浮
                isHover = Mouse.IsOver(cell);

                // 按住灰暗：只要任何主键还在按下，且光标此时在区域内
                bool anyMouseDown = Input.GetMouseButton(0) || Input.GetMouseButton(1);
                isPressed = anyMouseDown && isHover;

                // 默认不是右键
                isRightClick = false;

                // MouseUp 触发一次点击：只在松手时且光标仍在 cell 内
                if (e.type == EventType.MouseUp && cell.Contains(e.mousePosition))
                {
                    e.Use();
                    isRightClick = e.button == 1;
                    return true;
                }

                return false;
            }

            private void DrawShieldBoostMode(Rect pan, int c, int r, params object[] descArgs)
            {
                Rect cell = Cell(pan, c, r);

                /*── 交互检测 ───────────────────────*/
                bool hover,
                    pressed,
                    rightClick,
                    clicked;
                clicked = HandleInteraction(cell, out hover, out pressed, out rightClick);

                /*── 状态判定 ───────────────────────*/
                bool canBoost = shield.boostCooldown <= 1; // ≤1 Tick 视为“冷却完毕”
                string iconKey =
                    canBoost ? "ShieldCore"
                    : shield.boostDuration > 0 ? "ShieldOverdrive"
                    : "ShieldCoreOutage";

                /*── 视觉 ───────────────────────────*/
                DrawCodexFrame(
                    cell,
                    !canBoost ? ColorDisabledFill
                    : pressed ? ColorPressedFill
                    : ColorToolbarFill,
                    canBoost && hover ? ColorBorderHover : ColorPanelBorder,
                    canBoost ? ColorCornerTrim : ColorPanelBorder,
                    8f,
                    2f
                );
                if (canBoost && pressed)
                    GUI.color = PressedColor;

                // 图标
                var ico = ContentFinder<Texture2D>.Get(
                    $"MiliraExpandedXY/UI/Widgets/{iconKey}",
                    false
                );
                if (ico != null)
                    GUI.DrawTexture(
                        new Rect(cell.x + 3f, cell.y + (CellH - IconH) / 2f, IconW, IconH),
                        ico
                    );

                // 若在冷却 → 显示剩余秒数
                int secs = Mathf.CeilToInt(shield.boostCooldown / 60f); // 60 Tick ≈ 1 s
                using var _ = new TextBlock(TextAnchor.MiddleRight, GameFont.Tiny);
                Widgets.Label(new Rect(cell.x - 6f, cell.y, cell.width, cell.height), shieldState);

                GUI.color = Color.white;

                if (hover)
                {
                    TooltipHandler.TipRegion(
                        cell,
                        () =>
                            TranslatorFormattedStringExtensions.Translate(
                                "MEXY_PsiTuner_ShieldBoost_Des",
                                descArgs.Select(arg => arg.Named("arg")).ToArray()
                            ),
                        IdShieldBoostTip
                    ); // 固定 ID，文字变也不重置计时器
                }

                /*── 点击逻辑 ───────────────────────*/
                if (clicked && !rightClick && canBoost)
                {
                    var opts = new List<FloatMenuOption>
                    {
                        // ① 基础 Boost
                        new FloatMenuOption(
                            "MEXY_ShieldBoost_Normal".Translate(),
                            () =>
                            {
                                shield.boostDuration = shield.Props.boostDurationTicks;
                                shield.boostCooldown = shield.Props.boostCooldownTicks;
                                shield.RefillToFull();
                                Defof_MEXY.MEXY_ShieldCore_ChargeUp.PlayOneShotOnCamera();
                            }
                        ),
                    };

                    // ② Overcharge（仅当 Hediff 定义存在）
                    if (shield.Props.shieldBoostHediff != null)
                    {
                        opts.Add(
                            new FloatMenuOption(
                                "MEXY_ShieldBoost_Overcharge".Translate(),
                                () =>
                                {
                                    shield.boostDuration = shield.Props.boostDurationTicks;
                                    shield.boostCooldown = shield.Props.boostCooldownTicks * 2;
                                    shield.RefillToFull();

                                    // 给穿戴者施加 Hediff
                                    Pawn wearer = (
                                        shield.parent.ParentHolder as Pawn_ApparelTracker
                                    )?.pawn;
                                    wearer?.health.AddHediff(shield.Props.shieldBoostHediff);
                                    shield.neuroLinked = true;
                                    Defof_MEXY.MEXY_ShieldCore_ChargeUp.PlayOneShotOnCamera();
                                }
                            )
                        );
                    }

                    Find.WindowStack.Add(new FloatMenu(opts));
                }
            }

            private Rect Cell(Rect pan, int c, int r) =>
                new Rect(
                    pan.x + SpX + c * (CellW + SpX),
                    pan.y + SpY + r * (CellH + SpY),
                    CellW,
                    CellH
                );

            private static void DrawCodexFrame(
                Rect rect,
                Color fill,
                Color border,
                Color corner,
                float cornerLength,
                float cornerThickness
            )
            {
                CodexUIUtility.DrawCodexFrame(rect, fill, border, corner, cornerLength, cornerThickness);
            }

            private void OpenSlider(string title, float cur, System.Action<float> cb) =>
                Find.WindowStack.Add(new SliderWin(title, cur, cb));

            private class SliderWin : Window
            {
                private readonly string title;
                private float val;
                private readonly Action<float> cb;

                public SliderWin(string t, float v, System.Action<float> c)
                {
                    title = t;
                    val = v;
                    cb = c;
                    forcePause = true;
                    absorbInputAroundWindow = true;
                    closeOnClickedOutside = true;
                }

                public override Vector2 InitialSize => new(300, 150);

                public override void DoWindowContents(Rect r)
                {
                    Widgets.Label(new Rect(r.x, r.y, r.width, 25), title);
                    val = Widgets.HorizontalSlider(
                        new Rect(r.x + 10, r.y + 35, r.width - 20, 25),
                        val,
                        0,
                        1,
                        true,
                        $"{val * 100f:F1}%"
                    );
                    if (
                        Widgets.ButtonText(
                            new Rect(r.x + (r.width - 100) / 2, r.y + r.height - 40, 100, 30),
                            "OK"
                        )
                    )
                    {
                        cb(val);
                        Close();
                        Close();
                    }
                }
            }
        }
    }

    /*──────── Text Block Utility ────────*/
    internal readonly ref struct TextBlock
    {
        private readonly TextAnchor prevAnchor;
        private readonly GameFont prevFont;

        public TextBlock(TextAnchor a, GameFont f = GameFont.Small)
        {
            prevAnchor = Text.Anchor;
            prevFont = Text.Font;
            Text.Anchor = a;
            Text.Font = f;
        }

        public void Dispose()
        {
            Text.Anchor = prevAnchor;
            Text.Font = prevFont;
        }
    }
}
