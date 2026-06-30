using System.Collections.Generic;
using CombatExtended;
using MiliraExpandedXY;
using RimWorld;
using Verse;

namespace MiliraExpandedXYCE;

public class StatPart_BulkFromHediff : StatPart
{
    public override void TransformValue(StatRequest req, ref float val)
    {
        if (!req.HasThing || req.Thing is not Pawn pawn)
            return;

        float ratio = pawn?.GetStatValue(Defof_MEXYCE.MEXY_CarryWeightConvertToBulk) ?? 0f;
        float weight = pawn.GetStatValue(CE_StatDefOf.CarryWeight);
        float bulkToAdd = weight * ratio;

        val += bulkToAdd;
    }

    public override string ExplanationPart(StatRequest req)
    {
        if (!req.HasThing || req.Thing is not Pawn pawn)
            return string.Empty;

        float ratio = pawn?.GetStatValue(Defof_MEXYCE.MEXY_CarryWeightConvertToBulk) ?? 0f;
        float weight = pawn.GetStatValue(CE_StatDefOf.CarryWeight);
        float bulkToAdd = weight * ratio;

        return $"Bulk increased by {bulkToAdd:F1} due to carry weight ({weight:F1} * {ratio:F1} ratio)".Translate();
    }
}
