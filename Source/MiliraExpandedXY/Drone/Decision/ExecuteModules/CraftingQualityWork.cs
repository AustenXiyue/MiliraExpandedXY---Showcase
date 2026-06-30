using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

internal class CompProperties_CraftingQualityWork : CompProperties
{
    public CompProperties_CraftingQualityWork()
    {
        compClass = typeof(Comp_CraftingQualityWork);
    }
}

internal class Comp_CraftingQualityWork : ThingComp
{
    private float storedQualityWork;

    public float StoredQualityWork => storedQualityWork;

    public static float MaxQualityWork(UnfinishedThing unfinishedThing)
    {
        RecipeDef recipe = unfinishedThing?.Recipe;
        return recipe != null ? Mathf.Max(0f, recipe.WorkAmountTotal(unfinishedThing)) : 0f;
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref storedQualityWork, "mEXY_storedCraftQualityWork", 0f);
    }

    public bool TryAddQualityWork(float amount, float maxWork, out float acceptedAmount)
    {
        acceptedAmount = 0f;
        maxWork = Mathf.Max(0f, maxWork);
        if (amount <= 0f || maxWork <= 0f || storedQualityWork >= maxWork - 0.0001f)
        {
            storedQualityWork = Mathf.Min(storedQualityWork, maxWork);
            return false;
        }

        float before = storedQualityWork;
        storedQualityWork = Mathf.Clamp(storedQualityWork + amount, 0f, maxWork);
        acceptedAmount = storedQualityWork - before;
        return acceptedAmount > 0.0001f;
    }

    public float QualityRatio(UnfinishedThing unfinishedThing)
    {
        float maxWork = MaxQualityWork(unfinishedThing);
        return maxWork > 0f ? Mathf.Clamp01(storedQualityWork / maxWork) : 0f;
    }
}

[StaticConstructorOnStartup]
internal static class CraftingQualityWorkCompInjector
{
    static CraftingQualityWorkCompInjector()
    {
        foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (def == null || !def.isUnfinishedThing)
            {
                continue;
            }

            def.comps ??= new List<CompProperties>();
            if (!def.comps.Any(comp => comp?.compClass == typeof(Comp_CraftingQualityWork)))
            {
                def.comps.Add(new CompProperties_CraftingQualityWork());
            }
        }
    }
}
