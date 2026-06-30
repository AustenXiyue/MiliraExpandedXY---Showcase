using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Harmony;

[HarmonyPatch(typeof(UnfinishedThing), nameof(UnfinishedThing.GetInspectString))]
public static class Patch_UnfinishedThing_GetInspectString_CraftingQualityWork
{
    public static void Postfix(UnfinishedThing __instance, ref string __result)
    {
        RecipeDef recipe = __instance?.Recipe;
        Comp_CraftingQualityWork comp = __instance?.TryGetComp<Comp_CraftingQualityWork>();
        if (recipe == null
            || comp == null
            || !recipe.UsesUnfinishedThing
            || recipe.unfinishedThingDef?.isUnfinishedThing != true
            || recipe.products == null)
        {
            return;
        }

        bool hasQualityProduct = false;
        for (int i = 0; i < recipe.products.Count && !hasQualityProduct; i++)
        {
            List<CompProperties> comps = recipe.products[i]?.thingDef?.comps;
            if (comps == null)
            {
                continue;
            }

            for (int j = 0; j < comps.Count; j++)
            {
                if (typeof(CompQuality).IsAssignableFrom(comps[j]?.compClass))
                {
                    hasQualityProduct = true;
                    break;
                }
            }
        }

        if (!hasQualityProduct)
        {
            return;
        }

        if (!__result.NullOrEmpty())
        {
            __result += "\n";
        }

        float maxWork = Comp_CraftingQualityWork.MaxQualityWork(__instance);
        __result += "MEXY_CraftingQualityWorkInspect".Translate(
            comp.QualityRatio(__instance).ToStringPercent("F1"),
            comp.StoredQualityWork.ToString("0.#"),
            maxWork.ToString("0.#")
        );
    }
}

[HarmonyPatch]
public static class Patch_GenRecipe_PostProcessProduct_CraftingQualityWork
{
    private const float QualityGuaranteeRatioThreshold = 0.5f;

    private readonly struct CraftingQualityBonusInfo
    {
        public CraftingQualityBonusInfo(float ratio)
        {
            Ratio = ratio;
        }

        public float Ratio { get; }
        public float CenterBonus => Mathf.Clamp01(Ratio);
    }

    private static readonly MethodInfo VanillaQualityMethod = AccessTools.Method(
        typeof(QualityUtility),
        nameof(QualityUtility.GenerateQualityCreatedByPawn),
        new[] { typeof(Pawn), typeof(SkillDef), typeof(bool) }
    );

    private static readonly MethodInfo ReplacementQualityMethod = AccessTools.Method(
        typeof(Patch_GenRecipe_PostProcessProduct_CraftingQualityWork),
        nameof(GenerateQualityCreatedByPawnWithCraftingWork)
    );

    public static MethodBase TargetMethod()
    {
        return AccessTools
            .GetDeclaredMethods(typeof(GenRecipe))
            .FirstOrDefault(method => method.Name == "PostProcessProduct");
    }

    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.Calls(VanillaQualityMethod))
            {
                yield return new CodeInstruction(OpCodes.Call, ReplacementQualityMethod);
            }
            else
            {
                yield return instruction;
            }
        }
    }

    public static QualityCategory GenerateQualityCreatedByPawnWithCraftingWork(
        Pawn pawn,
        SkillDef relevantSkill,
        bool consumeInspiration = true
    )
    {
        CraftingQualityBonusInfo bonusInfo = ResolveCraftingQualityBonusInfo(pawn);
        int relevantSkillLevel = pawn.RaceProps.IsMechanoid
            ? pawn.RaceProps.mechFixedSkillLevel
            : pawn.skills.GetSkill(relevantSkill).Level;
        float originalCenter = CenterForSkill(relevantSkillLevel);
        if (bonusInfo.CenterBonus <= 0f)
        {
            QualityCategory vanillaQuality = QualityUtility.GenerateQualityCreatedByPawn(
                pawn,
                relevantSkill,
                consumeInspiration
            );
            return vanillaQuality;
        }

        bool inspired = consumeInspiration && pawn.InspirationDef == InspirationDefOf.Inspired_Creativity;
        QualityCategory qualityCategory = GenerateQualityCreatedByPawn(
            relevantSkillLevel,
            bonusInfo.CenterBonus,
            inspired
        );

        if (ModsConfig.IdeologyActive && pawn.Ideo != null)
        {
            Precept_Role role = pawn.Ideo.GetRole(pawn);
            if (role?.def?.roleEffects != null)
            {
                for (int i = 0; i < role.def.roleEffects.Count; i++)
                {
                    if (role.def.roleEffects[i] is RoleEffect_ProductionQualityOffset offset)
                    {
                        qualityCategory = AddLevels(qualityCategory, offset.offset);
                        break;
                    }
                }
            }
        }

        if (inspired)
        {
            pawn.mindState.inspirationHandler.EndInspiration(InspirationDefOf.Inspired_Creativity);
        }

        if (bonusInfo.Ratio >= QualityGuaranteeRatioThreshold)
        {
            QualityCategory guaranteedMinQuality = (QualityCategory)Mathf.Clamp(
                Mathf.FloorToInt(originalCenter),
                0,
                5
            );
            if (qualityCategory < guaranteedMinQuality)
            {
                qualityCategory = guaranteedMinQuality;
            }
        }

        return qualityCategory;
    }

    private static CraftingQualityBonusInfo ResolveCraftingQualityBonusInfo(Pawn pawn)
    {
        if (pawn?.CurJob?.GetTarget(TargetIndex.B).Thing is not UnfinishedThing unfinishedThing)
        {
            return default;
        }

        Comp_CraftingQualityWork comp = unfinishedThing.TryGetComp<Comp_CraftingQualityWork>();
        if (comp == null)
        {
            return default;
        }

        return new CraftingQualityBonusInfo(comp.QualityRatio(unfinishedThing));
    }

    private static QualityCategory GenerateQualityCreatedByPawn(
        int relevantSkillLevel,
        float centerBonus,
        bool inspired
    )
    {
        float center = CenterForSkill(relevantSkillLevel) + Mathf.Max(0f, centerBonus);
        int value = (int)Rand.GaussianAsymmetric(center, 0.6f, 0.8f);
        value = Mathf.Clamp(value, 0, 5);
        if (value == 5 && Rand.Value < 0.5f)
        {
            value = (int)Rand.GaussianAsymmetric(center, 0.6f, 0.95f);
            value = Mathf.Clamp(value, 0, 5);
        }

        QualityCategory qualityCategory = (QualityCategory)value;
        return inspired ? AddLevels(qualityCategory, 2) : qualityCategory;
    }

    private static float CenterForSkill(int level)
    {
        return Mathf.Clamp(level, 0, 20) switch
        {
            0 => 0.7f,
            1 => 1.1f,
            2 => 1.5f,
            3 => 1.8f,
            4 => 2f,
            5 => 2.2f,
            6 => 2.4f,
            7 => 2.6f,
            8 => 2.8f,
            9 => 2.95f,
            10 => 3.1f,
            11 => 3.25f,
            12 => 3.4f,
            13 => 3.5f,
            14 => 3.6f,
            15 => 3.7f,
            16 => 3.8f,
            17 => 3.9f,
            18 => 4f,
            19 => 4.1f,
            _ => 4.2f
        };
    }

    private static QualityCategory AddLevels(QualityCategory quality, int levels)
    {
        return (QualityCategory)Mathf.Min((int)quality + levels, 6);
    }
}
