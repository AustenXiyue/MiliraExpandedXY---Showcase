using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal sealed class ShieldNodeProjectionTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private readonly DecisionUnitSpec spec;
    private readonly bool manualMode;
    private int executeProgressTicks;

    public ShieldNodeProjectionTacticSession(DecisionUnitSpec spec, bool manualMode)
    {
        this.spec = spec;
        this.manualMode = manualMode;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        if (context == null)
        {
            return;
        }

        executeProgressTicks = 0;
        FlightKinematicsProfile profile = new FlightKinematicsProfile().CopyValuesFrom(ProfileTestSettingStorage.LiveDefault);
        profile.SpringFrequencyHz = 2f;
        context.Movement.SetFlightProfile(profile);
        context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
        context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
        context.Movement.AttenuateHorizontalVelocity(0.42f);
        if (context.DroneThing != null)
        {
            Comp_DemoDroneRuntime runtime = context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>();
            ExecuteModuleInstance executeModule = runtime?.ResolveExecuteModule(spec);
            executeModule?.Module?.TryExecute(context, context.DroneThing, context.DroneThing, null, spec);
        }

        ApplyFollow(context);
    }

    public void TickActing(DroneRuntimeContext context)
    {
        if (context == null)
        {
            return;
        }

        ApplyFollow(context);
        executeProgressTicks++;
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        if (context?.DroneThing == null)
        {
            return true;
        }

        Comp_DemoDroneRuntime runtime = context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime == null)
        {
            return true;
        }

        if (!ShieldNodeProjectionEnergyGate.HasEnergy(context))
        {
            return true;
        }

        if (manualMode)
        {
            return !runtime.JointShieldCommand.HasCommand
                && (
                    !runtime.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode manualNode)
                    || manualNode.CreatorDroneId != context.DroneThing.thingIDNumber
                );
        }

        if (runtime.JointShieldCommand.HasCommand)
        {
            return false;
        }

        if (runtime.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode node)
            && !node.ContainsDrone(context.DroneThing.thingIDNumber))
        {
            runtime.ClearCurrentJointShieldNode(node.NodeId);
            node = null;
        }

        if (node == null)
        {
            DecisionUnitShieldNodeRuntimeParams shield = spec.RuntimeParams.ShieldNode;
            if (!runtime.JointShieldAutoJoinEnabled)
            {
                return true;
            }

            int now = context.CurrentTick();
            if (runtime.IsRuntimeTickGateActive(ShieldNodeProjectionTacticModule.AutoJoinScanTickGateKey, now))
            {
                return true;
            }

            if (JointShieldNodeUtility.TryFindBestNodeForOwnerWindow(context, spec, out _, shield.PreferLowMemberCount))
            {
                return false;
            }

            runtime.SetRuntimeTickGateUntil(
                ShieldNodeProjectionTacticModule.AutoJoinScanTickGateKey,
                now + ShieldNodeProjectionTacticModule.AutoJoinScanMissCooldownTicks
            );
            return true;
        }

        return false;
    }

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        if (context?.DroneThing != null)
        {
            Comp_DemoDroneRuntime runtime = context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>();
            bool shouldLeaveNode = runtime?.JointShieldCommand.CommandType == JointShieldCommandType.LeaveNode;
            if (shouldLeaveNode && runtime.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode node))
            {
                node.RemoveDrone(context.DroneThing.thingIDNumber, clearRuntimeState: true);
            }
        }

        if (context != null)
        {
            context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
        }
    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context) => null;

    public bool TryTickExecuteModule(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        ExecuteModuleInstance executeModule,
        DecisionUnitSpec spec
    )
    {
        if (context == null || drone == null || executeModule?.Module == null)
        {
            return true;
        }

        if (!ShieldNodeProjectionEnergyGate.HasEnergy(context))
        {
            return true;
        }

        int refreshTicks = spec.RuntimeParams.ShieldNode.RefreshIntervalTicks;
        if (executeProgressTicks < refreshTicks)
        {
            return true;
        }

        executeProgressTicks = 0;
        executeModule.Module.TryExecute(context, drone, caster, null, spec);
        ApplyFollow(context);
        return true;
    }

    private void ApplyFollow(DroneRuntimeContext context)
    {
        if (context?.DroneThing == null)
        {
            return;
        }

        ResolveAnchorPose(context, out Vector3 anchorPos, out Vector3 headingTargetPos, out bool useHeadingTarget);
        context.Movement.ApplySinglePathNode(
            new DronePathNode(
                anchorPos,
                "ShieldNodeHover",
                null,
                DronePathApproachStyle.Default,
                null,
                null,
                null,
                null,
                null,
                null,
                useHeadingTarget ? headingTargetPos : null,
                useHeadingTarget ? 1 : null
            ),
            "ShieldNodeHover"
        );
    }

    private void ResolveAnchorPose(
        DroneRuntimeContext context,
        out Vector3 anchorPos,
        out Vector3 headingTargetPos,
        out bool useHeadingTarget
    )
    {
        anchorPos = context.GetDroneLogicWorldPos();
        anchorPos.y = 0f;
        headingTargetPos = anchorPos;
        useHeadingTarget = false;
        Comp_DemoDroneRuntime runtime = context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime?.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode node) == true)
        {
            if (!node.ContainsDrone(context.DroneThing.thingIDNumber))
            {
                runtime.ClearCurrentJointShieldNode(node.NodeId);
            }
            else
            {
                DecisionUnitShieldNodeRuntimeParams shield = spec.RuntimeParams.ShieldNode;
                float edgeInset = shield.OrbitEdgeInsetCells;
                float headingLookAhead = shield.OrbitHeadingLookAheadCells;
                if (node.TryGetMemberOrbitPose(context.DroneThing.thingIDNumber, edgeInset, headingLookAhead, out anchorPos, out headingTargetPos))
                {
                    useHeadingTarget = true;
                    return;
                }
            }
        }

        if (manualMode && runtime?.JointShieldCommand.CommandType == JointShieldCommandType.CreateOrJoinAtCell)
        {
            Vector3 targetPos = runtime.JointShieldCommand.TargetCell.ToVector3Shifted();
            targetPos.y = 0f;
            anchorPos = targetPos;
            return;
        }
    }
}
