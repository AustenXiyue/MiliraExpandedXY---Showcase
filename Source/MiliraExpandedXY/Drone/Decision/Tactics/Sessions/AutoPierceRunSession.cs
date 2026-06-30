using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Planning;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using MiliraExpandedXY.Effects;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal sealed class AutoPierceRunSession : IDroneExecuteModuleDrivenTacticSession
{
    private enum Phase
    {
        Invalid = 0,
        GoPrepPoint = 1,
        WaitBrakeAtPrep = 2,
        PierceExecute = 3,
        PostPierceCooldownProbe = 4,
        Done = 5
    }

    private const string PrepStopTag = "AutoPiercePrepStop";
    private const string PiercePrepATag = "AutoPiercePrepA";
    private const string PierceNodeBTag = "AutoPierceNodeB";
    private const float DefaultWaypointReachRadius = 0.75f;
    private const float EdgeMarginCells = 3f;
    private const int PrepAimHoldTicks = 30;
    private const int ReplanPawnDownweightTtlTicks = 24;
    private const float ReplanPawnDownweightMultiplier = 0.35f;
    private const float ReplanPawnDownweightExtraRadiusCells = 1f;
    private readonly DecisionUnitSpec spec;

    private Phase phase;
    private int enteredTick;
    private bool done;
    private bool prepStopReached;
    private Action<DronePathNode, int> onPathNodeReached;

    private IntVec3 s0;
    private IntVec3 e0;
    private IntVec3 prepP;
    private IntVec3 s1;
    private IntVec3 e1;
    private Vector3 s0World;
    private Vector3 e0World;
    private Vector3 prepPWorld;
    private Vector3 s1World;
    private Vector3 e1World;
    private Vector3 prepWorldForReplan;
    private bool hasPrepWorldForReplan;

    private int plannedMaxDist;
    private int cooldownTicks;
    private bool chainAfterPierceEnabled;
    private int chainProbeIntervalTicks;
    private float chainCurrentScoreMinBestPercent;
    private int chainCooldownUntilTick;
    private int nextChainProbeTick;
    private bool chainProbeHasPlan;
    private float prepDistanceCells;
    private float afterDistanceCells;
    private float candidateRadiusCells;
    private int maxHostilesInWindow;
    private float clusterLinkDistCells;
    private int minClusterSize;
    private float corridorWidthCells;
    private int corridorDirectionCount;
    private int corridorOffsetSteps;
    private int topExecutableCandidates;

    /// <summary>本回合已在预备点调用过热规划器一次（不再二次调用 TryFindPierceLineFromPrepPoint）�?/summary>
    private bool prepReplanQueryConsumed;

    /// <summary>预备点后的穿刺路径已注入，防止重�?ApplyPathPlan�?/summary>
    private bool afterPrepPiercePlanInjected;
    private bool pierceExecuteModuleActiveLastTick;
    private bool pierceNodeBReached;
    private bool pierceLineDamageApplied;
    private bool hasPierceLineDamageSegment;
    private Vector3 pierceLineDamageStartWorld;
    private Vector3 pierceLineDamageEndWorld;
    private int bladeHeadPrepFadeStartTick;
    private bool hasBladeHeadFadeOutSegment;
    private Vector3 bladeHeadFadeOutStartWorld;
    private Vector3 bladeHeadFadeOutEndWorld;

    public AutoPierceRunSession(DecisionUnitSpec spec)
    {
        this.spec = spec;
    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context) => null;

    public void OnEnter(DroneRuntimeContext context)
    {
        done = false;
        phase = Phase.Invalid;
        enteredTick = context?.CurrentTick() ?? 0;
        prepStopReached = false;
        pierceExecuteModuleActiveLastTick = false;
        pierceNodeBReached = false;
        pierceLineDamageApplied = false;
        hasPierceLineDamageSegment = false;
        bladeHeadPrepFadeStartTick = -1;
        hasBladeHeadFadeOutSegment = false;
        bladeHeadFadeOutStartWorld = Vector3.zero;
        bladeHeadFadeOutEndWorld = Vector3.zero;
        chainCooldownUntilTick = -1;
        nextChainProbeTick = -1;
        chainProbeHasPlan = false;
        prepWorldForReplan = Vector3.zero;
        prepPWorld = Vector3.zero;
        s0World = Vector3.zero;
        e0World = Vector3.zero;
        s1World = Vector3.zero;
        e1World = Vector3.zero;
        hasPrepWorldForReplan = false;

        if (context == null)
        {
            done = true;
            return;
        }

        context.TempTarget = null;
        context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.SetAutoPierceBladeHeadActive(false);

        // 仅在「去预备点」阶段响�?PrepStop：二次路径首点若仍带 PrepStopTag，到达时会再次触�?PathNodeReached�?
        // 若不�?phase 过滤会把 phase 打回 WaitBrakeAtPrep，导致重复重算或失败后异常退出�?
        onPathNodeReached = (node, _) =>
        {
            if (phase == Phase.GoPrepPoint && string.Equals(node.Tag, PrepStopTag, StringComparison.OrdinalIgnoreCase))
            {
                prepStopReached = true;
                phase = Phase.WaitBrakeAtPrep;
            }
            else if (phase == Phase.PierceExecute && string.Equals(node.Tag, PierceNodeBTag, StringComparison.OrdinalIgnoreCase))
            {
                pierceNodeBReached = true;
            }
        };
        context.Movement.PathNodeReached += onPathNodeReached;

        DecisionUnitPierceRuntimeParams pierce = spec.RuntimeParams.Pierce;
        candidateRadiusCells = pierce.CandidateRadiusCells;
        plannedMaxDist = pierce.MaxDistCells;
        cooldownTicks = pierce.CooldownTicks;
        chainAfterPierceEnabled = pierce.ChainAfterPierceEnabled;
        chainProbeIntervalTicks = pierce.ChainProbeIntervalTicks;
        chainCurrentScoreMinBestPercent = pierce.ChainCurrentScoreMinBestPercent;
        prepDistanceCells = pierce.PrepDistanceCells;
        afterDistanceCells = pierce.AfterDistanceCells;
        maxHostilesInWindow = pierce.MaxHostilesInWindow;
        clusterLinkDistCells = pierce.ClusterLinkDistCells;
        minClusterSize = pierce.MinClusterSize;
        corridorWidthCells = pierce.CorridorWidthCells;
        corridorDirectionCount = pierce.CorridorDirectionCount;
        corridorOffsetSteps = pierce.CorridorOffsetSteps;
        topExecutableCandidates = pierce.TopExecutableCandidates;

        Map map = context.Map;
        Faction referenceFaction = context.OwnerThing?.Faction ?? context.GetReferenceFaction();
        if (map == null || referenceFaction == null)
        {
            FailAndCooldown(context);
            return;
        }

        if (!DistanceClusterPiercePlanner.TryPlan(
                map,
                referenceFaction,
                context.GetOwnerAnchorCell(),
                context.GetOwnerAnchorPos(),
                null,
                BuildPlannerParams(),
                out DistanceClusterPiercePlanner.PlannerResult plan))
        {
            FailAndCooldown(context);
            return;
        }

        s0 = plan.StartCell;
        e0 = plan.EndCell;
        s0World = plan.StartWorld;
        e0World = plan.EndWorld;
        ApplyPawnDownweightForPierceSegment(map, referenceFaction, s0World, e0World, context.CurrentTick());

        // 4) Prep point P: from S0 along -T0 with distance cap (fallback clamp to map edge with margin).
        Vector3 S0 = s0World;
        Vector3 E0 = e0World;
        Vector3 t0 = E0 - S0;
        t0.y = 0f;
        if (t0.sqrMagnitude < 0.01f)
        {
            FailAndCooldown(context);
            return;
        }
        t0.Normalize();

        if (!TryResolvePrepPointForPiercePlan(map, s0World, e0World, out prepP, out prepPWorld))
        {
            FailAndCooldown(context);
            return;
        }

        // 5) Drive to prep: Predictive path lookahead to 0 cells/s, then snap / WaitBrakeAtPrep.
        ApplyGoPrepPlan(context, prepPWorld);
        phase = Phase.GoPrepPoint;
    }

    public void TickActing(DroneRuntimeContext context)
    {
        if (done || context == null)
        {
            done = true;
            return;
        }

        int now = context.CurrentTick();
        int elapsed = now - enteredTick;

        switch (phase)
        {
            case Phase.GoPrepPoint:
            {
                Comp_DemoDroneRuntime bladeComp = context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
                if (bladeComp != null)
                {
                    Vector3 current = context.Movement.VisualPos;
                    current.y = 0f;
                    Vector3 prep = prepWorldForReplan.sqrMagnitude > 0.001f ? prepWorldForReplan : prepPWorld;
                    if (prep.sqrMagnitude < 0.001f)
                    {
                        prep = prepP.ToVector3Shifted();
                    }
                    prep.y = 0f;

                    float reach = DefaultWaypointReachRadius;
                    if (bladeHeadPrepFadeStartTick < 0 && (current - prep).sqrMagnitude <= reach * reach)
                    {
                        bladeHeadPrepFadeStartTick = now;
                    }

                    if (bladeHeadPrepFadeStartTick >= 0)
                    {
                        float fadeT = Mathf.Clamp01((now - bladeHeadPrepFadeStartTick + 1f) / PrepAimHoldTicks);
                        bladeComp.SetAutoPierceBladeHeadAlpha(Mathf.Clamp01(bladeComp.Props.autoPierceBladeHeadAlpha) * fadeT);
                    }
                }

                if (prepStopReached)
                {
                    phase = Phase.WaitBrakeAtPrep;
                }

                break;
            }
            case Phase.WaitBrakeAtPrep:
            {
                context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.SetAutoPierceBladeHeadActive(true);
                if (chainAfterPierceEnabled && chainCooldownUntilTick > 0 && now < chainCooldownUntilTick)
                {
                    if (now >= nextChainProbeTick)
                    {
                        TryProbePierceFromCurrentPosition(context);
                        nextChainProbeTick = now + chainProbeIntervalTicks;
                        if (phase != Phase.WaitBrakeAtPrep)
                        {
                            break;
                        }
                    }

                    break;
                }

                bool shouldReplan = prepStopReached;
                if (shouldReplan)
                {
                    if (!TryReplanAndExecute(context))
                    {
                        FailAndCooldown(context);
                        return;
                    }

                    if (!chainAfterPierceEnabled && context.Movement != null && onPathNodeReached != null)
                    {
                        context.Movement.PathNodeReached -= onPathNodeReached;
                        onPathNodeReached = null;
                    }

                    phase = Phase.PierceExecute;
                    pierceExecuteModuleActiveLastTick = false;
                    pierceNodeBReached = false;
                    pierceLineDamageApplied = false;
                    if (
                        context.Map != null
                        && (
                            string.Equals(spec.PrimaryExecuteModuleId, "RingDamage", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(spec.PrimaryExecuteModuleId, "RingDamageExplosion", StringComparison.OrdinalIgnoreCase)
                        )
                    )
                    {
                        Defof_MEXY.MEXY_HumSound?.PlayOneShot(
                            new TargetInfo(context.GetDroneLogicCell(), context.Map)
                        );
                    }
                }

                break;
            }
            case Phase.PierceExecute:
            {
                Comp_DemoDroneRuntime bladeComp = context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
                if (bladeComp != null)
                {
                    float maxAlpha = Mathf.Clamp01(bladeComp.Props.autoPierceBladeHeadAlpha);
                    if (pierceNodeBReached && hasBladeHeadFadeOutSegment)
                    {
                        Vector3 current = context.Movement.VisualPos;
                        current.y = 0f;
                        Vector3 start = bladeHeadFadeOutStartWorld;
                        Vector3 end = bladeHeadFadeOutEndWorld;
                        start.y = 0f;
                        end.y = 0f;
                        Vector3 segment = end - start;
                        float lenSq = segment.sqrMagnitude;
                        float fadeT = lenSq < 0.0001f
                            ? 1f
                            : Mathf.Clamp01(Vector3.Dot(current - start, segment) / lenSq);
                        bladeComp.SetAutoPierceBladeHeadAlpha(maxAlpha * (1f - fadeT));
                    }
                    else
                    {
                        bladeComp.SetAutoPierceBladeHeadAlpha(maxAlpha);
                    }
                }

                if (!context.Movement.HasActivePathPlan && !context.Movement.PathSequenceAdvanceEnabled)
                {
                    bladeComp?.SetAutoPierceBladeHeadActive(false);
                    hasBladeHeadFadeOutSegment = false;
                    int cooldownUntil = now + Mathf.Max(0, cooldownTicks == 0 ? 60 : cooldownTicks);
                    if (!chainAfterPierceEnabled)
                    {
                        Comp_DemoDroneRuntime comp = context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
                        comp?.SetRuntimeTickGateUntil(AutoPierceRunTactic.CooldownTickGateKey, cooldownUntil);
                        done = true;
                        phase = Phase.Done;
                    }
                    else
                    {
                        ResetPierceExecuteModuleState(context, null);
                        chainCooldownUntilTick = cooldownUntil;
                        nextChainProbeTick = now;
                        chainProbeHasPlan = false;
                        enteredTick = now;
                        phase = Phase.PostPierceCooldownProbe;
                        TryProbePierceFromCurrentPosition(context);
                        nextChainProbeTick = now + chainProbeIntervalTicks;
                    }
                }

                break;
            }
            case Phase.PostPierceCooldownProbe:
            {
                bool cooldownEnded = now >= chainCooldownUntilTick;
                if (cooldownEnded || now >= nextChainProbeTick)
                {
                    TryProbePierceFromCurrentPosition(context);
                    nextChainProbeTick = now + chainProbeIntervalTicks;
                    if (phase != Phase.PostPierceCooldownProbe)
                    {
                        break;
                    }
                }

                if (cooldownEnded)
                {
                    if (!chainProbeHasPlan)
                    {
                        context.RequestBehaviorPollNow();
                        done = true;
                        phase = Phase.Done;
                        break;
                    }

                    prepPWorld = MapBoundsUtility.ClampWorldToInnerPlayBounds(
                        context.GetDroneLogicWorldPos(),
                        context.Map,
                        EdgeMarginCells
                    );
                    prepP = prepPWorld.ToIntVec3();
                    s0 = s1;
                    e0 = e1;
                    s0World = s1World;
                    e0World = e1World;
                    prepStopReached = false;
                    prepReplanQueryConsumed = false;
                    afterPrepPiercePlanInjected = false;
                    pierceNodeBReached = false;
                    pierceLineDamageApplied = false;
                    hasPierceLineDamageSegment = false;
                    hasBladeHeadFadeOutSegment = false;
                    bladeHeadPrepFadeStartTick = -1;
                    enteredTick = now;
                    ApplyGoPrepPlan(context, prepPWorld);
                    phase = Phase.GoPrepPoint;
                    break;
                }

                break;
            }
            default:
            {
                done = true;
                phase = Phase.Done;
                break;
            }
        }
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        if (done)
        {
            return true;
        }

        int now = context?.CurrentTick() ?? 0;
        return now - enteredTick >= Mathf.Max(60, 900);
    }

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        ResetPierceExecuteModuleState(context, null);
        context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.SetAutoPierceBladeHeadActive(false);
        hasBladeHeadFadeOutSegment = false;
        bladeHeadPrepFadeStartTick = -1;

        if (context?.Movement != null && onPathNodeReached != null)
        {
            context.Movement.PathNodeReached -= onPathNodeReached;
            onPathNodeReached = null;
        }

        if (context?.Movement != null)
        {
            context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
            context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
            context.Movement.AttenuateHorizontalVelocity(0.3f);
        }

    }

    public bool TryTickExecuteModule(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        ExecuteModuleInstance executeModule,
        DecisionUnitSpec spec
    )
    {
        if (phase != Phase.PierceExecute || !pierceNodeBReached || pierceLineDamageApplied)
        {
            if (pierceExecuteModuleActiveLastTick)
            {
                ResetPierceExecuteModuleState(context, executeModule);
            }

            return true;
        }

        pierceLineDamageApplied = true;
        pierceExecuteModuleActiveLastTick = false;
        if (!hasPierceLineDamageSegment || executeModule?.Module is not ILineAreaExecuteModule lineAreaModule)
        {
            return true;
        }

        Map map = context?.Map ?? drone?.Map ?? caster?.Map;
        string pierceEffectDefName = "MEXY_Mote_AutoPierceLine_Gold";
        string pierceHitEffectDefName = "MEXY_Mote_AutoPierceHit_Gold";
        Color droneColor = drone?.TryGetComp<Comp_DemoDroneRuntime>()?.Props?.droneColor ?? Color.white;
        if (droneColor.r > 0.8f && droneColor.g < 0.5f)
        {
            pierceEffectDefName = "MEXY_Mote_AutoPierceLine_Red";
            pierceHitEffectDefName = "MEXY_Mote_AutoPierceHit_Red";
        }
        else if (droneColor.r < 0.5f && droneColor.g > 0.8f && droneColor.b > 0.8f)
        {
            pierceEffectDefName = "MEXY_Mote_AutoPierceLine_Blue";
            pierceHitEffectDefName = "MEXY_Mote_AutoPierceHit_Blue";
        }

        ThingDef pierceEffectDef =
            DefDatabase<ThingDef>.GetNamedSilentFail(pierceEffectDefName)
            ?? DefDatabase<ThingDef>.GetNamedSilentFail("MEXY_Mote_AutoPierceLine_Gold");
        ThingDef pierceHitEffectDef =
            DefDatabase<ThingDef>.GetNamedSilentFail(pierceHitEffectDefName)
            ?? DefDatabase<ThingDef>.GetNamedSilentFail("MEXY_Mote_AutoPierceHit_Gold");
        Vector3 effectCenter = (pierceLineDamageStartWorld + pierceLineDamageEndWorld) * 0.5f;
        effectCenter.y = 0f;
        if (map != null && pierceEffectDef != null && effectCenter.InBounds(map))
        {
            PierceEffectLine_Mote mote = ThingMaker.MakeThing(pierceEffectDef) as PierceEffectLine_Mote;
            if (mote != null)
            {
                mote.exactPosition = effectCenter;
                mote.Initialize(pierceLineDamageStartWorld, pierceLineDamageEndWorld);
                GenSpawn.Spawn(mote, effectCenter.ToIntVec3(), map);
            }
        }

        IntVec3 lineStart = pierceLineDamageStartWorld.ToIntVec3();
        IntVec3 lineEnd = pierceLineDamageEndWorld.ToIntVec3();
        int hitPawnCount = 0;
        bool executed = lineAreaModule.TryExecuteLineArea(
            context,
            drone,
            caster,
            lineStart,
            lineEnd,
            1f,
            spec,
            pawn =>
            {
                hitPawnCount++;
                if (map == null || pierceHitEffectDef == null || pawn == null || pawn.Destroyed || pawn.Map != map)
                {
                    return;
                }

                Vector3 hitPos = pawn.DrawPos;
                if (!hitPos.InBounds(map))
                {
                    return;
                }

                Mote mote = ThingMaker.MakeThing(pierceHitEffectDef) as Mote;
                if (mote == null)
                {
                    return;
                }

                hitPos.y = pierceHitEffectDef.Altitude;
                mote.exactPosition = hitPos;
                mote.exactRotation = Rand.Range(0f, 360f);
                GenSpawn.Spawn(mote, hitPos.ToIntVec3(), map);
            }
        );
        int energyChargeCount = Mathf.Min(
            hitPawnCount,
            RingLineAreaModuleUtility.ResolveMaxEnergyChargesPerPierce(executeModule.Config)
        );
        if (executed && energyChargeCount > 0)
        {
            DroneCarrierUtility.ConsumeExecuteModuleEnergy(
                context,
                drone,
                new ExecuteModuleConfig { energyCost = (executeModule.Config?.energyCost ?? 0f) * energyChargeCount },
                spec
            );
        }

        return true;
    }

    private void ApplyGoPrepPlan(DroneRuntimeContext context, Vector3 prepWorld)
    {
        context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.SetAutoPierceBladeHeadActive(false);
        hasBladeHeadFadeOutSegment = false;
        bladeHeadPrepFadeStartTick = -1;
        Map map = context.Map;
        Vector3 p = MapBoundsUtility.ClampWorldToInnerPlayBounds(prepWorld, map, EdgeMarginCells);
        prepWorldForReplan = p;
        hasPrepWorldForReplan = true;
        Vector3 s0World = this.s0World.sqrMagnitude > 0.001f ? this.s0World : s0.ToVector3Shifted();
        List<DronePathNode> nodes = new()
        {
            new DronePathNode(
                p,
                PrepStopTag,
                DefaultWaypointReachRadius,
                DronePathApproachStyle.Default,
                ProfileTestSettingStorage.LiveDefault,
                null,
                false,
                null,
                0f,
                DroneSpeedApproachMode.Predictive,
                s0World,
                PrepAimHoldTicks
            )
        };

        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
        context.Movement.ApplyPathPlan(new DronePathPlan(nodes));
    }

    private DistanceClusterPiercePlanner.PlannerParams BuildPlannerParams()
    {
        return new DistanceClusterPiercePlanner.PlannerParams(
            candidateRadiusCells,
            maxHostilesInWindow,
            clusterLinkDistCells,
            minClusterSize,
            corridorWidthCells,
            corridorDirectionCount,
            corridorOffsetSteps,
            topExecutableCandidates,
            plannedMaxDist,
            prepDistanceCells,
            afterDistanceCells
        );
    }

    private void ApplyPawnDownweightForPierceSegment(Map map, Faction referenceFaction, Vector3 startWorld, Vector3 endWorld, int nowTick)
    {
        if (map == null || referenceFaction == null)
        {
            return;
        }

        startWorld = MapBoundsUtility.ClampWorldToInnerPlayBounds(startWorld, map, EdgeMarginCells);
        endWorld = MapBoundsUtility.ClampWorldToInnerPlayBounds(endWorld, map, EdgeMarginCells);
        startWorld.y = 0f;
        endWorld.y = 0f;

        Vector3 pierceDir = endWorld - startWorld;
        pierceDir.y = 0f;
        float pierceLength = pierceDir.magnitude;
        if (pierceLength < 0.01f)
        {
            return;
        }

        pierceDir /= pierceLength;
        float halfWidth = corridorWidthCells * 0.5f + ReplanPawnDownweightExtraRadiusCells;
        float halfWidthSq = halfWidth * halfWidth;
        int expireTick = nowTick + ReplanPawnDownweightTtlTicks;
        IReadOnlyList<Pawn> allSpawned = map.mapPawns.AllPawnsSpawned;

        for (int i = 0; i < allSpawned.Count; i++)
        {
            Pawn pawn = allSpawned[i];
            if (pawn == null || pawn.Destroyed || pawn.Dead || !pawn.Spawned || pawn.Map != map || !pawn.HostileTo(referenceFaction))
            {
                continue;
            }

            Vector3 pawnPos = pawn.DrawPos;
            pawnPos.y = 0f;
            Vector3 delta = pawnPos - startWorld;
            delta.y = 0f;
            float along = Vector3.Dot(delta, pierceDir);
            if (along < 0f || along > pierceLength)
            {
                continue;
            }

            Vector3 lateral = delta - (pierceDir * along);
            lateral.y = 0f;
            if (lateral.sqrMagnitude > halfWidthSq)
            {
                continue;
            }

            PiercePawnWeightRegistry.AddPawnWeightMultiplier(map, pawn.thingIDNumber, expireTick, ReplanPawnDownweightMultiplier, nowTick);
        }
    }

    private bool TryResolvePrepPointForPiercePlan(
        Map map,
        Vector3 start,
        Vector3 end,
        out IntVec3 prepCell,
        out Vector3 prepWorld
    )
    {
        prepCell = IntVec3.Invalid;
        prepWorld = Vector3.zero;
        start.y = 0f;
        end.y = 0f;
        Vector3 dir = end - start;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f)
        {
            return false;
        }

        dir.Normalize();
        if (!PierceLinePlanner.TryGetMarginPointAlongRay(
                start,
                -dir,
                map,
                EdgeMarginCells,
                prepDistanceCells,
                out Vector3 resolvedPrepWorld))
        {
            return false;
        }

        prepWorld = MapBoundsUtility.ClampWorldToInnerPlayBounds(resolvedPrepWorld, map, EdgeMarginCells);
        prepCell = prepWorld.ToIntVec3();
        if (!prepCell.IsValid || !prepCell.InBounds(map))
        {
            return false;
        }

        return true;
    }

    private bool TryProbePierceFromCurrentPosition(DroneRuntimeContext context)
    {
        chainProbeHasPlan = false;

        Map map = context?.Map;
        Faction referenceFaction = context?.OwnerThing?.Faction ?? context?.GetReferenceFaction();
        if (context == null || map == null || referenceFaction == null)
        {
            return false;
        }

        Vector3 currentWorld = MapBoundsUtility.ClampWorldToInnerPlayBounds(
            context.GetDroneLogicWorldPos(),
            map,
            EdgeMarginCells
        );
        bool currentOk = DistanceClusterPiercePlanner.TryPlan(
            map,
            referenceFaction,
            context.GetOwnerAnchorCell(),
            context.GetOwnerAnchorPos(),
            currentWorld,
            BuildPlannerParams(),
            out DistanceClusterPiercePlanner.PlannerResult plan);

        bool bestOk = DistanceClusterPiercePlanner.TryPlan(
            map,
            referenceFaction,
            context.GetOwnerAnchorCell(),
            context.GetOwnerAnchorPos(),
            null,
            BuildPlannerParams(),
            out DistanceClusterPiercePlanner.PlannerResult bestPlan);

        float scoreRatio = chainCurrentScoreMinBestPercent / 100f;
        bool shouldRelocate =
            bestOk
            && bestPlan.Score > 0f
            && (!currentOk || plan.Score < bestPlan.Score * scoreRatio);

        if (shouldRelocate)
        {
            Vector3 bestSWorld = bestPlan.StartWorld;
            Vector3 bestEWorld = bestPlan.EndWorld;
            if (TryResolvePrepPointForPiercePlan(map, bestSWorld, bestEWorld, out IntVec3 bestPrep, out Vector3 bestPrepWorld))
            {
                s0 = bestPlan.StartCell;
                e0 = bestPlan.EndCell;
                prepP = bestPrep;
                s0World = bestSWorld;
                e0World = bestEWorld;
                prepPWorld = bestPrepWorld;
                prepStopReached = false;
                prepReplanQueryConsumed = false;
                afterPrepPiercePlanInjected = false;
                pierceNodeBReached = false;
                pierceLineDamageApplied = false;
                hasPierceLineDamageSegment = false;
                hasBladeHeadFadeOutSegment = false;
                bladeHeadPrepFadeStartTick = -1;
                chainProbeHasPlan = false;
                ApplyPawnDownweightForPierceSegment(map, referenceFaction, s0World, e0World, context.CurrentTick());
                ApplyGoPrepPlan(context, prepPWorld);
                phase = Phase.GoPrepPoint;

                return true;
            }
        }

        if (!currentOk)
        {
            return false;
        }

        s1 = plan.StartCell;
        e1 = plan.EndCell;
        s1World = plan.StartWorld;
        e1World = plan.EndWorld;
        chainProbeHasPlan = true;
        Vector3 headingTarget = s1World;
        headingTarget.y = 0f;
        if ((headingTarget - currentWorld).sqrMagnitude < 0.25f)
        {
            headingTarget = e1World;
            headingTarget.y = 0f;
        }

        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LivePiercingPrep);
        context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
        context.Movement.ApplySinglePathNode(new DronePathNode(
            currentWorld,
            "AutoPierceChainAim",
            DefaultWaypointReachRadius,
            DronePathApproachStyle.Default,
            ProfileTestSettingStorage.LivePiercingPrep,
            null,
            false,
            null,
            0f,
            DroneSpeedApproachMode.Predictive,
            headingTarget,
            1
        ));

        return true;
    }

    private bool TryReplanAndExecute(DroneRuntimeContext context)
    {
        if (afterPrepPiercePlanInjected)
        {
            return true;
        }

        Map map = context.Map;
        Faction referenceFaction = context.OwnerThing?.Faction ?? context.GetReferenceFaction();
        if (map == null || referenceFaction == null)
        {
            return false;
        }

        // 单次穿刺尝试内：热能重算查询仅允许执行一次；之后仅使用本次得到的 s1/e1（或下方兜底），不再调用规划器�?
        bool writeReplanPawnDownweight = false;

        if (!prepReplanQueryConsumed)
        {
            prepReplanQueryConsumed = true;
            Vector3 prepWorld = hasPrepWorldForReplan ? prepWorldForReplan : prepPWorld;
            if (prepWorld.sqrMagnitude < 0.001f)
            {
                prepWorld = prepP.ToVector3Shifted();
            }
            bool replanOk = DistanceClusterPiercePlanner.TryPlan(
                map,
                referenceFaction,
                context.GetOwnerAnchorCell(),
                context.GetOwnerAnchorPos(),
                prepWorld,
                BuildPlannerParams(),
                out DistanceClusterPiercePlanner.PlannerResult plan);

            if (!replanOk)
            {
                return false;
            }
            else
            {
                s1 = plan.StartCell;
                e1 = plan.EndCell;
                s1World = plan.StartWorld;
                e1World = plan.EndWorld;
                writeReplanPawnDownweight = true;
            }
        }

        Vector3 P = hasPrepWorldForReplan ? prepWorldForReplan : prepPWorld;
        if (P.sqrMagnitude < 0.001f)
        {
            P = prepP.ToVector3Shifted();
        }

        Vector3 S = s1World.sqrMagnitude > 0.001f ? s1World : s1.ToVector3Shifted();
        Vector3 E = e1World.sqrMagnitude > 0.001f ? e1World : e1.ToVector3Shifted();
        Vector3 pierceDir = E - S;
        pierceDir.y = 0f;
        if (pierceDir.sqrMagnitude < 0.01f)
        {
            pierceDir = E - P;
            pierceDir.y = 0f;
        }

        if (pierceDir.sqrMagnitude < 0.01f)
        {
            return false;
        }

        pierceDir.Normalize();
        Vector3 lineOrigin = P;
        lineOrigin.y = 0f;
        float entryAlong = Mathf.Max(0f, Vector3.Dot(S - lineOrigin, pierceDir));
        float pierceLength = Mathf.Max(0.01f, Vector3.Dot(E - S, pierceDir));
        S = MapBoundsUtility.PointAlongRayInsideInnerPlayBounds(lineOrigin, pierceDir, entryAlong, map, EdgeMarginCells);
        E = MapBoundsUtility.PointAlongRayInsideInnerPlayBounds(S, pierceDir, pierceLength, map, EdgeMarginCells);

        if (writeReplanPawnDownweight)
        {
            ApplyPawnDownweightForPierceSegment(map, referenceFaction, S, E, context.CurrentTick());
        }

        Vector3 afterPoint = MapBoundsUtility.PointAlongRayInsideInnerPlayBounds(E, pierceDir, Mathf.Max(0f, afterDistanceCells), map, EdgeMarginCells);
        Vector3 pierceMidpoint = (S + E) * 0.5f;
        pierceMidpoint.y = 0f;
        Vector3 pToS = S - lineOrigin;
        pToS.y = 0f;
        float prepToEntryDistance = pToS.magnitude;
        Vector3 nodeA = MapBoundsUtility.PointAlongRayInsideInnerPlayBounds(lineOrigin, pierceDir, prepToEntryDistance * 0.5f, map, EdgeMarginCells);
        Vector3 nodeB = E + ((afterPoint - E) * 0.25f);
        nodeB.y = 0f;
        Vector3 nodeC = E + ((afterPoint - E) * 0.5f);
        nodeC.y = 0f;
        // Node B blocks lookahead from braking for AutoPierceAfter; it should not cap the boost leg itself.
        List<DronePathNode> nodes = new();

        bool needPrepNode = (nodeA - S).sqrMagnitude > 0.25f;
        if (needPrepNode)
        {
            nodes.Add(new DronePathNode(
                nodeA,
                PiercePrepATag,
                DefaultWaypointReachRadius,
                DronePathApproachStyle.Transit,
                ProfileTestSettingStorage.LivePiercingPrep,
                DroneMobilityMode.Directional,
                false,
                null,
                (float?)null,
                DroneSpeedApproachMode.Predictive,
                suppressRcsJets: true
            ));
        }

        nodes.Add(new DronePathNode(
            S,
            "AutoPierceEntry",
            DefaultWaypointReachRadius,
            DronePathApproachStyle.Transit,
            ProfileTestSettingStorage.LivePiercingRun,
            DroneMobilityMode.Directional,
            false,
            null,
            (float?)null,
            DroneSpeedApproachMode.Predictive,
            suppressRcsJets: true
        ));

        // Pierce exit (boost)
        nodes.Add(new DronePathNode(
            E,
            "AutoPierceExit",
            DefaultWaypointReachRadius,
            DronePathApproachStyle.Transit,
            ProfileTestSettingStorage.LivePiercingRun,
            DroneMobilityMode.Directional,
            false,
            null,
            (float?)null,
            DroneSpeedApproachMode.Predictive,
            suppressRcsJets: true
        ));

        nodes.Add(new DronePathNode(
            nodeB,
            PierceNodeBTag,
            DefaultWaypointReachRadius,
            DronePathApproachStyle.Default,
            ProfileTestSettingStorage.LivePiercingRun,
            DroneMobilityMode.Directional,
            false,
            null,
            9999f,
            DroneSpeedApproachMode.Predictive,
            suppressRcsJets: true,
            suppressHandoffSlow: true,
            advanceWhenProjectedPast: true
        ));
        pierceLineDamageStartWorld = needPrepNode ? nodeA : S;
        pierceLineDamageEndWorld = nodeC;
        hasPierceLineDamageSegment = true;

        // Let the drone keep the boost leg first, then finish at afterPoint before handing control back to idle wander.
        nodes.Add(new DronePathNode(
            afterPoint,
            "AutoPierceAfter",
            DefaultWaypointReachRadius,
            DronePathApproachStyle.Default,
            ProfileTestSettingStorage.LivePiercingRun,
            null,
            false,
            null,
            0f,
            DroneSpeedApproachMode.Predictive,
            pierceMidpoint,
            15
        ));

        Vector3 currentPos = context.GetDroneLogicWorldPos();
        currentPos.y = 0f;
        while (nodes.Count > 1)
        {
            DronePathNode first = nodes[0];
            if (first.MinHoldTicksAfterReach.HasValue)
            {
                break;
            }

            float reach = first.ReachRadiusCells ?? DefaultWaypointReachRadius;
            Vector3 delta = first.Position - currentPos;
            delta.y = 0f;
            if (delta.sqrMagnitude > reach * reach)
            {
                break;
            }

            nodes.RemoveAt(0);
        }

        bladeHeadFadeOutStartWorld = nodeB;
        bladeHeadFadeOutEndWorld = afterPoint;
        hasBladeHeadFadeOutSegment = true;
        context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.SetAutoPierceBladeHeadActive(true);
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LivePiercingPrep);
        context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
        context.Movement.ApplyPathPlan(new DronePathPlan(nodes));
        afterPrepPiercePlanInjected = true;

        return true;
    }

    private void FailAndCooldown(DroneRuntimeContext context)
    {
        Comp_DemoDroneRuntime comp = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        int now = context?.CurrentTick() ?? 0;
        int cooldownUntil = now + Mathf.Max(0, cooldownTicks == 0 ? 60 : cooldownTicks);
        if (comp != null)
        {
            comp.SetRuntimeTickGateUntil(AutoPierceRunTactic.CooldownTickGateKey, cooldownUntil);
            comp.SetAutoPierceBladeHeadActive(false);
        }
        hasBladeHeadFadeOutSegment = false;
        bladeHeadPrepFadeStartTick = -1;

        done = true;
        phase = Phase.Done;
    }

    private void ResetPierceExecuteModuleState(DroneRuntimeContext context, ExecuteModuleInstance executeModule)
    {
        if (context?.DroneThing == null)
        {
            pierceExecuteModuleActiveLastTick = false;
            return;
        }

        executeModule ??= context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec);
        executeModule?.Module?.ResetExecutionState();
        pierceExecuteModuleActiveLastTick = false;
    }
}
