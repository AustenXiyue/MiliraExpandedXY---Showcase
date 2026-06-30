using System;
using System.Collections.Generic;
using System.Globalization;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

internal interface ILineAreaExecuteModule
{
    bool TryExecuteLineArea(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        IntVec3 lineStart,
        IntVec3 lineEnd,
        float radiusCells,
        DecisionUnitSpec spec = null,
        Action<Pawn> onHitPawn = null
    );
}

internal sealed class RingDamageExecuteModule : ExecuteModuleBase, ILineAreaExecuteModule
{
    private const string DamageAmountBaseParamKey = "module.ringDamage.damageAmountBase";
    private const string ArmorPenetrationBaseParamKey = "module.ringDamage.armorPenetrationBase";
    private const string DamageMultiplierPercentParamKey = "module.ringDamage.damageMultiplierPercent";
    private const string ArmorPenetrationMultiplierPercentParamKey = "module.ringDamage.armorPenetrationMultiplierPercent";
    private const string LegacyDamageAmountParamKey = "module.ringDamage.damageAmount";
    private const string LegacyArmorPenetrationParamKey = "module.ringDamage.armorPenetration";
    private readonly HashSet<int> damagedThingIds = new();
    private readonly HashSet<IntVec3> scanCells = new();
    private IntVec3 lastSweepCenter = IntVec3.Invalid;

    public RingDamageExecuteModule()
        : base("RingDamage") { }

    public override void ResetExecutionState()
    {
        base.ResetExecutionState();
        damagedThingIds.Clear();
        scanCells.Clear();
        lastSweepCenter = IntVec3.Invalid;
    }

    public override bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    )
    {
        if (context?.Map == null || context.DroneThing == null)
        {
            return false;
        }

        DamageDef damageDef = DefDatabase<DamageDef>.GetNamed(
            "MEXY_SolarErosion",
            errorOnFail: false
        );
        if (damageDef == null)
        {
            return false;
        }

        Map map = context.Map;
        Faction refFaction = context.GetReferenceFaction();
        if (refFaction == null)
        {
            return false;
        }

        IntVec3 center = context.GetDroneLogicCell();
        if (!center.IsValid || !center.InBounds(map))
        {
            center = context.DroneThing.Position;
        }

        IntVec3 sweepStart =
            lastSweepCenter.IsValid && lastSweepCenter.InBounds(map) ? lastSweepCenter : center;
        bool result = TryExecuteLineArea(context, drone, caster, sweepStart, center, 1f, spec);
        lastSweepCenter = center;
        return result;
    }

    public bool TryExecuteLineArea(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        IntVec3 lineStart,
        IntVec3 lineEnd,
        float radiusCells,
        DecisionUnitSpec spec = null,
        Action<Pawn> onHitPawn = null
    )
    {
        if (context?.Map == null || context.DroneThing == null)
        {
            return false;
        }

        DamageDef damageDef = DefDatabase<DamageDef>.GetNamed(
            "MEXY_SolarErosion",
            errorOnFail: false
        );
        if (damageDef == null)
        {
            return false;
        }

        Map map = context.Map;
        Faction refFaction = context.GetReferenceFaction();
        if (refFaction == null)
        {
            return false;
        }

        if (!lineStart.IsValid || !lineStart.InBounds(map))
        {
            lineStart = context.GetDroneLogicCell();
        }

        if (!lineEnd.IsValid || !lineEnd.InBounds(map))
        {
            lineEnd = context.GetDroneLogicCell();
        }

        float combatEfficiency = Mathf.Max(0f, drone?.TryGetComp<Comp_DemoDroneRuntime>()?.CombatEfficiency ?? 1f);
        float amount = RingLineAreaModuleUtility.ResolveEffectiveValue(
            Instance?.Config,
            DamageAmountBaseParamKey,
            DamageMultiplierPercentParamKey,
            RingLineAreaModuleUtility.DefaultDamageAmount,
            LegacyDamageAmountParamKey
        ) * combatEfficiency;
        float armorPenetration = RingLineAreaModuleUtility.ResolveEffectiveValue(
            Instance?.Config,
            ArmorPenetrationBaseParamKey,
            ArmorPenetrationMultiplierPercentParamKey,
            RingLineAreaModuleUtility.DefaultArmorPenetration,
            LegacyArmorPenetrationParamKey
        );
        scanCells.Clear();

        foreach (IntVec3 pathCell in GenSight.PointsOnLineOfSight(lineStart, lineEnd))
        {
            foreach (IntVec3 c in GenRadial.RadialCellsAround(pathCell, Mathf.Max(0f, radiusCells), true))
            {
                if (!scanCells.Add(c) || !c.InBounds(map))
                {
                    continue;
                }

                List<Thing> things = c.GetThingList(map);
                for (int j = 0; j < things.Count; j++)
                {
                    if (
                        things[j] is not Pawn p
                        || p.Dead
                        || !p.Spawned
                        || p.Map != map
                        || !p.HostileTo(refFaction)
                    )
                    {
                        continue;
                    }

                    if (!damagedThingIds.Add(p.thingIDNumber))
                    {
                        continue;
                    }

                    DamageInfo dinfo = new(
                        damageDef,
                        amount,
                        armorPenetration,
                        instigator: caster ?? drone,
                        intendedTarget: p
                    );
                    p.TakeDamage(dinfo);
                    onHitPawn?.Invoke(p);
                }
            }
        }

        ArmCooldown();
        return true;
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        RingLineAreaModuleUtility.AppendEditorInfoRows(
            context,
            rows,
            Instance?.Config,
            DamageAmountBaseParamKey,
            DamageMultiplierPercentParamKey,
            ArmorPenetrationBaseParamKey,
            ArmorPenetrationMultiplierPercentParamKey,
            LegacyDamageAmountParamKey,
            LegacyArmorPenetrationParamKey
        );
    }
}

internal sealed class RingDamageExplosionExecuteModule : ExecuteModuleBase, ILineAreaExecuteModule
{
    private const string DamageAmountBaseParamKey = "module.ringDamageExplosion.damageAmountBase";
    private const string ArmorPenetrationBaseParamKey = "module.ringDamageExplosion.armorPenetrationBase";
    private const string DamageMultiplierPercentParamKey = "module.ringDamageExplosion.damageMultiplierPercent";
    private const string ArmorPenetrationMultiplierPercentParamKey = "module.ringDamageExplosion.armorPenetrationMultiplierPercent";
    private const string LegacyDamageAmountParamKey = "module.ringDamageExplosion.damageAmount";
    private const string LegacyArmorPenetrationParamKey = "module.ringDamageExplosion.armorPenetration";
    private readonly HashSet<IntVec3> explodedCells = new();
    private readonly HashSet<IntVec3> scanCells = new();
    private readonly List<IntVec3> explosionCell = new(1);
    private IntVec3 lastSweepCenter = IntVec3.Invalid;

    public RingDamageExplosionExecuteModule()
        : base("RingDamageExplosion") { }

    public override void ResetExecutionState()
    {
        base.ResetExecutionState();
        explodedCells.Clear();
        scanCells.Clear();
        explosionCell.Clear();
        lastSweepCenter = IntVec3.Invalid;
    }

    public override bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    )
    {
        if (context?.Map == null || context.DroneThing == null)
        {
            return false;
        }

        DamageDef damageDef = DefDatabase<DamageDef>.GetNamed(
            "MEXY_Heliolysis",
            errorOnFail: false
        );
        if (damageDef == null)
        {
            return false;
        }

        Map map = context.Map;
        Faction refFaction = context.GetReferenceFaction();
        if (refFaction == null)
        {
            return false;
        }

        IntVec3 center = context.GetDroneLogicCell();
        if (!center.IsValid || !center.InBounds(map))
        {
            center = context.DroneThing.Position;
        }

        IntVec3 sweepStart =
            lastSweepCenter.IsValid && lastSweepCenter.InBounds(map) ? lastSweepCenter : center;
        bool result = TryExecuteLineArea(context, drone, caster, sweepStart, center, 1f, spec);
        lastSweepCenter = center;
        return result;
    }

    public bool TryExecuteLineArea(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        IntVec3 lineStart,
        IntVec3 lineEnd,
        float radiusCells,
        DecisionUnitSpec spec = null,
        Action<Pawn> onHitPawn = null
    )
    {
        if (context?.Map == null || context.DroneThing == null)
        {
            return false;
        }

        DamageDef damageDef = DefDatabase<DamageDef>.GetNamed(
            "MEXY_Heliolysis",
            errorOnFail: false
        );
        if (damageDef == null)
        {
            return false;
        }

        Map map = context.Map;
        Faction refFaction = context.GetReferenceFaction();
        if (refFaction == null)
        {
            return false;
        }

        if (!lineStart.IsValid || !lineStart.InBounds(map))
        {
            lineStart = context.GetDroneLogicCell();
        }

        if (!lineEnd.IsValid || !lineEnd.InBounds(map))
        {
            lineEnd = context.GetDroneLogicCell();
        }

        float combatEfficiency = Mathf.Max(0f, drone?.TryGetComp<Comp_DemoDroneRuntime>()?.CombatEfficiency ?? 1f);
        int damageAmount = Mathf.RoundToInt(RingLineAreaModuleUtility.ResolveEffectiveValue(
            Instance?.Config,
            DamageAmountBaseParamKey,
            DamageMultiplierPercentParamKey,
            RingLineAreaModuleUtility.DefaultDamageAmount,
            LegacyDamageAmountParamKey
        ) * combatEfficiency);
        float armorPenetration = RingLineAreaModuleUtility.ResolveEffectiveValue(
            Instance?.Config,
            ArmorPenetrationBaseParamKey,
            ArmorPenetrationMultiplierPercentParamKey,
            RingLineAreaModuleUtility.DefaultArmorPenetration,
            LegacyArmorPenetrationParamKey
        );
        scanCells.Clear();

        foreach (IntVec3 pathCell in GenSight.PointsOnLineOfSight(lineStart, lineEnd))
        {
            foreach (IntVec3 c in GenRadial.RadialCellsAround(pathCell, Mathf.Max(0f, radiusCells), true))
            {
                if (!scanCells.Add(c) || !c.InBounds(map) || explodedCells.Contains(c))
                {
                    continue;
                }

                bool hasHostilePawn = false;
                List<Thing> things = c.GetThingList(map);
                for (int j = 0; j < things.Count; j++)
                {
                    if (
                        things[j] is not Pawn p
                        || p.Dead
                        || !p.Spawned
                        || p.Map != map
                        || !p.HostileTo(refFaction)
                    )
                    {
                        continue;
                    }

                    hasHostilePawn = true;
                    onHitPawn?.Invoke(p);
                }

                if (!hasHostilePawn)
                {
                    continue;
                }

                explosionCell.Clear();
                explosionCell.Add(c);
                DamageRouter.GenerateExplosion(
                    c,
                    map,
                    0.8f,
                    damageDef,
                    caster ?? drone,
                    damageAmount,
                    armorPenetration,
                    overrideCells: explosionCell
                );
                explodedCells.Add(c);
            }
        }

        ArmCooldown();
        return true;
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        RingLineAreaModuleUtility.AppendEditorInfoRows(
            context,
            rows,
            Instance?.Config,
            DamageAmountBaseParamKey,
            DamageMultiplierPercentParamKey,
            ArmorPenetrationBaseParamKey,
            ArmorPenetrationMultiplierPercentParamKey,
            LegacyDamageAmountParamKey,
            LegacyArmorPenetrationParamKey
        );
    }
}

internal static class RingLineAreaModuleUtility
{
    internal const float DefaultDamageAmount = 120f;
    internal const float DefaultArmorPenetration = 1f;
    internal const int DefaultMaxEnergyChargesPerPierce = 5;
    internal const string MaxEnergyChargesPerPierceParamKey = "module.ringLineArea.maxEnergyChargesPerPierce";

    internal static float ResolveEffectiveValue(
        ExecuteModuleConfig config,
        string baseKey,
        string multiplierPercentKey,
        float fallbackBase,
        string legacyBaseKey = null
    )
    {
        float baseValue = ResolveConfigFloat(config, baseKey, fallbackBase);
        if (!string.IsNullOrWhiteSpace(legacyBaseKey))
        {
            baseValue = ResolveConfigFloat(config, legacyBaseKey, baseValue);
        }

        float multiplier = ResolveConfigFloat(config, multiplierPercentKey, 100f) / 100f;
        return Mathf.Max(0f, baseValue * multiplier);
    }

    internal static float ResolveConfigFloat(ExecuteModuleConfig config, string key, float fallback)
    {
        if (config?.parameters == null || string.IsNullOrWhiteSpace(key))
        {
            return Mathf.Max(0f, fallback);
        }

        for (int i = 0; i < config.parameters.Count; i++)
        {
            var entry = config.parameters[i];
            if (
                entry == null
                || !string.Equals(entry.key?.Trim(), key, StringComparison.OrdinalIgnoreCase)
                || !float.TryParse(entry.value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
            )
            {
                continue;
            }

            return Mathf.Max(0f, parsed);
        }

        return Mathf.Max(0f, fallback);
    }

    internal static int ResolveMaxEnergyChargesPerPierce(ExecuteModuleConfig config)
    {
        return Mathf.Max(
            0,
            Mathf.RoundToInt(ResolveConfigFloat(
                config,
                MaxEnergyChargesPerPierceParamKey,
                DefaultMaxEnergyChargesPerPierce
            ))
        );
    }

    internal static void AppendEditorInfoRows(
        ExecuteModuleEditorInfoContext context,
        List<ExecuteModuleEditorInfoRow> rows,
        ExecuteModuleConfig config,
        string damageAmountBaseParamKey,
        string damageMultiplierPercentParamKey,
        string armorPenetrationBaseParamKey,
        string armorPenetrationMultiplierPercentParamKey,
        string legacyDamageAmountParamKey,
        string legacyArmorPenetrationParamKey
    )
    {
        if (rows == null)
        {
            return;
        }

        float damageBase = ResolveEditorBaseFloat(
            context,
            config,
            damageAmountBaseParamKey,
            DefaultDamageAmount,
            legacyDamageAmountParamKey
        );
        float damageMultiplier = ResolveEditorFloat(
            context,
            config,
            damageMultiplierPercentParamKey,
            100f
        );
        float armorPenetrationBase = ResolveEditorBaseFloat(
            context,
            config,
            armorPenetrationBaseParamKey,
            DefaultArmorPenetration,
            legacyArmorPenetrationParamKey
        );
        float armorPenetrationMultiplier = ResolveEditorFloat(
            context,
            config,
            armorPenetrationMultiplierPercentParamKey,
            100f
        );
        float combatEfficiency = Mathf.Max(0f, context?.CombatEfficiency ?? 1f);
        float damageAmount = Mathf.Max(0f, damageBase * damageMultiplier / 100f * combatEfficiency);
        float armorPenetration = Mathf.Max(0f, armorPenetrationBase * armorPenetrationMultiplier / 100f);
        float energyCost = Mathf.Max(0f, config?.energyCost ?? 0f);
        if (energyCost <= 0f)
        {
            energyCost = Mathf.Max(0f, context?.BaseEnergyCost ?? 0f);
        }
        int maxEnergyCharges = ResolveMaxEnergyChargesPerPierce(config);

        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneExecuteModule_RingDamage_Info_Damage_Label",
            value = damageAmount.ToString("0.##", CultureInfo.InvariantCulture)
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneExecuteModule_RingDamage_Info_Penetration_Label",
            value = armorPenetration.ToStringPercent()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneExecuteModule_RingDamage_Info_EnergyPerHit_Label",
            value = energyCost.ToString("0.##", CultureInfo.InvariantCulture)
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneExecuteModule_RingDamage_Info_EnergyCapPerPierce_Label",
            value = "MEXY_DroneExecuteModule_RingDamage_Info_EnergyCapPerPierce_Value".Translate(
                (energyCost * maxEnergyCharges).ToString("0.##", CultureInfo.InvariantCulture),
                maxEnergyCharges.ToString(CultureInfo.InvariantCulture)
            ).ToString()
        });
    }

    private static float ResolveEditorFloat(
        ExecuteModuleEditorInfoContext context,
        ExecuteModuleConfig config,
        string key,
        float fallback
    )
    {
        string fallbackText = ResolveConfigFloat(config, key, fallback).ToString(CultureInfo.InvariantCulture);
        string value = context?.ResolveParamValue?.Invoke(key, fallbackText) ?? fallbackText;
        return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
            ? Mathf.Max(0f, parsed)
            : Mathf.Max(0f, fallback);
    }

    private static float ResolveEditorBaseFloat(
        ExecuteModuleEditorInfoContext context,
        ExecuteModuleConfig config,
        string key,
        float fallback,
        string legacyKey
    )
    {
        float resolved = ResolveEditorFloat(context, config, key, fallback);
        if (string.IsNullOrWhiteSpace(legacyKey))
        {
            return resolved;
        }

        return ResolveEditorFloat(context, config, legacyKey, resolved);
    }
}
