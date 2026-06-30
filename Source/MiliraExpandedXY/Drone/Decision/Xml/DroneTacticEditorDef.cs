using System;
using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Xml;

public enum DroneTacticEditorFieldType
{
    Int,
    Float,
    Bool,
    String,
    Enum
}

public enum DroneTacticEditorFieldScope
{
    Auto,
    DecisionUnit,
    Tactic,
    ExecuteModule
}

public sealed class DroneTacticEditorFieldDef
{
    public string key;
    public string label;
    public string description;
    public DroneTacticEditorFieldType fieldType = DroneTacticEditorFieldType.Float;
    public string defaultValue;
    public float minValue = float.MinValue;
    public float maxValue = float.MaxValue;
    public float stepValue = 0f;
    public string enumTypeName;
    public bool isDecisionField;
    public bool isVisible = true;
    public DroneTacticEditorFieldScope scope = DroneTacticEditorFieldScope.Auto;
    public float powerCostMultiplier = 1f;
    public bool powerCostLinear = false;
    public float powerCostLowerMultiplier = 1f;
    public float powerCostUpperMultiplier = 1f;
    public float powerCostBoolChangedMultiplier = 1f;

    public DroneTacticEditorFieldDef Clone()
    {
        return new DroneTacticEditorFieldDef
        {
            key = key,
            label = label,
            description = description,
            fieldType = fieldType,
            defaultValue = defaultValue,
            minValue = minValue,
            maxValue = maxValue,
            stepValue = stepValue,
            enumTypeName = enumTypeName,
            isDecisionField = isDecisionField,
            isVisible = isVisible,
            scope = scope,
            powerCostMultiplier = powerCostMultiplier,
            powerCostLinear = powerCostLinear,
            powerCostLowerMultiplier = powerCostLowerMultiplier,
            powerCostUpperMultiplier = powerCostUpperMultiplier,
            powerCostBoolChangedMultiplier = powerCostBoolChangedMultiplier
        };
    }
}

public sealed class DroneTacticEditorDef : Def
{
    private static readonly DroneTacticEditorFieldDef[] BaseDecisionFields =
    {
        new()
        {
            key = "tier",
            label = "MEXY_DroneEditor_Field_Tier",
            description = "MEXY_DroneEditor_FieldDesc_Tier",
            fieldType = DroneTacticEditorFieldType.Int,
            defaultValue = "50",
            minValue = 1f,
            maxValue = 99f,
            isDecisionField = true,
            isVisible = true,
            scope = DroneTacticEditorFieldScope.DecisionUnit
        }
    };

    private List<DroneTacticEditorFieldDef> effectiveFields;

    public string tacticId;
    public int computingUnitCost = 1;
    public List<DroneTacticEditorFieldDef> fields;

    public List<DroneTacticEditorFieldDef> EffectiveFields => effectiveFields ??= BuildEffectiveFields();

    public IEnumerable<DroneTacticEditorFieldDef> DecisionFields
    {
        get
        {
            List<DroneTacticEditorFieldDef> effective = EffectiveFields;
            for (int i = 0; i < effective.Count; i++)
            {
                DroneTacticEditorFieldDef field = effective[i];
                if (field?.isDecisionField == true)
                {
                    yield return field;
                }
            }
        }
    }

    public IEnumerable<DroneTacticEditorFieldDef> ParamFields
    {
        get
        {
            List<DroneTacticEditorFieldDef> effective = EffectiveFields;
            for (int i = 0; i < effective.Count; i++)
            {
                DroneTacticEditorFieldDef field = effective[i];
                if (field != null && !field.isDecisionField)
                {
                    yield return field;
                }
            }
        }
    }

    public override void ResolveReferences()
    {
        base.ResolveReferences();
        effectiveFields = null;
    }

    private List<DroneTacticEditorFieldDef> BuildEffectiveFields()
    {
        Dictionary<string, DroneTacticEditorFieldDef> byKey = new(StringComparer.OrdinalIgnoreCase);
        List<DroneTacticEditorFieldDef> ordered = new();

        for (int i = 0; i < BaseDecisionFields.Length; i++)
        {
            DroneTacticEditorFieldDef field = BaseDecisionFields[i].Clone();
            byKey[field.key] = field;
            ordered.Add(field);
        }

        if (fields == null || fields.Count == 0)
        {
            return ordered;
        }

        for (int i = 0; i < fields.Count; i++)
        {
            DroneTacticEditorFieldDef incoming = fields[i];
            if (incoming == null || string.IsNullOrWhiteSpace(incoming.key))
            {
                continue;
            }

            if (byKey.TryGetValue(incoming.key, out DroneTacticEditorFieldDef existing))
            {
                ApplyOverride(existing, incoming);
                continue;
            }

            DroneTacticEditorFieldDef added = incoming.Clone();
            byKey[added.key] = added;
            ordered.Add(added);
        }

        return ordered;
    }

    private static void ApplyOverride(DroneTacticEditorFieldDef target, DroneTacticEditorFieldDef source)
    {
        target.key = source.key;
        target.label = source.label;
        target.description = source.description;
        target.fieldType = source.fieldType;
        target.defaultValue = source.defaultValue;
        target.minValue = source.minValue;
        target.maxValue = source.maxValue;
        target.stepValue = source.stepValue;
        target.enumTypeName = source.enumTypeName;
        target.isDecisionField = source.isDecisionField;
        target.isVisible = source.isVisible;
        target.scope = source.scope;
        target.powerCostMultiplier = source.powerCostMultiplier;
        target.powerCostLinear = source.powerCostLinear;
        target.powerCostLowerMultiplier = source.powerCostLowerMultiplier;
        target.powerCostUpperMultiplier = source.powerCostUpperMultiplier;
        target.powerCostBoolChangedMultiplier = source.powerCostBoolChangedMultiplier;
    }
}

public static class DroneTacticEditorDefDatabase
{
    public static DroneTacticEditorDef TryGetForTactic(string tacticId)
    {
        if (string.IsNullOrWhiteSpace(tacticId))
        {
            return null;
        }

        List<DroneTacticEditorDef> defs = DefDatabase<DroneTacticEditorDef>.AllDefsListForReading;
        for (int i = 0; i < defs.Count; i++)
        {
            DroneTacticEditorDef def = defs[i];
            if (string.Equals(def?.tacticId?.Trim(), tacticId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return def;
            }
        }

        return null;
    }
}
