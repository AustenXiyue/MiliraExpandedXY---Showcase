using System;
using System.Collections.Generic;
using MiliraExpandedXY;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using MiliraExpandedXY.Drone.Decision.Xml;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Drone.Carrier;

public interface IDroneCarrier
{
    DroneCarrierState State { get; }
    string Label { get; }
    Pawn OwnerPawn { get; }
}

public sealed class DroneCarrierState : IExposable
{
    private const int MaxGeneratedCarrierId = 1000000000;

    public int capacity = 6;
    public float currentEnergy = 100f;
    public float maxEnergy = 100f;
    public List<ThingDef> allowedDroneDefs = new();
    public List<DroneCarrierDroneEntry> drones = new();
    public bool ownerWasDrafted;
    public bool allowAutoFuelRefill;

    private int carrierId;

    public int CarrierId
    {
        get
        {
            EnsureCarrierId();
            return carrierId;
        }
    }

    public string UniqueId => $"MEXY_DroneCarrier_{CarrierId}";

    public void RegenerateCarrierId()
    {
        carrierId = Rand.RangeInclusive(1, MaxGeneratedCarrierId);
    }

    public void SetCarrierId(int id)
    {
        carrierId = Mathf.Max(1, id);
    }

    public void ExposeData()
    {
        Scribe_Values.Look(ref carrierId, "carrierId", 0);
        Scribe_Values.Look(ref capacity, "capacity", 6);
        Scribe_Values.Look(ref currentEnergy, "currentEnergy", 100f);
        Scribe_Values.Look(ref maxEnergy, "maxEnergy", 100f);
        Scribe_Collections.Look(ref allowedDroneDefs, "allowedDroneDefs", LookMode.Def);
        Scribe_Collections.Look(ref drones, "drones", LookMode.Deep);
        Scribe_Values.Look(ref ownerWasDrafted, "ownerWasDrafted", false);
        Scribe_Values.Look(ref allowAutoFuelRefill, "allowAutoFuelRefill", false);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            allowedDroneDefs ??= new List<ThingDef>();
            drones ??= new List<DroneCarrierDroneEntry>();
            capacity = Mathf.Max(0, capacity);
            maxEnergy = Mathf.Max(0f, maxEnergy);
            currentEnergy = Mathf.Min(currentEnergy, maxEnergy);
            EnsureCarrierId();
        }
    }

    public void ApplyProps(int propsCapacity, float propsMaxEnergy, List<ThingDef> propsAllowedDroneDefs, bool refillEnergy = false)
    {
        capacity = Mathf.Max(0, propsCapacity);
        maxEnergy = Mathf.Max(0f, propsMaxEnergy);
        currentEnergy = refillEnergy ? maxEnergy : Mathf.Min(currentEnergy, maxEnergy);
        allowedDroneDefs = propsAllowedDroneDefs == null
            ? new List<ThingDef>()
            : new List<ThingDef>(propsAllowedDroneDefs);
    }

    private void EnsureCarrierId()
    {
        if (carrierId == 0)
        {
            carrierId = Rand.RangeInclusive(1, MaxGeneratedCarrierId);
        }
    }
}

public sealed class DroneCarrierDroneEntry : IExposable
{
    public ThingDef droneDef;
    public int droneThingId;
    public ThingWithComps spawnedDroneThing;
    public Comp_DemoDroneRuntime spawnedRuntime;
    public List<string> installedExecuteModuleIds = new();
    public List<ExecuteModuleConfig> installedExecuteModuleConfigs = new();
    public List<DecisionUnitConfig> decisionUnitConfigs = new();
    public int nextDecisionUnitOrdinal;
    public bool autoReleaseOnDrafted = true;
    public bool draftedAutoReturnEnabled = true;
    public int draftedIdleAutoReturnDelaySeconds = Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds;
    public bool undraftedAutoReturnEnabled;
    public int undraftedIdleAutoReturnDelaySeconds = Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds;
    public List<string> autoTargetDisabledModuleIds = new();

    public DroneCarrierDroneEntry()
    {
    }

    public DroneCarrierDroneEntry(ThingDef droneDef, int droneThingId, DroneEditorConfigSnapshot snapshot)
    {
        this.droneDef = droneDef;
        this.droneThingId = droneThingId;
        CopyFromSnapshot(snapshot);
    }

    public void ExposeData()
    {
        Scribe_Defs.Look(ref droneDef, "droneDef");
        Scribe_Values.Look(ref droneThingId, "droneThingId", 0);
        Scribe_Collections.Look(ref installedExecuteModuleIds, "installedExecuteModuleIds", LookMode.Value);
        Scribe_Collections.Look(ref installedExecuteModuleConfigs, "installedExecuteModuleConfigs", LookMode.Deep);
        Scribe_Collections.Look(ref decisionUnitConfigs, "decisionUnitConfigs", LookMode.Deep);
        Scribe_Values.Look(ref nextDecisionUnitOrdinal, "nextDecisionUnitOrdinal", 0);
        Scribe_Values.Look(ref autoReleaseOnDrafted, "autoReleaseOnDrafted", true);
        Scribe_Values.Look(ref draftedAutoReturnEnabled, "draftedAutoReturnEnabled", true);
        Scribe_Values.Look(ref draftedIdleAutoReturnDelaySeconds, "draftedIdleAutoReturnDelaySeconds", Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds);
        Scribe_Values.Look(ref undraftedAutoReturnEnabled, "undraftedAutoReturnEnabled", false);
        Scribe_Values.Look(ref undraftedIdleAutoReturnDelaySeconds, "undraftedIdleAutoReturnDelaySeconds", Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds);
        Scribe_Collections.Look(ref autoTargetDisabledModuleIds, "autoTargetDisabledModuleIds", LookMode.Value);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            installedExecuteModuleIds ??= new List<string>();
            installedExecuteModuleConfigs ??= new List<ExecuteModuleConfig>();
            decisionUnitConfigs ??= new List<DecisionUnitConfig>();
            autoTargetDisabledModuleIds ??= new List<string>();
            draftedIdleAutoReturnDelaySeconds = Mathf.Max(1, draftedIdleAutoReturnDelaySeconds);
            undraftedIdleAutoReturnDelaySeconds = Mathf.Max(1, undraftedIdleAutoReturnDelaySeconds);
            spawnedDroneThing = null;
            spawnedRuntime = null;
        }
    }

    public DroneEditorConfigSnapshot ToSnapshot() =>
        new(
            installedExecuteModuleIds,
            installedExecuteModuleConfigs,
            decisionUnitConfigs,
            nextDecisionUnitOrdinal,
            autoReleaseOnDrafted,
            draftedAutoReturnEnabled,
            draftedIdleAutoReturnDelaySeconds,
            undraftedAutoReturnEnabled,
            undraftedIdleAutoReturnDelaySeconds,
            autoTargetDisabledModuleIds
        );

    public void CopyFromSnapshot(DroneEditorConfigSnapshot snapshot)
    {
        DroneEditorConfigSnapshot cloned = snapshot?.Clone();
        installedExecuteModuleIds = cloned?.InstalledExecuteModuleIds ?? new List<string>();
        installedExecuteModuleConfigs = cloned?.InstalledExecuteModuleConfigs ?? new List<ExecuteModuleConfig>();
        decisionUnitConfigs = cloned?.DecisionUnitConfigs ?? new List<DecisionUnitConfig>();
        nextDecisionUnitOrdinal = cloned?.NextDecisionUnitOrdinal ?? 0;
        autoReleaseOnDrafted = cloned?.AutoReleaseOnDrafted ?? true;
        draftedAutoReturnEnabled = cloned?.DraftedAutoReturnEnabled ?? true;
        draftedIdleAutoReturnDelaySeconds = Mathf.Max(
            1,
            cloned?.DraftedIdleAutoReturnDelaySeconds ?? Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds
        );
        undraftedAutoReturnEnabled = cloned?.UndraftedAutoReturnEnabled ?? false;
        undraftedIdleAutoReturnDelaySeconds = Mathf.Max(
            1,
            cloned?.UndraftedIdleAutoReturnDelaySeconds ?? Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds
        );
        autoTargetDisabledModuleIds = cloned?.AutoTargetDisabledModuleIds == null
            ? new List<string>()
            : new List<string>(cloned.AutoTargetDisabledModuleIds);
    }

    public bool IsModuleAutoTargetEnabled(string executeModuleId)
    {
        if (string.IsNullOrWhiteSpace(executeModuleId))
        {
            return true;
        }

        autoTargetDisabledModuleIds ??= new List<string>();
        for (int i = 0; i < autoTargetDisabledModuleIds.Count; i++)
        {
            if (string.Equals(autoTargetDisabledModuleIds[i]?.Trim(), executeModuleId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    public void SetModuleAutoTargetEnabled(string executeModuleId, bool enabled)
    {
        if (string.IsNullOrWhiteSpace(executeModuleId))
        {
            return;
        }

        string key = executeModuleId.Trim();
        autoTargetDisabledModuleIds ??= new List<string>();
        bool currentlyEnabled = IsModuleAutoTargetEnabled(key);
        if (currentlyEnabled == enabled)
        {
            return;
        }

        if (enabled)
        {
            for (int i = autoTargetDisabledModuleIds.Count - 1; i >= 0; i--)
            {
                if (string.Equals(autoTargetDisabledModuleIds[i]?.Trim(), key, StringComparison.OrdinalIgnoreCase))
                {
                    autoTargetDisabledModuleIds.RemoveAt(i);
                }
            }
        }
        else
        {
            autoTargetDisabledModuleIds.Add(key);
        }
    }
}

public class CompProperties_DroneCarrierApparel : CompProperties
{
    public int capacity = 6;
    public float maxEnergy = 100f;
    public List<ThingDef> allowedDroneDefs;

    public CompProperties_DroneCarrierApparel()
    {
        compClass = typeof(Comp_DroneCarrierApparel);
    }
}

internal class Comp_DroneCarrierApparel : ThingComp, IDroneCarrier
{
    private DroneCarrierState state = new();

    public CompProperties_DroneCarrierApparel Props => (CompProperties_DroneCarrierApparel)props;
    public DroneCarrierState State => state;
    public Pawn OwnerPawn => (parent as Apparel)?.Wearer;
    public string Label => parent?.LabelCap.ToString() ?? "MEXY_DroneCarrier_DefaultLabel".Translate().ToString();

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Deep.Look(ref state, "droneCarrierState");
        state ??= new DroneCarrierState();
        state.ApplyProps(Props.capacity, Props.maxEnergy, Props.allowedDroneDefs);
    }

    public override void PostPostMake()
    {
        base.PostPostMake();
        state.ApplyProps(Props.capacity, Props.maxEnergy, Props.allowedDroneDefs, refillEnergy: true);
    }

    public override void CompTick()
    {
        base.CompTick();
        DroneCarrierUtility.TickAutoReleaseOnDrafted(this);
        Pawn wearer = OwnerPawn;
        if (wearer != null && parent.IsHashIntervalTick(WearableEnergyRefillUtility.EnergyUpdateIntervalTicks))
        {
            WearableEnergyRefillUtility.RecoverEnergy(
                ref state.currentEnergy,
                state.maxEnergy,
                WearableEnergyRefillUtility.DroneCarrierDailyEnergyRecoveryFraction
            );
            if (state.allowAutoFuelRefill)
            {
                WearableEnergyRefillUtility.TryAutoStartFuelRefill(
                    wearer,
                    Defof_MEXY.MEXY_DroneCarrier_RefillEnergy,
                    state.CarrierId,
                    state.currentEnergy,
                    state.maxEnergy,
                    WearableEnergyRefillUtility.DroneCarrierFuelEnergy
                );
            }
        }
    }

    public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
    {
        foreach (Gizmo gizmo in base.CompGetWornGizmosExtra())
        {
            yield return gizmo;
        }

        if (DroneCarrierUtility.ShouldShowCarrierPanel(this))
        {
            yield return new Gizmo_DroneCarrierPanel(this);
        }
    }
}

public class HediffCompProperties_DroneCarrier : HediffCompProperties
{
    public int capacity = 6;
    public float maxEnergy = 100f;
    public List<ThingDef> allowedDroneDefs;

    public HediffCompProperties_DroneCarrier()
    {
        compClass = typeof(HediffComp_DroneCarrier);
    }
}

internal class HediffComp_DroneCarrier : HediffComp, IDroneCarrier
{
    private DroneCarrierState state = new();

    public HediffCompProperties_DroneCarrier Props => (HediffCompProperties_DroneCarrier)props;
    public DroneCarrierState State => state;
    public Pawn OwnerPawn => Pawn;
    public string Label => parent?.LabelCap ?? "MEXY_DroneCarrier_DefaultLabel".Translate().ToString();
    public bool UsesPsyfocusEnergy => parent?.def == Defof_MEXY.MEXY_DroneCarrierHediff;

    public override void CompExposeData()
    {
        base.CompExposeData();
        Scribe_Deep.Look(ref state, "droneCarrierState");
        state ??= new DroneCarrierState();
        state.ApplyProps(Props.capacity, Props.maxEnergy, Props.allowedDroneDefs);
        RefreshPsylinkCapacity();
    }

    public override void CompPostMake()
    {
        base.CompPostMake();
        state.ApplyProps(Props.capacity, Props.maxEnergy, Props.allowedDroneDefs, refillEnergy: true);
        RefreshPsylinkCapacity();
    }

    public override void CompPostTick(ref float severityAdjustment)
    {
        base.CompPostTick(ref severityAdjustment);
        DroneCarrierUtility.TickAutoReleaseOnDrafted(this);
        Pawn pawn = OwnerPawn;
        if (UsesPsyfocusEnergy)
        {
            if (pawn?.IsHashIntervalTick(DroneCarrierUtility.PsylinkCapacityRefreshIntervalTicks) == true)
            {
                RefreshPsylinkCapacity();
            }

            return;
        }

        if (pawn?.IsHashIntervalTick(WearableEnergyRefillUtility.EnergyUpdateIntervalTicks) == true)
        {
            WearableEnergyRefillUtility.RecoverEnergy(
                ref state.currentEnergy,
                state.maxEnergy,
                WearableEnergyRefillUtility.DroneCarrierDailyEnergyRecoveryFraction
            );
            if (state.allowAutoFuelRefill)
            {
                WearableEnergyRefillUtility.TryAutoStartFuelRefill(
                    pawn,
                    Defof_MEXY.MEXY_DroneCarrier_RefillEnergy,
                    state.CarrierId,
                    state.currentEnergy,
                    state.maxEnergy,
                    WearableEnergyRefillUtility.DroneCarrierFuelEnergy
                );
            }
        }
    }

    public override IEnumerable<Gizmo> CompGetGizmos()
    {
        IEnumerable<Gizmo> baseGizmos = base.CompGetGizmos();
        if (baseGizmos != null)
        {
            foreach (Gizmo gizmo in baseGizmos)
            {
                yield return gizmo;
            }
        }

        if (DroneCarrierUtility.ShouldShowCarrierPanel(this))
        {
            yield return new Gizmo_DroneCarrierPanel(this);
        }
    }

    public void RefreshPsylinkCapacity()
    {
        if (!UsesPsyfocusEnergy)
        {
            return;
        }

        state ??= new DroneCarrierState();
        state.capacity = Mathf.Max(1, OwnerPawn?.GetPsylinkLevel() ?? 0);
        state.maxEnergy = DroneCarrierUtility.PsyfocusEnergyPerFullFocus;
        state.currentEnergy = Mathf.Min(state.currentEnergy, state.maxEnergy);
    }
}

public static class DroneCarrierUtility
{
    public const float PsyfocusEnergyPerFullFocus = 5000f;
    public const int PsylinkCapacityRefreshIntervalTicks = 240;
    internal static readonly string[] SupportModuleIds =
    {
        "MedicalBandageSingle",
        "MedicalTend",
        "ConstructionBeam",
        "CraftingBeam"
    };
    private static List<string> autoSeekAttackModuleIds;

    public static bool TryFindCarrierStateForDrone(Pawn pawn, int droneThingId, out DroneCarrierState state)
    {
        state = null;
        if (!TryFindCarrierEntryForDrone(pawn, droneThingId, out IDroneCarrier carrier, out _)
            || carrier?.State == null)
        {
            return false;
        }

        state = carrier.State;
        return true;
    }

    public static bool HasPositiveCarrierEnergyForDrone(Pawn pawn, int droneThingId)
    {
        if (!TryFindCarrierEntryForDrone(pawn, droneThingId, out IDroneCarrier carrier, out DroneCarrierDroneEntry entry)
            || carrier?.State == null
            || IsGravityDroneDef(entry?.droneDef) && !IsPsyfocusPoweredCarrier(carrier))
        {
            return false;
        }

        if (IsPsyfocusPoweredCarrier(carrier) && IsGravityDroneDef(entry?.droneDef))
        {
            return ResolvePsyfocusEnergy(pawn) > 0f;
        }

        return carrier.State.currentEnergy > 0f;
    }

    public static bool TryConsumeCarrierEnergyForDrone(
        Pawn pawn,
        int droneThingId,
        float cost,
        bool requireFullCost = true
    )
    {
        if (float.IsNaN(cost) || float.IsInfinity(cost) || cost <= 0f)
        {
            return true;
        }

        if (!TryFindCarrierEntryForDrone(pawn, droneThingId, out IDroneCarrier carrier, out DroneCarrierDroneEntry entry)
            || carrier?.State == null
            || IsGravityDroneDef(entry?.droneDef) && !IsPsyfocusPoweredCarrier(carrier))
        {
            return false;
        }

        if (IsPsyfocusPoweredCarrier(carrier) && IsGravityDroneDef(entry?.droneDef))
        {
            return TryConsumePsyfocusEnergy(pawn, cost, requireFullCost);
        }

        if (requireFullCost && carrier.State.currentEnergy < cost)
        {
            return false;
        }

        carrier.State.currentEnergy = Mathf.Max(0f, carrier.State.currentEnergy - cost);
        return true;
    }

    public static void ConsumeExecuteModuleEnergy(
        DroneRuntimeContext context,
        ThingWithComps drone,
        ExecuteModuleConfig config,
        DecisionUnitSpec spec
    )
    {
        float baseCost = config?.energyCost ?? 0f;
        if (float.IsNaN(baseCost) || float.IsInfinity(baseCost) || baseCost < 0f)
        {
            baseCost = 0f;
        }

        float multiplier = spec?.ExecutePowerCostMultiplier ?? 1f;
        if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier < 0f)
        {
            multiplier = 0f;
        }

        float droneMultiplier = drone?.TryGetComp<Comp_DemoDroneRuntime>()?.EnergyConsumptionMultiplier ?? 1f;
        if (float.IsNaN(droneMultiplier) || float.IsInfinity(droneMultiplier) || droneMultiplier < 0f)
        {
            droneMultiplier = 0f;
        }

        float cost = baseCost * multiplier * droneMultiplier;
        if (cost <= 0f
            || context?.OwnerPawn == null
            || drone == null
            || !TryFindCarrierEntryForDrone(context.OwnerPawn, drone.thingIDNumber, out IDroneCarrier carrier, out DroneCarrierDroneEntry entry)
            || carrier?.State == null)
        {
            return;
        }

        if (IsGravityDroneDef(entry?.droneDef))
        {
            if (IsPsyfocusPoweredCarrier(carrier))
            {
                TryConsumePsyfocusEnergy(context.OwnerPawn, cost, requireFullCost: false);
            }

            return;
        }

        carrier.State.currentEnergy -= cost;
    }

    public static bool IsGravityDroneDef(ThingDef droneDef) =>
        droneDef?.defName is "MEXY_DemoDrone_Platform_100_1_2_Def"
            or "MEXY_DemoDrone_Platform_150_2_3_Def"
            or "MEXY_DemoDrone_Platform_200_3_5_Def";

    public static bool IsPsyfocusPoweredCarrier(IDroneCarrier carrier) =>
        carrier is HediffComp_DroneCarrier hediffCarrier && hediffCarrier.UsesPsyfocusEnergy;

    public static bool CanCarrierAcceptDrone(IDroneCarrier carrier, ThingDef droneDef)
    {
        if (carrier?.State == null || droneDef == null)
        {
            return false;
        }

        if (IsGravityDroneDef(droneDef))
        {
            return IsPsyfocusPoweredCarrier(carrier);
        }

        if (IsPsyfocusPoweredCarrier(carrier))
        {
            return false;
        }

        List<ThingDef> allowedDroneDefs = carrier.State.allowedDroneDefs;
        return allowedDroneDefs == null || allowedDroneDefs.Count == 0 || allowedDroneDefs.Contains(droneDef);
    }

    public static void RefreshPsylinkCarrierCapacityForPawn(Pawn pawn)
    {
        List<Hediff> hediffs = pawn?.health?.hediffSet?.hediffs;
        if (hediffs == null)
        {
            return;
        }

        for (int i = 0; i < hediffs.Count; i++)
        {
            hediffs[i]?.TryGetComp<HediffComp_DroneCarrier>()?.RefreshPsylinkCapacity();
        }
    }

    public static void ResolveDisplayEnergy(IDroneCarrier carrier, out float currentEnergy, out float maxEnergy)
    {
        if (IsPsyfocusPoweredCarrier(carrier))
        {
            maxEnergy = PsyfocusEnergyPerFullFocus;
            currentEnergy = ResolvePsyfocusEnergy(carrier.OwnerPawn);
            return;
        }

        currentEnergy = Mathf.Max(0f, carrier?.State?.currentEnergy ?? 0f);
        maxEnergy = Mathf.Max(0f, carrier?.State?.maxEnergy ?? 0f);
    }

    public static bool ShouldShowCarrierPanel(IDroneCarrier carrier)
    {
        Pawn pawn = carrier?.OwnerPawn;
        if (pawn == null)
        {
            return false;
        }

        List<IDroneCarrier> carriers = FindCarriers(pawn);
        return carriers.Count > 0 && ReferenceEquals(carriers[0], carrier);
    }

    private static float ResolvePsyfocusEnergy(Pawn pawn) =>
        Mathf.Clamp01(pawn?.psychicEntropy?.CurrentPsyfocus ?? 0f) * PsyfocusEnergyPerFullFocus;

    private static bool TryConsumePsyfocusEnergy(Pawn pawn, float cost, bool requireFullCost)
    {
        if (pawn?.psychicEntropy == null)
        {
            return false;
        }

        float currentEnergy = ResolvePsyfocusEnergy(pawn);
        if (requireFullCost && currentEnergy < cost)
        {
            return false;
        }

        pawn.psychicEntropy.OffsetPsyfocusDirectly(-cost / PsyfocusEnergyPerFullFocus);
        return true;
    }

    public static List<IDroneCarrier> FindCarriers(Pawn pawn)
    {
        List<IDroneCarrier> carriers = new();
        if (pawn == null)
        {
            return carriers;
        }

        List<Apparel> wornApparel = pawn.apparel?.WornApparel;
        if (wornApparel != null)
        {
            for (int i = 0; i < wornApparel.Count; i++)
            {
                Comp_DroneCarrierApparel comp = wornApparel[i]?.TryGetComp<Comp_DroneCarrierApparel>();
                if (comp != null)
                {
                    carriers.Add(comp);
                }
            }
        }

        List<Hediff> hediffs = pawn.health?.hediffSet?.hediffs;
        if (hediffs != null)
        {
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_DroneCarrier comp = hediffs[i]?.TryGetComp<HediffComp_DroneCarrier>();
                if (comp != null)
                {
                    carriers.Add(comp);
                }
            }
        }

        EnsureUniqueCarrierIds(carriers);
        return carriers;
    }

    public static bool TryFindCarrier(Pawn pawn, int carrierId, out IDroneCarrier carrier)
    {
        carrier = null;
        List<IDroneCarrier> carriers = FindCarriers(pawn);
        for (int i = 0; i < carriers.Count; i++)
        {
            if (carriers[i]?.State?.CarrierId == carrierId)
            {
                carrier = carriers[i];
                return true;
            }
        }

        return false;
    }

    public static bool TryFindCarrierEntryForDrone(
        Pawn pawn,
        int droneThingId,
        out IDroneCarrier carrier,
        out DroneCarrierDroneEntry entry
    )
    {
        carrier = null;
        entry = null;
        if (droneThingId <= 0)
        {
            return false;
        }

        List<IDroneCarrier> carriers = FindCarriers(pawn);
        for (int i = 0; i < carriers.Count; i++)
        {
            IDroneCarrier c = carriers[i];
            List<DroneCarrierDroneEntry> entries = c?.State?.drones;
            if (entries == null)
            {
                continue;
            }

            for (int j = 0; j < entries.Count; j++)
            {
                DroneCarrierDroneEntry candidate = entries[j];
                if (candidate?.droneThingId != droneThingId)
                {
                    continue;
                }

                carrier = c;
                entry = candidate;
                return true;
            }
        }

        return false;
    }

    public static bool TryResolveSpawnedDroneRuntime(
        Pawn pawn,
        DroneCarrierDroneEntry entry,
        out Comp_DemoDroneRuntime runtime
    )
    {
        runtime = null;
        if (pawn?.Map == null || entry == null || entry.droneThingId <= 0)
        {
            ClearSpawnedDroneRuntimeCache(entry);
            return false;
        }

        if (IsSpawnedDroneRuntimeUsable(pawn, entry.spawnedRuntime, entry.droneThingId))
        {
            runtime = entry.spawnedRuntime;
            entry.spawnedDroneThing = runtime.parent as ThingWithComps;
            return true;
        }

        if (entry.spawnedDroneThing != null
            && entry.spawnedDroneThing.thingIDNumber == entry.droneThingId
            && !entry.spawnedDroneThing.Destroyed
            && entry.spawnedDroneThing.Spawned
            && entry.spawnedDroneThing.Map == pawn.Map)
        {
            runtime = entry.spawnedDroneThing.TryGetComp<Comp_DemoDroneRuntime>();
            if (IsSpawnedDroneRuntimeUsable(pawn, runtime, entry.droneThingId))
            {
                entry.spawnedRuntime = runtime;
                return true;
            }
        }

        Thing spawned = FindSpawnedDroneById(pawn, entry.droneThingId);
        runtime = (spawned as ThingWithComps)?.TryGetComp<Comp_DemoDroneRuntime>();
        if (IsSpawnedDroneRuntimeUsable(pawn, runtime, entry.droneThingId))
        {
            entry.spawnedDroneThing = runtime.parent as ThingWithComps;
            entry.spawnedRuntime = runtime;
            return true;
        }

        ClearSpawnedDroneRuntimeCache(entry);
        return false;
    }

    public static void ClearSpawnedDroneRuntimeCache(DroneCarrierDroneEntry entry)
    {
        if (entry == null)
        {
            return;
        }

        entry.spawnedDroneThing = null;
        entry.spawnedRuntime = null;
    }

    private static bool IsSpawnedDroneRuntimeUsable(Pawn pawn, Comp_DemoDroneRuntime runtime, int droneThingId) =>
        pawn?.Map != null
        && runtime?.parent is ThingWithComps thing
        && thing.thingIDNumber == droneThingId
        && !thing.Destroyed
        && thing.Spawned
        && thing.Map == pawn.Map
        && runtime.OwnerThing == pawn;

    public static bool TryFindCarrierEntryForDrone(
        Pawn pawn,
        int carrierId,
        int droneThingId,
        out IDroneCarrier carrier,
        out DroneCarrierDroneEntry entry
    )
    {
        carrier = null;
        entry = null;
        if (carrierId <= 0 || droneThingId <= 0 || !TryFindCarrier(pawn, carrierId, out IDroneCarrier c))
        {
            return false;
        }

        List<DroneCarrierDroneEntry> entries = c?.State?.drones;
        if (entries == null)
        {
            return false;
        }

        for (int i = 0; i < entries.Count; i++)
        {
            DroneCarrierDroneEntry candidate = entries[i];
            if (candidate?.droneThingId != droneThingId)
            {
                continue;
            }

            carrier = c;
            entry = candidate;
            return true;
        }

        return false;
    }

    public static bool TryStoreReturnedDrone(Pawn pawn, int carrierId, ThingWithComps droneThing)
    {
        if (droneThing == null
            || droneThing.Destroyed
            || !TryFindCarrierEntryForDrone(pawn, carrierId, droneThing.thingIDNumber, out _, out DroneCarrierDroneEntry entry))
        {
            return false;
        }

        Comp_DemoDroneRuntime comp = droneThing.TryGetComp<Comp_DemoDroneRuntime>();
        if (comp != null)
        {
            entry.droneDef = comp.parent.def;
            entry.CopyFromSnapshot(comp.CreateEditorConfigSnapshot());
        }
        else
        {
            entry.droneDef = droneThing.def;
        }

        entry.droneThingId = 0;
        ClearSpawnedDroneRuntimeCache(entry);
        OwnerFormationUtility.NotifyMembershipChanged(pawn);
        if (!droneThing.Destroyed)
        {
            droneThing.Destroy(DestroyMode.Vanish);
        }

        return true;
    }

    public static Thing FindSpawnedDroneById(Pawn pawn, int droneThingId)
    {
        if (pawn?.Map == null || droneThingId <= 0)
        {
            return null;
        }

        return pawn.Map.GetComponent<MapComponent_DemoDroneRuntimeCache>()?.TryGetRuntime(
            droneThingId,
            out Comp_DemoDroneRuntime runtime
        ) == true
            ? runtime.parent
            : null;
    }

    public static Thing SpawnDroneForCarrier(Pawn pawn, ThingDef droneDef)
    {
        Thing spawned = DemoDronePawnCommandUtility.SpawnDemoDroneNear(pawn, droneDef);
        spawned?.TryGetComp<Comp_DemoDroneRuntime>()?.BindOwner(pawn);
        return spawned;
    }

    public static void TickAutoReleaseOnDrafted(IDroneCarrier carrier)
    {
        Pawn pawn = carrier?.OwnerPawn;
        DroneCarrierState state = carrier?.State;
        if (pawn == null || state == null)
        {
            return;
        }

        bool drafted = pawn.Drafted;
        if (drafted && !state.ownerWasDrafted)
        {
            ReleaseStoredDrones(pawn, carrier, null, autoReleaseOnly: true, showMessage: false);
        }

        state.ownerWasDrafted = drafted;
    }

    public static bool HasAnyCarrier(Pawn pawn) =>
        pawn?.Map != null && pawn.Spawned && FindCarriers(pawn).Count > 0;

    public static void OpenReleaseDroneMenu(Pawn pawn)
    {
        List<IDroneCarrier> carriers = FindCarriers(pawn);
        List<FloatMenuOption> options = new();
        List<FloatMenuOption> droneOptions = new();
        int releasableCount = 0;

        for (int i = 0; i < carriers.Count; i++)
        {
            IDroneCarrier carrier = carriers[i];
            List<DroneCarrierDroneEntry> entries = carrier?.State?.drones;
            if (entries == null)
            {
                continue;
            }

            for (int j = 0; j < entries.Count; j++)
            {
                DroneCarrierDroneEntry entry = entries[j];
                if (entry?.droneDef == null)
                {
                    continue;
                }

                if (!CanCarrierAcceptDrone(carrier, entry.droneDef))
                {
                    continue;
                }

                Thing spawned = FindSpawnedDroneById(pawn, entry.droneThingId);
                if (spawned != null)
                {
                    continue;
                }

                if (entry.droneThingId > 0)
                {
                    entry.droneThingId = 0;
                }

                releasableCount++;
                IDroneCarrier capturedCarrier = carrier;
                DroneCarrierDroneEntry capturedEntry = entry;
                droneOptions.Add(
                    new FloatMenuOption(
                        CarrierDroneEntryLabel(capturedEntry, null),
                        () => ReleaseStoredDrones(pawn, capturedCarrier, capturedEntry)
                    )
                );
            }
        }

        if (releasableCount > 0)
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_MenuAllStored".Translate(releasableCount), () => ReleaseStoredDrones(pawn)));
            for (int i = 0; i < droneOptions.Count; i++)
            {
                options.Add(droneOptions[i]);
            }
        }
        else
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_NoStoredDrones".Translate(), null));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    public static void OpenRecallDroneMenu(Pawn pawn)
    {
        List<IDroneCarrier> carriers = FindCarriers(pawn);
        List<FloatMenuOption> options = new();
        List<FloatMenuOption> droneOptions = new();
        int recallableCount = 0;

        for (int i = 0; i < carriers.Count; i++)
        {
            IDroneCarrier carrier = carriers[i];
            List<DroneCarrierDroneEntry> entries = carrier?.State?.drones;
            if (entries == null)
            {
                continue;
            }

            for (int j = 0; j < entries.Count; j++)
            {
                DroneCarrierDroneEntry entry = entries[j];
                if (entry == null)
                {
                    continue;
                }

                Thing spawned = FindSpawnedDroneById(pawn, entry.droneThingId);
                if (spawned == null)
                {
                    if (entry.droneThingId > 0)
                    {
                        entry.droneThingId = 0;
                    }

                    continue;
                }

                recallableCount++;
                IDroneCarrier capturedCarrier = carrier;
                DroneCarrierDroneEntry capturedEntry = entry;
                Thing capturedSpawned = spawned;
                droneOptions.Add(
                    new FloatMenuOption(
                        CarrierDroneEntryLabel(capturedEntry, capturedSpawned),
                        () => RecallDeployedDrones(pawn, capturedCarrier, capturedEntry)
                    )
                );
            }
        }

        if (recallableCount > 0)
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_MenuAllDeployed".Translate(recallableCount), () => RecallDeployedDrones(pawn)));
            for (int i = 0; i < droneOptions.Count; i++)
            {
                options.Add(droneOptions[i]);
            }
        }
        else
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_NoDeployedDrones".Translate(), null));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    public static void OpenSupportModuleManualTargetDroneMenu(Pawn pawn, string moduleId)
    {
        List<FloatMenuOption> options = new();
        if (pawn?.Map == null || !pawn.Spawned || string.IsNullOrWhiteSpace(moduleId))
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_NoDeployedDrones".Translate(), null));
            Find.WindowStack.Add(new FloatMenu(options));
            return;
        }

        List<IDroneCarrier> carriers = FindCarriers(pawn);
        for (int i = 0; i < carriers.Count; i++)
        {
            IDroneCarrier carrier = carriers[i];
            List<DroneCarrierDroneEntry> entries = carrier?.State?.drones;
            if (entries == null)
            {
                continue;
            }

            for (int j = 0; j < entries.Count; j++)
            {
                DroneCarrierDroneEntry entry = entries[j];
                if (entry == null
                    || !TryResolveSpawnedDroneRuntime(pawn, entry, out Comp_DemoDroneRuntime runtime)
                    || !runtime.TryResolveDecisionUnitSpecForExecuteModule(moduleId, out _))
                {
                    continue;
                }

                Thing drone = runtime.parent;
                options.Add(new FloatMenuOption(
                    CarrierDroneEntryLabel(entry, drone),
                    () => BeginSupportModuleManualTargeting(pawn, runtime, moduleId)
                ));
            }
        }

        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_NoDeployedDrones".Translate(), null));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    public static void OpenSupportModuleAutoTargetMenu(Pawn pawn, string moduleId)
    {
        List<FloatMenuOption> options = new();
        List<Action<bool>> setAllActions = new();
        if (pawn == null || string.IsNullOrWhiteSpace(moduleId))
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_NoDrones".Translate(), null));
            Find.WindowStack.Add(new FloatMenu(options));
            return;
        }

        List<IDroneCarrier> carriers = FindCarriers(pawn);
        for (int i = 0; i < carriers.Count; i++)
        {
            IDroneCarrier carrier = carriers[i];
            List<DroneCarrierDroneEntry> entries = carrier?.State?.drones;
            if (entries == null)
            {
                continue;
            }

            for (int j = 0; j < entries.Count; j++)
            {
                DroneCarrierDroneEntry entry = entries[j];
                if (!EntrySupportsModule(pawn, entry, moduleId))
                {
                    continue;
                }

                TryResolveSpawnedDroneRuntime(pawn, entry, out Comp_DemoDroneRuntime runtime);
                bool enabled = runtime?.IsModuleAutoTargetEnabled(moduleId) ?? entry.IsModuleAutoTargetEnabled(moduleId);
                string modeLabel = enabled
                    ? "<color=#55FF55>" + "MEXY_DroneCarrier_AutoTargetModeAuto".Translate().ToString() + "</color>"
                    : "<color=#FF5555>" + "MEXY_DroneCarrier_AutoTargetModeManual".Translate().ToString() + "</color>";
                string label = "MEXY_DroneCarrier_AutoTargetMenuLabel".Translate(
                    ResolveDroneDisplayLabel(runtime?.parent?.def ?? entry.droneDef, entry.installedExecuteModuleIds),
                    modeLabel
                ).ToString();
                DroneCarrierDroneEntry capturedEntry = entry;
                Comp_DemoDroneRuntime capturedRuntime = runtime;
                setAllActions.Add(targetEnabled => SetEntryAutoTargetEnabled(pawn, capturedEntry, capturedRuntime, new List<string> { moduleId }, targetEnabled));
                options.Add(new FloatMenuOption(label, () =>
                {
                    bool newEnabled = !(capturedRuntime?.IsModuleAutoTargetEnabled(moduleId) ?? capturedEntry.IsModuleAutoTargetEnabled(moduleId));
                    SetEntryAutoTargetEnabled(pawn, capturedEntry, capturedRuntime, new List<string> { moduleId }, newEnabled);
                }));
            }
        }

        if (setAllActions.Count > 0)
        {
            options.Insert(0, new FloatMenuOption("MEXY_DroneCarrier_AutoTargetAllManual".Translate(), () =>
            {
                for (int i = 0; i < setAllActions.Count; i++)
                {
                    setAllActions[i](false);
                }
            }));
            options.Insert(0, new FloatMenuOption("MEXY_DroneCarrier_AutoTargetAllAuto".Translate(), () =>
            {
                for (int i = 0; i < setAllActions.Count; i++)
                {
                    setAllActions[i](true);
                }
            }));
        }
        else
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_NoDrones".Translate(), null));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    public static void OpenAutoSeekManualTargetDroneMenu(Pawn pawn)
    {
        List<FloatMenuOption> options = new();
        if (pawn?.Map == null || !pawn.Spawned)
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_NoDeployedDrones".Translate(), null));
            Find.WindowStack.Add(new FloatMenu(options));
            return;
        }

        List<IDroneCarrier> carriers = FindCarriers(pawn);
        for (int i = 0; i < carriers.Count; i++)
        {
            List<DroneCarrierDroneEntry> entries = carriers[i]?.State?.drones;
            if (entries == null)
            {
                continue;
            }

            for (int j = 0; j < entries.Count; j++)
            {
                DroneCarrierDroneEntry entry = entries[j];
                if (entry == null
                    || !TryResolveSpawnedDroneRuntime(pawn, entry, out Comp_DemoDroneRuntime runtime)
                    || !TryResolveAutoSeekDecisionUnitSpecs(runtime, out _))
                {
                    continue;
                }

                Thing drone = runtime.parent;
                Comp_DemoDroneRuntime capturedRuntime = runtime;
                options.Add(new FloatMenuOption(
                    CarrierDroneEntryLabel(entry, drone),
                    () => BeginAutoSeekManualTargeting(pawn, capturedRuntime)
                ));
            }
        }

        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_NoDeployedDrones".Translate(), null));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    public static void OpenAutoSeekAutoTargetMenu(Pawn pawn)
    {
        List<FloatMenuOption> options = new();
        List<Action<bool>> setAllActions = new();
        if (pawn == null)
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_NoDrones".Translate(), null));
            Find.WindowStack.Add(new FloatMenu(options));
            return;
        }

        List<IDroneCarrier> carriers = FindCarriers(pawn);
        for (int i = 0; i < carriers.Count; i++)
        {
            List<DroneCarrierDroneEntry> entries = carriers[i]?.State?.drones;
            if (entries == null)
            {
                continue;
            }

            for (int j = 0; j < entries.Count; j++)
            {
                DroneCarrierDroneEntry entry = entries[j];
                TryResolveSpawnedDroneRuntime(pawn, entry, out Comp_DemoDroneRuntime runtime);
                if (!TryResolveAutoSeekModuleIds(runtime, entry, out List<string> moduleIds))
                {
                    continue;
                }

                bool enabled = true;
                for (int k = 0; k < moduleIds.Count; k++)
                {
                    if (!(runtime?.IsModuleAutoTargetEnabled(moduleIds[k]) ?? entry.IsModuleAutoTargetEnabled(moduleIds[k])))
                    {
                        enabled = false;
                        break;
                    }
                }

                string modeLabel = enabled
                    ? "<color=#55FF55>" + "MEXY_DroneCarrier_AutoTargetModeAuto".Translate().ToString() + "</color>"
                    : "<color=#FF5555>" + "MEXY_DroneCarrier_AutoTargetModeManual".Translate().ToString() + "</color>";
                string label = "MEXY_DroneCarrier_AutoTargetMenuLabel".Translate(
                    ResolveDroneDisplayLabel(runtime?.parent?.def ?? entry.droneDef, entry.installedExecuteModuleIds),
                    modeLabel
                ).ToString();
                DroneCarrierDroneEntry capturedEntry = entry;
                Comp_DemoDroneRuntime capturedRuntime = runtime;
                List<string> capturedModuleIds = moduleIds;
                bool capturedEnabled = enabled;
                setAllActions.Add(targetEnabled => SetEntryAutoTargetEnabled(pawn, capturedEntry, capturedRuntime, capturedModuleIds, targetEnabled));
                options.Add(new FloatMenuOption(label, () =>
                {
                    bool newEnabled = !capturedEnabled;
                    SetEntryAutoTargetEnabled(pawn, capturedEntry, capturedRuntime, capturedModuleIds, newEnabled);
                }));
            }
        }

        if (setAllActions.Count > 0)
        {
            options.Insert(0, new FloatMenuOption("MEXY_DroneCarrier_AutoTargetAllManual".Translate(), () =>
            {
                for (int i = 0; i < setAllActions.Count; i++)
                {
                    setAllActions[i](false);
                }
            }));
            options.Insert(0, new FloatMenuOption("MEXY_DroneCarrier_AutoTargetAllAuto".Translate(), () =>
            {
                for (int i = 0; i < setAllActions.Count; i++)
                {
                    setAllActions[i](true);
                }
            }));
        }
        else
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_NoDrones".Translate(), null));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static void SetEntryAutoTargetEnabled(
        Pawn pawn,
        DroneCarrierDroneEntry entry,
        Comp_DemoDroneRuntime runtime,
        IReadOnlyList<string> moduleIds,
        bool enabled
    )
    {
        if (entry == null || moduleIds == null)
        {
            return;
        }

        if (runtime == null)
        {
            TryResolveSpawnedDroneRuntime(pawn, entry, out runtime);
        }

        for (int i = 0; i < moduleIds.Count; i++)
        {
            string moduleId = moduleIds[i];
            entry.SetModuleAutoTargetEnabled(moduleId, enabled);
            runtime?.SetModuleAutoTargetEnabled(moduleId, enabled);
        }
    }

    internal static bool HasSupportModuleDrone(Pawn pawn, string moduleId)
    {
        if (pawn == null || string.IsNullOrWhiteSpace(moduleId))
        {
            return false;
        }

        List<IDroneCarrier> carriers = FindCarriers(pawn);
        for (int i = 0; i < carriers.Count; i++)
        {
            List<DroneCarrierDroneEntry> entries = carriers[i]?.State?.drones;
            if (entries == null)
            {
                continue;
            }

            for (int j = 0; j < entries.Count; j++)
            {
                if (EntrySupportsModule(pawn, entries[j], moduleId))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static bool HasAutoSeekAttackDrone(Pawn pawn)
    {
        if (pawn == null)
        {
            return false;
        }

        List<IDroneCarrier> carriers = FindCarriers(pawn);
        for (int i = 0; i < carriers.Count; i++)
        {
            List<DroneCarrierDroneEntry> entries = carriers[i]?.State?.drones;
            if (entries == null)
            {
                continue;
            }

            for (int j = 0; j < entries.Count; j++)
            {
                DroneCarrierDroneEntry entry = entries[j];
                if (TryResolveSpawnedDroneRuntime(pawn, entry, out Comp_DemoDroneRuntime runtime)
                    && TryResolveAutoSeekDecisionUnitSpecs(runtime, out _))
                {
                    return true;
                }

                if (TryResolveAutoSeekDecisionUnitSpecs(entry, out _))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static IReadOnlyList<string> ResolveAutoSeekAttackModuleIds()
    {
        if (autoSeekAttackModuleIds != null)
        {
            return autoSeekAttackModuleIds;
        }

        autoSeekAttackModuleIds = new List<string>();
        List<DroneExecuteModuleDef> defs = DefDatabase<DroneExecuteModuleDef>.AllDefsListForReading;
        for (int i = 0; i < defs.Count; i++)
        {
            DroneExecuteModuleDef def = defs[i];
            if (def == null
                || string.IsNullOrWhiteSpace(def.defName)
                || !DefSupportsAutoSeekAttack(def)
                || EntryHasModuleId(autoSeekAttackModuleIds, def.defName))
            {
                continue;
            }

            autoSeekAttackModuleIds.Add(def.defName.Trim());
        }

        autoSeekAttackModuleIds.Sort((left, right) =>
        {
            int order = ResolveSupportModuleSortOrder(left).CompareTo(ResolveSupportModuleSortOrder(right));
            return order != 0 ? order : string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
        });
        return autoSeekAttackModuleIds;
    }

    internal static bool IsAutoSeekAttackModule(string moduleId)
    {
        if (string.IsNullOrWhiteSpace(moduleId))
        {
            return false;
        }

        IReadOnlyList<string> ids = ResolveAutoSeekAttackModuleIds();
        for (int i = 0; i < ids.Count; i++)
        {
            if (string.Equals(ids[i]?.Trim(), moduleId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    internal static string ResolveSupportModuleLabel(string moduleId)
    {
        string label = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(moduleId)?.label;
        if (string.IsNullOrWhiteSpace(label))
        {
            return moduleId ?? string.Empty;
        }

        return label.StartsWith("MEXY_", StringComparison.Ordinal)
            ? label.Translate().ToString()
            : label;
    }

    internal static int ResolveSupportModuleSortOrder(string moduleId) =>
        DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(moduleId)?.editorOrder ?? 10000;

    private static void BeginSupportModuleManualTargeting(Pawn pawn, Comp_DemoDroneRuntime runtime, string moduleId)
    {
        if (pawn?.Map == null || runtime == null || string.IsNullOrWhiteSpace(moduleId))
        {
            return;
        }

        Find.Targeter.BeginTargeting(
            SupportModuleTargetingParameters(pawn, runtime, moduleId),
            target =>
            {
                if (!TryResolveManualSupportTarget(pawn, runtime, moduleId, target, out Thing targetThing))
                {
                    Messages.Message("MEXY_DroneCarrier_InvalidTarget".Translate(), MessageTypeDefOf.RejectInput, false);
                    return;
                }

                if (!runtime.TryStartManualModuleTarget(moduleId, targetThing))
                {
                    Messages.Message("MEXY_DroneCarrier_UnableToStartModuleCommand".Translate(), MessageTypeDefOf.RejectInput, false);
                }
            },
            pawn,
            null,
            TexCommand.Attack
        );
    }

    private static void BeginAutoSeekManualTargeting(Pawn pawn, Comp_DemoDroneRuntime runtime)
    {
        if (pawn?.Map == null
            || runtime == null
            || !TryResolveAutoSeekDecisionUnitSpecs(runtime, out List<DecisionUnitSpec> specs))
        {
            return;
        }

        Find.Targeter.BeginTargeting(
            AutoSeekTargetingParameters(pawn, runtime, specs),
            target =>
            {
                if (!TryResolveBestManualAutoSeekDecisionUnit(runtime, specs, target.Thing, out DecisionUnitSpec spec, out Thing targetThing))
                {
                    Messages.Message("MEXY_DroneCarrier_InvalidTarget".Translate(), MessageTypeDefOf.RejectInput, false);
                    return;
                }

                if (!runtime.TryStartManualDecisionUnitTarget(spec, targetThing))
                {
                    Messages.Message("MEXY_DroneCarrier_UnableToStartModuleCommand".Translate(), MessageTypeDefOf.RejectInput, false);
                }
            },
            pawn,
            null,
            TexCommand.Attack
        );
    }

    private static TargetingParameters SupportModuleTargetingParameters(Pawn pawn, Comp_DemoDroneRuntime runtime, string moduleId)
    {
        bool medical = IsMedicalSupportModule(moduleId);
        bool autoSeek = IsAutoSeekAttackModule(moduleId);
        bool sonicSuppression = IsSonicSuppressionAutoSeekModule(moduleId);
        return new TargetingParameters
        {
            canTargetPawns = medical || autoSeek,
            canTargetCorpses = false,
            canTargetBuildings = !medical && !sonicSuppression,
            canTargetItems = false,
            canTargetLocations = false,
            mapObjectTargetsMustBeAutoAttackable = false,
            validator = target => TryResolveManualSupportTarget(pawn, runtime, moduleId, target, out _)
        };
    }

    private static TargetingParameters AutoSeekTargetingParameters(Pawn pawn, Comp_DemoDroneRuntime runtime, IReadOnlyList<DecisionUnitSpec> specs)
    {
        DroneRuntimeContext context = runtime?.RuntimeContext;
        return new TargetingParameters
        {
            canTargetPawns = true,
            canTargetCorpses = false,
            canTargetBuildings = AutoSeekSpecsAllowThingTargets(context, specs),
            canTargetItems = false,
            canTargetLocations = false,
            mapObjectTargetsMustBeAutoAttackable = false,
            validator = target => pawn?.Map == context?.Map
                && TryResolveBestManualAutoSeekDecisionUnit(runtime, specs, target.Thing, out _, out _)
        };
    }

    private static bool AutoSeekSpecsAllowThingTargets(DroneRuntimeContext context, IReadOnlyList<DecisionUnitSpec> specs)
    {
        if (context == null || specs == null)
        {
            return false;
        }

        for (int i = 0; i < specs.Count; i++)
        {
            DecisionUnitSpec spec = specs[i];
            if (!IsAutoSeekSonicSuppressionDecisionUnit(spec)
                && ExecuteModuleThingTargetUtility.Resolve(context, spec) != null)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryResolveManualSupportTarget(
        Pawn pawn,
        Comp_DemoDroneRuntime runtime,
        string moduleId,
        LocalTargetInfo target,
        out Thing targetThing
    ) =>
        TryResolveManualSupportTarget(pawn, runtime, moduleId, target.Thing, target.Cell, out targetThing);

    private static bool TryResolveManualSupportTarget(
        Pawn pawn,
        Comp_DemoDroneRuntime runtime,
        string moduleId,
        TargetInfo target,
        out Thing targetThing
    ) =>
        TryResolveManualSupportTarget(pawn, runtime, moduleId, target.Thing, target.Cell, out targetThing);

    private static bool TryResolveManualSupportTarget(
        Pawn pawn,
        Comp_DemoDroneRuntime runtime,
        string moduleId,
        Thing selectedThing,
        IntVec3 selectedCell,
        out Thing targetThing
    )
    {
        targetThing = null;
        if (pawn?.Map == null
            || runtime?.parent == null
            || string.IsNullOrWhiteSpace(moduleId)
            || !runtime.TryResolveDecisionUnitSpecForExecuteModule(moduleId, out DecisionUnitSpec spec))
        {
            return false;
        }

        DroneRuntimeContext context = runtime.RuntimeContext;
        if (context?.Map != pawn.Map)
        {
            return false;
        }

        if (IsAutoSeekAttackModule(moduleId))
        {
            targetThing = selectedThing;
            return TryResolveManualAutoSeekTarget(context, spec, targetThing, out targetThing);
        }

        if (string.Equals(moduleId, "MedicalBandageSingle", StringComparison.OrdinalIgnoreCase))
        {
            targetThing = selectedThing as Pawn;
            return targetThing is Pawn pawnTarget
                && !pawnTarget.Dead
                && TendWoundedAllyUtility.TryGetBestUntendedInjury(pawnTarget, out _);
        }

        if (string.Equals(moduleId, "MedicalTend", StringComparison.OrdinalIgnoreCase))
        {
            targetThing = selectedThing as Pawn;
            return targetThing is Pawn pawnTarget
                && !pawnTarget.Dead
                && TendWoundedAllyUtility.HasTreatmentTarget(pawnTarget, spec, context);
        }

        if (string.Equals(moduleId, "ConstructionBeam", StringComparison.OrdinalIgnoreCase))
        {
            targetThing = selectedThing ?? (selectedCell.IsValid ? selectedCell.GetFirstMineable(pawn.Map) : null);
            return ConstructionAssistTargeting.TryResolveManualConstructionTarget(context, spec, targetThing, out _);
        }

        if (string.Equals(moduleId, "CraftingBeam", StringComparison.OrdinalIgnoreCase))
        {
            targetThing = selectedThing;
            return CraftingAssistTargeting.TryResolveOwnerCraftingTargetForWorkTable(context, spec, targetThing, out _);
        }

        return false;
    }

    private static bool TryResolveManualAutoSeekTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        Thing selectedThing,
        out Thing targetThing
    )
    {
        targetThing = null;
        if (context?.DroneThing == null
            || selectedThing == null
            || !context.IsThingHostileTarget(selectedThing)
            || selectedThing is Pawn { Downed: true })
        {
            return false;
        }

        if (IsSonicSuppressionAutoSeekModule(spec?.PrimaryExecuteModuleId) && selectedThing is not Pawn)
        {
            return false;
        }

        ExecuteModuleInstance executeModule = context.DroneThing
            .TryGetComp<Comp_DemoDroneRuntime>()
            ?.ResolveExecuteModule(spec);
        if (selectedThing is Pawn pawn)
        {
            if (executeModule?.Module is IExecuteModuleTargetFilter filter
                && !filter.AllowsTargetCandidate(context, pawn, spec))
            {
                return false;
            }

            targetThing = pawn;
            return true;
        }

        if (executeModule?.Module is not IExecuteModuleThingTarget)
        {
            return false;
        }

        targetThing = selectedThing;
        return true;
    }

    private static bool TryResolveBestManualAutoSeekDecisionUnit(
        Comp_DemoDroneRuntime runtime,
        IReadOnlyList<DecisionUnitSpec> specs,
        Thing selectedThing,
        out DecisionUnitSpec bestSpec,
        out Thing targetThing
    )
    {
        bestSpec = null;
        targetThing = null;
        DroneRuntimeContext context = runtime?.RuntimeContext;
        if (context?.DroneThing == null || specs == null || selectedThing == null)
        {
            return false;
        }

        for (int i = 0; i < specs.Count; i++)
        {
            DecisionUnitSpec spec = specs[i];
            if (!IsAutoSeekAttackDecisionUnit(spec))
            {
                continue;
            }

            if (IsAutoSeekSonicSuppressionDecisionUnit(spec))
            {
                if (AutoSeekSonicSuppressionTacticModule.TryResolveManualSonicSuppressionTarget(
                        context,
                        spec,
                        selectedThing,
                        out Pawn resolvedPawn,
                        out _
                    ))
                {
                    bestSpec = spec;
                    targetThing = resolvedPawn;
                    return true;
                }

                continue;
            }

            if (AutoSeekBasicTacticModule.TryResolveManualAutoSeekTarget(
                    context,
                    spec,
                    selectedThing,
                    out Thing resolvedThing,
                    out _,
                    out _
                ))
            {
                bestSpec = spec;
                targetThing = resolvedThing;
                return true;
            }
        }

        return false;
    }

    private static bool TryResolveAutoSeekDecisionUnitSpecs(Comp_DemoDroneRuntime runtime, out List<DecisionUnitSpec> specs)
    {
        specs = new List<DecisionUnitSpec>();
        if (runtime == null)
        {
            return false;
        }

        List<DecisionUnitSpec> allSpecs = runtime.BuildDecisionUnitSpecsForQuery();
        for (int i = 0; i < allSpecs.Count; i++)
        {
            DecisionUnitSpec spec = allSpecs[i];
            if (IsAutoSeekAttackDecisionUnit(spec))
            {
                specs.Add(spec);
            }
        }

        SortAutoSeekDecisionUnitSpecs(specs);
        return specs.Count > 0;
    }

    private static bool TryResolveAutoSeekDecisionUnitSpecs(DroneCarrierDroneEntry entry, out List<DecisionUnitSpec> specs)
    {
        specs = new List<DecisionUnitSpec>();
        if (entry?.decisionUnitConfigs == null || entry.decisionUnitConfigs.Count == 0)
        {
            return false;
        }

        List<DecisionUnitConfig> clonedConfigs = new(entry.decisionUnitConfigs.Count);
        for (int i = 0; i < entry.decisionUnitConfigs.Count; i++)
        {
            DecisionUnitConfig cloned = entry.decisionUnitConfigs[i]?.Clone();
            if (cloned != null)
            {
                clonedConfigs.Add(cloned);
            }
        }

        List<string> installedModuleIds = entry.installedExecuteModuleIds == null
            ? null
            : new List<string>(entry.installedExecuteModuleIds);
        List<DecisionUnitSpec> allSpecs = DecisionUnitSpecFactory.BuildSpecs(clonedConfigs, installedModuleIds);
        for (int i = 0; i < allSpecs.Count; i++)
        {
            DecisionUnitSpec spec = allSpecs[i];
            if (IsAutoSeekAttackDecisionUnit(spec))
            {
                specs.Add(spec);
            }
        }

        SortAutoSeekDecisionUnitSpecs(specs);
        return specs.Count > 0;
    }

    private static bool TryResolveAutoSeekModuleIds(
        Comp_DemoDroneRuntime runtime,
        DroneCarrierDroneEntry entry,
        out List<string> moduleIds
    )
    {
        moduleIds = new List<string>();
        if (runtime != null && TryResolveAutoSeekDecisionUnitSpecs(runtime, out List<DecisionUnitSpec> runtimeSpecs))
        {
            for (int i = 0; i < runtimeSpecs.Count; i++)
            {
                AddAutoSeekModuleId(moduleIds, runtimeSpecs[i]?.PrimaryExecuteModuleId);
            }
        }

        if (moduleIds.Count == 0 && TryResolveAutoSeekDecisionUnitSpecs(entry, out List<DecisionUnitSpec> entrySpecs))
        {
            for (int i = 0; i < entrySpecs.Count; i++)
            {
                AddAutoSeekModuleId(moduleIds, entrySpecs[i]?.PrimaryExecuteModuleId);
            }
        }

        return moduleIds.Count > 0;
    }

    private static void SortAutoSeekDecisionUnitSpecs(List<DecisionUnitSpec> specs)
    {
        if (specs == null || specs.Count <= 1)
        {
            return;
        }

        specs.Sort((left, right) =>
        {
            int result = (right?.Tier ?? 0).CompareTo(left?.Tier ?? 0);
            if (result != 0)
            {
                return result;
            }

            result = (left?.EditorOrder ?? int.MaxValue).CompareTo(right?.EditorOrder ?? int.MaxValue);
            return result != 0
                ? result
                : string.Compare(left?.BehaviorId, right?.BehaviorId, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static void AddAutoSeekModuleId(List<string> moduleIds, string moduleId)
    {
        if (moduleIds == null || string.IsNullOrWhiteSpace(moduleId))
        {
            return;
        }

        for (int i = 0; i < moduleIds.Count; i++)
        {
            if (string.Equals(moduleIds[i]?.Trim(), moduleId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        moduleIds.Add(moduleId.Trim());
    }

    private static bool EntrySupportsModule(Pawn pawn, DroneCarrierDroneEntry entry, string moduleId)
    {
        if (entry == null || string.IsNullOrWhiteSpace(moduleId))
        {
            return false;
        }

        if (TryResolveSpawnedDroneRuntime(pawn, entry, out Comp_DemoDroneRuntime runtime)
            && runtime.TryResolveDecisionUnitSpecForExecuteModule(moduleId, out _))
        {
            return true;
        }

        if (!EntryHasModuleId(entry.installedExecuteModuleIds, moduleId) || entry.decisionUnitConfigs == null)
        {
            return false;
        }

        for (int i = 0; i < entry.decisionUnitConfigs.Count; i++)
        {
            if (string.Equals(entry.decisionUnitConfigs[i]?.primaryExecuteModuleId?.Trim(), moduleId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool EntryHasModuleId(IReadOnlyList<string> moduleIds, string moduleId)
    {
        if (moduleIds == null || string.IsNullOrWhiteSpace(moduleId))
        {
            return false;
        }

        for (int i = 0; i < moduleIds.Count; i++)
        {
            if (string.Equals(moduleIds[i]?.Trim(), moduleId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsMedicalSupportModule(string moduleId) =>
        string.Equals(moduleId, "MedicalBandageSingle", StringComparison.OrdinalIgnoreCase)
        || string.Equals(moduleId, "MedicalTend", StringComparison.OrdinalIgnoreCase);

    private static bool IsAutoSeekAttackDecisionUnit(DecisionUnitSpec spec) =>
        spec != null
        && IsAutoSeekAttackModule(spec.PrimaryExecuteModuleId)
        && (
            string.Equals(spec.TacticId, "AutoSeekBasic", StringComparison.OrdinalIgnoreCase)
            || string.Equals(spec.TacticId, "AutoSeekSonicSuppression", StringComparison.OrdinalIgnoreCase)
        );

    private static bool IsAutoSeekSonicSuppressionDecisionUnit(DecisionUnitSpec spec) =>
        spec != null
        && string.Equals(spec.TacticId, "AutoSeekSonicSuppression", StringComparison.OrdinalIgnoreCase);

    private static bool DefSupportsAutoSeekAttack(DroneExecuteModuleDef def) =>
        DefHasTactic(def, "AutoSeekBasic")
        || DefHasTactic(def, "AutoSeekSonicSuppression");

    private static bool IsSonicSuppressionAutoSeekModule(string moduleId)
    {
        if (string.IsNullOrWhiteSpace(moduleId))
        {
            return false;
        }

        DroneExecuteModuleDef def = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(moduleId.Trim());
        return DefHasTactic(def, "AutoSeekSonicSuppression")
            && !DefHasTactic(def, "AutoSeekBasic");
    }

    private static bool DefHasTactic(DroneExecuteModuleDef def, string tacticId)
    {
        if (def == null || string.IsNullOrWhiteSpace(tacticId))
        {
            return false;
        }

        if (string.Equals(def.boundTacticId?.Trim(), tacticId, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return EntryHasModuleId(def.allowedTacticIds, tacticId);
    }

    public static void OpenCarrierFloatMenu(Pawn pawn, Building station)
    {
        List<IDroneCarrier> carriers = FindCarriers(pawn);
        List<FloatMenuOption> options = new();
        if (carriers.Count == 0)
        {
            options.Add(new FloatMenuOption("MEXY_DroneCarrier_NoCarrier".Translate(), null));
        }
        else
        {
            for (int i = 0; i < carriers.Count; i++)
            {
                IDroneCarrier carrier = carriers[i];
                int carrierId = carrier.State.CarrierId;
                ResolveDisplayEnergy(carrier, out float currentEnergy, out float maxEnergy);
                string label = "MEXY_DroneCarrier_MenuCarrierLabel".Translate(
                    carrier.Label,
                    carrier.State.drones.Count,
                    carrier.State.capacity,
                    currentEnergy.ToString("0"),
                    maxEnergy.ToString("0")
                ).ToString();
                options.Add(new FloatMenuOption(label, () => TryStartEditJob(pawn, station, carrierId)));
            }
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static int ReleaseStoredDrones(
        Pawn pawn,
        IDroneCarrier onlyCarrier = null,
        DroneCarrierDroneEntry onlyEntry = null,
        bool autoReleaseOnly = false,
        bool showMessage = true
    )
    {
        if (pawn?.Map == null || !pawn.Spawned)
        {
            return 0;
        }

        int released = 0;
        int blocked = 0;
        List<Comp_DemoDroneRuntime> releasedRuntimes = new();
        List<IDroneCarrier> carriers = onlyCarrier == null ? FindCarriers(pawn) : new List<IDroneCarrier> { onlyCarrier };
        for (int i = 0; i < carriers.Count; i++)
        {
            IDroneCarrier carrier = carriers[i];
            List<DroneCarrierDroneEntry> entries = carrier?.State?.drones;
            if (entries == null)
            {
                continue;
            }

            for (int j = 0; j < entries.Count; j++)
            {
                DroneCarrierDroneEntry entry = entries[j];
                if (entry == null
                    || entry.droneDef == null
                    || onlyEntry != null && entry != onlyEntry
                    || autoReleaseOnly && !entry.autoReleaseOnDrafted)
                {
                    continue;
                }

                if (!CanCarrierAcceptDrone(carrier, entry.droneDef))
                {
                    blocked++;
                    continue;
                }

                Thing existing = FindSpawnedDroneById(pawn, entry.droneThingId);
                if (existing != null)
                {
                    continue;
                }

                entry.droneThingId = 0;
                Thing spawned = SpawnDroneForCarrier(pawn, entry.droneDef);
                Comp_DemoDroneRuntime comp = spawned?.TryGetComp<Comp_DemoDroneRuntime>();
                if (comp?.parent == null || comp.parent.Destroyed)
                {
                    continue;
                }

                comp.ApplyEditorConfigSnapshot(entry.ToSnapshot());
                entry.droneThingId = comp.parent.thingIDNumber;
                entry.spawnedDroneThing = comp.parent as ThingWithComps;
                entry.spawnedRuntime = comp;
                releasedRuntimes.Add(comp);
                released++;
            }
        }

        if (released > 0)
        {
            OwnerFormationUtility.NotifyMembershipChanged(pawn);
        }

        for (int i = 0; i < releasedRuntimes.Count; i++)
        {
            releasedRuntimes[i]?.TryPlaceAtOwnerFormationAnchorForRelease();
        }

        if (showMessage)
        {
            Messages.Message(
                released > 0
                    ? "MEXY_DroneCarrier_MessageReleased".Translate(released)
                    : blocked > 0
                        ? "MEXY_DroneCarrier_MessageStoredDroneNotAllowed".Translate()
                        : "MEXY_DroneCarrier_MessageNoStoredToRelease".Translate(),
                released > 0 ? MessageTypeDefOf.TaskCompletion : MessageTypeDefOf.RejectInput,
                false
            );
        }

        return released;
    }

    private static int RecallDeployedDrones(Pawn pawn, IDroneCarrier onlyCarrier = null, DroneCarrierDroneEntry onlyEntry = null)
    {
        if (pawn?.Map == null || !pawn.Spawned)
        {
            return 0;
        }

        int recalled = 0;
        List<IDroneCarrier> carriers = onlyCarrier == null ? FindCarriers(pawn) : new List<IDroneCarrier> { onlyCarrier };
        for (int i = 0; i < carriers.Count; i++)
        {
            IDroneCarrier carrier = carriers[i];
            List<DroneCarrierDroneEntry> entries = carrier?.State?.drones;
            if (entries == null)
            {
                continue;
            }

            for (int j = 0; j < entries.Count; j++)
            {
                DroneCarrierDroneEntry entry = entries[j];
                if (entry == null || onlyEntry != null && entry != onlyEntry)
                {
                    continue;
                }

                Thing spawned = FindSpawnedDroneById(pawn, entry.droneThingId);
                if (spawned == null)
                {
                    if (entry.droneThingId > 0)
                    {
                        entry.droneThingId = 0;
                    }

                    continue;
                }

                Comp_DemoDroneRuntime comp = spawned.TryGetComp<Comp_DemoDroneRuntime>();
                if (comp?.RequestReturnHomeToCarrier(carrier.State.CarrierId, forced: true) == true)
                {
                    entry.spawnedDroneThing = spawned as ThingWithComps;
                    entry.spawnedRuntime = comp;
                    recalled++;
                }
            }
        }

        if (recalled > 0)
        {
            OwnerFormationUtility.NotifyMembershipChanged(pawn);
        }

        Messages.Message(
            recalled > 0
                ? "MEXY_DroneCarrier_MessageRecalling".Translate(recalled)
                : "MEXY_DroneCarrier_MessageNoDeployedToRecall".Translate(),
            recalled > 0 ? MessageTypeDefOf.TaskCompletion : MessageTypeDefOf.RejectInput,
            false
        );
        return recalled;
    }

    private static string CarrierDroneEntryLabel(DroneCarrierDroneEntry entry, Thing spawned)
    {
        string droneLabel = ResolveDroneDisplayLabel(spawned?.def ?? entry?.droneDef, entry?.installedExecuteModuleIds);
        string state = (spawned != null ? "MEXY_DroneCarrier_StatusDeployed" : "MEXY_DroneCarrier_StatusStored").Translate().ToString();
        return "MEXY_DroneCarrier_MenuDroneLabel".Translate(droneLabel, state).ToString();
    }

    public static string ResolveDroneDisplayLabel(ThingDef droneDef, IReadOnlyList<string> installedExecuteModuleIds)
    {
        string droneLabel = droneDef?.LabelCap.ToString() ?? "MEXY_DroneCarrier_MissingDrone".Translate().ToString();
        if (installedExecuteModuleIds == null || installedExecuteModuleIds.Count == 0)
        {
            return droneLabel;
        }

        List<string> seriesLabels = null;
        HashSet<string> seenSeries = null;
        for (int i = 0; i < installedExecuteModuleIds.Count; i++)
        {
            string moduleId = installedExecuteModuleIds[i]?.Trim();
            if (string.IsNullOrWhiteSpace(moduleId) || DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(moduleId))
            {
                continue;
            }

            DroneExecuteModuleDef moduleDef = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(moduleId);
            string moduleLabel = moduleDef == null || moduleDef.label.NullOrEmpty()
                ? moduleId
                : moduleDef.label.StartsWith("MEXY_", StringComparison.Ordinal)
                    ? moduleDef.label.Translate().ToString()
                    : moduleDef.label;
            if (string.IsNullOrWhiteSpace(moduleLabel))
            {
                continue;
            }

            int separatorIndex = moduleLabel.IndexOf('-');
            int enDashIndex = moduleLabel.IndexOf('\u2013');
            if (enDashIndex >= 0 && (separatorIndex < 0 || enDashIndex < separatorIndex))
            {
                separatorIndex = enDashIndex;
            }

            string seriesLabel = separatorIndex >= 0
                ? moduleLabel.Substring(0, separatorIndex).Trim()
                : moduleLabel.Trim();
            if (seriesLabel.Length == 0)
            {
                continue;
            }

            seenSeries ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!seenSeries.Add(seriesLabel))
            {
                continue;
            }

            seriesLabels ??= new List<string>();
            seriesLabels.Add(seriesLabel);
        }

        return seriesLabels == null || seriesLabels.Count == 0
            ? droneLabel
            : droneLabel + "-" + string.Join("|", seriesLabels);
    }

    private static void TryStartEditJob(Pawn pawn, Building station, int carrierId)
    {
        if (pawn == null || station == null || Defof_MEXY.MEXY_EditDroneCarrier == null)
        {
            return;
        }

        if (!pawn.CanReserveAndReach(station, PathEndMode.InteractionCell, Danger.Some))
        {
            Messages.Message("MEXY_DroneCarrier_CannotReachEditor".Translate(), MessageTypeDefOf.RejectInput, false);
            return;
        }

        Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_EditDroneCarrier, station, station.InteractionCell);
        job.count = carrierId;
        pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }

    private static void EnsureUniqueCarrierIds(List<IDroneCarrier> carriers)
    {
        if (carriers == null || carriers.Count <= 1)
        {
            return;
        }

        HashSet<int> seen = new();
        int nextId = 1;
        for (int i = 0; i < carriers.Count; i++)
        {
            DroneCarrierState state = carriers[i]?.State;
            if (state == null)
            {
                continue;
            }

            int id = state.CarrierId;
            if (id <= 0 || seen.Contains(id))
            {
                while (seen.Contains(nextId))
                {
                    nextId++;
                }

                state.SetCarrierId(nextId);
                id = state.CarrierId;
            }

            seen.Add(id);
            if (id < int.MaxValue && nextId <= id)
            {
                nextId = id + 1;
            }
        }
    }
}

internal static class WearableEnergyRefillUtility
{
    public const int EnergyUpdateIntervalTicks = 600;
    public const int RefillWorkTicks = 30;
    public const float DroneCarrierFuelEnergy = 125f;
    public const float DroneCarrierDailyEnergyRecoveryFraction = 0.075f;
    public const float TacticalGearFuelEnergy = 100f;
    private const float DailyEnergyRecoveryFraction = 0.15f;

    public static void RecoverEnergy(
        ref float currentEnergy,
        float maxEnergy,
        float dailyEnergyRecoveryFraction = DailyEnergyRecoveryFraction
    )
    {
        if (float.IsNaN(maxEnergy) || float.IsInfinity(maxEnergy) || maxEnergy <= 0f)
        {
            currentEnergy = 0f;
            return;
        }

        if (float.IsNaN(currentEnergy) || float.IsInfinity(currentEnergy))
        {
            currentEnergy = 0f;
        }

        if (currentEnergy >= maxEnergy)
        {
            currentEnergy = maxEnergy;
            return;
        }

        currentEnergy = Mathf.Min(
            maxEnergy,
            currentEnergy + maxEnergy * dailyEnergyRecoveryFraction * EnergyUpdateIntervalTicks / GenDate.TicksPerDay
        );
    }

    public static void TryAutoStartFuelRefill(
        Pawn wearer,
        JobDef jobDef,
        int targetId,
        float currentEnergy,
        float maxEnergy,
        float fuelEnergy
    )
    {
        int maxFuelCount = MaxAcceptableFuelCount(currentEnergy, maxEnergy, fuelEnergy);
        if (!CanStartAutoFuelJob(wearer)
            || jobDef == null
            || targetId <= 0
            || maxFuelCount <= 0
            || !TryFindUsableFuelStack(wearer, maxFuelCount, out Thing fuel, out int count))
        {
            return;
        }

        Job job = JobMaker.MakeJob(jobDef, fuel, wearer);
        job.count = count;
        job.maxNumMeleeAttacks = targetId;
        wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }

    public static bool IsEnergyRefillJob(JobDef jobDef) =>
        jobDef == Defof_MEXY.MEXY_DroneCarrier_RefillEnergy
        || jobDef == Defof_MEXY.MEXY_TacticalGear_RefillEnergy;

    public static bool IsEnergyFuel(ThingDef thingDef) =>
        thingDef != null
        && (thingDef == Defof_MEXY.Milira_SunLightFuel || thingDef == Defof_MEXY.MEXY_StandardMatterUnit);

    public static bool HasEnergyTarget(Pawn pawn, JobDef jobDef, int targetId) =>
        TryGetTargetEnergy(pawn, jobDef, targetId, out _, out _, out _);

    public static int TryRefillTargetFromFuel(Pawn pawn, JobDef jobDef, int targetId, Thing fuel)
    {
        if (pawn == null
            || fuel == null
            || fuel.Destroyed
            || fuel.stackCount <= 0
            || !IsEnergyFuel(fuel.def)
            || !TryGetTargetEnergy(pawn, jobDef, targetId, out float currentEnergy, out float maxEnergy, out float fuelEnergy))
        {
            return 0;
        }

        int accepted = Mathf.Min(fuel.stackCount, MaxAcceptableFuelCount(currentEnergy, maxEnergy, fuelEnergy));
        if (accepted <= 0)
        {
            return 0;
        }

        if (jobDef == Defof_MEXY.MEXY_DroneCarrier_RefillEnergy
            && DroneCarrierUtility.TryFindCarrier(pawn, targetId, out IDroneCarrier carrier)
            && carrier?.State != null)
        {
            carrier.State.currentEnergy = Mathf.Min(maxEnergy, CleanEnergy(currentEnergy) + accepted * fuelEnergy);
            return accepted;
        }

        if (jobDef == Defof_MEXY.MEXY_TacticalGear_RefillEnergy
            && TacticalGearUtility.TryFindGear(pawn, targetId, out ITacticalGear gear)
            && gear?.State != null)
        {
            gear.State.currentEnergy = Mathf.Min(maxEnergy, CleanEnergy(currentEnergy) + accepted * fuelEnergy);
            return accepted;
        }

        return 0;
    }

    private static bool CanStartAutoFuelJob(Pawn wearer)
    {
        return wearer?.Map != null
            && wearer.Spawned
            && !wearer.Drafted
            && !wearer.Downed
            && !IsEnergyRefillJob(wearer.CurJobDef)
            && wearer.CurJobDef != Defof_MEXY.MEXY_TacticalGear_Reload;
    }

    private static bool TryGetTargetEnergy(
        Pawn pawn,
        JobDef jobDef,
        int targetId,
        out float currentEnergy,
        out float maxEnergy,
        out float fuelEnergy
    )
    {
        currentEnergy = 0f;
        maxEnergy = 0f;
        fuelEnergy = FuelEnergyForJob(jobDef);
        if (pawn == null || targetId <= 0 || fuelEnergy <= 0f)
        {
            return false;
        }

        if (jobDef == Defof_MEXY.MEXY_DroneCarrier_RefillEnergy
            && DroneCarrierUtility.TryFindCarrier(pawn, targetId, out IDroneCarrier carrier)
            && carrier?.State != null)
        {
            if (DroneCarrierUtility.IsPsyfocusPoweredCarrier(carrier))
            {
                return false;
            }

            currentEnergy = carrier.State.currentEnergy;
            maxEnergy = carrier.State.maxEnergy;
            return maxEnergy > 0f;
        }

        if (jobDef == Defof_MEXY.MEXY_TacticalGear_RefillEnergy
            && TacticalGearUtility.TryFindGear(pawn, targetId, out ITacticalGear gear)
            && gear?.State != null)
        {
            currentEnergy = gear.CurrentEnergy;
            maxEnergy = gear.MaxEnergy;
            return maxEnergy > 0f;
        }

        return false;
    }

    private static float FuelEnergyForJob(JobDef jobDef)
    {
        if (jobDef == Defof_MEXY.MEXY_DroneCarrier_RefillEnergy)
        {
            return DroneCarrierFuelEnergy;
        }

        return jobDef == Defof_MEXY.MEXY_TacticalGear_RefillEnergy ? TacticalGearFuelEnergy : 0f;
    }

    private static int MaxAcceptableFuelCount(float currentEnergy, float maxEnergy, float fuelEnergy)
    {
        if (float.IsNaN(maxEnergy)
            || float.IsInfinity(maxEnergy)
            || maxEnergy <= 0f
            || float.IsNaN(fuelEnergy)
            || float.IsInfinity(fuelEnergy)
            || fuelEnergy <= 0f)
        {
            return 0;
        }

        float space = maxEnergy - CleanEnergy(currentEnergy);
        return space >= fuelEnergy
            ? Mathf.FloorToInt(space / fuelEnergy)
            : 0;
    }

    private static bool TryFindUsableFuelStack(Pawn wearer, int maxCount, out Thing fuel, out int count)
    {
        return TryFindUsableFuelStack(wearer, Defof_MEXY.Milira_SunLightFuel, maxCount, out fuel, out count)
            || TryFindUsableFuelStack(wearer, Defof_MEXY.MEXY_StandardMatterUnit, maxCount, out fuel, out count);
    }

    private static bool TryFindUsableFuelStack(Pawn wearer, ThingDef thingDef, int maxCount, out Thing fuel, out int count)
    {
        fuel = null;
        count = 0;
        if (wearer?.Map == null || thingDef == null || maxCount <= 0)
        {
            return false;
        }

        List<Thing> things = wearer.Map.listerThings.ThingsOfDef(thingDef);
        for (int i = 0; i < things.Count; i++)
        {
            Thing thing = things[i];
            if (thing?.Spawned != true
                || thing.stackCount <= 0
                || thing.IsForbidden(wearer)
                || !wearer.CanReserveAndReach(thing, PathEndMode.ClosestTouch, Danger.Some))
            {
                continue;
            }

            fuel = thing;
            count = Mathf.Min(maxCount, thing.stackCount);
            return count > 0;
        }

        return false;
    }

    private static float CleanEnergy(float value) =>
        float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
}

internal sealed class Gizmo_DroneCarrierPanel : Gizmo
{
    private const float CellWidth = 110f;
    private const float CellHeight = 30f;
    private const float CellGapX = 10f;
    private const float CellGapY = 5f;
    private const int FixedColumns = 2;
    private const string ShieldNodeModuleId = "ShieldNodeProjection";
    private static readonly Color ColorPanelBorder = new(51f / 255f, 65f / 255f, 85f / 255f, 0.55f);
    private static readonly Color ColorPanelFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.72f);
    private static readonly Color ColorToolbarFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.55f);
    private static readonly Color ColorBorderHover = new(31f / 255f, 190f / 255f, 214f / 255f, 0.5f);
    private static readonly Color ColorCornerTrim = new(31f / 255f, 190f / 255f, 214f / 255f, 0.6f);
    private static readonly Color ColorHeaderAccent = new(34f / 255f, 211f / 255f, 238f / 255f, 1f);
    private static readonly Color ColorRegularEnergyFill = new(250f / 255f, 204f / 255f, 21f / 255f, 0.72f);
    private static readonly Color ColorPsyfocusEnergyFill = new(34f / 255f, 211f / 255f, 238f / 255f, 0.62f);
    private static readonly Color ColorEmptyBar = new(2f / 255f, 6f / 255f, 23f / 255f, 0.9f);
    private readonly Pawn ownerPawn;
    private readonly List<PanelButton> extensionButtons;

    public Gizmo_DroneCarrierPanel(IDroneCarrier carrier)
    {
        ownerPawn = carrier?.OwnerPawn;
        extensionButtons = BuildExtensionButtons(ownerPawn, carrier);
        Order = -9980f;
    }

    private static float PanelHeight => CellHeight * 2f + CellGapY * 3f;

    public override float GetWidth(float maxWidth)
    {
        int extensionColumns = Mathf.CeilToInt((extensionButtons?.Count ?? 0) / 2f);
        int columns = FixedColumns + extensionColumns;
        return columns * CellWidth + (columns + 1) * CellGapX;
    }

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

        bool pawnReady = ownerPawn?.Map != null && ownerPawn.Spawned;
        DrawButton(
            Cell(panel, 0, 0),
            "MEXY_DroneCarrier_CommandReleaseLabel".Translate().ToString(),
            "MEXY_DroneCarrier_CommandReleaseTooltip".Translate().ToString(),
            pawnReady,
            () => DroneCarrierUtility.OpenReleaseDroneMenu(ownerPawn)
        );
        DrawButton(
            Cell(panel, 1, 0),
            "MEXY_DroneCarrier_CommandRecallLabel".Translate().ToString(),
            "MEXY_DroneCarrier_CommandRecallTooltip".Translate().ToString(),
            pawnReady,
            () => DroneCarrierUtility.OpenRecallDroneMenu(ownerPawn)
        );
        Rect energyCell = Cell(panel, 0, 1);
        int energyColumns = FixedColumns;
        DrawEnergy(new Rect(energyCell.x, energyCell.y, energyColumns * CellWidth + (energyColumns - 1) * CellGapX, CellHeight));

        for (int i = 0; i < extensionButtons.Count; i++)
        {
            PanelButton button = extensionButtons[i];
            int col = FixedColumns + i / 2;
            int row = i % 2;
            DrawButton(Cell(panel, col, row), button.Label, button.Tooltip, button.Enabled, button.Action, button.RightAction, button.RightTooltip);
        }

        Text.WordWrap = oldWordWrap;
        Text.Anchor = oldAnchor;
        Text.Font = oldFont;
        GUI.color = oldColor;
        return new GizmoResult(GizmoState.Clear);
    }

    private void DrawEnergy(Rect rect)
    {
        List<IDroneCarrier> carriers = DroneCarrierUtility.FindCarriers(ownerPawn);
        float regularCurrent = 0f;
        float regularMax = 0f;
        bool hasRegularEnergy = false;
        bool hasPsyfocusEnergy = false;
        for (int i = 0; i < carriers.Count; i++)
        {
            IDroneCarrier c = carriers[i];
            if (c?.State == null)
            {
                continue;
            }

            if (DroneCarrierUtility.IsPsyfocusPoweredCarrier(c))
            {
                hasPsyfocusEnergy = true;
                continue;
            }

            hasRegularEnergy = true;
            regularCurrent += Mathf.Max(0f, c.State.currentEnergy);
            regularMax += Mathf.Max(0f, c.State.maxEnergy);
        }

        Rect inner = rect.ContractedBy(3f);
        float gap = hasRegularEnergy && hasPsyfocusEnergy ? 4f : 0f;
        float splitWidth = (inner.width - gap) / 2f;
        if (hasRegularEnergy)
        {
            Rect regularRect = hasPsyfocusEnergy
                ? new Rect(inner.x, inner.y, splitWidth, inner.height)
                : inner;
            string regularLabel = "MEXY_DroneCarrier_EnergyFuelLabel".Translate(
                regularCurrent.ToString("0"),
                regularMax.ToString("0")
            ).ToString();
            DrawProgressBar(
                regularRect,
                regularMax > 0f ? Mathf.Clamp01(regularCurrent / regularMax) : 0f,
                regularLabel,
                ColorRegularEnergyFill
            );
            TooltipHandler.TipRegion(
                regularRect,
                "MEXY_DroneCarrier_EnergyTooltipFuel".Translate(
                    regularCurrent.ToString("0.##"),
                    regularMax.ToString("0.##")
                )
            );
        }

        if (hasPsyfocusEnergy)
        {
            float psyfocus = Mathf.Clamp01(ownerPawn?.psychicEntropy?.CurrentPsyfocus ?? 0f);
            float psyfocusCurrent = psyfocus * DroneCarrierUtility.PsyfocusEnergyPerFullFocus;
            float psyfocusMax = DroneCarrierUtility.PsyfocusEnergyPerFullFocus;
            Rect psyfocusRect = hasRegularEnergy
                ? new Rect(inner.x + splitWidth + gap, inner.y, splitWidth, inner.height)
                : inner;
            string psyfocusLabel = psyfocusCurrent.ToString("0")
                + "/"
                + psyfocusMax.ToString("0")
                + " ("
                + psyfocus.ToString("P0")
                + ")";
            DrawProgressBar(psyfocusRect, psyfocus, psyfocusLabel, ColorPsyfocusEnergyFill);
            TooltipHandler.TipRegion(
                psyfocusRect,
                "MEXY_DroneCarrier_EnergyTooltipPsyfocus".Translate(
                    psyfocusCurrent.ToString("0.##"),
                    psyfocusMax.ToString("0.##"),
                    psyfocus.ToString("P0")
                )
            );
        }
    }

    private static List<PanelButton> BuildExtensionButtons(Pawn pawn, IDroneCarrier carrier)
    {
        List<PanelButton> buttons = new();
        if (pawn?.Map == null || !pawn.Spawned)
        {
            return buttons;
        }

        if (carrier?.State != null && !DroneCarrierUtility.IsPsyfocusPoweredCarrier(carrier))
        {
            string autoFuelState = (carrier.State.allowAutoFuelRefill ? "MEXY_DroneCarrier_On" : "MEXY_DroneCarrier_Off").Translate().ToString();
            buttons.Add(new PanelButton(
                "MEXY_DroneCarrier_AutoFuelLabel".Translate(autoFuelState).ToString(),
                "MEXY_DroneCarrier_AutoFuelTooltip".Translate(autoFuelState).ToString(),
                () => carrier.State.allowAutoFuelRefill = !carrier.State.allowAutoFuelRefill,
                -100,
                0
            ));
        }

        for (int i = 0; i < DroneCarrierUtility.SupportModuleIds.Length; i++)
        {
            string moduleId = DroneCarrierUtility.SupportModuleIds[i];
            if (!DroneCarrierUtility.HasSupportModuleDrone(pawn, moduleId))
            {
                continue;
            }

            string label = DroneCarrierUtility.ResolveSupportModuleLabel(moduleId);
            buttons.Add(new PanelButton(
                label,
                "MEXY_DroneCarrier_SupportManualTooltip".Translate().ToString(),
                () => DroneCarrierUtility.OpenSupportModuleManualTargetDroneMenu(pawn, moduleId),
                DroneCarrierUtility.ResolveSupportModuleSortOrder(moduleId),
                i,
                rightAction: () => DroneCarrierUtility.OpenSupportModuleAutoTargetMenu(pawn, moduleId),
                rightTooltip: "MEXY_DroneCarrier_SupportAutoTooltip".Translate().ToString()
            ));
        }

        IReadOnlyList<string> autoSeekModuleIds = DroneCarrierUtility.ResolveAutoSeekAttackModuleIds();
        if (autoSeekModuleIds.Count > 0 && DroneCarrierUtility.HasAutoSeekAttackDrone(pawn))
        {
            buttons.Add(new PanelButton(
                "MEXY_DroneCarrier_AutoSeekLabel".Translate().ToString(),
                "MEXY_DroneCarrier_AutoSeekManualTooltip".Translate().ToString(),
                () => DroneCarrierUtility.OpenAutoSeekManualTargetDroneMenu(pawn),
                DroneCarrierUtility.ResolveSupportModuleSortOrder(autoSeekModuleIds[0]),
                DroneCarrierUtility.SupportModuleIds.Length,
                rightAction: () => DroneCarrierUtility.OpenAutoSeekAutoTargetMenu(pawn),
                rightTooltip: "MEXY_DroneCarrier_AutoSeekAutoTooltip".Translate().ToString()
            ));
        }

        int shieldOrder = DefDatabase<DroneExecuteModuleDef>.GetNamedSilentFail(ShieldNodeModuleId)?.editorOrder ?? 10000;
        List<Thing> shieldHubDrones = DemoDronePawnCommandUtility.FindOwnedShieldNodeHubDrones(pawn);
        List<Thing> shieldSubgroupDrones = DemoDronePawnCommandUtility.FindOwnedShieldNodeSubgroupDrones(pawn);
        bool hasShieldHubDrones = shieldHubDrones.Count > 0;
        bool hasShieldSubgroupDrones = shieldSubgroupDrones.Count > 0;

        if (hasShieldHubDrones)
        {
            buttons.Add(new PanelButton(
                "MEXY_DroneCarrier_ShieldNodeLabel".Translate().ToString(),
                "MEXY_DroneCarrier_ShieldNodeTooltip".Translate().ToString(),
                () => DemoDronePawnCommandUtility.OpenJointShieldCreateNodeMenu(pawn),
                shieldOrder,
                0,
                rightAction: () => DemoDronePawnCommandUtility.OpenJointShieldDismissNodeMenu(pawn),
                rightTooltip: "MEXY_DroneCarrier_ShieldNodeDismissTooltip".Translate().ToString()
            ));
        }

        if (hasShieldSubgroupDrones)
        {
            buttons.Add(new PanelButton(
                "MEXY_DroneCarrier_ShieldSupportLabel".Translate().ToString(),
                "MEXY_DroneCarrier_ShieldSupportTooltip".Translate().ToString(),
                () => DemoDronePawnCommandUtility.OpenJointShieldJoinNodeMenu(pawn),
                shieldOrder,
                2,
                rightAction: () => DemoDronePawnCommandUtility.OpenJointShieldLeaveSupportMenu(pawn),
                rightTooltip: "MEXY_DroneCarrier_ShieldSupportLeaveTooltip".Translate().ToString()
            ));

            buttons.Add(new PanelButton(
                "MEXY_DroneCarrier_AutoJoinLabel".Translate().ToString(),
                "MEXY_DroneCarrier_AutoJoinTooltip".Translate().ToString(),
                () => DemoDronePawnCommandUtility.OpenJointShieldAutoJoinMenu(pawn),
                shieldOrder,
                3
            ));
        }

        buttons.Sort((a, b) =>
        {
            int result = a.SortOrder.CompareTo(b.SortOrder);
            if (result != 0)
            {
                return result;
            }

            result = a.LocalOrder.CompareTo(b.LocalOrder);
            return result != 0 ? result : string.Compare(a.Label, b.Label, StringComparison.OrdinalIgnoreCase);
        });
        return buttons;
    }

    private static void DrawButton(Rect rect, string label, string tooltip, bool enabled, Action action, Action rightAction = null, string rightTooltip = null)
    {
        bool active = enabled && (action != null || rightAction != null);
        DrawCodexFrame(
            rect,
            ColorToolbarFill,
            active && Mouse.IsOver(rect) ? ColorBorderHover : ColorPanelBorder,
            active && Mouse.IsOver(rect) ? ColorHeaderAccent : ColorCornerTrim,
            8f,
            2f
        );
        Text.Anchor = TextAnchor.MiddleCenter;
        Text.Font = GameFont.Tiny;
        GUI.color = active ? Color.white : Color.gray;
        Widgets.Label(rect, label);
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.MiddleLeft;

        Event e = Event.current;
        if (active && e.type == EventType.MouseUp && rect.Contains(e.mousePosition))
        {
            if (e.button == 0 && action != null)
            {
                action();
                e.Use();
            }
            else if (e.button == 1 && rightAction != null)
            {
                rightAction();
                e.Use();
            }
        }

        TooltipHandler.TipRegion(
            rect,
            string.IsNullOrWhiteSpace(rightTooltip)
                ? tooltip ?? label
                : (tooltip ?? label) + "\n" + rightTooltip
        );
    }

    private static void DrawProgressBar(Rect rect, float fill, string label, Color fillColor)
    {
        TextAnchor oldAnchor = Text.Anchor;
        GameFont oldFont = Text.Font;
        Color oldColor = GUI.color;
        Rect inner = rect.ContractedBy(1f);
        Widgets.DrawBoxSolid(inner, ColorEmptyBar);
        Widgets.DrawBoxSolid(new Rect(inner.x, inner.y, inner.width * Mathf.Clamp01(fill), inner.height), fillColor);
        Text.Anchor = TextAnchor.MiddleCenter;
        Text.Font = GameFont.Tiny;
        GUI.color = Color.white;
        Widgets.Label(rect, label);
        GUI.color = oldColor;
        Text.Font = oldFont;
        Text.Anchor = oldAnchor;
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

    private sealed class PanelButton
    {
        public readonly string Label;
        public readonly string Tooltip;
        public readonly Action Action;
        public readonly string RightTooltip;
        public readonly Action RightAction;
        public readonly int SortOrder;
        public readonly int LocalOrder;
        public readonly bool Enabled;

        public PanelButton(
            string label,
            string tooltip,
            Action action,
            int sortOrder,
            int localOrder,
            bool enabled = true,
            Action rightAction = null,
            string rightTooltip = null
        )
        {
            Label = label;
            Tooltip = tooltip;
            Action = action;
            RightAction = rightAction;
            RightTooltip = rightTooltip;
            SortOrder = sortOrder;
            LocalOrder = localOrder;
            Enabled = enabled;
        }
    }
}

public class JobDriver_LoadWearableEnergyFuel : JobDriver
{
    private Thing Fuel => job.targetA.Thing;
    private int TargetId => job.maxNumMeleeAttacks;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.targetA, job, 1, job.count, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        if (job.count < 1)
        {
            job.count = 1;
        }

        this.FailOnIncapable(PawnCapacityDefOf.Manipulation);
        this.FailOn(() => pawn.Drafted || pawn.Downed);
        this.FailOnDestroyedOrNull(TargetIndex.A);
        this.FailOn(() => !WearableEnergyRefillUtility.IsEnergyFuel(Fuel?.def));
        this.FailOn(() => !WearableEnergyRefillUtility.HasEnergyTarget(pawn, job.def, TargetId));

        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch)
            .FailOnSomeonePhysicallyInteracting(TargetIndex.A);
        yield return Toils_Haul.StartCarryThing(TargetIndex.A);

        Toil load = Toils_General.Wait(WearableEnergyRefillUtility.RefillWorkTicks);
        load.WithProgressBarToilDelay(TargetIndex.B);
        yield return load;

        yield return Toils_General.Do(delegate
        {
            Thing carried = pawn.carryTracker.CarriedThing;
            if (carried == null || carried.Destroyed || !WearableEnergyRefillUtility.IsEnergyFuel(carried.def))
            {
                return;
            }

            int accepted = WearableEnergyRefillUtility.TryRefillTargetFromFuel(pawn, job.def, TargetId, carried);
            if (accepted > 0 && !carried.Destroyed)
            {
                carried.SplitOff(accepted).Destroy(DestroyMode.Vanish);
            }

            if (pawn.carryTracker.CarriedThing is { Destroyed: false })
            {
                pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _, null);
            }
        });
    }
}

public class Building_ParticleConstructor : Building_WorkTable
{
    public override void ExposeData()
    {
        base.ExposeData();
        if (billStack == null)
        {
            billStack = new BillStack(this);
        }
    }
}

public class Building_MiliraUniversalBench : Building_WorkTable
{
    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
    {
        foreach (FloatMenuOption option in base.GetFloatMenuOptions(selPawn))
        {
            yield return option;
        }

        if (selPawn == null || selPawn.Dead || selPawn.Map != Map)
        {
            yield break;
        }

        yield return new FloatMenuOption("MEXY_DroneCarrier_EditFloatMenu".Translate(), () => DroneCarrierUtility.OpenCarrierFloatMenu(selPawn, this));
        yield return new FloatMenuOption("MEXY_TacticalGear_EditFloatMenu".Translate(), () => TacticalGearUtility.OpenGearFloatMenu(selPawn, this));
    }
}

public class JobDriver_EditDroneCarrier : JobDriver
{
    private Building Station => job.GetTarget(TargetIndex.A).Thing as Building;
    private int CarrierId => job.count;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.GetTarget(TargetIndex.A), job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => Station == null);
        this.FailOn(() => !DroneCarrierUtility.TryFindCarrier(pawn, CarrierId, out _));

        yield return Toils_Goto.GotoCell(TargetIndex.B, PathEndMode.OnCell);

        Toil openEditor = ToilMaker.MakeToil("OpenDroneCarrierEditor");
        openEditor.initAction = delegate
        {
            if (!DroneCarrierUtility.TryFindCarrier(pawn, CarrierId, out IDroneCarrier carrier))
            {
                Messages.Message("MEXY_DroneCarrier_MessageNoLongerAvailable".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }

            Find.WindowStack.Add(new Dialog_DroneBehaviorEditor(pawn, carrier, Station));
        };
        openEditor.defaultCompleteMode = ToilCompleteMode.Instant;
        yield return openEditor;
    }
}
