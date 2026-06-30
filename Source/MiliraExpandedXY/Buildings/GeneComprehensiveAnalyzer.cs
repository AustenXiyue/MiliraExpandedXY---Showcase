using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Buildings;

internal enum GeneAnalyzerPendingLoadMode
{
    None,
    Pawn,
    Corpse,
}

public class GeneComprehensiveAnalyzer_Building : Building, ISuspendableThingHolder, IThingHolderWithDrawnPawn
{
    internal const int TicksPerGeneSample = GenDate.TicksPerDay / 2;
    private const int OveractivationTicksPerSampledGene = GenDate.TicksPerDay;
    private const float FuelEpsilon = 0.0001f;

    private ThingOwner<Thing> innerContainer;
    private Thing pendingLoadTarget;
    private GeneAnalyzerPendingLoadMode pendingLoadMode = GeneAnalyzerPendingLoadMode.None;
    private List<GeneDef> samplingGenes = new();
    private int currentGeneIndex;
    private int ticksRemaining;
    private int ticksTotal;

    public GeneComprehensiveAnalyzer_Building()
    {
        innerContainer = new ThingOwner<Thing>(this, oneStackOnly: true);
    }

    public Thing HeldThing => innerContainer.Count > 0 ? innerContainer[0] : null;
    public Pawn HeldPawn => HeldThing as Pawn ?? (HeldThing as Corpse)?.InnerPawn;
    public bool IsContentsSuspended => true;
    public float HeldPawnDrawPos_Y => AltitudeLayer.Pawn.AltitudeFor() - 0.035f;
    public float HeldPawnBodyAngle => Rotation.AsAngle;
    public PawnPosture HeldPawnPosture => PawnPosture.LayingOnGroundFaceUp;
    internal bool HasPendingLoad => pendingLoadMode != GeneAnalyzerPendingLoadMode.None && pendingLoadTarget != null;
    internal bool IsSampling => HeldThing != null && samplingGenes != null && currentGeneIndex < samplingGenes.Count;

    private bool PoweredOn
    {
        get
        {
            CompPowerTrader power = this.GetComp<CompPowerTrader>();
            CompFlickable flickable = this.GetComp<CompFlickable>();
            return (power == null || power.PowerOn) && (flickable == null || flickable.SwitchIsOn);
        }
    }

    private GeneDef CurrentGene => IsSampling ? samplingGenes[currentGeneIndex] : null;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
        Scribe_References.Look(ref pendingLoadTarget, "pendingLoadTarget");
        Scribe_Values.Look(ref pendingLoadMode, "pendingLoadMode", GeneAnalyzerPendingLoadMode.None);
        Scribe_Collections.Look(ref samplingGenes, "samplingGenes", LookMode.Def);
        Scribe_Values.Look(ref currentGeneIndex, "currentGeneIndex", 0);
        Scribe_Values.Look(ref ticksRemaining, "ticksRemaining", 0);
        Scribe_Values.Look(ref ticksTotal, "ticksTotal", 0);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            innerContainer ??= new ThingOwner<Thing>(this, oneStackOnly: true);
            samplingGenes ??= new List<GeneDef>();
        }
    }

    protected override void Tick()
    {
        base.Tick();
        if (HasPendingLoad && CanUseTargetForLoading(pendingLoadTarget, checkAnalyzerIdle: false, requireSpawned: false) != null)
        {
            ClearPendingLoad();
        }
        if (!IsSampling || !PoweredOn)
        {
            return;
        }

        ticksRemaining--;
        if (ticksRemaining <= 0)
        {
            FinishCurrentGene();
        }
    }

    public override string GetInspectString()
    {
        string text = base.GetInspectString();
        List<string> lines = new();
        if (HeldThing != null)
        {
            lines.Add("MEXY_GeneAnalyzer_InspectHeld".Translate(HeldPawn?.LabelShort ?? HeldThing.LabelShort));
        }
        if (IsSampling)
        {
            float progress = ticksTotal > 0 ? 1f - ticksRemaining / (float)ticksTotal : 1f;
            lines.Add("MEXY_GeneAnalyzer_InspectSampling".Translate(CurrentGene?.LabelCap ?? "?", currentGeneIndex + 1, samplingGenes.Count, ticksRemaining.ToStringTicksToPeriod(), progress.ToStringPercent()));
        }
        if (HasPendingLoad)
        {
            lines.Add("MEXY_GeneAnalyzer_InspectPendingLoad".Translate(pendingLoadTarget.LabelShort));
        }
        if (!PoweredOn && (IsSampling || HasPendingLoad))
        {
            lines.Add("MEXY_GeneAnalyzer_PausedNoPower".Translate());
        }

        if (lines.Count == 0)
        {
            return text;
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

        Command_Action openSampler = new()
        {
            defaultLabel = "MEXY_GeneAnalyzer_OpenSampler".Translate(),
            defaultDesc = "MEXY_GeneAnalyzer_OpenSamplerDesc".Translate(),
            icon = ContentFinder<Texture2D>.Get("UI/Icons/Genes/GeneBackground_Endogene", reportFailure: false),
            action = OpenGeneSampler,
        };
        string samplerDisabled = CannotOpenSamplerReason();
        if (samplerDisabled != null)
        {
            openSampler.Disable(samplerDisabled);
        }
        yield return openSampler;

        yield return new Gizmo_GeneComprehensiveAnalyzerPanel(this);

        if (Prefs.DevMode && DebugSettings.godMode)
        {
            Command_Action debugFinish = new()
            {
                defaultLabel = "Debug: finish gene sample",
                action = FinishCurrentGene,
            };
            if (!IsSampling)
            {
                debugFinish.Disable("No active sampling.");
            }
            yield return debugFinish;
        }
    }

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
    {
        foreach (FloatMenuOption option in base.GetFloatMenuOptions(selPawn))
        {
            yield return option;
        }

        if (selPawn == null || selPawn.Dead || selPawn.Downed || !selPawn.Spawned)
        {
            yield break;
        }

        string selfReason = CanUseTargetForLoading(selPawn, checkAnalyzerIdle: true, requireSpawned: true);
        yield return new FloatMenuOption(
            "MEXY_GeneAnalyzer_FloatMenuEnter".Translate(LabelShort) + (selfReason == null ? "" : ": " + selfReason),
            selfReason == null ? () => OrderDirectEnter(selPawn) : null
        );

        yield return new FloatMenuOption(
            "MEXY_GeneAnalyzer_FloatMenuLoadCorpse".Translate(LabelShort),
            () => OpenLoadCorpseMenu(selPawn)
        );
        yield return new FloatMenuOption(
            "MEXY_GeneAnalyzer_FloatMenuLoadPawn".Translate(LabelShort),
            () => OpenLoadPawnMenu(selPawn)
        );
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        EjectContents(MapHeld);
        base.Destroy(mode);
    }

    public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
    {
        Map map = Map;
        EjectContents(map);
        base.DeSpawn(mode);
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        Graphic.Draw(drawLoc, Rotation, this);
        DrawHeldPawn(drawLoc);
        GeneComprehensiveAnalyzerGraphicExtension graphicExtension = def.GetModExtension<GeneComprehensiveAnalyzerGraphicExtension>();
        if (graphicExtension?.upperGraphicData?.Graphic != null)
        {
            Vector3 upperDrawLoc = drawLoc;
            upperDrawLoc.y = AltitudeLayer.Pawn.AltitudeFor() + graphicExtension.upperAltitudeOffset;
            graphicExtension.upperGraphicData.Graphic.Draw(upperDrawLoc, Rotation, this);
        }
        Comps_DrawAt(drawLoc, flip);
        Comps_PostDraw();
    }

    public override void DrawGUIOverlay()
    {
        base.DrawGUIOverlay();
        if (!Find.ScreenshotModeHandler.Active && HeldPawn != null)
        {
            GenMapUI.DrawThingLabel(this, HeldPawn.LabelShort, GenMapUI.DefaultThingLabelColor);
        }
    }

    public ThingOwner GetDirectlyHeldThings()
    {
        return innerContainer;
    }

    public void GetChildHolders(List<IThingHolder> outChildren)
    {
        ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
    }

    internal static int RequiredLifeEssenceForGeneCount(int geneCount)
    {
        return geneCount <= 0 ? 0 : 5 * geneCount * (geneCount + 3) / 2;
    }

    internal List<GeneDef> GetSampleableGenesFromHeldThing()
    {
        return GetSampleableGenesFromThing(HeldThing);
    }

    internal static List<GeneDef> GetSampleableGenesFromThing(Thing thing)
    {
        if (!ModsConfig.BiotechActive)
        {
            return new List<GeneDef>();
        }

        Pawn pawn = thing as Pawn ?? (thing as Corpse)?.InnerPawn;
        List<Gene> genes = pawn?.genes?.GenesListForReading;
        if (genes == null || genes.Count == 0)
        {
            return new List<GeneDef>();
        }

        List<GeneDef> result = new();
        HashSet<GeneDef> seen = new();
        for (int i = 0; i < genes.Count; i++)
        {
            GeneDef geneDef = genes[i]?.def;
            if (geneDef != null && seen.Add(geneDef) && GeneCultivationRecipeGenerator.ShouldIncludeGene(geneDef))
            {
                result.Add(geneDef);
            }
        }
        result.Sort((a, b) =>
        {
            int category = string.Compare(a.displayCategory?.label ?? string.Empty, b.displayCategory?.label ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            if (category != 0)
            {
                return category;
            }
            int order = a.displayOrderInCategory.CompareTo(b.displayOrderInCategory);
            return order != 0 ? order : string.Compare(a.label ?? a.defName, b.label ?? b.defName, StringComparison.OrdinalIgnoreCase);
        });
        return result;
    }

    internal bool TryStartSampling(List<GeneDef> genes)
    {
        if (HeldThing == null || IsSampling || genes == null || genes.Count == 0)
        {
            return false;
        }

        List<GeneDef> available = GetSampleableGenesFromHeldThing();
        HashSet<GeneDef> availableSet = new(available);
        List<GeneDef> selected = genes.Where(g => g != null && availableSet.Contains(g)).Distinct().ToList();
        if (selected.Count == 0)
        {
            Messages.Message("MEXY_GeneAnalyzer_NoSampleableGenes".Translate(), this, MessageTypeDefOf.RejectInput, false);
            return false;
        }

        int cost = RequiredLifeEssenceForGeneCount(selected.Count);
        CompRefuelable refuelable = this.GetComp<CompRefuelable>();
        if (refuelable == null || refuelable.Fuel + FuelEpsilon < cost)
        {
            Messages.Message("MEXY_GeneAnalyzer_NotEnoughLifeEssence".Translate(cost.ToString()), this, MessageTypeDefOf.RejectInput, false);
            return false;
        }

        if (cost > 0)
        {
            refuelable.ConsumeFuel(cost);
        }
        samplingGenes = selected;
        currentGeneIndex = 0;
        ticksTotal = TicksPerGeneSample;
        ticksRemaining = ticksTotal;
        Messages.Message("MEXY_GeneAnalyzer_SamplingStarted".Translate(selected.Count, cost, (selected.Count * TicksPerGeneSample).ToStringTicksToPeriod()), this, MessageTypeDefOf.PositiveEvent, false);
        return true;
    }

    internal bool TryAcceptPawn(Pawn pawn)
    {
        if (CanUseTargetForLoading(pawn, checkAnalyzerIdle: true, requireSpawned: false) != null)
        {
            return false;
        }

        bool selected = pawn.Spawned && Find.Selector.IsSelected(pawn);
        if (pawn.Spawned)
        {
            pawn.DeSpawnOrDeselect();
        }
        bool stored;
        if (pawn.holdingOwner != null)
        {
            stored = pawn.holdingOwner.TryTransferToContainer(pawn, innerContainer);
        }
        else
        {
            stored = innerContainer.TryAdd(pawn);
        }
        if (selected && stored)
        {
            Find.Selector.Select(pawn, playSound: false, forceDesignatorDeselect: false);
        }
        if (!stored)
        {
            Messages.Message("MEXY_GeneAnalyzer_InvalidTarget".Translate(), this, MessageTypeDefOf.RejectInput, false);
            return false;
        }
        pawn.Position = Position;
        ClearPendingLoad();
        if (selected && Spawned)
        {
            Find.Selector.Select(this, playSound: false, forceDesignatorDeselect: false);
        }
        Messages.Message("MEXY_GeneAnalyzer_Loaded".Translate(pawn.LabelShort), this, MessageTypeDefOf.TaskCompletion, false);
        return true;
    }

    internal bool TryAcceptCorpse(Corpse corpse)
    {
        if (CanUseTargetForLoading(corpse, checkAnalyzerIdle: true, requireSpawned: false) != null)
        {
            return false;
        }

        bool selected = corpse.Spawned && Find.Selector.IsSelected(corpse);
        string label = corpse.InnerPawn?.LabelShort ?? corpse.LabelShort;
        bool stored;
        if (corpse.holdingOwner != null)
        {
            stored = corpse.holdingOwner.TryTransferToContainer(corpse, innerContainer, false);
        }
        else
        {
            if (corpse.Spawned)
            {
                corpse.DeSpawnOrDeselect();
            }
            stored = innerContainer.TryAdd(corpse, false);
        }
        if (!stored)
        {
            Messages.Message("MEXY_GeneAnalyzer_InvalidTarget".Translate(), this, MessageTypeDefOf.RejectInput, false);
            return false;
        }
        corpse.Position = Position;
        if (corpse.InnerPawn != null)
        {
            corpse.InnerPawn.Position = Position;
        }
        if (selected && Spawned)
        {
            Find.Selector.Select(this, playSound: false, forceDesignatorDeselect: false);
        }
        ClearPendingLoad();
        Messages.Message("MEXY_GeneAnalyzer_Loaded".Translate(label), this, MessageTypeDefOf.TaskCompletion, false);
        return true;
    }

    internal string CanUseTargetForLoading(Thing target, bool checkAnalyzerIdle, bool requireSpawned)
    {
        if (target == null || target.Destroyed)
        {
            return "MEXY_GeneAnalyzer_InvalidTarget".Translate();
        }
        if (checkAnalyzerIdle)
        {
            if (HeldThing != null || IsSampling)
            {
                return "MEXY_GeneAnalyzer_AlreadyLoaded".Translate();
            }
            if (HasPendingLoad && pendingLoadTarget != target)
            {
                return "MEXY_GeneAnalyzer_PendingAlreadyQueued".Translate();
            }
        }
        if (requireSpawned && !target.Spawned)
        {
            return "MEXY_GeneAnalyzer_InvalidTarget".Translate();
        }

        Pawn pawn = target as Pawn ?? (target as Corpse)?.InnerPawn;
        if (pawn == null || pawn.Dead && target is not Corpse)
        {
            return "MEXY_GeneAnalyzer_InvalidTarget".Translate();
        }
        if (pawn.health?.hediffSet?.GetFirstHediffOfDef(Defof_MEXY.MEXY_GeneOveractivation) != null)
        {
            return "MEXY_GeneAnalyzer_AlreadyRecorded".Translate();
        }
        if (GetSampleableGenesFromThing(target).Count == 0)
        {
            return "MEXY_GeneAnalyzer_NoSampleableGenes".Translate();
        }
        if (target is Corpse)
        {
            return null;
        }
        if (pawn.Faction == Faction.OfPlayer)
        {
            return null;
        }
        if (pawn.HostileTo(Faction.OfPlayer) && IsAnesthetized(pawn))
        {
            return null;
        }

        return "MEXY_GeneAnalyzer_InvalidPawnFaction".Translate();
    }

    internal Job PendingLoadJobFor(Pawn hauler, bool forced = false)
    {
        if (!HasPendingLoad || CanUseTargetForLoading(pendingLoadTarget, checkAnalyzerIdle: true, requireSpawned: true) != null)
        {
            return null;
        }
        if (CannotHaulTarget(hauler, pendingLoadTarget, forced) != null)
        {
            return null;
        }
        return MakeLoadJob(pendingLoadTarget);
    }

    private void OpenGeneSampler()
    {
        string reason = CannotOpenSamplerReason();
        if (reason != null)
        {
            Messages.Message(reason, this, MessageTypeDefOf.RejectInput, false);
            return;
        }

        List<GeneDef> genes = GetSampleableGenesFromHeldThing();
        Find.WindowStack.Add(new Dialog_CodexBrowser(genes, entries =>
        {
            List<GeneDef> selectedGenes = entries?.Select(e => e?.sourceDef as GeneDef).Where(g => g != null).ToList();
            TryStartSampling(selectedGenes);
        }));
    }

    private string CannotOpenSamplerReason()
    {
        if (!ModsConfig.BiotechActive)
        {
            return "MEXY_GeneAnalyzer_BiotechRequired".Translate();
        }
        if (HeldThing == null)
        {
            return "MEXY_GeneAnalyzer_NoContents".Translate();
        }
        if (IsSampling)
        {
            return "MEXY_GeneAnalyzer_AlreadySampling".Translate();
        }
        if (GetSampleableGenesFromHeldThing().Count == 0)
        {
            return "MEXY_GeneAnalyzer_NoSampleableGenes".Translate();
        }
        return null;
    }

    private string CannotQueueLoadReason()
    {
        if (!ModsConfig.BiotechActive)
        {
            return "MEXY_GeneAnalyzer_BiotechRequired".Translate();
        }
        if (HeldThing != null || IsSampling)
        {
            return "MEXY_GeneAnalyzer_AlreadyLoaded".Translate();
        }
        if (HasPendingLoad)
        {
            return "MEXY_GeneAnalyzer_PendingAlreadyQueued".Translate();
        }
        return null;
    }

    private void OpenLoadCorpseMenu()
    {
        OpenLoadCorpseMenu(null);
    }

    private void OpenLoadCorpseMenu(Pawn hauler)
    {
        List<FloatMenuOption> options = new();
        List<Corpse> corpses = Map?.listerThings?.ThingsInGroup(ThingRequestGroup.Corpse)?.OfType<Corpse>().ToList() ?? new List<Corpse>();
        for (int i = 0; i < corpses.Count; i++)
        {
            Corpse corpse = corpses[i];
            string reason = CanUseTargetForLoading(corpse, checkAnalyzerIdle: true, requireSpawned: true);
            if (hauler != null && reason == null)
            {
                reason = CannotHaulTarget(hauler, corpse, forced: true);
            }
            options.Add(new FloatMenuOption(corpse.LabelShortCap + (reason == null ? "" : ": " + reason), reason == null ? () => QueueOrOrderLoad(hauler, corpse, GeneAnalyzerPendingLoadMode.Corpse) : null));
        }
        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption("MEXY_GeneAnalyzer_NoEligibleCorpses".Translate(), null));
        }
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private void OpenLoadPawnMenu()
    {
        OpenLoadPawnMenu(null);
    }

    private void OpenLoadPawnMenu(Pawn hauler)
    {
        List<FloatMenuOption> options = new();
        IReadOnlyList<Pawn> pawns = Map?.mapPawns?.AllPawnsSpawned ?? Array.Empty<Pawn>();
        for (int i = 0; i < pawns.Count; i++)
        {
            Pawn target = pawns[i];
            if (target == hauler)
            {
                continue;
            }
            string reason = CanUseTargetForLoading(target, checkAnalyzerIdle: true, requireSpawned: true);
            if (hauler != null && reason == null)
            {
                reason = CannotHaulTarget(hauler, target, forced: true);
            }
            options.Add(new FloatMenuOption(target.LabelShortCap + (reason == null ? "" : ": " + reason), reason == null ? () => QueueOrOrderLoad(hauler, target, GeneAnalyzerPendingLoadMode.Pawn) : null));
        }
        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption("MEXY_GeneAnalyzer_NoEligiblePawns".Translate(), null));
        }
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private void QueueOrOrderLoad(Pawn hauler, Thing target, GeneAnalyzerPendingLoadMode mode)
    {
        if (hauler == null)
        {
            if (target is Pawn targetPawn
                && targetPawn.Faction == Faction.OfPlayer
                && !targetPawn.Dead
                && !targetPawn.Downed
                && targetPawn.Spawned)
            {
                OrderDirectEnter(targetPawn);
                return;
            }
            SetPendingLoad(target, mode);
            return;
        }

        Job job = MakeLoadJob(target);
        if (job != null)
        {
            job.playerForced = true;
            hauler.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }
    }

    private void SetPendingLoad(Thing target, GeneAnalyzerPendingLoadMode mode)
    {
        string reason = CanUseTargetForLoading(target, checkAnalyzerIdle: true, requireSpawned: true);
        if (reason != null)
        {
            Messages.Message(reason, this, MessageTypeDefOf.RejectInput, false);
            return;
        }

        pendingLoadTarget = target;
        pendingLoadMode = mode;
        Messages.Message("MEXY_GeneAnalyzer_PendingQueued".Translate(target.LabelShort, LabelShort), this, MessageTypeDefOf.TaskCompletion, false);
    }

    private void ClearPendingLoad()
    {
        pendingLoadTarget = null;
        pendingLoadMode = GeneAnalyzerPendingLoadMode.None;
    }

    private void OrderDirectEnter(Pawn pawn)
    {
        Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_EnterGeneComprehensiveAnalyzer, this);
        job.playerForced = true;
        pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }

    private Job MakeLoadJob(Thing target)
    {
        JobDef jobDef = target is Corpse ? Defof_MEXY.MEXY_LoadCorpseToGeneComprehensiveAnalyzer : Defof_MEXY.MEXY_LoadPawnToGeneComprehensiveAnalyzer;
        Job job = JobMaker.MakeJob(jobDef, target, this);
        job.count = 1;
        return job;
    }

    private string CannotHaulTarget(Pawn hauler, Thing target, bool forced)
    {
        if (hauler == null || hauler.Dead || hauler.Downed || !hauler.Spawned)
        {
            return "MEXY_GeneAnalyzer_InvalidTarget".Translate();
        }
        if (target is Pawn targetPawn && targetPawn.Faction == Faction.OfPlayer && !targetPawn.Downed)
        {
            return "MEXY_GeneAnalyzer_InvalidTarget".Translate();
        }
        if (!hauler.CanReserve(target, 1, -1, null, forced) || !hauler.CanReserve(this, 1, -1, null, forced))
        {
            return "Reserved".Translate();
        }
        if (!hauler.CanReach(target, PathEndMode.ClosestTouch, Danger.Deadly) || !hauler.CanReach(this, PathEndMode.InteractionCell, Danger.Deadly))
        {
            return "NoPath".Translate().CapitalizeFirst();
        }
        return null;
    }

    private void FinishCurrentGene()
    {
        GeneDef gene = CurrentGene;
        if (gene == null)
        {
            FinishSamplingCycle();
            return;
        }

        string entryId = "GeneDef:" + gene.defName;
        CodexManager manager = Current.Game?.GetComponent<CodexManager>();
        manager?.NotifyEntryDiscovered(entryId, MapHeld?.Biome?.defName, gene.defName);
        Messages.Message("MEXY_GeneAnalyzer_GeneRecorded".Translate(gene.LabelCap), this, MessageTypeDefOf.TaskCompletion, false);

        currentGeneIndex++;
        if (currentGeneIndex >= samplingGenes.Count)
        {
            FinishSamplingCycle();
            return;
        }

        ticksTotal = TicksPerGeneSample;
        ticksRemaining = ticksTotal;
    }

    private void FinishSamplingCycle()
    {
        Thing finishedThing = HeldThing;
        Pawn pawn = HeldPawn;
        int sampledGeneCount = samplingGenes?.Count ?? 0;
        samplingGenes.Clear();
        currentGeneIndex = 0;
        ticksRemaining = 0;
        ticksTotal = 0;
        ClearPendingLoad();

        if (finishedThing is Corpse corpse)
        {
            innerContainer.Remove(corpse);
            corpse.Destroy(DestroyMode.Vanish);
            Messages.Message("MEXY_GeneAnalyzer_CorpseConsumed".Translate(pawn?.LabelShort ?? corpse.LabelShort), this, MessageTypeDefOf.PositiveEvent, false);
            return;
        }

        if (finishedThing is Pawn livePawn)
        {
            ApplyGeneOveractivationHediff(livePawn, sampledGeneCount);
            innerContainer.TryDrop(livePawn, InteractionCell, Map, ThingPlaceMode.Near, out _);
            Messages.Message("MEXY_GeneAnalyzer_PawnCompleted".Translate(livePawn.LabelShort), livePawn, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    private void ApplyGeneOveractivationHediff(Pawn pawn, int sampledGeneCount)
    {
        if (pawn?.health == null || Defof_MEXY.MEXY_GeneOveractivation == null)
        {
            return;
        }
        int extraTicks = Mathf.Max(1, sampledGeneCount) * OveractivationTicksPerSampledGene;
        Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(Defof_MEXY.MEXY_GeneOveractivation);
        if (hediff == null)
        {
            hediff = HediffMaker.MakeHediff(Defof_MEXY.MEXY_GeneOveractivation, pawn);
            pawn.health.AddHediff(hediff);
            hediff.TryGetComp<HediffComp_Disappears>()?.SetDuration(extraTicks);
            return;
        }
        if (hediff.TryGetComp<HediffComp_Disappears>() is { } comp)
        {
            comp.SetDuration(comp.ticksToDisappear + extraTicks);
        }
    }

    private void EjectContents(Map map)
    {
        if (map != null && innerContainer != null && innerContainer.Count > 0)
        {
            innerContainer.TryDropAll(InteractionCell, map, ThingPlaceMode.Near);
        }
        samplingGenes.Clear();
        currentGeneIndex = 0;
        ticksRemaining = 0;
        ticksTotal = 0;
        ClearPendingLoad();
    }

    private void DrawHeldPawn(Vector3 drawLoc)
    {
        Pawn pawn = HeldPawn;
        if (pawn == null)
        {
            return;
        }
        Vector3 pos = drawLoc;
        pos.y = HeldPawnDrawPos_Y;
        pos.z += 0.1f + Mathf.Sin(Find.TickManager.TicksGame % 500f / 500f * Mathf.PI) * 0.04f;
        pawn.Drawer.renderer.DynamicDrawPhaseAt(DrawPhase.Draw, pos, Rot4.South, neverAimWeapon: true);
    }

    private static bool IsAnesthetized(Pawn pawn)
    {
        HediffDef anesthetic = DefDatabase<HediffDef>.GetNamedSilentFail("Anesthetic");
        return anesthetic != null && pawn?.health?.hediffSet?.GetFirstHediffOfDef(anesthetic) != null;
    }

    [StaticConstructorOnStartup]
    private sealed class Gizmo_GeneComprehensiveAnalyzerPanel : Gizmo
    {
        private const float Width = 560f;
        private const float PanelHeight = Gizmo.Height;
        private const float Padding = 6f;
        private const float EdgeGap = 4f;
        private const float ButtonWidth = 86f;
        private const float ButtonHeight = 20f;
        private const float ButtonGap = (PanelHeight - EdgeGap * 2f - ButtonHeight * 3f) / 2f;
        private const float BarHeight = ButtonHeight;
        private static readonly Color ColorPanelBorder = new(51f / 255f, 65f / 255f, 85f / 255f, 0.55f);
        private static readonly Color ColorPanelFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.72f);
        private static readonly Color ColorToolbarFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.55f);
        private static readonly Color ColorDisabledFill = new(15f / 255f, 23f / 255f, 42f / 255f, 0.55f);
        private static readonly Color ColorBorderHover = new(31f / 255f, 190f / 255f, 214f / 255f, 0.5f);
        private static readonly Color ColorCornerTrim = new(31f / 255f, 190f / 255f, 214f / 255f, 0.6f);
        private static readonly Color ColorHeaderAccent = new(34f / 255f, 211f / 255f, 238f / 255f, 1f);
        private static readonly Color ColorHeaderSubtitle = new(144f / 255f, 161f / 255f, 185f / 255f, 1f);
        private static readonly Color ColorDisabledText = new(148f / 255f, 163f / 255f, 184f / 255f, 0.75f);
        private static readonly Texture2D SamplingFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.62f));
        private static readonly Texture2D FuelFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(31f / 255f, 190f / 255f, 214f / 255f, 0.55f));
        private static readonly Texture2D EmptyBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.9f));
        private readonly GeneComprehensiveAnalyzer_Building module;

        public Gizmo_GeneComprehensiveAnalyzerPanel(GeneComprehensiveAnalyzer_Building module)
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

            float buttonX = panel.x + EdgeGap;
            Rect ejectButton = new(buttonX, panel.y + EdgeGap, ButtonWidth, ButtonHeight);
            string ejectDisabled = EjectDisabledReason;
            if (DrawCodexButton(ejectButton, "MEXY_GeneAnalyzer_Eject".Translate(), false, ejectDisabled != null))
            {
                if (ejectDisabled == null)
                {
                    module.EjectContents(module.MapHeld);
                }
                else
                {
                    Messages.Message(ejectDisabled, module, MessageTypeDefOf.RejectInput, false);
                }
            }
            TooltipHandler.TipRegion(ejectButton, ejectDisabled ?? "MEXY_GeneAnalyzer_EjectDesc".Translate());

            float mainX = buttonX + ButtonWidth + Padding;
            Rect content = new(mainX, panel.y + Padding, panel.xMax - mainX - Padding, panel.height - Padding * 2f);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            float headerY = ejectButton.center.y - 9f;
            float headerWidth = Mathf.Min(210f, content.width * 0.54f);
            Widgets.Label(new Rect(content.x, headerY, headerWidth, 18f), HeaderText);
            GUI.color = ColorHeaderSubtitle;
            Widgets.Label(new Rect(content.x + headerWidth + Padding, headerY, content.width - headerWidth - Padding, 18f), DetailText);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;

            string loadDisabled = module.CannotQueueLoadReason();
            Rect corpseButton = new(buttonX, ejectButton.yMax + ButtonGap, ButtonWidth, ButtonHeight);
            Rect pawnButton = new(buttonX, corpseButton.yMax + ButtonGap, ButtonWidth, ButtonHeight);
            if (DrawCodexButton(corpseButton, "MEXY_GeneAnalyzer_LoadCorpse".Translate(), false, loadDisabled != null))
            {
                if (loadDisabled == null)
                {
                    module.OpenLoadCorpseMenu();
                }
                else
                {
                    Messages.Message(loadDisabled, module, MessageTypeDefOf.RejectInput, false);
                }
            }
            TooltipHandler.TipRegion(corpseButton, loadDisabled ?? "MEXY_GeneAnalyzer_LoadCorpseDesc".Translate());
            if (DrawCodexButton(pawnButton, "MEXY_GeneAnalyzer_LoadPawn".Translate(), false, loadDisabled != null))
            {
                if (loadDisabled == null)
                {
                    module.OpenLoadPawnMenu();
                }
                else
                {
                    Messages.Message(loadDisabled, module, MessageTypeDefOf.RejectInput, false);
                }
            }
            TooltipHandler.TipRegion(pawnButton, loadDisabled ?? "MEXY_GeneAnalyzer_LoadPawnDesc".Translate());

            Rect samplingBarRect = new(content.x, corpseButton.center.y - BarHeight * 0.5f, content.width, BarHeight);
            DrawProgressBar(samplingBarRect, SamplingProgressFill, SamplingProgressLabel, SamplingFillTex);

            Rect fuelBarRect = new(content.x, pawnButton.center.y - BarHeight * 0.5f, content.width, BarHeight);
            DrawProgressBar(fuelBarRect, FuelProgressFill, FuelProgressLabel, FuelFillTex);

            TooltipHandler.TipRegion(content, TooltipText);
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            GUI.color = oldColor;
            return new GizmoResult(GizmoState.Clear);
        }

        private string EjectDisabledReason
        {
            get
            {
                if (module.HeldThing == null)
                {
                    return "MEXY_GeneAnalyzer_NoContents".Translate();
                }
                return module.IsSampling ? "MEXY_GeneAnalyzer_AlreadySampling".Translate() : null;
            }
        }

        private string HeaderText
        {
            get
            {
                if (module.IsSampling)
                {
                    return (module.CurrentGene?.LabelCap ?? "?") + " " + (module.currentGeneIndex + 1) + "/" + module.samplingGenes.Count;
                }
                if (module.HeldThing != null)
                {
                    return "MEXY_GeneAnalyzer_InspectHeld".Translate(module.HeldPawn?.LabelShort ?? module.HeldThing.LabelShort);
                }
                if (module.HasPendingLoad)
                {
                    return "MEXY_GeneAnalyzer_InspectPendingLoad".Translate(module.pendingLoadTarget.LabelShort);
                }
                return "MEXY_GeneAnalyzer_NoContents".Translate();
            }
        }

        private string DetailText
        {
            get
            {
                if (!module.PoweredOn && (module.IsSampling || module.HasPendingLoad))
                {
                    return "MEXY_GeneAnalyzer_PausedNoPower".Translate();
                }
                if (module.IsSampling)
                {
                    return module.ticksRemaining.ToStringTicksToPeriod();
                }
                if (module.HeldThing != null)
                {
                    int geneCount = module.GetSampleableGenesFromHeldThing().Count;
                    return geneCount > 0
                        ? "MEXY_GeneAnalyzer_PickerSubtitle".Translate(geneCount, RequiredLifeEssenceForGeneCount(geneCount))
                        : "MEXY_GeneAnalyzer_NoSampleableGenes".Translate();
                }
                return "";
            }
        }

        private float SamplingProgressFill => module.IsSampling && module.ticksTotal > 0
            ? Mathf.Clamp01(1f - module.ticksRemaining / (float)module.ticksTotal)
            : 0f;

        private string SamplingProgressLabel
        {
            get
            {
                if (!module.IsSampling)
                {
                    return module.HeldThing == null ? "MEXY_GeneAnalyzer_NoContents".Translate() : "MEXY_GeneAnalyzer_OpenSampler".Translate();
                }
                return (module.CurrentGene?.LabelCap ?? "?") + " " + SamplingProgressFill.ToStringPercent();
            }
        }

        private float FuelProgressFill
        {
            get
            {
                CompRefuelable refuelable = module.GetComp<CompRefuelable>();
                return refuelable?.Props?.fuelCapacity > 0f ? Mathf.Clamp01(refuelable.Fuel / refuelable.Props.fuelCapacity) : 0f;
            }
        }

        private string FuelProgressLabel
        {
            get
            {
                CompRefuelable refuelable = module.GetComp<CompRefuelable>();
                if (refuelable == null)
                {
                    return "MEXY_LifeEssenceExtractor_LifeEssence".Translate() + ": 0";
                }
                return "MEXY_LifeEssenceExtractor_LifeEssence".Translate() + ": " + refuelable.Fuel.ToString("0.#") + "/" + refuelable.Props.fuelCapacity.ToString("0.#");
            }
        }

        private string TooltipText
        {
            get
            {
                List<string> lines = new() { HeaderText };
                if (!DetailText.NullOrEmpty())
                {
                    lines.Add(DetailText);
                }
                if (module.IsSampling)
                {
                    lines.Add("MEXY_GeneAnalyzer_InspectSampling".Translate(
                        module.CurrentGene?.LabelCap ?? "?",
                        module.currentGeneIndex + 1,
                        module.samplingGenes.Count,
                        module.ticksRemaining.ToStringTicksToPeriod(),
                        SamplingProgressFill.ToStringPercent()
                    ));
                }
                lines.Add(FuelProgressLabel);
                return string.Join("\n", lines);
            }
        }

        private bool DrawCodexButton(Rect rect, string label, bool selected, bool disabled)
        {
            DrawCodexFrame(
                rect,
                disabled ? ColorDisabledFill : selected ? ColorHeaderAccent : ColorToolbarFill,
                !disabled && Mouse.IsOver(rect) ? ColorBorderHover : ColorPanelBorder,
                disabled ? ColorPanelBorder : ColorCornerTrim,
                8f,
                2f
            );
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Tiny;
            GUI.color = disabled ? ColorDisabledText : selected ? ColorPanelFill : Color.white;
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

public class GeneComprehensiveAnalyzerGraphicExtension : DefModExtension
{
    public GraphicData upperGraphicData;
    public float upperAltitudeOffset = 0.035f;
}

public class JobDriver_EnterGeneComprehensiveAnalyzer : JobDriver
{
    private GeneComprehensiveAnalyzer_Building Analyzer => job.targetA.Thing as GeneComprehensiveAnalyzer_Building;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedOrNull(TargetIndex.A);
        this.FailOn(() => Analyzer == null || Analyzer.CanUseTargetForLoading(pawn, checkAnalyzerIdle: true, requireSpawned: true) != null);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
        Toil prepare = Toils_General.Wait(70);
        prepare.FailOnCannotTouch(TargetIndex.A, PathEndMode.InteractionCell);
        prepare.WithProgressBarToilDelay(TargetIndex.A);
        yield return prepare;
        yield return Toils_General.Do(() => Analyzer.TryAcceptPawn(pawn));
    }
}

public class JobDriver_LoadThingToGeneComprehensiveAnalyzer : JobDriver
{
    private Thing LoadTarget => job.targetA.Thing;
    private GeneComprehensiveAnalyzer_Building Analyzer => job.targetB.Thing as GeneComprehensiveAnalyzer_Building;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed)
            && pawn.Reserve(job.targetB, job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        if (job.count < 1)
        {
            job.count = 1;
        }

        this.FailOnDestroyedOrNull(TargetIndex.A);
        this.FailOnDespawnedOrNull(TargetIndex.B);
        this.FailOn(() => Analyzer == null || Analyzer.CanUseTargetForLoading(LoadTarget, checkAnalyzerIdle: true, requireSpawned: false) != null);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch).FailOnSomeonePhysicallyInteracting(TargetIndex.A);
        yield return Toils_Haul.StartCarryThing(TargetIndex.A);
        yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.InteractionCell);
        Toil prepare = Toils_General.Wait(70);
        prepare.FailOnCannotTouch(TargetIndex.B, PathEndMode.InteractionCell);
        prepare.WithProgressBarToilDelay(TargetIndex.B);
        yield return prepare;
        yield return Toils_General.Do(() =>
        {
            Thing carried = pawn.carryTracker.CarriedThing ?? LoadTarget;
            bool accepted = carried switch
            {
                Corpse corpse => Analyzer.TryAcceptCorpse(corpse),
                Pawn carriedPawn => Analyzer.TryAcceptPawn(carriedPawn),
                _ => false,
            };
            if (!accepted && pawn.carryTracker.CarriedThing == carried)
            {
                pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _, null);
            }
        });
    }
}

public class JobDriver_LoadCorpseToGeneComprehensiveAnalyzer : JobDriver_LoadThingToGeneComprehensiveAnalyzer
{
}

public class JobDriver_LoadPawnToGeneComprehensiveAnalyzer : JobDriver_LoadThingToGeneComprehensiveAnalyzer
{
}

public class WorkGiver_LoadGeneComprehensiveAnalyzer : WorkGiver_Scanner
{
    public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(Defof_MEXY.MEXY_GeneComprehensiveAnalyzer);
    public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

    public override Danger MaxPathDanger(Pawn pawn)
    {
        return Danger.Deadly;
    }

    public override bool ShouldSkip(Pawn pawn, bool forced = false)
    {
        List<Thing> analyzers = pawn.Map?.listerThings?.ThingsOfDef(Defof_MEXY.MEXY_GeneComprehensiveAnalyzer);
        if (analyzers == null)
        {
            return true;
        }
        for (int i = 0; i < analyzers.Count; i++)
        {
            if (analyzers[i] is GeneComprehensiveAnalyzer_Building analyzer && analyzer.HasPendingLoad)
            {
                return false;
            }
        }
        return true;
    }

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        return JobOnThing(pawn, t, forced) != null;
    }

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        return t is GeneComprehensiveAnalyzer_Building analyzer ? analyzer.PendingLoadJobFor(pawn, forced) : null;
    }
}
