using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Enums;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision;

internal sealed class DroneCompositeAction : DroneActionBase
{
    private readonly DecisionUnitSpec spec;
    private readonly IDroneTacticSession session;

    internal DroneCompositeAction(DecisionUnitSpec spec, IDroneTacticSession session)
        : base(
            spec.BehaviorId,
            spec.Tier
        )
    {
        this.spec = spec;
        this.session = session;
    }

    public override void OnEnter(DroneRuntimeContext context) => session.OnEnter(context);

    public override void TickActing(DroneRuntimeContext context) => session.TickActing(context);

    public override bool ShouldExit(DroneRuntimeContext context) => session.ShouldExit(context);

    public override void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        session.OnExit(context, interrupted);
        context?.Movement?.SetYawBasisPolicy(DroneYawBasisPolicy.HoldCurrent);
    }

    public override void TickWeapon(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster
    )
    {
        string executeModuleId = spec?.PrimaryExecuteModuleId;
        if (string.IsNullOrWhiteSpace(executeModuleId)
            || string.Equals(executeModuleId.Trim(), "None", System.StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ExecuteModuleInstance executeModule = drone?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec);
        if (session is IDroneExecuteModuleDrivenTacticSession executeModuleDrivenSession
            && executeModuleDrivenSession.TryTickExecuteModule(context, drone, caster, executeModule, spec))
        {
            return;
        }

        if (executeModule?.Module == null)
        {
            return;
        }

        Pawn target = session.GetWeaponTarget(context);
        executeModule.Module.TryExecute(context, drone, caster, target, spec);
    }

    public override Pawn PeekDemoProjectileTarget(DroneRuntimeContext context) => session.GetWeaponTarget(context);

    public override bool TryGetAnchorOffset(out Vector3 offset)
    {
        if (session is IDroneAnchorOffsetProvider provider)
        {
            return provider.TryGetAnchorOffset(out offset);
        }

        offset = Vector3.zero;
        return false;
    }
}
