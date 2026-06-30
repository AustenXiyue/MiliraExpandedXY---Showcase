using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Framework;

internal interface IDroneTacticSession
{
    void OnEnter(DroneRuntimeContext context);

    void TickActing(DroneRuntimeContext context);

    bool ShouldExit(DroneRuntimeContext context);

    void OnExit(DroneRuntimeContext context, bool interrupted);

    Pawn GetWeaponTarget(DroneRuntimeContext context);
}

internal interface IDroneExecuteModuleDrivenTacticSession : IDroneTacticSession
{
    bool TryTickExecuteModule(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        ExecuteModuleInstance executeModule,
        DecisionUnitSpec spec
    );
}

internal interface IDroneAnchorOffsetProvider
{
    bool TryGetAnchorOffset(out Vector3 offset);
}
