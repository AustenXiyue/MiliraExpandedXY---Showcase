using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;
using MiliraExpandedXY.Drone.Decision.Tactics;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Xml;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Drone.Demo;

public class Comp_DemoDroneRuntime : ThingComp
{
    private const string BehaviorConfigId = "DemoDrone";
    private const int DefaultBehaviorPollIntervalTicks = 30;
    private const float NonDamageEfficiencyMultiplier = 2.1816f;
    public const int DefaultIdleAutoReturnDelaySeconds = 60;
    private const int IdleAutoReturnCheckIntervalTicks = 30;
    private const string ModuleParamPrefix = "module.";
    private const int SpawnIntroTicks = 30;
    private const string SpawnIntroIdleBehaviorId = "SpawnIntroIdleWander";
    private const int RuntimeTickGateCleanupIntervalTicks = 300;
    private const int ManualModuleTargetEnterTimeoutTicks = 180;
    private const float TransitionBreathPeakRefraction = -0.1f;
    private const string SpawnIntroGravityFleckDefName = "MEXY_TestGravityWell";
    private static readonly int JetFlameRenderQueue = MapMaterialRenderQueues.OrbitalBeam + 2;
    public static readonly int DroneBodyRenderQueue = 2449;
    private int AutoPierceBladeHeadRenderQueue = MapMaterialRenderQueues.OrbitalBeam + 2;
    private const int BodyGlowRenderQueue = 3200;
    private const int SpawnIntroDroneRenderQueue = 8800;
    public const int SpawnIntroDroneGlowRenderQueue = SpawnIntroDroneRenderQueue + 1;
    private const int SpawnIntroGravityRenderQueue = 8901;

    private DroneRuntimeContext context;
    private DroneRuntimeController controller;
    private Thing ownerThing;
    private Dictionary<string, ExecuteModuleInstance> executeModules;
    private List<string> installedExecuteModuleIds;
    private List<ExecuteModuleConfig> installedExecuteModuleConfigs;
    private List<DecisionUnitConfig> decisionUnitConfigs;
    private bool hasManualShieldNodeProjectionDecisionUnit;
    private bool hasAutoShieldNodeProjectionDecisionUnit;
    private bool editorStateInitialized;
    private int nextDecisionUnitOrdinal;
    private JointShieldCommandState jointShieldCommand;
    private int currentJointShieldNodeId;
    private bool currentJointShieldNodeAutoJoined;
    private bool jointShieldAutoJoinEnabled = true;
    private bool legacyJointShieldAutoJoinLocked;
    private float currentComputeConsumption;
    private float currentComputeLoadRatio = 1f;
    private readonly List<Vector3> pathDebugScratch = new();
    private int spawnIntroStartTick = -1;
    private int spawnIntroLockUntilTick = -1;
    private bool spawnIntroUseFormationAnchor;
    private Vector3 spawnIntroIdleAnchorOffset;
    private Material spawnIntroDroneMaterial;
    private Material spawnIntroDroneMaterialSource;
    private Material droneBodyMaterial;
    private Material droneBodyMaterialSource;
    private Material spawnIntroGravityMaterial;
    private Material spawnIntroGravityMaterialSource;
    private Material jetFlameMaterial;
    private string jetFlameMaterialPath;
    private Material autoPierceBladeHeadMaterial;
    private string autoPierceBladeHeadMaterialPath;
    private Material bodyGlowMaterial;
    private string bodyGlowMaterialPath;
    private int bodyGlowMaterialRenderQueue;
    private MaterialPropertyBlock bodyGlowPropertyBlock;
    private Mesh jetMainMesh;
    private Mesh jetRcsMesh;
    private Mesh autoPierceBladeHeadMesh;
    private Vector2 jetMainMeshSize;
    private Vector2 jetRcsMeshSize;
    private Vector2 autoPierceBladeHeadMeshSize;
    private MaterialPropertyBlock jetFlamePropertyBlock;
    private MaterialPropertyBlock autoPierceBladeHeadPropertyBlock;
    private DroneJetTrailRenderer jetMainTrailRenderer;
    private float jetMainVisualPower;
    private float jetRcsRightFrontVisualPower;
    private float jetRcsLeftFrontVisualPower;
    private float jetRcsRightRearVisualPower;
    private float jetRcsLeftRearVisualPower;
    private float autoPierceBladeHeadTargetAlpha;
    private float autoPierceBladeHeadVisualAlpha;
    private Vector2 jetMainCurrentSize;
    private Vector2 jetRcsCurrentSize;
    private Vector3 jetMainCurrentNozzleOffset;
    private Vector3 jetRcsRightFrontCurrentNozzleOffset;
    private Vector3 jetRcsLeftFrontCurrentNozzleOffset;
    private Vector3 jetRcsRightRearCurrentNozzleOffset;
    private Vector3 jetRcsLeftRearCurrentNozzleOffset;
    private float jetMainCurrentMaxLengthMultiplier;
    private float jetMainCurrentMaxWidthMultiplier;
    private float jetRcsCurrentMaxLengthMultiplier;
    private float jetRcsCurrentMaxWidthMultiplier;
    private MaterialPropertyBlock spawnIntroDronePropertyBlock;
    private MaterialPropertyBlock spawnIntroPropertyBlock;
    private bool autoReleaseOnDrafted = true;
    private bool draftedAutoReturnEnabled = true;
    private int draftedIdleAutoReturnDelaySeconds = DefaultIdleAutoReturnDelaySeconds;
    private bool undraftedAutoReturnEnabled;
    private int undraftedIdleAutoReturnDelaySeconds = DefaultIdleAutoReturnDelaySeconds;
    private int nextIdleAutoReturnCheckTick;
    private int idleWanderPollStreak;
    private bool returnHomeRequested;
    private int returnHomeCarrierId = -1;
    private bool returnHomeForced;
    private bool returnHomeActive;
    private bool returnHomeActiveForced;
    private bool returnHomeHasAnchorOffset;
    private Vector3 returnHomeAnchorOffset;
    private int returnHomeDespawnStartTick = -1;
    private Dictionary<string, int> runtimeTickGates;
    private List<string> autoTargetDisabledModuleIds;
    private DroneManualModuleTargetCommand manualModuleTargetCommand;
    private int nextRuntimeTickGateCleanupTick;
    private bool observedFormationTacticInitialized;
    private string lastObservedFormationTacticId;

    public Thing OwnerThing => ownerThing;
    public DroneRuntimeContext RuntimeContext
    {
        get
        {
            EnsureRuntime();
            return context;
        }
    }
    public IReadOnlyList<string> InstalledExecuteModuleIds => installedExecuteModuleIds ?? (IReadOnlyList<string>)Array.Empty<string>();
    public IReadOnlyList<DecisionUnitConfig> DecisionUnitConfigs => decisionUnitConfigs ?? (IReadOnlyList<DecisionUnitConfig>)Array.Empty<DecisionUnitConfig>();
    public float CurrentComputeConsumption => currentComputeConsumption;
    public float CurrentComputeLoadRatio => currentComputeLoadRatio;
    public float CombatEfficiency => Mathf.Max(0f, Props.combatEfficiency);
    public float NonDamageEfficiency => ResolveNonDamageEfficiency(CombatEfficiency);
    public float UpgradePowerCostMultiplier => Mathf.Max(0f, Props.upgradePowerCostMultiplier);
    public float EnergyConsumptionMultiplier => Mathf.Max(0f, Props.energyConsumptionMultiplier);
    public int ExecuteModuleOptimizationSlots => Mathf.Max(0, Props.executeModuleOptimizationSlots);
    public int DecisionOptimizationSlots => Mathf.Max(0, Props.decisionOptimizationSlots);
    public int UsedExecuteModuleOptimizationSlots
    {
        get
        {
            int count = 0;
            if (installedExecuteModuleIds == null)
            {
                return count;
            }

            for (int i = 0; i < installedExecuteModuleIds.Count; i++)
            {
                if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(installedExecuteModuleIds[i]))
                {
                    count++;
                }
            }

            return count;
        }
    }
    public int UsedDecisionOptimizationSlots
    {
        get
        {
            int count = 0;
            if (decisionUnitConfigs == null)
            {
                return count;
            }

            for (int i = 0; i < decisionUnitConfigs.Count; i++)
            {
                if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(decisionUnitConfigs[i]))
                {
                    count++;
                }
            }

            return count;
        }
    }
    public JointShieldCommandState JointShieldCommand => jointShieldCommand ??= new JointShieldCommandState();
    public int CurrentJointShieldNodeId => currentJointShieldNodeId;
    public bool CurrentJointShieldNodeAutoJoined => currentJointShieldNodeAutoJoined;
    public bool JointShieldAutoJoinEnabled => jointShieldAutoJoinEnabled;
    public DecisionUnitSpec CurrentDecisionUnit => controller?.CurrentDecisionUnit;
    public Pawn CurrentWeaponTargetForOccupancy
    {
        get
        {
            if (context == null || controller?.CurrentAction == null)
            {
                return null;
            }

            Pawn target = controller.CurrentAction.PeekDemoProjectileTarget(context);
            return context.IsPawnAttackable(target) ? target : null;
        }
    }
    public float CurrentTargetOccupancyCost
    {
        get
        {
            DecisionUnitSpec current = controller?.CurrentDecisionUnit;
            if (current == null || CurrentWeaponTargetForOccupancy == null)
            {
                return 0f;
            }

            return DroneTargetOccupancyUtility.ResolveCost(ResolveExecuteModule(current));
        }
    }
    public bool AutoReleaseOnDrafted => autoReleaseOnDrafted;
    public bool DraftedAutoReturnEnabled => draftedAutoReturnEnabled;
    public int DraftedIdleAutoReturnDelaySeconds => Mathf.Max(1, draftedIdleAutoReturnDelaySeconds);
    public bool UndraftedAutoReturnEnabled => undraftedAutoReturnEnabled;
    public int UndraftedIdleAutoReturnDelaySeconds => Mathf.Max(1, undraftedIdleAutoReturnDelaySeconds);
    public bool HasPendingReturnHomeRequest => returnHomeRequested;
    public bool IsReturnHomeActive => returnHomeActive;
    public bool IsSpawnIntroActive => parent?.Spawned == true
        && spawnIntroStartTick >= 0
        && (Find.TickManager?.TicksGame ?? 0) < spawnIntroStartTick + SpawnIntroTicks;
    public bool IsReturnHomeDespawnActive => parent?.Spawned == true
        && returnHomeDespawnStartTick >= 0
        && (Find.TickManager?.TicksGame ?? 0) < returnHomeDespawnStartTick + SpawnIntroTicks;

    public static float ResolveNonDamageEfficiency(float combatEfficiency) =>
        Mathf.Max(0f, combatEfficiency) * NonDamageEfficiencyMultiplier;

    public Material GetDroneBodyMaterial(Material baseDroneMaterial)
    {
        if (baseDroneMaterial == null)
        {
            return null;
        }

        if (droneBodyMaterial == null || droneBodyMaterialSource != baseDroneMaterial)
        {
            droneBodyMaterialSource = baseDroneMaterial;
            droneBodyMaterial = new Material(baseDroneMaterial)
            {
                renderQueue = DroneBodyRenderQueue
            };
        }

        return droneBodyMaterial;
    }

    public bool IsRuntimeTickGateActive(string key, int nowTick)
    {
        if (string.IsNullOrWhiteSpace(key) || runtimeTickGates == null)
        {
            return false;
        }

        if (!runtimeTickGates.TryGetValue(key, out int untilTick))
        {
            return false;
        }

        if (nowTick < untilTick)
        {
            return true;
        }

        runtimeTickGates.Remove(key);
        return false;
    }

    public int GetRuntimeTickGateUntil(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || runtimeTickGates == null)
        {
            return 0;
        }

        return runtimeTickGates.TryGetValue(key, out int untilTick) ? untilTick : 0;
    }

    public void SetRuntimeTickGateUntil(string key, int untilTick)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        int now = Find.TickManager?.TicksGame ?? 0;
        if (untilTick <= now)
        {
            ClearRuntimeTickGate(key);
            return;
        }

        runtimeTickGates ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (!runtimeTickGates.TryGetValue(key, out int existingUntil) || untilTick > existingUntil)
        {
            runtimeTickGates[key] = untilTick;
        }
    }

    public void ClearRuntimeTickGate(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || runtimeTickGates == null)
        {
            return;
        }

        runtimeTickGates.Remove(key);
    }

    private void CleanupExpiredRuntimeTickGates(int nowTick)
    {
        if (runtimeTickGates == null || runtimeTickGates.Count == 0)
        {
            return;
        }

        List<string> expiredKeys = null;
        foreach (KeyValuePair<string, int> gate in runtimeTickGates)
        {
            if (string.IsNullOrWhiteSpace(gate.Key) || gate.Value <= nowTick)
            {
                expiredKeys ??= new List<string>();
                expiredKeys.Add(gate.Key);
            }
        }

        if (expiredKeys == null)
        {
            return;
        }

        for (int i = 0; i < expiredKeys.Count; i++)
        {
            runtimeTickGates.Remove(expiredKeys[i]);
        }
    }

    private void CleanupManualModuleTarget(int nowTick)
    {
        if (manualModuleTargetCommand == null)
        {
            return;
        }

        if (!manualModuleTargetCommand.TargetUsableFor(parent?.Map)
            || !manualModuleTargetCommand.entered && nowTick > manualModuleTargetCommand.expireTick)
        {
            manualModuleTargetCommand = null;
            context?.RequestBehaviorPollNow();
        }
    }

    public void OverrideFlightProfile(FlightKinematicsProfile profile)
    {
        context?.Movement?.SetFlightProfile(profile);
    }

    public void RebuildBehaviorConfig()
    {
        EnsureRuntime();
        RebuildExecuteModules();
        controller?.ConfigureDecisionUnits(
            BehaviorConfigId,
            DefaultBehaviorPollIntervalTicks,
            BuildRuntimeDecisionUnitSpecs()
        );
        EnsureSpawnIntroIdleActionIfNeeded();
    }

    public ExecuteModuleInstance ResolveExecuteModule(string executeModuleId)
    {
        EnsureRuntime();
        executeModules ??= new Dictionary<string, ExecuteModuleInstance>(StringComparer.OrdinalIgnoreCase);
        string key = NormalizeExecuteModuleId(executeModuleId);
        if (!executeModules.TryGetValue(key, out ExecuteModuleInstance module))
        {
            module = ExecuteModuleRegistry.CreateInstance(parent, ResolveExecuteModuleConfig(key).Clone());
            executeModules[key] = module;
        }

        return module;
    }

    public ExecuteModuleInstance ResolveExecuteModule(DecisionUnitSpec spec)
    {
        if (spec == null)
        {
            return ResolveExecuteModule((string)null);
        }

        EnsureRuntime();
        executeModules ??= new Dictionary<string, ExecuteModuleInstance>(StringComparer.OrdinalIgnoreCase);
        string key = ResolveDecisionExecuteModuleInstanceKey(spec);
        if (!executeModules.TryGetValue(key, out ExecuteModuleInstance module))
        {
            module = ExecuteModuleRegistry.CreateInstance(parent, BuildExecuteModuleConfigForSpec(spec));
            executeModules[key] = module;
        }

        return module;
    }

    public ExecuteModuleConfig ResolveExecuteModuleConfig(string executeModuleId)
    {
        EnsureEditorStateInitialized();
        return GetOrCreateInstalledExecuteModuleConfig(executeModuleId);
    }

    public CompProperties_DemoDroneRuntime Props => (CompProperties_DemoDroneRuntime)props;
    public List<ExecuteModuleConfig> AvailableExecuteModuleConfigs => DroneExecuteModuleDefLookup.BuildAllConfigs();

    public DroneEditorConfigSnapshot CreateEditorConfigSnapshot()
    {
        EnsureEditorStateInitialized();
        return new DroneEditorConfigSnapshot(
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
    }

    public void ApplyEditorConfigSnapshot(DroneEditorConfigSnapshot snapshot)
    {
        if (snapshot == null)
        {
            return;
        }

        DroneEditorConfigSnapshot cloned = snapshot.Clone();
        installedExecuteModuleIds = cloned.InstalledExecuteModuleIds;
        installedExecuteModuleConfigs = cloned.InstalledExecuteModuleConfigs;
        decisionUnitConfigs = cloned.DecisionUnitConfigs;
        nextDecisionUnitOrdinal = cloned.NextDecisionUnitOrdinal;
        autoReleaseOnDrafted = cloned.AutoReleaseOnDrafted;
        draftedAutoReturnEnabled = cloned.DraftedAutoReturnEnabled;
        draftedIdleAutoReturnDelaySeconds = Mathf.Max(1, cloned.DraftedIdleAutoReturnDelaySeconds);
        undraftedAutoReturnEnabled = cloned.UndraftedAutoReturnEnabled;
        undraftedIdleAutoReturnDelaySeconds = Mathf.Max(1, cloned.UndraftedIdleAutoReturnDelaySeconds);
        autoTargetDisabledModuleIds = cloned.AutoTargetDisabledModuleIds == null
            ? new List<string>()
            : new List<string>(cloned.AutoTargetDisabledModuleIds);
        manualModuleTargetCommand = null;
        EnsureNoneExecuteModuleInstalledIfNeeded();
        EnsureExecuteModuleConfigsInitialized();
        AssignRuntimeDecisionUnitIds();
        SortDecisionUnitConfigs();
        editorStateInitialized = true;
        RebuildBehaviorConfig();
    }

    public static DroneEditorConfigSnapshot CreateDefaultEditorConfigSnapshot(CompProperties_DemoDroneRuntime props)
    {
        List<string> moduleIds = new();
        List<ExecuteModuleConfig> moduleConfigs = new();
        List<DecisionUnitConfig> decisionConfigs = new();

        if (props != null)
        {
            List<string> defaultModuleIds = props.ResolveDefaultInstalledExecuteModuleIds();
            for (int i = 0; i < defaultModuleIds.Count; i++)
            {
                string id = NormalizeExecuteModuleId(defaultModuleIds[i]);
                if (!ContainsModuleId(moduleIds, id))
                {
                    moduleIds.Add(id);
                }
            }

            List<DecisionUnitConfig> defaults = props.ResolveDecisionUnitConfigs();
            for (int i = 0; i < defaults.Count; i++)
            {
                DecisionUnitConfig cloned = defaults[i]?.Clone();
                if (cloned == null)
                {
                    continue;
                }

                decisionConfigs.Add(cloned);
                string executeModuleId = NormalizeExecuteModuleId(cloned.primaryExecuteModuleId);
                if (!ContainsModuleId(moduleIds, executeModuleId))
                {
                    moduleIds.Add(executeModuleId);
                }
            }
        }

        if (!ContainsModuleId(moduleIds, "None"))
        {
            moduleIds.Add("None");
        }

        for (int i = 0; i < moduleIds.Count; i++)
        {
            moduleIds[i] = NormalizeExecuteModuleId(moduleIds[i]);
            moduleConfigs.Add(ExecuteModuleRegistry.CreateDefaultConfig(moduleIds[i]));
        }

        DroneEditorConfigSnapshot snapshot = new(
            moduleIds,
            moduleConfigs,
            decisionConfigs,
            decisionConfigs.Count,
            autoReleaseOnDrafted: true,
            draftedAutoReturnEnabled: true,
            draftedIdleAutoReturnDelaySeconds: DefaultIdleAutoReturnDelaySeconds,
            undraftedAutoReturnEnabled: false,
            undraftedIdleAutoReturnDelaySeconds: DefaultIdleAutoReturnDelaySeconds
        );
        snapshot.SortDecisionUnitConfigs();
        return snapshot;
    }

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        EnsureRuntime();
        parent?.Map?.GetComponent<MapComponent_DemoDroneRuntimeCache>()?.Register(this);
    }

    public override void PostDestroy(DestroyMode mode, Map previousMap)
    {
        previousMap?.GetComponent<MapComponent_DemoDroneRuntimeCache>()?.Unregister(this);
        base.PostDestroy(mode, previousMap);
        if (ownerThing is Pawn ownerPawn)
        {
            OwnerFormationUtility.NotifyMembershipChanged(ownerPawn);
        }
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_References.Look(ref ownerThing, "mexyDemoDroneOwnerThing");
        Scribe_Collections.Look(ref installedExecuteModuleIds, "mexyInstalledExecuteModuleIds", LookMode.Value);
        Scribe_Collections.Look(ref installedExecuteModuleConfigs, "mexyInstalledExecuteModuleConfigs", LookMode.Deep);
        Scribe_Collections.Look(ref decisionUnitConfigs, "mexyDecisionUnitConfigs", LookMode.Deep);
        Scribe_Values.Look(ref nextDecisionUnitOrdinal, "mexyNextDecisionUnitOrdinal");
        Scribe_Deep.Look(ref jointShieldCommand, "mexyJointShieldCommand");
        Scribe_Values.Look(ref currentJointShieldNodeId, "mexyCurrentJointShieldNodeId", 0);
        Scribe_Values.Look(ref currentJointShieldNodeAutoJoined, "mexyCurrentJointShieldNodeAutoJoined", false);
        Scribe_Values.Look(ref jointShieldAutoJoinEnabled, "mexyJointShieldAutoJoinEnabled", true);
        Scribe_Values.Look(ref legacyJointShieldAutoJoinLocked, "mexyJointShieldAutoJoinLocked", false);
        Scribe_Values.Look(ref autoReleaseOnDrafted, "mexyAutoReleaseOnDrafted", true);
        Scribe_Values.Look(ref draftedAutoReturnEnabled, "mexyDraftedAutoReturnEnabled", true);
        Scribe_Values.Look(ref draftedIdleAutoReturnDelaySeconds, "mexyDraftedIdleAutoReturnDelaySeconds", DefaultIdleAutoReturnDelaySeconds);
        Scribe_Values.Look(ref undraftedAutoReturnEnabled, "mexyUndraftedAutoReturnEnabled", false);
        Scribe_Values.Look(ref undraftedIdleAutoReturnDelaySeconds, "mexyUndraftedIdleAutoReturnDelaySeconds", DefaultIdleAutoReturnDelaySeconds);
        Scribe_Collections.Look(ref runtimeTickGates, "mexyRuntimeTickGates", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref autoTargetDisabledModuleIds, "mexyAutoTargetDisabledModuleIds", LookMode.Value);
        Scribe_Deep.Look(ref manualModuleTargetCommand, "mexyManualModuleTargetCommand");

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            jointShieldCommand ??= new JointShieldCommandState();
            autoTargetDisabledModuleIds ??= new List<string>();
            if (legacyJointShieldAutoJoinLocked)
            {
                jointShieldAutoJoinEnabled = false;
                legacyJointShieldAutoJoinLocked = false;
            }
            draftedIdleAutoReturnDelaySeconds = Mathf.Max(1, draftedIdleAutoReturnDelaySeconds);
            undraftedIdleAutoReturnDelaySeconds = Mathf.Max(1, undraftedIdleAutoReturnDelaySeconds);
            CleanupExpiredRuntimeTickGates(Find.TickManager?.TicksGame ?? 0);
            if (manualModuleTargetCommand != null)
            {
                manualModuleTargetCommand.entered = false;
                manualModuleTargetCommand.expireTick = (Find.TickManager?.TicksGame ?? 0) + ManualModuleTargetEnterTimeoutTicks;
            }
            CleanupManualModuleTarget(Find.TickManager?.TicksGame ?? 0);
            EnsureEditorStateInitialized();
        }
    }

    public override void CompTick()
    {
        base.CompTick();
        if (parent == null || parent.Destroyed || !parent.Spawned || parent.Map == null)
        {
            return;
        }

        EnsureRuntime();
        int now = Find.TickManager?.TicksGame ?? 0;
        if (now >= nextRuntimeTickGateCleanupTick)
        {
            CleanupExpiredRuntimeTickGates(now);
            nextRuntimeTickGateCleanupTick = now + RuntimeTickGateCleanupIntervalTicks;
        }
        CleanupManualModuleTarget(now);

        if (spawnIntroLockUntilTick >= 0 && now >= spawnIntroLockUntilTick)
        {
            if (string.Equals(controller?.CurrentDecisionUnit?.BehaviorId, SpawnIntroIdleBehaviorId, StringComparison.OrdinalIgnoreCase))
            {
                controller.ForceStopCurrentAction(interrupted: false);
            }

            spawnIntroStartTick = -1;
            spawnIntroLockUntilTick = -1;
            spawnIntroUseFormationAnchor = false;
        }

        TickReturnHomeTriggers();
        if (parent == null || parent.Destroyed)
        {
            return;
        }

        controller.Tick();
        NotifyFormationTacticChangedIfNeeded();
        RefreshComputeStats();

        var movement = context.Movement;
        movement.StepVisualFlight();
        SyncDroneThingPositionToVisualDrawPos();
        float jetIdlePower = Mathf.Max(0.0001f, Props.jetFlameMinDrawPower);
        bool jetStateActive =
            jetMainVisualPower > jetIdlePower
            || jetRcsRightFrontVisualPower > jetIdlePower
            || jetRcsLeftFrontVisualPower > jetIdlePower
            || jetRcsRightRearVisualPower > jetIdlePower
            || jetRcsLeftRearVisualPower > jetIdlePower
            || jetMainTrailRenderer?.HasActiveTrail == true;
        float jetMinAccel = Mathf.Max(0f, Props.jetMinAccelPerTick);
        bool jetMotionActive =
            movement.IsMoving
            || movement.LastUnifiedAccel > jetMinAccel
            || movement.LastBrakeTerm > 0f
            || movement.LastBrakingApplied
            || movement.DirectionalEntryActive;
        bool jetConfigUsable = Props.jetFlamesEnabled && !string.IsNullOrWhiteSpace(Props.jetFlameTexPath);
        if ((jetConfigUsable && (jetMotionActive || jetStateActive))
            || (!jetConfigUsable && jetStateActive))
        {
            TickJetVisuals(now);
        }

        bool bladeStateActive = autoPierceBladeHeadTargetAlpha > 0.003f || autoPierceBladeHeadVisualAlpha > 0.003f;
        if (bladeStateActive
            || !Props.autoPierceBladeHeadEnabled
            && (autoPierceBladeHeadTargetAlpha != 0f || autoPierceBladeHeadVisualAlpha != 0f))
        {
            TickAutoPierceBladeHeadVisuals();
        }

        TickWeaponPhaseFromAction();
    }

    public void DrawPathWaypointDebugOverlay()
    {
        if (!Prefs.DevMode || !DronePathWaypointDebug.ShowPathMarkers || parent?.Map == null)
        {
            return;
        }

        EnsureRuntime();
        if (context?.Movement == null)
        {
            return;
        }

        context.Movement.CollectActivePathWorldPositions(pathDebugScratch);
        if (pathDebugScratch.Count == 0)
        {
            return;
        }

        int idx = context.Movement.HasActivePathPlan ? context.Movement.ActivePathIndex : -1;
        Vector3? predictiveStart = null;
        float predictiveStartYaw = 0f;
        if (context.Movement.TryGetPredictiveBrakeStartWorldPosition(out Vector3 p, out float yaw))
        {
            predictiveStart = p;
            predictiveStartYaw = yaw;
        }

        DronePathWaypointDebug.DrawWorldMarkers(pathDebugScratch, idx, predictiveStart, predictiveStartYaw);
    }

    public void DrawExecuteModuleOverlays()
    {
        DecisionUnitSpec currentDecisionUnit = controller?.CurrentDecisionUnit;
        string executeModuleId = currentDecisionUnit?.PrimaryExecuteModuleId;
        if (string.IsNullOrWhiteSpace(executeModuleId) || parent?.Map == null)
        {
            return;
        }

        EnsureRuntime();
        ExecuteModuleInstance executeModule = ResolveExecuteModule(currentDecisionUnit);
        if (executeModule?.Module is IDrawableExecuteModule drawable)
        {
            drawable.DrawExecutionOverlay(context);
        }
    }

    private void TickJetVisuals(int now)
    {
        if (!Props.jetFlamesEnabled || context?.Movement == null || string.IsNullOrWhiteSpace(Props.jetFlameTexPath))
        {
            jetMainVisualPower = 0f;
            jetRcsRightFrontVisualPower = 0f;
            jetRcsLeftFrontVisualPower = 0f;
            jetRcsRightRearVisualPower = 0f;
            jetRcsLeftRearVisualPower = 0f;
            jetMainTrailRenderer?.Clear();
            return;
        }

        const float ticksPerSecond = 60f;
        var movement = context.Movement;
        float yaw = movement.GetCurrentYaw();
        float speedCs = movement.VisualSpeed * ticksPerSecond;
        float directionalAccel = Mathf.Max(0f, movement.LastResolvedDirectionalAccelCellsPerSecondSq);
        float directionalDrag = Mathf.Max(0f, movement.LastResolvedDirectionalDragLinear);
        bool piercingRun = string.Equals(movement.LastResolvedSegmentProfileId, "PiercingRun", StringComparison.OrdinalIgnoreCase);
        bool directionalHandoffSlowdown = string.Equals(
            movement.LastDirectionalSpeedConstraintSource,
            "DirectionalToOmniHandoff",
            StringComparison.OrdinalIgnoreCase
        );
        bool mainActive =
            movement.CurrentMobilityMode == DroneMobilityMode.Directional
            && !movement.DirectionalEntryActive
            && !movement.LastBrakingApplied
            && !directionalHandoffSlowdown
            && movement.LastDirectionalAngleToTargetDeg <= Mathf.Max(0f, Props.jetMainMaxAngleErrorDeg)
            && (
                movement.LastUnifiedAccel > Mathf.Max(0f, Props.jetMinAccelPerTick)
                || speedCs * directionalDrag > Mathf.Max(0f, Props.jetMinAccelPerTick) * ticksPerSecond
            );

        bool directionalBraking =
            movement.CurrentMobilityMode == DroneMobilityMode.Directional
            && (
                movement.LastBrakingApplied
                || (movement.DirectionalEntryActive && movement.LastBrakeTerm > 0f && movement.VisualSpeed > 0.0001f)
            );

        Vector2 bodyDrawSize = parent.Graphic?.drawSize ?? Vector2.one;
        float refSize = Mathf.Max(0.01f, Props.jetFlameBodyReferenceSize);
        float scaleX = bodyDrawSize.x / refSize;
        float scaleZ = bodyDrawSize.y / refSize;
        float scaleAvg = Mathf.Max(0.01f, (Mathf.Abs(scaleX) + Mathf.Abs(scaleZ)) * 0.5f);
        Vector3 pivotScale = new(scaleX, 1f, scaleZ);
        float accelReference = Mathf.Max(0.01f, Props.jetMainAccelReferenceCellsPerSecondSq);
        float mainAccelReference = piercingRun
            ? Mathf.Max(accelReference, Props.jetMainPierceAccelReferenceCellsPerSecondSq)
            : accelReference;
        float positiveAccelCs = Mathf.Max(0f, movement.LastSpeedDelta) * ticksPerSecond;
        float speedLoad01 = Mathf.Clamp01(speedCs / Mathf.Max(0.01f, Props.jetMainSpeedReferenceCellsPerSecond));
        float accelDemand01 = Mathf.Clamp01((positiveAccelCs + speedCs * directionalDrag) / mainAccelReference);
        float thrustPotential01 = Mathf.Clamp01(directionalAccel / mainAccelReference);
        float mainPower = mainActive
            ? Mathf.Clamp01((speedLoad01 * 0.55f + accelDemand01 * 0.45f) * Mathf.Lerp(0.75f, 1.25f, thrustPotential01))
            : 0f;
        float pierceVisualMul = piercingRun ? Mathf.Max(1f, Props.jetPierceVisualMultiplier) : 1f;

        float slowdownCs = Mathf.Max(0f, -movement.LastSpeedDelta) * ticksPerSecond;
        float brakeSpeedReference = Mathf.Max(0.01f, Props.jetRcsBrakeSpeedReferenceCellsPerSecond);
        float decelReference = Mathf.Max(0.01f, Props.jetRcsDecelReferenceCellsPerSecondSq);
        float brakeSpeed01 = Mathf.Clamp01(speedCs / brakeSpeedReference);
        float actualSlowdown01 = Mathf.Clamp01(slowdownCs / brakeSpeedReference);
        float decelPotential01 = Mathf.Clamp01(Mathf.Max(0f, movement.LastResolvedDirectionalDecelCellsPerSecondSq) / decelReference);
        float rcsBrakePower = directionalBraking
            ? Mathf.Clamp01((brakeSpeed01 * 0.65f + actualSlowdown01 * 0.35f) * Mathf.Lerp(0.7f, 1.25f, decelPotential01))
            : 0f;
        float omniRcsPowerMultiplier = Mathf.Max(0f, movement.LastResolvedJetRcsOmniPowerMultiplier);
        float rcsRightFrontTargetPower = directionalBraking ? rcsBrakePower : 0f;
        float rcsLeftFrontTargetPower = directionalBraking ? rcsBrakePower : 0f;
        float rcsRightRearTargetPower = 0f;
        float rcsLeftRearTargetPower = 0f;
        float actualYawDelta = movement.LastYawDeltaAppliedDeg;
        float turnThreshold = Mathf.Max(0f, Props.jetRcsTurnAngleThresholdDeg);
        float omniTurnMaxSpeed = Props.jetRcsOmniTurnMaxSpeedCellsPerSecond;
        bool turnSpeedOk =
            movement.CurrentMobilityMode != DroneMobilityMode.Omni
            || omniTurnMaxSpeed <= 0f
            || speedCs <= omniTurnMaxSpeed;
        if (Mathf.Abs(actualYawDelta) > turnThreshold && turnSpeedOk)
        {
            float turnPowerMultiplier = movement.CurrentMobilityMode == DroneMobilityMode.Omni ? omniRcsPowerMultiplier : 1f;
            float turnRcsPower = Mathf.Clamp01(0.7f * turnPowerMultiplier);
            if (actualYawDelta < 0f)
            {
                rcsRightFrontTargetPower = Mathf.Max(rcsRightFrontTargetPower, turnRcsPower);
                rcsLeftRearTargetPower = Mathf.Max(rcsLeftRearTargetPower, turnRcsPower);
            }
            else
            {
                rcsLeftFrontTargetPower = Mathf.Max(rcsLeftFrontTargetPower, turnRcsPower);
                rcsRightRearTargetPower = Mathf.Max(rcsRightRearTargetPower, turnRcsPower);
            }
        }

        if (movement.CurrentMobilityMode == DroneMobilityMode.Omni)
        {
            Vector3 localVelocity = Quaternion.Euler(0f, -yaw, 0f) * movement.Velocity;
            Vector3 localVelocityDelta = Quaternion.Euler(0f, -yaw, 0f) * movement.LastVelocityDelta;
            float omniMoveReference = Mathf.Max(0.01f, Props.jetRcsOmniMoveAccelReferenceCellsPerSecondSq);
            float omniMoveSpeedReference = Mathf.Max(0.01f, Props.jetRcsOmniMoveSpeedReferenceCellsPerSecond);
            float omniMoveSustainWeight = Mathf.Max(0f, Props.jetRcsOmniMoveSustainPowerWeight);
            float omniMoveMinAccel = Mathf.Max(0f, Props.jetMinAccelPerTick) * ticksPerSecond * ticksPerSecond;
            float omniMoveMinSpeed = Mathf.Max(0.01f, Props.jetFlameMinDrawPower) * omniMoveSpeedReference;
            float localAccelX = localVelocityDelta.x * ticksPerSecond * ticksPerSecond;
            float localAccelZ = localVelocityDelta.z * ticksPerSecond * ticksPerSecond;
            float localSpeedX = localVelocity.x * ticksPerSecond;
            float localSpeedZ = localVelocity.z * ticksPerSecond;
            float lateralPower = Mathf.Clamp01(
                (Mathf.Abs(localAccelX) / omniMoveReference + Mathf.Abs(localSpeedX) / omniMoveSpeedReference * omniMoveSustainWeight)
                    * omniRcsPowerMultiplier
            );
            float longitudinalPower = Mathf.Clamp01(
                (Mathf.Abs(localAccelZ) / omniMoveReference + Mathf.Abs(localSpeedZ) / omniMoveSpeedReference * omniMoveSustainWeight)
                    * omniRcsPowerMultiplier
            );

            bool longitudinalNegative = Mathf.Abs(localSpeedZ) > omniMoveMinSpeed
                ? localSpeedZ < 0f
                : localAccelZ < -omniMoveMinAccel;
            bool longitudinalPositive = Mathf.Abs(localSpeedZ) > omniMoveMinSpeed
                ? localSpeedZ > 0f
                : localAccelZ > omniMoveMinAccel;
            bool lateralPositive = Mathf.Abs(localSpeedX) > omniMoveMinSpeed
                ? localSpeedX > 0f
                : localAccelX > omniMoveMinAccel;
            bool lateralNegative = Mathf.Abs(localSpeedX) > omniMoveMinSpeed
                ? localSpeedX < 0f
                : localAccelX < -omniMoveMinAccel;

            if (longitudinalNegative)
            {
                rcsRightFrontTargetPower = Mathf.Max(rcsRightFrontTargetPower, longitudinalPower);
                rcsLeftFrontTargetPower = Mathf.Max(rcsLeftFrontTargetPower, longitudinalPower);
            }
            else if (longitudinalPositive)
            {
                rcsRightRearTargetPower = Mathf.Max(rcsRightRearTargetPower, longitudinalPower);
                rcsLeftRearTargetPower = Mathf.Max(rcsLeftRearTargetPower, longitudinalPower);
            }

            if (lateralPositive)
            {
                rcsLeftFrontTargetPower = Mathf.Max(rcsLeftFrontTargetPower, lateralPower);
                rcsLeftRearTargetPower = Mathf.Max(rcsLeftRearTargetPower, lateralPower);
            }
            else if (lateralNegative)
            {
                rcsRightFrontTargetPower = Mathf.Max(rcsRightFrontTargetPower, lateralPower);
                rcsRightRearTargetPower = Mathf.Max(rcsRightRearTargetPower, lateralPower);
            }
        }

        if (movement.LastResolvedSuppressRcsJets)
        {
            rcsRightFrontTargetPower = 0f;
            rcsLeftFrontTargetPower = 0f;
            rcsRightRearTargetPower = 0f;
            rcsLeftRearTargetPower = 0f;
            jetRcsRightFrontVisualPower = 0f;
            jetRcsLeftFrontVisualPower = 0f;
            jetRcsRightRearVisualPower = 0f;
            jetRcsLeftRearVisualPower = 0f;
        }

        float responseDt = 1f / ticksPerSecond;
        float mainGrowResponse = 1f - Mathf.Exp(-movement.LastResolvedJetMainGrowResponsePerSecond * responseDt);
        float mainShrinkResponse = 1f - Mathf.Exp(-movement.LastResolvedJetMainShrinkResponsePerSecond * responseDt);
        float rcsGrowResponse = 1f - Mathf.Exp(-movement.LastResolvedJetRcsGrowResponsePerSecond * responseDt);
        float rcsShrinkResponse = 1f - Mathf.Exp(-movement.LastResolvedJetRcsShrinkResponsePerSecond * responseDt);
        float SmoothVisualPower(float current, float target, float growResponse, float shrinkResponse)
        {
            float response = target > current ? growResponse : shrinkResponse;
            return Mathf.Lerp(current, target, response);
        }

        jetMainVisualPower = SmoothVisualPower(jetMainVisualPower, mainPower, mainGrowResponse, mainShrinkResponse);
        jetRcsRightFrontVisualPower = SmoothVisualPower(jetRcsRightFrontVisualPower, rcsRightFrontTargetPower, rcsGrowResponse, rcsShrinkResponse);
        jetRcsLeftFrontVisualPower = SmoothVisualPower(jetRcsLeftFrontVisualPower, rcsLeftFrontTargetPower, rcsGrowResponse, rcsShrinkResponse);
        jetRcsRightRearVisualPower = SmoothVisualPower(jetRcsRightRearVisualPower, rcsRightRearTargetPower, rcsGrowResponse, rcsShrinkResponse);
        jetRcsLeftRearVisualPower = SmoothVisualPower(jetRcsLeftRearVisualPower, rcsLeftRearTargetPower, rcsGrowResponse, rcsShrinkResponse);

        jetMainCurrentSize = Props.jetMainDrawSize * scaleAvg * Mathf.Max(0f, movement.LastResolvedJetMainSizeMultiplier);
        jetRcsCurrentSize = Props.jetRcsDrawSize * scaleAvg * Mathf.Max(0f, movement.LastResolvedJetRcsSizeMultiplier);
        bool usePixelPivots = Props.jetPivotTextureSize.x > 0f && Props.jetPivotTextureSize.y > 0f;
        Vector3 ResolveNozzleOffset(Vector2 pixelPosition, Vector3 fallbackPivot)
        {
            if (!usePixelPivots || pixelPosition.x < 0f || pixelPosition.y < 0f)
            {
                return Vector3.Scale(fallbackPivot, pivotScale);
            }

            Vector3 nozzleOffset = new(
                (pixelPosition.x - Props.jetPivotTextureSize.x * 0.5f) / Props.jetPivotTextureSize.x * refSize,
                0f,
                (Props.jetPivotTextureSize.y * 0.5f - pixelPosition.y) / Props.jetPivotTextureSize.y * refSize
            );
            return Vector3.Scale(nozzleOffset, pivotScale);
        }

        jetMainCurrentNozzleOffset = ResolveNozzleOffset(Props.jetMainPixelPosition, Props.jetMainPivot);
        jetRcsRightFrontCurrentNozzleOffset = ResolveNozzleOffset(Props.jetRcsRightFrontPixelPosition, Props.jetRcsRightFrontPivot);
        jetRcsLeftFrontCurrentNozzleOffset = ResolveNozzleOffset(Props.jetRcsLeftFrontPixelPosition, Props.jetRcsLeftFrontPivot);
        jetRcsRightRearCurrentNozzleOffset = ResolveNozzleOffset(Props.jetRcsRightRearPixelPosition, Props.jetRcsRightRearPivot);
        jetRcsLeftRearCurrentNozzleOffset = ResolveNozzleOffset(Props.jetRcsLeftRearPixelPosition, Props.jetRcsLeftRearPivot);
        jetMainCurrentMaxLengthMultiplier = Props.jetMainMaxLengthMultiplier * pierceVisualMul;
        jetMainCurrentMaxWidthMultiplier = Props.jetMainMaxWidthMultiplier * pierceVisualMul;
        float rcsPierceMul = piercingRun ? pierceVisualMul : 1f;
        jetRcsCurrentMaxLengthMultiplier = Props.jetRcsMaxLengthMultiplier * rcsPierceMul;
        jetRcsCurrentMaxWidthMultiplier = Props.jetRcsMaxWidthMultiplier * rcsPierceMul;

        Vector3 drawLoc = movement.GetVisualDrawPos();
        Vector3 side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        drawLoc += side * (movement.BankRoll / 600f);
        Vector3 mainNozzleWorldPos = drawLoc + Quaternion.Euler(0f, yaw, 0f) * jetMainCurrentNozzleOffset;
        jetMainTrailRenderer ??= new DroneJetTrailRenderer();
        jetMainTrailRenderer.Tick(
            Props,
            mainNozzleWorldPos,
            jetMainVisualPower,
            now,
            scaleAvg * Mathf.Max(0f, movement.LastResolvedJetMainSizeMultiplier)
        );
    }

    private void TickAutoPierceBladeHeadVisuals()
    {
        if (!Props.autoPierceBladeHeadEnabled)
        {
            autoPierceBladeHeadTargetAlpha = 0f;
            autoPierceBladeHeadVisualAlpha = 0f;
            return;
        }

        autoPierceBladeHeadVisualAlpha = Mathf.Clamp01(autoPierceBladeHeadTargetAlpha);
        if (autoPierceBladeHeadVisualAlpha < 0.003f)
        {
            autoPierceBladeHeadVisualAlpha = 0f;
        }
    }

    public void SetAutoPierceBladeHeadActive(bool active)
    {
        autoPierceBladeHeadTargetAlpha = active && Props.autoPierceBladeHeadEnabled
            ? Mathf.Clamp01(Props.autoPierceBladeHeadAlpha)
            : 0f;
    }

    public void SetAutoPierceBladeHeadAlpha(float alpha)
    {
        autoPierceBladeHeadTargetAlpha = Props.autoPierceBladeHeadEnabled
            ? Mathf.Clamp01(alpha)
            : 0f;
    }

    public void DrawAutoPierceBladeHead(Vector3 drawLoc, float yaw, Vector2 bodyDrawSize)
    {
        if (!Props.autoPierceBladeHeadEnabled || autoPierceBladeHeadVisualAlpha <= 0.003f)
        {
            return;
        }

        string texPath = Props.autoPierceBladeHeadGlowTexPath;
        if (string.IsNullOrWhiteSpace(texPath))
        {
            return;
        }

        if (autoPierceBladeHeadMaterial == null || !string.Equals(autoPierceBladeHeadMaterialPath, texPath, StringComparison.Ordinal))
        {
            autoPierceBladeHeadMaterial = MaterialPool.MatFrom(texPath, ShaderDatabase.MoteGlow, Color.white, renderQueue: AutoPierceBladeHeadRenderQueue);
            autoPierceBladeHeadMaterialPath = texPath;
        }

        float refSize = Mathf.Max(0.01f, Props.autoPierceBladeHeadBodyReferenceSize);
        float scaleX = bodyDrawSize.x / refSize;
        float scaleZ = bodyDrawSize.y / refSize;
        float scaleAvg = Mathf.Max(0.01f, (Mathf.Abs(scaleX) + Mathf.Abs(scaleZ)) * 0.5f);
        Vector3 pivotScale = new(scaleX, 1f, scaleZ);
        Vector2 baseSize = Props.autoPierceBladeHeadDrawSize;
        Vector2 visualSize = new(
            Mathf.Max(0.01f, baseSize.x) * scaleAvg,
            Mathf.Max(0.01f, baseSize.y) * scaleAvg
        );

        bool usePixelPivot = Props.autoPierceBladeHeadPivotTextureSize.x > 0f && Props.autoPierceBladeHeadPivotTextureSize.y > 0f;
        Vector3 localAnchorOffset;
        if (usePixelPivot && Props.autoPierceBladeHeadPixelPosition.x >= 0f && Props.autoPierceBladeHeadPixelPosition.y >= 0f)
        {
            localAnchorOffset = new Vector3(
                (Props.autoPierceBladeHeadPixelPosition.x - Props.autoPierceBladeHeadPivotTextureSize.x * 0.5f) / Props.autoPierceBladeHeadPivotTextureSize.x * refSize,
                0f,
                (Props.autoPierceBladeHeadPivotTextureSize.y * 0.5f - Props.autoPierceBladeHeadPixelPosition.y) / Props.autoPierceBladeHeadPivotTextureSize.y * refSize
            );
            localAnchorOffset = Vector3.Scale(localAnchorOffset, pivotScale);
        }
        else
        {
            localAnchorOffset = Vector3.Scale(Props.autoPierceBladeHeadPivot, pivotScale);
        }

        float texW = Mathf.Max(0.01f, Props.autoPierceBladeHeadTextureSize.x);
        float texH = Mathf.Max(0.01f, Props.autoPierceBladeHeadTextureSize.y);
        Vector3 pivotLocalOffset = new(
            (Props.autoPierceBladeHeadPivotPixelPosition.x / texW - 0.5f) * visualSize.x,
            0f,
            (0.5f - Props.autoPierceBladeHeadPivotPixelPosition.y / texH) * visualSize.y
        );
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        Vector3 pos = drawLoc + rotation * localAnchorOffset - rotation * pivotLocalOffset;
        pos.y += 0.006f;

        if (autoPierceBladeHeadMesh == null || autoPierceBladeHeadMeshSize != visualSize)
        {
            autoPierceBladeHeadMesh = MeshPool.GridPlane(visualSize);
            autoPierceBladeHeadMeshSize = visualSize;
        }

        autoPierceBladeHeadPropertyBlock ??= new MaterialPropertyBlock();
        autoPierceBladeHeadPropertyBlock.Clear();
        Color tint = Props.droneColor;
        tint.a = Mathf.Clamp01(autoPierceBladeHeadVisualAlpha);
        autoPierceBladeHeadPropertyBlock.SetColor(ShaderPropertyIDs.Color, tint);
        autoPierceBladeHeadPropertyBlock.SetColor("_Color", tint);

        Matrix4x4 matrix = Matrix4x4.TRS(pos, rotation, Vector3.one);
        Graphics.DrawMesh(autoPierceBladeHeadMesh, matrix, autoPierceBladeHeadMaterial, 0, null, 0, autoPierceBladeHeadPropertyBlock);
    }

    public void DrawBodyGlow(
        Vector3 drawLoc,
        float yaw,
        Vector2 bodyDrawSize,
        float alphaMultiplier = 1f,
        int renderQueue = BodyGlowRenderQueue
    )
    {
        string texPath = Props.bodyGlowTexPath;
        float innerAlpha = Mathf.Clamp01(Props.bodyGlowAlpha * alphaMultiplier);
        float outerAlpha = Mathf.Clamp01(Props.bodyGlowOuterAlpha * alphaMultiplier);
        if (string.IsNullOrWhiteSpace(texPath) || (innerAlpha <= 0f && outerAlpha <= 0f))
        {
            return;
        }

        if (bodyGlowMaterial == null
            || !string.Equals(bodyGlowMaterialPath, texPath, StringComparison.Ordinal)
            || bodyGlowMaterialRenderQueue != renderQueue)
        {
            bodyGlowMaterial = MaterialPool.MatFrom(texPath, ShaderDatabase.MoteGlow, Color.white, renderQueue: renderQueue);
            bodyGlowMaterialPath = texPath;
            bodyGlowMaterialRenderQueue = renderQueue;
        }

        bodyGlowPropertyBlock ??= new MaterialPropertyBlock();
        Vector3 glowLoc = drawLoc;
        glowLoc.y += 0.003f;
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);

        void DrawGlowLayer(float scale, float alpha, float yOffset)
        {
            if (alpha <= 0f)
            {
                return;
            }

            bodyGlowPropertyBlock.Clear();
            Color color = Color.white;
            color.a = alpha;
            bodyGlowPropertyBlock.SetColor(ShaderPropertyIDs.Color, color);
            bodyGlowPropertyBlock.SetColor("_Color", color);

            Vector3 layerLoc = glowLoc;
            layerLoc.y += yOffset;
            Matrix4x4 matrix = Matrix4x4.TRS(layerLoc, rotation, Vector3.one);
            Graphics.DrawMesh(
                MeshPool.GridPlane(bodyDrawSize * Mathf.Max(0.01f, scale)),
                matrix,
                bodyGlowMaterial,
                0,
                null,
                0,
                bodyGlowPropertyBlock
            );
        }

        DrawGlowLayer(Props.bodyGlowOuterScale, outerAlpha, 0f);
        DrawGlowLayer(Props.bodyGlowScale, innerAlpha, 0.001f);
    }

    public void DrawJetFlames(Vector3 drawLoc, float yaw, Vector2 bodyDrawSize)
    {
        if (!Props.jetFlamesEnabled || context?.Movement == null)
        {
            return;
        }

        string texPath = Props.jetFlameTexPath;
        if (string.IsNullOrWhiteSpace(texPath))
        {
            return;
        }

        jetMainTrailRenderer?.Draw(Props, JetFlameRenderQueue - 1);
        float minDrawPower = Mathf.Max(0f, Props.jetFlameMinDrawPower);
        if (
            jetMainVisualPower <= minDrawPower
            && jetRcsRightFrontVisualPower <= minDrawPower
            && jetRcsLeftFrontVisualPower <= minDrawPower
            && jetRcsRightRearVisualPower <= minDrawPower
            && jetRcsLeftRearVisualPower <= minDrawPower
        )
        {
            return;
        }

        if (jetFlameMaterial == null || !string.Equals(jetFlameMaterialPath, texPath, StringComparison.Ordinal))
        {
            jetFlameMaterial = MaterialPool.MatFrom(texPath, ShaderDatabase.MoteGlow, Color.white, renderQueue: JetFlameRenderQueue);
            jetFlameMaterialPath = texPath;
        }

        Vector3 ResolveFlameCenter(Vector3 nozzleOffset, float localAngleDeg, Vector2 flameSize)
        {
            Vector3 nozzle = drawLoc + Quaternion.Euler(0f, yaw, 0f) * nozzleOffset;
            float texW = Mathf.Max(0.01f, Props.jetFlameTextureSize.x);
            float texH = Mathf.Max(0.01f, Props.jetFlameTextureSize.y);
            Vector3 rootLocalOffset = new(
                (Props.jetFlameRootPixelPosition.x / texW - 0.5f) * flameSize.x,
                0f,
                (0.5f - Props.jetFlameRootPixelPosition.y / texH) * flameSize.y
            );
            Quaternion flameRotation = Quaternion.Euler(0f, yaw + localAngleDeg - 180f, 0f);
            return nozzle - flameRotation * rootLocalOffset;
        }

        if (jetMainMesh == null || jetMainMeshSize != jetMainCurrentSize)
        {
            jetMainMesh = MeshPool.GridPlane(jetMainCurrentSize);
            jetMainMeshSize = jetMainCurrentSize;
        }

        if (jetRcsMesh == null || jetRcsMeshSize != jetRcsCurrentSize)
        {
            jetRcsMesh = MeshPool.GridPlane(jetRcsCurrentSize);
            jetRcsMeshSize = jetRcsCurrentSize;
        }

        jetFlamePropertyBlock ??= new MaterialPropertyBlock();
        void DrawFlame(Mesh mesh, Vector2 baseSize, Vector3 nozzleOffset, float localAngleDeg, float visualPower, float maxLengthMul, float maxWidthMul)
        {
            float power = Mathf.Clamp01(visualPower);
            if (power <= minDrawPower)
            {
                return;
            }

            float lengthScale = power * Mathf.Lerp(1f, Mathf.Max(1f, maxLengthMul), power);
            float widthScale = power * Mathf.Lerp(1f, Mathf.Max(1f, maxWidthMul), power);
            Vector2 visualSize = new(baseSize.x * widthScale, baseSize.y * lengthScale);
            Vector3 pos = ResolveFlameCenter(nozzleOffset, localAngleDeg, visualSize);
            Matrix4x4 matrix = Matrix4x4.TRS(
                pos,
                Quaternion.Euler(0f, yaw + localAngleDeg - 180f, 0f),
                new Vector3(widthScale, 1f, lengthScale)
            );
            jetFlamePropertyBlock.SetColor("_Color", new Color(1f, 1f, 1f, power));
            Graphics.DrawMesh(mesh, matrix, jetFlameMaterial, 0, null, 0, jetFlamePropertyBlock);
        }

        DrawFlame(
            jetMainMesh,
            jetMainCurrentSize,
            jetMainCurrentNozzleOffset,
            Props.jetMainLocalAngleDeg,
            jetMainVisualPower,
            jetMainCurrentMaxLengthMultiplier,
            jetMainCurrentMaxWidthMultiplier
        );
        DrawFlame(
            jetRcsMesh,
            jetRcsCurrentSize,
            jetRcsRightFrontCurrentNozzleOffset,
            Props.jetRcsRightFrontLocalAngleDeg,
            jetRcsRightFrontVisualPower,
            jetRcsCurrentMaxLengthMultiplier,
            jetRcsCurrentMaxWidthMultiplier
        );
        DrawFlame(
            jetRcsMesh,
            jetRcsCurrentSize,
            jetRcsLeftFrontCurrentNozzleOffset,
            Props.jetRcsLeftFrontLocalAngleDeg,
            jetRcsLeftFrontVisualPower,
            jetRcsCurrentMaxLengthMultiplier,
            jetRcsCurrentMaxWidthMultiplier
        );
        DrawFlame(
            jetRcsMesh,
            jetRcsCurrentSize,
            jetRcsRightRearCurrentNozzleOffset,
            Props.jetRcsRightRearLocalAngleDeg,
            jetRcsRightRearVisualPower,
            jetRcsCurrentMaxLengthMultiplier,
            jetRcsCurrentMaxWidthMultiplier
        );
        DrawFlame(
            jetRcsMesh,
            jetRcsCurrentSize,
            jetRcsLeftRearCurrentNozzleOffset,
            Props.jetRcsLeftRearLocalAngleDeg,
            jetRcsLeftRearVisualPower,
            jetRcsCurrentMaxLengthMultiplier,
            jetRcsCurrentMaxWidthMultiplier
        );
    }

    public Vector3 GetVisualDrawPos()
    {
        if (context == null)
        {
            return parent.Position.ToVector3Shifted();
        }

        return context.Movement.GetVisualDrawPos();
    }

    public float GetCurrentYaw()
    {
        return context?.Movement.GetCurrentYaw() ?? parent.Rotation.AsAngle;
    }

    public float GetBankRoll()
    {
        return context?.Movement.BankRoll ?? 0f;
    }

    public void DebugApplyTestZigzagPath()
    {
        EnsureRuntime();
        Vector3 o = context.Movement.VisualPos;
        o.y = 0f;
        DronePathPlan plan = new DronePathPlan(
            new[]
            {
                new DronePathNode(o + new Vector3(4f, 0f, 2f), "zig0"),
                new DronePathNode(o + new Vector3(8f, 0f, -1f), "zig1"),
                new DronePathNode(o + new Vector3(12f, 0f, 2f), "zig2")
            }
        );
        context.Movement.ApplyPathPlan(plan);
    }

    public void BindOwner(Thing owner)
    {
        Thing previousOwner = ownerThing;
        ownerThing = owner;
        if (context != null)
        {
            context.OwnerThing = owner;
        }

        if (previousOwner is Pawn previousPawn)
        {
            OwnerFormationUtility.NotifyMembershipChanged(previousPawn);
        }

        if (owner is Pawn ownerPawn)
        {
            OwnerFormationUtility.NotifyMembershipChanged(ownerPawn);
        }

        StartSpawnIntroIdleLock();
    }

    private void NotifyFormationTacticChangedIfNeeded()
    {
        string currentTacticId = controller?.CurrentDecisionUnit?.TacticId;
        if (!observedFormationTacticInitialized)
        {
            observedFormationTacticInitialized = true;
            lastObservedFormationTacticId = currentTacticId;
            return;
        }

        if (string.Equals(lastObservedFormationTacticId, currentTacticId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        lastObservedFormationTacticId = currentTacticId;
        OwnerFormationUtility.NotifyTacticChanged(context);
    }

    public bool TryPlaceAtOwnerFormationAnchorForRelease()
    {
        if (parent == null || parent.Destroyed || !parent.Spawned)
        {
            return false;
        }

        EnsureRuntime();
        if (context == null || !OwnerFormationUtility.TryResolveSlot(context, out OwnerFormationSlot slot))
        {
            return false;
        }

        context.Movement.ResetVisualPosition(slot.AnchorPos, slot.YawDeg);
        spawnIntroUseFormationAnchor = true;
        spawnIntroIdleAnchorOffset = slot.Offset;
        if (IsSpawnIntroActive)
        {
            EnsureSpawnIntroIdleActionIfNeeded();
        }

        return true;
    }

    public bool RequestReturnHomeToCarrier(int carrierId, bool forced)
    {
        if (parent == null || parent.Destroyed || !parent.Spawned || parent.Map == null || carrierId <= 0)
        {
            return false;
        }

        if (returnHomeActive && (!forced || returnHomeActiveForced))
        {
            return false;
        }

        EnsureRuntime();
        returnHomeRequested = true;
        returnHomeCarrierId = carrierId;
        returnHomeForced = forced;
        returnHomeHasAnchorOffset =
            controller?.CurrentDecisionUnit != null
            && string.Equals(controller.CurrentDecisionUnit.TacticId, DefaultDecisionUnitConfigs.IntrinsicIdleTacticId, StringComparison.OrdinalIgnoreCase)
            && controller.CurrentAction != null
            && controller.CurrentAction.TryGetAnchorOffset(out returnHomeAnchorOffset);
        if (!returnHomeHasAnchorOffset)
        {
            returnHomeAnchorOffset = Vector3.zero;
        }

        idleWanderPollStreak = 0;

        DecisionUnitSpec spec = forced
            ? DefaultDecisionUnitConfigs.BuildForcedReturnHomeSpec()
            : DefaultDecisionUnitConfigs.BuildSoftReturnHomeSpec();
        int lockUntilTick = forced
            ? context.CurrentTick() + spec.RuntimeParams.ReturnHome.ForcedTimeoutTicks
            : -1;
        bool started = controller?.TryStartDirectedDecision(
            spec,
            forced ? DroneDirectedStartMode.ForcedLocked : DroneDirectedStartMode.ArbitrateOnce,
            lockUntilTick
        ) == true;
        if (!started)
        {
            returnHomeRequested = false;
            returnHomeCarrierId = -1;
            returnHomeForced = false;
            returnHomeHasAnchorOffset = false;
            returnHomeAnchorOffset = Vector3.zero;
        }

        return started;
    }

    public bool TryPeekReturnHomeRequest(out int carrierId, out bool forced, out bool hasAnchorOffset, out Vector3 anchorOffset)
    {
        carrierId = returnHomeCarrierId;
        forced = returnHomeForced;
        hasAnchorOffset = returnHomeHasAnchorOffset;
        anchorOffset = returnHomeAnchorOffset;
        return returnHomeRequested && carrierId > 0;
    }

    public void StartReturnHomeDespawnEffect()
    {
        if (returnHomeDespawnStartTick < 0)
        {
            returnHomeDespawnStartTick = Find.TickManager?.TicksGame ?? 0;
        }
    }

    public bool IsReturnHomeDespawnFinished =>
        returnHomeDespawnStartTick >= 0
        && (Find.TickManager?.TicksGame ?? 0) >= returnHomeDespawnStartTick + SpawnIntroTicks;

    public bool ConsumeReturnHomeRequest(int carrierId, bool forced)
    {
        if (!returnHomeRequested || returnHomeCarrierId != carrierId || returnHomeForced != forced)
        {
            return false;
        }

        returnHomeRequested = false;
        returnHomeActive = true;
        returnHomeActiveForced = forced;
        returnHomeCarrierId = carrierId;
        returnHomeForced = forced;
        return true;
    }

    public void NotifyReturnHomeSessionEnded()
    {
        returnHomeActive = false;
        returnHomeActiveForced = false;
        returnHomeDespawnStartTick = -1;
        if (!returnHomeRequested)
        {
            returnHomeCarrierId = -1;
            returnHomeForced = false;
            returnHomeHasAnchorOffset = false;
            returnHomeAnchorOffset = Vector3.zero;
        }
    }

    public bool TryGetTransitionDrawData(
        Material baseDroneMaterial,
        out Material droneMaterial,
        out MaterialPropertyBlock dronePropertyBlock,
        out Material gravityMaterial,
        out MaterialPropertyBlock propertyBlock,
        out float refraction,
        out float droneAlpha
    )
    {
        droneMaterial = null;
        dronePropertyBlock = null;
        gravityMaterial = null;
        propertyBlock = null;
        refraction = 0f;
        droneAlpha = 1f;
        bool spawnIntroActive = IsSpawnIntroActive;
        bool returnHomeDespawnActive = IsReturnHomeDespawnActive;
        if ((!spawnIntroActive && !returnHomeDespawnActive) || baseDroneMaterial == null)
        {
            return false;
        }

        droneMaterial = ResolveSpawnIntroDroneMaterial(baseDroneMaterial);
        gravityMaterial = ResolveSpawnIntroGravityMaterial();
        if (droneMaterial == null || gravityMaterial == null)
        {
            return false;
        }

        int now = Find.TickManager?.TicksGame ?? 0;
        int elapsed = Mathf.Clamp(
            now - (returnHomeDespawnActive ? returnHomeDespawnStartTick : spawnIntroStartTick),
            0,
            SpawnIntroTicks
        );
        float progress = Mathf.Clamp01(elapsed / (float)Mathf.Max(1, SpawnIntroTicks - 1));
        droneAlpha = returnHomeDespawnActive
            ? 1f - Mathf.Clamp01(elapsed / (float)Mathf.Max(1, SpawnIntroTicks - 1))
            : Mathf.Clamp01(elapsed / (float)Mathf.Max(1, SpawnIntroTicks - 1));
        refraction = global::MiliraExpandedXY.EasingUtility.InterpolateWithPivotEase(
            progress,
            0f,
            TransitionBreathPeakRefraction,
            0f,
            global::MiliraExpandedXY.EasingUtility.EaseInOutQuad,
            global::MiliraExpandedXY.EasingUtility.EaseInOutQuad,
            prepareRatio: 0.5f
        );
        Color baseColor = baseDroneMaterial.color;
        baseColor.a *= droneAlpha;
        spawnIntroDronePropertyBlock ??= new MaterialPropertyBlock();
        spawnIntroDronePropertyBlock.Clear();
        spawnIntroDronePropertyBlock.SetColor("_Color", baseColor);
        spawnIntroPropertyBlock ??= new MaterialPropertyBlock();
        spawnIntroPropertyBlock.Clear();
        spawnIntroPropertyBlock.SetFloat("_Refraction", refraction);
        dronePropertyBlock = spawnIntroDronePropertyBlock;
        propertyBlock = spawnIntroPropertyBlock;
        return true;
    }

    private void TickReturnHomeTriggers()
    {
        if (context == null || controller == null || parent == null || parent.Destroyed)
        {
            return;
        }

        if (TryTriggerForcedReturnForOwnerState())
        {
            return;
        }

        TickIdleAutoReturn();
    }

    private bool TryTriggerForcedReturnForOwnerState()
    {
        if (ownerThing is not Pawn ownerPawn || (!ownerPawn.Dead && !ownerPawn.Downed))
        {
            return false;
        }

        if (returnHomeActive && returnHomeActiveForced || returnHomeRequested && returnHomeForced)
        {
            return true;
        }

        if (!DroneCarrierUtility.TryFindCarrierEntryForDrone(ownerPawn, parent.thingIDNumber, out IDroneCarrier carrier, out _))
        {
            parent.Destroy(DestroyMode.Vanish);
            return true;
        }

        RequestReturnHomeToCarrier(carrier.State.CarrierId, forced: true);
        return true;
    }

    private void TickIdleAutoReturn()
    {
        Pawn ownerPawn = ownerThing as Pawn;
        bool drafted = ownerPawn?.Drafted == true;
        bool autoReturnEnabled = drafted ? draftedAutoReturnEnabled : undraftedAutoReturnEnabled;
        int autoReturnDelaySeconds = drafted
            ? DraftedIdleAutoReturnDelaySeconds
            : UndraftedIdleAutoReturnDelaySeconds;
        if (!autoReturnEnabled || returnHomeActive || returnHomeRequested)
        {
            idleWanderPollStreak = 0;
            return;
        }

        int now = context.CurrentTick();
        if (now < nextIdleAutoReturnCheckTick)
        {
            return;
        }

        nextIdleAutoReturnCheckTick = now + IdleAutoReturnCheckIntervalTicks;
        if (!IsCurrentIdleWanderEligibleForAutoReturn())
        {
            idleWanderPollStreak = 0;
            return;
        }

        idleWanderPollStreak++;
        int requiredChecks = Mathf.Max(
            1,
            Mathf.CeilToInt(autoReturnDelaySeconds * 60f / IdleAutoReturnCheckIntervalTicks)
        );
        if (idleWanderPollStreak < requiredChecks)
        {
            return;
        }

        idleWanderPollStreak = 0;
        if (ownerPawn == null
            || !DroneCarrierUtility.TryFindCarrierEntryForDrone(ownerPawn, parent.thingIDNumber, out IDroneCarrier carrier, out _))
        {
            return;
        }

        RequestReturnHomeToCarrier(carrier.State.CarrierId, forced: false);
    }

    private bool IsCurrentIdleWanderEligibleForAutoReturn()
    {
        DecisionUnitSpec current = controller?.CurrentDecisionUnit;
        if (current == null
            || IsSpawnIntroActive
            || !string.Equals(current.TacticId, DefaultDecisionUnitConfigs.IntrinsicIdleTacticId, StringComparison.OrdinalIgnoreCase)
            || context.CurrentAttackTarget != null
            || context.TempTarget != null
            || context.GetOwnerCombatFocusPawn() != null)
        {
            return false;
        }

        Pawn ownerPawn = ownerThing as Pawn;
        return ownerPawn == null || (!ownerPawn.Dead && !ownerPawn.Downed);
    }

    private void StartSpawnIntroIdleLock()
    {
        if (parent == null || parent.Destroyed || !parent.Spawned || parent.Map == null || ownerThing == null || !ownerThing.Spawned)
        {
            return;
        }

        int now = Find.TickManager?.TicksGame ?? 0;
        if (IsSpawnIntroActive)
        {
            EnsureSpawnIntroIdleActionIfNeeded();
            return;
        }

        EnsureRuntime();
        spawnIntroUseFormationAnchor = false;
        Vector3 visualPos = context?.Movement?.VisualPos ?? parent.Position.ToVector3Shifted();
        visualPos.y = 0f;
        Vector3 ownerPos = context?.GetOwnerAnchorPos() ?? ownerThing.Position.ToVector3Shifted();
        ownerPos.y = 0f;
        spawnIntroIdleAnchorOffset = visualPos - ownerPos;
        spawnIntroIdleAnchorOffset.y = 0f;
        spawnIntroStartTick = now;
        spawnIntroLockUntilTick = now + SpawnIntroTicks;
        EnsureSpawnIntroIdleActionIfNeeded();
    }

    private void EnsureSpawnIntroIdleActionIfNeeded()
    {
        if (controller == null || context == null || !IsSpawnIntroActive)
        {
            return;
        }

        DecisionUnitSpec introSpec = new(
            SpawnIntroIdleBehaviorId,
            DefaultDecisionUnitConfigs.IntrinsicIdleTacticId,
            DefaultDecisionUnitConfigs.IntrinsicNoneExecuteModuleId,
            Array.Empty<string>(),
            0,
            int.MaxValue,
            new Dictionary<string, string>(),
            0f,
            1f
        );
        IdleWanderPlannerParams introParams = new()
        {
            HasFixedAnchorOffset = !spawnIntroUseFormationAnchor,
            FixedAnchorOffset = spawnIntroIdleAnchorOffset,
            VelocityAttenuationFactor = 0f
        };
        controller.ForceStartLockedAction(
            introSpec,
            new IdleWanderTacticSession(introParams),
            spawnIntroLockUntilTick
        );
    }

    private Material ResolveSpawnIntroDroneMaterial(Material baseDroneMaterial)
    {
        if (baseDroneMaterial == null)
        {
            return null;
        }

        if (spawnIntroDroneMaterial == null || spawnIntroDroneMaterialSource != baseDroneMaterial)
        {
            spawnIntroDroneMaterialSource = baseDroneMaterial;
            spawnIntroDroneMaterial = new Material(baseDroneMaterial)
            {
                renderQueue = SpawnIntroDroneRenderQueue
            };
        }

        return spawnIntroDroneMaterial;
    }

    private Material ResolveSpawnIntroGravityMaterial()
    {
        Material source = DefDatabase<FleckDef>
            .GetNamedSilentFail(SpawnIntroGravityFleckDefName)
            ?.graphicData
            ?.Graphic
            ?.MatSingle;
        if (source == null)
        {
            return null;
        }

        if (spawnIntroGravityMaterial == null || spawnIntroGravityMaterialSource != source)
        {
            spawnIntroGravityMaterialSource = source;
            spawnIntroGravityMaterial = new Material(source)
            {
                renderQueue = SpawnIntroGravityRenderQueue
            };
        }

        return spawnIntroGravityMaterial;
    }

    public void SetJointShieldCreateOrJoinCommand(IntVec3 targetCell)
    {
        JointShieldCommand.SetCreateOrJoin(targetCell, Find.TickManager?.TicksGame ?? 0);
        context?.RequestBehaviorPollNow();
    }

    public void SetJointShieldLeaveCommand()
    {
        JointShieldCommand.SetLeaveNode(Find.TickManager?.TicksGame ?? 0);
        context?.RequestBehaviorPollNow();
    }

    public void ClearJointShieldCommand()
    {
        jointShieldCommand?.Clear();
    }

    public void SetJointShieldAutoJoinEnabled(bool enabled)
    {
        if (jointShieldAutoJoinEnabled == enabled)
        {
            return;
        }

        jointShieldAutoJoinEnabled = enabled;
        if (enabled)
        {
            ClearRuntimeTickGate(ShieldNodeProjectionTacticModule.AutoJoinScanTickGateKey);
        }

        context?.RequestBehaviorPollNow();
    }

    public bool IsModuleAutoTargetEnabled(string executeModuleId)
    {
        string key = NormalizeExecuteModuleId(executeModuleId);
        autoTargetDisabledModuleIds ??= new List<string>();
        return !ContainsModuleId(autoTargetDisabledModuleIds, key);
    }

    public void SetModuleAutoTargetEnabled(string executeModuleId, bool enabled)
    {
        string key = NormalizeExecuteModuleId(executeModuleId);
        if (string.Equals(key, "None", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        autoTargetDisabledModuleIds ??= new List<string>();
        bool currentlyEnabled = !ContainsModuleId(autoTargetDisabledModuleIds, key);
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

        context?.RequestBehaviorPollNow();
    }

    public bool TryStartManualModuleTarget(string executeModuleId, Thing target)
    {
        string key = NormalizeExecuteModuleId(executeModuleId);
        if (!TryResolveDecisionUnitSpecForExecuteModule(key, out DecisionUnitSpec spec))
        {
            return false;
        }

        return TryStartManualDecisionUnitTarget(spec, target);
    }

    public bool TryStartManualDecisionUnitTarget(DecisionUnitSpec spec, Thing target)
    {
        if (spec == null
            || target == null
            || target.Destroyed
            || parent is not ThingWithComps
            || parent.Destroyed
            || !parent.Spawned)
        {
            return false;
        }

        EnsureRuntime();
        string key = NormalizeExecuteModuleId(spec.PrimaryExecuteModuleId);
        if (controller?.IsCurrentDecisionForcedUntilExitLocked == true)
        {
            controller.ForceStopCurrentAction(interrupted: true);
        }

        int nowTick = context?.CurrentTick() ?? Find.TickManager?.TicksGame ?? 0;
        manualModuleTargetCommand = new DroneManualModuleTargetCommand
        {
            moduleId = key,
            decisionUnitId = spec.BehaviorId?.Trim(),
            target = target,
            expireTick = nowTick + ManualModuleTargetEnterTimeoutTicks,
            entered = false
        };

        bool started = controller?.TryStartDirectedDecision(
            spec,
            DroneDirectedStartMode.ForcedUntilExit,
            ignoreOwnerDraftRequirement: true
        ) == true;
        if (!started)
        {
            ClearManualModuleTarget(key, spec.BehaviorId);
            return false;
        }

        manualModuleTargetCommand.entered = true;
        return true;
    }

    public bool TryGetManualModuleTarget(string executeModuleId, out Thing target)
    {
        CleanupManualModuleTarget(Find.TickManager?.TicksGame ?? 0);
        target = null;
        string key = NormalizeExecuteModuleId(executeModuleId);
        if (manualModuleTargetCommand == null
            || !manualModuleTargetCommand.MatchesModule(key)
            || !manualModuleTargetCommand.TargetUsableFor(parent?.Map))
        {
            return false;
        }

        target = manualModuleTargetCommand.target;
        return true;
    }

    public bool TryGetManualDecisionUnitTarget(DecisionUnitSpec spec, out Thing target)
    {
        CleanupManualModuleTarget(Find.TickManager?.TicksGame ?? 0);
        target = null;
        string key = NormalizeExecuteModuleId(spec?.PrimaryExecuteModuleId);
        if (manualModuleTargetCommand == null
            || !manualModuleTargetCommand.MatchesModuleAndDecision(key, spec?.BehaviorId)
            || !manualModuleTargetCommand.TargetUsableFor(parent?.Map))
        {
            return false;
        }

        target = manualModuleTargetCommand.target;
        return true;
    }

    public bool IsManualModuleTarget(string executeModuleId, Thing target)
    {
        return target != null
            && TryGetManualModuleTarget(executeModuleId, out Thing current)
            && current == target;
    }

    public void ClearManualModuleTarget(string executeModuleId = null, string decisionUnitId = null)
    {
        if (manualModuleTargetCommand == null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(executeModuleId)
            && !manualModuleTargetCommand.MatchesModuleAndDecision(NormalizeExecuteModuleId(executeModuleId), decisionUnitId))
        {
            return;
        }

        manualModuleTargetCommand = null;
        context?.RequestBehaviorPollNow();
    }

    public void ClearManualDecisionUnitTarget(DecisionUnitSpec spec) =>
        ClearManualModuleTarget(spec?.PrimaryExecuteModuleId, spec?.BehaviorId);

    public bool TryResolveDecisionUnitSpecForExecuteModule(string executeModuleId, out DecisionUnitSpec spec)
    {
        spec = null;
        string key = NormalizeExecuteModuleId(executeModuleId);
        if (string.Equals(key, "None", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        EnsureEditorStateInitialized();
        List<DecisionUnitSpec> specs = BuildRuntimeDecisionUnitSpecs();
        for (int i = 0; i < specs.Count; i++)
        {
            DecisionUnitSpec candidate = specs[i];
            if (string.Equals(candidate?.PrimaryExecuteModuleId?.Trim(), key, StringComparison.OrdinalIgnoreCase))
            {
                spec = candidate;
                return true;
            }
        }

        return false;
    }

    internal List<DecisionUnitSpec> BuildDecisionUnitSpecsForQuery()
    {
        EnsureEditorStateInitialized();
        return BuildRuntimeDecisionUnitSpecs();
    }

    public void SetCurrentJointShieldNode(int nodeId, bool autoJoined = false)
    {
        currentJointShieldNodeId = nodeId;
        currentJointShieldNodeAutoJoined = nodeId > 0 && autoJoined;
    }

    public void ClearCurrentJointShieldNode(int expectedNodeId = -1)
    {
        if (expectedNodeId > 0 && currentJointShieldNodeId != expectedNodeId)
        {
            return;
        }

        currentJointShieldNodeId = 0;
        currentJointShieldNodeAutoJoined = false;
    }

    internal bool TryResolveCurrentJointShieldNode(out Comp_JointShieldNode node)
    {
        node = null;
        return parent?.Map != null
            && currentJointShieldNodeId > 0
            && JointShieldNodeUtility.TryResolveNode(parent.Map, currentJointShieldNodeId, out node);
    }

    public void ForceStopCurrentAction(bool interrupted = true)
    {
        controller?.ForceStopCurrentAction(interrupted);
    }

    public bool HasShieldNodeProjectionDecisionUnit()
    {
        if (controller != null || executeModules != null)
        {
            return hasManualShieldNodeProjectionDecisionUnit || hasAutoShieldNodeProjectionDecisionUnit;
        }

        return HasDecisionUnitFor("ShieldNodeProjection", null);
    }

    public bool HasManualShieldNodeProjectionDecisionUnit()
    {
        if (controller != null || executeModules != null)
        {
            return hasManualShieldNodeProjectionDecisionUnit;
        }

        if (decisionUnitConfigs == null)
        {
            return false;
        }

        for (int i = 0; i < decisionUnitConfigs.Count; i++)
        {
            if (DroneShieldNodeDecisionRoleUtility.IsManualConfig(decisionUnitConfigs[i]))
            {
                return true;
            }
        }

        return false;
    }

    public bool HasAutoShieldNodeProjectionDecisionUnit()
    {
        if (controller != null || executeModules != null)
        {
            return hasAutoShieldNodeProjectionDecisionUnit;
        }

        if (decisionUnitConfigs == null)
        {
            return false;
        }

        for (int i = 0; i < decisionUnitConfigs.Count; i++)
        {
            if (DroneShieldNodeDecisionRoleUtility.IsAutoConfig(decisionUnitConfigs[i]))
            {
                return true;
            }
        }

        return false;
    }

    public bool IsShieldNodeProjectionActive()
    {
        return controller?.CurrentDecisionUnit?.IsShieldNodeProjectionSpec == true;
    }

    public bool HasInstalledExecuteModule(string executeModuleId)
    {
        if (installedExecuteModuleIds == null || string.IsNullOrWhiteSpace(executeModuleId))
        {
            return false;
        }

        for (int i = 0; i < installedExecuteModuleIds.Count; i++)
        {
            if (string.Equals(installedExecuteModuleIds[i], executeModuleId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public bool TryAddInstalledExecuteModule(string executeModuleId)
    {
        EnsureEditorStateInitialized();
        string key = NormalizeExecuteModuleId(executeModuleId);
        if (string.Equals(key, "None", StringComparison.OrdinalIgnoreCase) || HasInstalledExecuteModule(key))
        {
            return false;
        }

        if (UsedExecuteModuleOptimizationSlots >= ExecuteModuleOptimizationSlots)
        {
            return false;
        }

        installedExecuteModuleIds.Add(key);
        if (FindInstalledExecuteModuleConfig(key) == null)
        {
            installedExecuteModuleConfigs.Add(ExecuteModuleRegistry.CreateDefaultConfig(key));
        }

        RebuildBehaviorConfig();
        return true;
    }

    public bool TryRemoveInstalledExecuteModule(string executeModuleId)
    {
        EnsureEditorStateInitialized();
        string key = NormalizeExecuteModuleId(executeModuleId);
        if (string.Equals(key, "None", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        bool removed = false;
        for (int i = installedExecuteModuleIds.Count - 1; i >= 0; i--)
        {
            if (!string.Equals(installedExecuteModuleIds[i], key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            installedExecuteModuleIds.RemoveAt(i);
            removed = true;
        }

        if (!removed)
        {
            return false;
        }

        for (int i = installedExecuteModuleConfigs.Count - 1; i >= 0; i--)
        {
            if (string.Equals(installedExecuteModuleConfigs[i]?.id, key, StringComparison.OrdinalIgnoreCase))
            {
                installedExecuteModuleConfigs.RemoveAt(i);
            }
        }

        for (int i = decisionUnitConfigs.Count - 1; i >= 0; i--)
        {
            if (string.Equals(decisionUnitConfigs[i]?.primaryExecuteModuleId, key, StringComparison.OrdinalIgnoreCase))
            {
                decisionUnitConfigs.RemoveAt(i);
            }
        }

        EnsureNoneExecuteModuleInstalledIfNeeded();
        SortDecisionUnitConfigs();
        RebuildBehaviorConfig();
        return true;
    }

    public bool AddDecisionUnitConfig(DecisionUnitConfig config)
    {
        EnsureEditorStateInitialized();
        if (config == null)
        {
            return false;
        }

        if (UsedDecisionOptimizationSlots >= DecisionOptimizationSlots)
        {
            return false;
        }

        DecisionUnitConfig cloned = config.Clone();
        if (string.IsNullOrWhiteSpace(cloned.primaryExecuteModuleId))
        {
            cloned.primaryExecuteModuleId = "None";
        }

        if (DroneEditorConfigSnapshot.WouldConflictShieldNodeRole(decisionUnitConfigs, cloned))
        {
            return false;
        }

        nextDecisionUnitOrdinal++;
        string uniqueId =
            $"Drone_{parent?.thingIDNumber ?? 0}_{cloned.tacticDef?.Trim() ?? "Tactic"}_{cloned.primaryExecuteModuleId?.Trim() ?? "Module"}_{nextDecisionUnitOrdinal}";
        cloned.behaviorId = uniqueId;
        cloned.editorOrder = NextDecisionUnitEditorOrder(decisionUnitConfigs);
        DefaultDecisionUnitConfigs.NormalizeDecisionUnitConfig(cloned, cloned.editorOrder);
        decisionUnitConfigs.Add(cloned);
        if (!HasInstalledExecuteModule(cloned.primaryExecuteModuleId))
        {
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(cloned.primaryExecuteModuleId)
                && UsedExecuteModuleOptimizationSlots >= ExecuteModuleOptimizationSlots)
            {
                decisionUnitConfigs.Remove(cloned);
                return false;
            }

            installedExecuteModuleIds.Add(cloned.primaryExecuteModuleId.Trim());
        }

        SortDecisionUnitConfigs();
        RebuildBehaviorConfig();
        return true;
    }

    public bool TryRemoveDecisionUnitAt(int index)
    {
        EnsureEditorStateInitialized();
        if (decisionUnitConfigs == null || index < 0 || index >= decisionUnitConfigs.Count)
        {
            return false;
        }

        decisionUnitConfigs.RemoveAt(index);
        RebuildBehaviorConfig();
        return true;
    }

    private void EnsureRuntime()
    {
        EnsureEditorStateInitialized();
        bool runtimeChanged = false;
        if (context == null)
        {
            context = new DroneRuntimeContext(parent, ownerThing);
            context.Movement.EnsureVisualInitialized();
            context.Movement.SetFlightStrategy(DroneFlightStrategy.Default.Clone());
            runtimeChanged = true;
        }
        else
        {
            context.OwnerThing = ownerThing;
        }

        if (controller == null)
        {
            controller = new DroneRuntimeController(context);
            RebuildBehaviorConfig();
            runtimeChanged = true;
        }
        else if (executeModules == null)
        {
            RebuildExecuteModules();
            runtimeChanged = true;
        }

        if (runtimeChanged)
        {
            RefreshComputeStats();
        }
    }

    private void RebuildExecuteModules()
    {
        Dictionary<string, ExecuteModuleInstance> rebuilt = new(StringComparer.OrdinalIgnoreCase);
        List<DecisionUnitSpec> specs = BuildRuntimeDecisionUnitSpecs();

        for (int i = 0; i < installedExecuteModuleIds.Count; i++)
        {
            string id = installedExecuteModuleIds[i]?.Trim();
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            ExecuteModuleConfig cfg = ResolveExecuteModuleConfig(id).Clone();
            ExecuteModuleInstance instance = ExecuteModuleRegistry.CreateInstance(parent, cfg);
            rebuilt[instance.Id] = instance;
        }

        for (int i = 0; i < specs.Count; i++)
        {
            DecisionUnitSpec spec = specs[i];
            string executeModuleId = NormalizeExecuteModuleId(spec.PrimaryExecuteModuleId);
            string instanceKey = ResolveDecisionExecuteModuleInstanceKey(spec);
            if (rebuilt.ContainsKey(instanceKey))
            {
                continue;
            }

            rebuilt[instanceKey] = ExecuteModuleRegistry.CreateInstance(parent, BuildExecuteModuleConfigForSpec(spec));
        }

        if (!rebuilt.ContainsKey("None"))
        {
            rebuilt["None"] = ExecuteModuleRegistry.CreateInstance(parent, ResolveExecuteModuleConfig("None").Clone());
        }

        executeModules = rebuilt;
    }

    private ExecuteModuleConfig BuildExecuteModuleConfigForSpec(DecisionUnitSpec spec)
    {
        string executeModuleId = NormalizeExecuteModuleId(spec?.PrimaryExecuteModuleId);
        ExecuteModuleConfig config = ResolveExecuteModuleConfig(executeModuleId).Clone();
        ExecuteModuleConfig defaultConfig = ExecuteModuleRegistry.CreateDefaultConfig(executeModuleId);
        config.parameters = null;
        if (defaultConfig?.parameters != null && defaultConfig.parameters.Count > 0)
        {
            config.parameters = new List<DecisionParamEntry>(defaultConfig.parameters.Count);
            for (int i = 0; i < defaultConfig.parameters.Count; i++)
            {
                DecisionParamEntry entry = defaultConfig.parameters[i];
                if (entry != null)
                {
                    config.parameters.Add(entry.Clone());
                }
            }
        }

        if (spec?.Params == null || spec.Params.Count == 0)
        {
            return config;
        }

        config.parameters ??= new List<DecisionParamEntry>();
        foreach (KeyValuePair<string, string> pair in spec.Params)
        {
            string key = pair.Key?.Trim();
            if (string.IsNullOrWhiteSpace(key) || !key.StartsWith(ModuleParamPrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            DecisionParamEntry entry = new()
            {
                key = key,
                value = pair.Value
            };
            bool replaced = false;
            for (int i = 0; i < config.parameters.Count; i++)
            {
                if (!string.Equals(config.parameters[i]?.key, key, StringComparison.OrdinalIgnoreCase))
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

        return config;
    }

    private static string ResolveDecisionExecuteModuleInstanceKey(DecisionUnitSpec spec)
    {
        string executeModuleId = NormalizeExecuteModuleId(spec?.PrimaryExecuteModuleId);
        string behaviorId = string.IsNullOrWhiteSpace(spec?.BehaviorId) ? "DecisionUnit" : spec.BehaviorId.Trim();
        return executeModuleId + "::" + behaviorId;
    }

    private List<DecisionUnitSpec> BuildRuntimeDecisionUnitSpecs()
    {
        List<DecisionUnitConfig> editableConfigs = new(decisionUnitConfigs?.Count ?? 0);
        if (decisionUnitConfigs != null)
        {
            for (int i = 0; i < decisionUnitConfigs.Count; i++)
            {
                DecisionUnitConfig config = decisionUnitConfigs[i];
                if (DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(config))
                {
                    continue;
                }

                editableConfigs.Add(config);
            }
        }

        List<DecisionUnitSpec> specs = DecisionUnitSpecFactory.BuildSpecs(
            editableConfigs,
            installedExecuteModuleIds
        );
        List<DecisionUnitSpec> intrinsicSpecs = DecisionUnitSpecFactory.BuildSpecs(
            DefaultDecisionUnitConfigs.Build(),
            null
        );

        for (int i = 0; i < intrinsicSpecs.Count; i++)
        {
            DecisionUnitSpec intrinsic = intrinsicSpecs[i];
            bool alreadyPresent = false;
            for (int j = 0; j < specs.Count; j++)
            {
                if (string.Equals(specs[j]?.TacticId, intrinsic.TacticId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(specs[j]?.PrimaryExecuteModuleId, intrinsic.PrimaryExecuteModuleId, StringComparison.OrdinalIgnoreCase))
                {
                    alreadyPresent = true;
                    break;
                }
            }

            if (!alreadyPresent)
            {
                specs.Add(intrinsic);
            }
        }

        hasManualShieldNodeProjectionDecisionUnit = false;
        hasAutoShieldNodeProjectionDecisionUnit = false;
        for (int i = 0; i < specs.Count; i++)
        {
            if (specs[i]?.ShieldNodeRole == DecisionUnitShieldNodeRole.Hub)
            {
                hasManualShieldNodeProjectionDecisionUnit = true;
            }
            else if (specs[i]?.ShieldNodeRole == DecisionUnitShieldNodeRole.Subgroup)
            {
                hasAutoShieldNodeProjectionDecisionUnit = true;
            }
        }

        return specs;
    }

    private void EnsureEditorStateInitialized()
    {
        if (editorStateInitialized)
        {
            installedExecuteModuleIds ??= new List<string>();
            installedExecuteModuleConfigs ??= new List<ExecuteModuleConfig>();
            decisionUnitConfigs ??= new List<DecisionUnitConfig>();
            return;
        }

        if ((installedExecuteModuleIds != null && installedExecuteModuleIds.Count > 0)
            || (installedExecuteModuleConfigs != null && installedExecuteModuleConfigs.Count > 0)
            || (decisionUnitConfigs != null && decisionUnitConfigs.Count > 0))
        {
            installedExecuteModuleIds ??= new List<string>();
            installedExecuteModuleConfigs ??= new List<ExecuteModuleConfig>();
            decisionUnitConfigs ??= new List<DecisionUnitConfig>();
            for (int i = 0; i < decisionUnitConfigs.Count; i++)
            {
                string executeModuleId = decisionUnitConfigs[i]?.primaryExecuteModuleId?.Trim();
                if (!string.IsNullOrWhiteSpace(executeModuleId) && !HasInstalledExecuteModule(executeModuleId))
                {
                    installedExecuteModuleIds.Add(executeModuleId);
                }
            }

            EnsureNoneExecuteModuleInstalledIfNeeded();
            EnsureExecuteModuleConfigsInitialized();
            SortDecisionUnitConfigs();
            if (nextDecisionUnitOrdinal < decisionUnitConfigs.Count)
            {
                nextDecisionUnitOrdinal = decisionUnitConfigs.Count;
            }

            editorStateInitialized = true;
            return;
        }

        installedExecuteModuleIds = new List<string>();
        installedExecuteModuleConfigs = new List<ExecuteModuleConfig>();
        decisionUnitConfigs = new List<DecisionUnitConfig>();

        List<string> defaultModuleIds = Props.ResolveDefaultInstalledExecuteModuleIds();
        for (int i = 0; i < defaultModuleIds.Count; i++)
        {
            string id = defaultModuleIds[i]?.Trim();
            if (string.IsNullOrWhiteSpace(id) || HasInstalledExecuteModule(id))
            {
                continue;
            }

            installedExecuteModuleIds.Add(id);
        }

        List<DecisionUnitConfig> defaults = Props.ResolveDecisionUnitConfigs();
        for (int i = 0; i < defaults.Count; i++)
        {
            DecisionUnitConfig cloned = defaults[i]?.Clone();
            if (cloned == null)
            {
                continue;
            }

            decisionUnitConfigs.Add(cloned);
            if (!string.IsNullOrWhiteSpace(cloned.primaryExecuteModuleId) && !HasInstalledExecuteModule(cloned.primaryExecuteModuleId))
            {
                installedExecuteModuleIds.Add(cloned.primaryExecuteModuleId.Trim());
            }
        }

        EnsureNoneExecuteModuleInstalledIfNeeded();
        EnsureExecuteModuleConfigsInitialized();
        SortDecisionUnitConfigs();
        nextDecisionUnitOrdinal = decisionUnitConfigs.Count;
        editorStateInitialized = true;
    }

    private void EnsureNoneExecuteModuleInstalledIfNeeded()
    {
        if (!HasInstalledExecuteModule("None"))
        {
            installedExecuteModuleIds ??= new List<string>();
            installedExecuteModuleIds.Add("None");
        }
    }

    private void EnsureExecuteModuleConfigsInitialized()
    {
        installedExecuteModuleIds ??= new List<string>();
        installedExecuteModuleConfigs ??= new List<ExecuteModuleConfig>();

        for (int i = 0; i < installedExecuteModuleConfigs.Count; i++)
        {
            string id = installedExecuteModuleConfigs[i]?.id?.Trim();
            if (!string.IsNullOrWhiteSpace(id) && !HasInstalledExecuteModule(id))
            {
                installedExecuteModuleIds.Add(id);
            }
        }

        for (int i = 0; i < installedExecuteModuleIds.Count; i++)
        {
            string id = NormalizeExecuteModuleId(installedExecuteModuleIds[i]);
            installedExecuteModuleIds[i] = id;
            if (FindInstalledExecuteModuleConfig(id) == null)
            {
                installedExecuteModuleConfigs.Add(ExecuteModuleRegistry.CreateDefaultConfig(id));
            }
        }
    }

    private ExecuteModuleConfig FindInstalledExecuteModuleConfig(string executeModuleId)
    {
        if (installedExecuteModuleConfigs == null)
        {
            return null;
        }

        string key = NormalizeExecuteModuleId(executeModuleId);
        for (int i = 0; i < installedExecuteModuleConfigs.Count; i++)
        {
            ExecuteModuleConfig config = installedExecuteModuleConfigs[i];
            if (string.Equals(config?.id, key, StringComparison.OrdinalIgnoreCase))
            {
                return config;
            }
        }

        return null;
    }

    private ExecuteModuleConfig GetOrCreateInstalledExecuteModuleConfig(string executeModuleId)
    {
        installedExecuteModuleIds ??= new List<string>();
        installedExecuteModuleConfigs ??= new List<ExecuteModuleConfig>();

        string key = NormalizeExecuteModuleId(executeModuleId);
        ExecuteModuleConfig config = FindInstalledExecuteModuleConfig(key);
        if (config != null)
        {
            return config;
        }

        config = ExecuteModuleRegistry.CreateDefaultConfig(key);
        installedExecuteModuleConfigs.Add(config);
        if (!HasInstalledExecuteModule(key))
        {
            installedExecuteModuleIds.Add(key);
        }

        return config;
    }

    private void AssignRuntimeDecisionUnitIds()
    {
        if (decisionUnitConfigs == null)
        {
            return;
        }

        for (int i = 0; i < decisionUnitConfigs.Count; i++)
        {
            DecisionUnitConfig config = decisionUnitConfigs[i];
            if (config == null || !NeedsRuntimeDecisionUnitId(config.behaviorId))
            {
                continue;
            }

            nextDecisionUnitOrdinal++;
            config.behaviorId =
                $"Drone_{parent?.thingIDNumber ?? 0}_{config.tacticDef?.Trim() ?? "Tactic"}_{config.primaryExecuteModuleId?.Trim() ?? "Module"}_{nextDecisionUnitOrdinal}";
        }

        if (nextDecisionUnitOrdinal < decisionUnitConfigs.Count)
        {
            nextDecisionUnitOrdinal = decisionUnitConfigs.Count;
        }
    }

    private static bool NeedsRuntimeDecisionUnitId(string behaviorId) =>
        string.IsNullOrWhiteSpace(behaviorId)
        || behaviorId.StartsWith(DroneEditorConfigSnapshot.DraftBehaviorIdPrefix, StringComparison.OrdinalIgnoreCase);

    private static string NormalizeExecuteModuleId(string executeModuleId)
    {
        return string.IsNullOrWhiteSpace(executeModuleId) ? "None" : executeModuleId.Trim();
    }

    private static bool ContainsModuleId(List<string> moduleIds, string executeModuleId)
    {
        if (moduleIds == null || string.IsNullOrWhiteSpace(executeModuleId))
        {
            return false;
        }

        for (int i = 0; i < moduleIds.Count; i++)
        {
            if (string.Equals(moduleIds[i]?.Trim(), executeModuleId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasDecisionUnitFor(string executeModuleId, string tacticId)
    {
        if (decisionUnitConfigs == null || string.IsNullOrWhiteSpace(executeModuleId))
        {
            return false;
        }

        for (int i = 0; i < decisionUnitConfigs.Count; i++)
        {
            DecisionUnitConfig config = decisionUnitConfigs[i];
            if (!string.Equals(config?.primaryExecuteModuleId?.Trim(), executeModuleId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(tacticId)
                || string.Equals(config?.tacticDef?.Trim(), tacticId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool GetConfigBool(DecisionUnitConfig config, string key, bool fallback)
    {
        if (config?.parameters == null || string.IsNullOrWhiteSpace(key))
        {
            return fallback;
        }

        for (int i = 0; i < config.parameters.Count; i++)
        {
            DecisionParamEntry entry = config.parameters[i];
            if (string.Equals(entry?.key?.Trim(), key, StringComparison.OrdinalIgnoreCase)
                && bool.TryParse(entry?.value?.Trim(), out bool parsed))
            {
                return parsed;
            }
        }

        return fallback;
    }

    private void SortDecisionUnitConfigs()
    {
        if (decisionUnitConfigs == null)
        {
            return;
        }

        for (int i = 0; i < decisionUnitConfigs.Count; i++)
        {
            DefaultDecisionUnitConfigs.NormalizeDecisionUnitConfig(decisionUnitConfigs[i], i);
        }

        if (decisionUnitConfigs.Count < 2)
        {
            return;
        }

        List<DecisionUnitConfig> sorted = new(decisionUnitConfigs.Count);
        List<int> consumed = new(decisionUnitConfigs.Count);
        for (int i = 0; i < decisionUnitConfigs.Count; i++)
        {
            int bestIndex = -1;
            int bestOrder = int.MaxValue;
            for (int j = 0; j < decisionUnitConfigs.Count; j++)
            {
                if (consumed.Contains(j))
                {
                    continue;
                }

                int order = decisionUnitConfigs[j]?.editorOrder ?? int.MaxValue;
                if (bestIndex < 0 || order < bestOrder)
                {
                    bestIndex = j;
                    bestOrder = order;
                }
            }

            if (bestIndex >= 0)
            {
                consumed.Add(bestIndex);
                sorted.Add(decisionUnitConfigs[bestIndex]);
            }
        }

        decisionUnitConfigs = sorted;
    }

    private static int NextDecisionUnitEditorOrder(IReadOnlyList<DecisionUnitConfig> configs)
    {
        int maxOrder = -1;
        if (configs != null)
        {
            for (int i = 0; i < configs.Count; i++)
            {
                int order = configs[i]?.editorOrder ?? -1;
                if (order > maxOrder && order < int.MaxValue)
                {
                    maxOrder = order;
                }
            }
        }

        return maxOrder + 1;
    }

    private void SyncDroneThingPositionToVisualDrawPos()
    {
        if (parent == null || parent.Destroyed || !parent.Spawned || parent.Map == null || context?.Movement == null)
        {
            return;
        }

        IntVec3 visualCell = context.Movement.GetVisualDrawPos().ToIntVec3();
        if (!visualCell.IsValid || !visualCell.InBounds(parent.Map))
        {
            return;
        }

        if (parent.Position != visualCell)
        {
            parent.Position = visualCell;
        }
    }

    private void TickWeaponPhaseFromAction()
    {
        if (context == null || controller?.CurrentAction == null || parent is not ThingWithComps drone)
        {
            return;
        }

        string executeModuleId = controller.CurrentDecisionUnit?.PrimaryExecuteModuleId;
        if (string.IsNullOrWhiteSpace(executeModuleId)
            || string.Equals(executeModuleId.Trim(), "None", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        controller.CurrentAction.TickWeapon(context, drone, parent);
    }

    public void RefreshComputeStats()
    {
        DecisionUnitSpec currentDecisionUnit = controller?.CurrentDecisionUnit;
        currentComputeConsumption = Mathf.Max(0f, currentDecisionUnit?.ComputeConsumption ?? 0f);
        currentComputeLoadRatio = 1f;
    }

    public override string CompInspectStringExtra() => null;
}

public sealed class DroneManualModuleTargetCommand : IExposable
{
    public string moduleId;
    public string decisionUnitId;
    public Thing target;
    public int expireTick;
    public bool entered;

    public void ExposeData()
    {
        Scribe_Values.Look(ref moduleId, "moduleId");
        Scribe_Values.Look(ref decisionUnitId, "decisionUnitId");
        Scribe_References.Look(ref target, "target");
        Scribe_Values.Look(ref expireTick, "expireTick", 0);
        Scribe_Values.Look(ref entered, "entered", false);
    }

    public bool MatchesModule(string id) =>
        !string.IsNullOrWhiteSpace(moduleId)
        && string.Equals(moduleId.Trim(), id?.Trim(), StringComparison.OrdinalIgnoreCase);

    public bool MatchesModuleAndDecision(string moduleId, string decisionUnitId) =>
        MatchesModule(moduleId)
        && (
            string.IsNullOrWhiteSpace(decisionUnitId)
            || string.IsNullOrWhiteSpace(this.decisionUnitId)
            || string.Equals(this.decisionUnitId.Trim(), decisionUnitId.Trim(), StringComparison.OrdinalIgnoreCase)
        );

    public bool TargetUsableFor(Map map) =>
        target != null
        && !target.Destroyed
        && target.Spawned
        && (map == null || target.Map == map);
}

public sealed class MapComponent_DemoDroneRuntimeCache : MapComponent
{
    private readonly Dictionary<int, Comp_DemoDroneRuntime> runtimesByThingId = new();

    public MapComponent_DemoDroneRuntimeCache(Map map)
        : base(map) { }

    public void Register(Comp_DemoDroneRuntime runtime)
    {
        if (runtime?.parent == null || runtime.parent.thingIDNumber <= 0)
        {
            return;
        }

        runtimesByThingId[runtime.parent.thingIDNumber] = runtime;
    }

    public void Unregister(Comp_DemoDroneRuntime runtime)
    {
        int thingId = runtime?.parent?.thingIDNumber ?? 0;
        if (thingId <= 0)
        {
            return;
        }

        if (runtimesByThingId.TryGetValue(thingId, out Comp_DemoDroneRuntime cached)
            && cached == runtime)
        {
            runtimesByThingId.Remove(thingId);
        }
    }

    public bool TryGetRuntime(int thingId, out Comp_DemoDroneRuntime runtime)
    {
        runtime = null;
        if (thingId <= 0 || !runtimesByThingId.TryGetValue(thingId, out Comp_DemoDroneRuntime cached))
        {
            return false;
        }

        if (cached?.parent == null
            || cached.parent.Destroyed
            || !cached.parent.Spawned
            || cached.parent.Map != map)
        {
            runtimesByThingId.Remove(thingId);
            return false;
        }

        runtime = cached;
        return true;
    }

    public void AppendOwnedSpawnedDrones(Pawn owner, List<Thing> result)
    {
        if (owner == null || result == null)
        {
            return;
        }

        List<int> staleThingIds = null;
        foreach (KeyValuePair<int, Comp_DemoDroneRuntime> pair in runtimesByThingId)
        {
            Comp_DemoDroneRuntime runtime = pair.Value;
            if (runtime?.parent == null
                || runtime.parent.Destroyed
                || !runtime.parent.Spawned
                || runtime.parent.Map != map)
            {
                staleThingIds ??= new List<int>();
                staleThingIds.Add(pair.Key);
                continue;
            }

            if (runtime.OwnerThing == owner)
            {
                result.Add(runtime.parent);
            }
        }

        if (staleThingIds != null)
        {
            for (int i = 0; i < staleThingIds.Count; i++)
            {
                runtimesByThingId.Remove(staleThingIds[i]);
            }
        }
    }
}

internal static class DroneShieldNodeDecisionRoleUtility
{
    public static string ResolveRole(DecisionUnitConfig config)
    {
        if (IsManualConfig(config))
        {
            return "Hub";
        }

        return IsAutoConfig(config) ? "Subgroup" : null;
    }

    public static bool IsManualConfig(DecisionUnitConfig config)
    {
        if (!string.Equals(config?.primaryExecuteModuleId?.Trim(), "ShieldNodeProjection", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string tactic = config.tacticDef?.Trim();
        if (string.Equals(tactic, "ManualShieldNodeProjection", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals(tactic, "ShieldNodeProjection", StringComparison.OrdinalIgnoreCase)
            && GetConfigBool(config, "tactic.shieldNode.manualMode", false);
    }

    public static bool IsAutoConfig(DecisionUnitConfig config)
    {
        if (!string.Equals(config?.primaryExecuteModuleId?.Trim(), "ShieldNodeProjection", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string tactic = config.tacticDef?.Trim();
        if (string.Equals(tactic, "AutoShieldNodeProjection", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals(tactic, "ShieldNodeProjection", StringComparison.OrdinalIgnoreCase)
            && !GetConfigBool(config, "tactic.shieldNode.manualMode", false);
    }

    private static bool GetConfigBool(DecisionUnitConfig config, string key, bool fallback)
    {
        if (config?.parameters == null || string.IsNullOrWhiteSpace(key))
        {
            return fallback;
        }

        for (int i = 0; i < config.parameters.Count; i++)
        {
            DecisionParamEntry entry = config.parameters[i];
            if (string.Equals(entry?.key?.Trim(), key, StringComparison.OrdinalIgnoreCase)
                && bool.TryParse(entry?.value?.Trim(), out bool parsed))
            {
                return parsed;
            }
        }

        return fallback;
    }
}

public sealed class DroneEditorConfigSnapshot
{
    public const string DraftBehaviorIdPrefix = "Draft_";

    public List<string> InstalledExecuteModuleIds { get; private set; }
    public List<ExecuteModuleConfig> InstalledExecuteModuleConfigs { get; private set; }
    public List<DecisionUnitConfig> DecisionUnitConfigs { get; private set; }
    public int NextDecisionUnitOrdinal { get; private set; }
    public bool AutoReleaseOnDrafted { get; private set; }
    public bool DraftedAutoReturnEnabled { get; private set; }
    public int DraftedIdleAutoReturnDelaySeconds { get; private set; }
    public bool UndraftedAutoReturnEnabled { get; private set; }
    public int UndraftedIdleAutoReturnDelaySeconds { get; private set; }
    public List<string> AutoTargetDisabledModuleIds { get; private set; }

    public DroneEditorConfigSnapshot(
        List<string> installedExecuteModuleIds,
        List<ExecuteModuleConfig> installedExecuteModuleConfigs,
        List<DecisionUnitConfig> decisionUnitConfigs,
        int nextDecisionUnitOrdinal,
        bool autoReleaseOnDrafted = true,
        bool draftedAutoReturnEnabled = true,
        int draftedIdleAutoReturnDelaySeconds = Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds,
        bool undraftedAutoReturnEnabled = false,
        int undraftedIdleAutoReturnDelaySeconds = Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds,
        List<string> autoTargetDisabledModuleIds = null
    )
    {
        InstalledExecuteModuleIds = CloneModuleIds(installedExecuteModuleIds);
        InstalledExecuteModuleConfigs = CloneModuleConfigs(installedExecuteModuleConfigs);
        DecisionUnitConfigs = CloneDecisionUnitConfigs(decisionUnitConfigs);
        NextDecisionUnitOrdinal = Math.Max(0, nextDecisionUnitOrdinal);
        AutoReleaseOnDrafted = autoReleaseOnDrafted;
        DraftedAutoReturnEnabled = draftedAutoReturnEnabled;
        DraftedIdleAutoReturnDelaySeconds = Math.Max(1, draftedIdleAutoReturnDelaySeconds);
        UndraftedAutoReturnEnabled = undraftedAutoReturnEnabled;
        UndraftedIdleAutoReturnDelaySeconds = Math.Max(1, undraftedIdleAutoReturnDelaySeconds);
        AutoTargetDisabledModuleIds = CloneModuleIds(autoTargetDisabledModuleIds);
        EnsureNoneExecuteModuleInstalledIfNeeded();
        EnsureExecuteModuleConfigsInitialized();
        SortDecisionUnitConfigs();
    }

    public int UsedExecuteModuleOptimizationSlots
    {
        get
        {
            int count = 0;
            for (int i = 0; i < InstalledExecuteModuleIds.Count; i++)
            {
                if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(InstalledExecuteModuleIds[i]))
                {
                    count++;
                }
            }

            return count;
        }
    }

    public int UsedDecisionOptimizationSlots
    {
        get
        {
            int count = 0;
            for (int i = 0; i < DecisionUnitConfigs.Count; i++)
            {
                if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(DecisionUnitConfigs[i]))
                {
                    count++;
                }
            }

            return count;
        }
    }

    public DroneEditorConfigSnapshot Clone() =>
        new(
            InstalledExecuteModuleIds,
            InstalledExecuteModuleConfigs,
            DecisionUnitConfigs,
            NextDecisionUnitOrdinal,
            AutoReleaseOnDrafted,
            DraftedAutoReturnEnabled,
            DraftedIdleAutoReturnDelaySeconds,
            UndraftedAutoReturnEnabled,
            UndraftedIdleAutoReturnDelaySeconds,
            AutoTargetDisabledModuleIds
        );

    public void SetAutoReturnSettings(
        bool autoReleaseOnDrafted,
        bool draftedAutoReturnEnabled,
        int draftedIdleAutoReturnDelaySeconds,
        bool undraftedAutoReturnEnabled,
        int undraftedIdleAutoReturnDelaySeconds
    )
    {
        AutoReleaseOnDrafted = autoReleaseOnDrafted;
        DraftedAutoReturnEnabled = draftedAutoReturnEnabled;
        DraftedIdleAutoReturnDelaySeconds = Math.Max(1, draftedIdleAutoReturnDelaySeconds);
        UndraftedAutoReturnEnabled = undraftedAutoReturnEnabled;
        UndraftedIdleAutoReturnDelaySeconds = Math.Max(1, undraftedIdleAutoReturnDelaySeconds);
    }

    public bool HasInstalledExecuteModule(string executeModuleId)
    {
        string key = NormalizeExecuteModuleId(executeModuleId);
        for (int i = 0; i < InstalledExecuteModuleIds.Count; i++)
        {
            if (string.Equals(InstalledExecuteModuleIds[i], key, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public ExecuteModuleConfig ResolveExecuteModuleConfig(string executeModuleId)
    {
        string key = NormalizeExecuteModuleId(executeModuleId);
        for (int i = 0; i < InstalledExecuteModuleConfigs.Count; i++)
        {
            ExecuteModuleConfig config = InstalledExecuteModuleConfigs[i];
            if (string.Equals(config?.id, key, StringComparison.OrdinalIgnoreCase))
            {
                return config;
            }
        }

        ExecuteModuleConfig created = ExecuteModuleRegistry.CreateDefaultConfig(key);
        InstalledExecuteModuleConfigs.Add(created);
        if (!HasInstalledExecuteModule(key))
        {
            InstalledExecuteModuleIds.Add(key);
        }

        return created;
    }

    public bool TryAddInstalledExecuteModule(string executeModuleId, int executeModuleSlots)
    {
        string key = NormalizeExecuteModuleId(executeModuleId);
        if (string.Equals(key, "None", StringComparison.OrdinalIgnoreCase)
            || HasInstalledExecuteModule(key)
            || UsedExecuteModuleOptimizationSlots >= executeModuleSlots)
        {
            return false;
        }

        InstalledExecuteModuleIds.Add(key);
        ResolveExecuteModuleConfig(key);
        return true;
    }

    public bool TryRemoveInstalledExecuteModule(string executeModuleId)
    {
        string key = NormalizeExecuteModuleId(executeModuleId);
        if (string.Equals(key, "None", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        bool removed = false;
        for (int i = InstalledExecuteModuleIds.Count - 1; i >= 0; i--)
        {
            if (!string.Equals(InstalledExecuteModuleIds[i], key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            InstalledExecuteModuleIds.RemoveAt(i);
            removed = true;
        }

        if (!removed)
        {
            return false;
        }

        for (int i = InstalledExecuteModuleConfigs.Count - 1; i >= 0; i--)
        {
            if (string.Equals(InstalledExecuteModuleConfigs[i]?.id, key, StringComparison.OrdinalIgnoreCase))
            {
                InstalledExecuteModuleConfigs.RemoveAt(i);
            }
        }

        for (int i = DecisionUnitConfigs.Count - 1; i >= 0; i--)
        {
            if (string.Equals(DecisionUnitConfigs[i]?.primaryExecuteModuleId, key, StringComparison.OrdinalIgnoreCase))
            {
                DecisionUnitConfigs.RemoveAt(i);
            }
        }

        EnsureNoneExecuteModuleInstalledIfNeeded();
        SortDecisionUnitConfigs();
        return true;
    }

    public bool AddDecisionUnitConfig(DecisionUnitConfig config, int decisionSlots, int executeModuleSlots)
    {
        if (config == null || UsedDecisionOptimizationSlots >= decisionSlots)
        {
            return false;
        }

        DecisionUnitConfig cloned = config.Clone();
        cloned.primaryExecuteModuleId = NormalizeExecuteModuleId(cloned.primaryExecuteModuleId);
        if (WouldConflictShieldNodeRole(cloned))
        {
            return false;
        }

        if (!HasInstalledExecuteModule(cloned.primaryExecuteModuleId)
            && !DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(cloned.primaryExecuteModuleId)
            && UsedExecuteModuleOptimizationSlots >= executeModuleSlots)
        {
            return false;
        }

        NextDecisionUnitOrdinal++;
        cloned.behaviorId = $"{DraftBehaviorIdPrefix}{NextDecisionUnitOrdinal}";
        cloned.editorOrder = NextDecisionUnitEditorOrder(DecisionUnitConfigs);
        DefaultDecisionUnitConfigs.NormalizeDecisionUnitConfig(cloned, cloned.editorOrder);
        DecisionUnitConfigs.Add(cloned);
        if (!HasInstalledExecuteModule(cloned.primaryExecuteModuleId))
        {
            InstalledExecuteModuleIds.Add(cloned.primaryExecuteModuleId);
            ResolveExecuteModuleConfig(cloned.primaryExecuteModuleId);
        }

        SortDecisionUnitConfigs();
        return true;
    }

    public bool TryUpdateDecisionUnitConfigAt(int index, DecisionUnitConfig config, int executeModuleSlots)
    {
        if (config == null || index < 0 || index >= DecisionUnitConfigs.Count)
        {
            return false;
        }

        DecisionUnitConfig cloned = config.Clone();
        cloned.primaryExecuteModuleId = NormalizeExecuteModuleId(cloned.primaryExecuteModuleId);
        if (WouldConflictShieldNodeRole(cloned, index))
        {
            return false;
        }

        if (!HasInstalledExecuteModule(cloned.primaryExecuteModuleId)
            && !DefaultDecisionUnitConfigs.IsIntrinsicDefaultExecuteModuleId(cloned.primaryExecuteModuleId)
            && UsedExecuteModuleOptimizationSlots >= executeModuleSlots)
        {
            return false;
        }

        DecisionUnitConfigs[index] = cloned;
        DefaultDecisionUnitConfigs.NormalizeDecisionUnitConfig(DecisionUnitConfigs[index], index);
        if (!HasInstalledExecuteModule(cloned.primaryExecuteModuleId))
        {
            InstalledExecuteModuleIds.Add(cloned.primaryExecuteModuleId);
            ResolveExecuteModuleConfig(cloned.primaryExecuteModuleId);
        }

        SortDecisionUnitConfigs();
        return true;
    }

    public bool TryRemoveDecisionUnitAt(int index)
    {
        if (index < 0 || index >= DecisionUnitConfigs.Count)
        {
            return false;
        }

        DecisionUnitConfigs.RemoveAt(index);
        return true;
    }

    public void SortDecisionUnitConfigs()
    {
        if (DecisionUnitConfigs == null)
        {
            return;
        }

        for (int i = 0; i < DecisionUnitConfigs.Count; i++)
        {
            DefaultDecisionUnitConfigs.NormalizeDecisionUnitConfig(DecisionUnitConfigs[i], i);
        }

        if (DecisionUnitConfigs.Count < 2)
        {
            return;
        }

        List<DecisionUnitConfig> sorted = new(DecisionUnitConfigs.Count);
        List<int> consumed = new(DecisionUnitConfigs.Count);
        for (int i = 0; i < DecisionUnitConfigs.Count; i++)
        {
            int bestIndex = -1;
            int bestOrder = int.MaxValue;
            for (int j = 0; j < DecisionUnitConfigs.Count; j++)
            {
                if (consumed.Contains(j))
                {
                    continue;
                }

                int order = DecisionUnitConfigs[j]?.editorOrder ?? int.MaxValue;
                if (bestIndex < 0 || order < bestOrder)
                {
                    bestIndex = j;
                    bestOrder = order;
                }
            }

            if (bestIndex >= 0)
            {
                consumed.Add(bestIndex);
                sorted.Add(DecisionUnitConfigs[bestIndex]);
            }
        }

        DecisionUnitConfigs = sorted;
    }

    public bool TryMoveDecisionUnitAt(int index, int direction)
    {
        if (index < 0
            || index >= DecisionUnitConfigs.Count
            || direction == 0
            || DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(DecisionUnitConfigs[index]))
        {
            return false;
        }

        SortDecisionUnitConfigs();
        int currentIndex = index;
        DecisionUnitConfig moving = DecisionUnitConfigs[index];
        for (int i = 0; i < DecisionUnitConfigs.Count; i++)
        {
            if (DecisionUnitConfigs[i] == moving)
            {
                currentIndex = i;
                break;
            }
        }

        int step = direction < 0 ? -1 : 1;
        int swapIndex = currentIndex + step;
        while (swapIndex >= 0 && swapIndex < DecisionUnitConfigs.Count)
        {
            if (!DefaultDecisionUnitConfigs.IsIntrinsicDefaultDecisionUnit(DecisionUnitConfigs[swapIndex]))
            {
                int tmp = DecisionUnitConfigs[currentIndex].editorOrder;
                DecisionUnitConfigs[currentIndex].editorOrder = DecisionUnitConfigs[swapIndex].editorOrder;
                DecisionUnitConfigs[swapIndex].editorOrder = tmp;
                SortDecisionUnitConfigs();
                return true;
            }

            swapIndex += step;
        }

        return false;
    }

    private static int NextDecisionUnitEditorOrder(IReadOnlyList<DecisionUnitConfig> configs)
    {
        int maxOrder = -1;
        if (configs != null)
        {
            for (int i = 0; i < configs.Count; i++)
            {
                int order = configs[i]?.editorOrder ?? -1;
                if (order > maxOrder && order < int.MaxValue)
                {
                    maxOrder = order;
                }
            }
        }

        return maxOrder + 1;
    }

    public bool WouldConflictShieldNodeRole(DecisionUnitConfig candidate, int replaceIndex = -1) =>
        WouldConflictShieldNodeRole(DecisionUnitConfigs, candidate, replaceIndex);

    public static bool WouldConflictShieldNodeRole(
        IReadOnlyList<DecisionUnitConfig> existingConfigs,
        DecisionUnitConfig candidate,
        int replaceIndex = -1
    )
    {
        string candidateRole = ResolveShieldNodeRole(candidate);
        if (candidateRole == null || existingConfigs == null)
        {
            return false;
        }

        for (int i = 0; i < existingConfigs.Count; i++)
        {
            if (i == replaceIndex)
            {
                continue;
            }

            string existingRole = ResolveShieldNodeRole(existingConfigs[i]);
            if (existingRole != null && !string.Equals(existingRole, candidateRole, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string ResolveShieldNodeRole(DecisionUnitConfig config)
    {
        return DroneShieldNodeDecisionRoleUtility.ResolveRole(config);
    }

    private void EnsureNoneExecuteModuleInstalledIfNeeded()
    {
        if (!HasInstalledExecuteModule("None"))
        {
            InstalledExecuteModuleIds.Add("None");
        }
    }

    private void EnsureExecuteModuleConfigsInitialized()
    {
        for (int i = 0; i < InstalledExecuteModuleConfigs.Count; i++)
        {
            string id = InstalledExecuteModuleConfigs[i]?.id?.Trim();
            if (!string.IsNullOrWhiteSpace(id) && !HasInstalledExecuteModule(id))
            {
                InstalledExecuteModuleIds.Add(id);
            }
        }

        for (int i = 0; i < InstalledExecuteModuleIds.Count; i++)
        {
            string id = NormalizeExecuteModuleId(InstalledExecuteModuleIds[i]);
            InstalledExecuteModuleIds[i] = id;
            bool hasConfig = false;
            for (int j = 0; j < InstalledExecuteModuleConfigs.Count; j++)
            {
                if (string.Equals(InstalledExecuteModuleConfigs[j]?.id, id, StringComparison.OrdinalIgnoreCase))
                {
                    hasConfig = true;
                    break;
                }
            }

            if (!hasConfig)
            {
                InstalledExecuteModuleConfigs.Add(ExecuteModuleRegistry.CreateDefaultConfig(id));
            }
        }
    }

    private static string NormalizeExecuteModuleId(string executeModuleId) =>
        string.IsNullOrWhiteSpace(executeModuleId) ? "None" : executeModuleId.Trim();

    private static List<string> CloneModuleIds(List<string> source)
    {
        List<string> cloned = new(source?.Count ?? 0);
        if (source == null)
        {
            return cloned;
        }

        for (int i = 0; i < source.Count; i++)
        {
            string id = source[i]?.Trim();
            if (!string.IsNullOrWhiteSpace(id))
            {
                cloned.Add(id);
            }
        }

        return cloned;
    }

    private static List<ExecuteModuleConfig> CloneModuleConfigs(List<ExecuteModuleConfig> source)
    {
        List<ExecuteModuleConfig> cloned = new(source?.Count ?? 0);
        if (source == null)
        {
            return cloned;
        }

        for (int i = 0; i < source.Count; i++)
        {
            ExecuteModuleConfig config = source[i]?.Clone();
            if (config != null)
            {
                cloned.Add(config);
            }
        }

        return cloned;
    }

    private static List<DecisionUnitConfig> CloneDecisionUnitConfigs(List<DecisionUnitConfig> source)
    {
        List<DecisionUnitConfig> cloned = new(source?.Count ?? 0);
        if (source == null)
        {
            return cloned;
        }

        for (int i = 0; i < source.Count; i++)
        {
            DecisionUnitConfig config = source[i]?.Clone();
            if (config != null)
            {
                cloned.Add(config);
            }
        }

        return cloned;
    }
}
