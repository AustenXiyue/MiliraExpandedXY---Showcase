using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using Verse;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

internal interface IExecuteModule
{
    string Id { get; }

    void Bind(ExecuteModuleInstance instance);

    void ResetExecutionState();

    bool CanExecute(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec = null);

    bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    );

    void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows);
}

internal interface IExecuteModuleTargetFilter
{
    bool AllowsTargetCandidate(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec);
}

internal interface IExecuteModuleThingTarget
{
    bool CanExecuteThingTarget(DroneRuntimeContext context, Thing target, DecisionUnitSpec spec = null);

    bool TryExecuteThingTarget(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Thing target,
        DecisionUnitSpec spec = null
    );
}

internal interface IExecuteModuleRoundCompletionStatus
{
    bool LastExecutionCompletedRound { get; }
}

internal static class ExecuteModuleTargetFilterUtility
{
    internal static Predicate<Pawn> Resolve(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (context?.DroneThing == null || spec == null)
        {
            return null;
        }

        ExecuteModuleInstance instance = context.DroneThing
            .TryGetComp<Comp_DemoDroneRuntime>()
            ?.ResolveExecuteModule(spec);
        return instance?.Module is IExecuteModuleTargetFilter filter
            ? pawn => filter.AllowsTargetCandidate(context, pawn, spec)
            : null;
    }
}

internal static class ExecuteModuleThingTargetUtility
{
    internal static IExecuteModuleThingTarget Resolve(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (context?.DroneThing == null || spec == null)
        {
            return null;
        }

        return context.DroneThing
            .TryGetComp<Comp_DemoDroneRuntime>()
            ?.ResolveExecuteModule(spec)
            ?.Module as IExecuteModuleThingTarget;
    }
}

internal sealed class ExecuteModuleEditorInfoContext
{
    public string ModuleId { get; set; }
    public string LogicId { get; set; }
    public float CombatEfficiency { get; set; } = 1f;
    public float NonDamageEfficiency { get; set; } = 1f;
    public float BaseEnergyCost { get; set; } = 0f;
    public Func<string, string, string> ResolveParamValue { get; set; }
    public Func<string, string, string> ResolveInitialParamValue { get; set; }
    public Func<string, string, string> ResolveDefaultParamValue { get; set; }
    public Func<int, string> FormatTicks { get; set; }
}

internal sealed class ExecuteModuleEditorInfoRow
{
    public string label;
    public string description;
    public string value;
    public float? valueForColor;
    public float? initialValueForColor;
    public float? defaultValueForColor;
    public bool invertColorDirection;
    public Color? valueColor;
}
