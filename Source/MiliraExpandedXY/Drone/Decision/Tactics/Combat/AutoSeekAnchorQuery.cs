using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Demo;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Combat;

public enum AutoSeekAnchorQueryKind
{
    AutoSeekEvaluate,
    AutoSeekSessionRescan,
}

public enum AutoSeekSearchRadiusScanOrder
{
    outer_to_inner,
    inner_to_outer,
    middle_to_outer_inner,
}

public enum AutoSeekInitialScanAngleMode
{
    ExactOrigin,
    Randomize8WayOffset,
    WeightedRetargetSector,
}

public readonly struct AutoSeekRepositionSettings
{
    public const string ShotsBeforeForcedRepositionKey = "module.autoSeekReposition.shotsBeforeForcedReposition";
    public const string ForcedRepositionChancePercentKey = "module.autoSeekReposition.forcedRepositionChancePercent";
    public const string MaxAnchorTravelDirectionalFractionKey = "module.autoSeekReposition.maxAnchorTravelDirectionalFraction";
    public const string WeightedRetargetBaseAnglePercentKey = "module.autoSeekReposition.weightedRetargetBaseAnglePercent";
    public const string WeightedRetargetSameSectorPercentKey = "module.autoSeekReposition.weightedRetargetSameSectorPercent";
    public const string WeightedRetargetAdjacentSectorPercentKey = "module.autoSeekReposition.weightedRetargetAdjacentSectorPercent";
    public const string WeightedRetargetDistantSectorPercentKey = "module.autoSeekReposition.weightedRetargetDistantSectorPercent";

    private const float DefaultForcedRepositionChancePercent = 100f;
    private const float DefaultMaxAnchorTravelDirectionalFraction = 0.8f;
    private const float DefaultWeightedRetargetBaseAnglePercent = 75f;
    private const float DefaultWeightedRetargetSameSectorPercent = 15f;
    private const float DefaultWeightedRetargetAdjacentSectorPercent = 5f;
    private const float DefaultWeightedRetargetDistantSectorPercent = 5f;

    private readonly bool initialized;

    private AutoSeekRepositionSettings(
        int shotsBeforeForcedReposition,
        float forcedRepositionChancePercent,
        float maxAnchorTravelDirectionalFraction,
        float weightedRetargetBaseAnglePercent,
        float weightedRetargetSameSectorPercent,
        float weightedRetargetAdjacentSectorPercent,
        float weightedRetargetDistantSectorPercent
    )
    {
        initialized = true;
        ShotsBeforeForcedReposition = Math.Max(0, shotsBeforeForcedReposition);
        ForcedRepositionChancePercent = Mathf.Clamp(forcedRepositionChancePercent, 0f, 100f);
        MaxAnchorTravelDirectionalFraction = Mathf.Max(0f, maxAnchorTravelDirectionalFraction);
        WeightedRetargetBaseAnglePercent = Mathf.Max(0f, weightedRetargetBaseAnglePercent);
        WeightedRetargetSameSectorPercent = Mathf.Max(0f, weightedRetargetSameSectorPercent);
        WeightedRetargetAdjacentSectorPercent = Mathf.Max(0f, weightedRetargetAdjacentSectorPercent);
        WeightedRetargetDistantSectorPercent = Mathf.Max(0f, weightedRetargetDistantSectorPercent);
    }

    public int ShotsBeforeForcedReposition { get; }

    public float ForcedRepositionChancePercent { get; }

    public float MaxAnchorTravelDirectionalFraction { get; }

    public float WeightedRetargetBaseAnglePercent { get; }

    public float WeightedRetargetSameSectorPercent { get; }

    public float WeightedRetargetAdjacentSectorPercent { get; }

    public float WeightedRetargetDistantSectorPercent { get; }

    public bool ForcedRepositionEnabled =>
        ShotsBeforeForcedReposition > 0 && ForcedRepositionChancePercent > 0f;

    public float ForcedRepositionChance =>
        Mathf.Clamp01((initialized ? ForcedRepositionChancePercent : DefaultForcedRepositionChancePercent) / 100f);

    public int WeightedRetargetCacheKey
    {
        get
        {
            ResolveWeightedRetargetWeights(out float baseWeight, out float sameWeight, out float adjacentWeight, out float distantWeight);
            unchecked
            {
                int hash = Mathf.RoundToInt(baseWeight * 100f);
                hash = (hash * 397) ^ Mathf.RoundToInt(sameWeight * 100f);
                hash = (hash * 397) ^ Mathf.RoundToInt(adjacentWeight * 100f);
                hash = (hash * 397) ^ Mathf.RoundToInt(distantWeight * 100f);
                return hash;
            }
        }
    }

    public static AutoSeekRepositionSettings FromContext(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        ExecuteModuleInstance executeModule = context
            ?.DroneThing
            ?.TryGetComp<Comp_DemoDroneRuntime>()
            ?.ResolveExecuteModule(spec);
        return FromExecuteModule(executeModule);
    }

    public static AutoSeekRepositionSettings FromExecuteModule(ExecuteModuleInstance executeModule) =>
        executeModule == null ? default : executeModule.RuntimeParams.AutoSeekReposition;

    public static AutoSeekRepositionSettings FromConfig(ExecuteModuleConfig config) =>
        new(
            GetInt(config, ShotsBeforeForcedRepositionKey, 0),
            GetFloat(config, ForcedRepositionChancePercentKey, DefaultForcedRepositionChancePercent),
            GetFloat(config, MaxAnchorTravelDirectionalFractionKey, DefaultMaxAnchorTravelDirectionalFraction),
            GetFloat(config, WeightedRetargetBaseAnglePercentKey, DefaultWeightedRetargetBaseAnglePercent),
            GetFloat(config, WeightedRetargetSameSectorPercentKey, DefaultWeightedRetargetSameSectorPercent),
            GetFloat(config, WeightedRetargetAdjacentSectorPercentKey, DefaultWeightedRetargetAdjacentSectorPercent),
            GetFloat(config, WeightedRetargetDistantSectorPercentKey, DefaultWeightedRetargetDistantSectorPercent)
        );

    internal static AutoSeekRepositionSettings FromParameters(
        IReadOnlyDictionary<string, string> parameters,
        string moduleId = null
    ) =>
        new(
            GetInt(parameters, ShotsBeforeForcedRepositionKey, 0, moduleId),
            GetFloat(parameters, ForcedRepositionChancePercentKey, DefaultForcedRepositionChancePercent, moduleId),
            GetFloat(parameters, MaxAnchorTravelDirectionalFractionKey, DefaultMaxAnchorTravelDirectionalFraction, moduleId),
            GetFloat(parameters, WeightedRetargetBaseAnglePercentKey, DefaultWeightedRetargetBaseAnglePercent, moduleId),
            GetFloat(parameters, WeightedRetargetSameSectorPercentKey, DefaultWeightedRetargetSameSectorPercent, moduleId),
            GetFloat(parameters, WeightedRetargetAdjacentSectorPercentKey, DefaultWeightedRetargetAdjacentSectorPercent, moduleId),
            GetFloat(parameters, WeightedRetargetDistantSectorPercentKey, DefaultWeightedRetargetDistantSectorPercent, moduleId)
        );

    public void ResolveWeightedRetargetWeights(
        out float baseWeight,
        out float sameSectorWeight,
        out float adjacentSectorWeight,
        out float distantSectorWeight
    )
    {
        baseWeight = initialized ? WeightedRetargetBaseAnglePercent : DefaultWeightedRetargetBaseAnglePercent;
        sameSectorWeight = initialized ? WeightedRetargetSameSectorPercent : DefaultWeightedRetargetSameSectorPercent;
        adjacentSectorWeight = initialized ? WeightedRetargetAdjacentSectorPercent : DefaultWeightedRetargetAdjacentSectorPercent;
        distantSectorWeight = initialized ? WeightedRetargetDistantSectorPercent : DefaultWeightedRetargetDistantSectorPercent;

        if (baseWeight + sameSectorWeight + adjacentSectorWeight + distantSectorWeight > 0.0001f)
        {
            return;
        }

        baseWeight = DefaultWeightedRetargetBaseAnglePercent;
        sameSectorWeight = DefaultWeightedRetargetSameSectorPercent;
        adjacentSectorWeight = DefaultWeightedRetargetAdjacentSectorPercent;
        distantSectorWeight = DefaultWeightedRetargetDistantSectorPercent;
    }

    private static int GetInt(ExecuteModuleConfig config, string key, int fallback)
    {
        string value = FindParamValue(config, key);
        return int.TryParse(value, out int parsed) ? parsed : fallback;
    }

    private static int GetInt(IReadOnlyDictionary<string, string> parameters, string key, int fallback, string moduleId = null)
    {
        string value = FindParamValue(parameters, key);
        if (int.TryParse(value, out int parsed))
        {
            return parsed;
        }

        return fallback;
    }

    private static float GetFloat(ExecuteModuleConfig config, string key, float fallback)
    {
        string value = FindParamValue(config, key);
        if (float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsed))
        {
            return parsed;
        }

        return float.TryParse(value, out parsed) ? parsed : fallback;
    }

    private static float GetFloat(IReadOnlyDictionary<string, string> parameters, string key, float fallback, string moduleId = null)
    {
        string value = FindParamValue(parameters, key);
        if (float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsed)
            && !float.IsNaN(parsed)
            && !float.IsInfinity(parsed))
        {
            return parsed;
        }

        if (float.TryParse(value, out parsed) && !float.IsNaN(parsed) && !float.IsInfinity(parsed))
        {
            return parsed;
        }

        return fallback;
    }

    private static string FindParamValue(ExecuteModuleConfig config, string key)
    {
        if (config?.parameters == null || string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        for (int i = 0; i < config.parameters.Count; i++)
        {
            DecisionParamEntry entry = config.parameters[i];
            if (string.Equals(entry?.key, key, StringComparison.OrdinalIgnoreCase))
            {
                return entry.value;
            }
        }

        return null;
    }

    private static string FindParamValue(IReadOnlyDictionary<string, string> parameters, string key)
    {
        if (parameters == null || string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        return parameters.TryGetValue(key, out string value) ? value : null;
    }
}

public readonly struct AutoSeekAnchorSearchConstraints
{
    private readonly bool initialized;

    public AutoSeekAnchorSearchConstraints(
        IntVec3 excludedAnchorCell,
        Vector3 distanceOriginPos,
        float maxDistanceFromOriginCells
    )
    {
        initialized = true;
        ExcludedAnchorCell = excludedAnchorCell;
        distanceOriginPos.y = 0f;
        DistanceOriginPos = distanceOriginPos;
        MaxDistanceFromOriginCells = maxDistanceFromOriginCells;
    }

    public IntVec3 ExcludedAnchorCell { get; }

    public Vector3 DistanceOriginPos { get; }

    public float MaxDistanceFromOriginCells { get; }

    public bool HasConstraints =>
        initialized && (ExcludedAnchorCell.IsValid || MaxDistanceFromOriginCells > 0f);

    public bool Accepts(IntVec3 anchorCell, Vector3 anchorPos)
    {
        if (!initialized)
        {
            return true;
        }

        if (ExcludedAnchorCell.IsValid && anchorCell == ExcludedAnchorCell)
        {
            return false;
        }

        if (MaxDistanceFromOriginCells <= 0f)
        {
            return true;
        }

        anchorPos.y = 0f;
        return (anchorPos - DistanceOriginPos).sqrMagnitude
            <= MaxDistanceFromOriginCells * MaxDistanceFromOriginCells;
    }
}

public readonly struct AutoSeekAnchorQueryResult
{
    public readonly bool Found;
    public readonly IntVec3 AnchorCell;
    public readonly Vector3 AnchorPos;
    public readonly IntVec3 SupportCell;
    public readonly float DistanceToTarget;
    public readonly float DesiredDistance;
    public readonly float AttackRangeCells;
    public readonly float AcceptedMinDistance;
    public readonly float AcceptedMaxDistance;
    public readonly float ValidationSlackCells;
    public readonly bool InitialScanUsedWeightedBaseAngle;
    public readonly bool InitialScanUsedWeightedRandomSector;
    public readonly bool UsedStickyOriginReuse;

    public AutoSeekAnchorQueryResult(
        bool found,
        IntVec3 anchorCell,
        float desiredDistance,
        float attackRangeCells,
        float acceptedMinDistance,
        float acceptedMaxDistance,
        float validationSlackCells = AutoSeekAnchorQuery.BaseValidationSlackCells
    )
        : this(
            found,
            anchorCell,
            anchorCell.IsValid ? anchorCell.ToVector3Shifted() : Vector3.zero,
            anchorCell,
            -1f,
            desiredDistance,
            attackRangeCells,
            acceptedMinDistance,
            acceptedMaxDistance,
            validationSlackCells
        )
    {
    }

    public AutoSeekAnchorQueryResult(
        bool found,
        IntVec3 supportCell,
        Vector3 anchorPos,
        IntVec3 anchorCell,
        float distanceToTarget,
        float desiredDistance,
        float attackRangeCells,
        float acceptedMinDistance,
        float acceptedMaxDistance,
        float validationSlackCells,
        bool initialScanUsedWeightedBaseAngle = false,
        bool initialScanUsedWeightedRandomSector = false,
        bool usedStickyOriginReuse = false
    )
    {
        Found = found;
        AnchorCell = anchorCell;
        AnchorPos = new Vector3(anchorPos.x, 0f, anchorPos.z);
        SupportCell = supportCell;
        DistanceToTarget = distanceToTarget;
        DesiredDistance = desiredDistance;
        AttackRangeCells = attackRangeCells;
        AcceptedMinDistance = acceptedMinDistance;
        AcceptedMaxDistance = acceptedMaxDistance;
        ValidationSlackCells = Mathf.Max(0f, validationSlackCells);
        InitialScanUsedWeightedBaseAngle = initialScanUsedWeightedBaseAngle;
        InitialScanUsedWeightedRandomSector = initialScanUsedWeightedRandomSector;
        UsedStickyOriginReuse = usedStickyOriginReuse;
    }

    public AutoSeekAnchorQueryResult WithScanMetadata(
        bool initialScanUsedWeightedBaseAngle,
        bool initialScanUsedWeightedRandomSector,
        bool usedStickyOriginReuse
    )
    {
        return new AutoSeekAnchorQueryResult(
            Found,
            SupportCell,
            AnchorPos,
            AnchorCell,
            DistanceToTarget,
            DesiredDistance,
            AttackRangeCells,
            AcceptedMinDistance,
            AcceptedMaxDistance,
            ValidationSlackCells,
            initialScanUsedWeightedBaseAngle,
            initialScanUsedWeightedRandomSector,
            usedStickyOriginReuse
        );
    }
}

public static class AutoSeekAnchorQuery
{
    public const float BaseValidationSlackCells = 0.5f;
    private const int CacheTtlTicks = 90;
    private const int DefaultMaxContinuousExtensionSteps = 3;
    private const float DefaultOscillationAngleStepDeg = 15f;
    private const float DefaultSearchRadiusStepPercent = 20f;

    private struct CacheKey : IEquatable<CacheKey>
    {
        public int DroneThingId;
        public int TargetThingId;
        public AutoSeekAnchorQueryKind QueryKind;
        public AutoSeekInitialScanAngleMode InitialScanAngleMode;
        public bool AllowStickyOriginReuse;
        public int WeightedRetargetWeightsKey;
        public bool HasOriginCellOverride;
        public int OriginCellOverrideX;
        public int OriginCellOverrideZ;

        public bool Equals(CacheKey other) =>
            DroneThingId == other.DroneThingId
            && TargetThingId == other.TargetThingId
            && QueryKind == other.QueryKind
            && InitialScanAngleMode == other.InitialScanAngleMode
            && AllowStickyOriginReuse == other.AllowStickyOriginReuse
            && WeightedRetargetWeightsKey == other.WeightedRetargetWeightsKey
            && HasOriginCellOverride == other.HasOriginCellOverride
            && OriginCellOverrideX == other.OriginCellOverrideX
            && OriginCellOverrideZ == other.OriginCellOverrideZ;

        public override bool Equals(object obj) => obj is CacheKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = DroneThingId;
                hash = (hash * 397) ^ TargetThingId;
                hash = (hash * 397) ^ (int)QueryKind;
                hash = (hash * 397) ^ (int)InitialScanAngleMode;
                hash = (hash * 397) ^ AllowStickyOriginReuse.GetHashCode();
                hash = (hash * 397) ^ WeightedRetargetWeightsKey;
                hash = (hash * 397) ^ HasOriginCellOverride.GetHashCode();
                hash = (hash * 397) ^ OriginCellOverrideX;
                hash = (hash * 397) ^ OriginCellOverrideZ;
                return hash;
            }
        }
    }

    private struct CacheEntry
    {
        public int Tick;
        public AutoSeekAnchorQueryResult Result;
    }

    private static readonly Dictionary<CacheKey, CacheEntry> CachedResults = new();
    private static readonly List<float> SearchRadiiScratch = new(8);

    public static AutoSeekAnchorQueryResult Describe(
        DroneRuntimeContext context,
        DecisionUnitSpec spec
    )
    {
        float attackRangeCells =
            context
                ?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()
                ?.ResolveExecuteModule(spec)
                ?.Config?.rangeCells ?? 40f;
        attackRangeCells = Mathf.Max(1f, attackRangeCells);

        float desiredDistance = attackRangeCells * 0.5f;
        float acceptedMinDistance = attackRangeCells * 0.1f;
        float acceptedMaxDistance = attackRangeCells * 0.9f;
        float customValidationSlack = spec == null
            ? 0f
            : spec.RuntimeParams.AutoSeek.AnchorValidationSlackCells;
        float validationSlackCells = BaseValidationSlackCells + customValidationSlack;
        return new AutoSeekAnchorQueryResult(
            false,
            IntVec3.Invalid,
            desiredDistance,
            attackRangeCells,
            acceptedMinDistance,
            acceptedMaxDistance,
            validationSlackCells
        );
    }

    public static bool TryFindAnchor(
        DroneRuntimeContext context,
        Thing target,
        DecisionUnitSpec spec,
        AutoSeekAnchorQueryKind queryKind,
        out AutoSeekAnchorQueryResult result,
        bool randomizeInitialScanAngle8Way = false
    )
    {
        return TryFindAnchor(
            context,
            target,
            spec,
            queryKind,
            out result,
            IntVec3.Invalid,
            randomizeInitialScanAngle8Way
                ? AutoSeekInitialScanAngleMode.Randomize8WayOffset
                : AutoSeekInitialScanAngleMode.ExactOrigin
        );
    }

    public static bool TryFindAnchor(
        DroneRuntimeContext context,
        Thing target,
        DecisionUnitSpec spec,
        AutoSeekAnchorQueryKind queryKind,
        out AutoSeekAnchorQueryResult result,
        AutoSeekInitialScanAngleMode initialScanAngleMode
    )
    {
        return TryFindAnchor(
            context,
            target,
            spec,
            queryKind,
            out result,
            IntVec3.Invalid,
            initialScanAngleMode
        );
    }

    public static bool TryFindAnchor(
        DroneRuntimeContext context,
        Thing target,
        DecisionUnitSpec spec,
        AutoSeekAnchorQueryKind queryKind,
        out AutoSeekAnchorQueryResult result,
        IntVec3 originCellOverride,
        bool randomizeInitialScanAngle8Way = false
    )
    {
        return TryFindAnchor(
            context,
            target,
            spec,
            queryKind,
            out result,
            originCellOverride,
            randomizeInitialScanAngle8Way
                ? AutoSeekInitialScanAngleMode.Randomize8WayOffset
                : AutoSeekInitialScanAngleMode.ExactOrigin
        );
    }

    public static bool TryFindAnchor(
        DroneRuntimeContext context,
        Thing target,
        DecisionUnitSpec spec,
        AutoSeekAnchorQueryKind queryKind,
        out AutoSeekAnchorQueryResult result,
        IntVec3 originCellOverride,
        AutoSeekInitialScanAngleMode initialScanAngleMode,
        bool allowStickyOriginReuse = false,
        AutoSeekRepositionSettings repositionSettings = default,
        AutoSeekAnchorSearchConstraints constraints = default
    )
    {
        result = Describe(context, spec);
        ThingWithComps droneThing = context?.DroneThing;
        if (droneThing == null || target == null)
        {
            return false;
        }

        int tick = context.CurrentTick();
        bool hasOriginCellOverride = originCellOverride.IsValid;
        CacheKey key = new()
        {
            DroneThingId = droneThing.thingIDNumber,
            TargetThingId = target.thingIDNumber,
            QueryKind = queryKind,
            InitialScanAngleMode = initialScanAngleMode,
            AllowStickyOriginReuse = allowStickyOriginReuse && hasOriginCellOverride,
            WeightedRetargetWeightsKey = initialScanAngleMode == AutoSeekInitialScanAngleMode.WeightedRetargetSector
                ? repositionSettings.WeightedRetargetCacheKey
                : 0,
            HasOriginCellOverride = hasOriginCellOverride,
            OriginCellOverrideX = hasOriginCellOverride ? originCellOverride.x : 0,
            OriginCellOverrideZ = hasOriginCellOverride ? originCellOverride.z : 0,
        };

        if (
            !constraints.HasConstraints
            && CachedResults.TryGetValue(key, out CacheEntry cached)
            && tick - cached.Tick < CacheTtlTicks
        )
        {
            result = cached.Result;
            return cached.Result.Found;
        }

        AutoSeekAnchorQueryResult anchorQuery = FindCombatAnchorByOscillation(
            context,
            target,
            spec,
            result,
            originCellOverride,
            initialScanAngleMode,
            allowStickyOriginReuse && hasOriginCellOverride,
            repositionSettings,
            constraints
        );
        result = anchorQuery;
        if (!constraints.HasConstraints)
        {
            CachedResults[key] = new CacheEntry { Tick = tick, Result = result };
        }
        return result.Found;
    }

    public static bool IsAnchorUsable(
        DroneRuntimeContext context,
        Thing target,
        IntVec3 anchorCell,
        in AutoSeekAnchorQueryResult query
    )
    {
        if (!anchorCell.IsValid)
        {
            return false;
        }

        return IsAnchorUsable(context, target, anchorCell.ToVector3Shifted(), in query);
    }

    public static bool IsAnchorUsable(
        DroneRuntimeContext context,
        Thing target,
        Vector3 anchorPos,
        in AutoSeekAnchorQueryResult query
    )
    {
        Thing scannerThing = context?.GetScannerThing();
        Map map = scannerThing?.Map;
        return TryEvaluateAnchorCandidate(scannerThing, map, target, anchorPos, in query, out _);
    }

    public static bool TryUseExistingAnchor(
        DroneRuntimeContext context,
        Thing target,
        DecisionUnitSpec spec,
        IntVec3 anchorCell,
        out AutoSeekAnchorQueryResult result
    )
    {
        result = Describe(context, spec);
        if (!anchorCell.IsValid)
        {
            return false;
        }

        Thing scannerThing = context?.GetScannerThing();
        Map map = scannerThing?.Map;
        return TryEvaluateAnchorCandidate(
            scannerThing,
            map,
            target,
            anchorCell.ToVector3Shifted(),
            in result,
            out result
        );
    }

    public static IntVec3 FindCombatAnchorByOscillation(
        Thing target,
        Map map,
        IntVec3 originCell,
        float desiredDistance,
        float attackRangeCells,
        float maxSweepDeg,
        float angleStepDeg,
        int maxContinuousExtensionSteps = DefaultMaxContinuousExtensionSteps,
        bool randomizeInitialScanAngle8Way = false
    )
    {
        if (target == null || map == null || !originCell.IsValid)
        {
            return IntVec3.Invalid;
        }

        List<float> radii = SearchRadiiScratch;
        radii.Clear();
        radii.Add(Mathf.Max(1f, desiredDistance));
        float radiusTolerance = Mathf.Max(1f, desiredDistance * 0.15f);
        AutoSeekAnchorQueryResult query = new(
            false,
            IntVec3.Invalid,
            desiredDistance,
            Mathf.Max(1f, attackRangeCells),
            Mathf.Max(0f, desiredDistance - radiusTolerance),
            Mathf.Min(Mathf.Max(1f, attackRangeCells), desiredDistance + radiusTolerance)
        );
        AutoSeekAnchorQueryResult result = FindCombatAnchorByOscillation(
            null,
            target,
            map,
            originCell,
            radii,
            query,
            maxSweepDeg,
            angleStepDeg,
            maxContinuousExtensionSteps,
            randomizeInitialScanAngle8Way
                ? AutoSeekInitialScanAngleMode.Randomize8WayOffset
                : AutoSeekInitialScanAngleMode.ExactOrigin,
            repositionSettings: default,
            constraints: default
        );
        return result.AnchorCell;
    }

    private static AutoSeekAnchorQueryResult FindCombatAnchorByOscillation(
        DroneRuntimeContext context,
        Thing target,
        DecisionUnitSpec spec,
        AutoSeekAnchorQueryResult query,
        IntVec3 originCellOverride,
        AutoSeekInitialScanAngleMode initialScanAngleMode,
        bool allowStickyOriginReuse,
        AutoSeekRepositionSettings repositionSettings,
        AutoSeekAnchorSearchConstraints constraints,
        int maxContinuousExtensionSteps = DefaultMaxContinuousExtensionSteps
    )
    {
        Thing scannerThing = context?.GetScannerThing();
        Map map = scannerThing?.Map;
        if (scannerThing == null || map == null || target == null)
        {
            return query;
        }

        float angleStepDeg = spec == null
            ? DefaultOscillationAngleStepDeg
            : spec.RuntimeParams.AutoSeek.OscillationAngleStepDeg;
        float maxSweepDeg = spec == null
            ? 180f
            : spec.RuntimeParams.AutoSeek.OscillationMaxSweepDeg;
        List<float> radii = BuildSearchRadii(spec, query);
        return FindCombatAnchorByOscillation(
            scannerThing,
            target,
            map,
            originCellOverride.IsValid ? originCellOverride : context.GetDroneLogicCell(),
            radii,
            query,
            maxSweepDeg,
            angleStepDeg,
            maxContinuousExtensionSteps,
            initialScanAngleMode,
            allowStickyOriginReuse && originCellOverride.IsValid,
            repositionSettings,
            constraints
        );
    }

    private static AutoSeekAnchorQueryResult FindCombatAnchorByOscillation(
        Thing scannerThing,
        Thing target,
        Map map,
        IntVec3 originCell,
        List<float> radii,
        AutoSeekAnchorQueryResult query,
        float maxSweepDeg,
        float angleStepDeg,
        int maxContinuousExtensionSteps,
        AutoSeekInitialScanAngleMode initialScanAngleMode = AutoSeekInitialScanAngleMode.ExactOrigin,
        bool allowStickyOriginReuse = false,
        AutoSeekRepositionSettings repositionSettings = default,
        AutoSeekAnchorSearchConstraints constraints = default
    )
    {
        if (
            target == null
            || map == null
            || !originCell.IsValid
            || radii == null
            || radii.Count == 0
        )
        {
            return query;
        }

        Vector3 targetPos = target.Position.ToVector3Shifted();
        Vector3 originPos = originCell.ToVector3Shifted();
        Vector3 offset = originPos - targetPos;
        offset.y = 0f;
        if (offset.sqrMagnitude < 0.001f)
        {
            offset = Vector3.right;
        }

        float baseAngleDeg = Mathf.Atan2(offset.z, offset.x) * Mathf.Rad2Deg;
        baseAngleDeg = ResolveInitialScanAngle(
            baseAngleDeg,
            initialScanAngleMode,
            repositionSettings,
            out bool usedWeightedBaseAngle
        );
        if (
            allowStickyOriginReuse
            && initialScanAngleMode == AutoSeekInitialScanAngleMode.WeightedRetargetSector
            && usedWeightedBaseAngle
            && TryEvaluateAnchorCandidate(
                scannerThing,
                map,
                target,
                originPos,
                in query,
                out AutoSeekAnchorQueryResult stickyCandidate
            )
            && constraints.Accepts(stickyCandidate.AnchorCell, stickyCandidate.AnchorPos)
        )
        {
            return stickyCandidate.WithScanMetadata(
                initialScanUsedWeightedBaseAngle: true,
                initialScanUsedWeightedRandomSector: false,
                usedStickyOriginReuse: true
            );
        }

        bool weighted = initialScanAngleMode == AutoSeekInitialScanAngleMode.WeightedRetargetSector;

        int sweepSteps = Mathf.Max(0, Mathf.FloorToInt(maxSweepDeg / angleStepDeg));
        for (int radiusIndex = 0; radiusIndex < radii.Count; radiusIndex++)
        {
            float radius = radii[radiusIndex];
            for (int sweepIndex = 0; sweepIndex <= sweepSteps; sweepIndex++)
            {
                if (
                    TryResolveExtendedOscillationCandidate(
                        scannerThing,
                        target,
                        map,
                        targetPos,
                        baseAngleDeg,
                        angleStepDeg,
                        sweepIndex,
                        1,
                        sweepSteps,
                        radius,
                        query,
                        maxContinuousExtensionSteps,
                        constraints,
                        out AutoSeekAnchorQueryResult candidate
                    )
                )
                {
                    return candidate.WithScanMetadata(
                        initialScanUsedWeightedBaseAngle: weighted && usedWeightedBaseAngle,
                        initialScanUsedWeightedRandomSector: weighted && !usedWeightedBaseAngle,
                        usedStickyOriginReuse: false
                    );
                }

                if (sweepIndex <= 0)
                {
                    continue;
                }

                if (
                    TryResolveExtendedOscillationCandidate(
                        scannerThing,
                        target,
                        map,
                        targetPos,
                        baseAngleDeg,
                        angleStepDeg,
                        sweepIndex,
                        -1,
                        sweepSteps,
                        radius,
                        query,
                        maxContinuousExtensionSteps,
                        constraints,
                        out candidate
                    )
                )
                {
                    return candidate.WithScanMetadata(
                        initialScanUsedWeightedBaseAngle: weighted && usedWeightedBaseAngle,
                        initialScanUsedWeightedRandomSector: weighted && !usedWeightedBaseAngle,
                        usedStickyOriginReuse: false
                    );
                }
            }
        }

        return query;
    }

    private static float ResolveInitialScanAngle(
        float baseAngleDeg,
        AutoSeekInitialScanAngleMode initialScanAngleMode,
        AutoSeekRepositionSettings repositionSettings,
        out bool usedWeightedBaseAngle
    )
    {
        usedWeightedBaseAngle = false;
        if (initialScanAngleMode == AutoSeekInitialScanAngleMode.Randomize8WayOffset)
        {
            return baseAngleDeg + Rand.RangeInclusive(0, 7) * 45f;
        }

        if (initialScanAngleMode != AutoSeekInitialScanAngleMode.WeightedRetargetSector)
        {
            return baseAngleDeg;
        }

        repositionSettings.ResolveWeightedRetargetWeights(
            out float baseWeight,
            out float sameSectorWeight,
            out float adjacentSectorWeight,
            out float distantSectorWeight
        );
        float totalWeight = baseWeight + sameSectorWeight + adjacentSectorWeight + distantSectorWeight;
        float roll = Rand.Value * totalWeight;
        if (roll < baseWeight)
        {
            usedWeightedBaseAngle = true;
            return baseAngleDeg;
        }

        float normalized = baseAngleDeg % 360f;
        if (normalized < 0f)
        {
            normalized += 360f;
        }

        int sector = Mathf.FloorToInt((normalized + 22.5f) / 45f) % 8;
        roll -= baseWeight;
        if (roll < sameSectorWeight)
        {
            return RandomAngleInSector(sector);
        }

        roll -= sameSectorWeight;
        if (roll < adjacentSectorWeight)
        {
            int adjacentOffset = Rand.Value < 0.5f ? -1 : 1;
            return RandomAngleInSector((sector + adjacentOffset + 8) % 8);
        }

        int skipped = Rand.RangeInclusive(0, 4);
        int candidate = 0;
        for (int i = 0; i < 8; i++)
        {
            int distance = Mathf.Abs(i - sector);
            int wrappedDistance = Mathf.Min(distance, 8 - distance);
            if (wrappedDistance <= 1)
            {
                continue;
            }

            if (candidate == skipped)
            {
                return RandomAngleInSector(i);
            }

            candidate++;
        }

        return baseAngleDeg;
    }

    private static float RandomAngleInSector(int sector)
    {
        return sector * 45f + Rand.Range(-22.5f, 22.5f);
    }

    private static List<float> BuildSearchRadii(DecisionUnitSpec spec, in AutoSeekAnchorQueryResult query)
    {
        List<float> radii = SearchRadiiScratch;
        radii.Clear();
        float attackRangeCells = query.AttackRangeCells;
        if (attackRangeCells <= 0f)
        {
            radii.Add(Mathf.Max(1f, query.DesiredDistance));
            return radii;
        }

        float minRadius = Mathf.Clamp(query.AcceptedMinDistance, 0f, attackRangeCells);
        float maxRadius = Mathf.Clamp(query.AcceptedMaxDistance, 0f, attackRangeCells);
        if (minRadius > maxRadius)
        {
            (minRadius, maxRadius) = (maxRadius, minRadius);
        }

        float stepPercent = spec == null
            ? DefaultSearchRadiusStepPercent
            : spec.RuntimeParams.AutoSeek.SearchRadiusStepPercent;
        float stepCells = Mathf.Max(0.1f, attackRangeCells * stepPercent * 0.01f);
        AutoSeekSearchRadiusScanOrder scanOrder = spec == null
            ? AutoSeekSearchRadiusScanOrder.middle_to_outer_inner
            : spec.RuntimeParams.AutoSeek.SearchRadiusScanOrder;

        if (scanOrder == AutoSeekSearchRadiusScanOrder.outer_to_inner)
        {
            for (float radius = maxRadius; radius >= minRadius; radius -= stepCells)
            {
                float clamped = Mathf.Clamp(radius, 1f, attackRangeCells);
                if (radii.Count == 0 || Mathf.Abs(radii[radii.Count - 1] - clamped) > 0.001f)
                {
                    radii.Add(clamped);
                }
            }
        }
        else if (scanOrder == AutoSeekSearchRadiusScanOrder.inner_to_outer)
        {
            for (float radius = minRadius; radius <= maxRadius; radius += stepCells)
            {
                float clamped = Mathf.Clamp(radius, 1f, attackRangeCells);
                if (radii.Count == 0 || Mathf.Abs(radii[radii.Count - 1] - clamped) > 0.001f)
                {
                    radii.Add(clamped);
                }
            }
        }
        else
        {
            float middleRadius = Mathf.Clamp(query.DesiredDistance, minRadius, maxRadius);
            middleRadius = Mathf.Clamp(middleRadius, 1f, attackRangeCells);
            radii.Add(middleRadius);
            bool addedMinClampedRadius = Mathf.Abs(middleRadius - 1f) <= 0.001f;

            for (
                float offset = stepCells;
                middleRadius + offset <= maxRadius || middleRadius - offset >= minRadius;
                offset += stepCells
            )
            {
                if (middleRadius + offset <= maxRadius)
                {
                    float clamped = Mathf.Clamp(middleRadius + offset, 1f, attackRangeCells);
                    if (
                        radii.Count == 0
                        || Mathf.Abs(radii[radii.Count - 1] - clamped) > 0.001f
                    )
                    {
                        radii.Add(clamped);
                    }
                }

                if (middleRadius - offset >= minRadius)
                {
                    float clamped = Mathf.Clamp(middleRadius - offset, 1f, attackRangeCells);
                    if (clamped <= 1f + 0.001f && addedMinClampedRadius)
                    {
                        continue;
                    }

                    if (
                        radii.Count == 0
                        || Mathf.Abs(radii[radii.Count - 1] - clamped) > 0.001f
                    )
                    {
                        radii.Add(clamped);
                        addedMinClampedRadius = clamped <= 1f + 0.001f;
                    }
                }
            }
        }

        if (radii.Count == 0)
        {
            radii.Add(Mathf.Clamp(query.DesiredDistance, Mathf.Max(1f, minRadius), attackRangeCells));
        }

        return radii;
    }

    private static bool TryResolveExtendedOscillationCandidate(
        Thing scannerThing,
        Thing target,
        Map map,
        Vector3 targetPos,
        float baseAngleDeg,
        float angleStepDeg,
        int firstValidStep,
        int directionSign,
        int maxSweepSteps,
        float radius,
        AutoSeekAnchorQueryResult query,
        int maxContinuousExtensionSteps,
        AutoSeekAnchorSearchConstraints constraints,
        out AutoSeekAnchorQueryResult candidate
    )
    {
        candidate = query;
        maxContinuousExtensionSteps = Mathf.Max(0, maxContinuousExtensionSteps);
        int validCount = 0;
        for (
            int step = firstValidStep;
            step <= Mathf.Min(maxSweepSteps, firstValidStep + maxContinuousExtensionSteps);
            step++
        )
        {
            if (
                !TryResolveOscillationCandidate(
                    scannerThing,
                    target,
                    map,
                    targetPos,
                    baseAngleDeg + directionSign * step * angleStepDeg,
                    radius,
                    query,
                    constraints,
                    out AutoSeekAnchorQueryResult resolved
                )
            )
            {
                break;
            }

            validCount++;
            if (validCount == 1 || Rand.RangeInclusive(1, validCount) == 1)
            {
                candidate = resolved;
            }
        }

        return validCount > 0;
    }

    private static bool TryResolveOscillationCandidate(
        Thing scannerThing,
        Thing target,
        Map map,
        Vector3 targetPos,
        float angleDeg,
        float radius,
        AutoSeekAnchorQueryResult query,
        AutoSeekAnchorSearchConstraints constraints,
        out AutoSeekAnchorQueryResult candidate
    )
    {
        float angleRad = angleDeg * Mathf.Deg2Rad;
        Vector3 world =
            targetPos + new Vector3(Mathf.Cos(angleRad), 0f, Mathf.Sin(angleRad)) * radius;
        return TryEvaluateAnchorCandidate(scannerThing, map, target, world, in query, out candidate)
            && constraints.Accepts(candidate.AnchorCell, candidate.AnchorPos);
    }

    private static bool TryEvaluateAnchorCandidate(
        Thing scannerThing,
        Map map,
        Thing target,
        Vector3 anchorPos,
        in AutoSeekAnchorQueryResult query,
        out AutoSeekAnchorQueryResult result
    )
    {
        anchorPos.y = 0f;
        bool mapOk = map != null;
        bool targetOk = target != null;
        IntVec3 supportCell = anchorPos.ToIntVec3();
        bool supportValid = supportCell.IsValid;
        bool inBounds = mapOk && supportValid && supportCell.InBounds(map);
        bool walkable = mapOk && inBounds && supportCell.Walkable(map);
        Vector3 targetPos = targetOk ? target.Position.ToVector3Shifted() : Vector3.zero;
        targetPos.y = 0f;
        float distance = targetOk ? HorizontalDistance(anchorPos, targetPos) : -1f;
        float validationMinDistance = Mathf.Max(0f, query.AcceptedMinDistance - query.ValidationSlackCells);
        float validationMaxDistance = Mathf.Min(query.AttackRangeCells, query.AcceptedMaxDistance + query.ValidationSlackCells);
        bool distanceOk =
            distance >= validationMinDistance
            && distance <= validationMaxDistance;
        bool accepted =
            mapOk
            && targetOk
            && supportValid
            && inBounds
            && walkable
            && distanceOk
            && GenSight.LineOfSight(supportCell, target.Position, map);
        result = new AutoSeekAnchorQueryResult(
            accepted,
            supportCell,
            anchorPos,
            supportCell,
            distance,
            query.DesiredDistance,
            query.AttackRangeCells,
            query.AcceptedMinDistance,
            query.AcceptedMaxDistance,
            query.ValidationSlackCells
        );
        return accepted;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
