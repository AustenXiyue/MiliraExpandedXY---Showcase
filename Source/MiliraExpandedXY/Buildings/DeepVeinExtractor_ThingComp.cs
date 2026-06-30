using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Buildings;

public class DeepVeinExtractor_ThingComp : ThingComp
{
    private const float TicksPerDay = GenDate.TicksPerDay;

    private float outputProgress;
    private string selectedOreDefName;
    private Graphic runningGraphic;

    private static List<ThingDef> cachedDeepResources;

    private CompPowerTrader PowerComp => parent.GetComp<CompPowerTrader>();
    private CompFlickable FlickComp => parent.GetComp<CompFlickable>();
    public CompProperties_DeepVeinExtractor Props => (CompProperties_DeepVeinExtractor)props;
    public float ProgressPercent => Mathf.Clamp01(outputProgress);
    public MapComponent_DeepVeinReserve ReserveComp => parent.MapHeld?.GetComponent<MapComponent_DeepVeinReserve>();

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        if (!string.IsNullOrEmpty(Props.runningTexPath))
        {
            runningGraphic = GraphicDatabase.Get<Graphic_Single>(
                Props.runningTexPath,
                ShaderDatabase.CutoutComplex,
                parent.def.graphicData.drawSize,
                Color.white);
        }
    }

    public override void CompTick()
    {
        base.CompTick();
        UpdatePowerConsumption();
        if (!CanProduceNow())
        {
            return;
        }

        ThingDef targetOre = CurrentTargetOre;
        if (targetOre == null)
        {
            return;
        }

        outputProgress += Props.outputPortionsPerDay / TicksPerDay;
        int completed = Mathf.FloorToInt(outputProgress);
        if (completed <= 0)
        {
            return;
        }

        outputProgress -= completed;
        for (int i = 0; i < completed; i++)
        {
            TryProducePortion(targetOre);
        }
    }

    public override void PostDraw()
    {
        base.PostDraw();
        if (CanProduceNow() && runningGraphic != null)
        {
            Vector3 drawPos = parent.DrawPos;
            drawPos.y = AltitudeLayer.BuildingOnTop.AltitudeFor();
            runningGraphic.Draw(drawPos, parent.Rotation, parent);
        }
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (Gizmo gizmo in base.CompGetGizmosExtra())
        {
            yield return gizmo;
        }

        if (parent.Faction != Faction.OfPlayer)
        {
            yield break;
        }

        yield return new Gizmo_DeepVeinExtractorPanel(this);
    }

    public override string CompInspectStringExtra()
    {
        ThingDef targetOre = CurrentTargetOre;
        List<string> lines = new List<string>
        {
            StatusLabel,
            "MEXY_DeepVeinExtractor_TargetOre".Translate(targetOre?.LabelCap ?? "—"),
            "MEXY_DeepVeinExtractor_PortionsPerDay".Translate(Props.outputPortionsPerDay.ToString("F0")),
            "MEXY_DeepVeinExtractor_Progress".Translate((outputProgress * 100f).ToString("F0")),
            "MEXY_DeepVeinExtractor_ReserveInspect".Translate(ReserveComp?.Reserve.ToString("F0") ?? "--", MapComponent_DeepVeinReserve.MaxReserve.ToString("F0"))
        };

        return string.Join("\n", lines);
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref outputProgress, "outputProgress", 0f);
        Scribe_Values.Look(ref selectedOreDefName, "selectedOreDefName");
    }

    public void Notify_OperatedBy(Pawn pawn) { }

    public bool CanBeOperatedNowBy(Pawn pawn) => false;

    private bool CanProduceNow()
    {
        if (!WantsToRun())
        {
            return false;
        }

        if (PowerComp != null && !PowerComp.PowerOn)
        {
            return false;
        }

        return true;
    }

    private bool WantsToRun()
    {
        if (FlickComp is { SwitchIsOn: false })
        {
            return false;
        }

        return parent.Spawned && parent.MapHeld != null && CurrentTargetOre != null && HasUsableReserve();
    }

    private bool HasUsableReserve()
    {
        MapComponent_DeepVeinReserve reserve = ReserveComp;
        return reserve != null && reserve.Reserve >= Props.reserveConsumePerOutput;
    }

    private void UpdatePowerConsumption()
    {
        if (PowerComp == null)
        {
            return;
        }

        PowerComp.PowerOutput = WantsToRun() ? -PowerComp.Props.PowerConsumption : 0f;
    }

    private string StatusLabel
    {
        get
        {
            if (!HasUsableReserve())
            {
                return "MEXY_DeepVeinExtractor_StatusReserveLow".Translate();
            }

            return (CanProduceNow()
                ? "MEXY_DeepVeinExtractor_StatusRunning"
                : "MEXY_DeepVeinExtractor_StatusStopped").Translate();
        }
    }

    private void ShowTargetSelectionMenu()
    {
        List<FloatMenuOption> options = new List<FloatMenuOption>();
        foreach (ThingDef oreDef in ValidTargetOres)
        {
            options.Add(new FloatMenuOption(oreDef.LabelCap, () => SelectTargetOre(oreDef)));
        }

        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption("MEXY_DeepVeinExtractor_NoValidTarget".Translate(), null));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private void SelectTargetOre(ThingDef oreDef)
    {
        if (oreDef == null)
        {
            return;
        }

        selectedOreDefName = oreDef.defName;
    }

    private void TryProducePortion(ThingDef outputDef)
    {
        if (outputDef == null)
        {
            return;
        }

        Map map = parent.MapHeld;
        if (map == null)
        {
            return;
        }

        if (ReserveComp?.TryConsume(Props.reserveConsumePerOutput) != true)
        {
            return;
        }

        int remaining = Mathf.Max(1, outputDef.deepCountPerPortion);
        while (remaining > 0)
        {
            Thing stack = ThingMaker.MakeThing(outputDef);
            int count = Mathf.Min(remaining, outputDef.stackLimit);
            stack.stackCount = count;
            GenPlace.TryPlaceThing(
                stack,
                parent.Position,
                map,
                ThingPlaceMode.Near,
                null,
                cell => cell != parent.Position);
            remaining -= count;
        }
    }

    private IEnumerable<ThingDef> ValidTargetOres
    {
        get
        {
            HashSet<string> seen = new HashSet<string>();
            if (Props.targetOreDefNames != null)
            {
                for (int i = 0; i < Props.targetOreDefNames.Count; i++)
                {
                    string defName = Props.targetOreDefNames[i];
                    if (string.IsNullOrWhiteSpace(defName) || !seen.Add(defName))
                    {
                        continue;
                    }

                    ThingDef oreDef = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                    if (IsValidOre(oreDef))
                    {
                        yield return oreDef;
                    }
                }
            }

            if (Props.targetOreDefNames == null || Props.targetOreDefNames.Count == 0)
            {
                List<ThingDef> resources = DeepResources;
                for (int i = 0; i < resources.Count; i++)
                {
                    ThingDef oreDef = resources[i];
                    if (seen.Add(oreDef.defName))
                    {
                        yield return oreDef;
                    }
                }
            }
        }
    }

    private ThingDef CurrentTargetOre
    {
        get
        {
            if (!string.IsNullOrEmpty(selectedOreDefName))
            {
                ThingDef selected = DefDatabase<ThingDef>.GetNamedSilentFail(selectedOreDefName);
                if (IsInWhitelist(selected))
                {
                    return selected;
                }
            }

            foreach (ThingDef oreDef in ValidTargetOres)
            {
                selectedOreDefName = oreDef.defName;
                return oreDef;
            }

            return null;
        }
    }

    private bool IsInWhitelist(ThingDef oreDef)
    {
        if (!IsValidOre(oreDef))
        {
            return false;
        }

        if (Props.targetOreDefNames == null || Props.targetOreDefNames.Count == 0)
        {
            return true;
        }

        for (int i = 0; i < Props.targetOreDefNames.Count; i++)
        {
            if (Props.targetOreDefNames[i] == oreDef.defName)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsValidOre(ThingDef oreDef)
    {
        return oreDef != null && oreDef.category == ThingCategory.Item && oreDef.deepCommonality > 0f && oreDef.deepCountPerPortion > 0;
    }

    private static List<ThingDef> DeepResources
    {
        get
        {
            if (cachedDeepResources == null)
            {
                cachedDeepResources = new List<ThingDef>();
                foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
                {
                    if (IsValidOre(def))
                    {
                        cachedDeepResources.Add(def);
                    }
                }
            }

            return cachedDeepResources;
        }
    }

    [StaticConstructorOnStartup]
    private sealed class Gizmo_DeepVeinExtractorPanel : Gizmo
    {
        private const float Width = 470f;
        private const float PanelHeight = Gizmo.Height;
        private const float Padding = 6f;
        private const float EdgeGap = 4f;
        private const float IconSize = 67f;
        private const float ButtonHeight = 20f;
        private const float ButtonGap = (IconSize - ButtonHeight * 3f) / 2f;
        private const float BarHeight = ButtonHeight;
        private static readonly Color ColorPanelBorder = new(51f / 255f, 65f / 255f, 85f / 255f, 0.55f);
        private static readonly Color ColorPanelFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.72f);
        private static readonly Color ColorToolbarFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.55f);
        private static readonly Color ColorCornerTrim = new(31f / 255f, 190f / 255f, 214f / 255f, 0.6f);
        private static readonly Color ColorHeaderAccent = new(34f / 255f, 211f / 255f, 238f / 255f, 1f);
        private static readonly Color ColorHeaderSubtitle = new(144f / 255f, 161f / 255f, 185f / 255f, 1f);
        private static readonly Texture2D ProgressFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.62f));
        private static readonly Texture2D ReserveFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(31f / 255f, 190f / 255f, 214f / 255f, 0.55f));
        private static readonly Texture2D EmptyBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.9f));

        private readonly DeepVeinExtractor_ThingComp extractor;

        public Gizmo_DeepVeinExtractorPanel(DeepVeinExtractor_ThingComp extractor)
        {
            this.extractor = extractor;
            Order = -9999f;
        }

        public override float GetWidth(float maxWidth) => Width;

        public override GizmoResult GizmoOnGUI(Vector2 top, float maxWidth, GizmoRenderParms parms)
        {
            Rect panel = new(top.x, top.y, GetWidth(maxWidth), PanelHeight);
            DrawCodexFrame(panel, ColorPanelFill, ColorPanelBorder, ColorCornerTrim, 14f, 2f);

            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            Color oldColor = GUI.color;

            Rect iconRect = new(panel.x + EdgeGap, panel.y + EdgeGap, IconSize, IconSize);
            DrawOreIcon(iconRect);
            TooltipHandler.TipRegion(iconRect, OreTooltip);
            if (Widgets.ButtonInvisible(iconRect))
            {
                extractor.ShowTargetSelectionMenu();
            }

            float contentX = iconRect.xMax + Padding;
            Rect content = new(contentX, panel.y + Padding, panel.xMax - contentX - Padding, panel.height - Padding * 2f);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = ColorHeaderAccent;
            float headerY = panel.y + EdgeGap + ButtonHeight * 0.5f - 9f;
            Widgets.Label(new Rect(content.x, headerY, content.width * 0.5f, 18f), extractor.StatusLabel);
            GUI.color = ColorHeaderSubtitle;
            Widgets.Label(
                new Rect(content.x + content.width * 0.5f + Padding, headerY, content.width * 0.5f - Padding, 18f),
                "MEXY_DeepVeinExtractor_GizmoTarget".Translate(extractor.CurrentTargetOre?.LabelCap ?? "—"));

            float progressBarY = panel.y + EdgeGap + ButtonHeight + ButtonGap;
            Rect progressBarRect = new(content.x, progressBarY, content.width, BarHeight);
            DrawProgressBar(
                progressBarRect,
                extractor.ProgressPercent,
                "MEXY_DeepVeinExtractor_GizmoProgress".Translate(extractor.ProgressPercent.ToStringPercent("F0")),
                ProgressFillTex);

            MapComponent_DeepVeinReserve reserve = extractor.ReserveComp;
            float reserveFill = reserve?.FillPercent ?? 0f;
            string reserveText = reserve == null
                ? "MEXY_DeepVeinExtractor_GizmoReserveMissing".Translate()
                : "MEXY_DeepVeinExtractor_GizmoReserve".Translate(reserve.Reserve.ToString("F0"), MapComponent_DeepVeinReserve.MaxReserve.ToString("F0"));
            float reserveBarY = progressBarY + ButtonHeight + ButtonGap;
            Rect reserveBarRect = new(content.x, reserveBarY, content.width, BarHeight);
            DrawProgressBar(reserveBarRect, reserveFill, reserveText, ReserveFillTex);

            TooltipHandler.TipRegion(content, TooltipText);
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            GUI.color = oldColor;
            return new GizmoResult(GizmoState.Clear);
        }

        private string TooltipText
        {
            get
            {
                MapComponent_DeepVeinReserve reserve = extractor.ReserveComp;
                return string.Join("\n", new List<string>
                {
                    extractor.StatusLabel,
                    "MEXY_DeepVeinExtractor_GizmoTarget".Translate(extractor.CurrentTargetOre?.LabelCap ?? "—"),
                    "MEXY_DeepVeinExtractor_GizmoCycles".Translate(extractor.Props.outputPortionsPerDay.ToString("F0")),
                    reserve == null
                        ? "MEXY_DeepVeinExtractor_GizmoReserveMissing".Translate()
                        : "MEXY_DeepVeinExtractor_GizmoReserveTooltip".Translate(
                            reserve.Reserve.ToString("F0"),
                            MapComponent_DeepVeinReserve.MaxReserve.ToString("F0"),
                            MapComponent_DeepVeinReserve.DailyRecovery.ToString("F0"),
                            extractor.Props.reserveConsumePerOutput.ToString("F0"))
                });
            }
        }

        private string OreTooltip
        {
            get
            {
                string selectDesc = "MEXY_DeepVeinExtractor_SelectTargetDesc".Translate();
                return extractor.CurrentTargetOre == null
                    ? "MEXY_DeepVeinExtractor_NoValidTarget".Translate() + "\n\n" + selectDesc
                    : extractor.CurrentTargetOre.LabelCap + "\n\n" + extractor.CurrentTargetOre.description + "\n\n" + selectDesc;
            }
        }

        private void DrawOreIcon(Rect rect)
        {
            DrawCodexFrame(rect, ColorToolbarFill, ColorPanelBorder, ColorCornerTrim, 8f, 2f);
            Texture2D icon = extractor.CurrentTargetOre?.uiIcon;
            if (icon != null)
            {
                GUI.DrawTexture(rect.ContractedBy(4f), icon, ScaleMode.ScaleToFit);
            }
            else
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                Text.Font = GameFont.Tiny;
                GUI.color = Color.white;
                Widgets.Label(rect, "?");
                Text.Anchor = TextAnchor.UpperLeft;
            }
        }

        private static void DrawProgressBar(Rect rect, float fill, string label, Texture2D fillTex)
        {
            CodexUIUtility.DrawFlatProgressBar(rect, fill, label, fillTex, EmptyBarTex);
        }

        private static void DrawCodexFrame(Rect rect, Color fill, Color border, Color corner, float cornerLength, float cornerThickness)
        {
            CodexUIUtility.DrawCodexFrame(rect, fill, border, corner, cornerLength, cornerThickness);
        }

    }
}

public class CompProperties_DeepVeinExtractor : CompProperties
{
    public float outputPortionsPerDay = 5f;
    public float reserveConsumePerOutput = 1f;
    public string runningTexPath;
    public List<string> targetOreDefNames = new List<string>();

    public CompProperties_DeepVeinExtractor()
    {
        compClass = typeof(DeepVeinExtractor_ThingComp);
    }
}

public class AutoDeepVeinBreaker_ThingComp : ThingComp
{
    private const float TicksPerDay = GenDate.TicksPerDay;

    private float outputProgress;
    private Graphic runningGraphic;

    private static List<ThingDef> cachedDeepResources;

    private CompPowerTrader PowerComp => parent.GetComp<CompPowerTrader>();
    public CompProperties_AutoDeepVeinBreaker Props => (CompProperties_AutoDeepVeinBreaker)props;

    public float ProgressPercent => Mathf.Clamp01(outputProgress);
    public MapComponent_DeepVeinReserve ReserveComp => parent.MapHeld?.GetComponent<MapComponent_DeepVeinReserve>();

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        if (!string.IsNullOrEmpty(Props.runningTexPath))
        {
            runningGraphic = GraphicDatabase.Get<Graphic_Single>(
                Props.runningTexPath,
                ShaderDatabase.CutoutComplex,
                parent.def.graphicData.drawSize,
                Color.white);
        }
    }

    public override void CompTick()
    {
        base.CompTick();
        UpdatePowerConsumption();
        if (!CanProduceNow())
        {
            return;
        }

        outputProgress += Props.outputPortionsPerDay / TicksPerDay;
        int completed = Mathf.FloorToInt(outputProgress);
        if (completed <= 0)
        {
            return;
        }

        outputProgress -= completed;
        for (int i = 0; i < completed; i++)
        {
            TryProducePortion();
        }
    }

    public override void PostDraw()
    {
        base.PostDraw();
        if (CanProduceNow() && runningGraphic != null)
        {
            Vector3 drawPos = parent.DrawPos;
            drawPos.y = AltitudeLayer.BuildingOnTop.AltitudeFor();
            runningGraphic.Draw(drawPos, parent.Rotation, parent);
        }
    }

    public override string CompInspectStringExtra()
    {
        return string.Join("\n", new List<string>
        {
            StatusLabel,
            "MEXY_AutoDeepVeinBreaker_PortionsPerDay".Translate(Props.outputPortionsPerDay.ToString("F0")),
            "MEXY_AutoDeepVeinBreaker_Progress".Translate((outputProgress * 100f).ToString("F0")),
            "MEXY_AutoDeepVeinBreaker_ReserveInspect".Translate(ReserveComp?.Reserve.ToString("F0") ?? "--", MapComponent_DeepVeinReserve.MaxReserve.ToString("F0"))
        });
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (Gizmo gizmo in base.CompGetGizmosExtra())
        {
            yield return gizmo;
        }

        if (parent.Faction == Faction.OfPlayer)
        {
            yield return new Gizmo_AutoDeepVeinBreakerPanel(this);
        }
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref outputProgress, "outputProgress", 0f);
    }

    private string StatusLabel
    {
        get
        {
            if (!HasUsableReserve())
            {
                return "MEXY_AutoDeepVeinBreaker_StatusReserveLow".Translate();
            }

            return (CanProduceNow()
                ? "MEXY_AutoDeepVeinBreaker_StatusRunning"
                : "MEXY_AutoDeepVeinBreaker_StatusStopped").Translate();
        }
    }

    private bool CanProduceNow()
    {
        if (!WantsToRun())
        {
            return false;
        }

        if (PowerComp != null && !PowerComp.PowerOn)
        {
            return false;
        }

        return true;
    }

    private bool WantsToRun()
    {
        return parent.Spawned && parent.MapHeld != null && HasUsableReserve();
    }

    private bool HasUsableReserve()
    {
        return ReserveComp?.CanRunBreaker == true;
    }

    private void UpdatePowerConsumption()
    {
        if (PowerComp == null)
        {
            return;
        }

        PowerComp.PowerOutput = WantsToRun() ? -PowerComp.Props.PowerConsumption : 0f;
    }

    private void TryProducePortion()
    {
        ThingDef outputDef = RandomDeepResource();
        if (outputDef == null)
        {
            return;
        }

        Map map = parent.MapHeld;
        if (map == null)
        {
            return;
        }

        if (ReserveComp?.TryConsume(MapComponent_DeepVeinReserve.ConsumePerOutput) != true)
        {
            return;
        }

        int remaining = Mathf.Max(1, outputDef.deepCountPerPortion);
        while (remaining > 0)
        {
            Thing stack = ThingMaker.MakeThing(outputDef);
            int count = Mathf.Min(remaining, outputDef.stackLimit);
            stack.stackCount = count;
            GenPlace.TryPlaceThing(
                stack,
                parent.Position,
                map,
                ThingPlaceMode.Near,
                null,
                cell => cell != parent.Position);
            remaining -= count;
        }
    }

    private static ThingDef RandomDeepResource()
    {
        List<ThingDef> resources = DeepResources;
        return resources.Count == 0 ? null : resources.RandomElementByWeight(def => def.deepCommonality);
    }

    private static List<ThingDef> DeepResources
    {
        get
        {
            if (cachedDeepResources == null)
            {
                cachedDeepResources = new List<ThingDef>();
                foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
                {
                    if (def.category == ThingCategory.Item && def.deepCommonality > 0f && def.deepCountPerPortion > 0)
                    {
                        cachedDeepResources.Add(def);
                    }
                }
            }

            return cachedDeepResources;
        }
    }

    [StaticConstructorOnStartup]
    private sealed class Gizmo_AutoDeepVeinBreakerPanel : Gizmo
    {
        private const float Width = 390f;
        private const float PanelHeight = Gizmo.Height;
        private const float Padding = 6f;
        private const float EdgeGap = 4f;
        private const float IconSize = 67f;
        private const float ButtonHeight = 20f;
        private const float ButtonGap = (IconSize - ButtonHeight * 3f) / 2f;
        private const float BarHeight = ButtonHeight;
        private static readonly Color ColorPanelBorder = new(51f / 255f, 65f / 255f, 85f / 255f, 0.55f);
        private static readonly Color ColorPanelFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.72f);
        private static readonly Color ColorCornerTrim = new(31f / 255f, 190f / 255f, 214f / 255f, 0.6f);
        private static readonly Color ColorHeaderAccent = new(34f / 255f, 211f / 255f, 238f / 255f, 1f);
        private static readonly Color ColorHeaderSubtitle = new(144f / 255f, 161f / 255f, 185f / 255f, 1f);
        private static readonly Texture2D ProgressFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.62f));
        private static readonly Texture2D ReserveFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(31f / 255f, 190f / 255f, 214f / 255f, 0.55f));
        private static readonly Texture2D EmptyBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.9f));

        private readonly AutoDeepVeinBreaker_ThingComp breaker;

        public Gizmo_AutoDeepVeinBreakerPanel(AutoDeepVeinBreaker_ThingComp breaker)
        {
            this.breaker = breaker;
            Order = -9999f;
        }

        public override float GetWidth(float maxWidth) => Width;

        public override GizmoResult GizmoOnGUI(Vector2 top, float maxWidth, GizmoRenderParms parms)
        {
            Rect panel = new(top.x, top.y, GetWidth(maxWidth), PanelHeight);
            DrawCodexFrame(panel, ColorPanelFill, ColorPanelBorder, ColorCornerTrim, 14f, 2f);

            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            Color oldColor = GUI.color;

            Rect content = new(panel.x + Padding, panel.y + Padding, panel.width - Padding * 2f, panel.height - Padding * 2f);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = ColorHeaderAccent;
            float headerY = panel.y + EdgeGap + ButtonHeight * 0.5f - 9f;
            Widgets.Label(new Rect(content.x, headerY, content.width * 0.48f, 18f), breaker.StatusLabel);
            GUI.color = ColorHeaderSubtitle;
            Widgets.Label(
                new Rect(content.x + content.width * 0.48f + Padding, headerY, content.width * 0.52f - Padding, 18f),
                "MEXY_AutoDeepVeinBreaker_GizmoCycles".Translate(breaker.Props.outputPortionsPerDay.ToString("F0")));

            float progressBarY = panel.y + EdgeGap + ButtonHeight + ButtonGap;
            Rect progressBarRect = new(content.x, progressBarY, content.width, BarHeight);
            DrawProgressBar(
                progressBarRect,
                breaker.ProgressPercent,
                "MEXY_AutoDeepVeinBreaker_GizmoProgress".Translate(breaker.ProgressPercent.ToStringPercent("F0")),
                ProgressFillTex);

            MapComponent_DeepVeinReserve reserve = breaker.ReserveComp;
            float reserveFill = reserve?.FillPercent ?? 0f;
            string reserveText = reserve == null
                ? "MEXY_AutoDeepVeinBreaker_GizmoReserveMissing".Translate()
                : "MEXY_AutoDeepVeinBreaker_GizmoReserve".Translate(reserve.Reserve.ToString("F0"), MapComponent_DeepVeinReserve.MaxReserve.ToString("F0"));
            float reserveBarY = progressBarY + ButtonHeight + ButtonGap;
            Rect reserveBarRect = new(content.x, reserveBarY, content.width, BarHeight);
            DrawProgressBar(reserveBarRect, reserveFill, reserveText, ReserveFillTex);

            TooltipHandler.TipRegion(content, TooltipText);
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            GUI.color = oldColor;
            return new GizmoResult(GizmoState.Clear);
        }

        private string TooltipText
        {
            get
            {
                MapComponent_DeepVeinReserve reserve = breaker.ReserveComp;
                return string.Join("\n", new List<string>
                {
                    breaker.StatusLabel,
                    reserve == null
                        ? "MEXY_AutoDeepVeinBreaker_GizmoReserveMissing".Translate()
                        : "MEXY_AutoDeepVeinBreaker_GizmoReserveTooltip".Translate(
                            reserve.Reserve.ToString("F0"),
                            MapComponent_DeepVeinReserve.MaxReserve.ToString("F0"),
                            MapComponent_DeepVeinReserve.DailyRecovery.ToString("F0"),
                            MapComponent_DeepVeinReserve.ConsumePerOutput.ToString("F0"),
                            MapComponent_DeepVeinReserve.RunThreshold.ToString("F0"))
                });
            }
        }

        private static void DrawProgressBar(Rect rect, float fill, string label, Texture2D fillTex)
        {
            CodexUIUtility.DrawFlatProgressBar(rect, fill, label, fillTex, EmptyBarTex);
        }

        private static void DrawCodexFrame(Rect rect, Color fill, Color border, Color corner, float cornerLength, float cornerThickness)
        {
            CodexUIUtility.DrawCodexFrame(rect, fill, border, corner, cornerLength, cornerThickness);
        }

    }
}

public class CompProperties_AutoDeepVeinBreaker : CompProperties
{
    public float outputPortionsPerDay = 25f;
    public string runningTexPath;

    public CompProperties_AutoDeepVeinBreaker()
    {
        compClass = typeof(AutoDeepVeinBreaker_ThingComp);
    }
}

public class MapComponent_DeepVeinReserve : MapComponent
{
    public const float MaxReserve = 1600f;
    public const float DailyRecovery = 20f;
    public const float ConsumePerOutput = 2f;
    public const float RunThreshold = 50f;

    private float reserve = MaxReserve;

    public MapComponent_DeepVeinReserve(Map map)
        : base(map) { }

    public float Reserve => reserve;
    public float FillPercent => Mathf.Clamp01(reserve / MaxReserve);
    public bool CanRunBreaker => reserve > RunThreshold;

    public override void MapComponentTick()
    {
        if (reserve < MaxReserve)
        {
            reserve = Mathf.Min(MaxReserve, reserve + DailyRecovery / GenDate.TicksPerDay);
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref reserve, "deepVeinReserve", MaxReserve);
        reserve = Mathf.Clamp(reserve, 0f, MaxReserve);
    }

    public bool TryConsume(float amount)
    {
        if (amount <= 0f)
        {
            return true;
        }

        if (reserve < amount)
        {
            return false;
        }

        reserve = Mathf.Max(0f, reserve - amount);
        return true;
    }
}
