using RimWorld;
using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 根据 ThingDef.ingestible 与相关属性（营养、药物分类等）进行匹配。
/// </summary>
public class IngestibleTriggerDef : CodexCategoryTriggerDef
{
    /// <summary>true = 不满足条件时通过；false = 满足条件时通过。</summary>
    public bool inverse = false;

    /// <summary>是否要求 ThingDef.category == Item。</summary>
    public bool requireItemCategory = true;

    /// <summary>是否要求 IsNutritionGivingIngestible（通常用于食物）。</summary>
    public bool nutritionGivingOnly = false;

    /// <summary>是否要求 ingestible.HumanEdible == true。</summary>
    public bool humanEdibleOnly = false;

    /// <summary>是否要求 ingestible.drugCategory != None。</summary>
    public bool drugOnly = false;

    /// <summary>是否要求 ingestible.drugCategory == None。</summary>
    public bool nonDrugOnly = false;

    /// <summary>是否启用 requiredDrugCategory 精确匹配。</summary>
    public bool checkDrugCategory = false;

    /// <summary>精确匹配的药物分类（仅在 checkDrugCategory=true 时生效）。</summary>
    public DrugCategory requiredDrugCategory = DrugCategory.None;

    public override bool Matches(Def def)
    {
        if (def is not ThingDef td || td.ingestible == null)
        {
            return inverse;
        }

        // 尸体不应进入“可使用物”图鉴。
        if (td.IsCorpse)
        {
            return inverse;
        }

        bool matched = true;

        if (requireItemCategory && td.category != ThingCategory.Item)
        {
            matched = false;
        }

        if (matched && nutritionGivingOnly && !td.IsNutritionGivingIngestible)
        {
            matched = false;
        }

        if (matched && humanEdibleOnly && !td.ingestible.HumanEdible)
        {
            matched = false;
        }

        DrugCategory drugCategory = td.ingestible.drugCategory;
        if (matched && drugOnly && drugCategory == DrugCategory.None)
        {
            matched = false;
        }

        if (matched && nonDrugOnly && drugCategory != DrugCategory.None)
        {
            matched = false;
        }

        if (matched && checkDrugCategory && drugCategory != requiredDrugCategory)
        {
            matched = false;
        }

        return inverse ? !matched : matched;
    }
}
