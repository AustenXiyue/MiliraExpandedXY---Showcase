using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal sealed class SustainedPierceTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private enum Phase
    {
        Search,
        Pierce,
        Orbit,
        Done
    }

    private readonly DecisionUnitSpec spec;
    private Pawn currentTarget;
    private Phase phase;
    private Vector3 effectCenterPos;
    private Vector3 flightEndPos;
    private Vector3 flightDirection;
    private float orbitAngleDeg;
    private int orbitDirectionSign;
    private int lastOrbitAngleTick = -1;
    private int nextOrbitRepathTick = -1;
    private int nextTargetRescanTick;
    private int noTargetSinceTick = -1;
    private bool pathInitialized;
    private bool flightPathApplied;
    private bool damageAttempted;
    private bool damageApplied;
    private bool noTargetBrakeApplied;
    private bool completed;

    public SustainedPierceTacticSession(DecisionUnitSpec spec, Pawn initialTarget)
    {
        this.spec = spec;
        currentTarget = initialTarget;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        phase = Phase.Search;
        completed = false;
        damageAttempted = false;
        damageApplied = false;
        pathInitialized = false;
        flightPathApplied = false;
        noTargetBrakeApplied = false;
        orbitDirectionSign = 0;
        lastOrbitAngleTick = -1;
        nextOrbitRepathTick = -1;
        nextTargetRescanTick = context?.CurrentTick() ?? 0;
        noTargetSinceTick = -1;

        if (context == null)
        {
            completed = true;
            phase = Phase.Done;
            return;
        }

        if (!IsTargetValid(context, currentTarget))
        {
            TryRefreshTarget(context, force: true);
        }

        if (!IsTargetValid(context, currentTarget))
        {
            noTargetSinceTick = context.CurrentTick();
            return;
        }

        context.TempTarget = currentTarget;
        if (IsExecuteModuleReady(context))
        {
            BeginPierce(context);
        }
        else
        {
            BeginOrbit(context);
        }
    }

    public void TickActing(DroneRuntimeContext context)
    {
        if (completed || context == null)
        {
            completed = true;
            phase = Phase.Done;
            return;
        }

        if (!IsTargetValid(context, currentTarget))
        {
            bool forceRescan = currentTarget != null || noTargetSinceTick < 0;
            currentTarget = null;
            if (!TryRefreshTarget(context, forceRescan))
            {
                EnterNoTargetWait(context);
                return;
            }

            if (IsExecuteModuleReady(context))
            {
                BeginPierce(context);
            }
            else
            {
                BeginOrbit(context);
            }
        }
        else if (phase != Phase.Pierce && context.CurrentTick() >= nextTargetRescanTick)
        {
            TryRefreshTarget(context, force: false);
        }

        if (!IsTargetValid(context, currentTarget))
        {
            EnterNoTargetWait(context);
            return;
        }

        context.TempTarget = currentTarget;
        switch (phase)
        {
            case Phase.Pierce:
                ApplyFlightPath(context);
                if (HasReachedFlightEnd(context) && !context.Movement.HasActivePathPlan)
                {
                    BeginOrbit(context);
                }
                break;
            case Phase.Orbit:
            case Phase.Search:
                if (IsExecuteModuleReady(context))
                {
                    BeginPierce(context);
                }
                else
                {
                    UpdateOrbit(context);
                }
                break;
            case Phase.Done:
                completed = true;
                break;
        }
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        if (completed)
        {
            return true;
        }

        if (context == null)
        {
            return true;
        }

        if (noTargetSinceTick >= 0)
        {
            int noTargetExitTicks = spec.RuntimeParams.SustainedPierce.NoTargetExitTicks;
            return context.CurrentTick() - noTargetSinceTick >= noTargetExitTicks;
        }

        return false;
    }

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        if (context != null && context.TempTarget == currentTarget)
        {
            context.TempTarget = null;
        }

        if (context?.Movement != null)
        {
            context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
            context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
        }

    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context) =>
        IsTargetValid(context, currentTarget) ? currentTarget : null;

    public bool TryTickExecuteModule(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        ExecuteModuleInstance executeModule,
        DecisionUnitSpec spec
    )
    {
        if (phase == Phase.Pierce
            && !damageAttempted
            && IsTargetValid(context, currentTarget)
            && HasPassedEffectCenter(context))
        {
            damageAttempted = true;
            damageApplied = executeModule?.Module?.TryExecute(context, drone, caster, currentTarget, spec) == true;
        }

        return true;
    }

    private bool TryRefreshTarget(DroneRuntimeContext context, bool force)
    {
        if (context == null)
        {
            return false;
        }

        int now = context.CurrentTick();
        if (!force && now < nextTargetRescanTick)
        {
            return IsTargetValid(context, currentTarget);
        }

        nextTargetRescanTick = now + spec.RuntimeParams.SustainedPierce.TargetRescanCooldownTicks;
        if (!SustainedPierceTacticModule.TryResolveTarget(context, spec, out Pawn resolved))
        {
            return false;
        }

        currentTarget = resolved;
        context.TempTarget = currentTarget;
        noTargetSinceTick = -1;
        noTargetBrakeApplied = false;
        return true;
    }

    private void EnterNoTargetWait(DroneRuntimeContext context)
    {
        if (noTargetSinceTick < 0)
        {
            noTargetSinceTick = context.CurrentTick();
        }

        phase = Phase.Search;
        currentTarget = null;
        context.TempTarget = null;
        pathInitialized = false;
        flightPathApplied = false;
        if (!noTargetBrakeApplied)
        {
            context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
            context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
            context.Movement.ClearPathPlan();
            context.Movement.ClearFlightCommand();
            noTargetBrakeApplied = true;
        }
    }

    private void BeginPierce(DroneRuntimeContext context)
    {
        phase = Phase.Pierce;
        damageAttempted = false;
        damageApplied = false;
        pathInitialized = false;
        flightPathApplied = false;
        noTargetBrakeApplied = false;
        orbitDirectionSign = 0;
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
        InitializeFlightPath(context);
    }

    private void BeginOrbit(DroneRuntimeContext context)
    {
        phase = Phase.Orbit;
        pathInitialized = false;
        flightPathApplied = false;
        noTargetBrakeApplied = false;
        if (orbitDirectionSign == 0)
        {
            orbitDirectionSign = Rand.Bool ? 1 : -1;
        }

        Vector3 targetPos = GetTargetPos();
        Vector3 currentPos = context.GetDroneLogicWorldPos();
        currentPos.y = 0f;
        Vector3 offset = currentPos - targetPos;
        offset.y = 0f;
        if (offset.sqrMagnitude < 0.001f)
        {
            offset = Vector3.right;
        }

        orbitAngleDeg = Mathf.Atan2(offset.z, offset.x) * Mathf.Rad2Deg;
        lastOrbitAngleTick = context.CurrentTick();
        nextOrbitRepathTick = -1;
        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
        UpdateOrbit(context);
    }

    private void InitializeFlightPath(DroneRuntimeContext context)
    {
        if (context?.Map == null || currentTarget == null)
        {
            return;
        }

        effectCenterPos = GetTargetPos();
        Vector3 startPos = context.GetDroneLogicWorldPos();
        startPos.y = 0f;
        Vector3 direction = effectCenterPos - startPos;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = effectCenterPos - context.GetOwnerAnchorPos();
            direction.y = 0f;
        }

        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = Vector3.forward;
        }

        flightDirection = direction.normalized;
        float overrunDistance = spec.RuntimeParams.SustainedPierce.OverrunDistanceCells;
        flightEndPos = effectCenterPos + flightDirection * overrunDistance;
        if (!flightEndPos.ToIntVec3().InBounds(context.Map))
        {
            flightEndPos = ClampToMapBounds(flightEndPos, context.Map);
        }

        context.Movement.ResetFollowMovement(flightEndPos.ToIntVec3());
        pathInitialized = true;
        ApplyFlightPath(context);
    }

    private void ApplyFlightPath(DroneRuntimeContext context)
    {
        if (context == null || !pathInitialized || flightPathApplied)
        {
            return;
        }

        Vector3 ownerAnchorPos = context.GetOwnerAnchorPos();
        FlightKinematicsProfile tempProfile = new FlightKinematicsProfile().CopyValuesFrom(
            ProfileTestSettingStorage.LivePiercingRun
        );
        //tempProfile.DirectionalBrakePlanningSafetyFactor = 2f;
        context.Movement.SetFlightProfile(tempProfile);
        context.Movement.ApplyPathPlan(new DronePathPlan(new[]
        {
            new DronePathNode(
                flightEndPos,
                "SustainedPierceFlyThroughHold",
                null,
                DronePathApproachStyle.Default,
                tempProfile,
                null,
                false,
                null,
                0f,
                DroneSpeedApproachMode.Predictive,
                ownerAnchorPos,
                15
            ),
            new DronePathNode(
                flightEndPos,
                "SustainedPierceFlyThroughDone",
                null,
                DronePathApproachStyle.Default,
                tempProfile,
                null,
                null,
                null,
                0f,
                DroneSpeedApproachMode.HardBrake,
                ownerAnchorPos,
                1
            )
        }));
        flightPathApplied = true;
    }

    private void UpdateOrbit(DroneRuntimeContext context)
    {
        if (context == null || !IsTargetValid(context, currentTarget))
        {
            return;
        }

        int now = context.CurrentTick();
        if (lastOrbitAngleTick >= 0)
        {
            float angularSpeed = spec.RuntimeParams.SustainedPierce.OrbitAngularSpeedDegPerSecond;
            orbitAngleDeg += orbitDirectionSign * angularSpeed * ((now - lastOrbitAngleTick) / 60f);
        }

        lastOrbitAngleTick = now;
        if (now < nextOrbitRepathTick)
        {
            return;
        }

        nextOrbitRepathTick = now + spec.RuntimeParams.SustainedPierce.OrbitRepathIntervalTicks;
        Vector3 targetPos = GetTargetPos();
        float radius = spec.RuntimeParams.SustainedPierce.OrbitRadiusCells;
        float rad = orbitAngleDeg * Mathf.Deg2Rad;
        Vector3 orbitPos = targetPos + new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * radius;
        if (context.Map != null && !orbitPos.ToIntVec3().InBounds(context.Map))
        {
            orbitPos = ClampToMapBounds(orbitPos, context.Map);
        }

        context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                orbitPos,
                "SustainedPierceOrbit",
                null,
                DronePathApproachStyle.Transit,
                ProfileTestSettingStorage.LiveDefault,
                null,
                false
            ),
            "SustainedPierceOrbit"
        );
    }

    private bool IsExecuteModuleReady(DroneRuntimeContext context)
    {
        ExecuteModuleInstance executeModule =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec);
        return executeModule != null && context.CurrentTick() >= executeModule.NextExecuteTick;
    }

    private bool HasPassedEffectCenter(DroneRuntimeContext context)
    {
        if (context == null)
        {
            return false;
        }

        Vector3 currentPos = context.GetDroneLogicWorldPos();
        currentPos.y = 0f;
        float releaseDistance = spec.RuntimeParams.SustainedPierce.ReleaseDistanceCells;
        if (HorizontalDistance(currentPos, effectCenterPos) <= releaseDistance + 0.1f)
        {
            return true;
        }

        Vector3 fromCenter = currentPos - effectCenterPos;
        fromCenter.y = 0f;
        return Vector3.Dot(fromCenter, flightDirection) >= 0f;
    }

    private bool HasReachedFlightEnd(DroneRuntimeContext context)
    {
        if (context == null)
        {
            return false;
        }

        float reachDistance = spec.RuntimeParams.SustainedPierce.FlightEndReachDistanceCells;
        return HorizontalDistance(context.GetDroneLogicWorldPos(), flightEndPos)
            <= reachDistance + 0.1f;
    }

    private Vector3 GetTargetPos()
    {
        Vector3 pos = currentTarget.DrawPos;
        pos.y = 0f;
        return pos;
    }

    private static bool IsTargetValid(DroneRuntimeContext context, Pawn target)
    {
        return context != null
            && target != null
            && !target.Destroyed
            && !target.Dead
            && target.Spawned
            && target.Map == context.Map
            && context.IsPawnHostileTarget(target);
    }

    private static Vector3 ClampToMapBounds(Vector3 pos, Map map)
    {
        float maxX = Mathf.Max(0f, map.Size.x - 1f);
        float maxZ = Mathf.Max(0f, map.Size.z - 1f);
        return new Vector3(Mathf.Clamp(pos.x, 0f, maxX), 0f, Mathf.Clamp(pos.z, 0f, maxZ));
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
