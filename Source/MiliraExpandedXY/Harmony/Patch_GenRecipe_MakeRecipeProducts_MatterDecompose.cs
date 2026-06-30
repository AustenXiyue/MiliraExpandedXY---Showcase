using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MiliraExpandedXY.Buildings;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Harmony;

[HarmonyPatch]
public static class Patch_GenRecipe_MakeRecipeProducts_MatterDecompose
{
    public static MethodBase TargetMethod()
    {
        return AccessTools
            .GetDeclaredMethods(typeof(GenRecipe))
            .FirstOrDefault(m => m.Name == nameof(GenRecipe.MakeRecipeProducts));
    }

    public static void Postfix(
        RecipeDef recipeDef,
        Pawn worker,
        List<Thing> ingredients,
        ref IEnumerable<Thing> __result
    )
    {
        MatterDecomposeRecipeExtension extension =
            recipeDef?.GetModExtension<MatterDecomposeRecipeExtension>();
        if (extension?.sourceThingDef != null && ingredients != null && ingredients.Count > 0)
        {
            Thing decomposeBillGiverThing =
                worker?.CurJob?.targetA.Thing ?? worker?.CurJob?.targetB.Thing;
            if (decomposeBillGiverThing is not ThingWithComps decomposeTable)
            {
                return;
            }

            MatterDecomposer_ThingComp comp = decomposeTable.GetComp<MatterDecomposer_ThingComp>();
            if (comp == null)
            {
                return;
            }

            if (extension.manufactured && !comp.Props.allowManufactured)
            {
                __result = Enumerable.Empty<Thing>();
                return;
            }

            float sourceValue = MatterDecomposeValueResolver.ResolveMarketValue(
                extension.sourceThingDef
            );
            if (sourceValue <= 0f)
            {
                __result = Enumerable.Empty<Thing>();
                return;
            }

            float consumedCount = 0f;
            for (int i = 0; i < ingredients.Count; i++)
            {
                Thing ingredient = ingredients[i];
                if (ingredient?.def == extension.sourceThingDef)
                {
                    consumedCount += ingredient.stackCount;
                }
            }

            if (consumedCount <= 0f)
            {
                consumedCount = 1f;
            }

            float conversionFactor = Mathf.Max(0f, comp.Props.conversionFactor);
            float efficiencyMultiplier = Mathf.Max(0f, comp.Props.efficiencyMultiplier);
            float gainedUnits = consumedCount * sourceValue * conversionFactor * efficiencyMultiplier;
            comp.TryAddMatterUnits(gainedUnits);

            __result = Enumerable.Empty<Thing>();
            return;
        }

        MatterRecomposeRecipeExtension recomposeExtension =
            recipeDef?.GetModExtension<MatterRecomposeRecipeExtension>();
        if (recomposeExtension?.targetThingDef == null)
        {
            return;
        }

        Thing billGiverThing = worker?.CurJob?.targetA.Thing ?? worker?.CurJob?.targetB.Thing;
        if (billGiverThing is not ThingWithComps table)
        {
            return;
        }

        CompRefuelable refuelable = table.GetComp<CompRefuelable>();
        if (refuelable == null)
        {
            return;
        }

        float required = Mathf.Max(0.001f, recomposeExtension.requiredMatterUnits);
        if (refuelable.Fuel + 0.0001f < required)
        {
            __result = Enumerable.Empty<Thing>();
            return;
        }

        refuelable.ConsumeFuel(required);
    }
}
