using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Buildings;

public class LifeEssenceExtractor_Building : Building, IHaulDestination, IHaulEnroute, IThingHolder
{
    private static StorageSettings nutrientParentSettings;
    private static ThingCategoryDef foodCategory;
    private static ThingCategoryDef rawFoodCategory;
    private static ThingCategoryDef medicineCategory;
    private static ThingCategoryDef drugsCategory;
    private static ThingDef hemogenPackDef;
    private static ThingDef herbalMedicineDef;

    private StorageSettings settings;
    private bool storagePriorityInitialized;
    private ThingOwner<Thing> innerContainer;

    public bool StorageTabVisible => true;

    public bool HaulDestinationEnabled => true;

    public LifeEssenceExtractor_Building()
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
        return NutrientParentSettings();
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
            && GetComp<LifeEssenceExtractor_ThingComp>()?.CanConvert(t) == true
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

    internal void AppendStoredIngredients(List<Thing> outThings)
    {
        outThings.AddRange(innerContainer);
    }

    internal void AbsorbSpawnedIngredientsInOccupiedCells()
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

        LifeEssenceExtractor_ThingComp comp = GetComp<LifeEssenceExtractor_ThingComp>();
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

    internal static StorageSettings NutrientParentSettings()
    {
        if (nutrientParentSettings != null)
        {
            return nutrientParentSettings;
        }

        nutrientParentSettings = new StorageSettings(null);
        foreach (ThingDef thingDef in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (CanEverHaveNutrition(thingDef))
            {
                nutrientParentSettings.filter.SetAllow(thingDef, true);
            }
        }

        return nutrientParentSettings;
    }

    private static bool CanEverHaveNutrition(ThingDef thingDef)
    {
        if (thingDef == null || thingDef.category != ThingCategory.Item)
        {
            return false;
        }

        if (!thingDef.EverStorable(willMinifyIfPossible: true))
        {
            return false;
        }

        if (thingDef.IsCorpse)
        {
            return true;
        }

        if (IsExcludedManufacturedInput(thingDef))
        {
            return IsHerbalMedicine(thingDef);
        }

        if (IsInFoodCategory(thingDef))
        {
            return IsAllowedFoodInput(thingDef);
        }

        return thingDef.IsNutritionGivingIngestible
            || thingDef.GetStatValueAbstract(StatDefOf.Nutrition) > 0f;
    }

    internal static bool IsAllowedFoodInput(ThingDef thingDef)
    {
        ThingCategoryDef rawFood = rawFoodCategory ??= DefDatabase<ThingCategoryDef>.GetNamedSilentFail("FoodRaw");
        return thingDef != null
            && (IsHemogenPack(thingDef) || IsInThingCategory(thingDef, rawFood));
    }

    internal static bool IsHemogenPack(ThingDef thingDef)
    {
        ThingDef hemogenPack = hemogenPackDef ??= DefDatabase<ThingDef>.GetNamedSilentFail("HemogenPack");
        return thingDef != null && thingDef == hemogenPack;
    }

    internal static bool IsExcludedManufacturedInput(ThingDef thingDef)
    {
        ThingCategoryDef medicine = medicineCategory ??= DefDatabase<ThingCategoryDef>.GetNamedSilentFail("Medicine");
        ThingCategoryDef drugs = drugsCategory ??= DefDatabase<ThingCategoryDef>.GetNamedSilentFail("Drugs");
        return IsInThingCategory(thingDef, medicine) || IsInThingCategory(thingDef, drugs);
    }

    internal static bool IsHerbalMedicine(ThingDef thingDef)
    {
        ThingDef herbalMedicine = herbalMedicineDef ??= DefDatabase<ThingDef>.GetNamedSilentFail("MedicineHerbal");
        return thingDef != null && thingDef == herbalMedicine;
    }

    internal static bool IsInFoodCategory(ThingDef thingDef)
    {
        ThingCategoryDef food = foodCategory ??= DefDatabase<ThingCategoryDef>.GetNamedSilentFail("Foods");
        return IsInThingCategory(thingDef, food);
    }

    private static bool IsInThingCategory(ThingDef thingDef, ThingCategoryDef categoryDef)
    {
        if (thingDef?.thingCategories == null || categoryDef == null)
        {
            return false;
        }

        for (int i = 0; i < thingDef.thingCategories.Count; i++)
        {
            ThingCategoryDef current = thingDef.thingCategories[i];
            while (current != null)
            {
                if (current == categoryDef)
                {
                    return true;
                }

                current = current.parent;
            }
        }

        return false;
    }
}

public class LifeEssenceExtractor_ThingComp : ThingComp
{
    private float storedLifeEssence;
    private float pendingNutrition;
    private ThingDef pendingNutritionSourceDef;
    private float lifeEssenceStockThreshold;
    private float cachedMapLifeEssenceStock = -1f;
    private int cachedMapLifeEssenceStockTick = -999999;
    private bool pausedByLifeEssenceStock;
    private Dictionary<SkillDef, float> storedSkillXp = new Dictionary<SkillDef, float>();
    private List<SkillDef> skillXpKeys;
    private List<float> skillXpValues;

    internal CompProperties_LifeEssenceExtractor Props =>
        (CompProperties_LifeEssenceExtractor)props;

    private LifeEssenceExtractor_Building Extractor => parent as LifeEssenceExtractor_Building;

    private float Capacity => Mathf.Max(1f, Props.capacity);

    internal float StoredLifeEssence => storedLifeEssence;

    internal float PendingNutrition => pendingNutrition;

    internal float CapacityForDisplay => Capacity;

    internal bool HasStoredSkillXp => storedSkillXp.Count > 0;

    internal float LifeEssenceStockThreshold => lifeEssenceStockThreshold;

    internal bool PausedByLifeEssenceStock => pausedByLifeEssenceStock;

    internal float MapLifeEssenceStockForDisplay
    {
        get
        {
            int ticks = Find.TickManager?.TicksGame ?? 0;
            if (cachedMapLifeEssenceStock < 0f
                || ticks - cachedMapLifeEssenceStockTick >= Mathf.Max(1, Props.stockCheckIntervalTicks))
            {
                return MapLifeEssenceStock();
            }

            return cachedMapLifeEssenceStock;
        }
    }

    internal ThingDef OutputThingDef =>
        Props.outputThingDef
        ?? Defof_MEXY.MEXY_LifeEssenceUnit
        ?? DefDatabase<ThingDef>.GetNamedSilentFail("MEXY_LifeEssenceUnit");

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
        if (lifeEssenceStockThreshold > 0f
            && pausedByLifeEssenceStock
            && parent.IsHashIntervalTick(Mathf.Max(1, Props.stockCheckIntervalTicks)))
        {
            RefreshStockPauseState();
        }

        if (parent.IsHashIntervalTick(Mathf.Max(1, Props.conversionIntervalTicks)))
        {
            Extractor?.AbsorbSpawnedIngredientsInOccupiedCells();
            TryConvertStoredThings(Mathf.Max(0f, Props.nutritionPerInterval));
        }
    }

    public override string CompInspectStringExtra()
    {
        string result = "MEXY_LifeEssenceExtractor_Stored".Translate(
            storedLifeEssence.ToString("F2"),
            Capacity.ToString("F0")
        );
        if (pendingNutrition > 0.0001f)
        {
            result += "\n" + "MEXY_LifeEssenceExtractor_Pending".Translate(pendingNutrition.ToString("F2"));
        }
        if (lifeEssenceStockThreshold > 0f)
        {
            result += "\n" + "MEXY_LifeEssenceExtractor_StockThresholdInspect".Translate(lifeEssenceStockThreshold.ToString("F0"));
            if (pausedByLifeEssenceStock)
            {
                result += "\n" + "MEXY_LifeEssenceExtractor_StockThresholdPaused".Translate();
            }
        }

        LifeEssenceExtractor_Building extractor = Extractor;
        if (Active && !pausedByLifeEssenceStock && (pendingNutrition > 0.0001f || extractor?.GetDirectlyHeldThings().Count > 0))
        {
            int interval = Mathf.Max(1, Props.conversionIntervalTicks);
            int elapsedTicks = parent.HashOffsetTicks() % interval;
            if (elapsedTicks < 0)
            {
                elapsedTicks += interval;
            }

            float progress = Mathf.Clamp01((float)elapsedTicks / interval);
            float secondsRemaining = (interval - elapsedTicks) / 60f;
            result += "\n" + "MEXY_LifeEssenceExtractor_CycleProgress".Translate(
                progress.ToStringPercent("F0"),
                secondsRemaining.ToString("F1")
            );
        }

        return result;
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref storedLifeEssence, "storedLifeEssence", 0f);
        Scribe_Values.Look(ref pendingNutrition, "pendingNutrition", 0f);
        Scribe_Defs.Look(ref pendingNutritionSourceDef, "pendingNutritionSourceDef");
        Scribe_Values.Look(ref lifeEssenceStockThreshold, "lifeEssenceStockThreshold", 0f);
        Scribe_Collections.Look(ref storedSkillXp, "storedSkillXp", LookMode.Def, LookMode.Value, ref skillXpKeys, ref skillXpValues);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            if (pendingNutrition <= 0.0001f)
            {
                pendingNutrition = 0f;
                pendingNutritionSourceDef = null;
            }
            lifeEssenceStockThreshold = Mathf.Max(0f, lifeEssenceStockThreshold);
            storedSkillXp ??= new Dictionary<SkillDef, float>();
            foreach (SkillDef skillDef in StandardMemoryStorageUnit.SkillDefsInDisplayOrder)
            {
                if (storedSkillXp.TryGetValue(skillDef, out float value) && value <= 0.0001f)
                {
                    storedSkillXp.Remove(skillDef);
                }
            }
        }
    }

    internal bool CanConvert(Thing thing)
    {
        if (thing == null || thing.Destroyed || thing.def == null)
        {
            return false;
        }

        if (Props.blacklistDefNames != null && Props.blacklistDefNames.Contains(thing.def.defName))
        {
            return false;
        }

        if (LifeEssenceExtractor_Building.IsExcludedManufacturedInput(thing.def)
            && !LifeEssenceExtractor_Building.IsHerbalMedicine(thing.def))
        {
            return false;
        }

        if (LifeEssenceExtractor_Building.IsInFoodCategory(thing.def)
            && !LifeEssenceExtractor_Building.IsAllowedFoodInput(thing.def))
        {
            return false;
        }

        return NutritionFor(thing) > 0f;
    }

    internal void TryConvertStoredThings(float maxNutritionToConvert)
    {
        LifeEssenceExtractor_Building extractor = Extractor;
        if (!Active || extractor?.Spawned != true || maxNutritionToConvert <= 0f)
        {
            return;
        }
        if (lifeEssenceStockThreshold > 0f && RefreshStockPauseState())
        {
            return;
        }

        float remaining = maxNutritionToConvert;
        if (pendingNutrition > 0f)
        {
            float converted = Mathf.Min(pendingNutrition, remaining);
            AddLifeEssence(converted);
            pendingNutrition -= converted;
            if (pendingNutrition <= 0.0001f)
            {
                pendingNutrition = 0f;
                pendingNutritionSourceDef = null;
            }
            remaining -= converted;
            if (lifeEssenceStockThreshold > 0f && RefreshStockPauseState())
            {
                return;
            }
            if (remaining <= 0.0001f)
            {
                return;
            }
        }

        StorageSettings storeSettings = extractor.GetStoreSettings();
        ThingOwner storedIngredients = extractor.GetDirectlyHeldThings();
        for (int i = storedIngredients.Count - 1; i >= 0; i--)
        {
            Thing thing = storedIngredients[i];
            if (!storeSettings.AllowedToAccept(thing) || !CanConvert(thing))
            {
                continue;
            }

            float unitNutrition = NutritionFor(thing);
            if (unitNutrition <= 0f)
            {
                continue;
            }

            if (unitNutrition <= remaining + 0.0001f)
            {
                int count = Mathf.Min(
                    thing.stackCount,
                    Mathf.FloorToInt((remaining + 0.0001f) / unitNutrition)
                );
                if (count <= 0)
                {
                    continue;
                }

                Thing consumed = thing.SplitOff(count);
                float gained = unitNutrition * count;
                AddLifeEssence(gained);
                remaining -= gained;
                StoreSkillMemoryFromConsumedThing(consumed);
                consumed.Destroy(DestroyMode.Vanish);
                if (lifeEssenceStockThreshold > 0f && RefreshStockPauseState())
                {
                    return;
                }
            }
            else
            {
                Thing consumed = thing.SplitOff(1);
                AddLifeEssence(remaining);
                pendingNutrition += unitNutrition - remaining;
                pendingNutritionSourceDef = consumed.def;
                remaining = 0f;
                StoreSkillMemoryFromConsumedThing(consumed);
                consumed.Destroy(DestroyMode.Vanish);
                if (lifeEssenceStockThreshold > 0f && RefreshStockPauseState())
                {
                    return;
                }
            }

            if (remaining <= 0.0001f)
            {
                return;
            }
        }
    }

    internal Gizmo CreatePanelGizmo()
    {
        return new Gizmo_LifeEssenceExtractorPanel(this);
    }

    internal void OpenStockThresholdMenu()
    {
        List<FloatMenuOption> options = new List<FloatMenuOption>
        {
            new FloatMenuOption("MEXY_LifeEssenceExtractor_StockThresholdDisable".Translate(), delegate
            {
                SetLifeEssenceStockThreshold(0f);
            }),
        };

        if (lifeEssenceStockThreshold > 0f)
        {
            float decreasedLarge = Mathf.Max(0f, lifeEssenceStockThreshold - 100f);
            float decreasedSmall = Mathf.Max(0f, lifeEssenceStockThreshold - 10f);
            options.Add(new FloatMenuOption("MEXY_LifeEssenceExtractor_StockThresholdDecrease".Translate("100", StockThresholdLabel(decreasedLarge)), delegate
            {
                SetLifeEssenceStockThreshold(decreasedLarge);
            }));
            options.Add(new FloatMenuOption("MEXY_LifeEssenceExtractor_StockThresholdDecrease".Translate("10", StockThresholdLabel(decreasedSmall)), delegate
            {
                SetLifeEssenceStockThreshold(decreasedSmall);
            }));
        }

        float[] presets = { 25f, 50f, 100f, 200f, 500f, 1000f, 2000f, 5000f };
        for (int i = 0; i < presets.Length; i++)
        {
            float preset = presets[i];
            options.Add(new FloatMenuOption("MEXY_LifeEssenceExtractor_StockThresholdSet".Translate(StockThresholdLabel(preset)), delegate
            {
                SetLifeEssenceStockThreshold(preset);
            }));
        }

        float increasedSmall = Mathf.Max(0f, lifeEssenceStockThreshold) + 10f;
        float increasedLarge = Mathf.Max(0f, lifeEssenceStockThreshold) + 100f;
        options.Add(new FloatMenuOption("MEXY_LifeEssenceExtractor_StockThresholdIncrease".Translate("10", StockThresholdLabel(increasedSmall)), delegate
        {
            SetLifeEssenceStockThreshold(increasedSmall);
        }));
        options.Add(new FloatMenuOption("MEXY_LifeEssenceExtractor_StockThresholdIncrease".Translate("100", StockThresholdLabel(increasedLarge)), delegate
        {
            SetLifeEssenceStockThreshold(increasedLarge);
        }));

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private void SetLifeEssenceStockThreshold(float value)
    {
        lifeEssenceStockThreshold = Mathf.Max(0f, value);
        pausedByLifeEssenceStock = false;
        if (lifeEssenceStockThreshold > 0f)
        {
            RefreshStockPauseState();
        }
    }

    private string StockThresholdLabel()
    {
        return StockThresholdLabel(lifeEssenceStockThreshold);
    }

    private string StockThresholdLabel(float value)
    {
        return value <= 0f
            ? "MEXY_LifeEssenceExtractor_StockThresholdDisabled".Translate()
            : value.ToString("F0");
    }

    private bool RefreshStockPauseState()
    {
        if (lifeEssenceStockThreshold <= 0f)
        {
            pausedByLifeEssenceStock = false;
            return false;
        }

        pausedByLifeEssenceStock = MapLifeEssenceStock() + 0.0001f >= lifeEssenceStockThreshold;
        return pausedByLifeEssenceStock;
    }

    private float MapLifeEssenceStock()
    {
        Map map = parent.MapHeld;
        ThingDef outputDef = OutputThingDef;
        if (map == null || outputDef == null)
        {
            return storedLifeEssence;
        }

        float total = 0f;
        List<Thing> spawnedUnits = map.listerThings.ThingsOfDef(outputDef);
        for (int i = 0; i < spawnedUnits.Count; i++)
        {
            total += Mathf.Max(0, spawnedUnits[i].stackCount);
        }

        List<Thing> extractors = map.listerThings.ThingsOfDef(parent.def);
        for (int i = 0; i < extractors.Count; i++)
        {
            if (extractors[i] is ThingWithComps thingWithComps)
            {
                LifeEssenceExtractor_ThingComp comp = thingWithComps.GetComp<LifeEssenceExtractor_ThingComp>();
                if (comp != null)
                {
                    total += Mathf.Max(0f, comp.StoredLifeEssence);
                }
            }
        }

        cachedMapLifeEssenceStock = total;
        cachedMapLifeEssenceStockTick = Find.TickManager?.TicksGame ?? 0;
        return total;
    }

    internal float StoredSkillXpFor(SkillDef skillDef)
    {
        return skillDef != null && storedSkillXp.TryGetValue(skillDef, out float value) ? value : 0f;
    }

    internal bool TryExtractMemoryUnit(IEnumerable<SkillDef> selectedSkills)
    {
        ThingDef memoryDef =
            Defof_MEXY.MEXY_StandardMemoryStorageUnit
            ?? DefDatabase<ThingDef>.GetNamedSilentFail("MEXY_StandardMemoryStorageUnit");
        Map map = parent.MapHeld;
        if (memoryDef == null || map == null)
        {
            return false;
        }

        Thing thing = ThingMaker.MakeThing(memoryDef);
        if (thing is not StandardMemoryStorageUnit memoryUnit)
        {
            thing.Destroy(DestroyMode.Vanish);
            return false;
        }

        foreach (SkillDef skillDef in StandardMemoryStorageUnit.SkillDefsInDisplayOrder)
        {
            if (selectedSkills == null || !selectedSkills.Contains(skillDef))
            {
                continue;
            }

            float stored = StoredSkillXpFor(skillDef);
            if (stored <= 0.0001f)
            {
                continue;
            }

            float extracted = Mathf.Min(5000f, stored);
            memoryUnit.SetStoredSkillXp(skillDef, extracted);
            stored -= extracted;
            if (stored <= 0.0001f)
            {
                storedSkillXp.Remove(skillDef);
            }
            else
            {
                storedSkillXp[skillDef] = stored;
            }
        }

        if (!memoryUnit.HasStoredSkillXp)
        {
            thing.Destroy(DestroyMode.Vanish);
            Messages.Message("MEXY_LifeEssenceExtractor_NoMemoryToExtract".Translate(), parent, MessageTypeDefOf.RejectInput);
            return false;
        }

        GenPlace.TryPlaceThing(memoryUnit, parent.InteractionCell, map, ThingPlaceMode.Near);
        Messages.Message("MEXY_LifeEssenceExtractor_MemoryExtracted".Translate(memoryUnit.LabelCap), parent, MessageTypeDefOf.PositiveEvent);
        return true;
    }

    internal void EjectStoredLifeEssenceUnits(int count)
    {
        int unitsToEject = Mathf.Min(count, Mathf.FloorToInt(storedLifeEssence));
        if (unitsToEject <= 0)
        {
            Messages.Message("MEXY_LifeEssenceExtractor_NoWholeUnits".Translate(), parent, MessageTypeDefOf.RejectInput);
            return;
        }

        if (EjectLifeEssenceUnits(unitsToEject))
        {
            storedLifeEssence -= unitsToEject;
            Messages.Message("MEXY_LifeEssenceExtractor_Ejected".Translate(unitsToEject), parent, MessageTypeDefOf.PositiveEvent);
        }
    }

    private void StoreSkillMemoryFromConsumedThing(Thing consumed)
    {
        if (consumed is not Corpse corpse || corpse.InnerPawn?.skills == null)
        {
            return;
        }

        Pawn pawn = corpse.InnerPawn;
        foreach (SkillRecord skill in pawn.skills.skills)
        {
            if (skill?.def == null)
            {
                continue;
            }

            float gained = (skill.XpTotalEarned + skill.xpSinceLastLevel) / 10f;
            if (skill.passion == Passion.Minor)
            {
                gained *= 1.15f;
            }
            else if (skill.passion == Passion.Major)
            {
                gained *= 1.3f;
            }

            if (gained > 0.0001f)
            {
                storedSkillXp[skill.def] = StoredSkillXpFor(skill.def) + gained;
            }
        }
    }

    private void AddLifeEssence(float amount)
    {
        storedLifeEssence = Mathf.Max(0f, storedLifeEssence + amount);
        while (storedLifeEssence + 0.0001f >= Capacity)
        {
            if (!EjectLifeEssenceUnits(Mathf.Max(1, Props.outputCount)))
            {
                break;
            }

            storedLifeEssence -= Capacity;
        }
    }

    private bool EjectLifeEssenceUnits(int count)
    {
        ThingDef outputDef = OutputThingDef;
        Map map = parent.MapHeld;
        if (outputDef == null || map == null || count <= 0)
        {
            return false;
        }

        IntVec3 dropCell = parent.InteractionCell;
        for (int remaining = count; remaining > 0; )
        {
            Thing stack = ThingMaker.MakeThing(outputDef);
            int stackCount = Mathf.Min(remaining, outputDef.stackLimit);
            stack.stackCount = stackCount;
            GenPlace.TryPlaceThing(stack, dropCell, map, ThingPlaceMode.Near);
            remaining -= stackCount;
        }

        return true;
    }

    private static float NutritionFor(Thing thing)
    {
        if (thing == null)
        {
            return 0f;
        }

        if (LifeEssenceExtractor_Building.IsHerbalMedicine(thing.def))
        {
            return 0.7f;
        }

        if (LifeEssenceExtractor_Building.IsHemogenPack(thing.def))
        {
            return 0.5f;
        }

        return Mathf.Max(0f, thing.GetStatValue(StatDefOf.Nutrition));
    }

    private Thing FirstQueuedIngredient()
    {
        LifeEssenceExtractor_Building extractor = Extractor;
        if (extractor == null)
        {
            return null;
        }

        StorageSettings storeSettings = extractor.GetStoreSettings();
        ThingOwner storedIngredients = extractor.GetDirectlyHeldThings();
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

    [StaticConstructorOnStartup]
    private sealed class Gizmo_LifeEssenceExtractorPanel : Gizmo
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
        private readonly LifeEssenceExtractor_ThingComp comp;
        private Thing queuedIngredientForDraw;

        public Gizmo_LifeEssenceExtractorPanel(LifeEssenceExtractor_ThingComp comp)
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

            if (DrawCodexButton(thresholdButton, "MEXY_LifeEssenceExtractor_GizmoThreshold".Translate(), comp.lifeEssenceStockThreshold > 0f))
            {
                comp.OpenStockThresholdMenu();
            }
            TooltipHandler.TipRegion(thresholdButton, "MEXY_LifeEssenceExtractor_GizmoThresholdTooltip".Translate(comp.StockThresholdLabel()));

            if (DrawCodexButton(ejectButton, "MEXY_LifeEssenceExtractor_Eject".Translate(), false))
            {
                comp.EjectStoredLifeEssenceUnits(Mathf.FloorToInt(comp.StoredLifeEssence));
            }
            TooltipHandler.TipRegion(ejectButton, "MEXY_LifeEssenceExtractor_EjectDesc".Translate());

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
            DrawProgressBar(storageBarRect, Mathf.Clamp01(comp.StoredLifeEssence / comp.CapacityForDisplay), StorageLabel, StorageFillTex);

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
                string stock = comp.MapLifeEssenceStockForDisplay.ToString("F1");
                return comp.lifeEssenceStockThreshold > 0f
                    ? "MEXY_LifeEssenceExtractor_GizmoMapStockWithThreshold".Translate(stock, comp.StockThresholdLabel())
                    : "MEXY_LifeEssenceExtractor_GizmoMapStockNoThreshold".Translate(stock);
            }
        }

        private string IngredientText
        {
            get
            {
                if (comp.pendingNutrition > 0.0001f)
                {
                    string source = comp.pendingNutritionSourceDef?.LabelCap
                        ?? "MEXY_LifeEssenceExtractor_GizmoPendingSourceUnknown".Translate();
                    return "MEXY_LifeEssenceExtractor_GizmoCurrent".Translate(source);
                }

                if (queuedIngredientForDraw != null)
                {
                    return "MEXY_LifeEssenceExtractor_GizmoQueued".Translate(queuedIngredientForDraw.LabelCap, queuedIngredientForDraw.stackCount);
                }

                return "MEXY_LifeEssenceExtractor_GizmoIdle".Translate();
            }
        }

        private bool HasWorkForDraw => comp.pendingNutrition > 0.0001f || queuedIngredientForDraw != null;

        private float ConversionProgressFill
        {
            get
            {
                if (!comp.Active || comp.pausedByLifeEssenceStock || !HasWorkForDraw)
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
                if (comp.PausedByLifeEssenceStock)
                {
                    return "MEXY_LifeEssenceExtractor_StockThresholdStatusPaused".Translate();
                }
                if (!comp.Active)
                {
                    return "MEXY_LifeEssenceExtractor_GizmoInactive".Translate();
                }
                if (!HasWorkForDraw)
                {
                    return "MEXY_LifeEssenceExtractor_GizmoNoIngredient".Translate();
                }

                return "MEXY_LifeEssenceExtractor_GizmoProgress".Translate(ConversionProgressFill.ToStringPercent());
            }
        }

        private string StorageLabel => "MEXY_LifeEssenceExtractor_GizmoStorage".Translate(
            comp.StoredLifeEssence.ToString("F2"),
            comp.CapacityForDisplay.ToString("F0")
        );

        private string TooltipText
        {
            get
            {
                List<string> lines = new()
                {
                    StockHeaderText,
                    StorageLabel,
                    "MEXY_LifeEssenceExtractor_StockThresholdGizmoDesc".Translate(
                        comp.StockThresholdLabel(),
                        comp.PausedByLifeEssenceStock ? "MEXY_LifeEssenceExtractor_StockThresholdStatusPaused".Translate() : "MEXY_LifeEssenceExtractor_StockThresholdStatusActive".Translate()
                    ),
                };
                if (comp.pendingNutrition > 0.0001f)
                {
                    lines.Add("MEXY_LifeEssenceExtractor_Pending".Translate(comp.pendingNutrition.ToString("F2")));
                }
                lines.Add(IngredientText);
                return string.Join("\n", lines);
            }
        }

        private string IngredientTooltip
        {
            get
            {
                if (comp.pendingNutritionSourceDef != null)
                {
                    return comp.pendingNutritionSourceDef.LabelCap + "\n\n" + comp.pendingNutritionSourceDef.description;
                }

                if (queuedIngredientForDraw != null)
                {
                    return queuedIngredientForDraw.LabelCap + "\n\n" + queuedIngredientForDraw.def.description;
                }

                return "MEXY_LifeEssenceExtractor_GizmoIdle".Translate();
            }
        }

        private void DrawIngredientIcon(Rect rect)
        {
            DrawCodexFrame(rect, ColorToolbarFill, ColorPanelBorder, ColorCornerTrim, 8f, 2f);
            Texture2D icon = comp.pendingNutritionSourceDef?.uiIcon ?? queuedIngredientForDraw?.def.uiIcon;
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

public class CompProperties_LifeEssenceExtractor : CompProperties
{
    public float capacity = 100f;
    public int outputCount = 100;
    public int conversionIntervalTicks = 300;
    public float nutritionPerInterval = 1f;
    public int stockCheckIntervalTicks = 120;
    public ThingDef outputThingDef;
    public List<string> blacklistDefNames = new List<string>();

    public CompProperties_LifeEssenceExtractor()
    {
        compClass = typeof(LifeEssenceExtractor_ThingComp);
    }
}

public class ITab_LifeEssenceExtractorContents : ITab_ContentsBase
{
    private readonly List<Thing> storedIngredients = new List<Thing>();

    private LifeEssenceExtractor_Building Extractor => SelThing as LifeEssenceExtractor_Building;

    public override IList<Thing> container
    {
        get
        {
            storedIngredients.Clear();
            Extractor?.AppendStoredIngredients(storedIngredients);
            return storedIngredients;
        }
    }

    public override bool IsVisible => Extractor != null && Extractor.Faction == Faction.OfPlayer;

    public override IntVec3 DropOffset => Extractor == null ? IntVec3.Zero : Extractor.InteractionCell - Extractor.Position;

    public override bool UseDiscardMessage => false;

    public ITab_LifeEssenceExtractorContents()
    {
        labelKey = "MEXY_LifeEssenceExtractor_ContentsTab";
        containedItemsKey = "MEXY_LifeEssenceExtractor_StoredIngredients";
    }
}
