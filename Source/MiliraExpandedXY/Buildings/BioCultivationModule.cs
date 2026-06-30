using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Buildings;

internal enum BioCultivationMode
{
    Slaughter,
    Products,
}

internal enum BioCultivationGrowthMode
{
    Grow = 0,
    Force = 1,
    Maintain = 2,
}

public class BioCultivationModule_Building : Building
{
    private const float FuelEpsilon = 0.0001f;
    private const float FuelCheckEpsilon = 0.0000001f;
    private const int SettlementIntervalTicks = 120;
    private string selectedEntryId;
    private ThingDef selectedAnimalDef;
    private BioCultivationMode mode = BioCultivationMode.Slaughter;
    private BioCultivationGrowthMode growthMode = BioCultivationGrowthMode.Grow;
    private float growthDays;
    private bool adult;
    private List<float> productProgressDays = new();

    private bool PowerAvailable
    {
        get
        {
            CompPowerTrader power = this.GetComp<CompPowerTrader>();
            return power == null || power.PowerOn;
        }
    }

    private bool SwitchOn
    {
        get
        {
            CompFlickable flickable = this.GetComp<CompFlickable>();
            return flickable == null || flickable.SwitchIsOn;
        }
    }

    protected override void Tick()
    {
        base.Tick();
        UpdatePowerConsumption();
        if (selectedAnimalDef?.race == null || !SwitchOn)
        {
            return;
        }
        if (!this.IsHashIntervalTick(SettlementIntervalTicks))
        {
            return;
        }

        CodexEntryRuntime entry = ResolveSelectedEntry();
        BioCultivationGrowthMode actualGrowthMode = EffectiveGrowthMode;
        if (adult && mode == BioCultivationMode.Slaughter && actualGrowthMode != BioCultivationGrowthMode.Maintain)
        {
            FinishGrowthCycle();
            return;
        }

        float baseMetabolismScale = ResolveMetabolismScale(entry);
        float metabolismScale = EffectiveMetabolismScale(baseMetabolismScale, actualGrowthMode);
        if (!TryConsumeFuelForTicks(baseMetabolismScale, metabolismScale, actualGrowthMode, SettlementIntervalTicks))
        {
            return;
        }

        float dayProgress = metabolismScale * SettlementIntervalTicks / GenDate.TicksPerDay;
        if (!adult)
        {
            growthDays += dayProgress;
            if (growthDays + FuelEpsilon >= DaysToAdult(selectedAnimalDef))
            {
                FinishGrowthCycle();
            }
            return;
        }

        EnsureProductProgressSlots();
        List<CompProperties> comps = selectedAnimalDef.comps;
        if (comps == null)
        {
            return;
        }

        float yieldScale = ProductYieldScale();
        for (int i = 0; i < comps.Count; i++)
        {
            CompProperties comp = comps[i];
            if (comp is CompProperties_Milkable milkable && milkable.milkDef != null && milkable.milkAmount > 0 && milkable.milkIntervalDays > 0f)
            {
                productProgressDays[i] += dayProgress;
                while (productProgressDays[i] + FuelEpsilon >= milkable.milkIntervalDays)
                {
                    productProgressDays[i] -= milkable.milkIntervalDays;
                    SpawnProducts(new List<ThingDefCountClass> { new(milkable.milkDef, CountFromYield(milkable.milkAmount * yieldScale)) });
                }
            }
            else if (comp is CompProperties_Shearable shearable && shearable.woolDef != null && shearable.woolAmount > 0 && shearable.shearIntervalDays > 0f)
            {
                productProgressDays[i] += dayProgress;
                while (productProgressDays[i] + FuelEpsilon >= shearable.shearIntervalDays)
                {
                    productProgressDays[i] -= shearable.shearIntervalDays;
                    SpawnProducts(new List<ThingDefCountClass> { new(shearable.woolDef, CountFromYield(shearable.woolAmount * yieldScale)) });
                }
            }
            else if (comp is CompProperties_EggLayer eggLayer && eggLayer.eggLayIntervalDays > 0f)
            {
                ThingDef eggDef = eggLayer.eggUnfertilizedDef ?? eggLayer.eggFertilizedDef;
                if (eggDef == null)
                {
                    continue;
                }

                productProgressDays[i] += dayProgress;
                while (productProgressDays[i] + FuelEpsilon >= eggLayer.eggLayIntervalDays)
                {
                    productProgressDays[i] -= eggLayer.eggLayIntervalDays;
                    int count = Rand.RangeInclusive(eggLayer.eggCountRange.min, eggLayer.eggCountRange.max);
                    SpawnProducts(new List<ThingDefCountClass> { new(eggDef, Mathf.Max(1, CountFromYield(count * yieldScale))) });
                }
            }
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref selectedEntryId, "selectedEntryId");
        Scribe_Defs.Look(ref selectedAnimalDef, "selectedAnimalDef");
        Scribe_Values.Look(ref mode, "mode", BioCultivationMode.Slaughter);
        Scribe_Values.Look(ref growthMode, "growthMode", BioCultivationGrowthMode.Grow);
        Scribe_Values.Look(ref growthDays, "growthDays", 0f);
        Scribe_Values.Look(ref adult, "adult", false);
        Scribe_Collections.Look(ref productProgressDays, "productProgressDays", LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            productProgressDays ??= new List<float>();
        }
    }

    public override string GetInspectString()
    {
        string text = base.GetInspectString();
        List<string> lines = new();
        if (selectedAnimalDef?.race == null)
        {
            lines.Add("MEXY_BioCultivation_NoAnimalSelected".Translate());
        }
        else
        {
            CodexEntryRuntime entry = ResolveSelectedEntry();
            BioCultivationGrowthMode actualGrowthMode = EffectiveGrowthMode;
            float baseMetabolismScale = ResolveMetabolismScale(entry);
            float metabolismScale = EffectiveMetabolismScale(baseMetabolismScale, actualGrowthMode);
            bool hasFuel = HasFuelForNextSettlement(baseMetabolismScale, metabolismScale, actualGrowthMode);
            float displayedMetabolismScale = hasFuel ? metabolismScale : 0f;
            float adultDays = DaysToAdult(selectedAnimalDef);
            float progress = adult || adultDays <= 0f ? 1f : Mathf.Clamp01(growthDays / adultDays);
            lines.Add("MEXY_BioCultivation_InspectAnimal".Translate(selectedAnimalDef.LabelCap));
            lines.Add("MEXY_BioCultivation_InspectMode".Translate(("MEXY_BioCultivation_Mode_" + mode).Translate()));
            lines.Add("MEXY_BioCultivation_InspectMetabolism".Translate(displayedMetabolismScale.ToStringPercent()));
            lines.Add("MEXY_BioCultivation_InspectDailyFuel".Translate(DailyFuelUse(baseMetabolismScale, metabolismScale, actualGrowthMode).ToString("0.##")));
            lines.Add(adult
                ? "MEXY_BioCultivation_InspectAdult".Translate()
                : "MEXY_BioCultivation_InspectGrowth".Translate(progress.ToStringPercent(), displayedMetabolismScale > 0f ? Mathf.Max(0f, (adultDays - growthDays) / displayedMetabolismScale).ToString("0.#") : "--"));
            if (!SwitchOn)
            {
                lines.Add("MEXY_BioCultivation_PausedNoPower".Translate());
            }
            else if (growthMode != actualGrowthMode)
            {
                lines.Add("MEXY_BioCultivation_InspectForcedMaintain".Translate());
            }
            else if (!hasFuel)
            {
                lines.Add("MEXY_BioCultivation_PausedNoFuel".Translate());
            }
            if (adult && mode == BioCultivationMode.Products && !HasAnyProduct(selectedAnimalDef))
            {
                lines.Add("MEXY_BioCultivation_NoProducts".Translate());
            }
        }

        string extra = string.Join("\n", lines);
        return text.NullOrEmpty() ? extra : text + "\n" + extra;
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (Gizmo gizmo in base.GetGizmos())
        {
            yield return gizmo;
        }

        yield return new Gizmo_BioCultivationModulePanel(this);

        if (!Prefs.DevMode || !DebugSettings.godMode)
        {
            yield break;
        }

        Command_Action debugGrowAdult = new()
        {
            defaultLabel = "Debug: grow adult",
            defaultDesc = "Set the current virtual specimen to adult growth.",
            action = DevGrowToAdult,
        };
        if (selectedAnimalDef?.race == null)
        {
            debugGrowAdult.Disable("No animal selected.");
        }
        yield return debugGrowAdult;

        Command_Action debugFillProducts = new()
        {
            defaultLabel = "Debug: fill products",
            defaultDesc = "Fill byproduct progress so the next running product tick emits byproducts.",
            action = DevFillProductProgress,
        };
        if (selectedAnimalDef?.race == null)
        {
            debugFillProducts.Disable("No animal selected.");
        }
        else if (!adult)
        {
            debugFillProducts.Disable("Specimen is not adult.");
        }
        else if (mode != BioCultivationMode.Products)
        {
            debugFillProducts.Disable("Not in byproduct mode.");
        }
        else if (!HasAnyProduct(selectedAnimalDef))
        {
            debugFillProducts.Disable("Selected animal has no byproducts.");
        }
        yield return debugFillProducts;
    }

    private void OpenAnimalSelectionMenu()
    {
        CodexManager manager = Current.Game?.GetComponent<CodexManager>();
        if (manager == null)
        {
            Messages.Message("MEXY_BioCultivation_CodexUnavailable".Translate(), this, MessageTypeDefOf.RejectInput, false);
            return;
        }

        Find.WindowStack.Add(new Dialog_CodexBrowser(ApplySelectedAnimal, ClearSelectedAnimal, selectedEntryId));
    }

    private void ApplySelectedAnimal(CodexEntryRuntime entry)
    {
        if (entry?.sourceDef is not ThingDef animalDef || animalDef.race == null || DaysToAdult(animalDef) <= 0f)
        {
            Messages.Message("MEXY_BioCultivation_PickerInvalidSelection".Translate(), this, MessageTypeDefOf.RejectInput, false);
            return;
        }

        selectedEntryId = entry.entryId;
        selectedAnimalDef = animalDef;
        growthDays = 0f;
        adult = false;
        productProgressDays.Clear();
        Messages.Message("MEXY_BioCultivation_SelectedAnimal".Translate(animalDef.LabelCap), this, MessageTypeDefOf.TaskCompletion, false);
    }

    private void ClearSelectedAnimal()
    {
        selectedEntryId = null;
        selectedAnimalDef = null;
        growthDays = 0f;
        adult = false;
        productProgressDays.Clear();
        Messages.Message("MEXY_BioCultivation_ClearedAnimal".Translate(), this, MessageTypeDefOf.TaskCompletion, false);
    }

    private void ToggleMode()
    {
        if (mode == BioCultivationMode.Slaughter && selectedAnimalDef?.race != null && !HasAnyProduct(selectedAnimalDef))
        {
            Messages.Message("MEXY_BioCultivation_NoProductsModeBlocked".Translate(selectedAnimalDef.LabelCap), this, MessageTypeDefOf.RejectInput, false);
            return;
        }
        mode = mode == BioCultivationMode.Slaughter ? BioCultivationMode.Products : BioCultivationMode.Slaughter;
    }

    private void ToggleGrowthMode()
    {
        growthMode = growthMode switch
        {
            BioCultivationGrowthMode.Grow => BioCultivationGrowthMode.Force,
            BioCultivationGrowthMode.Force => BioCultivationGrowthMode.Maintain,
            _ => BioCultivationGrowthMode.Grow,
        };
        UpdatePowerConsumption();
    }

    private void DevGrowToAdult()
    {
        if (selectedAnimalDef?.race == null)
        {
            return;
        }

        growthDays = DaysToAdult(selectedAnimalDef);
        adult = true;
        EnsureProductProgressSlots();
        Messages.Message("Debug: specimen set to adult.", this, MessageTypeDefOf.TaskCompletion, false);
    }

    private void DevFillProductProgress()
    {
        if (selectedAnimalDef?.comps == null || mode != BioCultivationMode.Products || !adult)
        {
            return;
        }

        EnsureProductProgressSlots();
        int filled = 0;
        for (int i = 0; i < selectedAnimalDef.comps.Count; i++)
        {
            float interval = selectedAnimalDef.comps[i] switch
            {
                CompProperties_Milkable milkable when milkable.milkDef != null && milkable.milkAmount > 0 => milkable.milkIntervalDays,
                CompProperties_Shearable shearable when shearable.woolDef != null && shearable.woolAmount > 0 => shearable.shearIntervalDays,
                CompProperties_EggLayer eggLayer when eggLayer.eggLayIntervalDays > 0f && (eggLayer.eggUnfertilizedDef != null || eggLayer.eggFertilizedDef != null) => eggLayer.eggLayIntervalDays,
                _ => 0f,
            };
            if (interval > 0f)
            {
                productProgressDays[i] = interval;
                filled++;
            }
        }

        Messages.Message("Debug: filled " + filled + " byproduct progress tracker(s).", this, MessageTypeDefOf.TaskCompletion, false);
    }

    private float ResolveMetabolismScale(CodexEntryRuntime entry)
    {
        if (entry == null)
        {
            return 0.5f;
        }

        CodexManager manager = Current.Game?.GetComponent<CodexManager>();
        if (manager?.GetLocalState(entry.entryId)?.discovered == true)
        {
            return 2f;
        }

        GlobalCodexEntryState globalState = manager?.GetGlobalState(entry.entryId);
        return globalState != null && (globalState.discovered || globalState.permanentlyUnlocked || globalState.uniqueSourceSaveCount > 0) ? 1f : 0.5f;
    }

    private BioCultivationGrowthMode EffectiveGrowthMode => growthMode == BioCultivationGrowthMode.Maintain || !PowerAvailable ? BioCultivationGrowthMode.Maintain : growthMode;

    private float EffectiveMetabolismScale(float baseScale, BioCultivationGrowthMode actualGrowthMode)
    {
        return actualGrowthMode switch
        {
            BioCultivationGrowthMode.Maintain => 0f,
            BioCultivationGrowthMode.Force => baseScale * 2f,
            _ => baseScale,
        };
    }

    private float DailyFuelUse(float baseMetabolismScale, float metabolismScale, BioCultivationGrowthMode actualGrowthMode)
    {
        if (selectedAnimalDef?.race == null)
        {
            return 0f;
        }
        if (actualGrowthMode == BioCultivationGrowthMode.Maintain)
        {
            return 0f;
        }

        float forceFuelScale = actualGrowthMode == BioCultivationGrowthMode.Force ? 1.5f : 1f;
        return selectedAnimalDef.race.baseHungerRate * metabolismScale * forceFuelScale;
    }

    private bool TryConsumeFuelForTicks(float baseMetabolismScale, float metabolismScale, BioCultivationGrowthMode actualGrowthMode, int ticks)
    {
        if (selectedAnimalDef?.race == null)
        {
            return false;
        }

        float amount = DailyFuelUse(baseMetabolismScale, metabolismScale, actualGrowthMode) * ticks / GenDate.TicksPerDay;
        if (amount <= 0f)
        {
            return true;
        }

        CompRefuelable refuelable = this.GetComp<CompRefuelable>();
        if (refuelable == null || refuelable.Fuel + FuelCheckEpsilon < amount)
        {
            return false;
        }

        refuelable.ConsumeFuel(amount);
        return true;
    }

    private void UpdatePowerConsumption()
    {
        CompPowerTrader power = this.GetComp<CompPowerTrader>();
        if (power == null)
        {
            return;
        }

        float basePower = power.Props.PowerConsumption;
        float powerScale = !SwitchOn || growthMode == BioCultivationGrowthMode.Maintain || !PowerAvailable
            ? 0f
            : growthMode == BioCultivationGrowthMode.Force ? 1.5f : 1f;
        power.PowerOutput = -basePower * powerScale;
    }

    private void FinishGrowthCycle()
    {
        if (selectedAnimalDef?.race == null)
        {
            return;
        }

        if (mode == BioCultivationMode.Slaughter)
        {
            SpawnProducts(BuildSlaughterProducts());
            Messages.Message("MEXY_BioCultivation_SlaughterComplete".Translate(selectedAnimalDef.LabelCap), this, MessageTypeDefOf.PositiveEvent, false);
            growthDays = 0f;
            adult = false;
            productProgressDays.Clear();
            return;
        }

        adult = true;
        growthDays = DaysToAdult(selectedAnimalDef);
        EnsureProductProgressSlots();
        Messages.Message("MEXY_BioCultivation_AdultReady".Translate(selectedAnimalDef.LabelCap), this, MessageTypeDefOf.PositiveEvent, false);
    }

    private void SpawnProducts(IEnumerable<ThingDefCountClass> products)
    {
        if (products == null || MapHeld == null)
        {
            return;
        }

        foreach (ThingDefCountClass product in products)
        {
            if (product?.thingDef == null || product.count <= 0)
            {
                continue;
            }

            int remaining = product.count;
            while (remaining > 0)
            {
                Thing thing = ThingMaker.MakeThing(product.thingDef);
                thing.stackCount = Mathf.Min(remaining, product.thingDef.stackLimit);
                remaining -= thing.stackCount;
                GenPlace.TryPlaceThing(thing, InteractionCell, MapHeld, ThingPlaceMode.Near);
            }
        }
    }

    private CodexEntryRuntime ResolveSelectedEntry()
    {
        if (selectedEntryId.NullOrEmpty())
        {
            return null;
        }
        return Current.Game?.GetComponent<CodexManager>()?.GetEntry(selectedEntryId);
    }

    private bool HasFuelForNextSettlement(float baseMetabolismScale, float metabolismScale, BioCultivationGrowthMode actualGrowthMode)
    {
        if (selectedAnimalDef?.race == null)
        {
            return false;
        }

        float amount = DailyFuelUse(baseMetabolismScale, metabolismScale, actualGrowthMode) * SettlementIntervalTicks / GenDate.TicksPerDay;
        if (amount <= 0f)
        {
            return true;
        }

        CompRefuelable refuelable = this.GetComp<CompRefuelable>();
        return refuelable != null && refuelable.Fuel + FuelCheckEpsilon >= amount;
    }

    private float ProductYieldScale()
    {
        int recordCount = ProductDiscoveryRecordCount();
        return Mathf.Min(1.25f, 1f + recordCount * 0.01f);
    }

    private int ProductDiscoveryRecordCount()
    {
        if (selectedEntryId.NullOrEmpty())
        {
            return 0;
        }

        CodexManager manager = Current.Game?.GetComponent<CodexManager>();
        int recordCount = manager?.GetGlobalDiscoveryRecords(selectedEntryId)?.Count ?? 0;
        if (manager?.localDatabase?.GetDiscoveryRecord(selectedEntryId) != null)
        {
            recordCount++;
        }
        return recordCount;
    }

    private void EnsureProductProgressSlots()
    {
        productProgressDays ??= new List<float>();
        int count = selectedAnimalDef?.comps?.Count ?? 0;
        while (productProgressDays.Count < count)
        {
            productProgressDays.Add(0f);
        }
        if (productProgressDays.Count > count)
        {
            productProgressDays.RemoveRange(count, productProgressDays.Count - count);
        }
    }

    private List<ThingDefCountClass> BuildSlaughterProducts()
    {
        List<ThingDefCountClass> products = new();
        if (selectedAnimalDef?.race == null)
        {
            return products;
        }

        float yieldScale = ProductYieldScale();
        if (selectedAnimalDef.race.hasMeat && selectedAnimalDef.race.meatDef != null)
        {
            int meatCount = CountFromYield(selectedAnimalDef.GetStatValueAbstract(StatDefOf.MeatAmount) * yieldScale);
            if (meatCount > 0)
            {
                products.Add(new ThingDefCountClass(selectedAnimalDef.race.meatDef, meatCount));
            }
        }

        if (selectedAnimalDef.race.leatherDef != null)
        {
            int leatherCount = CountFromYield(selectedAnimalDef.GetStatValueAbstract(StatDefOf.LeatherAmount) * yieldScale);
            if (leatherCount > 0)
            {
                products.Add(new ThingDefCountClass(selectedAnimalDef.race.leatherDef, leatherCount));
            }
        }

        return products;
    }

    private List<ThingDefCountClass> BuildExpectedProductsForDisplay()
    {
        List<ThingDefCountClass> products = new();
        if (selectedAnimalDef?.race == null)
        {
            return products;
        }

        return BuildExpectedProductsForDisplay(mode);
    }

    private List<ThingDefCountClass> BuildExpectedProductsForDisplay(BioCultivationMode displayMode)
    {
        List<ThingDefCountClass> products = new();
        if (selectedAnimalDef?.race == null)
        {
            return products;
        }

        float yieldScale = ProductYieldScale();
        if (displayMode == BioCultivationMode.Slaughter)
        {
            if (selectedAnimalDef.race.hasMeat && selectedAnimalDef.race.meatDef != null)
            {
                int meatCount = CountFromYield(selectedAnimalDef.GetStatValueAbstract(StatDefOf.MeatAmount) * yieldScale);
                if (meatCount > 0)
                {
                    products.Add(new ThingDefCountClass(selectedAnimalDef.race.meatDef, meatCount));
                }
            }

            if (selectedAnimalDef.race.leatherDef != null)
            {
                int leatherCount = CountFromYield(selectedAnimalDef.GetStatValueAbstract(StatDefOf.LeatherAmount) * yieldScale);
                if (leatherCount > 0)
                {
                    products.Add(new ThingDefCountClass(selectedAnimalDef.race.leatherDef, leatherCount));
                }
            }
            return products;
        }

        List<CompProperties> comps = selectedAnimalDef.comps;
        if (comps == null)
        {
            return products;
        }

        for (int i = 0; i < comps.Count; i++)
        {
            if (comps[i] is CompProperties_Milkable milkable && milkable.milkDef != null && milkable.milkAmount > 0 && milkable.milkIntervalDays > 0f)
            {
                products.Add(new ThingDefCountClass(milkable.milkDef, CountFromYield(milkable.milkAmount * yieldScale)));
            }
            else if (comps[i] is CompProperties_Shearable shearable && shearable.woolDef != null && shearable.woolAmount > 0 && shearable.shearIntervalDays > 0f)
            {
                products.Add(new ThingDefCountClass(shearable.woolDef, CountFromYield(shearable.woolAmount * yieldScale)));
            }
            else if (comps[i] is CompProperties_EggLayer eggLayer && eggLayer.eggLayIntervalDays > 0f)
            {
                ThingDef eggDef = eggLayer.eggUnfertilizedDef ?? eggLayer.eggFertilizedDef;
                if (eggDef != null)
                {
                    int count = Mathf.RoundToInt((eggLayer.eggCountRange.min + eggLayer.eggCountRange.max) * 0.5f);
                    products.Add(new ThingDefCountClass(eggDef, Mathf.Max(1, CountFromYield(count * yieldScale))));
                }
            }
        }

        return products;
    }

    private float FirstProductProgress()
    {
        if (selectedAnimalDef?.comps == null)
        {
            return 0f;
        }

        EnsureProductProgressSlots();
        float best = 0f;
        for (int i = 0; i < selectedAnimalDef.comps.Count; i++)
        {
            CompProperties comp = selectedAnimalDef.comps[i];
            float interval = comp switch
            {
                CompProperties_Milkable milkable when milkable.milkDef != null && milkable.milkAmount > 0 => milkable.milkIntervalDays,
                CompProperties_Shearable shearable when shearable.woolDef != null && shearable.woolAmount > 0 => shearable.shearIntervalDays,
                CompProperties_EggLayer eggLayer when eggLayer.eggUnfertilizedDef != null || eggLayer.eggFertilizedDef != null => eggLayer.eggLayIntervalDays,
                _ => 0f,
            };
            if (interval > 0f)
            {
                best = Mathf.Max(best, Mathf.Clamp01(productProgressDays[i] / interval));
            }
        }

        return best;
    }

    private static int CountFromYield(float value)
    {
        return Mathf.CeilToInt(Mathf.Max(0f, value));
    }

    private static float DaysToAdult(ThingDef animalDef)
    {
        List<LifeStageAge> stages = animalDef?.race?.lifeStageAges;
        return stages != null && stages.Count > 1 ? stages[stages.Count - 1].minAge * 60f : 0f;
    }

    private static bool HasAnyProduct(ThingDef animalDef)
    {
        List<CompProperties> comps = animalDef?.comps;
        if (comps == null)
        {
            return false;
        }

        for (int i = 0; i < comps.Count; i++)
        {
            if (comps[i] is CompProperties_Milkable milkable && milkable.milkDef != null && milkable.milkAmount > 0 && milkable.milkIntervalDays > 0f)
            {
                return true;
            }
            if (comps[i] is CompProperties_Shearable shearable && shearable.woolDef != null && shearable.woolAmount > 0 && shearable.shearIntervalDays > 0f)
            {
                return true;
            }
            if (comps[i] is CompProperties_EggLayer eggLayer && eggLayer.eggLayIntervalDays > 0f && (eggLayer.eggUnfertilizedDef != null || eggLayer.eggFertilizedDef != null))
            {
                return true;
            }
        }

        return false;
    }

    [StaticConstructorOnStartup]
    private sealed class Gizmo_BioCultivationModulePanel : Gizmo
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
        private static readonly Color ColorHeaderAccent = new(34f / 255f, 211f / 255f, 238f / 255f, 1f);
        private static readonly Color ColorHeaderSubtitle = new(144f / 255f, 161f / 255f, 185f / 255f, 1f);
        private static readonly Color ColorSelectedFill = new(34f / 255f, 211f / 255f, 238f / 255f, 0.2f);
        private static readonly Texture2D GrowthFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.62f));
        private static readonly Texture2D ProductFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(31f / 255f, 190f / 255f, 214f / 255f, 0.55f));
        private static readonly Texture2D EmptyBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.9f));
        private readonly BioCultivationModule_Building module;

        public Gizmo_BioCultivationModulePanel(BioCultivationModule_Building module)
        {
            this.module = module;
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
            DrawAnimalIcon(iconRect);
            TooltipHandler.TipRegion(iconRect, AnimalTooltip);

            float buttonX = iconRect.xMax + Padding;
            Rect selectButton = new(buttonX, iconRect.y, ButtonWidth, ButtonHeight);
            if (DrawCodexButton(selectButton, "MEXY_BioCultivation_GizmoSelect".Translate(), false))
            {
                module.OpenAnimalSelectionMenu();
            }
            TooltipHandler.TipRegion(selectButton, "MEXY_BioCultivation_GizmoSelectTooltip".Translate());

            float mainX = buttonX + ButtonWidth + Padding;
            Rect content = new(mainX, panel.y + Padding, panel.xMax - mainX - Padding, panel.height - Padding * 2f);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            float headerY = selectButton.center.y - 9f;
            float headerWidth = Mathf.Min(190f, content.width * 0.48f);
            Widgets.Label(new Rect(content.x, headerY, headerWidth, 18f), HeaderText);
            GUI.color = ColorHeaderSubtitle;
            Widgets.Label(new Rect(content.x + headerWidth + Padding, headerY, content.width - headerWidth - Padding, 18f), ProductsText);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;

            Rect modeButton = new(buttonX, selectButton.yMax + ButtonGap, ButtonWidth, ButtonHeight);
            Rect growthModeButton = new(buttonX, modeButton.yMax + ButtonGap, ButtonWidth, ButtonHeight);
            if (DrawCodexButton(modeButton, ("MEXY_BioCultivation_Mode_" + module.mode).Translate(), true))
            {
                module.ToggleMode();
            }
            TooltipHandler.TipRegion(modeButton, "MEXY_BioCultivation_GizmoOutputModeTooltip".Translate(("MEXY_BioCultivation_Mode_" + module.mode).Translate()));
            if (DrawCodexButton(growthModeButton, ("MEXY_BioCultivation_GrowthMode_" + module.growthMode).Translate(), module.growthMode != BioCultivationGrowthMode.Grow))
            {
                module.ToggleGrowthMode();
            }
            TooltipHandler.TipRegion(growthModeButton, "MEXY_BioCultivation_GizmoGrowthModeTooltip".Translate(("MEXY_BioCultivation_GrowthMode_" + module.growthMode).Translate()));

            Rect productBarRect = new(content.x, modeButton.center.y - BarHeight * 0.5f, content.width, BarHeight);
            DrawProgressBar(productBarRect, ProductProgressFill, ProductProgressLabel, ProductFillTex);

            Rect growthBarRect = new(content.x, growthModeButton.center.y - BarHeight * 0.5f, content.width, BarHeight);
            DrawProgressBar(growthBarRect, GrowthProgressFill, GrowthProgressLabel, GrowthFillTex);

            TooltipHandler.TipRegion(content, TooltipText);
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            GUI.color = oldColor;
            return new GizmoResult(GizmoState.Clear);
        }

        private string HeaderText
        {
            get
            {
                if (module.selectedAnimalDef?.race == null)
                {
                    return "MEXY_BioCultivation_GizmoIdle".Translate();
                }
                CodexEntryRuntime entry = module.ResolveSelectedEntry();
                BioCultivationGrowthMode actualGrowthMode = module.EffectiveGrowthMode;
                float baseMetabolism = module.ResolveMetabolismScale(entry);
                float metabolism = module.EffectiveMetabolismScale(baseMetabolism, actualGrowthMode);
                return "MEXY_BioCultivation_GizmoHeader".Translate(
                    module.selectedAnimalDef.LabelCap,
                    (module.HasFuelForNextSettlement(baseMetabolism, metabolism, actualGrowthMode) ? metabolism : 0f).ToStringPercent(),
                    module.ProductYieldScale().ToStringPercent()
                );
            }
        }

        private string StatusText
        {
            get
            {
                if (module.selectedAnimalDef?.race == null)
                {
                    return "MEXY_BioCultivation_NoAnimalSelected".Translate();
                }
                if (!module.SwitchOn)
                {
                    return "MEXY_BioCultivation_PausedNoPower".Translate();
                }
                BioCultivationGrowthMode actualGrowthMode = module.EffectiveGrowthMode;
                if (module.growthMode != actualGrowthMode)
                {
                    return "MEXY_BioCultivation_InspectForcedMaintain".Translate();
                }
                float baseMetabolism = module.ResolveMetabolismScale(module.ResolveSelectedEntry());
                float metabolism = module.EffectiveMetabolismScale(baseMetabolism, actualGrowthMode);
                if (!module.HasFuelForNextSettlement(baseMetabolism, metabolism, actualGrowthMode))
                {
                    return "MEXY_BioCultivation_PausedNoFuel".Translate();
                }
                return "";
            }
        }

        private float GrowthProgressFill
        {
            get
            {
                if (module.selectedAnimalDef?.race == null)
                {
                    return 0f;
                }
                if (!module.adult)
                {
                    float adultDays = DaysToAdult(module.selectedAnimalDef);
                    return adultDays > 0f ? Mathf.Clamp01(module.growthDays / adultDays) : 0f;
                }
                return 1f;
            }
        }

        private string GrowthProgressLabel
        {
            get
            {
                if (module.selectedAnimalDef?.race == null)
                {
                    return "MEXY_BioCultivation_GizmoDormant".Translate();
                }
                if (!module.adult)
                {
                    return "MEXY_BioCultivation_GizmoGrowth".Translate(GrowthProgressFill.ToStringPercent());
                }
                return "MEXY_BioCultivation_GizmoAdultReady".Translate();
            }
        }

        private float ProductProgressFill
        {
            get
            {
                if (module.selectedAnimalDef?.race == null || !HasAnyProduct(module.selectedAnimalDef))
                {
                    return 0f;
                }
                return module.adult && module.mode == BioCultivationMode.Products ? module.FirstProductProgress() : 0f;
            }
        }

        private string ProductProgressLabel
        {
            get
            {
                if (module.selectedAnimalDef?.race == null)
                {
                    return "MEXY_BioCultivation_GizmoNoSelectionProducts".Translate();
                }
                if (!HasAnyProduct(module.selectedAnimalDef))
                {
                    return "MEXY_BioCultivation_GizmoNoProductBar".Translate();
                }
                return "MEXY_BioCultivation_GizmoProductProgress".Translate(ProductProgressFill.ToStringPercent());
            }
        }

        private string ProductsText
        {
            get
            {
                List<ThingDefCountClass> products = module.BuildExpectedProductsForDisplay();
                if (products.Count == 0)
                {
                    return module.selectedAnimalDef?.race == null
                        ? "MEXY_BioCultivation_GizmoNoSelectionProducts".Translate()
                        : "MEXY_BioCultivation_NoProducts".Translate();
                }

                List<string> parts = new();
                for (int i = 0; i < products.Count && i < 3; i++)
                {
                    parts.Add(products[i].thingDef.LabelCap + " x" + products[i].count);
                }
                if (products.Count > 3)
                {
                    parts.Add("...");
                }
                return "MEXY_BioCultivation_GizmoProducts".Translate(string.Join(", ", parts));
            }
        }

        private string TooltipText
        {
            get
            {
                if (module.selectedAnimalDef?.race == null)
                {
                    return "MEXY_BioCultivation_NoAnimalSelected".Translate();
                }

                CodexEntryRuntime entry = module.ResolveSelectedEntry();
                string discoveryKey = "MEXY_BioCultivation_GizmoDiscoveryNever";
                if (entry != null)
                {
                    CodexManager manager = Current.Game?.GetComponent<CodexManager>();
                    if (manager?.GetLocalState(entry.entryId)?.discovered == true)
                    {
                        discoveryKey = "MEXY_BioCultivation_GizmoDiscoveryLocal";
                    }
                    else
                    {
                        GlobalCodexEntryState globalState = manager?.GetGlobalState(entry.entryId);
                        if (globalState != null && (globalState.discovered || globalState.permanentlyUnlocked || globalState.uniqueSourceSaveCount > 0))
                        {
                            discoveryKey = "MEXY_BioCultivation_GizmoDiscoveryGlobal";
                        }
                    }
                }

                List<string> lines = new()
                {
                    HeaderText,
                    discoveryKey.Translate(),
                    "MEXY_BioCultivation_GizmoDiscoveryRecords".Translate(module.ProductDiscoveryRecordCount(), module.ProductYieldScale().ToStringPercent()),
                    "MEXY_BioCultivation_GizmoSlaughterProducts".Translate(FormatProductList(module.BuildExpectedProductsForDisplay(BioCultivationMode.Slaughter))),
                    "MEXY_BioCultivation_GizmoByproducts".Translate(FormatProductList(module.BuildExpectedProductsForDisplay(BioCultivationMode.Products))),
                };
                if (!StatusText.NullOrEmpty())
                {
                    lines.Insert(1, StatusText);
                }
                return string.Join("\n", lines);
            }
        }

        private string AnimalTooltip => module.selectedAnimalDef?.race == null
            ? "MEXY_BioCultivation_NoAnimalSelected".Translate()
            : module.selectedAnimalDef.LabelCap + "\n\n" + module.selectedAnimalDef.description;

        private string FormatProductList(List<ThingDefCountClass> products)
        {
            if (products == null || products.Count == 0)
            {
                return "MEXY_BioCultivation_NoProducts".Translate();
            }

            List<string> parts = new();
            for (int i = 0; i < products.Count; i++)
            {
                parts.Add(products[i].thingDef.LabelCap + " x" + products[i].count);
            }
            return string.Join(", ", parts);
        }

        private void DrawAnimalIcon(Rect rect)
        {
            DrawCodexFrame(rect, ColorToolbarFill, ColorPanelBorder, ColorCornerTrim, 8f, 2f);
            Texture2D icon = module.ResolveSelectedEntry() is CodexEntryRuntime entry
                ? CodexUIUtility.GetEntryIcon(entry)
                : module.selectedAnimalDef?.uiIcon;
            if (icon != null)
            {
                GUI.DrawTexture(rect.ContractedBy(4f), icon, ScaleMode.ScaleToFit);
            }
            else
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                Text.Font = GameFont.Tiny;
                Widgets.Label(rect, "?");
                Text.Anchor = TextAnchor.UpperLeft;
            }
        }

        private bool DrawCodexButton(Rect rect, string label, bool selected)
        {
            DrawCodexFrame(
                rect,
                selected ? ColorSelectedFill : ColorToolbarFill,
                Mouse.IsOver(rect) ? ColorBorderHover : ColorPanelBorder,
                selected ? ColorHeaderAccent : ColorCornerTrim,
                8f,
                2f
            );
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Tiny;
            GUI.color = selected ? ColorHeaderAccent : Color.white;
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
