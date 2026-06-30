using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Buildings;

internal class GeneCultivationCostReport
{
    internal GeneDef gene;
    internal float baseCost;
    internal float finalCost;
    internal int baseTicks;
    internal int finalTicks;
    internal bool discoveredInThisSave;
    internal int pastSaveDiscoveryRecords;
    internal float neverDiscoveredPenaltyFactor;
    internal float pastSaveDiscountFactor;
    internal float localTimeFactor;
}

public class GeneCultivator_ThingComp : ThingComp
{
    private const float FuelEpsilon = 0.0001f;

    private List<GeneDef> currentGenes = new();
    private int ticksRemaining;
    private int ticksTotal;

    internal bool IsCultivating => currentGenes != null && currentGenes.Count > 0 && ticksRemaining > 0;

    private bool PoweredOn
    {
        get
        {
            CompPowerTrader power = parent.GetComp<CompPowerTrader>();
            CompFlickable flickable = parent.GetComp<CompFlickable>();
            return (power == null || power.PowerOn) && (flickable == null || flickable.SwitchIsOn);
        }
    }

    public override void CompTick()
    {
        base.CompTick();
        if (!IsCultivating || !PoweredOn)
        {
            return;
        }

        ticksRemaining--;
        if (ticksRemaining <= 0)
        {
            FinishCultivation();
        }
    }

    public override string CompInspectStringExtra()
    {
        if (!IsCultivating)
        {
            return null;
        }

        float progress = ticksTotal > 0 ? 1f - ticksRemaining / (float)ticksTotal : 1f;
        string text = "MEXY_GeneCultivator_InspectCultivating".Translate(
            currentGenes.Count,
            ticksRemaining.ToStringTicksToPeriod(),
            progress.ToStringPercent()
        );
        if (!PoweredOn)
        {
            text += "\n" + "MEXY_GeneCultivator_PausedNoPower".Translate();
        }
        return text;
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Collections.Look(ref currentGenes, "currentGenes", LookMode.Def);
        Scribe_Values.Look(ref ticksRemaining, "ticksRemaining", 0);
        Scribe_Values.Look(ref ticksTotal, "ticksTotal", 0);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            currentGenes ??= new List<GeneDef>();
            currentGenes.RemoveAll(gene => gene == null);
        }
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (Gizmo gizmo in base.CompGetGizmosExtra())
        {
            yield return gizmo;
        }

        Command_Action openPicker = new()
        {
            defaultLabel = "MEXY_GeneCultivator_OpenPicker".Translate(),
            defaultDesc = "MEXY_GeneCultivator_OpenPickerDesc".Translate(),
            icon = ContentFinder<Texture2D>.Get("UI/Icons/Genes/GeneBackground_Endogene", reportFailure: false),
            action = OpenGeneCultivationPicker,
        };
        string disabled = CannotOpenPickerReason();
        if (disabled != null)
        {
            openPicker.Disable(disabled);
        }
        yield return openPicker;

        if (Prefs.DevMode && DebugSettings.godMode)
        {
            Command_Action debugFinish = new()
            {
                defaultLabel = "Debug: finish gene cultivation",
                action = FinishCultivation,
            };
            if (!IsCultivating)
            {
                debugFinish.Disable("No active cultivation.");
            }
            yield return debugFinish;
        }
    }

    private void OpenGeneCultivationPicker()
    {
        string reason = CannotOpenPickerReason();
        if (reason != null)
        {
            Messages.Message(reason, parent, MessageTypeDefOf.RejectInput, false);
            return;
        }

        List<GeneDef> genes = GeneCultivationUtility.EnumerableCultivableGenes().ToList();
        Find.WindowStack.Add(new Dialog_CodexBrowser(genes, entries =>
        {
            List<GeneDef> selectedGenes = entries?
                .Select(e => e?.sourceDef as GeneDef)
                .Where(gene => gene != null)
                .ToList();
            TryStartCultivation(selectedGenes);
        }, geneCultivationMode: true));
    }

    private string CannotOpenPickerReason()
    {
        if (!ModsConfig.BiotechActive)
        {
            return "MEXY_GeneAnalyzer_BiotechRequired".Translate();
        }
        if (IsCultivating)
        {
            return "MEXY_GeneCultivator_AlreadyCultivating".Translate();
        }
        if (parent.GetComp<CompRefuelable>() == null)
        {
            return "MEXY_GeneCultivator_NoFuelTank".Translate();
        }
        if (!GeneCultivationUtility.EnumerableCultivableGenes().Any())
        {
            return "MEXY_GeneCultivator_NoCultivableGenes".Translate();
        }
        return null;
    }

    internal bool TryStartCultivation(List<GeneDef> genes)
    {
        if (genes == null || genes.Count == 0 || IsCultivating)
        {
            return false;
        }

        List<GeneDef> selected = genes
            .Where(GeneCultivationUtility.ShouldIncludeGene)
            .Distinct()
            .ToList();
        if (selected.Count == 0)
        {
            Messages.Message("MEXY_GeneAnalyzer_PickerNoSelection".Translate(), parent, MessageTypeDefOf.RejectInput, false);
            return false;
        }

        for (int i = 0; i < selected.Count; i++)
        {
            for (int j = i + 1; j < selected.Count; j++)
            {
                if (selected[i].ConflictsWith(selected[j]))
                {
                    Messages.Message(
                        "MEXY_GeneCultivator_Conflict".Translate(selected[i].LabelCap, selected[j].LabelCap),
                        parent,
                        MessageTypeDefOf.RejectInput,
                        false
                    );
                    return false;
                }
            }
        }

        float cost = 0f;
        int durationTicks = 0;
        for (int i = 0; i < selected.Count; i++)
        {
            GeneCultivationCostReport report = GeneCultivationUtility.GetCultivationCostReport(selected[i]);
            cost += report.finalCost;
            durationTicks += report.finalTicks;
        }

        CompRefuelable refuelable = parent.GetComp<CompRefuelable>();
        if (refuelable == null || refuelable.Fuel + FuelEpsilon < cost)
        {
            Messages.Message(
                "MEXY_GeneCultivator_NotEnoughLifeEssence".Translate(cost.ToString("0.#")),
                parent,
                MessageTypeDefOf.RejectInput,
                false
            );
            return false;
        }

        if (cost > 0f)
        {
            refuelable.ConsumeFuel(cost);
        }
        currentGenes = selected;
        ticksTotal = Mathf.Max(1, durationTicks);
        ticksRemaining = ticksTotal;
        Messages.Message(
            "MEXY_GeneCultivator_Started".Translate(
                selected.Count,
                cost.ToString("0.#"),
                ticksTotal.ToStringTicksToPeriod()
            ),
            parent,
            MessageTypeDefOf.PositiveEvent,
            false
        );
        return true;
    }

    private void FinishCultivation()
    {
        List<GeneDef> finishedGenes = currentGenes?.Where(gene => gene != null).Distinct().ToList();
        currentGenes = new List<GeneDef>();
        ticksRemaining = 0;
        ticksTotal = 0;
        if (finishedGenes == null || finishedGenes.Count == 0 || parent.MapHeld == null)
        {
            return;
        }

        Thing xenogerm = GeneCultivationUtility.MakeXenogerm(finishedGenes);
        if (xenogerm == null)
        {
            return;
        }

        GenPlace.TryPlaceThing(xenogerm, parent.InteractionCell, parent.MapHeld, ThingPlaceMode.Near);
        Messages.Message(
            "MEXY_GeneCultivator_Completed".Translate(finishedGenes.Count),
            parent,
            MessageTypeDefOf.PositiveEvent,
            false
        );
    }
}

public class CompProperties_GeneCultivator : CompProperties
{
    public CompProperties_GeneCultivator()
    {
        compClass = typeof(GeneCultivator_ThingComp);
    }
}

internal static class GeneCultivationUtility
{
    internal const string InputLifeEssenceDefName = "MEXY_LifeEssenceUnit";
    private static List<GeneDef> cachedCultivableGenes;

    internal static IEnumerable<GeneDef> EnumerableCultivableGenes()
    {
        if (!ModsConfig.BiotechActive)
        {
            yield break;
        }

        cachedCultivableGenes ??= DefDatabase<GeneDef>
            .AllDefsListForReading
            .Where(ShouldIncludeGene)
            .ToList();
        List<GeneDef> genes = cachedCultivableGenes;
        for (int i = 0; i < genes.Count; i++)
        {
            GeneDef gene = genes[i];
            if (gene != null)
            {
                yield return gene;
            }
        }
    }

    internal static bool ShouldIncludeGene(GeneDef gene)
    {
        return gene != null && !gene.defName.NullOrEmpty() && !IsAppearanceOrBodyGene(gene);
    }

    internal static bool IsAppearanceOrBodyGene(GeneDef gene)
    {
        string displayCategoryDefName = gene.displayCategory?.defName;
        string displayCategoryLabel = gene.displayCategory?.label;
        bool cosmeticCategory =
            string.Equals(displayCategoryDefName, "Cosmetic", StringComparison.OrdinalIgnoreCase)
            || (
                displayCategoryDefName != null
                && displayCategoryDefName.StartsWith(
                    "Cosmetic_",
                    StringComparison.OrdinalIgnoreCase
                )
            );
        bool specialCategory =
            string.Equals(displayCategoryDefName, "Special", StringComparison.OrdinalIgnoreCase)
            || string.Equals(displayCategoryLabel, "Special", StringComparison.OrdinalIgnoreCase);
        bool bodySizeGene =
            gene.defName.IndexOf("BodySize", StringComparison.OrdinalIgnoreCase) >= 0
            || gene.defName.IndexOf("Body_Size", StringComparison.OrdinalIgnoreCase) >= 0
            || (gene.label?.IndexOf("body size", StringComparison.OrdinalIgnoreCase) ?? -1) >= 0
            || (gene.labelShortAdj?.IndexOf("body size", StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;

        return gene.endogeneCategory == EndogeneCategory.Melanin
            || gene.endogeneCategory == EndogeneCategory.HairColor
            || cosmeticCategory
            || specialCategory
            || bodySizeGene
            || gene.hairColorOverride.HasValue
            || gene.skinColorBase.HasValue
            || gene.skinColorOverride.HasValue
            || gene.bodyType.HasValue
            || !gene.forcedHeadTypes.NullOrEmpty()
            || gene.forcedHair != null
            || gene.hairTagFilter != null
            || gene.beardTagFilter != null
            || gene.fur != null
            || gene.skinIsHairColor
            || gene.neverGrayHair
            || !Mathf.Approximately(gene.randomBrightnessFactor, 0f)
            || gene.HasDefinedGraphicProperties;
    }

    internal static bool CanSelectGeneForCultivation(
        GeneDef candidate,
        IEnumerable<GeneDef> selectedGenes,
        out GeneDef conflictingGene
    )
    {
        conflictingGene = null;
        if (candidate == null)
        {
            return false;
        }

        if (selectedGenes == null)
        {
            return true;
        }

        foreach (GeneDef selected in selectedGenes)
        {
            if (selected != null && candidate.ConflictsWith(selected))
            {
                conflictingGene = selected;
                return false;
            }
        }
        return true;
    }

    internal static GeneCultivationCostReport GetCultivationCostReport(GeneDef gene)
    {
        GeneCultivationCostReport report = new()
        {
            gene = gene,
            baseCost = RequiredLifeEssence(gene),
            baseTicks = RequiredCultivationTicks(gene),
            finalCost = 0f,
            finalTicks = 1,
        };
        if (gene == null)
        {
            return report;
        }

        string entryId = "GeneDef:" + gene.defName;
        CodexManager manager = Current.Game?.GetComponent<CodexManager>();
        LocalCodexEntryState localState = manager?.GetLocalState(entryId);
        report.discoveredInThisSave = localState != null && localState.discovered;

        string currentSaveGuid = MiliraExpandedXY_SaveUtility.GetCurrentSaveGuid();
        List<GlobalCodexDiscoveryRecord> records = manager?.GetGlobalDiscoveryRecords(entryId);
        if (records == null)
        {
            GlobalCodexStorage.LoadOrCreate();
            records = GlobalCodexStorage.Database.GetDiscoveryRecords(entryId);
        }
        report.pastSaveDiscoveryRecords = records?
            .Count(record => record != null && record.sourceSaveGuid != currentSaveGuid)
            ?? 0;

        report.neverDiscoveredPenaltyFactor =
            !report.discoveredInThisSave && report.pastSaveDiscoveryRecords == 0 ? 0.5f : 0f;
        report.pastSaveDiscountFactor = Mathf.Min(0.25f, report.pastSaveDiscoveryRecords * 0.01f);
        report.localTimeFactor = report.discoveredInThisSave ? 0.5f : 1f;
        float costFactor = 1f + report.neverDiscoveredPenaltyFactor - report.pastSaveDiscountFactor;
        report.finalCost = Mathf.Max(0f, report.baseCost * costFactor);
        report.finalTicks = Mathf.Max(1, Mathf.RoundToInt(report.baseTicks * report.localTimeFactor));
        return report;
    }

    private static float RequiredLifeEssence(GeneDef gene)
    {
        return gene == null
            ? 0f
            : Mathf.Max(0, gene.biostatCpx) * 5f + Mathf.Max(0, gene.biostatArc) * 50f;
    }

    internal static int RequiredCultivationTicks(GeneDef gene)
    {
        if (gene == null)
        {
            return 1;
        }
        float days = Mathf.Max(0, gene.biostatCpx) * 0.25f + Mathf.Max(0, gene.biostatArc);
        return Mathf.Max(1, Mathf.RoundToInt(days * GenDate.TicksPerDay));
    }

    internal static Thing MakeXenogerm(List<GeneDef> genes)
    {
        ThingDef xenogermDef = Defof_MEXY.MEXY_CultivatedXenogerm ?? ThingDefOf.Xenogerm;
        Xenogerm xenogerm = ThingMaker.MakeThing(xenogermDef) as Xenogerm;
        Genepack genepack = ThingMaker.MakeThing(ThingDefOf.Genepack) as Genepack;
        List<GeneDef> selected = genes?.Where(gene => gene != null).Distinct().ToList();
        if (xenogerm == null || genepack == null || selected == null || selected.Count == 0)
        {
            return null;
        }

        selected = selected
            .OrderByDescending(gene => gene.displayCategory?.displayPriorityInXenotype ?? 0f)
            .ThenBy(gene => gene.displayCategory?.label ?? string.Empty)
            .ThenBy(gene => gene.displayOrderInCategory)
            .ThenBy(gene => gene.label ?? gene.defName)
            .ToList();
        genepack.Initialize(selected);
        string name = selected.Count == 1
            ? selected[0].LabelCap.ToString()
            : "MEXY_CultivatedXenogerm_XenotypeName".Translate(selected.Count).ToString();
        xenogerm.Initialize(new List<Genepack> { genepack }, name, XenotypeIconDefOf.Basic);
        return xenogerm;
    }
}

internal static class GeneCultivationRecipeGenerator
{
    internal const string InputLifeEssenceDefName = GeneCultivationUtility.InputLifeEssenceDefName;

    internal static bool ShouldIncludeGene(GeneDef gene)
    {
        return GeneCultivationUtility.ShouldIncludeGene(gene);
    }

    internal static int RequiredCultivationTicks(GeneDef gene)
    {
        return GeneCultivationUtility.RequiredCultivationTicks(gene);
    }

    internal static Thing MakeXenogerm(GeneDef gene)
    {
        return GeneCultivationUtility.MakeXenogerm(new List<GeneDef> { gene });
    }
}
