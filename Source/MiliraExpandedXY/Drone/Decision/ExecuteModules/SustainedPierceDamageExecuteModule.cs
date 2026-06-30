using System;
using System.Globalization;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

internal sealed class SustainedPierceDamageExecuteModule : ExecuteModuleBase
{
    private const string ParamPrefix = "module.sustainedPierceDamage.";

    private string damageDefName = "MEXY_LongbowArmorPiercing";
    private DamageDef damageDef;
    private float damageAmount = 30f;
    private float armorPenetration = 2f;
    private string fleckDefName;
    private FleckDef fleckDef;

    public SustainedPierceDamageExecuteModule()
        : base("SustainedPierceDamage") { }

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        damageDefName = "MEXY_LongbowArmorPiercing";
        damageAmount = 30f;
        armorPenetration = 2f;
        fleckDefName = null;
        fleckDef = null;

        if (instance?.Config?.parameters != null)
        {
            for (int i = 0; i < instance.Config.parameters.Count; i++)
            {
                DecisionParamEntry entry = instance.Config.parameters[i];
                string key = entry?.key?.Trim();
                string value = entry?.value?.Trim();
                if (string.IsNullOrWhiteSpace(key)
                    || string.IsNullOrWhiteSpace(value)
                    || !key.StartsWith(ParamPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                ApplyParam(key.Substring(ParamPrefix.Length), value);
            }
        }

        damageAmount = Mathf.Max(0f, damageAmount);
        armorPenetration = Mathf.Max(0f, armorPenetration);
        damageDef = DefDatabase<DamageDef>.GetNamedSilentFail(damageDefName);
        if (!string.IsNullOrWhiteSpace(fleckDefName))
        {
            fleckDef = DefDatabase<FleckDef>.GetNamedSilentFail(fleckDefName);
        }
    }

    public override bool CanExecute(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec = null)
    {
        return base.CanExecute(context, target, spec)
            && damageDef != null
            && damageAmount > 0f;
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

        DamageInfo dinfo = new(
            damageDef,
            damageAmount,
            armorPenetration,
            instigator: caster ?? drone,
            intendedTarget: target
        );
        target.TakeDamage(dinfo);

        if (fleckDef != null && target.Spawned && target.Map != null)
        {
            FleckMaker.Static(target.Position, target.Map, fleckDef);
        }

        ArmCooldown();
        return true;
    }

    private void ApplyParam(string name, string value)
    {
        switch (name.ToLowerInvariant())
        {
            case "damagedef":
                damageDefName = value;
                break;
            case "damageamount":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDamage))
                {
                    damageAmount = parsedDamage;
                }
                break;
            case "armorpenetration":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedArmorPenetration))
                {
                    armorPenetration = parsedArmorPenetration;
                }
                break;
            case "fleckdef":
                fleckDefName = value;
                break;
        }
    }
}
