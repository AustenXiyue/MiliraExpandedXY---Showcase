using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using MiliraExpandedXY.Drone.Demo;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal sealed class TendWoundedAllyTacticModule : IDroneTacticModule
{
    public string Id => "TendWoundedAlly";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (TryGetManualTreatmentTarget(runtime, context, spec, out _))
        {
            return 99;
        }

        if (runtime != null && !runtime.IsModuleAutoTargetEnabled(spec?.PrimaryExecuteModuleId))
        {
            return 0;
        }

        if (!TendWoundedAllyUtility.TrySelectTreatmentTarget(context, spec, out TendWoundedAllyTargetInfo bestInfo))
        {
            return 0;
        }

        int priority = spec.Tier;
        DecisionUnitTendRuntimeParams tend = spec.RuntimeParams.Tend;
        if (tend.UseUntendedWoundCountTierBonus)
        {
            priority += bestInfo.UntendedInjuryCount * tend.UntendedWoundTierBonus;
        }

        if (tend.UseBleedOutUrgencyTierBonus
            && bestInfo.TicksUntilBleedOut != int.MaxValue)
        {
            float bleedOutHours = Mathf.Max(0f, bestInfo.TicksUntilBleedOut / 2500f);
            if (bleedOutHours < 12f)
            {
                priority += Mathf.RoundToInt((12f - bleedOutHours) * tend.BleedOutUrgencyTierBonusPerHour);
            }
        }

        if (!bestInfo.HasForeignClaim)
        {
            return Mathf.Clamp(priority, 1, 99);
        }

        float multiplier = tend.AllClaimedPriorityMultiplier;
        return Mathf.Clamp(Mathf.RoundToInt(priority * multiplier), 1, 99);
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        Comp_DemoDroneRuntime runtime = context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime?.TryGetManualModuleTarget(spec?.PrimaryExecuteModuleId, out Thing manualTarget) == true)
        {
            if (manualTarget is Pawn pawnTarget
                && IsValidManualTreatmentTarget(context, spec, pawnTarget))
            {
                return new TendWoundedAllyTacticSession(spec, pawnTarget, manualMode: true, spec.PrimaryExecuteModuleId);
            }

            runtime.ClearManualModuleTarget(spec?.PrimaryExecuteModuleId);
            return null;
        }

        if (runtime != null && !runtime.IsModuleAutoTargetEnabled(spec?.PrimaryExecuteModuleId))
        {
            return null;
        }

        if (!TendWoundedAllyUtility.TrySelectTreatmentTarget(context, spec, out TendWoundedAllyTargetInfo bestInfo))
        {
            return null;
        }

        return new TendWoundedAllyTacticSession(spec, bestInfo.Pawn);
    }

    private static bool TryGetManualTreatmentTarget(
        Comp_DemoDroneRuntime runtime,
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        out Pawn pawnTarget
    )
    {
        pawnTarget = null;
        if (runtime?.TryGetManualModuleTarget(spec?.PrimaryExecuteModuleId, out Thing manualTarget) != true)
        {
            return false;
        }

        pawnTarget = manualTarget as Pawn;
        if (IsValidManualTreatmentTarget(context, spec, pawnTarget))
        {
            return true;
        }

        runtime.ClearManualModuleTarget(spec?.PrimaryExecuteModuleId);
        pawnTarget = null;
        return false;
    }

    private static bool IsValidManualTreatmentTarget(DroneRuntimeContext context, DecisionUnitSpec spec, Pawn target) =>
        context != null
        && target != null
        && context.IsPawnAttackable(target)
        && TendWoundedAllyUtility.HasTreatmentTarget(target, spec, context);
}
