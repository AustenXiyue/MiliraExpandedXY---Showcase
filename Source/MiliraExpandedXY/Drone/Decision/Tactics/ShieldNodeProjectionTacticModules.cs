using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using MiliraExpandedXY.Drone.Demo;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal sealed class ShieldNodeProjectionTacticModule : IDroneTacticModule
{
    internal const string AutoJoinScanTickGateKey = "tactic.ShieldNodeProjection.autoJoinScan";
    internal const int AutoJoinScanMissCooldownTicks = 60;

    public string Id => "ShieldNodeProjection";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (context?.DroneThing == null || !ShieldNodeProjectionEnergyGate.HasEnergy(context))
        {
            return 0;
        }

        Comp_DemoDroneRuntime runtime = context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>();
        DecisionUnitShieldNodeRuntimeParams shield = spec.RuntimeParams.ShieldNode;
        bool manualMode = shield.Role == DecisionUnitShieldNodeRole.Hub;
        if (manualMode)
        {
            if (runtime == null || !runtime.HasManualShieldNodeProjectionDecisionUnit())
            {
                return 0;
            }

            if (runtime.JointShieldCommand.HasCommand)
            {
                return spec.Tier;
            }

            return runtime.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode node)
                && node.CreatorDroneId == context.DroneThing.thingIDNumber
                    ? spec.Tier
                    : 0;
        }

        if (runtime == null || !runtime.HasAutoShieldNodeProjectionDecisionUnit())
        {
            return 0;
        }

        if (runtime.JointShieldCommand.HasCommand)
        {
            return spec.Tier;
        }

        if (runtime.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode currentNode))
        {
            return currentNode.DistanceToOwner(context.OwnerPawn) <= shield.MaxOwnerDistanceCells + 0.1f ? spec.Tier : 0;
        }

        if (!runtime.JointShieldAutoJoinEnabled)
        {
            return 0;
        }

        int now = context.CurrentTick();
        if (runtime.IsRuntimeTickGateActive(AutoJoinScanTickGateKey, now))
        {
            return 0;
        }

        if (JointShieldNodeUtility.TryFindBestNodeForOwnerWindow(context, spec, out _, shield.PreferLowMemberCount))
        {
            return spec.Tier;
        }

        runtime.SetRuntimeTickGateUntil(AutoJoinScanTickGateKey, now + AutoJoinScanMissCooldownTicks);
        return 0;
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (context?.DroneThing == null || !ShieldNodeProjectionEnergyGate.HasEnergy(context))
        {
            return null;
        }

        Comp_DemoDroneRuntime runtime = context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>();
        DecisionUnitShieldNodeRuntimeParams shield = spec.RuntimeParams.ShieldNode;
        bool manualMode = shield.Role == DecisionUnitShieldNodeRole.Hub;
        if (manualMode)
        {
            if (runtime == null || !runtime.HasManualShieldNodeProjectionDecisionUnit())
            {
                return null;
            }

            return runtime.JointShieldCommand.HasCommand
                || (
                    runtime.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode node)
                    && node.CreatorDroneId == context.DroneThing.thingIDNumber
                )
                ? new ShieldNodeProjectionTacticSession(spec, manualMode: true)
                : null;
        }

        if (runtime == null || !runtime.HasAutoShieldNodeProjectionDecisionUnit())
        {
            return null;
        }

        if (runtime.JointShieldCommand.HasCommand)
        {
            return new ShieldNodeProjectionTacticSession(spec, manualMode: false);
        }

        if (runtime.TryResolveCurrentJointShieldNode(out _))
        {
            return new ShieldNodeProjectionTacticSession(spec, manualMode: false);
        }

        int now = context.CurrentTick();
        bool autoJoinEnabled = runtime.JointShieldAutoJoinEnabled
            && !runtime.IsRuntimeTickGateActive(AutoJoinScanTickGateKey, now);
        if (!autoJoinEnabled || !JointShieldNodeUtility.TryFindBestNodeForOwnerWindow(context, spec, out _, shield.PreferLowMemberCount))
        {
            return null;
        }

        return new ShieldNodeProjectionTacticSession(spec, manualMode: false);
    }
}

internal sealed class AutoShieldNodeProjectionTacticModule : IDroneTacticModule
{
    public string Id => "AutoShieldNodeProjection";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (context?.DroneThing == null || !ShieldNodeProjectionEnergyGate.HasEnergy(context))
        {
            return 0;
        }

        Comp_DemoDroneRuntime runtime = context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime == null || !runtime.HasAutoShieldNodeProjectionDecisionUnit())
        {
            return 0;
        }

        if (runtime.JointShieldCommand.HasCommand)
        {
            return spec.Tier;
        }

        DecisionUnitShieldNodeRuntimeParams shield = spec.RuntimeParams.ShieldNode;
        if (runtime.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode currentNode))
        {
            return currentNode.DistanceToOwner(context.OwnerPawn) <= shield.MaxOwnerDistanceCells + 0.1f ? spec.Tier : 0;
        }

        if (!runtime.JointShieldAutoJoinEnabled)
        {
            return 0;
        }

        int now = context.CurrentTick();
        if (runtime.IsRuntimeTickGateActive(ShieldNodeProjectionTacticModule.AutoJoinScanTickGateKey, now))
        {
            return 0;
        }

        if (JointShieldNodeUtility.TryFindBestNodeForOwnerWindow(context, spec, out _, shield.PreferLowMemberCount))
        {
            return spec.Tier;
        }

        runtime.SetRuntimeTickGateUntil(
            ShieldNodeProjectionTacticModule.AutoJoinScanTickGateKey,
            now + ShieldNodeProjectionTacticModule.AutoJoinScanMissCooldownTicks
        );
        return 0;
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (context?.DroneThing == null || !ShieldNodeProjectionEnergyGate.HasEnergy(context))
        {
            return null;
        }

        Comp_DemoDroneRuntime runtime = context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime == null || !runtime.HasAutoShieldNodeProjectionDecisionUnit())
        {
            return null;
        }

        if (runtime.JointShieldCommand.HasCommand)
        {
            return new ShieldNodeProjectionTacticSession(spec, manualMode: false);
        }

        if (runtime.TryResolveCurrentJointShieldNode(out _))
        {
            return new ShieldNodeProjectionTacticSession(spec, manualMode: false);
        }

        DecisionUnitShieldNodeRuntimeParams shield = spec.RuntimeParams.ShieldNode;
        int now = context.CurrentTick();
        bool autoJoinEnabled = runtime.JointShieldAutoJoinEnabled
            && !runtime.IsRuntimeTickGateActive(ShieldNodeProjectionTacticModule.AutoJoinScanTickGateKey, now);
        if (!autoJoinEnabled || !JointShieldNodeUtility.TryFindBestNodeForOwnerWindow(context, spec, out _, shield.PreferLowMemberCount))
        {
            return null;
        }

        return new ShieldNodeProjectionTacticSession(spec, manualMode: false);
    }
}

internal sealed class ManualShieldNodeProjectionTacticModule : IDroneTacticModule
{
    public string Id => "ManualShieldNodeProjection";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (context?.DroneThing == null || !ShieldNodeProjectionEnergyGate.HasEnergy(context))
        {
            return 0;
        }

        Comp_DemoDroneRuntime runtime = context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime == null || !runtime.HasManualShieldNodeProjectionDecisionUnit())
        {
            return 0;
        }

        if (runtime.JointShieldCommand.HasCommand)
        {
            return spec.Tier;
        }

        return runtime.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode node)
            && node.CreatorDroneId == context.DroneThing.thingIDNumber
                ? spec.Tier
                : 0;
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (context?.DroneThing == null || !ShieldNodeProjectionEnergyGate.HasEnergy(context))
        {
            return null;
        }

        Comp_DemoDroneRuntime runtime = context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime == null || !runtime.HasManualShieldNodeProjectionDecisionUnit())
        {
            return null;
        }

        return runtime.JointShieldCommand.HasCommand
            || (
                runtime.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode node)
                && node.CreatorDroneId == context.DroneThing.thingIDNumber
            )
            ? new ShieldNodeProjectionTacticSession(spec, manualMode: true)
            : null;
    }
}

internal static class ShieldNodeProjectionEnergyGate
{
    public static bool HasEnergy(DroneRuntimeContext context)
    {
        return context?.OwnerPawn != null
            && context.DroneThing != null
            && DroneCarrierUtility.HasPositiveCarrierEnergyForDrone(context.OwnerPawn, context.DroneThing.thingIDNumber);
    }
}
