using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

/// <summary>
/// 妗舵壂/骞垮煙鎺ユ晫锛氬湪瀹夸富鎺ユ垬璺濈鍐呭瓨鍦ㄦ晫瀵规椂閫変腑锛岄绛濅細璇濅娇鐢ㄧ洰鏍囩幆杈圭紭閿氱偣锟?
/// </summary>
/// <remarks>娉ㄥ唽 Id 锟?<c>AutoSeekBasic</c>锟?/remarks>
internal sealed class AutoSeekBasicTacticModule : IDroneTacticModule
{
    private const int BlacklistTicks = 180;
    private const int MaxAutoSeekHostileCandidates = 8;
    private const float TargetSearchDistance = 50f;

    /// <inheritdoc />
    public string Id => "AutoSeekBasic";

    /// <inheritdoc />
    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (TryResolveManualAutoSeekTarget(runtime, context, spec, out _, out _, out _))
        {
            return 99;
        }

        if (runtime != null && !runtime.IsModuleAutoTargetEnabled(spec?.PrimaryExecuteModuleId))
        {
            return 0;
        }

        if (!IsAutonomousTargetingEnabled(spec))
        {
            Predicate<Pawn> targetFilter = ExecuteModuleTargetFilterUtility.Resolve(context, spec);
            return TryResolveAutoSeekCandidate(
                context,
                spec,
                targetFilter,
                includeHostileTurrets: false,
                out Thing resolved
            ) && resolved is Pawn
                ? spec.Tier
                : 0;
        }

        Predicate<Pawn> autoTargetFilter = ExecuteModuleTargetFilterUtility.Resolve(context, spec);
        bool includeHostileTurrets = ExecuteModuleThingTargetUtility.Resolve(context, spec) != null;
        return TryResolveAutoSeekCandidate(
            context,
            spec,
            autoTargetFilter,
            includeHostileTurrets,
            out _
        ) ? spec.Tier : 0;
    }

    /// <inheritdoc />
    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (TryResolveManualAutoSeekTarget(runtime, context, spec, out Thing manualResolved, out AutoSeekAnchorQueryResult manualQuery, out Predicate<Pawn> manualTargetFilter))
        {
            context.TempTarget = manualResolved as Pawn;
            context.TempThingTarget = manualResolved;
            return new AutoSeekBasicTacticSession(
                spec,
                manualResolved,
                manualQuery.AnchorPos,
                manualTargetFilter,
                manualMode: true,
                manualModuleId: spec?.PrimaryExecuteModuleId
            );
        }

        if (runtime != null && !runtime.IsModuleAutoTargetEnabled(spec?.PrimaryExecuteModuleId))
        {
            return null;
        }

        if (!IsAutonomousTargetingEnabled(spec))
        {
            Predicate<Pawn> guardTargetFilter = ExecuteModuleTargetFilterUtility.Resolve(context, spec);
            if (!TryResolveAutoSeekCandidate(
                    context,
                    spec,
                    guardTargetFilter,
                    includeHostileTurrets: false,
                    out Thing guardResolved
                )
                || guardResolved is not Pawn guardTarget)
            {
                return null;
            }

            context.TempTarget = guardTarget;
            context.TempThingTarget = guardTarget;
            return new OwnerGuardKiteTacticSession(spec, guardTarget, targetFilter: guardTargetFilter);
        }

        if (!TryResolveAutoSeekTarget(context, spec, out Thing resolved, out AutoSeekAnchorQueryResult query, out Predicate<Pawn> targetFilter))
        {
            return null;
        }

        context.TempTarget = resolved as Pawn;
        context.TempThingTarget = resolved;
        return new AutoSeekBasicTacticSession(spec, resolved, query.AnchorPos, targetFilter);
    }

    private static bool TryResolveManualAutoSeekTarget(
        Comp_DemoDroneRuntime runtime,
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out Thing resolved,
        out AutoSeekAnchorQueryResult query,
        out Predicate<Pawn> targetFilter
    )
    {
        resolved = null;
        query = default;
        targetFilter = null;
        if (runtime?.TryGetManualDecisionUnitTarget(spec, out Thing manualTarget) != true)
        {
            return false;
        }

        if (!TryResolveManualAutoSeekTarget(context, spec, manualTarget, out resolved, out query, out targetFilter))
        {
            runtime.ClearManualDecisionUnitTarget(spec);
            return false;
        }

        return true;
    }

    internal static bool TryResolveManualAutoSeekTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        Thing manualTarget,
        out Thing resolved,
        out AutoSeekAnchorQueryResult query,
        out Predicate<Pawn> targetFilter
    )
    {
        resolved = null;
        query = default;
        targetFilter = ExecuteModuleTargetFilterUtility.Resolve(context, spec);
        if (!IsValidManualAutoSeekTarget(context, spec, manualTarget, targetFilter))
        {
            targetFilter = null;
            return false;
        }

        AutoSeekRepositionSettings repositionSettings = AutoSeekRepositionSettings.FromContext(context, spec);
        if (!AutoSeekAnchorQuery.TryFindAnchor(
                context,
                manualTarget,
                spec,
                AutoSeekAnchorQueryKind.AutoSeekEvaluate,
                out query,
                IntVec3.Invalid,
                AutoSeekInitialScanAngleMode.WeightedRetargetSector,
                repositionSettings: repositionSettings
            ))
        {
            targetFilter = null;
            return false;
        }

        resolved = manualTarget;
        return true;
    }

    private static bool IsValidManualAutoSeekTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        Thing target,
        Predicate<Pawn> targetFilter
    )
    {
        if (context?.DroneThing == null
            || target == null
            || !context.IsThingHostileTarget(target)
            || target is Pawn { Downed: true })
        {
            return false;
        }

        if (target is Pawn pawn)
        {
            return !pawn.IsPsychologicallyInvisible()
                && (targetFilter == null || targetFilter(pawn));
        }

        return ExecuteModuleThingTargetUtility.Resolve(context, spec) != null;
    }

    internal static bool TryResolveAutoSeekTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out Thing resolved,
        out AutoSeekAnchorQueryResult query,
        out Predicate<Pawn> targetFilter,
        IntVec3? originAnchorOverride = null,
        bool allowRandomSectorRetarget = true,
        bool useTargetOccupancy = true
    )
    {
        return TryResolveAutoSeekTarget(
            context,
            spec,
            out resolved,
            out query,
            out targetFilter,
            out _,
            originAnchorOverride,
            allowRandomSectorRetarget,
            useTargetOccupancy
        );
    }

    internal static bool TryResolveAutoSeekTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out Thing resolved,
        out AutoSeekAnchorQueryResult query,
        out Predicate<Pawn> targetFilter,
        out bool randomSectorDeferred,
        IntVec3? originAnchorOverride = null,
        bool allowRandomSectorRetarget = true,
        bool useTargetOccupancy = true
    )
    {
        resolved = null;
        query = default;
        targetFilter = null;
        randomSectorDeferred = false;
        if (context?.DroneThing == null)
        {
            return false;
        }

        targetFilter = ExecuteModuleTargetFilterUtility.Resolve(context, spec);
        int nowTick = context.CurrentTick();
        IntVec3 originAnchor = originAnchorOverride ?? IntVec3.Invalid;
        bool hasOriginAnchor = originAnchor.IsValid;
        bool includeHostileTurrets = ExecuteModuleThingTargetUtility.Resolve(context, spec) != null;
        AutoSeekRepositionSettings repositionSettings = AutoSeekRepositionSettings.FromContext(context, spec);
        int firstPriorityTargetId = -1;
        int secondPriorityTargetId = -1;
        List<Thing> candidates = new();

        if (TryResolveOwnerFollowPriorityTarget(context, spec, targetFilter, nowTick, out Thing priorityTarget))
        {
            firstPriorityTargetId = priorityTarget.thingIDNumber;
            candidates.Add(priorityTarget);
        }

        if (TryResolveOwnerThreatPriorityTarget(context, spec, targetFilter, nowTick, out Thing threatTarget))
        {
            secondPriorityTargetId = threatTarget.thingIDNumber;
            if (secondPriorityTargetId != firstPriorityTargetId)
            {
                candidates.Add(threatTarget);
            }
        }

        List<Thing> hostiles = CombatThreatQueries.GetHostileTargetsInWindowSortedByDroneDistance(
            context,
            TargetSearchDistance,
            includeHostileTurrets: includeHostileTurrets,
            maxResults: MaxAutoSeekHostileCandidates
        );
        for (int i = 0; i < hostiles.Count; i++)
        {
            Thing candidate = hostiles[i];
            if (candidate?.thingIDNumber == firstPriorityTargetId
                || candidate?.thingIDNumber == secondPriorityTargetId
                || !IsCandidateEligible(context, candidate, targetFilter, nowTick))
            {
                continue;
            }

            candidates.Add(candidate);
        }

        return useTargetOccupancy
            ? TryResolveOccupancyPreferredCandidate(
                context,
                spec,
                candidates,
                originAnchor,
                hasOriginAnchor,
                allowRandomSectorRetarget,
                nowTick,
                repositionSettings,
                out resolved,
                out query,
                ref randomSectorDeferred
            )
            : TryResolveFirstAnchorCandidate(
                context,
                spec,
                candidates,
                originAnchor,
                hasOriginAnchor,
                allowRandomSectorRetarget,
                nowTick,
                repositionSettings,
                out resolved,
                out query,
                ref randomSectorDeferred
            );
    }

    internal static bool IsAutonomousTargetingEnabled(DecisionUnitSpec spec) =>
        spec == null || spec.RuntimeParams.AutoSeek.AutonomousTargetingEnabled;

    internal static bool IsOwnerFollowTargetPriorityEnabled(DecisionUnitSpec spec) =>
        spec != null && spec.RuntimeParams.AutoSeek.OwnerFollowTargetPriority;

    private static bool TryResolveFirstAnchorCandidate(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        List<Thing> candidates,
        IntVec3 originAnchor,
        bool hasOriginAnchor,
        bool allowRandomSectorRetarget,
        int nowTick,
        AutoSeekRepositionSettings repositionSettings,
        out Thing resolved,
        out AutoSeekAnchorQueryResult query,
        ref bool randomSectorDeferred
    )
    {
        resolved = null;
        query = default;
        if (candidates == null)
        {
            return false;
        }

        for (int i = 0; i < candidates.Count; i++)
        {
            Thing candidate = candidates[i];
            if (TryResolveCandidateAnchor(
                    context,
                    spec,
                    candidate,
                    originAnchor,
                    hasOriginAnchor,
                    allowRandomSectorRetarget,
                    nowTick,
                    repositionSettings,
                    out query,
                    ref randomSectorDeferred
                ))
            {
                resolved = candidate;
                return true;
            }
        }

        return false;
    }

    private static bool TryResolveOccupancyPreferredCandidate(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        List<Thing> candidates,
        IntVec3 originAnchor,
        bool hasOriginAnchor,
        bool allowRandomSectorRetarget,
        int nowTick,
        AutoSeekRepositionSettings repositionSettings,
        out Thing resolved,
        out AutoSeekAnchorQueryResult query,
        ref bool randomSectorDeferred
    )
    {
        resolved = null;
        query = default;
        if (candidates == null || candidates.Count == 0)
        {
            return false;
        }

        float allowance = DroneTargetOccupancyUtility.ResolveAllowance(context, spec);
        for (int i = 0; i < candidates.Count; i++)
        {
            Thing candidate = candidates[i];
            if (DroneTargetOccupancyUtility.GetOccupiedScore(context, candidate) > allowance)
            {
                continue;
            }

            if (TryResolveCandidateAnchor(
                    context,
                    spec,
                    candidate,
                    originAnchor,
                    hasOriginAnchor,
                    allowRandomSectorRetarget,
                    nowTick,
                    repositionSettings,
                    out query,
                    ref randomSectorDeferred
                ))
            {
                resolved = candidate;
                return true;
            }
        }

        Thing bestFallback = null;
        AutoSeekAnchorQueryResult bestQuery = default;
        float bestScore = float.MaxValue;
        for (int i = 0; i < candidates.Count; i++)
        {
            Thing candidate = candidates[i];
            if (AutoSeekTargetBlacklist.IsBlacklisted(context.DroneThing, candidate, nowTick))
            {
                continue;
            }

            float score = DroneTargetOccupancyUtility.GetOccupiedScore(context, candidate);
            if (bestFallback != null && score >= bestScore - 0.0001f)
            {
                continue;
            }

            if (!TryResolveCandidateAnchor(
                    context,
                    spec,
                    candidate,
                    originAnchor,
                    hasOriginAnchor,
                    allowRandomSectorRetarget,
                    nowTick,
                    repositionSettings,
                    out AutoSeekAnchorQueryResult candidateQuery,
                    ref randomSectorDeferred
                ))
            {
                continue;
            }

            bestFallback = candidate;
            bestQuery = candidateQuery;
            bestScore = score;
        }

        if (bestFallback == null)
        {
            return false;
        }

        resolved = bestFallback;
        query = bestQuery;
        return true;
    }

    private static bool TryResolveAutoSeekCandidate(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        Predicate<Pawn> targetFilter,
        bool includeHostileTurrets,
        out Thing resolved
    )
    {
        resolved = null;
        if (context?.DroneThing == null)
        {
            return false;
        }

        int nowTick = context.CurrentTick();
        if (TryResolveOwnerFollowPriorityTarget(context, spec, targetFilter, nowTick, out resolved))
        {
            return true;
        }

        if (TryResolveOwnerThreatPriorityTarget(context, spec, targetFilter, nowTick, out resolved))
        {
            return true;
        }

        List<Thing> hostiles = CombatThreatQueries.GetHostileTargetsInWindowSortedByDroneDistance(
            context,
            TargetSearchDistance,
            includeHostileTurrets: includeHostileTurrets,
            maxResults: MaxAutoSeekHostileCandidates
        );
        for (int i = 0; i < hostiles.Count; i++)
        {
            Thing candidate = hostiles[i];
            if (!IsCandidateEligible(context, candidate, targetFilter, nowTick))
            {
                continue;
            }

            resolved = candidate;
            return true;
        }

        return false;
    }

    private static bool TryResolveOwnerFollowPriorityTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        Predicate<Pawn> targetFilter,
        int nowTick,
        out Thing resolved
    )
    {
        resolved = null;
        if (!IsOwnerFollowTargetPriorityEnabled(spec))
        {
            return false;
        }

        Pawn target = OwnerFollowCombatTargets.ResolveOwnerFollowAttackTarget(context, targetFilter: targetFilter);
        if (!IsCandidateEligible(context, target, targetFilter, nowTick))
        {
            return false;
        }

        resolved = target;
        return true;
    }

    private static bool TryResolveOwnerThreatPriorityTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        Predicate<Pawn> targetFilter,
        int nowTick,
        out Thing resolved
    )
    {
        resolved = null;
        if (spec == null || !spec.RuntimeParams.AutoSeek.OwnerThreatPriority)
        {
            return false;
        }

        GarrisonThreatQueryResult threat = GarrisonThreatLogic.Resolve(context, spec);
        Pawn target = threat.Target;
        if (!threat.Found || !IsCandidateEligible(context, target, targetFilter, nowTick))
        {
            return false;
        }

        resolved = target;
        return true;
    }

    private static bool IsCandidateEligible(
        DroneRuntimeContext context,
        Thing candidate,
        Predicate<Pawn> targetFilter,
        int nowTick
    )
    {
        if (candidate == null
            || context?.DroneThing == null
            || !context.IsThingHostileTarget(candidate)
            || candidate is Pawn { Downed: true }
            || candidate is Pawn candidatePawn
                && (candidatePawn.IsPsychologicallyInvisible()
                    || targetFilter != null && !targetFilter(candidatePawn)))
        {
            return false;
        }

        return !AutoSeekTargetBlacklist.IsBlacklisted(context.DroneThing, candidate, nowTick);
    }

    private static bool TryResolveCandidateAnchor(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        Thing candidate,
        IntVec3 originAnchor,
        bool hasOriginAnchor,
        bool allowRandomSectorRetarget,
        int nowTick,
        AutoSeekRepositionSettings repositionSettings,
        out AutoSeekAnchorQueryResult query,
        ref bool randomSectorDeferred
    )
    {
        query = default;
        if (candidate == null)
        {
            return false;
        }

        if (hasOriginAnchor && !allowRandomSectorRetarget)
        {
            if (AutoSeekAnchorQuery.TryUseExistingAnchor(
                    context,
                    candidate,
                    spec,
                    originAnchor,
                    out query
                )
                || AutoSeekAnchorQuery.TryFindAnchor(
                    context,
                    candidate,
                    spec,
                    AutoSeekAnchorQueryKind.AutoSeekEvaluate,
                    out query,
                    originAnchor,
                    AutoSeekInitialScanAngleMode.ExactOrigin
                ))
            {
                return true;
            }

            randomSectorDeferred = true;
            return false;
        }

        if (AutoSeekAnchorQuery.TryFindAnchor(
                context,
                candidate,
                spec,
                AutoSeekAnchorQueryKind.AutoSeekEvaluate,
                out query,
                originAnchor,
                AutoSeekInitialScanAngleMode.WeightedRetargetSector,
                allowStickyOriginReuse: hasOriginAnchor,
                repositionSettings: repositionSettings
            ))
        {
            return true;
        }

        AutoSeekTargetBlacklist.AddBlacklist(context.DroneThing, candidate, nowTick + BlacklistTicks);
        return false;
    }
}

internal sealed class AutoSeekSonicSuppressionTacticModule : IDroneTacticModule
{
    public string Id => "AutoSeekSonicSuppression";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (TryResolveManualSonicSuppressionTarget(runtime, context, spec, out _, out _))
        {
            return 99;
        }

        if (runtime != null && !runtime.IsModuleAutoTargetEnabled(spec?.PrimaryExecuteModuleId))
        {
            return 0;
        }

        return SonicSuppressionTargetingUtility.TryResolveTarget(context, spec, out _, out _)
            ? spec.Tier
            : 0;
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (TryResolveManualSonicSuppressionTarget(runtime, context, spec, out Pawn manualTarget, out AutoSeekAnchorQueryResult manualQuery))
        {
            context.TempTarget = manualTarget;
            return new AutoSeekSonicSuppressionTacticSession(
                spec,
                manualTarget,
                manualQuery.AnchorPos,
                manualMode: true,
                manualModuleId: spec?.PrimaryExecuteModuleId
            );
        }

        if (runtime != null && !runtime.IsModuleAutoTargetEnabled(spec?.PrimaryExecuteModuleId))
        {
            return null;
        }

        if (!SonicSuppressionTargetingUtility.TryResolveTarget(context, spec, out Pawn resolved, out AutoSeekAnchorQueryResult query))
        {
            return null;
        }

        context.TempTarget = resolved;
        return new AutoSeekSonicSuppressionTacticSession(spec, resolved, query.AnchorPos);
    }

    private static bool TryResolveManualSonicSuppressionTarget(
        Comp_DemoDroneRuntime runtime,
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out Pawn resolved,
        out AutoSeekAnchorQueryResult query
    )
    {
        resolved = null;
        query = default;
        if (runtime?.TryGetManualDecisionUnitTarget(spec, out Thing manualTarget) != true)
        {
            return false;
        }

        if (!TryResolveManualSonicSuppressionTarget(context, spec, manualTarget, out resolved, out query))
        {
            runtime.ClearManualDecisionUnitTarget(spec);
            return false;
        }

        return true;
    }

    internal static bool TryResolveManualSonicSuppressionTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        Thing manualTarget,
        out Pawn resolved,
        out AutoSeekAnchorQueryResult query
    )
    {
        resolved = null;
        query = default;
        Predicate<Pawn> targetFilter = ExecuteModuleTargetFilterUtility.Resolve(context, spec);
        if (manualTarget is not Pawn pawn || !IsValidManualSonicSuppressionTarget(context, pawn, targetFilter))
        {
            return false;
        }

        AutoSeekRepositionSettings repositionSettings = AutoSeekRepositionSettings.FromContext(context, spec);
        if (!AutoSeekAnchorQuery.TryFindAnchor(
                context,
                pawn,
                spec,
                AutoSeekAnchorQueryKind.AutoSeekEvaluate,
                out query,
                IntVec3.Invalid,
                AutoSeekInitialScanAngleMode.WeightedRetargetSector,
                repositionSettings: repositionSettings
            ))
        {
            return false;
        }

        resolved = pawn;
        return true;
    }

    private static bool IsValidManualSonicSuppressionTarget(
        DroneRuntimeContext context,
        Pawn target,
        Predicate<Pawn> targetFilter
    ) =>
        context != null
        && target != null
        && context.IsPawnHostileTarget(target)
        && !target.Downed
        && !target.IsPsychologicallyInvisible()
        && (targetFilter == null || targetFilter(target));
}

internal readonly struct SonicSuppressionTargetingSettings
{
    public SonicSuppressionTargetingSettings(float smartSeverityThreshold, bool requirePsylink)
    {
        SmartSeverityThreshold = Mathf.Clamp01(smartSeverityThreshold);
        RequirePsylink = requirePsylink;
    }

    public float SmartSeverityThreshold { get; }

    public bool RequirePsylink { get; }

    public static SonicSuppressionTargetingSettings FromSpec(DecisionUnitSpec spec)
    {
        DecisionUnitSonicSuppressionRuntimeParams sonic = spec?.RuntimeParams.SonicSuppression
            ?? new DecisionUnitSonicSuppressionRuntimeParams(null, null);
        return new SonicSuppressionTargetingSettings(
            sonic.SmartSeverityThreshold,
            sonic.RequirePsylink
        );
    }
}

internal static class SonicSuppressionTargetingUtility
{
    private const int BlacklistTicks = 90;
    private const float TargetSearchDistance = 50f;
    private const string SonicSuppressionDefName = "MEXY_SonicSuppression";

    private static readonly List<SonicSuppressionCandidate> Candidates = new(64);
    private static HediffDef sonicSuppressionDef;

    private static HediffDef SonicSuppressionDef =>
        sonicSuppressionDef ??= DefDatabase<HediffDef>.GetNamedSilentFail(SonicSuppressionDefName);

    public static bool TryResolveTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out Pawn resolved,
        out AutoSeekAnchorQueryResult query
    )
    {
        resolved = null;
        query = default;
        if (context?.DroneThing == null || spec == null)
        {
            return false;
        }

        SonicSuppressionTargetingSettings settings = SonicSuppressionTargetingSettings.FromSpec(spec);
        AutoSeekRepositionSettings repositionSettings = AutoSeekRepositionSettings.FromContext(context, spec);
        Candidates.Clear();
        int nowTick = context.CurrentTick();
        List<Pawn> hostiles = CombatThreatQueries.GetHostilesInWindowSortedByDroneDistance(context, TargetSearchDistance);
        for (int i = 0; i < hostiles.Count; i++)
        {
            Pawn candidate = hostiles[i];
            if (!context.IsPawnHostileTarget(candidate)
                || candidate.Downed
                || candidate.IsPsychologicallyInvisible()
                || AutoSeekTargetBlacklist.IsBlacklisted(context.DroneThing, candidate, nowTick)
                || settings.RequirePsylink && candidate.GetPsylinkLevel() < 1)
            {
                continue;
            }

            float severity = GetSonicSuppressionSeverity(candidate);
            if (severity >= settings.SmartSeverityThreshold)
            {
                continue;
            }

            if (!AutoSeekAnchorQuery.TryFindAnchor(
                    context,
                    candidate,
                    spec,
                    AutoSeekAnchorQueryKind.AutoSeekEvaluate,
                    out AutoSeekAnchorQueryResult candidateQuery,
                    IntVec3.Invalid,
                    AutoSeekInitialScanAngleMode.WeightedRetargetSector,
                    repositionSettings: repositionSettings
                ))
            {
                AutoSeekTargetBlacklist.AddBlacklist(context.DroneThing, candidate, nowTick + BlacklistTicks);
                continue;
            }

            Candidates.Add(new SonicSuppressionCandidate(candidate, candidateQuery, severity, ResolveOwnerDistanceSquared(context, candidate), context.HorizontalDistanceToDrawPos(candidate)));
        }

        if (Candidates.Count == 0)
        {
            return false;
        }

        int selectedIndex = SelectSmartCandidateIndex();
        SonicSuppressionCandidate selected = Candidates[selectedIndex];
        resolved = selected.Pawn;
        query = selected.Query;
        Candidates.Clear();
        return resolved != null;
    }

    private static int SelectSmartCandidateIndex()
    {
        int bestIndex = 0;
        SonicSuppressionCandidate best = Candidates[0];
        for (int i = 1; i < Candidates.Count; i++)
        {
            SonicSuppressionCandidate candidate = Candidates[i];
            if (candidate.Severity < best.Severity - 0.0001f
                || Mathf.Abs(candidate.Severity - best.Severity) <= 0.0001f
                && (candidate.DroneDistance < best.DroneDistance
                    || Mathf.Abs(candidate.DroneDistance - best.DroneDistance) <= 0.0001f
                    && candidate.OwnerDistanceSquared < best.OwnerDistanceSquared))
            {
                bestIndex = i;
                best = candidate;
            }
        }

        return bestIndex;
    }

    internal static float GetSonicSuppressionSeverity(Pawn pawn)
    {
        HediffDef hediffDef = SonicSuppressionDef;
        if (pawn?.health?.hediffSet == null || hediffDef == null)
        {
            return 0f;
        }

        Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(hediffDef);
        return hediff?.Severity ?? 0f;
    }

    private static int ResolveOwnerDistanceSquared(DroneRuntimeContext context, Pawn pawn)
    {
        IntVec3 ownerCell = context.GetOwnerAnchorCell();
        if (!ownerCell.IsValid || pawn == null)
        {
            return int.MaxValue;
        }

        int dx = ownerCell.x - pawn.Position.x;
        int dz = ownerCell.z - pawn.Position.z;
        return dx * dx + dz * dz;
    }

    private readonly struct SonicSuppressionCandidate
    {
        public SonicSuppressionCandidate(
            Pawn pawn,
            AutoSeekAnchorQueryResult query,
            float severity,
            int ownerDistanceSquared,
            float droneDistance
        )
        {
            Pawn = pawn;
            Query = query;
            Severity = severity;
            OwnerDistanceSquared = ownerDistanceSquared;
            DroneDistance = droneDistance;
        }

        public Pawn Pawn { get; }

        public AutoSeekAnchorQueryResult Query { get; }

        public float Severity { get; }

        public int OwnerDistanceSquared { get; }

        public float DroneDistance { get; }
    }
}
