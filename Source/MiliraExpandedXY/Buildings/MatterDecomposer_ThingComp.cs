using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Buildings;

public class MatterDecomposer_Building : Building, IHaulDestination, IHaulEnroute, IThingHolder
{
    private static StorageSettings allParentSettings;
    private static StorageSettings rawParentSettings;

    private StorageSettings settings;
    private bool storagePriorityInitialized;
    private ThingOwner<Thing> innerContainer;

    public bool StorageTabVisible => true;

    public bool HaulDestinationEnabled => true;

    public MatterDecomposer_Building()
    {
        innerContainer = new ThingOwner<Thing>(this, oneStackOnly: false);
    }

    public override void PostMake()
    {
        base.PostMake();
        settings = new StorageSettings(this);
        settings.Priority = StoragePriority.Critical;
        storagePriorityInitialized = true;
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        if (!storagePriorityInitialized)
        {
            GetStoreSettings().Priority = StoragePriority.Critical;
            storagePriorityInitialized = true;
        }

        AbsorbSpawnedIngredientsInOccupiedCells();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Deep.Look(ref settings, "settings", this);
        Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
        Scribe_Values.Look(ref storagePriorityInitialized, "storagePriorityInitialized", defaultValue: false);
        if (Scribe.mode == LoadSaveMode.PostLoadInit && innerContainer == null)
        {
            innerContainer = new ThingOwner<Thing>(this, oneStackOnly: false);
        }
    }

    public StorageSettings GetStoreSettings()
    {
        if (settings == null)
        {
            settings = new StorageSettings(this);
            settings.Priority = StoragePriority.Critical;
            storagePriorityInitialized = true;
        }

        return settings;
    }

    public StorageSettings GetParentStoreSettings()
    {
        MatterDecomposer_ThingComp comp = GetComp<MatterDecomposer_ThingComp>();
        return ParentSettings(comp?.Props.allowManufactured ?? true);
    }

    public void Notify_SettingsChanged()
    {
        if (Spawned)
        {
            List<SlotGroup> slotGroups = Map.haulDestinationManager.AllGroupsListForReading;
            for (int i = 0; i < slotGroups.Count; i++)
            {
                Map.listerHaulables.RecalcAllInCells(slotGroups[i].CellsList);
            }
        }
    }

    public bool Accepts(Thing t)
    {
        return GetStoreSettings().AllowedToAccept(t)
            && GetComp<MatterDecomposer_ThingComp>()?.CanConvert(t) == true
            && innerContainer.CanAcceptAnyOf(t);
    }

    public int SpaceRemainingFor(ThingDef stuff)
    {
        return 999999;
    }

    public ThingOwner GetDirectlyHeldThings()
    {
        return innerContainer;
    }

    public void GetChildHolders(List<IThingHolder> outChildren)
    {
        ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, innerContainer);
    }

    public void AppendStoredIngredients(List<Thing> outThings)
    {
        outThings.AddRange(innerContainer);
    }

    public void AbsorbSpawnedIngredientsInOccupiedCells()
    {
        if (!Spawned)
        {
            return;
        }

        foreach (IntVec3 cell in GenAdj.CellsOccupiedBy(this))
        {
            List<Thing> things = cell.GetThingList(Map);
            for (int i = things.Count - 1; i >= 0; i--)
            {
                Thing thing = things[i];
                if (thing != this && Accepts(thing))
                {
                    innerContainer.TryAdd(thing);
                }
            }
        }
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (Gizmo gizmo in base.GetGizmos())
        {
            yield return gizmo;
        }

        foreach (Gizmo gizmo in StorageSettingsClipboard.CopyPasteGizmosFor(GetStoreSettings()))
        {
            yield return gizmo;
        }

        MatterDecomposer_ThingComp comp = GetComp<MatterDecomposer_ThingComp>();
        if (comp != null)
        {
            yield return comp.CreatePanelGizmo();
        }
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        Map map = Map;
        IntVec3 dropCell = Position;
        base.Destroy(mode);
        if (innerContainer.Count > 0 && map != null && (mode == DestroyMode.Deconstruct || mode == DestroyMode.KillFinalize))
        {
            innerContainer.TryDropAll(dropCell, map, ThingPlaceMode.Near);
        }

        innerContainer.ClearAndDestroyContents();
    }

    private static StorageSettings ParentSettings(bool allowManufactured)
    {
        if (allowManufactured)
        {
            allParentSettings ??= BuildParentSettings(allowManufactured: true);
            return allParentSettings;
        }

        rawParentSettings ??= BuildParentSettings(allowManufactured: false);
        return rawParentSettings;
    }

    private static StorageSettings BuildParentSettings(bool allowManufactured)
    {
        StorageSettings parentSettings = new StorageSettings(null);
        foreach (ThingDef thingDef in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (MatterDecomposer_ThingComp.CanEverDecomposeDef(thingDef, allowManufactured))
            {
                parentSettings.filter.SetAllow(thingDef, true);
            }
        }

        return parentSettings;
    }
}

public class MatterDecomposer_ThingComp : ThingComp
{
    private static ThingCategoryDef rawCategory;
    private static ThingCategoryDef manufacturedCategory;
    private static readonly string LargeDecomposerDefName = "MiliraExpandedXY_MatterDecomposer";
    private static readonly string PortableDecomposerDefName =
        "MiliraExpandedXY_PortableMatterDecomposer";

    private float storedMatterUnits;
    private bool autoEjectTriggeredSinceBelowThreshold;
    private float matterStockThreshold;
    private float cachedMapMatterStock = -1f;
    private int cachedMapMatterStockTick = -999999;
    private bool pausedByMatterStock;

    public CompProperties_MatterDecomposer Props => (CompProperties_MatterDecomposer)props;

    private MatterDecomposer_Building Decomposer => parent as MatterDecomposer_Building;

    public float StoredMatterUnits => storedMatterUnits;

    public float Capacity => Mathf.Max(1f, Props.capacity);

    public float MatterStockThreshold => matterStockThreshold;

    public bool PausedByMatterStock => pausedByMatterStock;

    public bool HasUsableCapacity => storedMatterUnits < Capacity - 0.0001f;

    public float MapMatterStockForDisplay
    {
        get
        {
            int ticks = Find.TickManager?.TicksGame ?? 0;
            if (cachedMapMatterStock < 0f
                || ticks - cachedMapMatterStockTick >= Mathf.Max(1, Props.stockCheckIntervalTicks))
            {
                return MapMatterStock();
            }

            return cachedMapMatterStock;
        }
    }

    public ThingDef OutputThingDef =>
        Props.outputThingDef
        ?? DefDatabase<ThingDef>.GetNamedSilentFail("MEXY_StandardMatterUnit");

    private bool Active
    {
        get
        {
            CompPowerTrader power = parent.GetComp<CompPowerTrader>();
            if (power != null && !power.PowerOn)
            {
                return false;
            }

            CompFlickable flickable = parent.GetComp<CompFlickable>();
            return flickable == null || flickable.SwitchIsOn;
        }
    }

    public override void CompTick()
    {
        base.CompTick();
        if (matterStockThreshold > 0f
            && pausedByMatterStock
            && parent.IsHashIntervalTick(Mathf.Max(1, Props.stockCheckIntervalTicks)))
        {
            RefreshStockPauseState();
        }

        if (parent.IsHashIntervalTick(Mathf.Max(1, Props.conversionIntervalTicks)))
        {
            Decomposer?.AbsorbSpawnedIngredientsInOccupiedCells();
            TryConvertStoredThing();
        }

        TryAutoEjectIfNeeded();
    }

    public override string CompInspectStringExtra()
    {
        string result = "MEXY_MatterDecomposer_Stored".Translate(
            storedMatterUnits.ToString("F2"),
            Capacity.ToString("F0")
        );
        if (matterStockThreshold > 0f)
        {
            result += "\n" + "MEXY_MatterDecomposer_StockThresholdInspect".Translate(matterStockThreshold.ToString("F0"));
            if (pausedByMatterStock)
            {
                result += "\n" + "MEXY_MatterDecomposer_StockThresholdPaused".Translate();
            }
        }

        if (Active && !pausedByMatterStock && FirstQueuedIngredient() != null)
        {
            int interval = Mathf.Max(1, Props.conversionIntervalTicks);
            int elapsedTicks = parent.HashOffsetTicks() % interval;
            if (elapsedTicks < 0)
            {
                elapsedTicks += interval;
            }

            float progress = Mathf.Clamp01((float)elapsedTicks / interval);
            float secondsRemaining = (interval - elapsedTicks) / 60f;
            result += "\n" + "MEXY_MatterDecomposer_CycleProgress".Translate(
                progress.ToStringPercent("F0"),
                secondsRemaining.ToString("F1")
            );
        }

        return result;
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref storedMatterUnits, "storedMatterUnits", 0f);
        Scribe_Values.Look(ref matterStockThreshold, "matterStockThreshold", 0f);
        Scribe_Values.Look(ref pausedByMatterStock, "pausedByMatterStock", false);
        Scribe_Values.Look(
            ref autoEjectTriggeredSinceBelowThreshold,
            "autoEjectTriggeredSinceBelowThreshold",
            false
        );
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            storedMatterUnits = Mathf.Max(0f, storedMatterUnits);
            matterStockThreshold = Mathf.Max(0f, matterStockThreshold);
        }
    }

    public bool TryAddMatterUnits(float amount)
    {
        if (amount <= 0f)
        {
            return false;
        }

        float before = storedMatterUnits;
        storedMatterUnits = Mathf.Max(0f, storedMatterUnits + amount);
        bool changed = storedMatterUnits > before + 0.0001f;
        if (changed)
        {
            TryAutoEjectIfNeeded();
        }

        return changed;
    }

    private void TryAutoEjectIfNeeded()
    {
        int threshold = Mathf.Max(1, Props.autoEjectThreshold);
        int wholeUnits = Mathf.FloorToInt(storedMatterUnits);
        bool reachedThreshold = wholeUnits >= threshold;

        if (!reachedThreshold)
        {
            autoEjectTriggeredSinceBelowThreshold = false;
            return;
        }

        if (autoEjectTriggeredSinceBelowThreshold)
        {
            return;
        }

        autoEjectTriggeredSinceBelowThreshold = true;
        EjectWholeUnits(showMessage: false);
        if (Mathf.FloorToInt(storedMatterUnits) < threshold)
        {
            autoEjectTriggeredSinceBelowThreshold = false;
        }
    }

    public bool CanConvert(Thing thing)
    {
        return thing != null
            && !thing.Destroyed
            && CanEverDecomposeDef(thing.def, Props.allowManufactured);
    }

    public static bool CanEverDecomposeDef(ThingDef thingDef, bool allowManufactured)
    {
        if (thingDef == null
            || thingDef.category != ThingCategory.Item
            || !thingDef.EverStorable(willMinifyIfPossible: true)
            || MatterDecomposeValueResolver.IsBlacklisted(thingDef)
            || MatterDecomposeValueResolver.ResolveMarketValue(thingDef) <= 0f
            || !MatterDecomposeRecipeGenerator_Helpers.IsVanillaThingDef(thingDef))
        {
            return false;
        }

        bool raw = IsRawResource(thingDef);
        bool manufactured = IsManufactured(thingDef);
        if (!raw && !manufactured)
        {
            return false;
        }

        return allowManufactured || !manufactured;
    }

    public void TryConvertStoredThing()
    {
        MatterDecomposer_Building decomposer = Decomposer;
        if (!Active || decomposer?.Spawned != true)
        {
            return;
        }
        if (matterStockThreshold > 0f && RefreshStockPauseState())
        {
            return;
        }

        Thing thing = FirstQueuedIngredient();
        if (thing == null)
        {
            return;
        }

        float sourceValue = MatterDecomposeValueResolver.ResolveMarketValue(thing.def);
        if (sourceValue <= 0f)
        {
            return;
        }

        Thing consumed = thing.SplitOff(1);
        float conversionFactor = Mathf.Max(0f, Props.conversionFactor);
        float efficiencyMultiplier = Mathf.Max(0f, Props.efficiencyMultiplier);
        float gainedUnits = sourceValue * conversionFactor * efficiencyMultiplier;
        consumed.Destroy(DestroyMode.Vanish);
        TryAddMatterUnits(gainedUnits);
        if (matterStockThreshold > 0f)
        {
            RefreshStockPauseState();
        }
    }

    public Gizmo CreatePanelGizmo()
    {
        return new Gizmo_MatterDecomposerPanel(this);
    }

    public void OpenStockThresholdMenu()
    {
        List<FloatMenuOption> options = new List<FloatMenuOption>
        {
            new FloatMenuOption("MEXY_MatterDecomposer_StockThresholdDisable".Translate(), delegate
            {
                SetMatterStockThreshold(0f);
            }),
        };

        if (matterStockThreshold > 0f)
        {
            float decreasedLarge = Mathf.Max(0f, matterStockThreshold - 100f);
            float decreasedSmall = Mathf.Max(0f, matterStockThreshold - 10f);
            options.Add(new FloatMenuOption("MEXY_MatterDecomposer_StockThresholdDecrease".Translate("100", StockThresholdLabel(decreasedLarge)), delegate
            {
                SetMatterStockThreshold(decreasedLarge);
            }));
            options.Add(new FloatMenuOption("MEXY_MatterDecomposer_StockThresholdDecrease".Translate("10", StockThresholdLabel(decreasedSmall)), delegate
            {
                SetMatterStockThreshold(decreasedSmall);
            }));
        }

        float[] presets = { 25f, 50f, 100f, 200f, 500f, 1000f, 2000f, 5000f };
        for (int i = 0; i < presets.Length; i++)
        {
            float preset = presets[i];
            options.Add(new FloatMenuOption("MEXY_MatterDecomposer_StockThresholdSet".Translate(StockThresholdLabel(preset)), delegate
            {
                SetMatterStockThreshold(preset);
            }));
        }

        float increasedSmall = Mathf.Max(0f, matterStockThreshold) + 10f;
        float increasedLarge = Mathf.Max(0f, matterStockThreshold) + 100f;
        options.Add(new FloatMenuOption("MEXY_MatterDecomposer_StockThresholdIncrease".Translate("10", StockThresholdLabel(increasedSmall)), delegate
        {
            SetMatterStockThreshold(increasedSmall);
        }));
        options.Add(new FloatMenuOption("MEXY_MatterDecomposer_StockThresholdIncrease".Translate("100", StockThresholdLabel(increasedLarge)), delegate
        {
            SetMatterStockThreshold(increasedLarge);
        }));

        Find.WindowStack.Add(new FloatMenu(options));
    }

    public void EjectWholeUnits(bool showMessage)
    {
        ThingDef outputDef = OutputThingDef;
        if (outputDef == null)
        {
            return;
        }

        int wholeUnits = Mathf.FloorToInt(storedMatterUnits);
        if (wholeUnits <= 0)
        {
            if (showMessage)
            {
                Messages.Message(
                    "MEXY_MatterDecomposer_NoWholeUnits".Translate(),
                    parent,
                    MessageTypeDefOf.RejectInput,
                    false
                );
            }

            return;
        }

        Map map = parent.MapHeld;
        if (map == null)
        {
            return;
        }

        storedMatterUnits -= wholeUnits;
        storedMatterUnits = Mathf.Max(0f, storedMatterUnits);

        IntVec3 dropCell = parent.InteractionCell;
        for (int remaining = wholeUnits; remaining > 0; )
        {
            Thing stack = ThingMaker.MakeThing(outputDef);
            int count = Mathf.Min(remaining, outputDef.stackLimit);
            stack.stackCount = count;
            GenPlace.TryPlaceThing(stack, dropCell, map, ThingPlaceMode.Near);
            remaining -= count;
        }

        if (showMessage)
        {
            Messages.Message(
                "MEXY_MatterDecomposer_Ejected".Translate(wholeUnits),
                parent,
                MessageTypeDefOf.PositiveEvent,
                false
            );
        }
    }

    private void SetMatterStockThreshold(float value)
    {
        matterStockThreshold = Mathf.Max(0f, value);
        pausedByMatterStock = false;
        if (matterStockThreshold > 0f)
        {
            RefreshStockPauseState();
        }
    }

    private string StockThresholdLabel()
    {
        return StockThresholdLabel(matterStockThreshold);
    }

    private string StockThresholdLabel(float value)
    {
        return value <= 0f
            ? "MEXY_MatterDecomposer_StockThresholdDisabled".Translate()
            : value.ToString("F0");
    }

    private bool RefreshStockPauseState()
    {
        if (matterStockThreshold <= 0f)
        {
            pausedByMatterStock = false;
            return false;
        }

        pausedByMatterStock = MapMatterStock() + 0.0001f >= matterStockThreshold;
        return pausedByMatterStock;
    }

    private float MapMatterStock()
    {
        Map map = parent.MapHeld;
        ThingDef outputDef = OutputThingDef;
        if (map == null || outputDef == null)
        {
            return storedMatterUnits;
        }

        float total = 0f;
        List<Thing> spawnedUnits = map.listerThings.ThingsOfDef(outputDef);
        for (int i = 0; i < spawnedUnits.Count; i++)
        {
            total += Mathf.Max(0, spawnedUnits[i].stackCount);
        }

        AddStoredMatterFromDecomposers(map, LargeDecomposerDefName, ref total);
        AddStoredMatterFromDecomposers(map, PortableDecomposerDefName, ref total);

        cachedMapMatterStock = total;
        cachedMapMatterStockTick = Find.TickManager?.TicksGame ?? 0;
        return total;
    }

    private static void AddStoredMatterFromDecomposers(Map map, string defName, ref float total)
    {
        ThingDef decomposerDef = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
        if (decomposerDef == null)
        {
            return;
        }

        List<Thing> decomposers = map.listerThings.ThingsOfDef(decomposerDef);
        for (int i = 0; i < decomposers.Count; i++)
        {
            if (decomposers[i] is ThingWithComps thingWithComps)
            {
                MatterDecomposer_ThingComp comp = thingWithComps.GetComp<MatterDecomposer_ThingComp>();
                if (comp != null)
                {
                    total += Mathf.Max(0f, comp.StoredMatterUnits);
                }
            }
        }
    }

    private Thing FirstQueuedIngredient()
    {
        MatterDecomposer_Building decomposer = Decomposer;
        if (decomposer == null)
        {
            return null;
        }

        StorageSettings storeSettings = decomposer.GetStoreSettings();
        ThingOwner storedIngredients = decomposer.GetDirectlyHeldThings();
        for (int i = storedIngredients.Count - 1; i >= 0; i--)
        {
            Thing thing = storedIngredients[i];
            if (storeSettings.AllowedToAccept(thing) && CanConvert(thing))
            {
                return thing;
            }
        }

        return null;
    }

    private static bool IsRawResource(ThingDef thingDef)
    {
        rawCategory ??= DefDatabase<ThingCategoryDef>.GetNamedSilentFail("ResourcesRaw");
        return MatterDecomposeRecipeGenerator_Helpers.HasCategoryOrAncestor(thingDef, rawCategory);
    }

    private static bool IsManufactured(ThingDef thingDef)
    {
        manufacturedCategory ??= DefDatabase<ThingCategoryDef>.GetNamedSilentFail("Manufactured");
        return MatterDecomposeRecipeGenerator_Helpers.HasCategoryOrAncestor(thingDef, manufacturedCategory);
    }

    [StaticConstructorOnStartup]
    private sealed class Gizmo_MatterDecomposerPanel : Gizmo
    {
        private const float Width = 560f;
        private const float PanelHeight = Gizmo.Height;
        private const float Padding = 6f;
        private const float EdgeGap = 4f;
        private const float IconSize = 67f;
        private const float ButtonWidth = 86f;
        private const float ButtonHeight = 20f;
        private const float ButtonGap = (IconSize - ButtonHeight * 3f) / 2f;
        private const float BarHeight = ButtonHeight;
        private static readonly Color ColorPanelBorder = new(51f / 255f, 65f / 255f, 85f / 255f, 0.55f);
        private static readonly Color ColorPanelFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.72f);
        private static readonly Color ColorToolbarFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.55f);
        private static readonly Color ColorBorderHover = new(31f / 255f, 190f / 255f, 214f / 255f, 0.5f);
        private static readonly Color ColorCornerTrim = new(31f / 255f, 190f / 255f, 214f / 255f, 0.6f);
        private static readonly Color ColorHeaderSubtitle = new(144f / 255f, 161f / 255f, 185f / 255f, 1f);
        private static readonly Color ColorSelectedFill = new(34f / 255f, 211f / 255f, 238f / 255f, 0.2f);
        private static readonly Texture2D ProgressFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.62f));
        private static readonly Texture2D StorageFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(31f / 255f, 190f / 255f, 214f / 255f, 0.55f));
        private static readonly Texture2D EmptyBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.9f));
        private readonly MatterDecomposer_ThingComp comp;
        private Thing queuedIngredientForDraw;

        public Gizmo_MatterDecomposerPanel(MatterDecomposer_ThingComp comp)
        {
            this.comp = comp;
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
            queuedIngredientForDraw = comp.FirstQueuedIngredient();

            Rect iconRect = new(panel.x + EdgeGap, panel.y + EdgeGap, IconSize, IconSize);
            DrawIngredientIcon(iconRect);
            TooltipHandler.TipRegion(iconRect, IngredientTooltip);

            float buttonX = iconRect.xMax + Padding;
            Rect topButton = new(buttonX, iconRect.y, ButtonWidth, ButtonHeight);
            Rect thresholdButton = new(buttonX, topButton.yMax + ButtonGap, ButtonWidth, ButtonHeight);
            Rect ejectButton = new(buttonX, thresholdButton.yMax + ButtonGap, ButtonWidth, ButtonHeight);

            if (DrawCodexButton(thresholdButton, "MEXY_MatterDecomposer_GizmoThreshold".Translate(), comp.matterStockThreshold > 0f))
            {
                comp.OpenStockThresholdMenu();
            }
            TooltipHandler.TipRegion(thresholdButton, "MEXY_MatterDecomposer_GizmoThresholdTooltip".Translate(comp.StockThresholdLabel()));

            if (DrawCodexButton(ejectButton, "MEXY_MatterDecomposer_Eject".Translate(), false))
            {
                comp.EjectWholeUnits(showMessage: true);
            }
            TooltipHandler.TipRegion(ejectButton, "MEXY_MatterDecomposer_EjectDesc".Translate());

            float mainX = buttonX + ButtonWidth + Padding;
            Rect content = new(mainX, panel.y + Padding, panel.xMax - mainX - Padding, panel.height - Padding * 2f);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            float headerY = topButton.center.y - 9f;
            Widgets.Label(new Rect(content.x, headerY, content.width, 18f), StockHeaderText);

            Rect progressBarRect = new(content.x, thresholdButton.center.y - BarHeight * 0.5f, content.width, BarHeight);
            DrawProgressBar(progressBarRect, ConversionProgressFill, ProgressLabel, ProgressFillTex);

            Rect storageBarRect = new(content.x, ejectButton.center.y - BarHeight * 0.5f, content.width, BarHeight);
            DrawProgressBar(storageBarRect, Mathf.Clamp01(comp.StoredMatterUnits / comp.Capacity), StorageLabel, StorageFillTex);

            TooltipHandler.TipRegion(content, TooltipText);
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            GUI.color = oldColor;
            return new GizmoResult(GizmoState.Clear);
        }

        private string StockHeaderText
        {
            get
            {
                string stock = comp.MapMatterStockForDisplay.ToString("F1");
                return comp.matterStockThreshold > 0f
                    ? "MEXY_MatterDecomposer_GizmoMapStockWithThreshold".Translate(stock, comp.StockThresholdLabel())
                    : "MEXY_MatterDecomposer_GizmoMapStockNoThreshold".Translate(stock);
            }
        }

        private string IngredientText
        {
            get
            {
                if (queuedIngredientForDraw != null)
                {
                    return comp.Active
                        ? "MEXY_MatterDecomposer_GizmoCurrent".Translate(queuedIngredientForDraw.LabelCap)
                        : "MEXY_MatterDecomposer_GizmoQueued".Translate(queuedIngredientForDraw.LabelCap, queuedIngredientForDraw.stackCount);
                }

                return "MEXY_MatterDecomposer_GizmoIdle".Translate();
            }
        }

        private bool HasWorkForDraw => queuedIngredientForDraw != null;

        private float ConversionProgressFill
        {
            get
            {
                if (!comp.Active || comp.pausedByMatterStock || !HasWorkForDraw)
                {
                    return 0f;
                }

                int interval = Mathf.Max(1, comp.Props.conversionIntervalTicks);
                int elapsedTicks = comp.parent.HashOffsetTicks() % interval;
                if (elapsedTicks < 0)
                {
                    elapsedTicks += interval;
                }

                return Mathf.Clamp01((float)elapsedTicks / interval);
            }
        }

        private string ProgressLabel
        {
            get
            {
                if (comp.PausedByMatterStock)
                {
                    return "MEXY_MatterDecomposer_StockThresholdStatusPaused".Translate();
                }
                if (!comp.Active)
                {
                    return "MEXY_MatterDecomposer_GizmoInactive".Translate();
                }
                if (!HasWorkForDraw)
                {
                    return "MEXY_MatterDecomposer_GizmoNoIngredient".Translate();
                }

                return "MEXY_MatterDecomposer_GizmoProgress".Translate(ConversionProgressFill.ToStringPercent());
            }
        }

        private string StorageLabel => "MEXY_MatterDecomposer_GizmoStorage".Translate(
            comp.StoredMatterUnits.ToString("F2"),
            comp.Capacity.ToString("F0")
        );

        private string TooltipText
        {
            get
            {
                List<string> lines = new()
                {
                    StockHeaderText,
                    StorageLabel,
                    "MEXY_MatterDecomposer_StockThresholdGizmoDesc".Translate(
                        comp.StockThresholdLabel(),
                        comp.PausedByMatterStock ? "MEXY_MatterDecomposer_StockThresholdStatusPaused".Translate() : "MEXY_MatterDecomposer_StockThresholdStatusActive".Translate()
                    ),
                    IngredientText,
                };
                return string.Join("\n", lines);
            }
        }

        private string IngredientTooltip
        {
            get
            {
                if (queuedIngredientForDraw != null)
                {
                    return queuedIngredientForDraw.LabelCap + "\n\n" + queuedIngredientForDraw.def.description;
                }

                return "MEXY_MatterDecomposer_GizmoIdle".Translate();
            }
        }

        private void DrawIngredientIcon(Rect rect)
        {
            DrawCodexFrame(rect, ColorToolbarFill, ColorPanelBorder, ColorCornerTrim, 8f, 2f);
            Texture2D icon = queuedIngredientForDraw?.def.uiIcon;
            if (icon != null)
            {
                GUI.DrawTexture(rect.ContractedBy(4f), icon, ScaleMode.ScaleToFit);
            }
            else
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                Text.Font = GameFont.Tiny;
                GUI.color = ColorHeaderSubtitle;
                Widgets.Label(rect, "?");
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
            }
        }

        private bool DrawCodexButton(Rect rect, string label, bool selected)
        {
            DrawCodexFrame(
                rect,
                selected ? ColorSelectedFill : ColorToolbarFill,
                Mouse.IsOver(rect) ? ColorBorderHover : ColorPanelBorder,
                ColorCornerTrim,
                8f,
                2f
            );
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Tiny;
            GUI.color = Color.white;
            Widgets.Label(rect, label);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            return Widgets.ButtonInvisible(rect);
        }

        private void DrawProgressBar(Rect rect, float fill, string label, Texture2D fillTex)
        {
            CodexUIUtility.DrawFlatProgressBar(rect, fill, label, fillTex, EmptyBarTex);
        }

        private static void DrawCodexFrame(Rect rect, Color fill, Color border, Color corner, float cornerLength, float cornerThickness)
        {
            CodexUIUtility.DrawCodexFrame(rect, fill, border, corner, cornerLength, cornerThickness);
        }

    }
}

public class CompProperties_MatterDecomposer : CompProperties
{
    public float capacity = 200f;
    public int autoEjectThreshold = 100;
    public float conversionFactor = 0.8f;
    public float efficiencyMultiplier = 1f;
    public bool allowManufactured = true;
    public int conversionIntervalTicks = 300;
    public int stockCheckIntervalTicks = 120;
    public ThingDef outputThingDef;

    public CompProperties_MatterDecomposer()
    {
        compClass = typeof(MatterDecomposer_ThingComp);
    }
}

public class ITab_MatterDecomposerContents : ITab_ContentsBase
{
    private readonly List<Thing> storedIngredients = new List<Thing>();

    private MatterDecomposer_Building Decomposer => SelThing as MatterDecomposer_Building;

    public override IList<Thing> container
    {
        get
        {
            storedIngredients.Clear();
            Decomposer?.AppendStoredIngredients(storedIngredients);
            return storedIngredients;
        }
    }

    public override bool IsVisible => Decomposer != null && Decomposer.Faction == Faction.OfPlayer;

    public override IntVec3 DropOffset => Decomposer == null ? IntVec3.Zero : Decomposer.InteractionCell - Decomposer.Position;

    public override bool UseDiscardMessage => false;

    public ITab_MatterDecomposerContents()
    {
        labelKey = "MEXY_MatterDecomposer_ContentsTab";
        containedItemsKey = "MEXY_MatterDecomposer_StoredIngredients";
    }
}

public class MatterDecomposeRecipeExtension : DefModExtension
{
    public ThingDef sourceThingDef;
    public bool manufactured;
}

public class MatterRecomposeRecipeExtension : DefModExtension
{
    public ThingDef targetThingDef;
    public float requiredMatterUnits;
    public bool manufactured;
}

public class MatterValueOverrideEntry
{
    public ThingDef thingDef;
    public float marketValue = -1f;
}

public class MatterValueOverrideByDefNameEntry
{
    public string defName;
    public float marketValue = -1f;
}

public class MatterDecomposeValueOverridesDef : Def
{
    public List<MatterValueOverrideEntry> entries = new List<MatterValueOverrideEntry>();
}

public class MatterGlobalListsDef : Def
{
    public List<string> decomposeBlacklistDefNames = new List<string>();
    public List<MatterValueOverrideByDefNameEntry> decomposeValueOverrides =
        new List<MatterValueOverrideByDefNameEntry>();
    public List<string> recomposeBlacklistDefNames = new List<string>();
    public List<string> recomposeBlacklistCategoryDefNames = new List<string>();
    public List<MatterValueOverrideByDefNameEntry> recomposeValueOverrides =
        new List<MatterValueOverrideByDefNameEntry>();
}

public static class MatterGlobalListsDatabase
{
    public const float StandardMatterUnitBaseMarketValue = 10f;
    public const float RecomposeEfficiency = 0.8f;
    public const float EffectiveRecomposeValuePerUnit =
        StandardMatterUnitBaseMarketValue * RecomposeEfficiency;

    private static HashSet<string> decomposeBlacklist;
    private static Dictionary<string, float> decomposeValueOverrides;
    private static HashSet<string> recomposeBlacklist;
    private static HashSet<string> recomposeBlacklistCategories;
    private static Dictionary<string, float> recomposeValueOverrides;

    public static bool IsDecomposeBlacklisted(ThingDef thingDef)
    {
        if (thingDef == null)
        {
            return false;
        }

        EnsureInitialized();
        return decomposeBlacklist.Contains(thingDef.defName);
    }

    public static float ResolveDecomposeMarketValue(ThingDef thingDef)
    {
        if (thingDef == null)
        {
            return 0f;
        }

        EnsureInitialized();
        if (decomposeValueOverrides.TryGetValue(thingDef.defName, out float overridden))
        {
            return Mathf.Max(0f, overridden);
        }

        return Mathf.Max(0f, thingDef.BaseMarketValue);
    }

    public static bool IsRecomposeBlacklisted(ThingDef thingDef)
    {
        if (thingDef == null)
        {
            return false;
        }

        EnsureInitialized();
        if (recomposeBlacklist.Contains(thingDef.defName))
        {
            return true;
        }

        if (thingDef.thingCategories == null || recomposeBlacklistCategories.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < thingDef.thingCategories.Count; i++)
        {
            ThingCategoryDef current = thingDef.thingCategories[i];
            while (current != null)
            {
                if (recomposeBlacklistCategories.Contains(current.defName))
                {
                    return true;
                }

                current = current.parent;
            }
        }

        return false;
    }

    public static float ResolveRecomposeMarketValue(ThingDef thingDef)
    {
        if (thingDef == null)
        {
            return 0f;
        }

        EnsureInitialized();
        if (recomposeValueOverrides.TryGetValue(thingDef.defName, out float overridden))
        {
            return Mathf.Max(0f, overridden);
        }

        return Mathf.Max(0f, thingDef.BaseMarketValue);
    }

    private static void EnsureInitialized()
    {
        if (decomposeBlacklist != null)
        {
            return;
        }

        decomposeBlacklist = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        decomposeValueOverrides = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        recomposeBlacklist = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        recomposeBlacklistCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        recomposeValueOverrides = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        foreach (MatterGlobalListsDef def in DefDatabase<MatterGlobalListsDef>.AllDefsListForReading)
        {
            MergeBlacklist(decomposeBlacklist, def?.decomposeBlacklistDefNames);
            MergeValueOverrides(decomposeValueOverrides, def?.decomposeValueOverrides);
            MergeBlacklist(recomposeBlacklist, def?.recomposeBlacklistDefNames);
            MergeBlacklist(recomposeBlacklistCategories, def?.recomposeBlacklistCategoryDefNames);
            MergeValueOverrides(recomposeValueOverrides, def?.recomposeValueOverrides);
        }

        // 兼容旧版分解价值覆盖 Def（ThingDef 直连写法）
        foreach (
            MatterDecomposeValueOverridesDef def in DefDatabase<MatterDecomposeValueOverridesDef>.AllDefsListForReading
        )
        {
            if (def?.entries == null)
            {
                continue;
            }

            for (int i = 0; i < def.entries.Count; i++)
            {
                MatterValueOverrideEntry entry = def.entries[i];
                if (entry?.thingDef == null || entry.marketValue < 0f)
                {
                    continue;
                }

                decomposeValueOverrides[entry.thingDef.defName] = entry.marketValue;
            }
        }
    }

    private static void MergeBlacklist(HashSet<string> target, List<string> source)
    {
        if (source == null)
        {
            return;
        }

        for (int i = 0; i < source.Count; i++)
        {
            string defName = source[i];
            if (!defName.NullOrEmpty())
            {
                target.Add(defName);
            }
        }
    }

    private static void MergeValueOverrides(
        Dictionary<string, float> target,
        List<MatterValueOverrideByDefNameEntry> source
    )
    {
        if (source == null)
        {
            return;
        }

        for (int i = 0; i < source.Count; i++)
        {
            MatterValueOverrideByDefNameEntry entry = source[i];
            if (entry == null || entry.defName.NullOrEmpty() || entry.marketValue < 0f)
            {
                continue;
            }

            target[entry.defName] = entry.marketValue;
        }
    }
}

public static class MatterDecomposeValueResolver
{
    public static float ResolveMarketValue(ThingDef thingDef)
    {
        return MatterGlobalListsDatabase.ResolveDecomposeMarketValue(thingDef);
    }

    public static bool IsBlacklisted(ThingDef thingDef)
    {
        return MatterGlobalListsDatabase.IsDecomposeBlacklisted(thingDef);
    }
}

public static class MatterRecomposeValueResolver
{
    public static float ResolveMarketValue(ThingDef thingDef)
    {
        return MatterGlobalListsDatabase.ResolveRecomposeMarketValue(thingDef);
    }

    public static bool IsBlacklisted(ThingDef thingDef)
    {
        return MatterGlobalListsDatabase.IsRecomposeBlacklisted(thingDef);
    }
}

public class RecipeWorker_MatterDecompose : RecipeWorker
{
    public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null)
    {
        if (thing is not ThingWithComps table)
        {
            return false;
        }

        MatterDecomposer_ThingComp comp = table.GetComp<MatterDecomposer_ThingComp>();
        return comp != null && comp.HasUsableCapacity;
    }
}

public class RecipeWorker_MatterRecompose : RecipeWorker
{
    public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null)
    {
        if (thing is not ThingWithComps table)
        {
            return false;
        }

        // 允许先添加账单，再由执行阶段判断燃料是否足够。
        return table.GetComp<CompRefuelable>() != null
            && recipe?.GetModExtension<MatterRecomposeRecipeExtension>() != null;
    }
}

public class RecipeWorkerCounter_MatterDecomposerStoredUnits : RecipeWorkerCounter
{
    public override int CountProducts(Bill_Production bill)
    {
        if (bill?.billStack?.billGiver is not ThingWithComps table)
        {
            return 0;
        }

        MatterDecomposer_ThingComp comp = table.GetComp<MatterDecomposer_ThingComp>();
        return comp == null ? 0 : Mathf.FloorToInt(comp.StoredMatterUnits);
    }
}

[StaticConstructorOnStartup]
public static class MatterRecomposeRecipeGenerator
{
    private static readonly string LargeTableDefName = "MiliraExpandedXY_MatterRecomposer";
    private static readonly string PortableTableDefName = "MiliraExpandedXY_PortableMatterRecomposer";
    private static readonly string InputMatterUnitDefName = "MEXY_StandardMatterUnit";

    static MatterRecomposeRecipeGenerator()
    {
        LongEventHandler.ExecuteWhenFinished(GenerateRecipes);
    }

    private static void GenerateRecipes()
    {
        ThingDef largeTable = DefDatabase<ThingDef>.GetNamedSilentFail(LargeTableDefName);
        ThingDef portableTable = DefDatabase<ThingDef>.GetNamedSilentFail(PortableTableDefName);
        ThingDef inputUnit = DefDatabase<ThingDef>.GetNamedSilentFail(InputMatterUnitDefName);
        if ((largeTable == null && portableTable == null) || inputUnit == null)
        {
            return;
        }

        ThingCategoryDef rawCategory = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("ResourcesRaw");
        ThingCategoryDef manufacturedCategory = DefDatabase<ThingCategoryDef>.GetNamedSilentFail(
            "Manufactured"
        );
        if (rawCategory == null && manufacturedCategory == null)
        {
            return;
        }

        foreach (ThingDef target in EnumerateTargets(rawCategory, manufacturedCategory, inputUnit))
        {
            bool raw = MatterDecomposeRecipeGenerator_Helpers.HasCategoryOrAncestor(target, rawCategory);
            bool manufactured = MatterDecomposeRecipeGenerator_Helpers.HasCategoryOrAncestor(
                target,
                manufacturedCategory
            );

            RecipeDef recipe = BuildRecipe(target, inputUnit);
            if (recipe == null)
            {
                continue;
            }

            recipe.recipeUsers = new List<ThingDef>();
            if (largeTable != null)
            {
                recipe.recipeUsers.Add(largeTable);
            }

            if (portableTable != null && raw)
            {
                recipe.recipeUsers.Add(portableTable);
            }

            if (recipe.recipeUsers.Count == 0)
            {
                continue;
            }

            if (manufactured && portableTable != null && recipe.recipeUsers.Contains(portableTable))
            {
                recipe.recipeUsers.Remove(portableTable);
            }

            if (recipe.recipeUsers.Count == 0)
            {
                continue;
            }

            DefGenerator.AddImpliedDef(recipe);
        }
    }

    private static IEnumerable<ThingDef> EnumerateTargets(
        ThingCategoryDef rawCategory,
        ThingCategoryDef manufacturedCategory,
        ThingDef inputUnit
    )
    {
        return DefDatabase<ThingDef>
            .AllDefsListForReading.Where(def =>
                def != null
                && def.category == ThingCategory.Item
                && def != inputUnit
                && def.BaseMarketValue > 0f
                && MatterDecomposeRecipeGenerator_Helpers.IsVanillaThingDef(def)
                && !MatterRecomposeValueResolver.IsBlacklisted(def)
                && (
                    MatterDecomposeRecipeGenerator_Helpers.HasCategoryOrAncestor(def, rawCategory)
                    || MatterDecomposeRecipeGenerator_Helpers.HasCategoryOrAncestor(def, manufacturedCategory)
                )
            )
            .OrderBy(def => def.label ?? def.defName);
    }

    private static RecipeDef BuildRecipe(ThingDef targetDef, ThingDef inputUnit)
    {
        string defName = "MEXY_MatterRecompose_" + MatterDecomposeRecipeGenerator_Helpers.SanitizeDefName(
            targetDef.defName
        );
        if (DefDatabase<RecipeDef>.GetNamedSilentFail(defName) != null)
        {
            return null;
        }

        float targetMarketValue = MatterRecomposeValueResolver.ResolveMarketValue(targetDef);
        if (targetMarketValue <= 0f)
        {
            return null;
        }

        float effectiveValuePerUnit = Mathf.Max(
            0.01f,
            MatterGlobalListsDatabase.EffectiveRecomposeValuePerUnit
        );
        float requiredUnitCount = Mathf.Max(0.001f, targetMarketValue / effectiveValuePerUnit);

        ThingFilter fixedIngredientFilter = new ThingFilter();
        fixedIngredientFilter.SetAllow(inputUnit, true);
        ThingFilter defaultIngredientFilter = new ThingFilter();
        defaultIngredientFilter.SetAllow(inputUnit, true);

        return new RecipeDef
        {
            defName = defName,
            label = "MEXY_MatterRecomposer_RecipeLabel".Translate(targetDef.LabelCap),
            description = "MEXY_MatterRecomposer_RecipeDesc".Translate(targetDef.LabelCap),
            jobString = "MEXY_MatterRecomposer_RecipeJob".Translate(targetDef.LabelCap),
            workerClass = typeof(RecipeWorker_MatterRecompose),
            workAmount = 180f,
            workSpeedStat = StatDefOf.GeneralLaborSpeed,
            workSkill = SkillDefOf.Crafting,
            workSkillLearnFactor = 0.2f,
            ingredients = new List<IngredientCount>(),
            products = new List<ThingDefCountClass> { new ThingDefCountClass(targetDef, 1) },
            fixedIngredientFilter = fixedIngredientFilter,
            defaultIngredientFilter = defaultIngredientFilter,
            modExtensions = new List<DefModExtension>
            {
                new MatterRecomposeRecipeExtension
                {
                    targetThingDef = targetDef,
                    requiredMatterUnits = requiredUnitCount,
                    manufactured = MatterDecomposeRecipeGenerator_Helpers.HasCategoryOrAncestor(
                        targetDef,
                        DefDatabase<ThingCategoryDef>.GetNamedSilentFail("Manufactured")
                    )
                }
            }
        };
    }
}

public static class MatterDecomposeRecipeGenerator_Helpers
{
    public static bool HasCategoryOrAncestor(ThingDef thingDef, ThingCategoryDef rootCategory)
    {
        if (thingDef?.thingCategories == null || rootCategory == null)
        {
            return false;
        }

        for (int i = 0; i < thingDef.thingCategories.Count; i++)
        {
            ThingCategoryDef current = thingDef.thingCategories[i];
            while (current != null)
            {
                if (current == rootCategory)
                {
                    return true;
                }

                current = current.parent;
            }
        }

        return false;
    }

    public static bool IsVanillaThingDef(ThingDef thingDef)
    {
        ModContentPack modContentPack = thingDef?.modContentPack;
        if (modContentPack == null)
        {
            return false;
        }

        string packageId =
            AccessTools.Property(modContentPack.GetType(), "PackageId")?.GetValue(modContentPack)
            as string;
        packageId ??=
            AccessTools
                .Property(modContentPack.GetType(), "PackageIdNonUnique")
                ?.GetValue(modContentPack) as string;
        packageId ??=
            AccessTools
                .Property(modContentPack.GetType(), "PackageIdPlayerFacing")
                ?.GetValue(modContentPack) as string;

        return !packageId.NullOrEmpty()
            && packageId.StartsWith("ludeon.rimworld", StringComparison.OrdinalIgnoreCase);
    }

    public static string SanitizeDefName(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "Unknown";
        }

        char[] chars = value.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            char c = chars[i];
            if (!char.IsLetterOrDigit(c) && c != '_')
            {
                chars[i] = '_';
            }
        }

        return new string(chars);
    }
}

[StaticConstructorOnStartup]
public static class MatterDecomposeRecipeGenerator
{
    private static readonly string LargeTableDefName = "MiliraExpandedXY_MatterDecomposer";
    private static readonly string PortableTableDefName =
        "MiliraExpandedXY_PortableMatterDecomposer";
    private static readonly bool LegacyDecomposeRecipesEnabled = false;

    static MatterDecomposeRecipeGenerator()
    {
        LongEventHandler.ExecuteWhenFinished(GenerateRecipes);
    }

    private static void GenerateRecipes()
    {
        // Decomposition is now driven by MatterDecomposer_Building storage, not work-table bills.
        if (!LegacyDecomposeRecipesEnabled)
        {
            return;
        }

        ThingDef largeTable = DefDatabase<ThingDef>.GetNamedSilentFail(LargeTableDefName);
        ThingDef portableTable = DefDatabase<ThingDef>.GetNamedSilentFail(PortableTableDefName);
        if (largeTable == null && portableTable == null)
        {
            return;
        }

        ThingCategoryDef rawCategory = DefDatabase<ThingCategoryDef>.GetNamedSilentFail(
            "ResourcesRaw"
        );
        ThingCategoryDef manufacturedCategory = DefDatabase<ThingCategoryDef>.GetNamedSilentFail(
            "Manufactured"
        );
        if (rawCategory == null && manufacturedCategory == null)
        {
            return;
        }

        foreach (ThingDef target in EnumerateTargets(rawCategory, manufacturedCategory))
        {
            bool raw = MatterDecomposeRecipeGenerator_Helpers.HasCategoryOrAncestor(target, rawCategory);
            bool manufactured = MatterDecomposeRecipeGenerator_Helpers.HasCategoryOrAncestor(
                target,
                manufacturedCategory
            );

            RecipeDef recipe = BuildRecipe(target, manufactured);
            if (recipe == null)
            {
                continue;
            }

            recipe.recipeUsers = new List<ThingDef>();
            if (largeTable != null)
            {
                recipe.recipeUsers.Add(largeTable);
            }

            if (portableTable != null && raw)
            {
                recipe.recipeUsers.Add(portableTable);
            }

            if (recipe.recipeUsers.Count == 0)
            {
                continue;
            }

            DefGenerator.AddImpliedDef(recipe);
        }
    }

    private static IEnumerable<ThingDef> EnumerateTargets(
        ThingCategoryDef rawCategory,
        ThingCategoryDef manufacturedCategory
    )
    {
        return DefDatabase<ThingDef>
            .AllDefsListForReading.Where(def =>
                def != null
                && def.category == ThingCategory.Item
                && def.BaseMarketValue > 0f
                && MatterDecomposeRecipeGenerator_Helpers.IsVanillaThingDef(def)
                && !MatterDecomposeValueResolver.IsBlacklisted(def)
                && (
                    MatterDecomposeRecipeGenerator_Helpers.HasCategoryOrAncestor(def, rawCategory)
                    || MatterDecomposeRecipeGenerator_Helpers.HasCategoryOrAncestor(
                        def,
                        manufacturedCategory
                    )
                )
            )
            .OrderBy(def => def.label ?? def.defName);
    }

    private static RecipeDef BuildRecipe(ThingDef targetDef, bool manufactured)
    {
        string defName =
            "MEXY_MatterDecompose_"
            + MatterDecomposeRecipeGenerator_Helpers.SanitizeDefName(targetDef.defName);
        if (DefDatabase<RecipeDef>.GetNamedSilentFail(defName) != null)
        {
            return null;
        }

        IngredientCount ingredient = new IngredientCount();
        ingredient.SetBaseCount(1f);
        ingredient.filter.SetAllow(targetDef, true);
        ThingFilter fixedIngredientFilter = new ThingFilter();
        fixedIngredientFilter.SetAllow(targetDef, true);
        ThingFilter defaultIngredientFilter = new ThingFilter();
        defaultIngredientFilter.SetAllow(targetDef, true);

        RecipeDef recipe = new RecipeDef
        {
            defName = defName,
            label = "MEXY_MatterDecomposer_RecipeLabel".Translate(targetDef.LabelCap),
            description = "MEXY_MatterDecomposer_RecipeDesc".Translate(targetDef.LabelCap),
            jobString = "MEXY_MatterDecomposer_RecipeJob".Translate(targetDef.LabelCap),
            workerClass = typeof(RecipeWorker_MatterDecompose),
            workAmount = 120f,
            workSpeedStat = StatDefOf.GeneralLaborSpeed,
            workSkill = SkillDefOf.Crafting,
            workSkillLearnFactor = 0.15f,
            ingredients = new List<IngredientCount> { ingredient },
            products = new List<ThingDefCountClass>
            {
                new ThingDefCountClass(
                    DefDatabase<ThingDef>.GetNamed("MEXY_StandardMatterUnit"),
                    1
                ),
            },
            fixedIngredientFilter = fixedIngredientFilter,
            defaultIngredientFilter = defaultIngredientFilter,
            workerCounterClass = typeof(RecipeWorkerCounter_MatterDecomposerStoredUnits),
            modExtensions = new List<DefModExtension>
            {
                new MatterDecomposeRecipeExtension
                {
                    sourceThingDef = targetDef,
                    manufactured = manufactured,
                },
            },
        };
        return recipe;
    }

}
