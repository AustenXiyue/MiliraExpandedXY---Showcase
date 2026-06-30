using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;

namespace MiliraExpandedXY.Drone.Decision;

public enum DroneOwnerDraftRequirement
{
    Any,
    DraftedOnly,
    UndraftedOnly
}

public enum DecisionUnitShieldNodeRole
{
    None,
    Hub,
    Subgroup
}

public sealed class DecisionUnitSpec
{
    public DecisionUnitSpec(
        string behaviorId,
        string tacticId,
        string primaryExecuteModuleId,
        IReadOnlyList<string> secondaryExecuteModuleIds,
        int tier,
        int editorOrder,
        IReadOnlyDictionary<string, string> @params,
        float computeConsumption,
        float executePowerCostMultiplier,
        DroneOwnerDraftRequirement ownerDraftRequirement = DroneOwnerDraftRequirement.Any
    )
    {
        BehaviorId = behaviorId;
        TacticId = tacticId;
        PrimaryExecuteModuleId = primaryExecuteModuleId;
        SecondaryExecuteModuleIds = secondaryExecuteModuleIds ?? new List<string>();
        Tier = ClampTier(tier);
        EditorOrder = editorOrder < 0 ? int.MaxValue : editorOrder;
        Params = @params ?? new Dictionary<string, string>();
        ComputeConsumption = computeConsumption;
        ExecutePowerCostMultiplier = executePowerCostMultiplier;
        OwnerDraftRequirement = ownerDraftRequirement;
        RuntimeParams = new DecisionUnitRuntimeParams(BehaviorId, TacticId, PrimaryExecuteModuleId, Params);
        ShieldNodeRole = RuntimeParams.ShieldNode.Role;
    }

    public string BehaviorId { get; }

    public string TacticId { get; }

    public string PrimaryExecuteModuleId { get; }

    public IReadOnlyList<string> SecondaryExecuteModuleIds { get; }

    public int Tier { get; }

    public int EditorOrder { get; }

    public float ComputeConsumption { get; }

    public float ExecutePowerCostMultiplier { get; }

    public DroneOwnerDraftRequirement OwnerDraftRequirement { get; }

    public IReadOnlyDictionary<string, string> Params { get; }

    public DecisionUnitRuntimeParams RuntimeParams { get; }

    public DecisionUnitShieldNodeRole ShieldNodeRole { get; }

    public bool IsShieldNodeProjectionSpec => ShieldNodeRole != DecisionUnitShieldNodeRole.None;

    public int GetInt(string key, int defaultValue) => Params.GetInt(BehaviorId, key, defaultValue);

    public float GetFloat(string key, float defaultValue) => Params.GetFloat(BehaviorId, key, defaultValue);

    public bool GetBool(string key, bool defaultValue) => Params.GetBool(BehaviorId, key, defaultValue);

    public TEnum GetEnum<TEnum>(string key, TEnum defaultValue)
        where TEnum : struct => Params.GetEnum(BehaviorId, key, defaultValue);

    private static int ClampTier(int value)
    {
        if (value < 0)
        {
            return 0;
        }

        return value > 99 ? 99 : value;
    }
}

public readonly struct DecisionUnitRuntimeParams
{
    public DecisionUnitRuntimeParams(
        string behaviorId,
        string tacticId,
        string primaryExecuteModuleId,
        IReadOnlyDictionary<string, string> parameters
    )
    {
        AutoSeek = new DecisionUnitAutoSeekRuntimeParams(behaviorId, parameters);
        ShieldNode = new DecisionUnitShieldNodeRuntimeParams(behaviorId, tacticId, primaryExecuteModuleId, parameters);
        ReturnHome = new DecisionUnitReturnHomeRuntimeParams(behaviorId, parameters);
        Pierce = new DecisionUnitPierceRuntimeParams(behaviorId, parameters);
        SustainedPierce = new DecisionUnitSustainedPierceRuntimeParams(behaviorId, parameters);
        PersonalShield = new DecisionUnitPersonalShieldRuntimeParams(behaviorId, parameters);
        Construction = new DecisionUnitConstructionRuntimeParams(behaviorId, parameters);
        Tend = new DecisionUnitTendRuntimeParams(behaviorId, parameters);
        GarrisonThreat = new DecisionUnitGarrisonThreatRuntimeParams(behaviorId, parameters);
        SonicSuppression = new DecisionUnitSonicSuppressionRuntimeParams(behaviorId, parameters);
    }

    public DecisionUnitAutoSeekRuntimeParams AutoSeek { get; }

    public DecisionUnitShieldNodeRuntimeParams ShieldNode { get; }

    public DecisionUnitReturnHomeRuntimeParams ReturnHome { get; }

    public DecisionUnitPierceRuntimeParams Pierce { get; }

    public DecisionUnitSustainedPierceRuntimeParams SustainedPierce { get; }

    public DecisionUnitPersonalShieldRuntimeParams PersonalShield { get; }

    public DecisionUnitConstructionRuntimeParams Construction { get; }

    public DecisionUnitTendRuntimeParams Tend { get; }

    public DecisionUnitGarrisonThreatRuntimeParams GarrisonThreat { get; }

    public DecisionUnitSonicSuppressionRuntimeParams SonicSuppression { get; }
}

public readonly struct DecisionUnitAutoSeekRuntimeParams
{
    private const string AutonomousTargetingEnabledKey = "tactic.autoSeekBasic.autonomousTargetingEnabled";
    private const string OwnerFollowTargetPriorityKey = "tactic.autoSeekBasic.ownerFollowTargetPriority";
    private const string OwnerThreatPriorityKey = "tactic.autoSeekBasic.ownerThreatPriority";
    private const string AnchorValidationSlackCellsKey = "tactic.autoSeekBasic.anchorValidationSlackCells";
    private const string OscillationAngleStepDegKey = "tactic.autoSeekBasic.oscillationAngleStepDeg";
    private const string OscillationMaxSweepDegKey = "tactic.autoSeekBasic.oscillationMaxSweepDeg";
    private const string SearchRadiusStepPercentKey = "tactic.autoSeekBasic.searchRadiusStepPercent";
    private const string SearchRadiusScanOrderKey = "tactic.autoSeekBasic.searchRadiusScanOrder";

    public DecisionUnitAutoSeekRuntimeParams(string behaviorId, IReadOnlyDictionary<string, string> parameters)
    {
        AutonomousTargetingEnabled = parameters.GetBool(behaviorId, AutonomousTargetingEnabledKey, true);
        OwnerFollowTargetPriority = parameters.GetBool(behaviorId, OwnerFollowTargetPriorityKey, false);
        OwnerThreatPriority = parameters.GetBool(behaviorId, OwnerThreatPriorityKey, false);
        AnchorValidationSlackCells = Clamp(parameters.GetFloat(behaviorId, AnchorValidationSlackCellsKey, 0f), 0f, 2f);
        OscillationAngleStepDeg = Clamp(parameters.GetFloat(behaviorId, OscillationAngleStepDegKey, 15f), 0.1f, 180f);
        OscillationMaxSweepDeg = Clamp(parameters.GetFloat(behaviorId, OscillationMaxSweepDegKey, 180f), 0f, 180f);
        SearchRadiusStepPercent = Math.Max(0.1f, parameters.GetFloat(behaviorId, SearchRadiusStepPercentKey, 20f));
        SearchRadiusScanOrder = parameters.GetEnum(
            behaviorId,
            SearchRadiusScanOrderKey,
            AutoSeekSearchRadiusScanOrder.middle_to_outer_inner
        );
    }

    public bool AutonomousTargetingEnabled { get; }

    public bool OwnerFollowTargetPriority { get; }

    public bool OwnerThreatPriority { get; }

    public float AnchorValidationSlackCells { get; }

    public float OscillationAngleStepDeg { get; }

    public float OscillationMaxSweepDeg { get; }

    public float SearchRadiusStepPercent { get; }

    public AutoSeekSearchRadiusScanOrder SearchRadiusScanOrder { get; }

    private static float Clamp(float value, float min, float max) => Math.Min(Math.Max(value, min), max);
}

public readonly struct DecisionUnitShieldNodeRuntimeParams
{
    private const string ManualModeKey = "tactic.shieldNode.manualMode";
    private const string PreferLowMemberCountKey = "tactic.shieldNode.preferLowMemberCount";
    private const string MaxOwnerDistanceCellsKey = "tactic.shieldNode.maxOwnerDistanceCells";
    private const string MaxCandidateDistanceCellsKey = "tactic.shieldNode.maxCandidateDistanceCells";
    private const string NodeRadiusCellsKey = "tactic.shieldNode.nodeRadiusCells";
    private const string MaxMembersKey = "tactic.shieldNode.maxMembers";
    private const string StrengthPerDroneKey = "tactic.shieldNode.strengthPerDrone";
    private const string RechargePerDronePerTickKey = "tactic.shieldNode.rechargePerDronePerTick";
    private const string BreakPenaltyKey = "tactic.shieldNode.breakPenalty";
    private const string CreateArrivalDistanceCellsKey = "tactic.shieldNode.createArrivalDistanceCells";
    private const string RefreshIntervalTicksKey = "tactic.shieldNode.refreshIntervalTicks";
    private const string OrbitEdgeInsetCellsKey = "tactic.shieldNode.orbitEdgeInsetCells";
    private const string OrbitHeadingLookAheadCellsKey = "tactic.shieldNode.orbitHeadingLookAheadCells";

    public DecisionUnitShieldNodeRuntimeParams(
        string behaviorId,
        string tacticId,
        string primaryExecuteModuleId,
        IReadOnlyDictionary<string, string> parameters
    )
    {
        Role = ResolveRole(behaviorId, tacticId, primaryExecuteModuleId, parameters);
        PreferLowMemberCount = parameters.GetBool(behaviorId, PreferLowMemberCountKey, true);
        MaxOwnerDistanceCells = Math.Max(0f, parameters.GetFloat(behaviorId, MaxOwnerDistanceCellsKey, 36f));
        MaxCandidateDistanceCells = Math.Max(0f, parameters.GetFloat(behaviorId, MaxCandidateDistanceCellsKey, 50f));
        NodeRadiusCells = Math.Max(0.5f, parameters.GetFloat(behaviorId, NodeRadiusCellsKey, 7.5f));
        MaxMembers = Clamp(parameters.GetInt(behaviorId, MaxMembersKey, 6), 1, 6);
        StrengthPerDrone = Math.Max(1f, parameters.GetFloat(behaviorId, StrengthPerDroneKey, 1000f));
        RechargePerDronePerTick = Math.Max(0.01f, parameters.GetFloat(behaviorId, RechargePerDronePerTickKey, 1f));
        BreakPenalty = Math.Max(0f, parameters.GetFloat(behaviorId, BreakPenaltyKey, 1500f));
        CreateArrivalDistanceCells = Math.Max(0.05f, parameters.GetFloat(behaviorId, CreateArrivalDistanceCellsKey, 0.75f));
        RefreshIntervalTicks = Math.Max(1, parameters.GetInt(behaviorId, RefreshIntervalTicksKey, 30));
        OrbitEdgeInsetCells = Math.Max(0f, parameters.GetFloat(behaviorId, OrbitEdgeInsetCellsKey, 1f));
        OrbitHeadingLookAheadCells = Math.Max(0.1f, parameters.GetFloat(behaviorId, OrbitHeadingLookAheadCellsKey, 1f));
    }

    public DecisionUnitShieldNodeRole Role { get; }

    public bool PreferLowMemberCount { get; }

    public float MaxOwnerDistanceCells { get; }

    public float MaxCandidateDistanceCells { get; }

    public float NodeRadiusCells { get; }

    public int MaxMembers { get; }

    public float StrengthPerDrone { get; }

    public float RechargePerDronePerTick { get; }

    public float BreakPenalty { get; }

    public float CreateArrivalDistanceCells { get; }

    public int RefreshIntervalTicks { get; }

    public float OrbitEdgeInsetCells { get; }

    public float OrbitHeadingLookAheadCells { get; }

    private static DecisionUnitShieldNodeRole ResolveRole(
        string behaviorId,
        string tacticId,
        string primaryExecuteModuleId,
        IReadOnlyDictionary<string, string> parameters
    )
    {
        if (!string.Equals(primaryExecuteModuleId?.Trim(), "ShieldNodeProjection", StringComparison.OrdinalIgnoreCase))
        {
            return DecisionUnitShieldNodeRole.None;
        }

        string tactic = tacticId?.Trim();
        if (string.Equals(tactic, "ManualShieldNodeProjection", StringComparison.OrdinalIgnoreCase))
        {
            return DecisionUnitShieldNodeRole.Hub;
        }

        if (string.Equals(tactic, "AutoShieldNodeProjection", StringComparison.OrdinalIgnoreCase))
        {
            return DecisionUnitShieldNodeRole.Subgroup;
        }

        if (string.Equals(tactic, "ShieldNodeProjection", StringComparison.OrdinalIgnoreCase))
        {
            return parameters.GetBool(behaviorId, ManualModeKey, false)
                ? DecisionUnitShieldNodeRole.Hub
                : DecisionUnitShieldNodeRole.Subgroup;
        }

        return DecisionUnitShieldNodeRole.None;
    }

    private static int Clamp(int value, int min, int max) => Math.Min(Math.Max(value, min), max);
}

public readonly struct DecisionUnitReturnHomeRuntimeParams
{
    private const string ArrivalRadiusCellsKey = "tactic.returnHome.arrivalRadiusCells";
    private const string TimeoutTicksKey = "tactic.returnHome.timeoutTicks";

    public DecisionUnitReturnHomeRuntimeParams(string behaviorId, IReadOnlyDictionary<string, string> parameters)
    {
        ArrivalRadiusCells = Math.Max(0.1f, parameters.GetFloat(behaviorId, ArrivalRadiusCellsKey, 1.5f));
        SoftTimeoutTicks = Math.Max(1, parameters.GetInt(behaviorId, TimeoutTicksKey, 1800));
        ForcedTimeoutTicks = Math.Max(1, parameters.GetInt(behaviorId, TimeoutTicksKey, 3600));
    }

    public float ArrivalRadiusCells { get; }

    public int SoftTimeoutTicks { get; }

    public int ForcedTimeoutTicks { get; }
}

public readonly struct DecisionUnitPierceRuntimeParams
{
    private const string CandidateRadiusCellsKey = "tactic.pierce.candidateRadiusCells";
    private const string MaxHostilesInWindowKey = "tactic.pierce.maxHostilesInWindow";
    private const string ClusterLinkDistCellsKey = "tactic.pierce.clusterLinkDistCells";
    private const string MinClusterSizeKey = "tactic.pierce.minClusterSize";
    private const string CorridorWidthCellsKey = "tactic.pierce.corridorWidthCells";
    private const string CorridorDirectionCountKey = "tactic.pierce.corridorDirectionCount";
    private const string CorridorOffsetStepsKey = "tactic.pierce.corridorOffsetSteps";
    private const string TopExecutableCandidatesKey = "tactic.pierce.topExecutableCandidates";
    private const string MaxDistCellsKey = "tactic.pierce.maxDistCells";
    private const string PrepDistanceCellsKey = "tactic.pierce.prepDistanceCells";
    private const string AfterDistanceCellsKey = "tactic.pierce.afterDistanceCells";
    private const string CooldownTicksKey = "tactic.pierce.cooldownTicks";
    private const string ChainAfterPierceEnabledKey = "tactic.pierce.chainAfterPierceEnabled";
    private const string ChainProbeIntervalTicksKey = "tactic.pierce.chainProbeIntervalTicks";
    private const string ChainCurrentScoreMinBestPercentKey = "tactic.pierce.chainCurrentScoreMinBestPercent";

    public DecisionUnitPierceRuntimeParams(string behaviorId, IReadOnlyDictionary<string, string> parameters)
    {
        CandidateRadiusCells = parameters.GetFloat(behaviorId, CandidateRadiusCellsKey, 50f);
        MaxHostilesInWindow = parameters.GetInt(behaviorId, MaxHostilesInWindowKey, 48);
        ClusterLinkDistCells = parameters.GetFloat(behaviorId, ClusterLinkDistCellsKey, 4f);
        MinClusterSize = parameters.GetInt(behaviorId, MinClusterSizeKey, 2);
        CorridorWidthCells = parameters.GetFloat(behaviorId, CorridorWidthCellsKey, 3f);
        CorridorDirectionCount = parameters.GetInt(behaviorId, CorridorDirectionCountKey, 16);
        CorridorOffsetSteps = parameters.GetInt(behaviorId, CorridorOffsetStepsKey, 1);
        TopExecutableCandidates = parameters.GetInt(behaviorId, TopExecutableCandidatesKey, 4);
        MaxDistCells = parameters.GetInt(behaviorId, MaxDistCellsKey, 10);
        PrepDistanceCells = parameters.GetFloat(behaviorId, PrepDistanceCellsKey, 50f);
        AfterDistanceCells = parameters.GetFloat(behaviorId, AfterDistanceCellsKey, 50f);
        CooldownTicks = parameters.GetInt(behaviorId, CooldownTicksKey, 60);
        ChainAfterPierceEnabled = parameters.GetBool(behaviorId, ChainAfterPierceEnabledKey, true);
        ChainProbeIntervalTicks = Math.Max(1, parameters.GetInt(behaviorId, ChainProbeIntervalTicksKey, 20));
        ChainCurrentScoreMinBestPercent = Math.Max(0f, parameters.GetFloat(behaviorId, ChainCurrentScoreMinBestPercentKey, 50f));
    }

    public float CandidateRadiusCells { get; }

    public int MaxHostilesInWindow { get; }

    public float ClusterLinkDistCells { get; }

    public int MinClusterSize { get; }

    public float CorridorWidthCells { get; }

    public int CorridorDirectionCount { get; }

    public int CorridorOffsetSteps { get; }

    public int TopExecutableCandidates { get; }

    public int MaxDistCells { get; }

    public float PrepDistanceCells { get; }

    public float AfterDistanceCells { get; }

    public int CooldownTicks { get; }

    public bool ChainAfterPierceEnabled { get; }

    public int ChainProbeIntervalTicks { get; }

    public float ChainCurrentScoreMinBestPercent { get; }
}

public readonly struct DecisionUnitSustainedPierceRuntimeParams
{
    private const string MaxOwnerCellsFromAnchorKey = "tactic.sustainedPierce.maxOwnerCellsFromAnchor";
    private const string RequireOwnerLineOfSightKey = "tactic.sustainedPierce.requireOwnerLineOfSight";
    private const string NoTargetExitTicksKey = "tactic.sustainedPierce.noTargetExitTicks";
    private const string TargetRescanCooldownTicksKey = "tactic.sustainedPierce.targetRescanCooldownTicks";
    private const string OverrunDistanceCellsKey = "tactic.sustainedPierce.overrunDistanceCells";
    private const string OrbitAngularSpeedDegPerSecondKey = "tactic.sustainedPierce.orbitAngularSpeedDegPerSecond";
    private const string OrbitRepathIntervalTicksKey = "tactic.sustainedPierce.orbitRepathIntervalTicks";
    private const string ReleaseDistanceCellsKey = "tactic.sustainedPierce.releaseDistanceCells";
    private const string FlightEndReachDistanceCellsKey = "tactic.sustainedPierce.flightEndReachDistanceCells";

    public DecisionUnitSustainedPierceRuntimeParams(string behaviorId, IReadOnlyDictionary<string, string> parameters)
    {
        MaxOwnerCellsFromAnchor = parameters.GetFloat(behaviorId, MaxOwnerCellsFromAnchorKey, -1f);
        RequireOwnerLineOfSight = parameters.GetBool(behaviorId, RequireOwnerLineOfSightKey, false);
        NoTargetExitTicks = Math.Max(1, parameters.GetInt(behaviorId, NoTargetExitTicksKey, 120));
        TargetRescanCooldownTicks = Math.Max(1, parameters.GetInt(behaviorId, TargetRescanCooldownTicksKey, 30));
        float overrunDistanceCells = parameters.GetFloat(behaviorId, OverrunDistanceCellsKey, 30f);
        OverrunDistanceCells = Math.Max(0f, overrunDistanceCells);
        OrbitRadiusCells = Math.Max(1f, overrunDistanceCells);
        OrbitAngularSpeedDegPerSecond = parameters.GetFloat(behaviorId, OrbitAngularSpeedDegPerSecondKey, 15f);
        OrbitRepathIntervalTicks = Math.Max(1, parameters.GetInt(behaviorId, OrbitRepathIntervalTicksKey, 8));
        ReleaseDistanceCells = Math.Max(0.1f, parameters.GetFloat(behaviorId, ReleaseDistanceCellsKey, 1.25f));
        FlightEndReachDistanceCells = Math.Max(0.1f, parameters.GetFloat(behaviorId, FlightEndReachDistanceCellsKey, 1.5f));
    }

    public float MaxOwnerCellsFromAnchor { get; }

    public bool RequireOwnerLineOfSight { get; }

    public int NoTargetExitTicks { get; }

    public int TargetRescanCooldownTicks { get; }

    public float OverrunDistanceCells { get; }

    public float OrbitRadiusCells { get; }

    public float OrbitAngularSpeedDegPerSecond { get; }

    public int OrbitRepathIntervalTicks { get; }

    public float ReleaseDistanceCells { get; }

    public float FlightEndReachDistanceCells { get; }
}

public readonly struct DecisionUnitPersonalShieldRuntimeParams
{
    private const string MaxCandidateDistanceCellsKey = "tactic.shield.maxCandidateDistanceCells";
    private const string SameFactionOnlyKey = "tactic.shield.sameFactionOnly";
    private const string PrioritizeDownedTargetsKey = "tactic.shield.prioritizeDownedTargets";
    private const string AllowDownedRetargetKey = "tactic.shield.allowDownedRetarget";
    private const string RefreshIntervalTicksKey = "tactic.shield.refreshIntervalTicks";
    private const string DownedRetargetScanIntervalTicksKey = "tactic.shield.downedRetargetScanIntervalTicks";
    private const string MaxShieldDistanceCellsKey = "tactic.shield.maxShieldDistanceCells";
    private const string ClaimRefreshTtlTicksKey = "tactic.shield.claimRefreshTtlTicks";

    public DecisionUnitPersonalShieldRuntimeParams(string behaviorId, IReadOnlyDictionary<string, string> parameters)
    {
        MaxCandidateDistanceCells = Math.Max(0f, parameters.GetFloat(behaviorId, MaxCandidateDistanceCellsKey, 50f));
        SameFactionOnly = parameters.GetBool(behaviorId, SameFactionOnlyKey, true);
        PrioritizeDownedTargets = parameters.GetBool(behaviorId, PrioritizeDownedTargetsKey, true);
        AllowDownedRetarget = parameters.GetBool(behaviorId, AllowDownedRetargetKey, true);
        int refreshTicks = parameters.GetInt(behaviorId, RefreshIntervalTicksKey, int.MinValue);
        HasRefreshIntervalTicksOverride = refreshTicks != int.MinValue;
        RefreshIntervalTicks = HasRefreshIntervalTicksOverride ? Math.Max(1, refreshTicks) : 30;
        DownedRetargetScanIntervalTicks = Math.Max(1, parameters.GetInt(behaviorId, DownedRetargetScanIntervalTicksKey, 30));
        MaxShieldDistanceCells = Math.Max(0.1f, parameters.GetFloat(behaviorId, MaxShieldDistanceCellsKey, 2.2f));
        ClaimRefreshTtlTicks = Math.Max(30, parameters.GetInt(behaviorId, ClaimRefreshTtlTicksKey, 90));
    }

    public float MaxCandidateDistanceCells { get; }

    public bool SameFactionOnly { get; }

    public bool PrioritizeDownedTargets { get; }

    public bool AllowDownedRetarget { get; }

    public bool HasRefreshIntervalTicksOverride { get; }

    public int RefreshIntervalTicks { get; }

    public int DownedRetargetScanIntervalTicks { get; }

    public float MaxShieldDistanceCells { get; }

    public int ClaimRefreshTtlTicks { get; }
}

public readonly struct DecisionUnitConstructionRuntimeParams
{
    private const string AllClaimedPriorityMultiplierKey = "tactic.construction.allClaimedPriorityMultiplier";
    private const string MaxCandidateDistanceCellsKey = "tactic.construction.maxCandidateDistanceCells";
    private const string AnchorSearchRadiusCellsKey = "tactic.construction.anchorSearchRadiusCells";
    private const string MinAnchorDistanceCellsKey = "tactic.construction.minAnchorDistanceCells";
    private const string MaxAnchorExecuteDistanceCellsKey = "tactic.construction.maxAnchorExecuteDistanceCells";
    private const string ClaimRefreshTtlTicksKey = "tactic.construction.claimRefreshTtlTicks";

    public DecisionUnitConstructionRuntimeParams(string behaviorId, IReadOnlyDictionary<string, string> parameters)
    {
        AllClaimedPriorityMultiplier = Clamp01(parameters.GetFloat(behaviorId, AllClaimedPriorityMultiplierKey, 0.25f));
        MaxCandidateDistanceCells = Math.Max(0f, parameters.GetFloat(behaviorId, MaxCandidateDistanceCellsKey, 50f));
        AnchorSearchRadiusCells = Math.Max(1, parameters.GetInt(behaviorId, AnchorSearchRadiusCellsKey, 8));
        MinAnchorDistanceCells = Math.Max(0f, parameters.GetFloat(behaviorId, MinAnchorDistanceCellsKey, 2f));
        MaxAnchorExecuteDistanceCells = Math.Max(0.1f, parameters.GetFloat(behaviorId, MaxAnchorExecuteDistanceCellsKey, 1.2f));
        ClaimRefreshTtlTicks = Math.Max(30, parameters.GetInt(behaviorId, ClaimRefreshTtlTicksKey, 90));
    }

    public float AllClaimedPriorityMultiplier { get; }

    public float MaxCandidateDistanceCells { get; }

    public int AnchorSearchRadiusCells { get; }

    public float MinAnchorDistanceCells { get; }

    public float MaxAnchorExecuteDistanceCells { get; }

    public int ClaimRefreshTtlTicks { get; }

    private static float Clamp01(float value) => Math.Min(Math.Max(value, 0f), 1f);
}

public readonly struct DecisionUnitTendRuntimeParams
{
    private const float DefaultMaxTreatDistanceCells = 4.9f;
    private const string UseUntendedWoundCountTierBonusKey = "tactic.tend.useUntendedWoundCountTierBonus";
    private const string UntendedWoundTierBonusKey = "tactic.tend.untendedWoundTierBonus";
    private const string UseBleedOutUrgencyTierBonusKey = "tactic.tend.useBleedOutUrgencyTierBonus";
    private const string BleedOutUrgencyTierBonusPerHourKey = "tactic.tend.bleedOutUrgencyTierBonusPerHour";
    private const string AllClaimedPriorityMultiplierKey = "tactic.tend.allClaimedPriorityMultiplier";
    private const string MaxCandidateDistanceCellsKey = "tactic.tend.maxCandidateDistanceCells";
    private const string MaxTreatDistanceCellsKey = "tactic.tend.maxTreatDistanceCells";
    private const string ClaimRefreshTtlTicksKey = "tactic.tend.claimRefreshTtlTicks";
    private const string MedicalTendFullQualityBlacklistTicksKey = "tactic.tend.medicalTendFullQualityBlacklistTicks";

    public DecisionUnitTendRuntimeParams(string behaviorId, IReadOnlyDictionary<string, string> parameters)
    {
        UseUntendedWoundCountTierBonus = parameters.GetBool(behaviorId, UseUntendedWoundCountTierBonusKey, true);
        UntendedWoundTierBonus = Math.Max(0, parameters.GetInt(behaviorId, UntendedWoundTierBonusKey, 1));
        UseBleedOutUrgencyTierBonus = parameters.GetBool(behaviorId, UseBleedOutUrgencyTierBonusKey, true);
        BleedOutUrgencyTierBonusPerHour = Math.Max(0, parameters.GetInt(behaviorId, BleedOutUrgencyTierBonusPerHourKey, 1));
        AllClaimedPriorityMultiplier = Clamp01(parameters.GetFloat(behaviorId, AllClaimedPriorityMultiplierKey, 0.25f));
        MaxCandidateDistanceCells = Math.Max(0f, parameters.GetFloat(behaviorId, MaxCandidateDistanceCellsKey, 50f));
        MaxTreatDistanceCells = Math.Max(
            DefaultMaxTreatDistanceCells,
            parameters.GetFloat(behaviorId, MaxTreatDistanceCellsKey, DefaultMaxTreatDistanceCells)
        );
        ClaimRefreshTtlTicks = Math.Max(30, parameters.GetInt(behaviorId, ClaimRefreshTtlTicksKey, 90));
        MedicalTendFullQualityBlacklistTicks = Math.Max(1, parameters.GetInt(behaviorId, MedicalTendFullQualityBlacklistTicksKey, 1200));
    }

    public bool UseUntendedWoundCountTierBonus { get; }

    public int UntendedWoundTierBonus { get; }

    public bool UseBleedOutUrgencyTierBonus { get; }

    public int BleedOutUrgencyTierBonusPerHour { get; }

    public float AllClaimedPriorityMultiplier { get; }

    public float MaxCandidateDistanceCells { get; }

    public float MaxTreatDistanceCells { get; }

    public int ClaimRefreshTtlTicks { get; }

    public int MedicalTendFullQualityBlacklistTicks { get; }

    private static float Clamp01(float value) => Math.Min(Math.Max(value, 0f), 1f);
}

public readonly struct DecisionUnitGarrisonThreatRuntimeParams
{
    private const string SusRingKey = "tactic.garrison.susRingCells";
    private const string DangerRingKey = "tactic.garrison.dangerRingCells";
    private const string DangerTierBonusKey = "tactic.garrison.dangerTierBonus";
    private const string LegacySusRingKey = "tactic.combat.ownerMidRingCells";
    private const string LegacyDangerRingKey = "tactic.combat.ownerCloseRingCells";

    public DecisionUnitGarrisonThreatRuntimeParams(string behaviorId, IReadOnlyDictionary<string, string> parameters)
    {
        float legacySusRing = parameters.GetFloat(behaviorId, LegacySusRingKey, 12f);
        float legacyDangerRing = parameters.GetFloat(behaviorId, LegacyDangerRingKey, 6f);
        SusRingCells = Math.Max(0f, GetConfiguredFloat(parameters, behaviorId, SusRingKey, legacySusRing));
        DangerRingCells = Math.Min(Math.Max(GetConfiguredFloat(parameters, behaviorId, DangerRingKey, legacyDangerRing), 0f), SusRingCells);
        DangerTierBonus = Math.Max(0, GetConfiguredInt(parameters, behaviorId, DangerTierBonusKey, 1));
    }

    public float SusRingCells { get; }

    public float DangerRingCells { get; }

    public int DangerTierBonus { get; }

    private static float GetConfiguredFloat(
        IReadOnlyDictionary<string, string> parameters,
        string behaviorId,
        string key,
        float defaultValue
    ) =>
        parameters.TryGet(key, out _) ? parameters.GetFloat(behaviorId, key, defaultValue) : defaultValue;

    private static int GetConfiguredInt(
        IReadOnlyDictionary<string, string> parameters,
        string behaviorId,
        string key,
        int defaultValue
    ) =>
        parameters.TryGet(key, out _) ? parameters.GetInt(behaviorId, key, defaultValue) : defaultValue;
}

public readonly struct DecisionUnitSonicSuppressionRuntimeParams
{
    private const string SeverityThresholdKey = "tactic.sonicSuppression.smartSeverityThreshold";
    private const string RequirePsylinkKey = "tactic.sonicSuppression.requirePsylink";

    public DecisionUnitSonicSuppressionRuntimeParams(string behaviorId, IReadOnlyDictionary<string, string> parameters)
    {
        SmartSeverityThreshold = Math.Min(Math.Max(parameters.GetFloat(behaviorId, SeverityThresholdKey, 0.5f), 0f), 1f);
        RequirePsylink = parameters.GetBool(behaviorId, RequirePsylinkKey, false);
    }

    public float SmartSeverityThreshold { get; }

    public bool RequirePsylink { get; }
}
