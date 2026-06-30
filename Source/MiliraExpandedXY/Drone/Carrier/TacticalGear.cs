using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY.Drone.Carrier;

public enum TacticalModuleKind
{
    Sustained,
    Active
}

public enum TacticalModuleRuntimeEffect
{
    None,
    RefractiveField,
    Exoskeleton,
    MindStabilizer,
    Detector,
    Healing,
    Requiem,
    Veil,
    Dawn,
    Edict,
    Omen,
    Skyfire
}

public enum TacticalActiveTargetMode
{
    None,
    Pawn,
    HostilePawn,
    Cell,
    TwoCells
}

public enum TacticalWarmupAreaMode
{
    Default,
    SingleCell,
    Radius,
    Line
}

public sealed class TacticalModuleDef : Def
{
    public TacticalModuleKind kind = TacticalModuleKind.Sustained;
    public TacticalModuleRuntimeEffect runtimeEffect = TacticalModuleRuntimeEffect.None;
    public string workerId;
    public float energyCost;
    public int refreshIntervalTicks = 60;
    public int hediffDurationTicks = 61;
    public HediffDef hediffDef;
    public int detectionIntervalTicks = 120;
    public float detectionRadius = 6f;
    public int stunTicks = 2500;
    public TacticalActiveTargetMode activeTargetMode = TacticalActiveTargetMode.None;
    public List<ThingDefCountClass> reloadCostList;
    public int maxCharges;
    public float range = 999f;
    public float effectRadius = 6f;
    public int durationTicks;
    public int warmupTicks = 120;
    public int maxLineDistance = 20;
    public bool showSustainedToggle = true;
    public bool showActiveUseGizmo = true;
    public bool usesReloadCharges = true;
    public bool releaseVisualsEnabled = true;
    public bool releaseFlashEnabled = true;
    public bool releaseDistortionEnabled = true;
    public Color innerRuneColor = default;
    public Color outerRuneColor = default;
    public float singleTargetRingDiameter;
    public float outerRingDiameterOverride;
    public TacticalWarmupAreaMode warmupAreaMode = TacticalWarmupAreaMode.Default;
    public int editorOrder = 10000;
    public bool editorSelectable = true;
    public string editorDetail;
    public List<ThingDefCountClass> editorBuildCostList;
    public List<ThingDefCountClass> editorRefundList;

    private TacticalModuleWorker workerInt;
    public bool HasWorker => !workerId.NullOrEmpty();
    internal TacticalModuleWorker Worker
    {
        get
        {
            if (workerInt == null)
            {
                workerInt = CreateWorker(workerId);
            }

            return workerInt;
        }
    }

    public bool SupportsSustainedToggle => showSustainedToggle && (HasWorker ? Worker.SupportsSustainedToggle(this) : runtimeEffect != TacticalModuleRuntimeEffect.None);
    public bool SupportsActiveUse => showActiveUseGizmo && (HasWorker ? Worker.CanUseActive(this) : runtimeEffect != TacticalModuleRuntimeEffect.None);
    public bool UsesReloadCharges => usesReloadCharges && maxCharges > 0 && !reloadCostList.NullOrEmpty();
    public float SingleTargetRingDiameter => singleTargetRingDiameter > 0f ? singleTargetRingDiameter : 2.2f;
    public string EditorLabel => LocalizeEditorText(label, defName);
    public string EditorDescription => LocalizeEditorText(description);
    public Color ResolveRuneColor(bool outer)
    {
        Color configured = outer ? outerRuneColor : innerRuneColor;
        return configured.a > 0f ? configured : TacticalGearActiveEffectUtility.ResolveEffectColor(runtimeEffect, outer);
    }

    public TacticalWarmupAreaMode ResolveWarmupAreaMode()
    {
        if (warmupAreaMode != TacticalWarmupAreaMode.Default)
        {
            return warmupAreaMode;
        }

        return runtimeEffect == TacticalModuleRuntimeEffect.Veil ? TacticalWarmupAreaMode.Line : TacticalWarmupAreaMode.Default;
    }

    public bool ShouldSpawnReleaseFlash => releaseVisualsEnabled && releaseFlashEnabled && (HasWorker || runtimeEffect != TacticalModuleRuntimeEffect.Veil);
    public bool ShouldSpawnReleaseDistortion => releaseVisualsEnabled && releaseDistortionEnabled && (HasWorker || runtimeEffect != TacticalModuleRuntimeEffect.Veil);

    public List<ThingDefCountClass> ResolveEditorBuildCostList() =>
        editorBuildCostList != null && editorBuildCostList.Count > 0
            ? editorBuildCostList
            : new List<ThingDefCountClass> { new(ThingDefOf.Steel, 1) };

    public List<ThingDefCountClass> ResolveEditorRefundList() =>
        editorRefundList != null && editorRefundList.Count > 0
            ? editorRefundList
            : new List<ThingDefCountClass> { new(ThingDefOf.Steel, 1) };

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

    private static TacticalModuleWorker CreateWorker(string id)
    {
        if (id.NullOrEmpty())
        {
            return TacticalModuleWorker.Legacy;
        }

        return id switch
        {
            "RefractiveField" => new TacticalModuleWorker_RefractiveField(),
            "HediffSustained" => new TacticalModuleWorker_HediffSustained(),
            "Detector" => new TacticalModuleWorker_Detector(),
            "Healing" => new TacticalModuleWorker_Healing(),
            "Requiem" => new TacticalModuleWorker_Requiem(),
            "Veil" => new TacticalModuleWorker_Veil(),
            "Dawn" => new TacticalModuleWorker_Dawn(),
            "Edict" => new TacticalModuleWorker_Edict(),
            "Omen" => new TacticalModuleWorker_Omen(),
            "Skyfire" => new TacticalModuleWorker_Skyfire(),
            _ => TacticalModuleWorker.Legacy
        };
    }
}

internal class TacticalModuleWorker
{
    public static readonly TacticalModuleWorker Legacy = new();

    public virtual bool SupportsSustainedToggle(TacticalModuleDef module) => false;
    public virtual bool CanUseActive(TacticalModuleDef module) => false;
    public virtual bool HasIntervalEffect(TacticalModuleDef module) => false;
    public virtual bool TryStartActiveUse(Comp_TacticalGearApparel comp, TacticalModuleDef module, LocalTargetInfo target) => false;
    public virtual bool CanApplyActive(TacticalModuleDef module, Pawn wearer, LocalTargetInfo target, LocalTargetInfo secondTarget) => true;
    public virtual bool ApplyActive(TacticalModuleDef module, Pawn wearer, LocalTargetInfo target, LocalTargetInfo secondTarget) => false;
    public virtual void ApplySustained(Comp_TacticalGearApparel comp, TacticalModuleDef module, Pawn wearer) { }
    public virtual void RunIntervalEffect(Comp_TacticalGearApparel comp, TacticalModuleDef module, Pawn wearer) { }
    public virtual void CleanupSustained(Comp_TacticalGearApparel comp, TacticalModuleDef module) { }
}

internal class TacticalModuleWorker_RefractiveField : TacticalModuleWorker
{
    public override bool SupportsSustainedToggle(TacticalModuleDef module) => true;

    public override void ApplySustained(Comp_TacticalGearApparel comp, TacticalModuleDef module, Pawn wearer)
    {
        Comp_TacticalGearApparel.ApplyRuntimeHediff(wearer, Comp_TacticalGearApparel.ResolvePsychicInvisibilityDef(), module.hediffDurationTicks);
    }
}

internal class TacticalModuleWorker_HediffSustained : TacticalModuleWorker
{
    public override bool SupportsSustainedToggle(TacticalModuleDef module) => module?.hediffDef != null;

    public override void ApplySustained(Comp_TacticalGearApparel comp, TacticalModuleDef module, Pawn wearer)
    {
        Comp_TacticalGearApparel.ApplyRuntimeHediff(wearer, module.hediffDef, module.hediffDurationTicks);
    }

    public override void CleanupSustained(Comp_TacticalGearApparel comp, TacticalModuleDef module)
    {
        if (module?.hediffDef != null)
        {
            comp?.RemoveRuntimeHediff(module.hediffDef);
        }
    }
}

internal class TacticalModuleWorker_Detector : TacticalModuleWorker
{
    public override bool SupportsSustainedToggle(TacticalModuleDef module) => true;
    public override bool HasIntervalEffect(TacticalModuleDef module) => true;
    public override void RunIntervalEffect(Comp_TacticalGearApparel comp, TacticalModuleDef module, Pawn wearer) => comp?.RunDetectorModule(module, wearer);
}

internal class TacticalModuleWorker_Healing : TacticalModuleWorker
{
    public override bool CanUseActive(TacticalModuleDef module) => true;

    public override bool TryStartActiveUse(Comp_TacticalGearApparel comp, TacticalModuleDef module, LocalTargetInfo target)
    {
        Pawn wearer = comp?.OwnerPawn;
        Pawn targetPawn = target.Thing as Pawn;
        if (wearer == null || targetPawn == null || targetPawn.Dead)
        {
            return true;
        }

        Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_TacticalGear_Heal, targetPawn);
        job.count = comp.State.GearId;
        job.maxNumMeleeAttacks = Mathf.Max(1, module.warmupTicks);
        wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        return true;
    }
}

internal class TacticalModuleWorker_Requiem : TacticalModuleWorker
{
    public override bool CanUseActive(TacticalModuleDef module) => true;
    public override bool ApplyActive(TacticalModuleDef module, Pawn wearer, LocalTargetInfo target, LocalTargetInfo secondTarget)
    {
        TacticalGearActiveEffectUtility.ApplyRequiem(module, wearer, target.Cell);
        return true;
    }
}

internal class TacticalModuleWorker_Veil : TacticalModuleWorker
{
    public override bool CanUseActive(TacticalModuleDef module) => true;
    public override bool ApplyActive(TacticalModuleDef module, Pawn wearer, LocalTargetInfo target, LocalTargetInfo secondTarget)
    {
        TacticalGearActiveEffectUtility.ApplyVeil(module, wearer.Map, target.Cell, secondTarget.Cell);
        return true;
    }
}

internal class TacticalModuleWorker_Dawn : TacticalModuleWorker
{
    public override bool CanUseActive(TacticalModuleDef module) => true;
    public override bool ApplyActive(TacticalModuleDef module, Pawn wearer, LocalTargetInfo target, LocalTargetInfo secondTarget)
    {
        TacticalGearActiveEffectUtility.SpawnDurationThing(Defof_MEXY.MEXY_TacticalGear_DawnLight, wearer.Map, target.Cell, module.durationTicks);
        return true;
    }
}

internal class TacticalModuleWorker_Edict : TacticalModuleWorker
{
    public override bool CanUseActive(TacticalModuleDef module) => true;
    public override bool ApplyActive(TacticalModuleDef module, Pawn wearer, LocalTargetInfo target, LocalTargetInfo secondTarget) =>
        TacticalGearActiveEffectUtility.ApplyHediffToPawn(target.Thing as Pawn, Defof_MEXY.MEXY_TacticalGear_EdictComa, module.durationTicks);
}

internal class TacticalModuleWorker_Omen : TacticalModuleWorker
{
    public override bool CanUseActive(TacticalModuleDef module) => true;
    public override bool ApplyActive(TacticalModuleDef module, Pawn wearer, LocalTargetInfo target, LocalTargetInfo secondTarget)
    {
        TacticalGearActiveEffectUtility.ApplyOmen(module, wearer, target.Cell);
        return true;
    }
}

internal class TacticalModuleWorker_Skyfire : TacticalModuleWorker
{
    public override bool CanUseActive(TacticalModuleDef module) => true;
    public override bool ApplyActive(TacticalModuleDef module, Pawn wearer, LocalTargetInfo target, LocalTargetInfo secondTarget)
    {
        TacticalGearActiveEffectUtility.ApplySkyfire(module, wearer.Map, target.Cell);
        return true;
    }
}

public sealed class TacticalModuleChargeEntry : IExposable
{
    public string moduleId;
    public int charges;

    public void ExposeData()
    {
        Scribe_Values.Look(ref moduleId, "moduleId");
        Scribe_Values.Look(ref charges, "charges", 0);
    }
}

public sealed class TacticalModuleReloadBlacklistEntry : IExposable
{
    public string moduleId;
    public int blacklistUntilTick;

    public void ExposeData()
    {
        Scribe_Values.Look(ref moduleId, "moduleId");
        Scribe_Values.Look(ref blacklistUntilTick, "blacklistUntilTick", 0);
    }
}

public interface ITacticalGear
{
    TacticalGearState State { get; }
    string Label { get; }
    Pawn OwnerPawn { get; }
    float CurrentEnergy { get; }
    float MaxEnergy { get; }
}

public sealed class TacticalGearState : IExposable
{
    public const int MaxSustainedModuleCount = 1;
    public const int MaxActiveModuleCount = 2;

    public List<string> sustainedModuleIds = new();
    public List<string> activeModuleIds = new();
    public List<string> enabledSustainedModuleIds = new();
    public List<TacticalModuleChargeEntry> activeModuleCharges = new();
    public List<TacticalModuleReloadBlacklistEntry> reloadBlacklist = new();
    public string pendingReloadModuleId;
    public int pendingReloadCharges;
    public float currentEnergy = 500f;
    public bool energyInitialized;
    public bool autoReloadEnabled = true;
    public bool autoDraftSustainedEnabled;

    private int gearId;

    public int GearId
    {
        get
        {
            EnsureGearId();
            return gearId;
        }
    }

    public void RegenerateGearId()
    {
        gearId = Rand.RangeInclusive(1, int.MaxValue);
    }

    public void ExposeData()
    {
        Scribe_Values.Look(ref gearId, "gearId", 0);
        Scribe_Values.Look(ref currentEnergy, "currentEnergy", 500f);
        Scribe_Values.Look(ref energyInitialized, "energyInitialized", false);
        Scribe_Collections.Look(ref sustainedModuleIds, "sustainedModuleIds", LookMode.Value);
        Scribe_Collections.Look(ref activeModuleIds, "activeModuleIds", LookMode.Value);
        Scribe_Collections.Look(ref enabledSustainedModuleIds, "enabledSustainedModuleIds", LookMode.Value);
        Scribe_Collections.Look(ref activeModuleCharges, "activeModuleCharges", LookMode.Deep);
        Scribe_Collections.Look(ref reloadBlacklist, "reloadBlacklist", LookMode.Deep);
        Scribe_Values.Look(ref pendingReloadModuleId, "pendingReloadModuleId");
        Scribe_Values.Look(ref pendingReloadCharges, "pendingReloadCharges", 0);
        Scribe_Values.Look(ref autoReloadEnabled, "autoReloadEnabled", true);
        Scribe_Values.Look(ref autoDraftSustainedEnabled, "autoDraftSustainedEnabled", false);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            sustainedModuleIds ??= new List<string>();
            activeModuleIds ??= new List<string>();
            enabledSustainedModuleIds ??= new List<string>();
            activeModuleCharges ??= new List<TacticalModuleChargeEntry>();
            reloadBlacklist ??= new List<TacticalModuleReloadBlacklistEntry>();
            pendingReloadModuleId = pendingReloadModuleId?.Trim();
            pendingReloadCharges = Mathf.Max(0, pendingReloadCharges);
            if (float.IsNaN(currentEnergy) || float.IsInfinity(currentEnergy) || currentEnergy < 0f)
            {
                currentEnergy = 0f;
            }

            EnsureGearId();
            EnforceModuleLimits();
        }
    }

    public void EnforceModuleLimits()
    {
        TrimModuleList(sustainedModuleIds, MaxSustainedModuleCount);
        TrimModuleList(activeModuleIds, MaxActiveModuleCount);
    }

    private static void TrimModuleList(List<string> moduleIds, int maxCount)
    {
        if (moduleIds == null)
        {
            return;
        }

        for (int i = moduleIds.Count - 1; i >= 0; i--)
        {
            string id = moduleIds[i]?.Trim();
            if (id.NullOrEmpty())
            {
                moduleIds.RemoveAt(i);
                continue;
            }

            moduleIds[i] = id;
            for (int j = 0; j < i; j++)
            {
                if (string.Equals(moduleIds[j]?.Trim(), id, StringComparison.OrdinalIgnoreCase))
                {
                    moduleIds.RemoveAt(i);
                    break;
                }
            }
        }

        while (moduleIds.Count > Mathf.Max(0, maxCount))
        {
            moduleIds.RemoveAt(moduleIds.Count - 1);
        }
    }

    private void EnsureGearId()
    {
        if (gearId == 0)
        {
            gearId = Rand.RangeInclusive(1, int.MaxValue);
        }
    }
}

public class CompProperties_TacticalGearApparel : CompProperties
{
    public float maxEnergy = 500f;

    public CompProperties_TacticalGearApparel()
    {
        compClass = typeof(Comp_TacticalGearApparel);
    }
}

internal class Comp_TacticalGearApparel : ThingComp, ITacticalGear
{
    private const string PsychicInvisibilityDefName = "PsychicInvisibility";
    private const int ReloadScanIntervalTicks = 120;
    private const int ReloadBlacklistTicks = 1200;
    internal const int ReloadWorkTicks = 30;
    private static readonly string[] DetectableInvisibilityDefNames =
    {
        "PsychicInvisibility",
        "Invisibility"
    };

    private static HediffDef psychicInvisibilityDef;
    private static List<HediffDef> detectableInvisibilityDefs;

    private TacticalGearState state = new();
    private readonly Dictionary<string, int> nextEnergyTickByModule = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> nextDetectionTickByModule = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> sustainedModuleIdCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> activeModuleIdCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> enabledSustainedModuleIdCache = new(StringComparer.OrdinalIgnoreCase);
    private bool moduleIdCachesDirty = true;
    private bool wasWearerDrafted;

    public CompProperties_TacticalGearApparel Props => (CompProperties_TacticalGearApparel)props;
    public TacticalGearState State => state;
    public Pawn OwnerPawn => (parent as Apparel)?.Wearer;
    public string Label => parent?.LabelCap.ToString() ?? "Tactical gear";
    public float CurrentEnergy
    {
        get
        {
            EnsureEnergyInitialized();
            return state?.currentEnergy ?? 0f;
        }
    }
    public float MaxEnergy => ResolveMaxEnergy();

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Deep.Look(ref state, "tacticalGearState");
        state ??= new TacticalGearState();
        state.enabledSustainedModuleIds ??= new List<string>();
        state.reloadBlacklist ??= new List<TacticalModuleReloadBlacklistEntry>();
        state.currentEnergy = Mathf.Min(state.currentEnergy, ResolveMaxEnergy());
        state.EnforceModuleLimits();
        MarkModuleIdCachesDirty();
        PruneEnabledSustainedModules();
        PruneActiveModuleCharges();
        PruneReloadState();
    }

    public override void CompTick()
    {
        base.CompTick();
        Pawn wearer = OwnerPawn;
        if (wearer == null)
        {
            return;
        }

        EnsureEnergyInitialized();
        if (parent.IsHashIntervalTick(WearableEnergyRefillUtility.EnergyUpdateIntervalTicks))
        {
            float maxEnergy = MaxEnergy;
            WearableEnergyRefillUtility.RecoverEnergy(ref state.currentEnergy, maxEnergy);
            if (wearer.Spawned)
            {
                WearableEnergyRefillUtility.TryAutoStartFuelRefill(
                    wearer,
                    Defof_MEXY.MEXY_TacticalGear_RefillEnergy,
                    state.GearId,
                    state.currentEnergy,
                    maxEnergy,
                    WearableEnergyRefillUtility.TacticalGearFuelEnergy
                );
            }
        }

        if (!wearer.Spawned)
        {
            return;
        }

        if (parent.IsHashIntervalTick(ReloadScanIntervalTicks))
        {
            TryAutoStartReloadScan(wearer);
        }

        bool drafted = wearer.Drafted;
        if (drafted && !wasWearerDrafted && AutoDraftSustainedEnabled)
        {
            TacticalModuleDef module = GetInstalledSustainedModuleForSlot(0);
            if (module != null && !IsSustainedModuleEnabled(module.defName))
            {
                EnableSustainedModule(module.defName);
            }
        }
        else if (!drafted && wasWearerDrafted)
        {
            TacticalModuleDef module = GetInstalledSustainedModuleForSlot(0);
            if (module != null && IsSustainedModuleEnabled(module.defName))
            {
                DisableSustainedModule(module.defName, showMessage: false);
            }
        }
        wasWearerDrafted = drafted;

        if (state?.enabledSustainedModuleIds.NullOrEmpty() != false)
        {
            return;
        }

        PruneEnabledSustainedModules();
        int ticks = Find.TickManager.TicksGame;
        for (int i = state.enabledSustainedModuleIds.Count - 1; i >= 0; i--)
        {
            string moduleId = state.enabledSustainedModuleIds[i];
            TacticalModuleDef module = ResolveInstalledSustainedModule(moduleId);
            if (module == null)
            {
                DisableSustainedModule(moduleId, showMessage: false);
                continue;
            }

            if (!nextEnergyTickByModule.TryGetValue(module.defName, out int nextEnergyTick) || ticks >= nextEnergyTick)
            {
                if (!TryConsumeEnergy(module.energyCost))
                {
                    DisableSustainedModule(module.defName, showMessage: true);
                    continue;
                }

                ApplySustainedModuleEffect(module, wearer);
                nextEnergyTickByModule[module.defName] = ticks + Mathf.Max(1, module.refreshIntervalTicks);
            }

            bool hasIntervalEffect = module.HasWorker
                ? module.Worker.HasIntervalEffect(module)
                : module.runtimeEffect == TacticalModuleRuntimeEffect.Detector;
            if (hasIntervalEffect)
            {
                if (!nextDetectionTickByModule.TryGetValue(module.defName, out int nextDetectionTick))
                {
                    nextDetectionTick = ticks + Mathf.Max(1, module.detectionIntervalTicks);
                    nextDetectionTickByModule[module.defName] = nextDetectionTick;
                }

                if (ticks >= nextDetectionTick)
                {
                    if (module.HasWorker)
                    {
                        module.Worker.RunIntervalEffect(this, module, wearer);
                    }
                    else
                    {
                        RunDetectorModule(module, wearer);
                    }
                    nextDetectionTickByModule[module.defName] = ticks + Mathf.Max(1, module.detectionIntervalTicks);
                }
            }
        }
    }

    public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
    {
        foreach (Gizmo gizmo in base.CompGetWornGizmosExtra())
        {
            yield return gizmo;
        }

        yield return new Gizmo_TacticalGearPanel(this);

        if (Prefs.DevMode)
        {
            yield return new Command_Action
            {
                defaultLabel = "MEXY_TacticalGear_DebugFillChargesLabel".Translate(),
                defaultDesc = "MEXY_TacticalGear_DebugFillChargesDesc".Translate(),
                icon = TexCommand.DesirePower,
                action = delegate
                {
                    int filled = 0;
                    List<string> activeIds = state?.activeModuleIds;
                    if (activeIds != null)
                    {
                        for (int i = 0; i < activeIds.Count; i++)
                        {
                            TacticalModuleDef module = ResolveInstalledActiveModule(activeIds[i]);
                            if (module?.maxCharges > 0)
                            {
                                GetOrCreateChargeEntry(module.defName, create: true).charges = module.maxCharges;
                                filled++;
                            }
                        }
                    }

                    ClearPendingReload();
                    Messages.Message("MEXY_TacticalGear_DebugFilledCharges".Translate(filled), parent, MessageTypeDefOf.TaskCompletion, false);
                },
                Order = -9976f
            };
        }
    }

    public void NotifyModuleConfigurationChanged()
    {
        state?.EnforceModuleLimits();
        MarkModuleIdCachesDirty();
        PruneEnabledSustainedModules();
        PruneActiveModuleCharges();
        PruneReloadState();
        if (!HasEnabledRuntimeEffect(TacticalModuleRuntimeEffect.Exoskeleton))
        {
            RemoveRuntimeHediff(Defof_MEXY.MEXY_TacticalGear_Exoskeleton);
        }

        if (!HasEnabledRuntimeEffect(TacticalModuleRuntimeEffect.MindStabilizer))
        {
            RemoveRuntimeHediff(Defof_MEXY.MEXY_TacticalGear_MindStabilizer);
        }
    }

    public int GetActiveModuleCharges(string moduleId)
    {
        TacticalModuleChargeEntry entry = GetOrCreateChargeEntry(moduleId, create: false);
        return Mathf.Max(0, entry?.charges ?? 0);
    }

    public bool TryConsumeActiveModuleCharge(string moduleId)
    {
        TacticalModuleChargeEntry entry = GetOrCreateChargeEntry(moduleId, create: false);
        if (entry == null || entry.charges <= 0)
        {
            return false;
        }

        entry.charges--;
        return true;
    }

    internal TacticalModuleDef GetInstalledSustainedModuleForSlot(int slotIndex)
    {
        List<string> moduleIds = state?.sustainedModuleIds;
        return moduleIds != null && slotIndex >= 0 && slotIndex < moduleIds.Count
            ? ResolveInstalledSustainedModule(moduleIds[slotIndex])
            : null;
    }

    internal TacticalModuleDef GetInstalledActiveModuleForSlot(int slotIndex)
    {
        List<string> moduleIds = state?.activeModuleIds;
        return moduleIds != null && slotIndex >= 0 && slotIndex < moduleIds.Count
            ? ResolveInstalledActiveModule(moduleIds[slotIndex])
            : null;
    }

    internal bool IsSustainedModuleActive(TacticalModuleDef module) =>
        module != null && IsSustainedModuleEnabled(module.defName);

    internal bool AutoDraftSustainedEnabled => state?.autoDraftSustainedEnabled == true;

    internal void ToggleSustainedModule(TacticalModuleDef module)
    {
        if (module == null || !module.SupportsSustainedToggle)
        {
            return;
        }

        if (IsSustainedModuleEnabled(module.defName))
        {
            DisableSustainedModule(module.defName, showMessage: false);
        }
        else
        {
            EnableSustainedModule(module.defName);
        }
    }

    internal void ToggleAutoDraftSustainedModule(TacticalModuleDef module)
    {
        if (state == null)
        {
            return;
        }

        state.autoDraftSustainedEnabled = !state.autoDraftSustainedEnabled;
    }

    internal bool AutoReloadEnabled => state?.autoReloadEnabled != false;

    internal void ToggleAutoReload()
    {
        if (state != null)
        {
            state.autoReloadEnabled = !state.autoReloadEnabled;
        }
    }

    internal void StartManualReloadScan() => TryStartReloadScan(manual: true);

    internal void StartManualReloadScan(TacticalModuleDef module) => TryStartReloadScan(manual: true, module);

    internal void StartActiveModuleTargeting(TacticalModuleDef module)
    {
        if (module == null || !module.SupportsActiveUse)
        {
            return;
        }

        int charges = GetActiveModuleCharges(module.defName);
        if (charges <= 0)
        {
            Messages.Message("MEXY_TacticalGear_NoCharges".Translate(), parent, MessageTypeDefOf.RejectInput, false);
            return;
        }

        BuildActiveModuleCommand(module, charges)?.ProcessInput(Event.current);
    }

    internal string FormatModuleReloadCost(TacticalModuleDef module) =>
        FormatThingCostList(module?.reloadCostList);

    private Command_Target BuildActiveModuleCommand(TacticalModuleDef module, int charges)
    {
        Pawn wearer = OwnerPawn;
        if (wearer == null || module == null)
        {
            return null;
        }

        Command_Target command = new global::MiliraExpandedXY.Command_TargetWithRangePreview
        {
            defaultLabel = "MEXY_TacticalGear_UseModuleLabel".Translate(module.EditorLabel),
            defaultDesc = "MEXY_TacticalGear_UseModuleDesc".Translate(module.EditorLabel, charges, module.maxCharges),
            icon = TexCommand.Attack,
            targetingParams = BuildTargetingParameters(module, wearer),
            action = target => TryUseActiveModule(module, target),
            Order = -9978f,
            displayRange = module.range > 0f && module.range < 999f ? module.range : -1f,
            rangeCenter = wearer,
            rangeColor = Color.cyan
        };

        if (charges <= 0)
        {
            command.Disable("MEXY_TacticalGear_NoCharges".Translate());
        }

        return command;
    }

    private TargetingParameters BuildTargetingParameters(TacticalModuleDef module, Pawn wearer)
    {
        TargetingParameters parameters = new()
        {
            canTargetPawns = module.activeTargetMode is TacticalActiveTargetMode.Pawn or TacticalActiveTargetMode.HostilePawn,
            canTargetSelf = module.activeTargetMode == TacticalActiveTargetMode.Pawn,
            canTargetCorpses = false,
            canTargetBuildings = false,
            canTargetLocations = module.activeTargetMode is TacticalActiveTargetMode.Cell or TacticalActiveTargetMode.TwoCells,
            mapObjectTargetsMustBeAutoAttackable = false,
            validator = target =>
            {
                if (!TargetCellInRange(wearer, target.Cell, module.range))
                {
                    return false;
                }

                if (module.activeTargetMode == TacticalActiveTargetMode.HostilePawn)
                {
                    return target.Thing is Pawn pawn && pawn.Spawned && !pawn.Dead && pawn.HostileTo(wearer);
                }

                if (module.activeTargetMode == TacticalActiveTargetMode.Pawn)
                {
                    return target.Thing is Pawn pawn && pawn.Spawned && !pawn.Dead;
                }

                return target.Cell.IsValid && target.Cell.InBounds(wearer.Map);
            }
        };
        return parameters;
    }

    private void TryUseActiveModule(TacticalModuleDef module, LocalTargetInfo target)
    {
        Pawn wearer = OwnerPawn;
        if (wearer?.Map == null || module == null || GetActiveModuleCharges(module.defName) <= 0)
        {
            return;
        }

        if (!TargetCellInRange(wearer, target.Cell, module.range))
        {
            Messages.Message("MEXY_TacticalGear_TargetOutOfRange".Translate(), MessageTypeDefOf.RejectInput, false);
            return;
        }

        if (module.HasWorker && module.Worker.TryStartActiveUse(this, module, target))
        {
            return;
        }

        if (module.runtimeEffect == TacticalModuleRuntimeEffect.Healing)
        {
            Pawn targetPawn = target.Thing as Pawn;
            if (targetPawn == null || targetPawn.Dead)
            {
                return;
            }

            Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_TacticalGear_Heal, targetPawn);
            job.count = state.GearId;
            job.maxNumMeleeAttacks = Mathf.Max(1, module.warmupTicks);
            wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            return;
        }

        if (module.activeTargetMode == TacticalActiveTargetMode.TwoCells)
        {
            IntVec3 start = target.Cell;
            Find.Targeter.BeginTargeting(
                new TargetingParameters
                {
                    canTargetPawns = false,
                    canTargetCorpses = false,
                    canTargetBuildings = false,
                    canTargetLocations = true,
                    validator = second =>
                        second.Cell.IsValid
                        && second.Cell.InBounds(wearer.Map)
                        && start.DistanceTo(second.Cell) <= Mathf.Max(1, module.maxLineDistance)
                },
                second => TryStartActiveWarmupOnCells(module, start, second.Cell),
                wearer,
                null,
                TexCommand.Attack
            );
            return;
        }

        TacticalActiveWarmupThing.Spawn(module, wearer, state.GearId, target.Cell, default, hasSecondTarget: false, target.Thing as Pawn, visualOnly: false);
    }

    private void TryStartActiveWarmupOnCells(TacticalModuleDef module, IntVec3 start, IntVec3 end)
    {
        Pawn wearer = OwnerPawn;
        if (wearer?.Map == null || module == null || GetActiveModuleCharges(module.defName) <= 0)
        {
            return;
        }

        if (!start.InBounds(wearer.Map) || !end.InBounds(wearer.Map) || start.DistanceTo(end) > Mathf.Max(1, module.maxLineDistance))
        {
            Messages.Message("MEXY_TacticalGear_TargetOutOfRange".Translate(), MessageTypeDefOf.RejectInput, false);
            return;
        }

        TacticalActiveWarmupThing.Spawn(module, wearer, state.GearId, start, end, hasSecondTarget: true, null, visualOnly: false);
    }

    private bool TargetCellInRange(Pawn wearer, IntVec3 cell, float range)
    {
        return wearer?.Map != null
            && cell.IsValid
            && (range <= 0f || range >= 999f || wearer.Position.DistanceTo(cell) <= range);
    }

    private void TryAutoStartReloadScan(Pawn wearer)
    {
        if (!AutoReloadEnabled
            || wearer == null
            || wearer.Drafted
            || wearer.Downed
            || wearer.CurJobDef == Defof_MEXY.MEXY_TacticalGear_Reload
            || WearableEnergyRefillUtility.IsEnergyRefillJob(wearer.CurJobDef)
            || HasPendingReload())
        {
            return;
        }

        TryStartReloadScan(manual: false);
    }

    private void TryStartReloadScan(bool manual, TacticalModuleDef onlyModule = null)
    {
        Pawn wearer = OwnerPawn;
        if (wearer?.Map == null)
        {
            return;
        }

        PruneActiveModuleCharges();
        PruneReloadState();
        if (HasPendingReload())
        {
            if (manual)
            {
                Messages.Message("MEXY_TacticalGear_ReloadAlreadyPending".Translate(), parent, MessageTypeDefOf.RejectInput, false);
            }
            return;
        }

        List<TacticalModuleDef> modules = onlyModule?.UsesReloadCharges == true && ResolveInstalledActiveModule(onlyModule.defName) != null
            ? new List<TacticalModuleDef> { onlyModule }
            : BuildInstalledActiveReloadModules();
        bool hasModuleNeedingReload = false;
        bool sawMissingMaterials = false;
        int ticks = Find.TickManager.TicksGame;
        for (int i = 0; i < modules.Count; i++)
        {
            TacticalModuleDef module = modules[i];
            int missingCharges = module.maxCharges - GetActiveModuleCharges(module.defName);
            if (missingCharges <= 0)
            {
                continue;
            }

            hasModuleNeedingReload = true;
            if (!manual && IsReloadBlacklisted(module.defName, ticks))
            {
                continue;
            }

            if (TryBuildReloadJob(wearer, module, missingCharges, manual, out Job job, out int reloadCharges))
            {
                state.pendingReloadModuleId = module.defName;
                state.pendingReloadCharges = reloadCharges;
                if (!wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc))
                {
                    ClearPendingReload();
                    return;
                }

                if (manual)
                {
                    Messages.Message("MEXY_TacticalGear_ReloadJobStarted".Translate(module.EditorLabel, reloadCharges), parent, MessageTypeDefOf.TaskCompletion, false);
                }
                return;
            }

            sawMissingMaterials = true;
            if (!manual)
            {
                SetReloadBlacklist(module.defName, ticks + ReloadBlacklistTicks);
            }
        }

        if (!manual)
        {
            return;
        }

        if (!hasModuleNeedingReload)
        {
            Messages.Message("MEXY_TacticalGear_AllReloadsFull".Translate(), parent, MessageTypeDefOf.RejectInput, false);
        }
        else if (sawMissingMaterials)
        {
            Messages.Message("MEXY_TacticalGear_NoReloadMaterialsForAnyModule".Translate(), parent, MessageTypeDefOf.RejectInput, false);
        }
        else
        {
            Messages.Message("MEXY_TacticalGear_NoReloadCandidate".Translate(), parent, MessageTypeDefOf.RejectInput, false);
        }
    }

    private List<TacticalModuleDef> BuildInstalledActiveReloadModules()
    {
        List<TacticalModuleDef> modules = new();
        List<string> activeIds = state?.activeModuleIds;
        if (activeIds == null)
        {
            return modules;
        }

        for (int i = 0; i < activeIds.Count; i++)
        {
            TacticalModuleDef module = ResolveInstalledActiveModule(activeIds[i]);
            if (module?.UsesReloadCharges == true)
            {
                modules.Add(module);
            }
        }

        modules.SortBy(module => module.editorOrder, module => module.defName);
        return modules;
    }

    private bool TryBuildReloadJob(Pawn wearer, TacticalModuleDef module, int missingCharges, bool manual, out Job job, out int reloadCharges)
    {
        job = null;
        reloadCharges = 0;
        if (wearer?.Map == null || module?.reloadCostList.NullOrEmpty() != false || missingCharges <= 0)
        {
            return false;
        }

        int possibleCharges = missingCharges;
        for (int i = 0; i < module.reloadCostList.Count; i++)
        {
            ThingDefCountClass cost = module.reloadCostList[i];
            if (cost?.thingDef == null || cost.count <= 0)
            {
                continue;
            }

            int inventory = CountInventoryThing(wearer, cost.thingDef);
            int map = CountAvailableMapThing(wearer, cost.thingDef);
            int available = inventory + map;
            int possibleByThisCost = cost.count > 0 ? available / cost.count : missingCharges;
            if (available < cost.count)
            {
                return false;
            }

            possibleCharges = Mathf.Min(possibleCharges, possibleByThisCost);
        }

        reloadCharges = Mathf.Clamp(possibleCharges, 0, missingCharges);
        if (reloadCharges <= 0)
        {
            return false;
        }

        List<LocalTargetInfo> targets = new();
        List<int> counts = new();
        for (int i = 0; i < module.reloadCostList.Count; i++)
        {
            ThingDefCountClass cost = module.reloadCostList[i];
            if (cost?.thingDef == null || cost.count <= 0)
            {
                continue;
            }

            int remaining = cost.count * reloadCharges - CountInventoryThing(wearer, cost.thingDef);
            if (remaining <= 0)
            {
                continue;
            }

            if (!TryAppendMapReloadTargets(wearer, cost.thingDef, remaining, targets, counts))
            {
                return false;
            }
        }

        job = JobMaker.MakeJob(Defof_MEXY.MEXY_TacticalGear_Reload, wearer);
        job.SetTarget(TargetIndex.C, parent);
        job.maxNumMeleeAttacks = state.GearId;
        job.targetQueueB = targets;
        job.countQueue = counts;
        job.playerForced = manual;
        return true;
    }

    private bool TryAppendMapReloadTargets(Pawn wearer, ThingDef thingDef, int count, List<LocalTargetInfo> targets, List<int> counts)
    {
        int remaining = count;
        List<Thing> things = wearer.Map.listerThings.ThingsOfDef(thingDef);
        for (int i = 0; i < things.Count && remaining > 0; i++)
        {
            Thing thing = things[i];
            if (!IsUsableReloadMaterial(wearer, thing))
            {
                continue;
            }

            int take = Mathf.Min(remaining, thing.stackCount);
            targets.Add(thing);
            counts.Add(take);
            remaining -= take;
        }

        return remaining <= 0;
    }

    private bool IsUsableReloadMaterial(Pawn wearer, Thing thing)
    {
        return wearer?.Map != null
            && thing?.Spawned == true
            && !thing.IsForbidden(wearer)
            && wearer.CanReserveAndReach(thing, PathEndMode.ClosestTouch, Danger.Some);
    }

    private int CountInventoryThing(Pawn wearer, ThingDef thingDef)
    {
        if (wearer == null || thingDef == null)
        {
            return 0;
        }

        int total = 0;
        List<Thing> inventory = wearer.inventory?.innerContainer?.InnerListForReading;
        if (inventory != null)
        {
            for (int i = 0; i < inventory.Count; i++)
            {
                if (inventory[i]?.def == thingDef)
                {
                    total += inventory[i].stackCount;
                }
            }
        }

        return total;
    }

    private int CountAvailableMapThing(Pawn wearer, ThingDef thingDef)
    {
        if (wearer?.Map == null || thingDef == null)
        {
            return 0;
        }

        int total = 0;
        List<Thing> things = wearer.Map.listerThings.ThingsOfDef(thingDef);
        for (int i = 0; i < things.Count; i++)
        {
            Thing thing = things[i];
            if (IsUsableReloadMaterial(wearer, thing))
            {
                total += thing.stackCount;
            }
        }

        return total;
    }

    public bool HasPendingReload()
    {
        return state != null && !NormalizeModuleId(state.pendingReloadModuleId).NullOrEmpty() && state.pendingReloadCharges > 0;
    }

    public void ClearPendingReload()
    {
        if (state == null)
        {
            return;
        }

        state.pendingReloadModuleId = null;
        state.pendingReloadCharges = 0;
    }

    public bool TryResolvePendingReload(out TacticalModuleDef module, out int charges)
    {
        module = null;
        charges = 0;
        if (!HasPendingReload())
        {
            return false;
        }

        module = ResolveInstalledActiveModule(state.pendingReloadModuleId);
        if (module?.UsesReloadCharges != true)
        {
            return false;
        }

        int missing = module.maxCharges - GetActiveModuleCharges(module.defName);
        charges = Mathf.Min(state.pendingReloadCharges, missing);
        return charges > 0;
    }

    public bool TryFinishPendingReload(Pawn actor)
    {
        if (actor == null)
        {
            return false;
        }

        if (actor != OwnerPawn)
        {
            return false;
        }

        if (!HasPendingReload())
        {
            return false;
        }

        TacticalModuleDef module = ResolveInstalledActiveModule(state.pendingReloadModuleId);
        if (module?.UsesReloadCharges != true)
        {
            return false;
        }

        int currentCharges = GetActiveModuleCharges(module.defName);
        int missing = module.maxCharges - currentCharges;
        int charges = Mathf.Min(state.pendingReloadCharges, missing);
        if (charges <= 0)
        {
            return false;
        }

        if (!HasInventoryReloadMaterials(actor, module, charges))
        {
            return false;
        }

        ConsumeReloadMaterialsFromInventory(actor, module.reloadCostList, charges);
        TacticalModuleChargeEntry entry = GetOrCreateChargeEntry(module.defName, create: true);
        entry.charges = Mathf.Min(module.maxCharges, entry.charges + charges);
        Messages.Message("MEXY_TacticalGear_Reloaded".Translate(module.EditorLabel, charges), parent, MessageTypeDefOf.PositiveEvent, false);
        ClearPendingReload();
        return true;
    }

    private bool HasInventoryReloadMaterials(Pawn wearer, TacticalModuleDef module, int charges)
    {
        if (wearer == null || module?.reloadCostList == null || charges <= 0)
        {
            return false;
        }

        for (int i = 0; i < module.reloadCostList.Count; i++)
        {
            ThingDefCountClass cost = module.reloadCostList[i];
            if (cost?.thingDef != null && cost.count > 0 && CountInventoryThing(wearer, cost.thingDef) < cost.count * charges)
            {
                return false;
            }
        }

        return true;
    }

    private void ConsumeReloadMaterialsFromInventory(Pawn wearer, List<ThingDefCountClass> costs, int charges)
    {
        if (wearer == null || costs == null || charges <= 0)
        {
            return;
        }

        for (int i = 0; i < costs.Count; i++)
        {
            ThingDefCountClass cost = costs[i];
            int remaining = (cost?.count ?? 0) * charges;
            if (cost?.thingDef == null || remaining <= 0)
            {
                continue;
            }

            List<Thing> inventory = wearer.inventory?.innerContainer?.InnerListForReading;
            if (inventory != null)
            {
                for (int j = inventory.Count - 1; j >= 0 && remaining > 0; j--)
                {
                    Thing thing = inventory[j];
                    if (thing?.def != cost.thingDef)
                    {
                        continue;
                    }

                    int take = Mathf.Min(remaining, thing.stackCount);
                    thing.SplitOff(take).Destroy(DestroyMode.Vanish);
                    remaining -= take;
                }
            }
        }
    }

    private bool IsReloadBlacklisted(string moduleId, int ticks)
    {
        TacticalModuleReloadBlacklistEntry entry = GetOrCreateReloadBlacklistEntry(moduleId, create: false);
        return entry != null && ticks < entry.blacklistUntilTick;
    }

    private void SetReloadBlacklist(string moduleId, int untilTick)
    {
        TacticalModuleReloadBlacklistEntry entry = GetOrCreateReloadBlacklistEntry(moduleId, create: true);
        if (entry != null)
        {
            entry.blacklistUntilTick = untilTick;
        }
    }

    private TacticalModuleReloadBlacklistEntry GetOrCreateReloadBlacklistEntry(string moduleId, bool create)
    {
        string id = NormalizeModuleId(moduleId);
        if (id.NullOrEmpty() || state == null)
        {
            return null;
        }

        state.reloadBlacklist ??= new List<TacticalModuleReloadBlacklistEntry>();
        for (int i = 0; i < state.reloadBlacklist.Count; i++)
        {
            TacticalModuleReloadBlacklistEntry entry = state.reloadBlacklist[i];
            if (string.Equals(NormalizeModuleId(entry?.moduleId), id, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        if (!create)
        {
            return null;
        }

        TacticalModuleReloadBlacklistEntry created = new() { moduleId = id };
        state.reloadBlacklist.Add(created);
        return created;
    }

    private TacticalModuleChargeEntry GetOrCreateChargeEntry(string moduleId, bool create)
    {
        string id = NormalizeModuleId(moduleId);
        if (id.NullOrEmpty() || state == null)
        {
            return null;
        }

        state.activeModuleCharges ??= new List<TacticalModuleChargeEntry>();
        for (int i = 0; i < state.activeModuleCharges.Count; i++)
        {
            TacticalModuleChargeEntry entry = state.activeModuleCharges[i];
            if (string.Equals(NormalizeModuleId(entry?.moduleId), id, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        if (!create)
        {
            return null;
        }

        TacticalModuleChargeEntry created = new() { moduleId = id, charges = 0 };
        state.activeModuleCharges.Add(created);
        return created;
    }

    private void PruneActiveModuleCharges()
    {
        if (state?.activeModuleCharges == null)
        {
            return;
        }

        for (int i = state.activeModuleCharges.Count - 1; i >= 0; i--)
        {
            TacticalModuleChargeEntry entry = state.activeModuleCharges[i];
            TacticalModuleDef module = ResolveInstalledActiveModule(entry?.moduleId);
            if (module == null || module.maxCharges <= 0)
            {
                state.activeModuleCharges.RemoveAt(i);
            }
            else
            {
                entry.charges = Mathf.Clamp(entry.charges, 0, module.maxCharges);
            }
        }
    }

    private void PruneReloadState()
    {
        if (state == null)
        {
            return;
        }

        if (state.reloadBlacklist != null)
        {
            for (int i = state.reloadBlacklist.Count - 1; i >= 0; i--)
            {
                TacticalModuleReloadBlacklistEntry entry = state.reloadBlacklist[i];
                TacticalModuleDef module = ResolveInstalledActiveModule(entry?.moduleId);
                if (module?.UsesReloadCharges != true)
                {
                    state.reloadBlacklist.RemoveAt(i);
                }
            }
        }

        if (HasPendingReload())
        {
            TacticalModuleDef module = ResolveInstalledActiveModule(state.pendingReloadModuleId);
            if (module?.UsesReloadCharges != true || state.pendingReloadCharges <= 0 || GetActiveModuleCharges(module.defName) >= module.maxCharges)
            {
                ClearPendingReload();
            }
        }
    }

    private void EnsureModuleIdCaches()
    {
        if (!moduleIdCachesDirty)
        {
            return;
        }

        sustainedModuleIdCache.Clear();
        activeModuleIdCache.Clear();
        enabledSustainedModuleIdCache.Clear();

        void AddIds(List<string> source, HashSet<string> target)
        {
            if (source == null)
            {
                return;
            }

            for (int i = 0; i < source.Count; i++)
            {
                string id = NormalizeModuleId(source[i]);
                if (!id.NullOrEmpty())
                {
                    target.Add(id);
                }
            }
        }

        AddIds(state?.sustainedModuleIds, sustainedModuleIdCache);
        AddIds(state?.activeModuleIds, activeModuleIdCache);
        AddIds(state?.enabledSustainedModuleIds, enabledSustainedModuleIdCache);
        moduleIdCachesDirty = false;
    }

    private void MarkModuleIdCachesDirty()
    {
        moduleIdCachesDirty = true;
    }

    private TacticalModuleDef ResolveInstalledActiveModule(string moduleId)
    {
        string id = NormalizeModuleId(moduleId);
        EnsureModuleIdCaches();
        if (id.NullOrEmpty() || !activeModuleIdCache.Contains(id))
        {
            return null;
        }

        TacticalModuleDef module = DefDatabase<TacticalModuleDef>.GetNamedSilentFail(id);
        return module?.kind == TacticalModuleKind.Active ? module : null;
    }

    private float ResolveMaxEnergy()
    {
        float baseMax = Props?.maxEnergy ?? 500f;
        if (float.IsNaN(baseMax) || float.IsInfinity(baseMax) || baseMax < 0f)
        {
            baseMax = 500f;
        }

        return baseMax * ResolveQualityEnergyMultiplier();
    }

    private float ResolveQualityEnergyMultiplier()
    {
        QualityCategory quality = QualityCategory.Normal;
        parent?.TryGetQuality(out quality);
        return quality switch
        {
            QualityCategory.Awful => 0.8f,
            QualityCategory.Poor => 0.9f,
            QualityCategory.Good => 1.2f,
            QualityCategory.Excellent => 1.4f,
            QualityCategory.Masterwork => 1.6f,
            QualityCategory.Legendary => 1.8f,
            _ => 1f
        };
    }

    private void EnsureEnergyInitialized()
    {
        if (state == null)
        {
            return;
        }

        float maxEnergy = ResolveMaxEnergy();
        if (!state.energyInitialized)
        {
            state.currentEnergy = maxEnergy;
            state.energyInitialized = true;
            return;
        }

        state.currentEnergy = Mathf.Min(state.currentEnergy, maxEnergy);
    }

    private bool TryConsumeEnergy(float cost)
    {
        EnsureEnergyInitialized();
        if (float.IsNaN(cost) || float.IsInfinity(cost) || cost <= 0f)
        {
            return true;
        }

        if (state == null || state.currentEnergy < cost)
        {
            return false;
        }

        state.currentEnergy = Mathf.Max(0f, state.currentEnergy - cost);
        return true;
    }

    private bool IsSustainedModuleEnabled(string moduleId)
    {
        string id = NormalizeModuleId(moduleId);
        EnsureModuleIdCaches();
        return !id.NullOrEmpty() && enabledSustainedModuleIdCache.Contains(id);
    }

    private void EnableSustainedModule(string moduleId)
    {
        TacticalModuleDef module = ResolveInstalledSustainedModule(moduleId);
        if (module == null || !module.SupportsSustainedToggle)
        {
            return;
        }

        state.enabledSustainedModuleIds ??= new List<string>();
        if (!IsSustainedModuleEnabled(module.defName))
        {
            state.enabledSustainedModuleIds.Add(module.defName);
            MarkModuleIdCachesDirty();
        }

        int ticks = Find.TickManager.TicksGame;
        nextEnergyTickByModule[module.defName] = ticks;
        bool hasIntervalEffect = module.HasWorker
            ? module.Worker.HasIntervalEffect(module)
            : module.runtimeEffect == TacticalModuleRuntimeEffect.Detector;
        if (hasIntervalEffect)
        {
            nextDetectionTickByModule[module.defName] = ticks + Mathf.Max(1, module.detectionIntervalTicks);
        }
    }

    private void DisableSustainedModule(string moduleId, bool showMessage)
    {
        string id = NormalizeModuleId(moduleId);
        if (id.NullOrEmpty() || state?.enabledSustainedModuleIds == null)
        {
            return;
        }

        TacticalModuleDef module = DefDatabase<TacticalModuleDef>.GetNamedSilentFail(id);
        bool removed = false;
        for (int i = state.enabledSustainedModuleIds.Count - 1; i >= 0; i--)
        {
            if (string.Equals(NormalizeModuleId(state.enabledSustainedModuleIds[i]), id, StringComparison.OrdinalIgnoreCase))
            {
                state.enabledSustainedModuleIds.RemoveAt(i);
                removed = true;
            }
        }

        if (removed)
        {
            MarkModuleIdCachesDirty();
        }

        nextEnergyTickByModule.Remove(id);
        nextDetectionTickByModule.Remove(id);
        if (module?.HasWorker == true)
        {
            module.Worker.CleanupSustained(this, module);
        }
        else if (module?.runtimeEffect == TacticalModuleRuntimeEffect.Exoskeleton)
        {
            RemoveRuntimeHediff(Defof_MEXY.MEXY_TacticalGear_Exoskeleton);
        }
        else if (module?.runtimeEffect == TacticalModuleRuntimeEffect.MindStabilizer)
        {
            RemoveRuntimeHediff(Defof_MEXY.MEXY_TacticalGear_MindStabilizer);
        }

        if (showMessage)
        {
            Messages.Message("MEXY_TacticalGear_ModuleDisabledNoEnergy".Translate(module?.EditorLabel ?? id), MessageTypeDefOf.RejectInput, false);
        }
    }

    private void PruneEnabledSustainedModules()
    {
        if (state?.enabledSustainedModuleIds == null)
        {
            return;
        }

        for (int i = state.enabledSustainedModuleIds.Count - 1; i >= 0; i--)
        {
            TacticalModuleDef module = ResolveInstalledSustainedModule(state.enabledSustainedModuleIds[i]);
            if (module == null || !module.SupportsSustainedToggle)
            {
                string id = NormalizeModuleId(state.enabledSustainedModuleIds[i]);
                state.enabledSustainedModuleIds.RemoveAt(i);
                MarkModuleIdCachesDirty();
                nextEnergyTickByModule.Remove(id);
                nextDetectionTickByModule.Remove(id);
            }
        }
    }

    private TacticalModuleDef ResolveInstalledSustainedModule(string moduleId)
    {
        string id = NormalizeModuleId(moduleId);
        EnsureModuleIdCaches();
        if (id.NullOrEmpty() || !sustainedModuleIdCache.Contains(id))
        {
            return null;
        }

        TacticalModuleDef module = DefDatabase<TacticalModuleDef>.GetNamedSilentFail(id);
        return module?.kind == TacticalModuleKind.Sustained ? module : null;
    }

    private void ApplySustainedModuleEffect(TacticalModuleDef module, Pawn wearer)
    {
        if (module == null || wearer?.health?.hediffSet == null)
        {
            return;
        }

        if (module.HasWorker)
        {
            module.Worker.ApplySustained(this, module, wearer);
            return;
        }

        switch (module.runtimeEffect)
        {
            case TacticalModuleRuntimeEffect.RefractiveField:
                ApplyRuntimeHediff(wearer, ResolvePsychicInvisibilityDef(), module.hediffDurationTicks);
                break;
            case TacticalModuleRuntimeEffect.Exoskeleton:
            case TacticalModuleRuntimeEffect.MindStabilizer:
                ApplyRuntimeHediff(wearer, module.hediffDef, module.hediffDurationTicks);
                break;
        }
    }

    internal static void ApplyRuntimeHediff(Pawn pawn, HediffDef hediffDef, int durationTicks)
    {
        if (pawn?.health?.hediffSet == null || hediffDef == null)
        {
            return;
        }

        Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(hediffDef);
        if (hediff == null)
        {
            hediff = HediffMaker.MakeHediff(hediffDef, pawn);
            pawn.health.AddHediff(hediff);
        }

        hediff.TryGetComp<HediffComp_Disappears>()?.SetDuration(Mathf.Max(1, durationTicks));
    }

    internal void RunDetectorModule(TacticalModuleDef module, Pawn wearer)
    {
        if (wearer?.Map == null || module == null)
        {
            return;
        }

        IEnumerable<Thing> things = GenRadial.RadialDistinctThingsAround(
            wearer.Position,
            wearer.Map,
            Mathf.Max(0.1f, module.detectionRadius),
            useCenter: true
        );
        foreach (Thing thing in things)
        {
            if (thing is not Pawn target || target == wearer || target.Dead || !target.Spawned || !target.HostileTo(wearer))
            {
                continue;
            }

            if (!target.IsPsychologicallyInvisible())
            {
                continue;
            }

            RemoveDetectableInvisibilityHediffs(target);
            target.Notify_ForcedVisible();
            target.stances?.stunner?.StunFor(Mathf.Max(1, module.stunTicks), wearer, addBattleLog: false, showMote: true);
        }
    }

    private static void RemoveDetectableInvisibilityHediffs(Pawn pawn)
    {
        if (pawn?.health?.hediffSet == null)
        {
            return;
        }

        List<HediffDef> defs = ResolveDetectableInvisibilityDefs();
        for (int i = 0; i < defs.Count; i++)
        {
            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(defs[i]);
            if (hediff != null)
            {
                pawn.health.RemoveHediff(hediff);
            }
        }
    }

    internal void RemoveRuntimeHediff(HediffDef hediffDef)
    {
        Pawn wearer = OwnerPawn;
        if (wearer?.health?.hediffSet == null || hediffDef == null)
        {
            return;
        }

        Hediff hediff = wearer.health.hediffSet.GetFirstHediffOfDef(hediffDef);
        if (hediff != null)
        {
            wearer.health.RemoveHediff(hediff);
        }
    }

    private bool HasEnabledRuntimeEffect(TacticalModuleRuntimeEffect effect)
    {
        List<string> enabled = state?.enabledSustainedModuleIds;
        if (enabled == null)
        {
            return false;
        }

        for (int i = 0; i < enabled.Count; i++)
        {
            if (ResolveInstalledSustainedModule(enabled[i])?.runtimeEffect == effect)
            {
                return true;
            }
        }

        return false;
    }

    internal static HediffDef ResolvePsychicInvisibilityDef()
    {
        psychicInvisibilityDef ??= DefDatabase<HediffDef>.GetNamedSilentFail(PsychicInvisibilityDefName);
        return psychicInvisibilityDef;
    }

    private static List<HediffDef> ResolveDetectableInvisibilityDefs()
    {
        if (detectableInvisibilityDefs != null)
        {
            return detectableInvisibilityDefs;
        }

        detectableInvisibilityDefs = new List<HediffDef>();
        for (int i = 0; i < DetectableInvisibilityDefNames.Length; i++)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(DetectableInvisibilityDefNames[i]);
            if (def != null)
            {
                detectableInvisibilityDefs.Add(def);
            }
        }

        return detectableInvisibilityDefs;
    }

    private static bool ContainsModuleId(List<string> moduleIds, string moduleId)
    {
        string id = NormalizeModuleId(moduleId);
        if (id.NullOrEmpty() || moduleIds == null)
        {
            return false;
        }

        for (int i = 0; i < moduleIds.Count; i++)
        {
            if (string.Equals(NormalizeModuleId(moduleIds[i]), id, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string FormatThingCostList(List<ThingDefCountClass> costs)
    {
        if (costs.NullOrEmpty())
        {
            return "MEXY_TacticalGear_NoMaterialCost".Translate();
        }

        List<string> parts = new(costs.Count);
        for (int i = 0; i < costs.Count; i++)
        {
            ThingDefCountClass cost = costs[i];
            if (cost?.thingDef != null && cost.count > 0)
            {
                parts.Add("MEXY_DroneEditor_MaterialCount".Translate(cost.thingDef.LabelCap, cost.count));
            }
        }

        return parts.Count > 0 ? string.Join(", ", parts) : "MEXY_TacticalGear_NoMaterialCost".Translate();
    }

    private static string NormalizeModuleId(string moduleId) => moduleId?.Trim() ?? string.Empty;
}

public static class TacticalGearActiveEffectUtility
{
    public static bool ApplyActiveEffect(TacticalModuleDef module, Pawn wearer, LocalTargetInfo target, LocalTargetInfo secondTarget)
    {
        if (module == null || wearer?.Map == null)
        {
            return false;
        }

        if (module.HasWorker)
        {
            return module.Worker.CanApplyActive(module, wearer, target, secondTarget)
                && module.Worker.ApplyActive(module, wearer, target, secondTarget);
        }

        switch (module.runtimeEffect)
        {
            case TacticalModuleRuntimeEffect.Requiem:
                ApplyRequiem(module, wearer, target.Cell);
                return true;
            case TacticalModuleRuntimeEffect.Veil:
                ApplyVeil(module, wearer.Map, target.Cell, secondTarget.Cell);
                return true;
            case TacticalModuleRuntimeEffect.Dawn:
                SpawnDurationThing(Defof_MEXY.MEXY_TacticalGear_DawnLight, wearer.Map, target.Cell, module.durationTicks);
                return true;
            case TacticalModuleRuntimeEffect.Edict:
                return ApplyHediffToPawn(target.Thing as Pawn, Defof_MEXY.MEXY_TacticalGear_EdictComa, module.durationTicks);
            case TacticalModuleRuntimeEffect.Omen:
                ApplyOmen(module, wearer, target.Cell);
                return true;
            case TacticalModuleRuntimeEffect.Skyfire:
                ApplySkyfire(module, wearer.Map, target.Cell);
                return true;
            default:
                return false;
        }
    }

    public static void SpawnReleaseVisuals(TacticalModuleDef module, Map map, IntVec3 cell)
    {
        if (module == null || map == null || !cell.InBounds(map) || !module.releaseVisualsEnabled)
        {
            return;
        }

        Vector3 position = cell.ToVector3Shifted();
        if (module.ShouldSpawnReleaseFlash)
        {
            FleckCreationData flashData = FleckMaker.GetDataStatic(position, map, Defof_MEXY.MEXY_HammerLux_FlareFlash, 100f);
            flashData.instanceColor = module.ResolveRuneColor(outer: false);
            map.flecks.CreateFleck(flashData);
        }

        if (module.ShouldSpawnReleaseDistortion)
        {
            TacticalWarmupAreaMode areaMode = module.ResolveWarmupAreaMode();
            float diameter = module.outerRingDiameterOverride > 0f
                ? module.outerRingDiameterOverride
                : areaMode == TacticalWarmupAreaMode.SingleCell || module.runtimeEffect is TacticalModuleRuntimeEffect.Healing or TacticalModuleRuntimeEffect.Edict
                    ? module.SingleTargetRingDiameter
                    : Mathf.Max(module.SingleTargetRingDiameter, module.effectRadius * 2f);
            FleckCreationData distortionData = FleckMaker.GetDataStatic(position, map, Defof_MEXY.MEXY_TacticalGear_RepulsiveDistortion, Mathf.Max(0.1f, diameter / 34.8f));
            distortionData.instanceColor = module.ResolveRuneColor(outer: true);
            map.flecks.CreateFleck(distortionData);
        }
    }

    public static Color ResolveEffectColor(TacticalModuleRuntimeEffect effect, bool outer)
    {
        return effect switch
        {
            TacticalModuleRuntimeEffect.Healing => new Color(0.1f, 1f, 0.55f, 0.85f),
            TacticalModuleRuntimeEffect.Requiem => new Color(0.55f, 0.85f, 1f, 0.85f),
            TacticalModuleRuntimeEffect.Veil => new Color(1f, 1f, 1f, 0.8f),
            TacticalModuleRuntimeEffect.Dawn => new Color(1f, 0.82f, 0.25f, 0.9f),
            TacticalModuleRuntimeEffect.Edict => new Color(1f, 0.25f, 0.05f, 0.9f),
            TacticalModuleRuntimeEffect.Omen => outer ? new Color(0.65f, 0.02f, 0.02f, 0.85f) : new Color(0.35f, 0f, 0f, 0.9f),
            TacticalModuleRuntimeEffect.Skyfire => new Color(1f, 0.28f, 0.02f, 0.9f),
            _ => Color.white
        };
    }

    public static void GrantHealing(Pawn target, float amount)
    {
        if (target?.health?.hediffSet == null || target.Dead)
        {
            return;
        }

        Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(Defof_MEXY.MEXY_RapidRegeneration);
        if (existing is MiracleRegeneration_Hediff regeneration)
        {
            regeneration.AddHpCapacity(amount);
            regeneration.AddHpRemaining(amount);
            existing.TryGetComp<HediffComp_Disappears>()?.SetDuration(7500);
            return;
        }

        Hediff hediff = HediffMaker.MakeHediff(Defof_MEXY.MEXY_RapidRegeneration, target);
        if (hediff is MiracleRegeneration_Hediff newRegeneration)
        {
            newRegeneration.SetHpCapacity(amount);
            newRegeneration.SetHpRemaining(amount);
        }

        target.health.AddHediff(hediff);
    }

    internal static void ApplyRequiem(TacticalModuleDef module, Pawn wearer, IntVec3 center)
    {
        foreach (Thing thing in GenRadial.RadialDistinctThingsAround(center, wearer.Map, Mathf.Max(0.1f, module.effectRadius), useCenter: true))
        {
            if (thing is not Pawn target || target.Dead || !target.Spawned || !target.HostileTo(wearer) || target.RaceProps?.IsMechanoid == true)
            {
                continue;
            }

            ApplyHediffToPawn(target, Defof_MEXY.MEXY_TacticalGear_RequiemSleep, module.durationTicks);
        }
    }

    internal static void ApplyVeil(TacticalModuleDef module, Map map, IntVec3 start, IntVec3 end)
    {
        if (map == null || !start.InBounds(map) || !end.InBounds(map))
        {
            return;
        }

        foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(start, end))
        {
            if (cell.InBounds(map))
            {
                GenExplosion.DoExplosion(cell, map, 1.9f, DamageDefOf.Smoke, null, postExplosionGasType: GasType.BlindSmoke);
            }
        }
    }

    internal static void ApplyOmen(TacticalModuleDef module, Pawn wearer, IntVec3 center)
    {
        foreach (Thing thing in GenRadial.RadialDistinctThingsAround(center, wearer.Map, Mathf.Max(0.1f, module.effectRadius), useCenter: true))
        {
            if (thing is not Pawn target || target.Dead || !target.Spawned || !target.HostileTo(wearer) || target.RaceProps?.IsMechanoid == true)
            {
                continue;
            }

            MentalStateDef stateDef = Rand.Bool ? MentalStateDefOf.PanicFlee : MentalStateDefOf.Berserk;
            target.mindState?.mentalStateHandler?.TryStartMentalState(stateDef, reason: module.EditorLabel, forceWake: true);
        }
    }

    internal static void ApplySkyfire(TacticalModuleDef module, Map map, IntVec3 center)
    {
        if (map == null)
        {
            return;
        }

        foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, Mathf.Max(0.1f, module.effectRadius), useCenter: true))
        {
            if (cell.InBounds(map) && cell.Standable(map))
            {
                SpawnDurationThing(Defof_MEXY.MEXY_TacticalGear_Skyfire, map, cell, module.durationTicks);
            }
        }
    }

    internal static bool ApplyHediffToPawn(Pawn target, HediffDef hediffDef, int durationTicks)
    {
        if (target?.health?.hediffSet == null || hediffDef == null || target.Dead)
        {
            return false;
        }

        Hediff hediff = target.health.hediffSet.GetFirstHediffOfDef(hediffDef);
        if (hediff == null)
        {
            hediff = HediffMaker.MakeHediff(hediffDef, target);
            target.health.AddHediff(hediff);
        }

        hediff.TryGetComp<HediffComp_Disappears>()?.SetDuration(Mathf.Max(1, durationTicks));
        return true;
    }

    internal static void SpawnDurationThing(ThingDef def, Map map, IntVec3 cell, int durationTicks)
    {
        if (def == null || map == null || !cell.InBounds(map))
        {
            return;
        }

        Thing existing = cell.GetFirstThing(map, def);
        if (existing is TacticalDurationThing durationThing)
        {
            durationThing.ResetDuration(durationTicks);
            return;
        }

        Thing thing = GenSpawn.Spawn(ThingMaker.MakeThing(def), cell, map);
        if (thing is TacticalDurationThing spawned)
        {
            spawned.ResetDuration(durationTicks);
        }
    }
}

public class TacticalActiveWarmupThing : ThingWithComps
{
    private const float TargetRingDiameter = 2.2f;
    private const float VeilOuterRingDiameter = 3.8f;
    private const int RingFadeInTicks = 30;

    private string moduleId;
    private Pawn caster;
    private Pawn targetPawn;
    private int gearId;
    private IntVec3 targetCell;
    private IntVec3 secondTargetCell;
    private bool hasSecondTarget;
    private bool visualOnly;
    private int ticksLeft = 120;
    private int initialWarmupTicks = 120;

    private readonly MaterialPropertyBlock propertyBlock = new();
    private List<IntVec3> selectedCells;
    private List<IntVec3> areaCells;
    private float outerRingDiameter = TargetRingDiameter;

    public static TacticalActiveWarmupThing Spawn(
        TacticalModuleDef module,
        Pawn caster,
        int gearId,
        IntVec3 targetCell,
        IntVec3 secondTargetCell,
        bool hasSecondTarget,
        Pawn targetPawn,
        bool visualOnly
    )
    {
        if (module == null || caster?.Map == null || !targetCell.InBounds(caster.Map) || Defof_MEXY.MEXY_TacticalGear_ActiveWarmup == null)
        {
            return null;
        }

        TacticalActiveWarmupThing warmup = ThingMaker.MakeThing(Defof_MEXY.MEXY_TacticalGear_ActiveWarmup) as TacticalActiveWarmupThing;
        if (warmup == null)
        {
            return null;
        }

        GenSpawn.Spawn(warmup, targetCell, caster.Map);
        warmup.Initialize(module, caster, gearId, targetCell, secondTargetCell, hasSecondTarget, targetPawn, visualOnly);
        return warmup;
    }

    public void Initialize(
        TacticalModuleDef module,
        Pawn caster,
        int gearId,
        IntVec3 targetCell,
        IntVec3 secondTargetCell,
        bool hasSecondTarget,
        Pawn targetPawn,
        bool visualOnly
    )
    {
        moduleId = module?.defName;
        this.caster = caster;
        this.gearId = gearId;
        this.targetCell = targetCell;
        this.secondTargetCell = secondTargetCell;
        this.hasSecondTarget = hasSecondTarget;
        this.targetPawn = targetPawn;
        this.visualOnly = visualOnly;
        initialWarmupTicks = Mathf.Max(1, module?.warmupTicks ?? 120);
        ticksLeft = initialWarmupTicks;
        RebuildCachedCells();
    }

    protected override void Tick()
    {
        base.Tick();
        if (visualOnly && targetPawn != null && (!targetPawn.Spawned || targetPawn.Map != Map || targetPawn.Position != targetCell))
        {
            Destroy(DestroyMode.Vanish);
            return;
        }

        ticksLeft--;
        if (ticksLeft > 0)
        {
            return;
        }

        if (!visualOnly)
        {
            TryExecute();
        }

        Destroy(DestroyMode.Vanish);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref moduleId, "moduleId");
        Scribe_References.Look(ref caster, "caster");
        Scribe_References.Look(ref targetPawn, "targetPawn");
        Scribe_Values.Look(ref gearId, "gearId", 0);
        Scribe_Values.Look(ref targetCell, "targetCell");
        Scribe_Values.Look(ref secondTargetCell, "secondTargetCell");
        Scribe_Values.Look(ref hasSecondTarget, "hasSecondTarget", false);
        Scribe_Values.Look(ref visualOnly, "visualOnly", false);
        Scribe_Values.Look(ref ticksLeft, "ticksLeft", 120);
        Scribe_Values.Look(ref initialWarmupTicks, "initialWarmupTicks", 120);
    }

    private void TryExecute()
    {
        TacticalModuleDef module = ResolveModule();
        if (module == null || caster?.Map != Map || caster.Dead || !targetCell.InBounds(Map))
        {
            return;
        }

        if (!TacticalGearUtility.TryFindGear(caster, gearId, out ITacticalGear gear) || gear is not Comp_TacticalGearApparel comp)
        {
            return;
        }

        if (!IsInstalledActiveModule(gear.State, module.defName) || comp.GetActiveModuleCharges(module.defName) <= 0)
        {
            return;
        }

        if (module.activeTargetMode == TacticalActiveTargetMode.HostilePawn)
        {
            if (targetPawn == null || targetPawn.Dead || !targetPawn.Spawned || targetPawn.Map != Map || !targetPawn.HostileTo(caster))
            {
                return;
            }
        }
        else if (module.activeTargetMode == TacticalActiveTargetMode.TwoCells)
        {
            if (!hasSecondTarget || !secondTargetCell.InBounds(Map))
            {
                return;
            }
        }

        LocalTargetInfo primary = targetPawn != null ? new LocalTargetInfo(targetPawn) : new LocalTargetInfo(targetCell);
        LocalTargetInfo secondary = hasSecondTarget ? new LocalTargetInfo(secondTargetCell) : default;
        if (TacticalGearActiveEffectUtility.ApplyActiveEffect(module, caster, primary, secondary) && comp.TryConsumeActiveModuleCharge(module.defName))
        {
            TacticalGearActiveEffectUtility.SpawnReleaseVisuals(module, Map, primary.Cell);
            SoundDefOf.Psycast_Skip_Entry.PlayOneShot(new TargetInfo(targetCell, Map));
        }
    }

    private static bool IsInstalledActiveModule(TacticalGearState state, string id)
    {
        List<string> moduleIds = state?.activeModuleIds;
        if (moduleIds == null || id.NullOrEmpty())
        {
            return false;
        }

        for (int i = 0; i < moduleIds.Count; i++)
        {
            if (string.Equals(moduleIds[i]?.Trim(), id, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private TacticalModuleDef ResolveModule() => moduleId.NullOrEmpty() ? null : DefDatabase<TacticalModuleDef>.GetNamedSilentFail(moduleId);

    private void RebuildCachedCells()
    {
        TacticalModuleDef module = ResolveModule();
        selectedCells = new List<IntVec3>();
        areaCells = new List<IntVec3>();
        outerRingDiameter = TargetRingDiameter;
        if (module == null || Map == null)
        {
            return;
        }

        if (targetCell.InBounds(Map))
        {
            selectedCells.Add(targetCell);
        }

        TacticalWarmupAreaMode areaMode = module.ResolveWarmupAreaMode();
        if (areaMode == TacticalWarmupAreaMode.Line)
        {
            if (hasSecondTarget && secondTargetCell.InBounds(Map))
            {
                selectedCells.Add(secondTargetCell);
                foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(targetCell, secondTargetCell))
                {
                    if (cell.InBounds(Map))
                    {
                        areaCells.Add(cell);
                    }
                }
            }

            outerRingDiameter = module.outerRingDiameterOverride > 0f ? module.outerRingDiameterOverride : VeilOuterRingDiameter;
            return;
        }

        if (targetCell.InBounds(Map))
        {
            areaCells.Add(targetCell);
        }

        outerRingDiameter = module.outerRingDiameterOverride > 0f
            ? module.outerRingDiameterOverride
            : areaMode == TacticalWarmupAreaMode.SingleCell || module.runtimeEffect is TacticalModuleRuntimeEffect.Healing or TacticalModuleRuntimeEffect.Edict
                ? module.SingleTargetRingDiameter
            : Mathf.Max(TargetRingDiameter, module.effectRadius * 2f);
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        TacticalModuleDef module = ResolveModule();
        if (module == null)
        {
            return;
        }

        if (selectedCells == null || areaCells == null)
        {
            RebuildCachedCells();
        }

        Color innerColor = module.ResolveRuneColor(outer: false);
        Color outerColor = module.ResolveRuneColor(outer: true);
        int totalTicks = Mathf.Max(ticksLeft, initialWarmupTicks > 0 ? initialWarmupTicks : module.warmupTicks);
        float fade = Mathf.Clamp01((totalTicks - ticksLeft) / (float)RingFadeInTicks);
        innerColor.a *= fade;
        outerColor.a *= fade;
        DrawRingCells(areaCells, outerRingDiameter, outerColor, global::MiliraExpandedXY.MaterialLib.effectOutterRuneWithRingMaterial);
        DrawRingCells(selectedCells, module.SingleTargetRingDiameter, innerColor, global::MiliraExpandedXY.MaterialLib.effectInnerRuneWithRingMaterial);
    }

    private void DrawRingCells(List<IntVec3> cells, float diameter, Color color, Material material)
    {
        if (cells.NullOrEmpty() || material == null)
        {
            return;
        }

        Mesh mesh = MeshPool.GridPlane(new Vector2(diameter, diameter));
        propertyBlock.SetColor(ShaderPropertyIDs.Color, color);
        for (int i = 0; i < cells.Count; i++)
        {
            if (!cells[i].InBounds(Map))
            {
                continue;
            }

            Vector3 pos = cells[i].ToVector3Shifted();
            pos.y = AltitudeLayer.MetaOverlays.AltitudeFor();
            Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.identity, Vector3.one);
            Graphics.DrawMesh(mesh, matrix, material, 0, null, 0, propertyBlock);
        }
    }
}

public static class TacticalGearUtility
{
    public static List<ITacticalGear> FindGear(Pawn pawn)
    {
        List<ITacticalGear> gear = new();
        List<Apparel> wornApparel = pawn?.apparel?.WornApparel;
        if (wornApparel == null)
        {
            return gear;
        }

        for (int i = 0; i < wornApparel.Count; i++)
        {
            Comp_TacticalGearApparel comp = wornApparel[i]?.TryGetComp<Comp_TacticalGearApparel>();
            if (comp != null)
            {
                gear.Add(comp);
            }
        }

        EnsureUniqueGearIds(gear);
        return gear;
    }

    public static bool TryFindGear(Pawn pawn, int gearId, out ITacticalGear gear)
    {
        gear = null;
        List<ITacticalGear> gearList = FindGear(pawn);
        for (int i = 0; i < gearList.Count; i++)
        {
            if (gearList[i]?.State?.GearId == gearId)
            {
                gear = gearList[i];
                return true;
            }
        }

        return false;
    }

    public static List<TacticalModuleDef> BuildEditorModuleDefs(TacticalModuleKind kind)
    {
        List<TacticalModuleDef> defs = new(DefDatabase<TacticalModuleDef>.AllDefsListForReading);
        defs.Sort((a, b) =>
        {
            int orderA = a?.editorOrder ?? 10000;
            int orderB = b?.editorOrder ?? 10000;
            if (orderA != orderB)
            {
                return orderA.CompareTo(orderB);
            }

            return string.Compare(a?.defName, b?.defName, StringComparison.OrdinalIgnoreCase);
        });

        for (int i = defs.Count - 1; i >= 0; i--)
        {
            if (defs[i]?.editorSelectable == false || defs[i]?.kind != kind)
            {
                defs.RemoveAt(i);
            }
        }

        return defs;
    }

    public static void OpenGearFloatMenu(Pawn pawn, Building station)
    {
        List<ITacticalGear> gearList = FindGear(pawn);
        List<FloatMenuOption> options = new();
        if (gearList.Count == 0)
        {
            options.Add(new FloatMenuOption("MEXY_TacticalGear_NoGear".Translate(), null));
        }
        else
        {
            for (int i = 0; i < gearList.Count; i++)
            {
                ITacticalGear gear = gearList[i];
                int gearId = gear.State.GearId;
                int moduleCount = (gear.State.sustainedModuleIds?.Count ?? 0) + (gear.State.activeModuleIds?.Count ?? 0);
                string label = "MEXY_TacticalGear_MenuGearLabel".Translate(
                    gear.Label,
                    moduleCount,
                    gear.CurrentEnergy.ToString("0"),
                    gear.MaxEnergy.ToString("0")
                );
                options.Add(new FloatMenuOption(label, () => TryStartEditJob(pawn, station, gearId)));
            }
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static void TryStartEditJob(Pawn pawn, Building station, int gearId)
    {
        if (pawn == null || station == null || Defof_MEXY.MEXY_EditTacticalGear == null)
        {
            return;
        }

        if (!pawn.CanReserveAndReach(station, PathEndMode.InteractionCell, Danger.Some))
        {
            Messages.Message("MEXY_TacticalGear_CannotReachEditor".Translate(), MessageTypeDefOf.RejectInput, false);
            return;
        }

        Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_EditTacticalGear, station, station.InteractionCell);
        job.count = gearId;
        pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }

    private static void EnsureUniqueGearIds(List<ITacticalGear> gearList)
    {
        HashSet<int> seen = new();
        for (int i = 0; i < gearList.Count; i++)
        {
            TacticalGearState state = gearList[i]?.State;
            if (state == null)
            {
                continue;
            }

            int id = state.GearId;
            while (!seen.Add(id))
            {
                state.RegenerateGearId();
                id = state.GearId;
            }
        }
    }
}

[StaticConstructorOnStartup]
internal sealed class Gizmo_TacticalGearPanel : Gizmo
{
    private const float CellWidth = 100f;
    private const float CellHeight = 30f;
    private const float CellGapX = 10f;
    private const float CellGapY = 5f;
    private const float Width = CellWidth * 3f + CellGapX * 4f;
    private const float PanelHeight = CellHeight * 2f + CellGapY * 3f;
    private static readonly Color ColorPanelBorder = new(51f / 255f, 65f / 255f, 85f / 255f, 0.55f);
    private static readonly Color ColorPanelFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.72f);
    private static readonly Color ColorToolbarFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.55f);
    private static readonly Color ColorBorderHover = new(31f / 255f, 190f / 255f, 214f / 255f, 0.5f);
    private static readonly Color ColorCornerTrim = new(31f / 255f, 190f / 255f, 214f / 255f, 0.6f);
    private static readonly Color ColorHeaderAccent = new(34f / 255f, 211f / 255f, 238f / 255f, 1f);
    private static readonly Color ColorHeaderSubtitle = new(144f / 255f, 161f / 255f, 185f / 255f, 1f);
    private static readonly Color ColorSelectedFill = new(34f / 255f, 211f / 255f, 238f / 255f, 0.2f);
    private static readonly Texture2D EnergyFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.62f));
    private static readonly Texture2D ActiveFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(31f / 255f, 190f / 255f, 214f / 255f, 0.55f));
    private static readonly Texture2D EmptyBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.9f));
    private readonly Comp_TacticalGearApparel gear;

    public Gizmo_TacticalGearPanel(Comp_TacticalGearApparel gear)
    {
        this.gear = gear;
        Order = -9979f;
    }

    public override float GetWidth(float maxWidth) => Width;

    public override GizmoResult GizmoOnGUI(Vector2 top, float maxWidth, GizmoRenderParms parms)
    {
        Rect panel = new(top.x, top.y, GetWidth(maxWidth), PanelHeight);
        DrawCodexFrame(panel, ColorPanelFill, ColorPanelBorder, ColorCornerTrim, 14f, 2f);

        GameFont oldFont = Text.Font;
        TextAnchor oldAnchor = Text.Anchor;
        bool oldWordWrap = Text.WordWrap;
        Color oldColor = GUI.color;
        Text.Font = GameFont.Tiny;
        Text.Anchor = TextAnchor.MiddleLeft;
        Text.WordWrap = false;

        DrawSustainedButton(Cell(panel, 0, 0));
        DrawAutoReloadButton(Cell(panel, 1, 0));
        DrawActiveModuleCell(Cell(panel, 2, 0), 0);
        DrawEnergy(new Rect(Cell(panel, 0, 1).x, Cell(panel, 0, 1).y, CellWidth * 2f + CellGapX, CellHeight));
        DrawActiveModuleCell(Cell(panel, 2, 1), 1);

        Text.WordWrap = oldWordWrap;
        Text.Anchor = oldAnchor;
        Text.Font = oldFont;
        GUI.color = oldColor;
        return new GizmoResult(GizmoState.Clear);
    }

    private void DrawEnergy(Rect rect)
    {
        float current = gear?.CurrentEnergy ?? 0f;
        float max = gear?.MaxEnergy ?? 0f;
        DrawProgressBar(
            rect.ContractedBy(3f),
            max > 0f ? Mathf.Clamp01(current / max) : 0f,
            "MEXY_TacticalGear_EnergyGizmo".Translate(current.ToString("0.#"), max.ToString("0.#")),
            EnergyFillTex
        );
        TooltipHandler.TipRegion(rect, (gear?.Label ?? "Tactical gear") + "\n" + "MEXY_TacticalGear_EnergyGizmo".Translate(current.ToString("0.##"), max.ToString("0.##")));
    }

    private void DrawSustainedButton(Rect rect)
    {
        TacticalModuleDef module = gear?.GetInstalledSustainedModuleForSlot(0);
        bool active = gear?.IsSustainedModuleActive(module) == true;
        bool autoDraft = gear?.AutoDraftSustainedEnabled == true;
        DrawCodexFrame(
            rect,
            active ? ColorSelectedFill : ColorToolbarFill,
            module != null && Mouse.IsOver(rect) ? ColorBorderHover : ColorPanelBorder,
            active ? ColorHeaderAccent : ColorCornerTrim,
            8f,
            2f
        );
        GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + (rect.height - 18f) * 0.5f, 18f, 18f), autoDraft ? Widgets.CheckboxOnTex : Widgets.CheckboxOffTex);
        Text.Anchor = TextAnchor.MiddleRight;
        Text.Font = GameFont.Tiny;
        GUI.color = module == null ? Color.gray : active ? ColorHeaderAccent : Color.white;
        Widgets.Label(new Rect(rect.x + 28f, rect.y, rect.width - 34f, rect.height), module?.EditorLabel ?? "MEXY_TacticalGear_GizmoEmptySlot".Translate().ToString());
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.MiddleLeft;

        if (module == null)
        {
            TooltipHandler.TipRegion(rect, "MEXY_TacticalGear_GizmoEmptySlot".Translate());
            return;
        }

        TooltipHandler.TipRegion(
            rect,
            "MEXY_TacticalGear_GizmoSustainedButtonTooltip".Translate(
                module.EditorLabel,
                module.energyCost.ToString("0.#"),
                Mathf.Max(1, module.refreshIntervalTicks).ToStringTicksToPeriod(),
                (autoDraft ? "MEXY_TacticalGear_GizmoOn" : "MEXY_TacticalGear_GizmoOff").Translate()
            )
        );

        Event e = Event.current;
        if (e.type == EventType.MouseUp && rect.Contains(e.mousePosition))
        {
            if (e.button == 0)
            {
                gear.ToggleSustainedModule(module);
                e.Use();
            }
            else if (e.button == 1)
            {
                gear.ToggleAutoDraftSustainedModule(module);
                e.Use();
            }
        }
    }

    private void DrawAutoReloadButton(Rect rect)
    {
        bool enabled = gear?.AutoReloadEnabled == true;
        DrawCodexFrame(
            rect,
            enabled ? ColorSelectedFill : ColorToolbarFill,
            Mouse.IsOver(rect) ? ColorBorderHover : ColorPanelBorder,
            enabled ? ColorHeaderAccent : ColorCornerTrim,
            8f,
            2f
        );
        GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + (rect.height - 18f) * 0.5f, 18f, 18f), enabled ? Widgets.CheckboxOnTex : Widgets.CheckboxOffTex);
        Text.Anchor = TextAnchor.MiddleRight;
        Text.Font = GameFont.Tiny;
        GUI.color = enabled ? ColorHeaderAccent : Color.white;
        Widgets.Label(new Rect(rect.x + 28f, rect.y, rect.width - 34f, rect.height), "MEXY_TacticalGear_GizmoAutoReload".Translate());
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.MiddleLeft;
        if (Widgets.ButtonInvisible(rect))
        {
            gear?.ToggleAutoReload();
        }
        TooltipHandler.TipRegion(rect, "MEXY_TacticalGear_GizmoAutoReloadDesc".Translate());
    }

    private void DrawActiveModuleCell(Rect rect, int slotIndex)
    {
        TacticalModuleDef module = gear?.GetInstalledActiveModuleForSlot(slotIndex);
        if (module == null)
        {
            DrawEmptyCell(rect, "MEXY_TacticalGear_GizmoActiveSlot".Translate(slotIndex + 1));
            return;
        }

        int charges = gear.GetActiveModuleCharges(module.defName);
        int maxCharges = Mathf.Max(0, module.maxCharges);
        bool canReload = module.UsesReloadCharges;
        bool canUse = charges > 0 && module.SupportsActiveUse;
        DrawCodexFrame(
            rect,
            ColorToolbarFill,
            (canUse || canReload) && Mouse.IsOver(rect) ? ColorBorderHover : ColorPanelBorder,
            (canUse || canReload) && Mouse.IsOver(rect) ? ColorHeaderAccent : ColorCornerTrim,
            8f,
            2f
        );
        Rect barRect = rect.ContractedBy(3f);
        Widgets.FillableBar(
            barRect,
            maxCharges > 0 ? Mathf.Clamp01(charges / (float)maxCharges) : 0f,
            ActiveFillTex,
            EmptyBarTex,
            doBorder: false
        );
        Text.Font = GameFont.Tiny;
        Text.Anchor = TextAnchor.MiddleLeft;
        GUI.color = Color.white;
        Widgets.Label(new Rect(rect.x + 7f, rect.y, 34f, rect.height), $"{charges}/{maxCharges}");
        Text.Anchor = TextAnchor.MiddleRight;
        Widgets.Label(new Rect(rect.x + 43f, rect.y, rect.width - 50f, rect.height), module.EditorLabel);
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.MiddleLeft;

        TooltipHandler.TipRegion(
            rect,
            "MEXY_TacticalGear_GizmoActiveButtonTooltip".Translate(
                "MEXY_TacticalGear_GizmoActiveSlot".Translate(slotIndex + 1),
                module.EditorLabel,
                charges,
                module.maxCharges,
                gear.FormatModuleReloadCost(module)
            )
        );

        Event e = Event.current;
        if (e.type == EventType.MouseUp && rect.Contains(e.mousePosition))
        {
            if (e.button == 0 && canUse)
            {
                gear.StartActiveModuleTargeting(module);
                e.Use();
            }
            else if (e.button == 1 && canReload)
            {
                gear?.StartManualReloadScan(module);
                e.Use();
            }
        }
    }

    private static void DrawEmptyCell(Rect rect, string title)
    {
        DrawCodexFrame(rect, ColorToolbarFill, ColorPanelBorder, ColorCornerTrim, 8f, 2f);
        Text.Anchor = TextAnchor.MiddleCenter;
        GUI.color = ColorHeaderSubtitle;
        Widgets.Label(rect, $"{title}: {"MEXY_TacticalGear_GizmoEmptySlot".Translate()}");
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.MiddleLeft;
    }

    private static bool DrawCodexButton(Rect rect, string label, bool selected, bool enabled)
    {
        DrawCodexFrame(
            rect,
            selected ? ColorSelectedFill : ColorToolbarFill,
            enabled && Mouse.IsOver(rect) ? ColorBorderHover : ColorPanelBorder,
            selected ? ColorHeaderAccent : ColorCornerTrim,
            8f,
            2f
        );
        Text.Anchor = TextAnchor.MiddleCenter;
        Text.Font = GameFont.Tiny;
        GUI.color = !enabled ? Color.gray : selected ? ColorHeaderAccent : Color.white;
        Widgets.Label(rect, label);
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.MiddleLeft;
        return enabled && Widgets.ButtonInvisible(rect);
    }

    private static void DrawProgressBar(Rect rect, float fill, string label, Texture2D fillTex)
    {
        CodexUIUtility.DrawFlatProgressBar(rect, fill, label, fillTex, EmptyBarTex);
    }

    private static Rect Cell(Rect panel, int col, int row) =>
        new(
            panel.x + CellGapX + col * (CellWidth + CellGapX),
            panel.y + CellGapY + row * (CellHeight + CellGapY),
            CellWidth,
            CellHeight
        );

    private static void DrawCodexFrame(Rect rect, Color fill, Color border, Color corner, float cornerLength, float cornerThickness)
    {
        CodexUIUtility.DrawCodexFrame(rect, fill, border, corner, cornerLength, cornerThickness);
    }

}

public class HediffCompProperties_TacticalMoodLock : HediffCompProperties
{
    public float moodLevel = 0.75f;

    public HediffCompProperties_TacticalMoodLock()
    {
        compClass = typeof(HediffComp_TacticalMoodLock);
    }
}

internal class HediffComp_TacticalMoodLock : HediffComp
{
    public HediffCompProperties_TacticalMoodLock Props => (HediffCompProperties_TacticalMoodLock)props;

    public override void CompPostTick(ref float severityAdjustment)
    {
        base.CompPostTick(ref severityAdjustment);
        Need_Mood mood = Pawn?.needs?.mood;
        if (mood != null)
        {
            mood.CurLevel = mood.MaxLevel * Mathf.Clamp01(Props.moodLevel);
        }
    }
}

public class HediffCompProperties_TacticalRemoveOnDamage : HediffCompProperties
{
    public HediffCompProperties_TacticalRemoveOnDamage()
    {
        compClass = typeof(HediffComp_TacticalRemoveOnDamage);
    }
}

internal class HediffComp_TacticalRemoveOnDamage : HediffComp
{
    public override void Notify_PawnPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
    {
        base.Notify_PawnPostApplyDamage(dinfo, totalDamageDealt);
        if (totalDamageDealt > 0f && parent != null && Pawn?.health?.hediffSet != null)
        {
            Pawn.health.RemoveHediff(parent);
        }
    }
}

public class TacticalDurationThing : ThingWithComps
{
    protected int ticksLeft = 15000;

    public void ResetDuration(int durationTicks)
    {
        ticksLeft = Mathf.Max(1, durationTicks);
    }

    protected override void Tick()
    {
        base.Tick();
        ticksLeft--;
        if (ticksLeft <= 0)
        {
            Destroy(DestroyMode.Vanish);
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref ticksLeft, "ticksLeft", 15000);
    }
}

public class TacticalDawnLight : TacticalDurationThing
{
    private static readonly string[] InvisibilityDefNames =
    {
        "PsychicInvisibility",
        "Invisibility"
    };

    protected override void Tick()
    {
        base.Tick();
        if (!Spawned || !this.IsHashIntervalTick(120))
        {
            return;
        }

        foreach (Thing thing in GenRadial.RadialDistinctThingsAround(Position, Map, 18f, useCenter: true))
        {
            if (thing is not Pawn pawn || pawn.Dead || !pawn.Spawned)
            {
                continue;
            }

            bool forcedVisible = false;
            for (int i = 0; i < InvisibilityDefNames.Length; i++)
            {
                HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(InvisibilityDefNames[i]);
                Hediff hediff = def == null ? null : pawn.health?.hediffSet?.GetFirstHediffOfDef(def);
                if (hediff != null)
                {
                    pawn.health.RemoveHediff(hediff);
                    forcedVisible = true;
                }
            }

            if (forcedVisible || pawn.IsPsychologicallyInvisible())
            {
                pawn.Notify_ForcedVisible();
            }
        }
    }
}

public class TacticalSkyfire : TacticalDurationThing
{
    protected override void Tick()
    {
        base.Tick();
        if (!Spawned || !this.IsHashIntervalTick(60))
        {
            return;
        }

        List<Thing> things = new(Position.GetThingList(Map));
        for (int i = 0; i < things.Count; i++)
        {
            Thing thing = things[i];
            if (thing is Corpse corpse && !corpse.Destroyed)
            {
                corpse.Destroy(DestroyMode.Vanish);
            }
            else if (thing is Pawn pawn && !pawn.Dead && !pawn.Destroyed)
            {
                pawn.TakeDamage(new DamageInfo(DamageDefOf.Burn, 6f, 0f, -1f, this));
            }
        }
    }
}

public class JobDriver_TacticalGearHeal : JobDriver
{
    private const string HealingModuleId = "MEXY_TacticalModule_Healing";
    private Pawn TargetPawn => job.GetTarget(TargetIndex.A).Thing as Pawn;
    private int GearId => job.count;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        Pawn target = TargetPawn;
        return target == pawn || pawn.Reserve(target, job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => TargetPawn == null || TargetPawn.Dead || !TacticalGearUtility.TryFindGear(pawn, GearId, out ITacticalGear gear) || gear is not Comp_TacticalGearApparel comp || comp.GetActiveModuleCharges(HealingModuleId) <= 0);

        if (TargetPawn != pawn)
        {
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        }

        job.SetTarget(TargetIndex.B, pawn);
        Toil wait = Toils_General.Wait(job.maxNumMeleeAttacks > 0 ? job.maxNumMeleeAttacks : 120);
        wait.handlingFacing = true;
        wait.initAction = delegate
        {
            TacticalModuleDef module = DefDatabase<TacticalModuleDef>.GetNamedSilentFail(HealingModuleId);
            if (module != null && TargetPawn != null)
            {
                IntVec3 lockedTargetCell = TargetPawn.Position;
                job.SetTarget(TargetIndex.C, lockedTargetCell);
                TacticalActiveWarmupThing.Spawn(module, pawn, GearId, lockedTargetCell, default, hasSecondTarget: false, TargetPawn, visualOnly: true);
            }
        };
        wait.tickAction = delegate
        {
            if (TargetPawn != null)
            {
                if (TargetPawn.Position != job.GetTarget(TargetIndex.C).Cell)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }

                pawn.rotationTracker.FaceTarget(TargetPawn);
            }
        };
        wait.WithProgressBarToilDelay(TargetIndex.B);
        yield return wait;

        yield return Toils_General.Do(delegate
        {
            if (TargetPawn == null || TargetPawn.Dead || !TacticalGearUtility.TryFindGear(pawn, GearId, out ITacticalGear gear) || gear is not Comp_TacticalGearApparel comp)
            {
                return;
            }

            if (TargetPawn.Position != job.GetTarget(TargetIndex.C).Cell)
            {
                return;
            }

            if (comp.TryConsumeActiveModuleCharge(HealingModuleId))
            {
                TacticalGearActiveEffectUtility.GrantHealing(TargetPawn, 50f);
                TacticalGearActiveEffectUtility.SpawnReleaseVisuals(DefDatabase<TacticalModuleDef>.GetNamedSilentFail(HealingModuleId), pawn.Map, TargetPawn.Position);
                SoundDefOf.Psycast_Skip_Entry.PlayOneShot(new TargetInfo(TargetPawn.Position, pawn.Map));
                FleckMaker.Static(TargetPawn.Position, pawn.Map, FleckDefOf.PsycastSkipFlashEntry);
            }
        });
    }
}

public class JobDriver_ReloadTacticalGear : JobDriver
{
    private int GearId => job.maxNumMeleeAttacks;
    private Comp_TacticalGearApparel GearComp
    {
        get
        {
            Comp_TacticalGearApparel direct = (job.GetTarget(TargetIndex.C).Thing as ThingWithComps)?.GetComp<Comp_TacticalGearApparel>();
            if (direct != null)
            {
                return direct;
            }

            return TacticalGearUtility.TryFindGear(pawn, GearId, out ITacticalGear gear) ? gear as Comp_TacticalGearApparel : null;
        }
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        pawn.ReserveAsManyAsPossible(job.GetTargetQueue(TargetIndex.B), job);
        return true;
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        AddFinishAction(delegate(JobCondition condition)
        {
            GearComp?.ClearPendingReload();
        });

        this.FailOnIncapable(PawnCapacityDefOf.Manipulation);
        this.FailOn(() => pawn.Drafted || pawn.Downed);
        this.FailOn(() => GearComp == null || GearComp.OwnerPawn != pawn || !GearComp.HasPendingReload());

        Toil getNextIngredient = Toils_General.Label();
        Toil doneCollecting = Toils_General.Label();
        yield return getNextIngredient;
        yield return Toils_Jump.JumpIf(doneCollecting, () => job.GetTargetQueue(TargetIndex.B).NullOrEmpty());
        yield return Toils_JobTransforms.ExtractNextTargetFromQueue(TargetIndex.B);

        yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.ClosestTouch)
            .FailOnDespawnedNullOrForbidden(TargetIndex.B)
            .FailOnSomeonePhysicallyInteracting(TargetIndex.B);
        yield return Toils_Haul.TakeToInventory(TargetIndex.B, () => job.count)
            .FailOnDestroyedNullOrForbidden(TargetIndex.B);
        Toil verifyPickup = ToilMaker.MakeToil("VerifyTacticalReloadPickup");
        verifyPickup.initAction = delegate
        {
            Thing target = job.GetTarget(TargetIndex.B).Thing;
            if (target?.def != null && pawn.inventory?.innerContainer?.TotalStackCountOfDef(target.def) <= 0)
            {
                EndJobWith(JobCondition.Incompletable);
            }
        };
        verifyPickup.defaultCompleteMode = ToilCompleteMode.Instant;
        yield return verifyPickup;
        yield return Toils_Jump.JumpIf(getNextIngredient, () => !job.GetTargetQueue(TargetIndex.B).NullOrEmpty());
        yield return doneCollecting;

        Toil load = Toils_General.Wait(Comp_TacticalGearApparel.ReloadWorkTicks);
        load.FailOn(() => GearComp == null || GearComp.OwnerPawn != pawn || !GearComp.HasPendingReload());
        load.WithProgressBarToilDelay(TargetIndex.A);
        yield return load;

        yield return Toils_General.Do(delegate
        {
            Comp_TacticalGearApparel comp = GearComp;
            if (comp == null)
            {
                Messages.Message("MEXY_TacticalGear_ReloadFailed".Translate(), pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }

            if (comp.OwnerPawn != pawn)
            {
                Messages.Message("MEXY_TacticalGear_ReloadFailed".Translate(), pawn, MessageTypeDefOf.RejectInput, false);
                comp.ClearPendingReload();
                return;
            }

            if (!comp.TryFinishPendingReload(pawn))
            {
                Messages.Message("MEXY_TacticalGear_ReloadFailed".Translate(), pawn, MessageTypeDefOf.RejectInput, false);
                comp.ClearPendingReload();
            }
        });
    }
}

public class JobDriver_EditTacticalGear : JobDriver
{
    private Building Station => job.GetTarget(TargetIndex.A).Thing as Building;
    private int GearId => job.count;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.GetTarget(TargetIndex.A), job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => Station == null);
        this.FailOn(() => !TacticalGearUtility.TryFindGear(pawn, GearId, out _));

        yield return Toils_Goto.GotoCell(TargetIndex.B, PathEndMode.OnCell);

        Toil openEditor = ToilMaker.MakeToil("OpenTacticalGearEditor");
        openEditor.initAction = delegate
        {
            if (!TacticalGearUtility.TryFindGear(pawn, GearId, out ITacticalGear gear))
            {
                Messages.Message("MEXY_TacticalGear_GearUnavailable".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }

            Find.WindowStack.Add(new Dialog_DroneBehaviorEditor(pawn, gear, Station));
        };
        openEditor.defaultCompleteMode = ToilCompleteMode.Instant;
        yield return openEditor;
    }
}
