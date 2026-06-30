using System;
using System.Collections.Generic;
using System.Globalization;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

internal sealed class ShieldNodeProjectionExecuteModule : ExecuteModuleBase, ITimedTreatmentExecuteModule
{
    public const string HardeningEnabledParamKey = "module.shieldNode.hardeningEnabled";
    public const string HardeningBillableDamageCapParamKey = "module.shieldNode.hardeningBillableDamageCap";
    private const string LegacyHardeningMaxLossPerHitParamKey = "module.shieldNode.hardeningMaxLossPerHit";
    private const float LegacyDefaultHardeningMaxLossPerHit = 30f;
    public const string StrengthPoolPercentParamKey = "module.shieldNode.strengthPoolPercent";
    public const string RechargeSpeedPercentParamKey = "module.shieldNode.rechargeSpeedPercent";
    public const float DefaultHardeningBillableDamageCap = Hediff_DronePersonalShield.HardenedMaxBillableDamagePerHit;

    private bool hardeningEnabled;
    private float hardeningBillableDamageCap = DefaultHardeningBillableDamageCap;
    private float strengthPoolMultiplier = 1f;
    private float rechargeSpeedMultiplier = 1f;

    public ShieldNodeProjectionExecuteModule()
        : base("ShieldNodeProjection") { }

    public int RequiredTreatmentTicks => 30;

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        hardeningEnabled = false;
        hardeningBillableDamageCap = DefaultHardeningBillableDamageCap;
        strengthPoolMultiplier = 1f;
        rechargeSpeedMultiplier = 1f;

        if (instance?.Config?.parameters == null)
        {
            return;
        }

        for (int i = 0; i < instance.Config.parameters.Count; i++)
        {
            DecisionParamEntry entry = instance.Config.parameters[i];
            string key = entry?.key?.Trim();
            string value = entry?.value?.Trim();
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            if (string.Equals(key, HardeningEnabledParamKey, StringComparison.OrdinalIgnoreCase)
                && bool.TryParse(value, out bool parsedHardening))
            {
                hardeningEnabled = parsedHardening;
            }
            else if (string.Equals(key, HardeningBillableDamageCapParamKey, StringComparison.OrdinalIgnoreCase)
                && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedHardeningBillableCap))
            {
                hardeningBillableDamageCap = Mathf.Max(0f, parsedHardeningBillableCap);
            }
            else if (string.Equals(key, LegacyHardeningMaxLossPerHitParamKey, StringComparison.OrdinalIgnoreCase)
                && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedLegacyHardeningMaxLoss))
            {
                hardeningBillableDamageCap = Mathf.Approximately(parsedLegacyHardeningMaxLoss, LegacyDefaultHardeningMaxLossPerHit)
                    ? DefaultHardeningBillableDamageCap
                    : Mathf.Max(0f, parsedLegacyHardeningMaxLoss);
            }
            else if (string.Equals(key, StrengthPoolPercentParamKey, StringComparison.OrdinalIgnoreCase)
                && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedStrengthPoolPercent))
            {
                strengthPoolMultiplier = Mathf.Clamp(parsedStrengthPoolPercent, 100f, 200f) / 100f;
            }
            else if (string.Equals(key, RechargeSpeedPercentParamKey, StringComparison.OrdinalIgnoreCase)
                && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedRechargeSpeedPercent))
            {
                rechargeSpeedMultiplier = Mathf.Clamp(parsedRechargeSpeedPercent, 100f, 200f) / 100f;
            }
        }
    }

    public override bool CanExecute(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec = null)
    {
        if (context?.DroneThing == null || context.Map == null)
        {
            return false;
        }

        int ticksGame = Find.TickManager?.TicksGame ?? 0;
        return Instance == null || ticksGame >= Instance.NextExecuteTick;
    }

    public override bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    )
    {
        if (!CanExecute(context, target, spec))
        {
            return false;
        }

        Comp_DemoDroneRuntime runtime = drone.TryGetComp<Comp_DemoDroneRuntime>();
        if (runtime == null)
        {
            return false;
        }

        DecisionUnitShieldNodeRuntimeParams shield = spec == null
            ? new DecisionUnitShieldNodeRuntimeParams(null, null, null, null)
            : spec.RuntimeParams.ShieldNode;
        bool isHub = shield.Role == DecisionUnitShieldNodeRole.Hub;
        bool isSubgroup = shield.Role == DecisionUnitShieldNodeRole.Subgroup;

        if (runtime.JointShieldCommand.CommandType == JointShieldCommandType.LeaveNode)
        {
            if (isSubgroup && runtime.CurrentJointShieldNodeAutoJoined)
            {
                runtime.SetJointShieldAutoJoinEnabled(false);
            }

            if (runtime.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode leaveNode))
            {
                if (isHub && leaveNode.CreatorDroneId == drone.thingIDNumber)
                {
                    leaveNode.BeginDismiss();
                }
                else
                {
                    leaveNode.RemoveDrone(drone.thingIDNumber, clearRuntimeState: true);
                }
            }

            runtime.ClearJointShieldCommand();
            ArmCooldown();
            return true;
        }

        int ownerPawnThingId = context.OwnerPawn?.thingIDNumber ?? -1;
        float maxCandidateDistance = shield.MaxCandidateDistanceCells;
        float nodeRadius = shield.NodeRadiusCells;
        int maxMembers = shield.MaxMembers;
        float strengthPerDrone = shield.StrengthPerDrone;
        float rechargePerDrone = shield.RechargePerDronePerTick;
        float breakPenalty = shield.BreakPenalty;

        if (!DroneCarrierUtility.HasPositiveCarrierEnergyForDrone(context.OwnerPawn, drone.thingIDNumber))
        {
            if (runtime.JointShieldCommand.HasCommand)
            {
                runtime.ClearJointShieldCommand();
            }

            return false;
        }

        if (runtime.JointShieldCommand.CommandType == JointShieldCommandType.CreateOrJoinAtCell)
        {
            IntVec3 targetCell = runtime.JointShieldCommand.TargetCell;
            if (!targetCell.IsValid || !targetCell.InBounds(context.Map))
            {
                runtime.ClearJointShieldCommand();
                return false;
            }

            runtime.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode currentNode);
            if (JointShieldNodeUtility.TryFindBestCoveringNode(
                context.Map,
                targetCell,
                ownerPawnThingId,
                maxCandidateDistance,
                nodeRadius,
                out Comp_JointShieldNode targetNode))
            {
                if (currentNode != null && currentNode.NodeId == targetNode.NodeId)
                {
                    runtime.ClearJointShieldCommand();
                    ArmCooldown();
                    return true;
                }

                if (isHub)
                {
                    if (context.OwnerPawn?.Faction == Faction.OfPlayer)
                    {
                        Messages.Message("Hub shield projection drones cannot join existing shield nodes.", MessageTypeDefOf.RejectInput, false);
                    }

                    runtime.ClearJointShieldCommand();
                    return false;
                }

                if (targetNode.IsFull)
                {
                    if (context.OwnerPawn?.Faction == Faction.OfPlayer)
                    {
                        Messages.Message("Joint shield node is full.", MessageTypeDefOf.RejectInput, false);
                    }

                    runtime.ClearJointShieldCommand();
                    return false;
                }

                if (!targetNode.CanAcceptSupport)
                {
                    return true;
                }

                if (currentNode != null)
                {
                    currentNode.RemoveDrone(drone.thingIDNumber, clearRuntimeState: true);
                }

                if (targetNode.AddDrone(drone, autoJoined: false))
                {
                    runtime.ClearJointShieldCommand();
                    ArmCooldown();
                    return true;
                }

                runtime.ClearJointShieldCommand();
                return false;
            }

            if (isSubgroup)
            {
                if (context.OwnerPawn?.Faction == Faction.OfPlayer)
                {
                    Messages.Message("Support shield projection drones can only join existing shield nodes.", MessageTypeDefOf.RejectInput, false);
                }

                runtime.ClearJointShieldCommand();
                return false;
            }

            if (currentNode != null)
            {
                runtime.ClearJointShieldCommand();
                ArmCooldown();
                return true;
            }

            float arrivalDistance = shield.CreateArrivalDistanceCells;
            Vector3 targetPos = targetCell.ToVector3Shifted();
            if ((context.GetDroneLogicWorldPos() - targetPos).Yto0().sqrMagnitude > arrivalDistance * arrivalDistance)
            {
                return true;
            }

            Thing spawnedNodeThing = GenSpawn.Spawn(ThingMaker.MakeThing(Defof_MEXY.MEXY_JointShieldNode), targetCell, context.Map);
            Comp_JointShieldNode spawnedNode = spawnedNodeThing.TryGetComp<Comp_JointShieldNode>();
            if (spawnedNode == null)
            {
                spawnedNodeThing.Destroy(DestroyMode.Vanish);
                runtime.ClearJointShieldCommand();
                return false;
            }

            if (!spawnedNode.Initialize(
                drone,
                context.OwnerPawn,
                nodeRadius,
                maxMembers,
                strengthPerDrone,
                rechargePerDrone,
                breakPenalty,
                hardeningEnabled,
                hardeningBillableDamageCap,
                strengthPoolMultiplier,
                rechargeSpeedMultiplier
            ))
            {
                if (!spawnedNodeThing.Destroyed)
                {
                    spawnedNodeThing.Destroy(DestroyMode.Vanish);
                }

                runtime.ClearJointShieldCommand();
                return false;
            }

            runtime.ClearJointShieldCommand();
            ArmCooldown();
            return true;
        }

        if (runtime.TryResolveCurrentJointShieldNode(out Comp_JointShieldNode resolvedCurrentNode))
        {
            if (resolvedCurrentNode.ContainsDrone(drone.thingIDNumber))
            {
                ArmCooldown();
                return true;
            }

            runtime.ClearCurrentJointShieldNode(resolvedCurrentNode.NodeId);
        }

        bool autoJoinEnabled = isSubgroup && runtime.JointShieldAutoJoinEnabled;
        if (autoJoinEnabled)
        {
            if (JointShieldNodeUtility.TryFindBestNodeForOwnerWindow(context, spec, out Comp_JointShieldNode autoNode, shield.PreferLowMemberCount)
                && autoNode.CanAcceptSupport
                && autoNode.AddDrone(drone, autoJoined: true))
            {
                ArmCooldown();
                return true;
            }

            runtime.SetRuntimeTickGateUntil(
                ShieldNodeProjectionTacticModule.AutoJoinScanTickGateKey,
                context.CurrentTick() + ShieldNodeProjectionTacticModule.AutoJoinScanMissCooldownTicks
            );
        }

        ArmCooldown();
        return false;
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        if (rows == null)
        {
            return;
        }

        float showStrengthPoolPercent = Mathf.Clamp(ResolveFloat(context, StrengthPoolPercentParamKey, 100f), 100f, 200f);
        float showRechargeSpeedPercent = Mathf.Clamp(ResolveFloat(context, RechargeSpeedPercentParamKey, 100f), 100f, 200f);
        float initialStrengthPoolPercent = Mathf.Clamp(ResolveFloat(context, StrengthPoolPercentParamKey, 100f, context?.ResolveInitialParamValue), 100f, 200f);
        float initialRechargeSpeedPercent = Mathf.Clamp(ResolveFloat(context, RechargeSpeedPercentParamKey, 100f, context?.ResolveInitialParamValue), 100f, 200f);
        float defaultStrengthPoolPercent = Mathf.Clamp(ResolveFloat(context, StrengthPoolPercentParamKey, 100f, context?.ResolveDefaultParamValue), 100f, 200f);
        float defaultRechargeSpeedPercent = Mathf.Clamp(ResolveFloat(context, RechargeSpeedPercentParamKey, 100f, context?.ResolveDefaultParamValue), 100f, 200f);
        float nonDamageEfficiency = Mathf.Max(0f, context?.NonDamageEfficiency ?? 1f);
        float baseStrengthPerDrone = Mathf.Max(1f, ResolveFloat(context, "tactic.shieldNode.strengthPerDrone", 1000f));
        float initialBaseStrengthPerDrone = Mathf.Max(1f, ResolveFloat(context, "tactic.shieldNode.strengthPerDrone", 1000f, context?.ResolveInitialParamValue));
        float defaultBaseStrengthPerDrone = Mathf.Max(1f, ResolveFloat(context, "tactic.shieldNode.strengthPerDrone", 1000f, context?.ResolveDefaultParamValue));
        float effectiveStrengthPerDrone = baseStrengthPerDrone * showStrengthPoolPercent / 100f * nonDamageEfficiency;
        float baseRechargePerSecond = Mathf.Max(0f, ResolveFloat(context, "tactic.shieldNode.rechargePerDronePerTick", 1f)) * 60f;
        float initialBaseRechargePerSecond = Mathf.Max(0f, ResolveFloat(context, "tactic.shieldNode.rechargePerDronePerTick", 1f, context?.ResolveInitialParamValue)) * 60f;
        float defaultBaseRechargePerSecond = Mathf.Max(0f, ResolveFloat(context, "tactic.shieldNode.rechargePerDronePerTick", 1f, context?.ResolveDefaultParamValue)) * 60f;
        float effectiveRechargePerSecond = baseRechargePerSecond * showRechargeSpeedPercent / 100f * nonDamageEfficiency;
        float initialEffectiveStrengthPerDrone = initialBaseStrengthPerDrone * initialStrengthPoolPercent / 100f * nonDamageEfficiency;
        float defaultEffectiveStrengthPerDrone = defaultBaseStrengthPerDrone * defaultStrengthPoolPercent / 100f * nonDamageEfficiency;
        float initialEffectiveRechargePerSecond = initialBaseRechargePerSecond * initialRechargeSpeedPercent / 100f * nonDamageEfficiency;
        float defaultEffectiveRechargePerSecond = defaultBaseRechargePerSecond * defaultRechargeSpeedPercent / 100f * nonDamageEfficiency;

        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_StrengthPool_Label",
            description = "MEXY_DroneEditorParameter_StrengthPool_Description",
            value = effectiveStrengthPerDrone.ToString("0.##", CultureInfo.InvariantCulture)
                + " ("
                + baseStrengthPerDrone.ToString("0.##", CultureInfo.InvariantCulture)
                + ")",
            valueForColor = effectiveStrengthPerDrone,
            initialValueForColor = initialEffectiveStrengthPerDrone,
            defaultValueForColor = defaultEffectiveStrengthPerDrone,
            invertColorDirection = true
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_RechargeSpeed_Label",
            description = "MEXY_DroneEditorParameter_RechargeSpeed_Description",
            value = effectiveRechargePerSecond.ToString("0.##", CultureInfo.InvariantCulture) + "/s",
            valueForColor = effectiveRechargePerSecond,
            initialValueForColor = initialEffectiveRechargePerSecond,
            defaultValueForColor = defaultEffectiveRechargePerSecond,
            invertColorDirection = true
        });
    }

    private static float ResolveFloat(
        ExecuteModuleEditorInfoContext context,
        string key,
        float fallback,
        Func<string, string, string> resolver = null
    )
    {
        string raw = (resolver ?? context?.ResolveParamValue)?.Invoke(key, fallback.ToString(CultureInfo.InvariantCulture));
        return float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
            ? parsed
            : fallback;
    }
}
