using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.Xml;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;

internal static class ExecuteModuleRegistry
{
    private static readonly Dictionary<string, Func<IExecuteModule>> ById = new(
        StringComparer.OrdinalIgnoreCase
    );

    static ExecuteModuleRegistry()
    {
        Register("None", () => new NoneExecuteModule());
        Register("ShootBase", () => new ShootBaseExecuteModule());
        Register("LongbowHighExplosive", () => new LongbowHighExplosiveExecuteModule());
        Register("LongbowCluster", () => new LongbowHighExplosiveExecuteModule(
            "LongbowCluster",
            "module.longbowCluster.",
            "MEXY_DroneBullet_LongbowCluster",
            true
        ));
        Register("PrecisionDoubleTap", () => new PrecisionDoubleTapExecuteModule());
        Register("LaserBeam", () => new LaserBeamExecuteModule());
        Register("ConstructionBeam", () => new ConstructionBeamExecuteModule());
        Register("CraftingBeam", () => new CraftingBeamExecuteModule());
        Register("AoeHediff", () => new AoeHediffExecuteModule());
        Register("SustainedPierceDamage", () => new SustainedPierceDamageExecuteModule());
        Register("RingDamage", () => new RingDamageExecuteModule());
        Register("RingDamageExplosion", () => new RingDamageExplosionExecuteModule());
        Register("ForceDecay", () => new ForceDecayExecuteModule());
        Register("MedicalTend", () => new MedicalTendExecuteModule());
        Register("MedicalBandageSingle", () => new MedicalBandageSingleExecuteModule());
        Register("PersonalShield", () => new PersonalShieldExecuteModule());
        Register("OwnerInvisibility", () => new OwnerInvisibilityExecuteModule());
        Register("ShieldNodeProjection", () => new ShieldNodeProjectionExecuteModule());
        Register("LongSwordControl", () => new LongSwordControlExecuteModule());
    }

    private static void Register(string id, Func<IExecuteModule> factory)
    {
        if (string.IsNullOrWhiteSpace(id) || factory == null)
        {
            return;
        }

        ById[id.Trim()] = factory;
    }

    internal static IExecuteModule CreateLogicModule(string logicId)
    {
        string id = string.IsNullOrWhiteSpace(logicId) ? "None" : logicId.Trim();
        return ById.TryGetValue(id, out Func<IExecuteModule> factory)
            ? factory()
            : null;
    }

    internal static bool Contains(string moduleId)
    {
        if (string.IsNullOrWhiteSpace(moduleId))
        {
            return false;
        }

        return ById.ContainsKey(moduleId.Trim());
    }

    internal static ExecuteModuleInstance CreateInstance(
        ThingWithComps drone,
        ExecuteModuleConfig config
    )
    {
        ExecuteModuleConfig cfg = config ?? CreateDefaultConfig("None");
        string id = string.IsNullOrWhiteSpace(cfg.id) ? "None" : cfg.id.Trim();
        if (string.IsNullOrWhiteSpace(id))
        {
            id = "None";
        }

        string logicId = string.IsNullOrWhiteSpace(cfg.logicId) ? id : cfg.logicId.Trim();
        if (string.IsNullOrWhiteSpace(logicId))
        {
            logicId = id;
        }

        if (!ById.TryGetValue(logicId, out Func<IExecuteModule> factory))
        {
            id = "None";
            cfg = CreateDefaultConfig("None");
            logicId = cfg.logicId;
            factory = ById[logicId];
        }

        ExecuteModuleTargetKind targetKind = Enum.TryParse(
            cfg.targetKind,
            true,
            out ExecuteModuleTargetKind parsed
        )
            ? parsed
            : ExecuteModuleTargetKind.HostilePawn;
        IExecuteModule module = factory();
        ExecuteModuleInstance instance = new(drone, id, logicId, cfg, targetKind, module);
        module.Bind(instance);
        module.ResetExecutionState();
        return instance;
    }

    internal static ExecuteModuleConfig CreateDefaultConfig(string moduleId)
    {
        string id = string.IsNullOrWhiteSpace(moduleId) ? "None" : moduleId.Trim();
        if (DroneExecuteModuleDefLookup.TryBuildConfig(id, out ExecuteModuleConfig config))
        {
            return config;
        }

        return new ExecuteModuleConfig { };
    }
}
