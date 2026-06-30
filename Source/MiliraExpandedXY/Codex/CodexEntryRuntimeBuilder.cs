using System;
using System.Collections.Generic;
using MiliraExpandedXY.Buildings;
using RimWorld;
using Verse;

namespace MiliraExpandedXY;

public class CodexEntryRuntimeBuilder
{
    // =============================
    // Default Category DefNames
    // 请按你的实际 CategoryDef.defName 修改
    // =============================

    public const string Category_Creatures = "Codex_Creatures";
    public const string Category_Items = "Codex_Items";
    public const string Category_Buildings = "Codex_Buildings";
    public const string Category_Pawns = "Codex_Pawns";
    public const string Category_Unknown = "Codex_Unknown";
    public const string Category_Animals = "Codex_Animals";
    public const string Category_Animals_Uncategorized = "Codex_Animals_Uncategorized";
    public const string Category_Plants = "Codex_Plants";
    public const string Category_Plants_Uncategorized = "Codex_Plants_Uncategorized";
    public const string Category_Genes = "Codex_Genes";
    public const string Category_Genes_Uncategorized = "Codex_Genes_Uncategorized";

    /// <summary>
    /// 构建归类为「动物」或「植物」的图鉴条目（ThingDef）。命中任一根分类即收录。
    /// </summary>
    public List<CodexEntryRuntime> BuildAnimalEntriesOnly()
    {
        List<CodexEntryRuntime> results = new();
        HashSet<string> usedEntryIds = new();
        CodexEntryCategoryDef animalsRoot = ResolveCategoryByDefName(Category_Animals);
        CodexEntryCategoryDef plantsRoot = ResolveCategoryByDefName(Category_Plants);

        List<ThingDef> allThingDefs = DefDatabase<ThingDef>.AllDefsListForReading;
        for (int i = 0; i < allThingDefs.Count; i++)
        {
            ThingDef def = allThingDefs[i];
            if (def == null || !ShouldConsiderThingDef(def))
            {
                continue;
            }

            CodexEntryCategoryDef resolved = ResolveThingCategory(def, def.GetModExtension<CodexInfo_ModExtension>());
            if (resolved == null)
            {
                continue;
            }

            bool underAnimals = animalsRoot != null && IsInCategoryOrDescendant(resolved, animalsRoot);
            bool underPlants = plantsRoot != null && IsInCategoryOrDescendant(resolved, plantsRoot);
            if (!underAnimals && !underPlants)
            {
                continue;
            }

            CodexEntryRuntime entry = TryBuildFromThingDef(def);
            if (entry == null || entry.entryId.NullOrEmpty())
            {
                continue;
            }

            if (usedEntryIds.Contains(entry.entryId))
            {
                continue;
            }

            usedEntryIds.Add(entry.entryId);
            results.Add(entry);
        }

        return results;
    }

    // =============================
    // Public Build Entry
    // =============================

    public List<CodexEntryRuntime> BuildAllEntries()
    {
        List<CodexEntryRuntime> results = new();
        HashSet<string> usedEntryIds = new();

        BuildThingEntries(results, usedEntryIds);
        BuildPawnKindEntries(results, usedEntryIds);
        BuildGeneEntries(results, usedEntryIds);

        return results;
    }

    // =============================
    // Build: ThingDef
    // =============================

    protected virtual void BuildThingEntries(
        List<CodexEntryRuntime> results,
        HashSet<string> usedEntryIds
    )
    {
        List<ThingDef> allThingDefs = DefDatabase<ThingDef>.AllDefsListForReading;
        for (int i = 0; i < allThingDefs.Count; i++)
        {
            ThingDef def = allThingDefs[i];
            if (def == null)
            {
                continue;
            }

            if (!ShouldConsiderThingDef(def))
            {
                continue;
            }

            CodexEntryRuntime entry = TryBuildFromThingDef(def);
            if (entry == null)
            {
                continue;
            }

            if (entry.entryId.NullOrEmpty() || usedEntryIds.Contains(entry.entryId))
            {
                continue;
            }

            usedEntryIds.Add(entry.entryId);
            results.Add(entry);
        }
    }

    // =============================
    // Build: PawnKindDef
    // =============================

    protected virtual void BuildPawnKindEntries(
        List<CodexEntryRuntime> results,
        HashSet<string> usedEntryIds
    )
    {
        List<PawnKindDef> allPawnKindDefs = DefDatabase<PawnKindDef>.AllDefsListForReading;
        for (int i = 0; i < allPawnKindDefs.Count; i++)
        {
            PawnKindDef def = allPawnKindDefs[i];
            if (def == null)
            {
                continue;
            }

            if (!ShouldConsiderPawnKindDef(def))
            {
                continue;
            }

            CodexInfo_ModExtension directExt = def.GetModExtension<CodexInfo_ModExtension>();
            bool explicitlyConfigured = directExt?.codexRecordable == true
                || (directExt != null && !directExt.overrideCategory.NullOrEmpty());
            if (!explicitlyConfigured && def.race != null)
            {
                string raceEntryId = BuildThingEntryId(def.race);
                if (!raceEntryId.NullOrEmpty() && usedEntryIds.Contains(raceEntryId))
                {
                    continue;
                }
            }

            CodexEntryRuntime entry = TryBuildFromPawnKindDef(def);
            if (entry == null)
            {
                continue;
            }

            if (entry.entryId.NullOrEmpty() || usedEntryIds.Contains(entry.entryId))
            {
                continue;
            }

            usedEntryIds.Add(entry.entryId);
            results.Add(entry);
        }
    }

    // =============================
    // Build: GeneDef
    // =============================

    protected virtual void BuildGeneEntries(
        List<CodexEntryRuntime> results,
        HashSet<string> usedEntryIds
    )
    {
        if (!ModsConfig.BiotechActive)
        {
            return;
        }

        EnsureGeneSubcategories();
        List<GeneDef> allGeneDefs = DefDatabase<GeneDef>.AllDefsListForReading;
        for (int i = 0; i < allGeneDefs.Count; i++)
        {
            GeneDef def = allGeneDefs[i];
            if (def == null || !ShouldConsiderGeneDef(def))
            {
                continue;
            }

            CodexEntryRuntime entry = TryBuildFromGeneDef(def);
            if (entry == null)
            {
                continue;
            }

            if (entry.entryId.NullOrEmpty() || usedEntryIds.Contains(entry.entryId))
            {
                continue;
            }

            usedEntryIds.Add(entry.entryId);
            results.Add(entry);
        }
    }

    // =============================
    // Candidate Filters
    // =============================

    protected virtual bool ShouldConsiderThingDef(ThingDef def)
    {
        if (def.defName.NullOrEmpty())
        {
            return false;
        }

        CodexInfo_ModExtension ext = def.GetModExtension<CodexInfo_ModExtension>();
        if (ext != null && ext.forceExcludeFromCodex)
        {
            return false;
        }

        // 明确声明不进入图鉴
        if (ext?.codexRecordable == false)
        {
            return false;
        }

        // 显式声明要收录，直接通过
        if (ext?.codexRecordable == true)
        {
            return true;
        }

        // 默认规则
        if (def.race != null)
        {
            return true;
        }

        if (def.building != null)
        {
            return true;
        }

        if (def.IsWeapon || def.IsApparel)
        {
            return true;
        }

        if (def.category == ThingCategory.Item)
        {
            return true;
        }

        return false;
    }

    protected virtual bool ShouldConsiderPawnKindDef(PawnKindDef def)
    {
        if (def.defName.NullOrEmpty())
        {
            return false;
        }

        CodexInfo_ModExtension ext = GetPawnKindExtension(def);
        if (ext != null && ext.forceExcludeFromCodex)
        {
            return false;
        }

        if (ext?.codexRecordable == false)
        {
            return false;
        }

        if (ext?.codexRecordable == true)
        {
            return true;
        }

        if (def.race != null)
        {
            return true;
        }

        return false;
    }

    protected virtual bool ShouldConsiderGeneDef(GeneDef def)
    {
        return GeneCultivationRecipeGenerator.ShouldIncludeGene(def);
    }

    // =============================
    // Build Single Entry: ThingDef
    // =============================

    protected virtual CodexEntryRuntime TryBuildFromThingDef(ThingDef def)
    {
        CodexInfo_ModExtension ext = def.GetModExtension<CodexInfo_ModExtension>();

        CodexEntryRuntime entry = new()
        {
            sourceDef = def,
            sourceType = ResolveSourceType(def),
            sourceDefType = nameof(ThingDef),
            sourceDefName = def.defName,
            codexExtension = ext,
        };

        entry.entryId = BuildThingEntryId(def);
        entry.discoveryId = ResolveDiscoveryId(def, ext, entry.entryId);

        entry.category = ResolveThingCategory(def, ext);
        if (entry.category == null)
        {
            return null;
        }

        CodexEntryCategoryDef rootThing = entry.category.parentCategory ?? entry.category;
        entry.subCategories = GetAllMatchingSubcategories(rootThing, def);
        if (rootThing?.defName == Category_Animals && entry.subCategories.Count == 0)
        {
            CodexEntryCategoryDef uncategorized = ResolveCategoryByDefName(Category_Animals_Uncategorized);
            if (uncategorized != null)
            {
                entry.subCategories.Add(uncategorized);
            }
        }

        if (rootThing?.defName == Category_Plants && entry.subCategories.Count == 0)
        {
            CodexEntryCategoryDef uncategorized = ResolveCategoryByDefName(Category_Plants_Uncategorized);
            if (uncategorized != null)
            {
                entry.subCategories.Add(uncategorized);
            }
        }

        entry.label = ResolveThingLabel(def, ext);
        entry.shortDescription = ResolveThingShortDescription(def, ext);
        entry.description = ResolveThingDescription(def, ext);
        entry.shortRemark = ext?.shortRemark;

        entry.extraNotes = CopyStringList(ext?.extraNotes);
        entry.flavorTags = CopyStringList(ext?.flavorTags);
        entry.categoryTags = CopyStringList(ext?.categoryTags);

        entry.iconPath = ResolveThingIconPath(def, ext);
        entry.illustrationPath = ext?.illustrationPathOverride;
        entry.silhouettePath = ext?.silhouettePathOverride;
        entry.themeTag = ext?.themeTag;

        entry.recordable = ResolveRecordable(def, ext, defaultValue: true);
        entry.sampleExtractable = ResolveSampleExtractable(
            def,
            ext,
            DefaultSampleExtractableForThing(def)
        );
        entry.hiddenUntilDiscovered = ext?.hiddenUntilDiscovered ?? false;

        entry.localOnly = ext?.localOnly ?? false;
        entry.globalOnly = ext?.globalOnly ?? false;
        entry.syncToGlobalOnDiscover = ext?.syncToGlobalOnDiscover ?? true;
        entry.displayPriority = ext?.displayPriority ?? 0;

        entry.debugAlwaysVisible = ext?.debugAlwaysVisible ?? false;
        entry.customHandlerKey = ext?.customHandlerKey;

        return entry;
    }

    // =============================
    // Build Single Entry: PawnKindDef
    // =============================

    protected virtual CodexEntryRuntime TryBuildFromPawnKindDef(PawnKindDef def)
    {
        CodexInfo_ModExtension ext = GetPawnKindExtension(def);

        CodexEntryRuntime entry = new()
        {
            sourceDef = def,
            sourceType = CodexEntrySourceType.PawnKindDef,
            sourceDefType = nameof(PawnKindDef),
            sourceDefName = def.defName,
            codexExtension = ext,
        };

        entry.entryId = BuildPawnKindEntryId(def);
        entry.discoveryId = ResolveDiscoveryId(def, ext, entry.entryId);

        entry.category = ResolvePawnKindCategory(def, ext);
        if (entry.category == null)
        {
            return null;
        }

        CodexEntryCategoryDef rootPawn = entry.category.parentCategory ?? entry.category;
        entry.subCategories = GetAllMatchingSubcategories(rootPawn, def);
        if (rootPawn?.defName == Category_Animals && entry.subCategories.Count == 0)
        {
            CodexEntryCategoryDef uncategorized = ResolveCategoryByDefName(Category_Animals_Uncategorized);
            if (uncategorized != null)
            {
                entry.subCategories.Add(uncategorized);
            }
        }

        entry.label = ResolvePawnKindLabel(def, ext);
        entry.shortDescription = ResolvePawnKindShortDescription(def, ext);
        entry.description = ResolvePawnKindDescription(def, ext);
        entry.shortRemark = ext?.shortRemark;

        entry.extraNotes = CopyStringList(ext?.extraNotes);
        entry.flavorTags = CopyStringList(ext?.flavorTags);
        entry.categoryTags = CopyStringList(ext?.categoryTags);

        entry.iconPath = ResolvePawnKindIconPath(def, ext);
        entry.illustrationPath = ext?.illustrationPathOverride;
        entry.silhouettePath = ext?.silhouettePathOverride;
        entry.themeTag = ext?.themeTag;

        entry.recordable = ResolveRecordable(def, ext, defaultValue: true);
        entry.sampleExtractable = ResolveSampleExtractable(
            def,
            ext,
            DefaultSampleExtractableForPawnKind(def)
        );
        entry.hiddenUntilDiscovered = ext?.hiddenUntilDiscovered ?? false;

        entry.localOnly = ext?.localOnly ?? false;
        entry.globalOnly = ext?.globalOnly ?? false;
        entry.syncToGlobalOnDiscover = ext?.syncToGlobalOnDiscover ?? true;
        entry.displayPriority = ext?.displayPriority ?? 0;

        entry.debugAlwaysVisible = ext?.debugAlwaysVisible ?? false;
        entry.customHandlerKey = ext?.customHandlerKey;

        return entry;
    }

    // =============================
    // Build Single Entry: GeneDef
    // =============================

    protected virtual CodexEntryRuntime TryBuildFromGeneDef(GeneDef def)
    {
        CodexEntryCategoryDef category = ResolveGeneCategory(def);
        if (category == null)
        {
            return null;
        }

        CodexEntryRuntime entry = new()
        {
            sourceDef = def,
            sourceType = CodexEntrySourceType.GeneDef,
            sourceDefType = nameof(GeneDef),
            sourceDefName = def.defName,
            category = category,
            label = def.label ?? def.defName,
            shortDescription = !def.description.NullOrEmpty() ? def.description : def.label ?? def.defName,
            description = !def.description.NullOrEmpty() ? def.description : def.label ?? def.defName,
            iconPath = def.iconPath,
            recordable = true,
            sampleExtractable = false,
            syncToGlobalOnDiscover = true,
            displayPriority = (int)def.displayOrderInCategory,
        };

        entry.entryId = BuildGeneEntryId(def);
        entry.discoveryId = ResolveDiscoveryId(def, null, entry.entryId);
        if (category.parentCategory?.defName == Category_Genes)
        {
            entry.subCategories.Add(category);
        }

        return entry;
    }

    // =============================
    // EntryId / DiscoveryId
    // =============================

    protected virtual string BuildThingEntryId(ThingDef def)
    {
        return $"ThingDef:{def.defName}";
    }

    protected virtual string BuildPawnKindEntryId(PawnKindDef def)
    {
        return $"PawnKindDef:{def.defName}";
    }

    protected virtual string BuildGeneEntryId(GeneDef def)
    {
        return $"GeneDef:{def.defName}";
    }

    protected virtual string ResolveDiscoveryId(
        Def sourceDef,
        CodexInfo_ModExtension ext,
        string fallbackEntryId
    )
    {
        if (ext != null && !ext.overrideDiscoveryId.NullOrEmpty())
        {
            return ext.overrideDiscoveryId;
        }

        if (sourceDef == null || sourceDef.defName.NullOrEmpty())
        {
            return fallbackEntryId;
        }

        return $"{sourceDef.GetType().Name}.{sourceDef.defName}";
    }

    // =============================
    // Category Resolution (Trigger-based + fallback + deepest subcategory)
    // =============================

    /// <summary>判断某分类的 triggers 是否对 def 匹配（AND/OR 由 matchAny 决定）。无 triggers 则视为不匹配。</summary>
    protected virtual bool CategoryMatchesDef(CodexEntryCategoryDef category, Def def)
    {
        if (category == null || !category.HasTriggers)
        {
            return false;
        }

        if (category.matchAny)
        {
            for (int i = 0; i < category.triggers.Count; i++)
            {
                if (category.triggers[i] != null && category.triggers[i].Matches(def))
                {
                    return true;
                }
            }

            return false;
        }

        for (int i = 0; i < category.triggers.Count; i++)
        {
            if (category.triggers[i] == null || !category.triggers[i].Matches(def))
            {
                return false;
            }
        }

        return true;
    }

    protected virtual List<CodexEntryCategoryDef> GetRootCategories()
    {
        List<CodexEntryCategoryDef> roots = new();
        List<CodexEntryCategoryDef> all = DefDatabase<CodexEntryCategoryDef>.AllDefsListForReading;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].parentCategory == null)
            {
                roots.Add(all[i]);
            }
        }

        roots.Sort((a, b) => a.displayOrder.CompareTo(b.displayOrder));
        return roots;
    }

    protected virtual List<CodexEntryCategoryDef> GetChildren(CodexEntryCategoryDef parent)
    {
        List<CodexEntryCategoryDef> children = new List<CodexEntryCategoryDef>();
        List<CodexEntryCategoryDef> all = DefDatabase<CodexEntryCategoryDef>.AllDefsListForReading;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].parentCategory == parent)
            {
                children.Add(all[i]);
            }
        }

        children.Sort((a, b) => a.displayOrder.CompareTo(b.displayOrder));
        return children;
    }

    protected static int GetDepth(CodexEntryCategoryDef c)
    {
        int d = 0;
        while (c != null)
        {
            d++;
            c = c.parentCategory;
        }

        return d;
    }

    /// <summary>在 node 子树中找对 def 匹配的最深分类（含子 category 的 trigger 判定）。</summary>
    protected virtual CodexEntryCategoryDef FindDeepestMatchingSubcategory(
        CodexEntryCategoryDef node,
        Def def
    )
    {
        List<CodexEntryCategoryDef> children = GetChildren(node);
        CodexEntryCategoryDef deepest = null;
        for (int i = 0; i < children.Count; i++)
        {
            CodexEntryCategoryDef ch = children[i];
            if (!ch.HasTriggers || !CategoryMatchesDef(ch, def))
            {
                continue;
            }

            CodexEntryCategoryDef cand = FindDeepestMatchingSubcategory(ch, def);
            if (deepest == null || GetDepth(cand) > GetDepth(deepest))
            {
                deepest = cand;
            }
        }

        return deepest ?? node;
    }

    /// <summary>获取 root 下所有对该 def 匹配的直接子分类（满足任意即加入，用于 subCategories 多选显示）。</summary>
    protected virtual List<CodexEntryCategoryDef> GetAllMatchingSubcategories(
        CodexEntryCategoryDef root,
        Def def
    )
    {
        List<CodexEntryCategoryDef> result = new List<CodexEntryCategoryDef>();
        if (root == null || def == null)
        {
            return result;
        }

        List<CodexEntryCategoryDef> children = GetChildren(root);
        for (int i = 0; i < children.Count; i++)
        {
            CodexEntryCategoryDef ch = children[i];
            if (ch.HasTriggers && CategoryMatchesDef(ch, def))
            {
                result.Add(ch);
            }
        }

        return result;
    }

    /// <summary>cat 是否为 root 自身或其子分类（沿 parentCategory 上溯）。</summary>
    protected static bool IsInCategoryOrDescendant(CodexEntryCategoryDef cat, CodexEntryCategoryDef root)
    {
        if (cat == null || root == null)
        {
            return false;
        }

        CodexEntryCategoryDef c = cat;
        do
        {
            if (c == root)
            {
                return true;
            }

            c = c.parentCategory;
        }
        while (c != null);

        return false;
    }

    protected virtual CodexEntryCategoryDef ResolveThingCategory(
        ThingDef def,
        CodexInfo_ModExtension ext
    )
    {
        // 1. overrideCategory
        CodexEntryCategoryDef byOverride = ResolveCategoryByOverride(ext?.overrideCategory);
        if (byOverride != null)
        {
            return FindDeepestMatchingSubcategory(byOverride, def);
        }

        // 2. trigger-based: 第一个匹配的根分类（仅考虑带 triggers 的根，由 XML 配置决定归属）
        List<CodexEntryCategoryDef> roots = GetRootCategories();
        CodexEntryCategoryDef rootMatched = null;
        for (int i = 0; i < roots.Count; i++)
        {
            if (roots[i].HasTriggers && CategoryMatchesDef(roots[i], def))
            {
                rootMatched = roots[i];
                break;
            }
        }

        // 3. fallback: 无 trigger 命中时，使用「无 trigger 的根分类」作为兜底（模块化）；若无则用 GetAutoCategoryDefNameForThing
        if (rootMatched == null)
        {
            rootMatched = GetFirstCatchAllRoot() ?? ResolveCategoryByDefName(GetAutoCategoryDefNameForThing(def));
        }

        if (rootMatched == null)
        {
            return null;
        }

        return FindDeepestMatchingSubcategory(rootMatched, def);
    }

    protected virtual CodexEntryCategoryDef ResolvePawnKindCategory(
        PawnKindDef def,
        CodexInfo_ModExtension ext
    )
    {
        CodexEntryCategoryDef byOverride = ResolveCategoryByOverride(ext?.overrideCategory);
        if (byOverride != null)
        {
            return FindDeepestMatchingSubcategory(byOverride, def);
        }

        List<CodexEntryCategoryDef> roots = GetRootCategories();
        CodexEntryCategoryDef rootMatched = null;
        for (int i = 0; i < roots.Count; i++)
        {
            if (roots[i].HasTriggers && CategoryMatchesDef(roots[i], def))
            {
                rootMatched = roots[i];
                break;
            }
        }

        if (rootMatched == null)
        {
            rootMatched = ResolveCategoryByDefName(Category_Pawns) ?? ResolveCategoryByDefName(Category_Unknown);
        }

        if (rootMatched == null)
        {
            return null;
        }

        return FindDeepestMatchingSubcategory(rootMatched, def);
    }

    protected virtual CodexEntryCategoryDef ResolveGeneCategory(GeneDef def)
    {
        CodexEntryCategoryDef genesRoot = ResolveCategoryByDefName(Category_Genes);
        if (genesRoot == null)
        {
            return null;
        }

        string categoryDefName = def?.displayCategory == null
            ? Category_Genes_Uncategorized
            : BuildGeneSubcategoryDefName(def.displayCategory);
        return ResolveCategoryByDefName(categoryDefName)
            ?? ResolveCategoryByDefName(Category_Genes_Uncategorized)
            ?? genesRoot;
    }

    protected virtual void EnsureGeneSubcategories()
    {
        CodexEntryCategoryDef genesRoot = ResolveCategoryByDefName(Category_Genes);
        if (genesRoot == null)
        {
            return;
        }

        EnsureGeneSubcategory(Category_Genes_Uncategorized, "未分类", 0, genesRoot);
        List<GeneCategoryDef> geneCategories = DefDatabase<GeneCategoryDef>.AllDefsListForReading;
        for (int i = 0; i < geneCategories.Count; i++)
        {
            GeneCategoryDef geneCategory = geneCategories[i];
            if (geneCategory == null || geneCategory.defName.NullOrEmpty())
            {
                continue;
            }

            if (
                geneCategory.defName == "Cosmetic"
                || geneCategory.defName == "Cosmetic_Body"
                || geneCategory.defName == "Cosmetic_Hair"
                || geneCategory.defName == "Cosmetic_Skin"
            )
            {
                continue;
            }

            EnsureGeneSubcategory(
                BuildGeneSubcategoryDefName(geneCategory),
                geneCategory.label ?? geneCategory.defName,
                (int)(10000f - geneCategory.displayPriorityInXenotype),
                genesRoot
            );
        }
    }

    protected virtual void EnsureGeneSubcategory(
        string defName,
        string label,
        int displayOrder,
        CodexEntryCategoryDef parent
    )
    {
        if (ResolveCategoryByDefName(defName) != null)
        {
            return;
        }

        DefGenerator.AddImpliedDef(
            new CodexEntryCategoryDef
            {
                defName = defName,
                label = label,
                parentCategory = parent,
                displayOrder = displayOrder,
                localVisible = true,
                globalVisible = true,
                hidden = false,
                showOnlyWhenEntriesExist = false,
                colorTag = "Biology",
            }
        );
    }

    protected virtual string BuildGeneSubcategoryDefName(GeneCategoryDef geneCategory)
    {
        return $"{Category_Genes}_{geneCategory.defName}";
    }

    /// <summary>
    /// 返回第一个「无 triggers」的根分类，用作未命中任何 trigger 时的兜底（如 Codex_Unknown）。
    /// 通过为根分类不配置 triggers 即可使其成为 catch-all，无需改代码。
    /// </summary>
    protected virtual CodexEntryCategoryDef GetFirstCatchAllRoot()
    {
        List<CodexEntryCategoryDef> roots = GetRootCategories();
        for (int i = 0; i < roots.Count; i++)
        {
            if (!roots[i].HasTriggers)
            {
                return roots[i];
            }
        }

        return null;
    }

    protected virtual CodexEntryCategoryDef ResolveCategoryByOverride(string overrideCategory)
    {
        if (overrideCategory.NullOrEmpty())
        {
            return null;
        }

        return DefDatabase<CodexEntryCategoryDef>.GetNamedSilentFail(overrideCategory);
    }

    protected virtual CodexEntryCategoryDef ResolveCategoryByDefName(string defName)
    {
        if (defName.NullOrEmpty())
        {
            return null;
        }

        return DefDatabase<CodexEntryCategoryDef>.GetNamedSilentFail(defName);
    }

    /// <summary>
    /// 仅在「无任何 trigger 命中且无 catch-all 根分类」时使用，返回兜底分类 defName。
    /// 归类逻辑以 trigger list 为主；可重写以提供最后一道 fallback（默认一律归入 Unknown）。
    /// </summary>
    protected virtual string GetAutoCategoryDefNameForThing(ThingDef def)
    {
        if (def == null)
        {
            return Category_Unknown;
        }

        return Category_Unknown;
    }

    // =============================
    // Source Type
    // =============================

    protected virtual CodexEntrySourceType ResolveSourceType(ThingDef def)
    {
        if (def == null)
        {
            return CodexEntrySourceType.Unknown;
        }

        return CodexEntrySourceType.ThingDef;
    }

    // =============================
    // Extension Resolution
    // =============================

    protected virtual CodexInfo_ModExtension GetPawnKindExtension(PawnKindDef def)
    {
        if (def == null)
        {
            return null;
        }

        CodexInfo_ModExtension direct = def.GetModExtension<CodexInfo_ModExtension>();
        if (direct != null)
        {
            return direct;
        }

        return def.race?.GetModExtension<CodexInfo_ModExtension>();
    }

    // =============================
    // Label / Description Resolution
    // =============================

    protected virtual string ResolveThingLabel(ThingDef def, CodexInfo_ModExtension ext)
    {
        if (ext != null && !ext.titleOverride.NullOrEmpty())
        {
            return ext.titleOverride;
        }

        string label = def.label ?? def.defName;
        if (def.IsEgg)
        {
            label = NormalizeEggLabel(label);
        }

        return label;
    }

    /// <summary>
    /// 蛋类显示名统一为基础名称，去掉“已受精/未受精”等后缀描述。
    /// </summary>
    protected virtual string NormalizeEggLabel(string label)
    {
        if (label.NullOrEmpty())
        {
            return label;
        }

        // 中文全角括号
        label = label.Replace("（已受精）", string.Empty);
        label = label.Replace("（未受精）", string.Empty);
        // 英文半角括号
        label = label.Replace("(fertilized)", string.Empty);
        label = label.Replace("(unfertilized)", string.Empty);
        label = label.Replace("(Fertilized)", string.Empty);
        label = label.Replace("(Unfertilized)", string.Empty);
        // 极少数非括号写法兜底
        label = label.Replace(" fertilized", string.Empty);
        label = label.Replace(" unfertilized", string.Empty);
        label = label.Replace(" Fertilized", string.Empty);
        label = label.Replace(" Unfertilized", string.Empty);

        return label.Trim();
    }

    protected virtual string ResolveThingShortDescription(ThingDef def, CodexInfo_ModExtension ext)
    {
        if (ext != null && !ext.shortDescriptionOverride.NullOrEmpty())
        {
            return ext.shortDescriptionOverride;
        }

        if (def.descriptionHyperlinks != null && def.descriptionHyperlinks.Count > 0)
        {
            // 不做复杂拼装，先走 description 或 label 兜底
        }

        if (!def.description.NullOrEmpty())
        {
            return def.description;
        }

        return def.label ?? def.defName;
    }

    protected virtual string ResolveThingDescription(ThingDef def, CodexInfo_ModExtension ext)
    {
        if (ext != null && !ext.descriptionOverride.NullOrEmpty())
        {
            return ext.descriptionOverride;
        }

        if (!def.description.NullOrEmpty())
        {
            return def.description;
        }

        return def.label ?? def.defName;
    }

    protected virtual string ResolvePawnKindLabel(PawnKindDef def, CodexInfo_ModExtension ext)
    {
        if (ext != null && !ext.titleOverride.NullOrEmpty())
        {
            return ext.titleOverride;
        }

        return def.label ?? def.defName;
    }

    protected virtual string ResolvePawnKindShortDescription(
        PawnKindDef def,
        CodexInfo_ModExtension ext
    )
    {
        if (ext != null && !ext.shortDescriptionOverride.NullOrEmpty())
        {
            return ext.shortDescriptionOverride;
        }

        if (def.race != null && !def.race.description.NullOrEmpty())
        {
            return def.race.description;
        }

        return def.label ?? def.defName;
    }

    protected virtual string ResolvePawnKindDescription(PawnKindDef def, CodexInfo_ModExtension ext)
    {
        if (ext != null && !ext.descriptionOverride.NullOrEmpty())
        {
            return ext.descriptionOverride;
        }

        if (def.race != null && !def.race.description.NullOrEmpty())
        {
            return def.race.description;
        }

        return def.label ?? def.defName;
    }

    // =============================
    // Visual Resolution
    // =============================

    protected virtual string ResolveThingIconPath(ThingDef def, CodexInfo_ModExtension ext)
    {
        if (ext != null && !ext.iconPathOverride.NullOrEmpty())
        {
            return ext.iconPathOverride;
        }

        // 这里先不强行从 GraphicData 拼贴图路径，
        // 统一由 ext 覆盖或 UI 层 fallback 处理。
        return null;
    }

    protected virtual string ResolvePawnKindIconPath(PawnKindDef def, CodexInfo_ModExtension ext)
    {
        if (ext != null && !ext.iconPathOverride.NullOrEmpty())
        {
            return ext.iconPathOverride;
        }

        return null;
    }

    // =============================
    // Behavior Resolution
    // =============================

    protected virtual bool ResolveRecordable(
        Def sourceDef,
        CodexInfo_ModExtension ext,
        bool defaultValue
    )
    {
        if (ext?.forceExcludeFromCodex == true)
        {
            return false;
        }

        if (ext?.codexRecordable.HasValue == true)
        {
            return ext.codexRecordable.Value;
        }

        return defaultValue;
    }

    protected virtual bool ResolveSampleExtractable(
        Def sourceDef,
        CodexInfo_ModExtension ext,
        bool defaultValue
    )
    {
        if (ext?.sampleExtractable.HasValue == true)
        {
            return ext.sampleExtractable.Value;
        }

        return defaultValue;
    }

    protected virtual bool DefaultSampleExtractableForThing(ThingDef def)
    {
        if (def == null)
        {
            return false;
        }

        return def.race != null;
    }

    protected virtual bool DefaultSampleExtractableForPawnKind(PawnKindDef def)
    {
        if (def == null)
        {
            return false;
        }

        return def.race != null;
    }

    // =============================
    // Utils
    // =============================

    protected virtual List<string> CopyStringList(List<string> source)
    {
        if (source == null || source.Count == 0)
        {
            return new List<string>();
        }

        return new List<string>(source);
    }
}
