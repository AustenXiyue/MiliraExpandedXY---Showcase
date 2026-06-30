using MiliraExpandedXY.Drone.Core;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

internal sealed class NoneExecuteModule : ExecuteModuleBase
{
    public NoneExecuteModule()
        : base("None") { }

    public override bool CanExecute(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec = null) => false;

    public override bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    ) => false;
}
