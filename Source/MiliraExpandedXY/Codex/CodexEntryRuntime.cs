using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY;

public enum CodexEntrySourceType
{
    Unknown = 0,
    ThingDef = 1,
    PawnKindDef = 2,
    ResearchProjectDef = 3,
    HediffDef = 4,
    AbilityDef = 5,
    GeneDef = 6,
    Manual = 100,
}

public class CodexEntryRuntime
{
    // =============================
    // Core Identity
    // =============================

    public string entryId;
    public string discoveryId;

    public Def sourceDef;
    public CodexEntrySourceType sourceType = CodexEntrySourceType.Unknown;
    public string sourceDefType;
    public string sourceDefName;

    // =============================
    // Category
    // =============================

    public CodexEntryCategoryDef category;

    /// <summary>
    /// 所属的多个子分类（如动物可同时属于掠食、战斗等）。筛选时命中任意一个即显示。
    /// </summary>
    public List<CodexEntryCategoryDef> subCategories = new();

    public List<string> categoryTags = new();

    // =============================
    // Display Content
    // =============================

    public string label;
    public string shortDescription;
    public string description;
    public string shortRemark;
    public List<string> extraNotes = new();
    public List<string> flavorTags = new();

    // =============================
    // Visuals
    // =============================

    public string iconPath;
    public string illustrationPath;
    public string silhouettePath;
    public string themeTag;

    // =============================
    // Behavior
    // =============================

    public bool recordable = true;
    public bool sampleExtractable = false;
    public bool hiddenUntilDiscovered = false;

    public bool localOnly = false;
    public bool globalOnly = false;
    public bool syncToGlobalOnDiscover = true;

    public int displayPriority = 0;

    // =============================
    // Source Metadata
    // =============================

    public CodexInfo_ModExtension codexExtension;
    public bool debugAlwaysVisible = false;
    public string customHandlerKey;

    // =============================
    // Helper Properties
    // =============================

    public bool IsLocalVisible => !globalOnly;
    public bool IsGlobalVisible => !localOnly;
    public bool HasSourceDef => sourceDef != null;
    public bool HasExtraNotes => extraNotes.Count > 0;
    public bool HasFlavorTags => flavorTags.Count > 0;
    public bool HasCategoryTags => categoryTags.Count > 0;

    public override string ToString()
    {
        return $"CodexEntryRuntime(entryId={entryId}, discoveryId={discoveryId}, source={sourceDefType}:{sourceDefName}, category={category?.defName})";
    }
}
