using System.Collections.Generic;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Xml;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using Verse;

namespace MiliraExpandedXY;

public class ScenPart_StartingDroneCarrierHarness : ScenPart
{
    private const string CarrierDefName = "MEXY_DroneCarrierApparel_TierOne";
    private const string DroneDefName = "MEXY_DemoDrone_Platform_150_1_2_Def";
    private const string TacticalGearDefName = "MEXY_IntegratedTacticalGear_Apparel";
    private const string DetectorTacticalModuleId = "MEXY_TacticalModule_Detector";
    private const string VeilTacticalModuleId = "MEXY_TacticalModule_Veil";
    private const string SkyfireTacticalModuleId = "MEXY_TacticalModule_Skyfire";
    private const string ShootBaseExecuteModuleId = "ShootBase";
    private const string MedicalBandageExecuteModuleId = "MedicalBandageSingle";
    private const string ConstructionExecuteModuleId = "ConstructionBeam";
    private const string AutoSeekTacticId = "AutoSeekBasic";
    private const string TendTacticId = "TendWoundedAlly";
    private const string ConstructionTacticId = "ConstructionAssist";
    private const string AutonomousTargetingParamKey = "tactic.autoSeekBasic.autonomousTargetingEnabled";
    private const string OwnerFollowTargetPriorityParamKey = "tactic.autoSeekBasic.ownerFollowTargetPriority";
    private const string OwnerThreatPriorityParamKey = "tactic.autoSeekBasic.ownerThreatPriority";
    private const string AllowDeconstructionParamKey = "module.constructionBeam.allowDeconstruction";
    private const string AllowMiningParamKey = "module.constructionBeam.allowMining";
    private const int DroneCount = 2;

    public override string Summary(Scenario scen) =>
        ScenSummaryList.SummaryWithList(scen, "PlayerStartsWith", ScenPart_StartingThing_Defined.PlayerStartWithIntro);

    public override IEnumerable<string> GetSummaryListEntries(string tag)
    {
        if (tag != "PlayerStartsWith")
        {
            yield break;
        }

        ThingDef carrierDef = DefDatabase<ThingDef>.GetNamedSilentFail(CarrierDefName);
        ThingDef droneDef = DefDatabase<ThingDef>.GetNamedSilentFail(DroneDefName);
        ThingDef tacticalGearDef = DefDatabase<ThingDef>.GetNamedSilentFail(TacticalGearDefName);
        TacticalModuleDef detectorModule = DefDatabase<TacticalModuleDef>.GetNamedSilentFail(DetectorTacticalModuleId);
        TacticalModuleDef veilModule = DefDatabase<TacticalModuleDef>.GetNamedSilentFail(VeilTacticalModuleId);
        TacticalModuleDef skyfireModule = DefDatabase<TacticalModuleDef>.GetNamedSilentFail(SkyfireTacticalModuleId);
        string carrierLabel = carrierDef?.LabelCap.ToString() ?? CarrierDefName;
        string droneLabel = droneDef?.LabelCap.ToString() ?? DroneDefName;
        string tacticalGearLabel = tacticalGearDef?.LabelCap.ToString() ?? TacticalGearDefName;
        string detectorLabel = detectorModule?.EditorLabel ?? DetectorTacticalModuleId;
        string veilLabel = veilModule?.EditorLabel ?? VeilTacticalModuleId;
        string skyfireLabel = skyfireModule?.EditorLabel ?? SkyfireTacticalModuleId;
        yield return $"{carrierLabel}: {droneLabel} x{DroneCount} ({ShootBaseExecuteModuleId}+{MedicalBandageExecuteModuleId} / {ShootBaseExecuteModuleId}+{ConstructionExecuteModuleId})";
        yield return $"{tacticalGearLabel}: {detectorLabel}, {veilLabel}, {skyfireLabel}";
    }

    public override IEnumerable<Thing> PlayerStartingThings()
    {
        ThingDef carrierDef = DefDatabase<ThingDef>.GetNamedSilentFail(CarrierDefName);
        ThingDef droneDef = DefDatabase<ThingDef>.GetNamedSilentFail(DroneDefName);
        if (carrierDef == null || droneDef == null)
        {
            yield break;
        }

        Thing carrier = ThingMaker.MakeThing(carrierDef);
        Comp_DroneCarrierApparel carrierComp = carrier.TryGetComp<Comp_DroneCarrierApparel>();
        if (carrierComp == null)
        {
            yield return carrier;
            yield break;
        }

        DroneCarrierState state = carrierComp.State;
        state.drones ??= new List<DroneCarrierDroneEntry>();
        state.drones.Clear();

        DecisionUnitConfig shootDecisionUnit = new()
        {
            behaviorId = $"{DroneEditorConfigSnapshot.DraftBehaviorIdPrefix}1",
            tacticDef = AutoSeekTacticId,
            primaryExecuteModuleId = ShootBaseExecuteModuleId,
            secondaryExecuteModuleIds = new List<string>(),
            tier = 50,
            editorOrder = 0,
            executePowerCostMultiplier = 1f,
            parameters = new List<DecisionParamEntry>
            {
                new() { key = OwnerFollowTargetPriorityParamKey, value = bool.TrueString },
                new() { key = AutonomousTargetingParamKey, value = bool.TrueString },
                new() { key = OwnerThreatPriorityParamKey, value = bool.TrueString }
            }
        };

        DecisionUnitConfig medicalDecisionUnit = new()
        {
            behaviorId = $"{DroneEditorConfigSnapshot.DraftBehaviorIdPrefix}2",
            tacticDef = TendTacticId,
            primaryExecuteModuleId = MedicalBandageExecuteModuleId,
            secondaryExecuteModuleIds = new List<string>(),
            tier = 50,
            editorOrder = 1,
            executePowerCostMultiplier = 1f,
            parameters = new List<DecisionParamEntry>()
        };

        DroneEditorConfigSnapshot medicalSnapshot = new(
            new List<string> { ShootBaseExecuteModuleId, MedicalBandageExecuteModuleId },
            new List<ExecuteModuleConfig>
            {
                ExecuteModuleRegistry.CreateDefaultConfig(ShootBaseExecuteModuleId),
                ExecuteModuleRegistry.CreateDefaultConfig(MedicalBandageExecuteModuleId)
            },
            new List<DecisionUnitConfig> { shootDecisionUnit, medicalDecisionUnit },
            2,
            autoReleaseOnDrafted: true,
            draftedAutoReturnEnabled: true,
            draftedIdleAutoReturnDelaySeconds: Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds,
            undraftedAutoReturnEnabled: false,
            undraftedIdleAutoReturnDelaySeconds: Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds
        );

        DecisionUnitConfig constructionDecisionUnit = new()
        {
            behaviorId = $"{DroneEditorConfigSnapshot.DraftBehaviorIdPrefix}2",
            tacticDef = ConstructionTacticId,
            primaryExecuteModuleId = ConstructionExecuteModuleId,
            secondaryExecuteModuleIds = new List<string>(),
            tier = 50,
            editorOrder = 1,
            executePowerCostMultiplier = 1.32f,
            parameters = new List<DecisionParamEntry>
            {
                new() { key = AllowDeconstructionParamKey, value = bool.TrueString },
                new() { key = AllowMiningParamKey, value = bool.TrueString }
            }
        };

        DroneEditorConfigSnapshot constructionSnapshot = new(
            new List<string> { ShootBaseExecuteModuleId, ConstructionExecuteModuleId },
            new List<ExecuteModuleConfig>
            {
                ExecuteModuleRegistry.CreateDefaultConfig(ShootBaseExecuteModuleId),
                ExecuteModuleRegistry.CreateDefaultConfig(ConstructionExecuteModuleId)
            },
            new List<DecisionUnitConfig> { shootDecisionUnit, constructionDecisionUnit },
            2,
            autoReleaseOnDrafted: true,
            draftedAutoReturnEnabled: true,
            draftedIdleAutoReturnDelaySeconds: Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds,
            undraftedAutoReturnEnabled: false,
            undraftedIdleAutoReturnDelaySeconds: Comp_DemoDroneRuntime.DefaultIdleAutoReturnDelaySeconds
        );

        state.drones.Add(new DroneCarrierDroneEntry(droneDef, 0, medicalSnapshot));
        state.drones.Add(new DroneCarrierDroneEntry(droneDef, 0, constructionSnapshot));

        yield return carrier;

        ThingDef tacticalGearDef = DefDatabase<ThingDef>.GetNamedSilentFail(TacticalGearDefName);
        if (tacticalGearDef == null)
        {
            yield break;
        }

        Thing tacticalGear = ThingMaker.MakeThing(tacticalGearDef);
        Comp_TacticalGearApparel tacticalGearComp = tacticalGear.TryGetComp<Comp_TacticalGearApparel>();
        if (tacticalGearComp != null)
        {
            TacticalGearState tacticalGearState = tacticalGearComp.State;
            tacticalGearState.sustainedModuleIds ??= new List<string>();
            tacticalGearState.activeModuleIds ??= new List<string>();
            tacticalGearState.activeModuleCharges ??= new List<TacticalModuleChargeEntry>();
            tacticalGearState.sustainedModuleIds.Clear();
            tacticalGearState.activeModuleIds.Clear();
            tacticalGearState.activeModuleCharges.Clear();

            tacticalGearState.sustainedModuleIds.Add(DetectorTacticalModuleId);
            tacticalGearState.activeModuleIds.Add(VeilTacticalModuleId);
            tacticalGearState.activeModuleIds.Add(SkyfireTacticalModuleId);

            TacticalModuleDef veilModule = DefDatabase<TacticalModuleDef>.GetNamedSilentFail(VeilTacticalModuleId);
            TacticalModuleDef skyfireModule = DefDatabase<TacticalModuleDef>.GetNamedSilentFail(SkyfireTacticalModuleId);
            tacticalGearState.activeModuleCharges.Add(new TacticalModuleChargeEntry { moduleId = VeilTacticalModuleId, charges = veilModule?.maxCharges ?? 3 });
            tacticalGearState.activeModuleCharges.Add(new TacticalModuleChargeEntry { moduleId = SkyfireTacticalModuleId, charges = skyfireModule?.maxCharges ?? 4 });
            tacticalGearState.EnforceModuleLimits();
        }

        yield return tacticalGear;
    }
}
