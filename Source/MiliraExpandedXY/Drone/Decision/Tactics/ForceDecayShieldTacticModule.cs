using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal sealed class ForceDecayShieldTacticModule : IDroneTacticModule
{
    public string Id => "ForceDecayShield";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        return TryFindAttackableTarget(context, spec, out _, out _)
            ? spec.Tier
            : 0;
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (!TryFindAttackableTarget(context, spec, out ForceDecayShieldTarget target, out Vector3 anchor))
        {
            return null;
        }

        context.TempTarget = target.Pawn;
        return new ForceDecayShieldTacticSession(spec, target, anchor);
    }

    private static bool TryFindAttackableTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out ForceDecayShieldTarget target,
        out Vector3 anchor
    )
    {
        target = default;
        anchor = default;
        if (context?.Map == null)
        {
            return false;
        }

        int tick = context.CurrentTick();
        MapComponent_ForceDecayChains component = context.Map.GetComponent<MapComponent_ForceDecayChains>();
        bool RejectTarget(ForceDecayShieldTarget candidate)
        {
            return component?.IsShieldTargetSuppressed(candidate.ShieldId, tick) == true
                || !TryFindAttackAnchor(context, spec, candidate, out _);
        }

        return ForceDecayShieldUtility.TryFindBestTarget(context, spec, out target, -1, RejectTarget)
            && TryFindAttackAnchor(context, spec, target, out anchor);
    }

    internal static bool TryFindAttackAnchor(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        ForceDecayShieldTarget target,
        out Vector3 result
    )
    {
        result = context?.GetDroneLogicWorldPos() ?? Vector3.zero;
        Map map = context?.Map;
        if (map == null || !target.Cell.IsValid)
        {
            return false;
        }

        ExecuteModuleConfig config =
            context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec)?.Config;
        float attackRange = Mathf.Max(1f, config?.rangeCells ?? 40f);
        float desiredDistance = Mathf.Max(1f, attackRange * 0.75f);
        float minDistance = Mathf.Max(0f, desiredDistance - attackRange * 0.25f);
        float maxDistance = Mathf.Min(attackRange, desiredDistance + attackRange * 0.25f);
        Vector3 targetPos = target.Center;
        Vector3 origin = context.GetDroneLogicWorldPos();
        Vector3 offset = origin - targetPos;
        offset.y = 0f;
        if (offset.sqrMagnitude < 0.001f)
        {
            offset = Vector3.right;
        }

        float baseAngle = Mathf.Atan2(offset.z, offset.x) * Mathf.Rad2Deg;
        float step = spec == null ? 15f : spec.RuntimeParams.AutoSeek.OscillationAngleStepDeg;
        int sweepSteps = Mathf.Max(0, Mathf.FloorToInt(180f / step));
        for (float radius = desiredDistance; radius <= maxDistance + 0.01f; radius += Mathf.Max(0.5f, attackRange * 0.1f))
        {
            if (TryFindAnchorAtRadius(context, target, targetPos, baseAngle, step, sweepSteps, radius, minDistance, maxDistance, out result))
            {
                return true;
            }
        }

        for (float radius = desiredDistance - Mathf.Max(0.5f, attackRange * 0.1f); radius >= minDistance - 0.01f; radius -= Mathf.Max(0.5f, attackRange * 0.1f))
        {
            if (TryFindAnchorAtRadius(context, target, targetPos, baseAngle, step, sweepSteps, radius, minDistance, maxDistance, out result))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryFindAnchorAtRadius(
        DroneRuntimeContext context,
        ForceDecayShieldTarget target,
        Vector3 targetPos,
        float baseAngle,
        float step,
        int sweepSteps,
        float radius,
        float minDistance,
        float maxDistance,
        out Vector3 result
    )
    {
        for (int sweep = 0; sweep <= sweepSteps; sweep++)
        {
            if (TryEvaluateAnchor(context, target, targetPos, baseAngle + sweep * step, radius, minDistance, maxDistance, out result))
            {
                return true;
            }

            if (sweep > 0
                && TryEvaluateAnchor(context, target, targetPos, baseAngle - sweep * step, radius, minDistance, maxDistance, out result))
            {
                return true;
            }
        }

        result = default;
        return false;
    }

    private static bool TryEvaluateAnchor(
        DroneRuntimeContext context,
        ForceDecayShieldTarget target,
        Vector3 targetPos,
        float angleDeg,
        float radius,
        float minDistance,
        float maxDistance,
        out Vector3 result
    )
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        result = targetPos + new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * Mathf.Max(1f, radius);
        return IsAttackAnchorUsable(context, target, result, minDistance, maxDistance);
    }

    internal static bool IsAttackAnchorUsable(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        ForceDecayShieldTarget target,
        Vector3 candidate
    )
    {
        ExecuteModuleConfig config =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec)?.Config;
        float attackRange = Mathf.Max(1f, config?.rangeCells ?? 40f);
        float desiredDistance = Mathf.Max(1f, attackRange * 0.75f);
        return IsAttackAnchorUsable(context, target, candidate, Mathf.Max(0f, desiredDistance - attackRange * 0.25f), Mathf.Min(attackRange, desiredDistance + attackRange * 0.25f));
    }

    private static bool IsAttackAnchorUsable(
        DroneRuntimeContext context,
        ForceDecayShieldTarget target,
        Vector3 candidate,
        float minDistance,
        float maxDistance
    )
    {
        Map map = context?.Map;
        IntVec3 cell = candidate.ToIntVec3();
        if (map == null || !cell.IsValid || !cell.InBounds(map) || !cell.Walkable(map))
        {
            return false;
        }

        float distance = HorizontalDistance(candidate, target.Center);
        if (distance < minDistance - 0.5f || distance > maxDistance + 0.5f)
        {
            return false;
        }

        return GenSight.LineOfSight(cell, target.Cell, map);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}

internal sealed class ForceDecayShieldTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private const int AnchorValidationTicks = 20;
    private const int AnchorWaitRetargetTicks = 120;
    private const int ExecuteFailRetargetTicks = 90;
    private const int FailedTargetSuppressTicks = 360;

    private readonly DecisionUnitSpec spec;
    private int targetShieldId;
    private ForceDecayShieldTarget target;
    private Vector3 anchorPos;
    private bool anchorUsable;
    private int nextAnchorValidationTick;
    private int anchorWaitSinceTick = -1;
    private int executeFailSinceTick = -1;
    private bool shouldExit;

    public ForceDecayShieldTacticSession(DecisionUnitSpec spec, ForceDecayShieldTarget target, Vector3 anchor)
    {
        this.spec = spec;
        this.target = target;
        targetShieldId = target.ShieldId;
        anchorPos = anchor.Yto0();
        anchorUsable = true;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        if (context == null)
        {
            shouldExit = true;
            return;
        }

        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
        context.TempTarget = target.Pawn;
        if (!ForceDecayShieldTacticModule.IsAttackAnchorUsable(context, spec, target, anchorPos))
        {
            ResolveAnchor(context);
        }
        int tick = context.CurrentTick();
        nextAnchorValidationTick = tick;
        ApplyMovement(context);
    }

    public void TickActing(DroneRuntimeContext context)
    {
        if (context?.Map == null)
        {
            shouldExit = true;
            return;
        }

        int tick = context.CurrentTick();
        Faction refFaction = context.GetReferenceFaction();
        if (!ForceDecayShieldUtility.TryResolveTargetByShieldId(context.Map, refFaction, targetShieldId, out target))
        {
            shouldExit = true;
            return;
        }
        context.TempTarget = target.Pawn;
        context.SetCombatFacingIntentWorldPos(target.Center, tick + AnchorValidationTicks, true);

        if (tick >= nextAnchorValidationTick)
        {
            nextAnchorValidationTick = tick + AnchorValidationTicks;
            anchorUsable = ForceDecayShieldTacticModule.IsAttackAnchorUsable(context, spec, target, anchorPos);
        }

        if (!anchorUsable)
        {
            ResolveAnchor(context);
        }

        if (!anchorUsable)
        {
            if (anchorWaitSinceTick < 0)
            {
                anchorWaitSinceTick = tick;
            }

            if (tick - anchorWaitSinceTick >= AnchorWaitRetargetTicks)
            {
                SuppressCurrentTarget(context, tick);
                shouldExit = true;
                return;
            }
        }
        else
        {
            anchorWaitSinceTick = -1;
        }

        ApplyMovement(context);
    }

    public bool ShouldExit(DroneRuntimeContext context) => shouldExit;

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context)
    {
        return target.Pawn;
    }

    public bool TryTickExecuteModule(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        ExecuteModuleInstance executeModule,
        DecisionUnitSpec spec
    )
    {
        if (shouldExit)
        {
            return true;
        }

        if (executeModule?.Module is not ForceDecayExecuteModule forceDecay)
        {
            return false;
        }

        if (!ForceDecayShieldUtility.TryResolveTargetByShieldId(context.Map, context.GetReferenceFaction(), targetShieldId, out target))
        {
            shouldExit = true;
            return true;
        }

        int tick = context.CurrentTick();
        bool executed = forceDecay.TryExecuteShield(context, drone, caster, target, spec);
        if (executed || executeModule.NextExecuteTick > tick)
        {
            executeFailSinceTick = -1;
        }
        else
        {
            if (executeFailSinceTick < 0)
            {
                executeFailSinceTick = tick;
            }

            if (tick - executeFailSinceTick >= ExecuteFailRetargetTicks)
            {
                SuppressCurrentTarget(context, tick);
                shouldExit = true;
            }
        }

        return true;
    }

    private void SuppressCurrentTarget(DroneRuntimeContext context, int tick)
    {
        if (targetShieldId > 0)
        {
            context?.Map?.GetComponent<MapComponent_ForceDecayChains>()?.SuppressShieldTarget(targetShieldId, tick + FailedTargetSuppressTicks);
        }
    }

    private void ResolveAnchor(DroneRuntimeContext context)
    {
        anchorUsable = ForceDecayShieldTacticModule.TryFindAttackAnchor(context, spec, target, out anchorPos);
        if (!anchorUsable)
        {
            anchorPos = context.GetDroneLogicWorldPos();
            anchorPos.y = 0f;
        }
    }

    private void ApplyMovement(DroneRuntimeContext context)
    {
        Vector3 desired = anchorUsable
            ? context.Movement.ComputeLaggedFollowTargetPosition(anchorPos, 0f) ?? anchorPos
            : context.GetDroneLogicWorldPos();
        desired.y = 0f;
        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                desired,
                "ForceDecayShieldFollow",
                null,
                DronePathApproachStyle.Default,
                ProfileTestSettingStorage.LiveDefault
            ),
            "ForceDecayShieldFollow"
        );
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
