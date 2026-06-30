using System;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Buildings;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public enum CodexBrowserMode
{
    Local,
    Global,
}

public enum CodexSortMode
{
    LabelAsc,
    LabelDesc,
    DiscoveryDesc,
    FavoriteDesc,
}

[StaticConstructorOnStartup]
public class Dialog_CodexBrowser : Window
{
    private const float ScreenMargin = 0f;
    private const float ContentInsetX = 48f; // 非背景元素左右留白
    private const float ContentInsetTop = 96f; // 顶部留白再增加
    private const float ContentInsetBottom = 48f; // 底部留白保持不变
    private const float RegionGap = 12f;
    private const float CategoryColWidth = 180f;
    private const float RemovedDetailColWidth = 340f;
    private const float MiddleTopButtonsHeight = 34f;
    private const float MiddleFilterAreaHeight = 72f;
    private const float TabGap = 8f;
    private const float ToolbarButtonWidth = 90f;
    private const float ToolbarButtonHeight = 28f;
    private const float PickerButtonAreaHeight = 40f;
    private const float MiddleDetailMinWidth = 220f;
    private const float EntryIconSize = 64f;
    private const float EntryLabelHeight = 48f;
    private const float EntryCellWidth = 94f;
    private const float EntryCellHeight = EntryIconSize + EntryLabelHeight + 14f;
    private const float ScrollbarWidth = 20f;
    private const float BoxPadding = 6f;
    private const float CategoryIndent = 14f;
    private const float CategoryRowHeight = 28f;
    private const float CategoryLeftMargin = 4f; // 左侧树条目文字左边距（无 radio 时）
    private const string CategoryIconMain = "△ ";   // 主分类前：三角形
    private const string CategoryIconSub = "◇ ";   // 子分类前：菱形
    private const string CategoryIconAll = "• ";   // 「全部」前：小圆点
    private const string CodexBackgroundTexPath = "MiliraExpandedXY/UI/CodexBackground";
    private const string CountrySymbolTexPath = "MiliraExpandedXY/UI/Symbol/CountrySymbol";
    private const float CountrySymbolAlpha = 0.12f; // 背景符号透明度，避免压过前景
    private const float CountrySymbolScale = 1.35f; // 放大符号并保持居中
    private const float CheckMarkSize = 18f; // 本存档已点亮：左上角绿色√
    private const float CheckMarkInset = 4f;
    private static bool EnableAreaHoverExpansion = true; // 是否启用 area 悬停膨胀
    private static float AreaHoverExpansionScale = 1.01f; // 膨胀倍率（1.0 = 不膨胀）
    private static bool EnableAreaHoverExpansionAnimation = true; // 是否启用悬停膨胀动画
    private static float AreaHoverExpandDurationSeconds = 0.15f; // 鼠标进入放大时长
    private static float AreaHoverShrinkDurationSeconds = 0.075f; // 鼠标离开回缩时长

    // UI Element Color:
    // - area 主色：slate-950 / 40% 透明 (#020617 @ 0.4)
    // - 边框色：slate-700 / 50% 透明 (#334155 @ 0.5)
    // - hover 边框色：cyan-600 / 50% 透明 (#0891B2 @ 0.5)
    // - 包线（角线）固定色：cyan-600 / 60% 透明 (#0891B2 @ 0.6)
    private static readonly Color ColorDividerGold = new Color(51f / 255f, 65f / 255f, 85f / 255f, 0.5f); // slate-700/50
    private static readonly Color ColorPanelBorder = new Color(51f / 255f, 65f / 255f, 85f / 255f, 0.5f); // slate-700/50
    private static readonly Color ColorPanelFill = new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.5f); // slate-950/40
    private static readonly Color ColorToolbarFill = new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.5f); // slate-950/40
    private static readonly Color ColorCornerTrimCyan = new Color(51f / 255f, 65f / 255f, 85f / 255f, 0.5f); // slate-700/50
    private static readonly Color ColorBorderHover = new Color(31f / 255f, 190f / 255f, 214f / 255f, 0.5f); // #1FBED6 @ 50%
    private static readonly Color ColorCornerTrimFixed = new Color(31f / 255f, 190f / 255f, 214f / 255f, 0.6f); // #1FBED6 @ 60%
    private static readonly Color ColorHeaderAccent = new Color(34f / 255f, 211f / 255f, 238f / 255f, 1f); // cyan
    private static readonly Color ColorHeaderSubtitle = new Color(144f / 255f, 161f / 255f, 185f / 255f, 1f); // #90A1B9
    private static readonly Color ColorSelectedAreaFill = new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.2f); // ColorHeaderAccent @ 20%
    private static readonly Color ColorScrollNativeMask = new Color(2f / 255f, 6f / 255f, 23f / 255f, 1f); // 遮罩原生滚动条
    private static readonly Color ColorScrollTrackFill = new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.65f); // 深色轨道
    private static readonly Color ColorScrollThumbFill = new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.35f); // 青色滑块

    private const float AreaBorderThickness = 2f;
    private const float AreaCornerLength = 14f;
    private const float AreaCornerThickness = 2f;

    // 左侧树条目：选中=金色，未选中=灰色 alpha 0.8
    private static readonly Color ColorCategorySelected = ColorHeaderAccent;
    private static readonly Color ColorCategoryUnselected = new Color(0.7f, 0.7f, 0.7f, 0.8f);

    private static List<CodexEntryRuntime> entriesCache;
    private static Texture2D codexBackgroundTex;
    private static Texture2D countrySymbolTex;
    private static Material areaHoverSweepMaterial;
    private static Texture2D areaHoverSweepMaskTex;
    private static bool hoverExpansionCandidateValid;
    private static Rect hoverExpansionCandidateRect;
    private static float hoverExpansionCandidateArea;
    private static float hoverExpansionCandidateBorderThickness;
    private static float hoverExpansionCandidateCornerLength;
    private static float hoverExpansionCandidateCornerThickness;
    private static Color hoverExpansionCandidateBorderColor;
    private static Color hoverExpansionCandidateCornerColor;
    private static bool suppressHoverExpansionCapture;
    private static Dictionary<int, HoverExpansionAnimState> hoverExpansionAnimStatesByKey = new Dictionary<int, HoverExpansionAnimState>();
    private static readonly List<int> hoverExpansionAnimKeysToRemove = new List<int>();

    private sealed class HoverExpansionAnimState
    {
        public Rect sourceRect;
        public Color borderColor;
        public float borderThickness;
        public Color cornerColor;
        public float cornerLength;
        public float cornerThickness;
        public float currentScale = 1f;
        public float startScale = 1f;
        public float targetScale = 1f;
        public float startTime;
        public float duration;
    }

    private CodexEntryCategoryDef selectedMainCategory;
    private CodexEntryCategoryDef selectedSubCategory;
    private CodexEntryRuntime selectedEntry;
    private int selectedDetailTab; // 0 = 默认, 1 = 记录
    private CodexSortMode selectedSortMode;
    private bool onlyShowUnlocked;
    private bool onlyShowFavorites;
    private Vector2 scrollPosCategory;
    private Vector2 scrollPosGrid;
    private Vector2 scrollPosDefaultDetail;
    private Vector2 scrollPosDetailRecords;

    // 打开图鉴时拉取一次，绘制时只读缓存，避免每帧 GetComponent / 查库
    private CodexManager cachedCodexManager;
    private GlobalCodexDatabase cachedGlobalCodexDatabase;
    private List<CodexEntryRuntime> cachedAllEntries;
    private List<CodexEntryCategoryDef> cachedMainCategories;
    private List<CodexEntryRuntime> cachedEntriesForCategory;
    private Dictionary<string, bool> cachedUnlockedForDisplayByEntryId;
    private Dictionary<string, bool> cachedUnlockedInSaveByEntryId;
    private Dictionary<string, bool> cachedFavoriteByEntryId;
    private LocalCodexDiscoveryRecord cachedLocalRecordForSelected;
    private List<GlobalCodexDiscoveryRecord> cachedGlobalRecordsForSelected;
    private bool animalPickerMode;
    private Action<CodexEntryRuntime> pickerConfirmAction;
    private Action pickerClearAction;
    private string pickerInitialEntryId;
    private bool geneSamplePickerMode;
    private bool geneCultivationPickerMode;
    private Action<List<CodexEntryRuntime>> geneSampleConfirmAction;
    private HashSet<string> geneSampleAllowedEntryIds;
    private HashSet<string> geneSampleSelectedEntryIds;
    private Dictionary<string, GeneCultivationCostReport> cachedGeneCultivationReportsByEntryId;
    private Vector2 scrollPosGeneSampleSummary;

    public override Vector2 InitialSize =>
        new Vector2(UI.screenWidth - ScreenMargin * 2f, UI.screenHeight - ScreenMargin * 2f);

    protected override float Margin => 0f;

    public Dialog_CodexBrowser()
    {
        draggable = false;
        doWindowBackground = false;
        drawShadow = false;
        doCloseButton = false;
        doCloseX = true;
        absorbInputAroundWindow = false;

        selectedMainCategory = null;
        selectedSubCategory = null;
        selectedEntry = null;
        selectedDetailTab = 0;
        selectedSortMode = CodexSortMode.LabelAsc;
        onlyShowUnlocked = false;
        onlyShowFavorites = false;
    }

    public Dialog_CodexBrowser(
        Action<CodexEntryRuntime> pickerConfirmAction,
        Action pickerClearAction,
        string pickerInitialEntryId
    ) : this()
    {
        animalPickerMode = true;
        this.pickerConfirmAction = pickerConfirmAction;
        this.pickerClearAction = pickerClearAction;
        this.pickerInitialEntryId = pickerInitialEntryId;
    }

    public Dialog_CodexBrowser(
        IEnumerable<GeneDef> allowedGenes,
        Action<List<CodexEntryRuntime>> geneSampleConfirmAction
    ) : this()
    {
        geneSamplePickerMode = true;
        this.geneSampleConfirmAction = geneSampleConfirmAction;
        geneSampleSelectedEntryIds = new HashSet<string>();
        geneSampleAllowedEntryIds = new HashSet<string>();
        if (allowedGenes != null)
        {
            foreach (GeneDef gene in allowedGenes)
            {
                if (gene != null && !gene.defName.NullOrEmpty())
                {
                    geneSampleAllowedEntryIds.Add("GeneDef:" + gene.defName);
                }
            }
        }
    }

    public Dialog_CodexBrowser(
        IEnumerable<GeneDef> allowedGenes,
        Action<List<CodexEntryRuntime>> geneSampleConfirmAction,
        bool geneCultivationMode
    ) : this(allowedGenes, geneSampleConfirmAction)
    {
        geneCultivationPickerMode = geneCultivationMode;
    }

    private static List<CodexEntryRuntime> GetInitialEntriesList()
    {
        if (Current.Game != null)
        {
            CodexManager inst = Current.Game.GetComponent<CodexManager>();
            if (inst != null)
                return inst.AllEntries().ToList();
        }
        EnsureEntriesCache();
        return entriesCache;
    }

    public override void PreOpen()
    {
        base.PreOpen();
        Find.TickManager?.Pause();
        optionalTitle = null;
        ResetHoverExpansionAnimationState();
        RefreshAllCaches();
    }

    /// <summary>打开时或需要时调用：拉取一次数据并填充所有缓存，之后绘制只读缓存。</summary>
    private void RefreshAllCaches()
    {
        cachedCodexManager = Current.Game?.GetComponent<CodexManager>();
        cachedAllEntries = GetAllEntriesUncached()
            .Where(IsEntryAvailableForCurrentMode)
            .ToList();
        cachedMainCategories = CodexUIUtility.GetMainCategoriesWithEntries(cachedAllEntries);
        if (animalPickerMode)
        {
            selectedMainCategory =
                cachedMainCategories.FirstOrDefault(c => c?.defName == CodexEntryRuntimeBuilder.Category_Animals)
                ?? cachedMainCategories.FirstOrDefault();
            selectedSubCategory = null;
            if (!pickerInitialEntryId.NullOrEmpty())
            {
                selectedEntry = cachedAllEntries.FirstOrDefault(e => e?.entryId == pickerInitialEntryId);
            }
        }
        else if (geneSamplePickerMode)
        {
            selectedMainCategory =
                cachedMainCategories.FirstOrDefault(c => c?.defName == CodexEntryRuntimeBuilder.Category_Genes)
                ?? cachedMainCategories.FirstOrDefault();
            selectedSubCategory = null;
        }

        cachedUnlockedForDisplayByEntryId = new Dictionary<string, bool>();
        cachedUnlockedInSaveByEntryId = new Dictionary<string, bool>();
        cachedFavoriteByEntryId = new Dictionary<string, bool>();
        cachedGeneCultivationReportsByEntryId = new Dictionary<string, GeneCultivationCostReport>();
        GlobalCodexStorage.LoadOrCreate();
        cachedGlobalCodexDatabase = cachedCodexManager?.globalDatabase ?? GlobalCodexStorage.Database;
        for (int i = 0; i < cachedAllEntries.Count; i++)
        {
            CodexEntryRuntime e = cachedAllEntries[i];
            if (e == null || e.entryId.NullOrEmpty())
                continue;
            bool inSave = false;
            bool forDisplay = false;
            bool favorited = false;
            GlobalCodexEntryState globalState = cachedGlobalCodexDatabase?.GetState(e.entryId);
            bool globallyDiscovered = globalState != null && globalState.discovered;
            if (Current.Game != null && cachedCodexManager != null)
            {
                LocalCodexEntryState state = cachedCodexManager.GetLocalState(e.entryId);
                inSave = state != null && state.discovered;
            }
            forDisplay = inSave || globallyDiscovered;
            favorited = globalState != null && globalState.favorited;
            cachedUnlockedForDisplayByEntryId[e.entryId] = forDisplay;
            cachedUnlockedInSaveByEntryId[e.entryId] = inSave;
            cachedFavoriteByEntryId[e.entryId] = favorited;
        }

        RefreshCachedEntriesForCategory();
        RefreshDetailCachesForSelectedEntry();
    }

    private bool IsEntryAvailableForCurrentMode(CodexEntryRuntime entry)
    {
        if (animalPickerMode)
        {
            return IsAnimalPickerEntry(entry);
        }
        if (geneSamplePickerMode)
        {
            return entry?.sourceDef is GeneDef
                && geneSampleAllowedEntryIds != null
                && geneSampleAllowedEntryIds.Contains(entry.entryId);
        }
        return true;
    }

    private void RefreshCachedEntriesForCategory()
    {
        if (cachedAllEntries == null)
        {
            cachedEntriesForCategory = new List<CodexEntryRuntime>();
            return;
        }
        if (selectedMainCategory == null)
        {
            cachedEntriesForCategory = new List<CodexEntryRuntime>();
            return;
        }
        IEnumerable<CodexEntryRuntime> source = cachedAllEntries;
        if (selectedSubCategory != null)
            source = source.Where(e =>
                e != null
                && (
                    e.subCategories != null && e.subCategories.Count > 0
                        ? e.subCategories.Contains(selectedSubCategory)
                        : e.category == selectedSubCategory
                )
            );
        else if (selectedMainCategory != null)
            source = source.Where(e =>
                e?.category != null
                && (
                    e.category == selectedMainCategory
                    || e.category.parentCategory == selectedMainCategory
                )
            );
        cachedEntriesForCategory = source.ToList();
    }

    private void RefreshDetailCachesForSelectedEntry()
    {
        if (selectedEntry == null || selectedEntry.entryId.NullOrEmpty())
        {
            cachedLocalRecordForSelected = null;
            cachedGlobalRecordsForSelected = null;
            return;
        }
        cachedLocalRecordForSelected =
            Current.Game != null && cachedCodexManager != null
                ? cachedCodexManager.localDatabase?.GetDiscoveryRecord(selectedEntry.entryId)
                : null;
        cachedGlobalRecordsForSelected = GetGlobalDiscoveryRecordsUncached(selectedEntry.entryId);
    }

    private void SetSelectedEntry(CodexEntryRuntime entry)
    {
        selectedEntry = entry;
        RefreshDetailCachesForSelectedEntry();
    }

    private static bool IsAnimalPickerEntry(CodexEntryRuntime entry)
    {
        if (entry?.sourceDef is not ThingDef animalDef || animalDef.race == null)
        {
            return false;
        }

        CodexEntryCategoryDef root = entry.category;
        while (root?.parentCategory != null)
        {
            root = root.parentCategory;
        }
        return root?.defName == CodexEntryRuntimeBuilder.Category_Animals
            && AnimalPickerDaysToAdult(animalDef) > 0f;
    }

    private static float AnimalPickerDaysToAdult(ThingDef animalDef)
    {
        List<LifeStageAge> stages = animalDef?.race?.lifeStageAges;
        return stages != null && stages.Count > 1 ? stages[stages.Count - 1].minAge * 60f : 0f;
    }

    private static void EnsureEntriesCache()
    {
        if (entriesCache != null)
            return;
        var builder = new CodexEntryRuntimeBuilder();
        entriesCache = builder.BuildAllEntries();
        if (entriesCache == null)
            entriesCache = new List<CodexEntryRuntime>();
    }

    private IEnumerable<CodexEntryRuntime> GetAllEntriesUncached()
    {
        if (Current.Game != null && cachedCodexManager != null)
            return cachedCodexManager.AllEntries();
        EnsureEntriesCache();
        return entriesCache;
    }

    private List<GlobalCodexDiscoveryRecord> GetGlobalDiscoveryRecordsUncached(string entryId)
    {
        if (entryId.NullOrEmpty())
        {
            return null;
        }
        if (cachedGlobalCodexDatabase == null)
        {
            GlobalCodexStorage.LoadOrCreate();
            cachedGlobalCodexDatabase = GlobalCodexStorage.Database;
        }
        return cachedGlobalCodexDatabase?.GetDiscoveryRecords(entryId);
    }

    private bool CachedUnlockedForDisplay(CodexEntryRuntime entry)
    {
        if (entry == null || entry.entryId.NullOrEmpty())
            return false;
        return cachedUnlockedForDisplayByEntryId != null
            && cachedUnlockedForDisplayByEntryId.TryGetValue(entry.entryId, out bool v)
            && v;
    }

    private bool CachedUnlockedInSave(CodexEntryRuntime entry)
    {
        if (entry == null || entry.entryId.NullOrEmpty())
            return false;
        return cachedUnlockedInSaveByEntryId != null
            && cachedUnlockedInSaveByEntryId.TryGetValue(entry.entryId, out bool v)
            && v;
    }

    private bool CachedFavorite(CodexEntryRuntime entry)
    {
        if (entry == null || entry.entryId.NullOrEmpty())
            return false;
        return cachedFavoriteByEntryId != null
            && cachedFavoriteByEntryId.TryGetValue(entry.entryId, out bool v)
            && v;
    }

    private void ToggleFavorite(CodexEntryRuntime entry)
    {
        if (entry == null || entry.entryId.NullOrEmpty())
            return;
        GlobalCodexStorage.LoadOrCreate();
        GlobalCodexEntryState state = GlobalCodexStorage.Database.GetOrCreateState(entry.entryId, entry.discoveryId);
        if (state == null)
            return;
        state.favorited = !state.favorited;
        cachedFavoriteByEntryId ??= new Dictionary<string, bool>();
        cachedFavoriteByEntryId[entry.entryId] = state.favorited;
        GlobalCodexStorage.MarkDirty();
        GlobalCodexStorage.Save();
    }

    /// <summary>根据中间区域宽度计算每行图鉴条目数，设计为每行 2～3 个。</summary>
    private static int GetEntriesPerRow(float middleWidth)
    {
        float effectiveWidth = middleWidth - ScrollbarWidth - BoxPadding * 2f;
        int n = Mathf.RoundToInt(effectiveWidth / EntryCellWidth);
        return Mathf.Clamp(n, 2, 3);
    }

    private static void DrawCodexBackground()
    {
        if (codexBackgroundTex == null)
            codexBackgroundTex = ContentFinder<Texture2D>.Get(CodexBackgroundTexPath, reportFailure: false);
        if (codexBackgroundTex == null)
            return;

        Rect fullScreenRect = new Rect(0f, 0f, UI.screenWidth, UI.screenHeight);
        GUI.DrawTexture(fullScreenRect, codexBackgroundTex, ScaleMode.StretchToFill);
    }

    private static void DrawCountrySymbol(Rect rect)
    {
        if (countrySymbolTex == null)
            countrySymbolTex = ContentFinder<Texture2D>.Get(CountrySymbolTexPath, reportFailure: false);
        if (countrySymbolTex == null)
            return;

        float texW = countrySymbolTex.width;
        float texH = countrySymbolTex.height;
        if (texW <= 0f || texH <= 0f)
            return;

        float fitScale = Mathf.Min(rect.width / texW, rect.height / texH);
        float drawW = texW * fitScale * CountrySymbolScale;
        float drawH = texH * fitScale * CountrySymbolScale;
        Rect centeredRect = new Rect(
            rect.center.x - drawW * 0.5f,
            rect.center.y - drawH * 0.5f,
            drawW,
            drawH
        );

        Color prev = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, CountrySymbolAlpha);
        GUI.DrawTexture(centeredRect, countrySymbolTex, ScaleMode.StretchToFill);
        GUI.color = prev;
    }

    private static Material GetAreaHoverSweepMaterial()
    {
        if (areaHoverSweepMaterial != null)
            return areaHoverSweepMaterial;

        Shader shader =
            GravityWellLoader.FindShaderInModBundles("XiyueCustomShader/OutlineSweepGlowMulti")
            ?? GravityWellLoader.FindShaderInModBundles("XiyueCustomShader/OutlineSweepGlow");
        if (shader == null)
            return null;

        areaHoverSweepMaterial = new Material(shader)
        {
            name = "MEXY_Codex_AreaHoverSweepRuntime"
        };
        return areaHoverSweepMaterial;
    }

    private static Texture2D GetAreaHoverSweepMaskTex()
    {
        if (areaHoverSweepMaskTex != null)
            return areaHoverSweepMaskTex;

        const int size = 64;
        const int border = 1; // 边带尽量薄，避免流光向内部扩散
        areaHoverSweepMaskTex = new Texture2D(size, size, TextureFormat.ARGB32, mipChain: false)
        {
            name = "MEXY_Codex_AreaHoverSweepMask",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Point
        };
        Color clear = new Color(1f, 1f, 1f, 0f);
        Color edge = new Color(1f, 1f, 1f, 1f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isEdge = x < border || y < border || x >= size - border || y >= size - border;
                areaHoverSweepMaskTex.SetPixel(x, y, isEdge ? edge : clear);
            }
        }
        areaHoverSweepMaskTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        return areaHoverSweepMaskTex;
    }

    private static void DrawAreaHoverSweepShader(Rect rect)
    {
        if (Event.current == null || Event.current.type != EventType.Repaint)
            return;
        if (rect.width <= 2f || rect.height <= 2f)
            return;

        Material mat = GetAreaHoverSweepMaterial();
        Texture2D mask = GetAreaHoverSweepMaskTex();
        if (mat == null || mask == null)
            return;

        // 只在边缘区域做流光，中心保持透明。
        mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0f));
        Color sweepColor = new Color(ColorHeaderAccent.r, ColorHeaderAccent.g, ColorHeaderAccent.b, 0.72f);
        mat.SetColor("_OutlineColor", new Color(ColorHeaderAccent.r, ColorHeaderAccent.g, ColorHeaderAccent.b, 0f));
        mat.SetColor("_GlowColor", sweepColor);
        const float outlineWidthPx = 3f;
        mat.SetFloat("_OuterOutlineWidth", outlineWidthPx);
        mat.SetFloat("_InnerOutlineWidth", 0f);
        mat.SetFloat("_OutlineAlpha", 0.9f);
        mat.SetFloat("_OutlineGlow", 3f);
        mat.SetFloat("_SweepWidth", 0.3f);
        mat.SetFloat("_SweepSoftness", 1f);
        mat.SetFloat("_SweepIntensity", 3f);
        mat.SetFloat("_SweepSpeed", 1f);
        mat.SetFloat("_TrailStrength", 1f);
        mat.SetFloat("_SweepCount", 2f);
        mat.SetFloat("_SweepPhase", 0f);
        mat.SetFloat("_CenterX", 0.5f);
        mat.SetFloat("_CenterY", 0.5f);
        float outlinePadPx = outlineWidthPx + 3f; // 预留足够外扩空间，避免外侧描边被裁剪
        Rect expandedRect = new Rect(
            rect.x - outlinePadPx,
            rect.y - outlinePadPx,
            rect.width + outlinePadPx * 2f,
            rect.height + outlinePadPx * 2f
        );
        mat.SetFloat("_RectPadX", outlinePadPx / Mathf.Max(1f, expandedRect.width));
        mat.SetFloat("_RectPadY", outlinePadPx / Mathf.Max(1f, expandedRect.height));

        Graphics.DrawTexture(expandedRect, mask, mat);
    }

    private static void DrawTopLeftHeader(Rect inRect, Rect layoutRect)
    {
        // 与左侧 categories 实际内容区域左边界对齐：layoutRect.x + BoxPadding + 4f
        float blockX = layoutRect.x + BoxPadding + 4f;
        float blockY = inRect.y + 26f; // 整体稍微下移
        float lineWidth = 3f;
        float lineHeight = 44f;
        Rect lineRect = new Rect(blockX, blockY, lineWidth, lineHeight);
        Widgets.DrawRectFast(lineRect, ColorHeaderAccent);

        float textX = blockX + 12f;
        Color prev = GUI.color;
        Text.Anchor = TextAnchor.UpperLeft;

        GUI.color = ColorHeaderAccent;
        GameFont prevFont = Text.Font;
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(textX, blockY - 3f, 360f, 30f), "边境星区节点");

        GUI.color = ColorHeaderSubtitle;
        Text.Font = GameFont.Small;
        Widgets.Label(new Rect(textX, blockY + 24f, 360f, 22f), "先遣队信息图鉴");

        Text.Font = prevFont;
        GUI.color = prev;
    }

    public override void DoWindowContents(Rect inRect)
    {
        ResetHoverExpansionCandidate();
        DrawCodexBackground();
        Rect layoutRect = new Rect(
            inRect.x + ContentInsetX,
            inRect.y + ContentInsetTop,
            inRect.width - ContentInsetX * 2f,
            inRect.height - ContentInsetTop - ContentInsetBottom
        );
        DrawTopLeftHeader(inRect, layoutRect);
        if (animalPickerMode)
        {
            DrawAnimalPickerHeaderOverlay(inRect, layoutRect);
        }
        else if (geneSamplePickerMode)
        {
            DrawGeneSampleHeaderOverlay(inRect, layoutRect);
        }
        DrawCountrySymbol(layoutRect);

        float baselineMiddleWidth = layoutRect.width - CategoryColWidth - RemovedDetailColWidth - RegionGap * 2f;
        baselineMiddleWidth = Mathf.Max(260f, baselineMiddleWidth);
        float twoColWidth = layoutRect.width - RegionGap;
        float widthScale = twoColWidth / (CategoryColWidth + baselineMiddleWidth);
        float wA = CategoryColWidth * widthScale;
        float wB = twoColWidth - wA;

        Rect rectLeft = new Rect(layoutRect.x, layoutRect.y, wA, layoutRect.height);
        Rect rectMiddle = new Rect(layoutRect.x + wA + RegionGap, layoutRect.y, wB, layoutRect.height);

        Color prev = GUI.color;
        GUI.color = ColorDividerGold;
        Widgets.DrawLineVertical(rectLeft.xMax, layoutRect.y, layoutRect.height);
        GUI.color = prev;

        Rect leftContent = rectLeft.ContractedBy(BoxPadding);
        Rect middleContent = rectMiddle.ContractedBy(BoxPadding);

        DrawPanelFrame(leftContent);
        DrawPanelFrame(middleContent);

        Rect categoryRect = leftContent.ContractedBy(4f);
        if (animalPickerMode)
        {
            categoryRect.height -= PickerButtonAreaHeight + RegionGap;
        }
        else if (geneSamplePickerMode)
        {
            categoryRect.height = (leftContent.height - RegionGap) * 0.5f;
        }
        DrawCategoryTree(categoryRect);
        if (animalPickerMode)
        {
            DrawAnimalPickerButtons(new Rect(
                leftContent.x + 4f,
                categoryRect.yMax + RegionGap,
                leftContent.width - 8f,
                PickerButtonAreaHeight
            ));
        }
        else if (geneSamplePickerMode)
        {
            DrawGeneSamplePanel(new Rect(
                leftContent.x + 4f,
                categoryRect.yMax + RegionGap,
                leftContent.width - 8f,
                leftContent.yMax - categoryRect.yMax - RegionGap - 4f
            ));
        }

        float topAreaHeight = MiddleTopButtonsHeight + RegionGap + MiddleFilterAreaHeight + RegionGap;
        Rect rectMiddleTop = new Rect(middleContent.x + 4f, middleContent.y + 4f, middleContent.width - 8f, topAreaHeight);
        Rect rectMiddleGrid = new Rect(
            middleContent.x + 4f,
            middleContent.y + topAreaHeight + 4f,
            middleContent.width - 8f,
            middleContent.height - topAreaHeight - 8f
        );

        List<CodexEntryRuntime> displayEntries = GetDisplayEntriesForGrid();

        DrawMiddleTopButtonsAndFilter(rectMiddleTop, cachedEntriesForCategory?.Count ?? 0, displayEntries.Count);
        Rect rectMiddleGridInner = rectMiddleGrid.ContractedBy(BoxPadding);
        float minEntryPaneForThreeCols = EntryCellWidth * 3f + ScrollbarWidth + BoxPadding * 2f + 8f;
        float leftPaneWidth = minEntryPaneForThreeCols;
        float rightPaneWidth = rectMiddleGridInner.width - leftPaneWidth - RegionGap;
        if (rightPaneWidth < MiddleDetailMinWidth)
        {
            rightPaneWidth = MiddleDetailMinWidth;
            leftPaneWidth = rectMiddleGridInner.width - rightPaneWidth - RegionGap;
        }
        leftPaneWidth = Mathf.Max(minEntryPaneForThreeCols, leftPaneWidth);
        rightPaneWidth = Mathf.Max(120f, rectMiddleGridInner.width - leftPaneWidth - RegionGap);

        Rect rectMiddleEntries = new Rect(rectMiddleGridInner.x, rectMiddleGridInner.y, leftPaneWidth, rectMiddleGridInner.height);
        Rect rectMiddleDetail = new Rect(rectMiddleEntries.xMax + RegionGap, rectMiddleGridInner.y, rightPaneWidth, rectMiddleGridInner.height);
        int entriesPerRow = 3;
        DrawEntryGrid(rectMiddleEntries, entriesPerRow, displayEntries);

        Color dividerPrev = GUI.color;
        GUI.color = ColorDividerGold;
        Widgets.DrawLineVertical(rectMiddleEntries.xMax + 1f, rectMiddleGridInner.y, rectMiddleGridInner.height);
        GUI.color = dividerPrev;

        DrawMiddleTabDetailPanel(rectMiddleDetail);
        DrawHoverExpansionOverlay();
    }

    private void DrawAnimalPickerHeaderOverlay(Rect inRect, Rect layoutRect)
    {
        float blockX = layoutRect.x + BoxPadding + 4f;
        float blockY = inRect.y + 22f;
        Rect coverRect = new Rect(blockX - 6f, blockY - 2f, 560f, 58f);
        Widgets.DrawRectFast(coverRect, new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.9f));
        Widgets.DrawRectFast(new Rect(blockX, blockY + 4f, 3f, 44f), ColorHeaderAccent);

        float textX = blockX + 12f;
        Color prevColor = GUI.color;
        GameFont prevFont = Text.Font;
        Text.Anchor = TextAnchor.UpperLeft;
        GUI.color = ColorHeaderAccent;
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(textX, blockY, 520f, 30f), "MEXY_BioCultivation_PickerTitle".Translate());
        GUI.color = ColorHeaderSubtitle;
        Text.Font = GameFont.Small;
        string subtitle = selectedEntry == null
            ? "MEXY_BioCultivation_PickerNoPending".Translate()
            : "MEXY_BioCultivation_PickerPending".Translate(selectedEntry.label ?? selectedEntry.sourceDefName);
        Widgets.Label(new Rect(textX, blockY + 27f, 520f, 24f), subtitle);
        Text.Anchor = TextAnchor.UpperLeft;
        Text.Font = prevFont;
        GUI.color = prevColor;
    }

    private void DrawAnimalPickerButtons(Rect rect)
    {
        float width = (rect.width - TabGap * 2f) / 3f;
        Rect confirmRect = new Rect(rect.x, rect.y + 6f, width, ToolbarButtonHeight);
        Rect cancelRect = new Rect(confirmRect.xMax + TabGap, confirmRect.y, width, ToolbarButtonHeight);
        Rect clearRect = new Rect(cancelRect.xMax + TabGap, confirmRect.y, width, ToolbarButtonHeight);

        if (DrawToolbarButton(confirmRect, "MEXY_BioCultivation_PickerConfirm".Translate(), selectedEntry != null))
        {
            if (!IsAnimalPickerEntry(selectedEntry))
            {
                Messages.Message("MEXY_BioCultivation_PickerInvalidSelection".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            pickerConfirmAction?.Invoke(selectedEntry);
            Close();
        }

        if (DrawToolbarButton(cancelRect, "MEXY_BioCultivation_PickerCancel".Translate(), false))
        {
            Close();
        }

        if (DrawToolbarButton(clearRect, "MEXY_BioCultivation_PickerClear".Translate(), false))
        {
            pickerClearAction?.Invoke();
            Close();
        }
    }

    private void DrawGeneSampleHeaderOverlay(Rect inRect, Rect layoutRect)
    {
        float blockX = layoutRect.x + BoxPadding + 4f;
        float blockY = inRect.y + 22f;
        Rect coverRect = new Rect(blockX - 6f, blockY - 2f, 620f, 58f);
        Widgets.DrawRectFast(coverRect, new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.9f));
        Widgets.DrawRectFast(new Rect(blockX, blockY + 4f, 3f, 44f), ColorHeaderAccent);

        Color prevColor = GUI.color;
        GameFont prevFont = Text.Font;
        Text.Anchor = TextAnchor.UpperLeft;
        GUI.color = ColorHeaderAccent;
        Text.Font = GameFont.Medium;
        Widgets.Label(
            new Rect(blockX + 12f, blockY, 590f, 30f),
            geneCultivationPickerMode
                ? "MEXY_GeneCultivator_PickerTitle".Translate()
                : "MEXY_GeneAnalyzer_PickerTitle".Translate()
        );
        GUI.color = ColorHeaderSubtitle;
        Text.Font = GameFont.Small;
        TaggedString subtitle = geneCultivationPickerMode
            ? "MEXY_GeneCultivator_PickerSubtitle".Translate(
                SelectedGeneSampleEntries().Count,
                CurrentGeneCultivationCost().ToString("0.#"),
                CurrentGeneCultivationTicks().ToStringTicksToPeriod()
            )
            : "MEXY_GeneAnalyzer_PickerSubtitle".Translate(SelectedGeneSampleEntries().Count, CurrentGeneSampleCost());
        Widgets.Label(new Rect(blockX + 12f, blockY + 27f, 590f, 24f), subtitle);
        Text.Anchor = TextAnchor.UpperLeft;
        Text.Font = prevFont;
        GUI.color = prevColor;
    }

    private void DrawGeneSamplePanel(Rect rect)
    {
        DrawPanelFrame(rect);
        Rect inner = rect.ContractedBy(6f);
        List<CodexEntryRuntime> selected = SelectedGeneSampleEntries();
        int cost = GeneComprehensiveAnalyzer_Building.RequiredLifeEssenceForGeneCount(selected.Count);
        float cultivationCost = CurrentGeneCultivationCost();
        int cultivationTicks = CurrentGeneCultivationTicks();

        GameFont prevFont = Text.Font;
        TextAnchor prevAnchor = Text.Anchor;
        bool prevWrap = Text.WordWrap;
        Color prevColor = GUI.color;
        Text.Font = GameFont.Small;
        Text.Anchor = TextAnchor.UpperLeft;
        GUI.color = ColorHeaderAccent;
        TaggedString selectionHeader = geneCultivationPickerMode
            ? "MEXY_GeneCultivator_PickerSelectionHeader".Translate(
                selected.Count,
                cultivationCost.ToString("0.#"),
                cultivationTicks.ToStringTicksToPeriod()
            )
            : "MEXY_GeneAnalyzer_PickerSelectionHeader".Translate(selected.Count, cost);
        Rect selectionHeaderRect = new Rect(inner.x, inner.y, inner.width, 24f);
        if (geneCultivationPickerMode)
        {
            Text.Font = GameFont.Tiny;
            Text.WordWrap = false;
            Widgets.LabelFit(selectionHeaderRect, selectionHeader);
        }
        else
        {
            Widgets.Label(selectionHeaderRect, selectionHeader);
        }

        Rect buttonsRect = new Rect(inner.x, inner.yMax - ToolbarButtonHeight, inner.width, ToolbarButtonHeight);
        Rect listRect = new Rect(inner.x, inner.y + 28f, inner.width, buttonsRect.y - inner.y - 34f);
        GUI.color = Color.white;
        Text.Font = GameFont.Tiny;
        Text.WordWrap = true;
        if (selected.Count == 0)
        {
            Widgets.Label(listRect, "MEXY_GeneAnalyzer_PickerNoSelection".Translate());
        }
        else
        {
            float rowHeight = 22f;
            float viewHeight = Mathf.Max(listRect.height, selected.Count * rowHeight);
            Rect viewRect = new Rect(0f, 0f, listRect.width - ScrollbarWidth, viewHeight);
            Widgets.BeginScrollView(listRect, ref scrollPosGeneSampleSummary, viewRect);
            for (int i = 0; i < selected.Count; i++)
            {
                Rect rowRect = new Rect(0f, i * rowHeight, viewRect.width, rowHeight);
                GeneDef gene = selected[i].sourceDef as GeneDef;
                string label = selected[i].label ?? selected[i].sourceDefName;
                if (geneCultivationPickerMode && gene != null)
                {
                    GeneCultivationCostReport report = GeneCultivationReportFor(selected[i]);
                    label = "MEXY_GeneCultivator_SelectedGeneLine".Translate(
                        label,
                        report.finalCost.ToString("0.#"),
                        report.finalTicks.ToStringTicksToPeriod()
                    );
                    TooltipHandler.TipRegion(rowRect, GeneCultivationTooltipFor(selected[i]));
                }
                Widgets.Label(rowRect, label);
            }
            Widgets.EndScrollView();
            DrawStyledVerticalScrollbar(listRect, scrollPosGeneSampleSummary.y, viewHeight);
        }

        float buttonWidth = (buttonsRect.width - TabGap * 2f) / 3f;
        Rect confirmRect = new Rect(buttonsRect.x, buttonsRect.y, buttonWidth, buttonsRect.height);
        Rect clearRect = new Rect(confirmRect.xMax + TabGap, buttonsRect.y, buttonWidth, buttonsRect.height);
        Rect cancelRect = new Rect(clearRect.xMax + TabGap, buttonsRect.y, buttonWidth, buttonsRect.height);
        string confirmLabel = geneCultivationPickerMode
            ? "MEXY_GeneCultivator_PickerConfirm".Translate()
            : "MEXY_GeneAnalyzer_PickerConfirm".Translate();
        if (DrawToolbarButton(confirmRect, confirmLabel, selected.Count > 0))
        {
            if (selected.Count == 0)
            {
                Messages.Message("MEXY_GeneAnalyzer_PickerNoSelection".Translate(), MessageTypeDefOf.RejectInput, false);
            }
            else if (geneCultivationPickerMode && HasGeneCultivationConflict(selected, out GeneDef a, out GeneDef b))
            {
                Messages.Message("MEXY_GeneCultivator_Conflict".Translate(a.LabelCap, b.LabelCap), MessageTypeDefOf.RejectInput, false);
            }
            else
            {
                geneSampleConfirmAction?.Invoke(selected);
                Close();
            }
        }
        if (DrawToolbarButton(clearRect, "MEXY_GeneAnalyzer_PickerClear".Translate(), false))
        {
            geneSampleSelectedEntryIds.Clear();
        }
        if (DrawToolbarButton(cancelRect, "MEXY_GeneAnalyzer_PickerCancel".Translate(), false))
        {
            Close();
        }

        Text.Font = prevFont;
        Text.Anchor = prevAnchor;
        Text.WordWrap = prevWrap;
        GUI.color = prevColor;
    }

    private List<CodexEntryRuntime> SelectedGeneSampleEntries()
    {
        if (geneSampleSelectedEntryIds == null || geneSampleSelectedEntryIds.Count == 0 || cachedAllEntries == null)
        {
            return new List<CodexEntryRuntime>();
        }
        return cachedAllEntries.Where(e => e != null && geneSampleSelectedEntryIds.Contains(e.entryId)).ToList();
    }

    private int CurrentGeneSampleCost()
    {
        return GeneComprehensiveAnalyzer_Building.RequiredLifeEssenceForGeneCount(SelectedGeneSampleEntries().Count);
    }

    private float CurrentGeneCultivationCost()
    {
        if (!geneCultivationPickerMode)
        {
            return 0f;
        }
        float cost = 0f;
        List<CodexEntryRuntime> selected = SelectedGeneSampleEntries();
        for (int i = 0; i < selected.Count; i++)
        {
            cost += GeneCultivationReportFor(selected[i]).finalCost;
        }
        return cost;
    }

    private int CurrentGeneCultivationTicks()
    {
        if (!geneCultivationPickerMode)
        {
            return 0;
        }
        int ticks = 0;
        List<CodexEntryRuntime> selected = SelectedGeneSampleEntries();
        for (int i = 0; i < selected.Count; i++)
        {
            ticks += GeneCultivationReportFor(selected[i]).finalTicks;
        }
        return Mathf.Max(0, ticks);
    }

    private GeneCultivationCostReport GeneCultivationReportFor(CodexEntryRuntime entry)
    {
        if (entry == null || entry.entryId.NullOrEmpty())
        {
            return new GeneCultivationCostReport();
        }
        cachedGeneCultivationReportsByEntryId ??= new Dictionary<string, GeneCultivationCostReport>();
        if (!cachedGeneCultivationReportsByEntryId.TryGetValue(entry.entryId, out GeneCultivationCostReport report))
        {
            report = GeneCultivationUtility.GetCultivationCostReport(entry.sourceDef as GeneDef);
            cachedGeneCultivationReportsByEntryId[entry.entryId] = report;
        }
        return report;
    }

    private string GeneCultivationTooltipFor(CodexEntryRuntime entry)
    {
        if (entry?.sourceDef is not GeneDef gene)
        {
            return string.Empty;
        }
        GeneCultivationCostReport report = GeneCultivationReportFor(entry);
        return "MEXY_GeneCultivator_CostTooltip".Translate(
            gene.LabelCap,
            report.baseCost.ToString("0.#"),
            report.neverDiscoveredPenaltyFactor.ToStringPercent(),
            report.pastSaveDiscoveryRecords,
            report.pastSaveDiscountFactor.ToStringPercent(),
            report.discoveredInThisSave ? "MEXY_GeneCultivator_Yes".Translate() : "MEXY_GeneCultivator_No".Translate(),
            report.baseTicks.ToStringTicksToPeriod(),
            report.finalCost.ToString("0.#"),
            report.finalTicks.ToStringTicksToPeriod()
        );
    }

    private bool HasGeneCultivationConflict(List<CodexEntryRuntime> selected, out GeneDef first, out GeneDef second)
    {
        first = null;
        second = null;
        if (selected == null)
        {
            return false;
        }
        for (int i = 0; i < selected.Count; i++)
        {
            GeneDef a = selected[i].sourceDef as GeneDef;
            if (a == null)
            {
                continue;
            }
            for (int j = i + 1; j < selected.Count; j++)
            {
                GeneDef b = selected[j].sourceDef as GeneDef;
                if (b != null && a.ConflictsWith(b))
                {
                    first = a;
                    second = b;
                    return true;
                }
            }
        }
        return false;
    }

    private static void DrawPanelFrame(Rect rect)
    {
        DrawAreaFrameWithCornerTrim(
            rect,
            ColorPanelFill,
            ColorPanelBorder,
            AreaBorderThickness,
            ColorCornerTrimCyan,
            AreaCornerLength,
            AreaCornerThickness
        );
    }

    /// <summary>
    /// 绘制通用区域框：常规边框 + 四角加粗包边。
    /// cornerLength / borderThickness / cornerThickness 均可按需传参调整。
    /// </summary>
    private static void DrawAreaFrameWithCornerTrim(
        Rect rect,
        Color fillColor,
        Color borderColor,
        float borderThickness,
        Color cornerColor,
        float cornerLength,
        float cornerThickness,
        bool hoverExpandable = false,
        Rect? hoverExpansionRectOverride = null
    )
    {
        if (rect.width <= 1f || rect.height <= 1f)
            return;

        bool isHover = Mouse.IsOver(rect);
        Rect hoverExpansionRect = hoverExpansionRectOverride ?? rect;
        Color effectiveBorderColor = isHover ? ColorBorderHover : borderColor;
        Color effectiveCornerColor = ColorCornerTrimFixed;
        bool canUseHoverExpansion =
            hoverExpandable
            && EnableAreaHoverExpansion
            && !suppressHoverExpansionCapture;
        bool canUseHoverSweepShader =
            isHover
            && !hoverExpandable
            && !suppressHoverExpansionCapture;
        if (canUseHoverExpansion && isHover)
            TryRegisterHoverExpansionCandidate(
                hoverExpansionRect,
                effectiveBorderColor,
                borderThickness,
                effectiveCornerColor,
                cornerLength,
                cornerThickness
            );

        if (fillColor.a > 0f)
            Widgets.DrawRectFast(rect, fillColor);

        // 该 area 正在进行悬停放大/回缩时，隐藏原始边框/包线，仅显示动画层。
        if (canUseHoverExpansion && ShouldSuppressBaseFrameForAnimatedArea(hoverExpansionRect))
            return;

        DrawRectStroke(rect, effectiveBorderColor, Mathf.Max(2f, borderThickness));
        if (canUseHoverSweepShader)
            DrawAreaHoverSweepShader(rect);

        // 包边移入边缘线内侧：视觉上“被外边框包裹”。
        if (rect.width <= 2f || rect.height <= 2f)
            return;

        float len = Mathf.Min(cornerLength, rect.width * 0.5f, rect.height * 0.5f);
        float thick = Mathf.Max(1f, cornerThickness);
        float stemLen = Mathf.Max(0f, len - thick); // 避开交叉区域，防止叠色发亮
        float xMin = rect.x;
        float yMin = rect.y;
        float xMax = rect.xMax;
        float yMax = rect.yMax;

        // Top-left
        Widgets.DrawRectFast(new Rect(xMin, yMin, len, thick), effectiveCornerColor);
        if (stemLen > 0f)
            Widgets.DrawRectFast(new Rect(xMin, yMin + thick, thick, stemLen), effectiveCornerColor);
        // Top-right
        Widgets.DrawRectFast(new Rect(xMax - len, yMin, len, thick), effectiveCornerColor);
        if (stemLen > 0f)
            Widgets.DrawRectFast(new Rect(xMax - thick, yMin + thick, thick, stemLen), effectiveCornerColor);
        // Bottom-left
        Widgets.DrawRectFast(new Rect(xMin, yMax - thick, len, thick), effectiveCornerColor);
        if (stemLen > 0f)
            Widgets.DrawRectFast(new Rect(xMin, yMax - len, thick, stemLen), effectiveCornerColor);
        // Bottom-right
        Widgets.DrawRectFast(new Rect(xMax - len, yMax - thick, len, thick), effectiveCornerColor);
        if (stemLen > 0f)
            Widgets.DrawRectFast(new Rect(xMax - thick, yMax - len, thick, stemLen), effectiveCornerColor);
    }

    private static void ResetHoverExpansionCandidate()
    {
        hoverExpansionCandidateValid = false;
        hoverExpansionCandidateArea = float.MaxValue;
    }

    private static void ResetHoverExpansionAnimationState()
    {
        hoverExpansionAnimStatesByKey.Clear();
        hoverExpansionAnimKeysToRemove.Clear();
    }

    private static bool IsSameRect(Rect a, Rect b)
    {
        const float eps = 0.2f;
        return Mathf.Abs(a.x - b.x) <= eps
            && Mathf.Abs(a.y - b.y) <= eps
            && Mathf.Abs(a.width - b.width) <= eps
            && Mathf.Abs(a.height - b.height) <= eps;
    }

    private static int GetAreaAnimKey(Rect rect)
    {
        int x = Mathf.RoundToInt(rect.x * 10f);
        int y = Mathf.RoundToInt(rect.y * 10f);
        int w = Mathf.RoundToInt(rect.width * 10f);
        int h = Mathf.RoundToInt(rect.height * 10f);
        unchecked
        {
            int hash = 17;
            hash = hash * 31 + x;
            hash = hash * 31 + y;
            hash = hash * 31 + w;
            hash = hash * 31 + h;
            return hash;
        }
    }

    private static float EvaluateHoverExpansionScale(HoverExpansionAnimState state, float now)
    {
        if (state.duration <= 0f)
        {
            state.currentScale = state.targetScale;
            return state.currentScale;
        }

        float t = Mathf.Clamp01((now - state.startTime) / state.duration);
        float eased = t * t * (3f - 2f * t); // SmoothStep
        state.currentScale = Mathf.Lerp(state.startScale, state.targetScale, eased);
        return state.currentScale;
    }

    private static void SetHoverExpansionScaleTarget(HoverExpansionAnimState state, float targetScale, float durationSeconds, float now)
    {
        float clampedTarget = Mathf.Max(1f, targetScale);
        float clampedDuration = Mathf.Max(0f, durationSeconds);
        float current = EvaluateHoverExpansionScale(state, now);
        if (
            Mathf.Approximately(clampedTarget, state.targetScale)
            && Mathf.Approximately(clampedDuration, state.duration)
        )
            return;

        state.startScale = current;
        state.targetScale = clampedTarget;
        state.startTime = now;
        state.duration = clampedDuration;
        if (clampedDuration <= 0f)
            state.currentScale = clampedTarget;
    }

    private static bool ShouldSuppressBaseFrameForAnimatedArea(Rect rect)
    {
        if (!EnableAreaHoverExpansion || hoverExpansionAnimStatesByKey.Count == 0)
            return false;
        float now = Time.realtimeSinceStartup;
        foreach (HoverExpansionAnimState state in hoverExpansionAnimStatesByKey.Values)
        {
            if (!IsSameRect(rect, state.sourceRect))
                continue;
            float scale = EvaluateHoverExpansionScale(state, now);
            if (state.targetScale > 1.0001f || scale > 1.0001f)
                return true;
        }
        return false;
    }

    private static void UpdateHoverExpansionAnimationStates(float now)
    {
        int activeKey = int.MinValue;
        if (hoverExpansionCandidateValid)
        {
            activeKey = GetAreaAnimKey(hoverExpansionCandidateRect);
            if (!hoverExpansionAnimStatesByKey.TryGetValue(activeKey, out HoverExpansionAnimState activeState))
            {
                activeState = new HoverExpansionAnimState();
                hoverExpansionAnimStatesByKey[activeKey] = activeState;
            }

            activeState.sourceRect = hoverExpansionCandidateRect;
            activeState.borderColor = hoverExpansionCandidateBorderColor;
            activeState.borderThickness = hoverExpansionCandidateBorderThickness;
            activeState.cornerColor = hoverExpansionCandidateCornerColor;
            activeState.cornerLength = hoverExpansionCandidateCornerLength;
            activeState.cornerThickness = hoverExpansionCandidateCornerThickness;
        }

        hoverExpansionAnimKeysToRemove.Clear();
        foreach (KeyValuePair<int, HoverExpansionAnimState> pair in hoverExpansionAnimStatesByKey)
        {
            bool isActive = hoverExpansionCandidateValid && pair.Key == activeKey;
            HoverExpansionAnimState state = pair.Value;
            float targetScale = isActive ? Mathf.Max(1f, AreaHoverExpansionScale) : 1f;
            float duration = isActive ? AreaHoverExpandDurationSeconds : AreaHoverShrinkDurationSeconds;
            if (!EnableAreaHoverExpansionAnimation)
                duration = 0f;
            SetHoverExpansionScaleTarget(state, targetScale, duration, now);
            float scale = EvaluateHoverExpansionScale(state, now);
            if (!isActive && state.targetScale <= 1.0001f && scale <= 1.0001f)
                hoverExpansionAnimKeysToRemove.Add(pair.Key);
        }

        for (int i = 0; i < hoverExpansionAnimKeysToRemove.Count; i++)
            hoverExpansionAnimStatesByKey.Remove(hoverExpansionAnimKeysToRemove[i]);
    }

    private static void TryRegisterHoverExpansionCandidate(
        Rect rect,
        Color borderColor,
        float borderThickness,
        Color cornerColor,
        float cornerLength,
        float cornerThickness
    )
    {
        float area = rect.width * rect.height;
        if (area <= 1f)
            return;
        if (hoverExpansionCandidateValid && area >= hoverExpansionCandidateArea)
            return;

        hoverExpansionCandidateValid = true;
        hoverExpansionCandidateRect = rect;
        hoverExpansionCandidateArea = area;
        hoverExpansionCandidateBorderColor = borderColor;
        hoverExpansionCandidateBorderThickness = borderThickness;
        hoverExpansionCandidateCornerColor = cornerColor;
        hoverExpansionCandidateCornerLength = cornerLength;
        hoverExpansionCandidateCornerThickness = cornerThickness;
    }

    private static void DrawHoverExpansionOverlay()
    {
        if (!EnableAreaHoverExpansion)
            return;

        float now = Time.realtimeSinceStartup;
        UpdateHoverExpansionAnimationStates(now);
        if (hoverExpansionAnimStatesByKey.Count == 0)
            return;

        suppressHoverExpansionCapture = true;
        foreach (HoverExpansionAnimState state in hoverExpansionAnimStatesByKey.Values)
        {
            float animatedScale = EvaluateHoverExpansionScale(state, now);
            if (state.targetScale <= 1.0001f && animatedScale <= 1.0001f)
                continue;

            Rect sourceRect = state.sourceRect;
            float expandedWidth = sourceRect.width * animatedScale;
            float expandedHeight = sourceRect.height * animatedScale;
            Rect expandedRect = new Rect(
                sourceRect.center.x - expandedWidth * 0.5f,
                sourceRect.center.y - expandedHeight * 0.5f,
                expandedWidth,
                expandedHeight
            );

            DrawAreaFrameWithCornerTrim(
                expandedRect,
                Color.clear, // 仅扩展边线与包线，避免重复叠加填充导致发暗
                state.borderColor,
                state.borderThickness,
                state.cornerColor,
                state.cornerLength * animatedScale,
                state.cornerThickness
            );
        }
        suppressHoverExpansionCapture = false;
    }

    private static void DrawRectStroke(Rect rect, Color color, float thickness)
    {
        float t = Mathf.Max(1f, thickness);
        Widgets.DrawRectFast(new Rect(rect.x, rect.y, rect.width, t), color);
        Widgets.DrawRectFast(new Rect(rect.x, rect.yMax - t, rect.width, t), color);
        Widgets.DrawRectFast(new Rect(rect.x, rect.y, t, rect.height), color);
        Widgets.DrawRectFast(new Rect(rect.xMax - t, rect.y, t, rect.height), color);
    }

    private static void DrawStyledVerticalScrollbar(Rect scrollRect, float scrollY, float contentHeight)
    {
        if (scrollRect.height <= 2f)
            return;

        // 先用不透明遮罩盖住原生 scrollbar（保留逻辑，仅隐藏视觉）
        const float nativeCoverWidth = 18f;
        Rect nativeCoverRect = new Rect(scrollRect.xMax - nativeCoverWidth, scrollRect.y, nativeCoverWidth, scrollRect.height);
        Widgets.DrawRectFast(nativeCoverRect, ColorScrollNativeMask);

        const float barWidth = 10f;
        Rect barRect = new Rect(scrollRect.xMax - barWidth - 4f, scrollRect.y + 1f, barWidth, scrollRect.height - 2f);
        Widgets.DrawRectFast(barRect, ColorScrollTrackFill);
        DrawRectStroke(barRect, ColorPanelBorder, 2f);

        if (contentHeight <= scrollRect.height + 0.01f)
            return;

        float maxScroll = Mathf.Max(0f, contentHeight - scrollRect.height);
        float normalized = maxScroll > 0f ? Mathf.Clamp01(scrollY / maxScroll) : 0f;
        float thumbH = Mathf.Clamp(scrollRect.height / contentHeight * barRect.height, 18f, barRect.height);
        float thumbY = Mathf.Lerp(barRect.y, barRect.yMax - thumbH, normalized);
        Rect thumbRect = new Rect(barRect.x + 1f, thumbY, barRect.width - 2f, thumbH);

        Widgets.DrawRectFast(thumbRect, ColorScrollThumbFill);
        DrawRectStroke(thumbRect, ColorHeaderAccent, 2f);
    }

    private bool DrawToolbarButton(Rect rect, string label, bool selected)
    {
        Color prev = GUI.color;
        DrawAreaFrameWithCornerTrim(
            rect,
            selected ? ColorSelectedAreaFill : ColorToolbarFill,
            ColorPanelBorder,
            AreaBorderThickness,
            ColorCornerTrimCyan,
            10f,
            2f,
            hoverExpandable: true
        );
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.MiddleCenter;
        Widgets.Label(rect, label);
        Text.Anchor = TextAnchor.UpperLeft;
        GUI.color = prev;
        return Widgets.ButtonInvisible(rect);
    }

    private List<CodexEntryRuntime> GetDisplayEntriesForGrid()
    {
        List<CodexEntryRuntime> source = cachedEntriesForCategory ?? new List<CodexEntryRuntime>();
        IEnumerable<CodexEntryRuntime> query = source;
        if (!geneSamplePickerMode && onlyShowUnlocked)
            query = query.Where(CachedUnlockedForDisplay);
        if (!geneSamplePickerMode && onlyShowFavorites)
            query = query.Where(CachedFavorite);

        switch (selectedSortMode)
        {
            case CodexSortMode.LabelDesc:
                query = query.OrderByDescending(e => e?.label ?? string.Empty, StringComparer.OrdinalIgnoreCase);
                break;
            case CodexSortMode.DiscoveryDesc:
                query = query
                    .OrderByDescending(GetDiscoveryCount)
                    .ThenBy(e => e?.label ?? string.Empty, StringComparer.OrdinalIgnoreCase);
                break;
            case CodexSortMode.FavoriteDesc:
                query = query
                    .OrderByDescending(CachedFavorite)
                    .ThenBy(e => e?.label ?? string.Empty, StringComparer.OrdinalIgnoreCase);
                break;
            default:
                query = query.OrderBy(e => e?.label ?? string.Empty, StringComparer.OrdinalIgnoreCase);
                break;
        }

        return query.ToList();
    }

    private int GetDiscoveryCount(CodexEntryRuntime entry)
    {
        if (entry == null || entry.entryId.NullOrEmpty())
            return 0;
        int global = GetGlobalDiscoveryRecordsUncached(entry.entryId)?.Count ?? 0;
        int local = CachedUnlockedInSave(entry) ? 1 : 0;
        return global + local;
    }

    private void DrawCategoryTree(Rect rect)
    {
        List<CodexEntryCategoryDef> mainCats =
            cachedMainCategories ?? new List<CodexEntryCategoryDef>();

        // 树形高度：每个主分类一行，若该主分类被选中则在其下紧接着 (1 + 子类数) 行
        float contentHeight = 0f;
        for (int i = 0; i < mainCats.Count; i++)
        {
            contentHeight += CategoryRowHeight;
            if (mainCats[i] == selectedMainCategory)
            {
                List<CodexEntryCategoryDef> subs = CodexUIUtility.GetSubCategories(mainCats[i]);
                contentHeight += (1 + subs.Count) * CategoryRowHeight; // 全部 + 子类
            }
        }
        contentHeight = Mathf.Max(contentHeight, rect.height);

        float listWidth = rect.width - ScrollbarWidth;
        Rect viewRect = new Rect(0f, 0f, listWidth, contentHeight);
        Widgets.BeginScrollView(rect, ref scrollPosCategory, viewRect);

        var listing = new Listing_Standard();
        listing.Begin(new Rect(0f, 0f, listWidth, contentHeight));

        for (int i = 0; i < mainCats.Count; i++)
        {
            CodexEntryCategoryDef cat = mainCats[i];
            bool selected = cat == selectedMainCategory;
            Rect rowRect = listing.GetRect(CategoryRowHeight);
            if (Widgets.ButtonInvisible(rowRect))
            {
                if (cat == selectedMainCategory)
                {
                    selectedMainCategory = null;
                    selectedSubCategory = null;
                    selectedEntry = null;
                }
                else
                {
                    selectedMainCategory = cat;
                    selectedSubCategory = null;
                }
                RefreshCachedEntriesForCategory();
                RefreshDetailCachesForSelectedEntry();
            }
            Rect labelRect = new Rect(
                rowRect.x + CategoryLeftMargin,
                rowRect.y,
                rowRect.width - CategoryLeftMargin,
                rowRect.height
            );
            GUI.color = selected ? ColorCategorySelected : ColorCategoryUnselected;
            Widgets.Label(labelRect, CategoryIconMain + cat.label);
            GUI.color = Color.white;

            // 分枝树：当前主分类被选中时，在其下立即绘制其子分类（全部 + 各子类）
            if (selected)
            {
                List<CodexEntryCategoryDef> subCats = CodexUIUtility.GetSubCategories(cat);
                if (subCats.Count > 0)
                {
                    listing.Indent(CategoryIndent);
                    bool allSelected = selectedSubCategory == null;
                    Rect rowAll = listing.GetRect(CategoryRowHeight);
                    if (Widgets.ButtonInvisible(rowAll))
                    {
                        selectedSubCategory = null;
                        RefreshCachedEntriesForCategory();
                    }
                    Rect labelAllRect = new Rect(
                        rowAll.x + CategoryLeftMargin,
                        rowAll.y,
                        rowAll.width - CategoryLeftMargin,
                        rowAll.height
                    );
                    GUI.color = allSelected ? ColorCategorySelected : ColorCategoryUnselected;
                    Widgets.Label(labelAllRect, CategoryIconAll + "MEXY_Codex_All".Translate());
                    GUI.color = Color.white;

                    for (int j = 0; j < subCats.Count; j++)
                    {
                        CodexEntryCategoryDef sub = subCats[j];
                        bool subSelected = sub == selectedSubCategory;
                        Rect rowSub = listing.GetRect(CategoryRowHeight);
                        if (Widgets.ButtonInvisible(rowSub))
                        {
                            selectedSubCategory = sub;
                            RefreshCachedEntriesForCategory();
                        }
                        Rect labelSubRect = new Rect(
                            rowSub.x + CategoryLeftMargin,
                            rowSub.y,
                            rowSub.width - CategoryLeftMargin,
                            rowSub.height
                        );
                        GUI.color = subSelected ? ColorCategorySelected : ColorCategoryUnselected;
                        Widgets.Label(labelSubRect, CategoryIconSub + sub.label);
                        GUI.color = Color.white;
                    }
                    listing.Outdent(CategoryIndent);
                }
            }
        }

        listing.End();
        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(rect, scrollPosCategory.y, contentHeight);
    }

    private void DrawEntryGrid(Rect rect, int gridColumns, List<CodexEntryRuntime> entries)
    {
        if (entries == null)
            entries = new List<CodexEntryRuntime>();
        gridColumns = Mathf.Max(1, gridColumns);
        float gridWidth = gridColumns * EntryCellWidth;
        int rows = entries.Count == 0 ? 0 : (entries.Count + gridColumns - 1) / gridColumns;
        float viewHeight = rows * EntryCellHeight;
        Rect viewRect = new Rect(0f, 0f, gridWidth, Mathf.Max(viewHeight, rect.height));

        Widgets.BeginScrollView(rect, ref scrollPosGrid, viewRect);

        for (int i = 0; i < entries.Count; i++)
        {
            int row = i / gridColumns;
            int col = i % gridColumns;
            float x = col * EntryCellWidth;
            float y = row * EntryCellHeight;
            Rect cell = new Rect(x, y, EntryCellWidth, EntryCellHeight);
            if (cell.yMax < scrollPosGrid.y || cell.y > scrollPosGrid.y + rect.height)
            {
                continue;
            }

            CodexEntryRuntime entry = entries[i];
            bool unlockedForDisplay = CachedUnlockedForDisplay(entry);
            bool unlockedInSave = CachedUnlockedInSave(entry);
            bool favorited = CachedFavorite(entry);

            Event currentEvent = Event.current;
            if (currentEvent != null && currentEvent.type == EventType.MouseDown && cell.Contains(currentEvent.mousePosition))
            {
                if (currentEvent.button == 0)
                {
                    SetSelectedEntry(entry);
                    if (geneSamplePickerMode && entry != null && !entry.entryId.NullOrEmpty())
                    {
                        geneSampleSelectedEntryIds ??= new HashSet<string>();
                        if (geneSampleSelectedEntryIds.Contains(entry.entryId))
                        {
                            geneSampleSelectedEntryIds.Remove(entry.entryId);
                        }
                        else if (geneCultivationPickerMode && entry.sourceDef is GeneDef candidate)
                        {
                            List<GeneDef> selectedGenes = SelectedGeneSampleEntries()
                                .Select(e => e.sourceDef as GeneDef)
                                .Where(gene => gene != null)
                                .ToList();
                            if (GeneCultivationUtility.CanSelectGeneForCultivation(candidate, selectedGenes, out GeneDef conflictingGene))
                            {
                                geneSampleSelectedEntryIds.Add(entry.entryId);
                            }
                            else
                            {
                                Messages.Message(
                                    "MEXY_GeneCultivator_Conflict".Translate(candidate.LabelCap, conflictingGene.LabelCap),
                                    MessageTypeDefOf.RejectInput,
                                    false
                                );
                            }
                        }
                        else
                        {
                            geneSampleSelectedEntryIds.Add(entry.entryId);
                        }
                    }
                    currentEvent.Use();
                }
                else if (currentEvent.button == 1)
                {
                    ToggleFavorite(entry);
                    currentEvent.Use();
                }
            }

            Rect cardRect = cell.ContractedBy(2f);
            bool selectedForSample = geneSamplePickerMode
                && entry != null
                && geneSampleSelectedEntryIds != null
                && geneSampleSelectedEntryIds.Contains(entry.entryId);
            Color cardFill = geneSamplePickerMode
                ? selectedForSample ? ColorSelectedAreaFill : ColorPanelFill
                : selectedEntry == entry ? ColorSelectedAreaFill : ColorPanelFill;
            DrawAreaFrameWithCornerTrim(
                cardRect,
                cardFill,
                ColorPanelBorder,
                AreaBorderThickness,
                ColorCornerTrimCyan,
                8f,
                2f,
                hoverExpandable: true,
                hoverExpansionRectOverride: new Rect(
                    rect.x + cardRect.x - scrollPosGrid.x,
                    rect.y + cardRect.y - scrollPosGrid.y,
                    cardRect.width,
                    cardRect.height
                )
            );

            Rect iconRect = new Rect(
                cell.x + (EntryCellWidth - EntryIconSize) * 0.5f,
                cell.y + 7f,
                EntryIconSize,
                EntryIconSize
            );
            CodexUIUtility.DrawEntryIcon(iconRect, entry, unlockedForDisplay);

            Rect labelRect = new Rect(
                cell.x,
                cell.y + EntryIconSize + 4f,
                cell.width,
                EntryLabelHeight
            );
            bool prevWrap = Text.WordWrap;
            GameFont prevFont = Text.Font;
            Text.WordWrap = true;
            Text.Font = GameFont.Tiny;
            GUI.color = unlockedForDisplay ? Color.white : Color.gray;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(labelRect, entry?.label ?? "MEXY_Codex_UnknownEntryLabel".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            Text.WordWrap = prevWrap;
            Text.Font = prevFont;

            if (entry?.sourceDef is GeneDef geneDef)
            {
                if (geneCultivationPickerMode)
                {
                    TooltipHandler.TipRegion(
                        new Rect(cell.x, cell.y, cell.width, cell.height),
                        GeneCultivationTooltipFor(entry)
                    );
                }

                float statIconSize = 16f;
                float statWidth = 42f;
                float statY = cell.yMax - statIconSize - 8f;
                Color statColor = unlockedForDisplay ? Color.white : Color.gray;
                GameFont statPrevFont = Text.Font;
                TextAnchor statPrevAnchor = Text.Anchor;
                bool statPrevWrap = Text.WordWrap;
                Color statPrevColor = GUI.color;

                Text.Font = GameFont.Tiny;
                Text.WordWrap = false;
                GUI.color = statColor;

                Rect complexityIconRect = new Rect(cell.x + 6f, statY, statIconSize, statIconSize);
                GUI.DrawTexture(complexityIconRect, GeneUtility.GCXTex.Texture, ScaleMode.ScaleToFit);
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.LabelFit(
                    new Rect(complexityIconRect.xMax + 2f, statY - 1f, statWidth - statIconSize - 2f, statIconSize + 2f),
                    geneDef.biostatCpx.ToString()
                );

                Rect metabolismIconRect = new Rect(cell.xMax - statWidth - 6f, statY, statIconSize, statIconSize);
                GUI.DrawTexture(metabolismIconRect, GeneUtility.METTex.Texture, ScaleMode.ScaleToFit);
                Widgets.LabelFit(
                    new Rect(metabolismIconRect.xMax + 2f, statY - 1f, statWidth - statIconSize - 2f, statIconSize + 2f),
                    geneDef.biostatMet.ToStringWithSign()
                );

                GUI.color = statPrevColor;
                Text.Anchor = statPrevAnchor;
                Text.WordWrap = statPrevWrap;
                Text.Font = statPrevFont;
            }

            if (unlockedInSave)
            {
                Rect checkRect = new Rect(
                    cell.x + CheckMarkInset,
                    cell.y + CheckMarkInset,
                    CheckMarkSize,
                    CheckMarkSize
                );
                GameFont font = Text.Font;
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = new Color(0.2f, 0.8f, 0.2f); // 绿色勾
                Widgets.Label(checkRect, "✓");
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = font;
            }

            if (favorited)
            {
                Rect favoriteRect = new Rect(
                    cell.xMax - CheckMarkInset - CheckMarkSize,
                    cell.y + CheckMarkInset,
                    CheckMarkSize,
                    CheckMarkSize
                );
                GameFont font = Text.Font;
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = ColorHeaderAccent;
                Widgets.Label(favoriteRect, "\u2605");
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = font;
            }

            if (selectedForSample)
            {
                Rect sampleRect = new Rect(
                    cell.xMax - CheckMarkInset - CheckMarkSize,
                    cell.yMax - CheckMarkInset - CheckMarkSize,
                    CheckMarkSize,
                    CheckMarkSize
                );
                GameFont font = Text.Font;
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = ColorHeaderAccent;
                Widgets.Label(sampleRect, "+");
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = font;
            }
        }

        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(rect, scrollPosGrid.y, Mathf.Max(viewHeight, rect.height));
    }

    /// <summary>中间区域顶部：横向「默认」「记录」按钮 + 过滤/排序工具条 + 信息摘要。</summary>
    private void DrawMiddleTopButtonsAndFilter(Rect rect, int totalEntries, int visibleEntries)
    {
        float btnHeight = MiddleTopButtonsHeight;
        float btnWidth = (rect.width - TabGap) * 0.5f;
        Rect rectBtns = new Rect(rect.x, rect.y, rect.width, btnHeight);
        Rect btnDefault = new Rect(rectBtns.x, rectBtns.y, btnWidth, rectBtns.height);
        Rect btnRecords = new Rect(rectBtns.x + btnWidth + TabGap, rectBtns.y, btnWidth, rectBtns.height);

        if (DrawToolbarButton(btnDefault, "MEXY_Codex_TabDefault".Translate(), selectedDetailTab == 0))
            selectedDetailTab = 0;
        if (DrawToolbarButton(btnRecords, "MEXY_Codex_TabRecords".Translate(), selectedDetailTab == 1))
            selectedDetailTab = 1;

        Rect filterRect = new Rect(rect.x, rect.y + btnHeight + RegionGap, rect.width, ToolbarButtonHeight);
        Rect toggleRect = new Rect(filterRect.x, filterRect.y, 156f, ToolbarButtonHeight);
        if (DrawToolbarButton(
            toggleRect,
            onlyShowUnlocked ? "MEXY_Codex_FilterUnlockedOn".Translate() : "MEXY_Codex_FilterUnlockedOff".Translate(),
            onlyShowUnlocked
        ))
        {
            onlyShowUnlocked = !onlyShowUnlocked;
            scrollPosGrid = Vector2.zero;
        }

        Rect favoriteFilterRect = new Rect(toggleRect.xMax + TabGap, filterRect.y, 116f, ToolbarButtonHeight);
        if (DrawToolbarButton(
            favoriteFilterRect,
            onlyShowFavorites ? "MEXY_Codex_FilterFavoriteOn".Translate() : "MEXY_Codex_FilterFavoriteOff".Translate(),
            onlyShowFavorites
        ))
        {
            onlyShowFavorites = !onlyShowFavorites;
            scrollPosGrid = Vector2.zero;
        }

        Rect sortRect = new Rect(filterRect.xMax - ToolbarButtonWidth, filterRect.y, ToolbarButtonWidth, ToolbarButtonHeight);
        string sortLabel;
        switch (selectedSortMode)
        {
            case CodexSortMode.LabelDesc:
                sortLabel = "MEXY_Codex_SortLabelDesc".Translate();
                break;
            case CodexSortMode.DiscoveryDesc:
                sortLabel = "MEXY_Codex_SortDiscovery".Translate();
                break;
            case CodexSortMode.FavoriteDesc:
                sortLabel = "MEXY_Codex_SortFavorite".Translate();
                break;
            default:
                sortLabel = "MEXY_Codex_SortLabelAsc".Translate();
                break;
        }
        if (DrawToolbarButton(sortRect, sortLabel, false))
        {
            switch (selectedSortMode)
            {
                case CodexSortMode.LabelAsc:
                    selectedSortMode = CodexSortMode.LabelDesc;
                    break;
                case CodexSortMode.LabelDesc:
                    selectedSortMode = CodexSortMode.DiscoveryDesc;
                    break;
                case CodexSortMode.DiscoveryDesc:
                    selectedSortMode = CodexSortMode.FavoriteDesc;
                    break;
                default:
                    selectedSortMode = CodexSortMode.LabelAsc;
                    break;
            }
            scrollPosGrid = Vector2.zero;
        }

        Rect infoRect = new Rect(rect.x, filterRect.yMax + RegionGap, rect.width, MiddleFilterAreaHeight - ToolbarButtonHeight - RegionGap);
        DrawPanelFrame(infoRect);
        string summary;
        if (selectedDetailTab == 1)
        {
            int globalUnlockedEntries = GetGlobalUnlockedEntryCountForCurrentCategory();
            string globalUnlockedPercent = totalEntries > 0
                ? (globalUnlockedEntries * 100f / totalEntries).ToString("0.#") + "%"
                : "0%";
            summary = "MEXY_Codex_FilterRecordsInfo".Translate(globalUnlockedEntries, totalEntries, globalUnlockedPercent);
        }
        else
        {
            summary = "MEXY_Codex_FilterDefaultInfo".Translate();
        }
        string visibleSummary = "MEXY_Codex_FilterVisibleInfo".Translate(visibleEntries, totalEntries);
        Widgets.Label(infoRect.ContractedBy(6f), summary + "\n" + visibleSummary);
    }

    private int GetGlobalUnlockedEntryCountForCurrentCategory()
    {
        if (cachedEntriesForCategory == null)
            return 0;
        int count = 0;
        for (int i = 0; i < cachedEntriesForCategory.Count; i++)
        {
            string id = cachedEntriesForCategory[i]?.entryId;
            if (id.NullOrEmpty())
                continue;
            var list = GetGlobalDiscoveryRecordsUncached(id);
            if (list != null && list.Count > 0)
                count++;
        }
        return count;
    }

    /// <summary>中栏右侧子区域：根据顶部tab显示记录或默认说明，便于后续拓展更多检查页。</summary>
    private void DrawMiddleTabDetailPanel(Rect rect)
    {
        if (selectedDetailTab == 1)
        {
            DrawGlobalDiscoveryRecords(rect, cachedGlobalRecordsForSelected);
            return;
        }

        Rect bodyRect = rect;
        DrawPanelFrame(bodyRect);
        CodexEntryCategoryDef rootCategory = selectedEntry?.category?.parentCategory ?? selectedEntry?.category;
        if (selectedEntry?.sourceDef is ThingDef animalDef
            && animalDef.race != null
            && rootCategory?.defName == CodexEntryRuntimeBuilder.Category_Animals)
        {
            DrawAnimalDefaultInfoPanel(bodyRect.ContractedBy(6f), selectedEntry);
            return;
        }
        if (selectedEntry?.sourceDef is GeneDef)
        {
            DrawGeneDefaultInfoPanel(bodyRect.ContractedBy(6f), selectedEntry);
            return;
        }

        string hint = selectedEntry == null
            ? "MEXY_Codex_SelectEntryHint".Translate()
            : "MEXY_Codex_FilterDefaultInfo".Translate();
        if (selectedEntry != null && Current.Game != null && cachedCodexManager != null)
        {
            string localStatus = CachedUnlockedInSave(selectedEntry)
                ? "MEXY_Codex_LocalUnlockedStatus".Translate()
                : "MEXY_Codex_LocalLockedStatus".Translate();
            hint = localStatus + "\n" + hint;
        }
        Widgets.Label(bodyRect.ContractedBy(6f), hint);
    }

    private void DrawAnimalDefaultInfoPanel(Rect rect, CodexEntryRuntime entry)
    {
        ThingDef animalDef = entry?.sourceDef as ThingDef;
        if (animalDef?.race == null)
        {
            Widgets.Label(rect, "MEXY_Codex_FilterDefaultInfo".Translate());
            return;
        }

        List<string> tags = new List<string>();
        HashSet<string> seenTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (entry.subCategories != null)
        {
            for (int i = 0; i < entry.subCategories.Count; i++)
            {
                string label = entry.subCategories[i]?.label;
                if (!label.NullOrEmpty() && seenTags.Add(label))
                    tags.Add(label);
            }
        }
        if (animalDef.tradeTags != null)
        {
            for (int i = 0; i < animalDef.tradeTags.Count; i++)
            {
                string tag = animalDef.tradeTags[i];
                if (!tag.NullOrEmpty() && seenTags.Add(tag))
                    tags.Add(tag);
            }
        }

        string tagText = tags.Count > 0 ? string.Join(" / ", tags) : "MEXY_Codex_AnimalNoTags".Translate();
        string header = "MEXY_Codex_AnimalNameTags".Translate(entry.label ?? animalDef.LabelCap.ToString(), tagText);
        string intro = entry.description;
        if (intro.NullOrEmpty())
            intro = entry.shortDescription;
        if (intro.NullOrEmpty())
            intro = "MEXY_Codex_NoDescription".Translate();

        string unavailable = "MEXY_Codex_AnimalNoMeatAmount".Translate();
        string dailyNutritionConsumed = animalDef.race.baseHungerRate > 0f
            ? animalDef.race.baseHungerRate.ToString("0.##")
            : unavailable;
        string adultGrowthTime = unavailable;
        string adultMeat = unavailable;
        string adultLeather = unavailable;
        string adultDailyMeatNutrition = unavailable;
        string adultDailyNutritionLoss = unavailable;
        List<string> productRows = new List<string>();
        List<LifeStageAge> stages = animalDef.race.lifeStageAges;
        float daysToAdult = 0f;
        if (stages != null && stages.Count > 1)
        {
            daysToAdult = stages[stages.Count - 1].minAge * 60f;
            if (daysToAdult > 0f)
                adultGrowthTime = "MEXY_Codex_AnimalDays".Translate(daysToAdult.ToString("0.#"));
        }

        if (animalDef.race.hasMeat)
        {
            float adultAmount = animalDef.GetStatValueAbstract(StatDefOf.MeatAmount);
            float meatNutritionPerUnit = animalDef.race.meatDef?.GetStatValueAbstract(StatDefOf.Nutrition) ?? 0f;
            if (adultAmount > 0f && meatNutritionPerUnit > 0f)
            {
                float adultNutrition = adultAmount * meatNutritionPerUnit;
                adultMeat = adultAmount.ToString("0.#") + " (" + adultNutrition.ToString("0.##") + ")";
                if (daysToAdult > 0f)
                {
                    float adultDailyNutrition = adultNutrition / daysToAdult;
                    adultDailyMeatNutrition = adultDailyNutrition.ToString("0.##");
                    adultDailyNutritionLoss = (animalDef.race.baseHungerRate - adultDailyNutrition).ToString("0.##");
                }
            }
        }
        float leatherAmount = animalDef.GetStatValueAbstract(StatDefOf.LeatherAmount);
        if (leatherAmount > 0f)
            adultLeather = leatherAmount.ToString("0.#");

        if (animalDef.comps != null)
        {
            for (int i = 0; i < animalDef.comps.Count; i++)
            {
                CompProperties comp = animalDef.comps[i];
                if (comp is CompProperties_Milkable milkable && milkable.milkAmount > 0 && milkable.milkIntervalDays > 0)
                {
                    string product = milkable.milkDef?.LabelCap.ToString() ?? "MEXY_Codex_NoDescription".Translate();
                    float nutrition = milkable.milkDef?.GetStatValueAbstract(StatDefOf.Nutrition) ?? 0f;
                    string amount = milkable.milkAmount.ToString();
                    if (nutrition > 0f)
                        amount += " (" + (milkable.milkAmount * nutrition).ToString("0.##") + ")";
                    string perDay = ((float)milkable.milkAmount / milkable.milkIntervalDays).ToString("0.##");
                    if (nutrition > 0f)
                        perDay += " (" + (milkable.milkAmount * nutrition / milkable.milkIntervalDays).ToString("0.##") + ")";
                    productRows.Add("MEXY_Codex_AnimalProductName".Translate(product));
                    productRows.Add("MEXY_Codex_AnimalProductAmount".Translate(amount));
                    productRows.Add("MEXY_Codex_AnimalProductFrequency".Translate("MEXY_Codex_AnimalProductEveryDays".Translate(milkable.milkIntervalDays.ToString("0.#"))));
                    productRows.Add("MEXY_Codex_AnimalProductAverageDaily".Translate(perDay));
                }
                else if (comp is CompProperties_Shearable shearable && shearable.woolAmount > 0 && shearable.shearIntervalDays > 0)
                {
                    string product = shearable.woolDef?.LabelCap.ToString() ?? "MEXY_Codex_NoDescription".Translate();
                    float nutrition = shearable.woolDef?.GetStatValueAbstract(StatDefOf.Nutrition) ?? 0f;
                    string amount = shearable.woolAmount.ToString();
                    if (nutrition > 0f)
                        amount += " (" + (shearable.woolAmount * nutrition).ToString("0.##") + ")";
                    string perDay = ((float)shearable.woolAmount / shearable.shearIntervalDays).ToString("0.##");
                    if (nutrition > 0f)
                        perDay += " (" + (shearable.woolAmount * nutrition / shearable.shearIntervalDays).ToString("0.##") + ")";
                    productRows.Add("MEXY_Codex_AnimalProductName".Translate(product));
                    productRows.Add("MEXY_Codex_AnimalProductAmount".Translate(amount));
                    productRows.Add("MEXY_Codex_AnimalProductFrequency".Translate("MEXY_Codex_AnimalProductEveryDays".Translate(shearable.shearIntervalDays.ToString("0.#"))));
                    productRows.Add("MEXY_Codex_AnimalProductAverageDaily".Translate(perDay));
                }
                else if (comp is CompProperties_EggLayer eggLayer && eggLayer.eggLayIntervalDays > 0f)
                {
                    ThingDef eggDef = eggLayer.eggUnfertilizedDef ?? eggLayer.eggFertilizedDef;
                    string product = eggDef?.LabelCap.ToString() ?? "MEXY_Codex_NoDescription".Translate();
                    float nutrition = eggDef?.GetStatValueAbstract(StatDefOf.Nutrition) ?? 0f;
                    string amount = eggLayer.eggCountRange.min == eggLayer.eggCountRange.max
                        ? eggLayer.eggCountRange.min.ToString()
                        : eggLayer.eggCountRange.min.ToString() + " ~ " + eggLayer.eggCountRange.max.ToString();
                    if (nutrition > 0f)
                    {
                        float minNutrition = eggLayer.eggCountRange.min * nutrition;
                        float maxNutrition = eggLayer.eggCountRange.max * nutrition;
                        amount += eggLayer.eggCountRange.min == eggLayer.eggCountRange.max
                            ? " (" + minNutrition.ToString("0.##") + ")"
                            : " (" + minNutrition.ToString("0.##") + " ~ " + maxNutrition.ToString("0.##") + ")";
                    }
                    float minPerDay = eggLayer.eggCountRange.min / eggLayer.eggLayIntervalDays;
                    float maxPerDay = eggLayer.eggCountRange.max / eggLayer.eggLayIntervalDays;
                    string perDay = Mathf.Approximately(minPerDay, maxPerDay)
                        ? minPerDay.ToString("0.##")
                        : minPerDay.ToString("0.##") + " ~ " + maxPerDay.ToString("0.##");
                    if (nutrition > 0f)
                    {
                        float minNutritionPerDay = minPerDay * nutrition;
                        float maxNutritionPerDay = maxPerDay * nutrition;
                        perDay += Mathf.Approximately(minNutritionPerDay, maxNutritionPerDay)
                            ? " (" + minNutritionPerDay.ToString("0.##") + ")"
                            : " (" + minNutritionPerDay.ToString("0.##") + " ~ " + maxNutritionPerDay.ToString("0.##") + ")";
                    }
                    productRows.Add("MEXY_Codex_AnimalProductName".Translate(product));
                    productRows.Add("MEXY_Codex_AnimalProductAmount".Translate(amount));
                    productRows.Add("MEXY_Codex_AnimalProductFrequency".Translate("MEXY_Codex_AnimalProductEveryDays".Translate(eggLayer.eggLayIntervalDays.ToString("0.##"))));
                    productRows.Add("MEXY_Codex_AnimalProductAverageDaily".Translate(perDay));
                }
            }
        }
        if (productRows.Count == 0)
            productRows.Add("MEXY_Codex_AnimalNoProducts".Translate());

        bool prevWrap = Text.WordWrap;
        GameFont prevFont = Text.Font;
        Text.WordWrap = true;
        float contentWidth = rect.width - ScrollbarWidth;
        string localStatus = null;
        if (Current.Game != null && cachedCodexManager != null)
        {
            localStatus = CachedUnlockedInSave(entry)
                ? "MEXY_Codex_LocalUnlockedStatus".Translate()
                : "MEXY_Codex_LocalLockedStatus".Translate();
        }
        float localStatusHeight = localStatus.NullOrEmpty()
            ? 0f
            : Mathf.Max(24f, Text.CalcHeight(localStatus, contentWidth));
        float headerHeight = Mathf.Max(28f, Text.CalcHeight(header, contentWidth));
        float introLabelHeight = 24f;
        float introHeight = Mathf.Max(48f, Text.CalcHeight(intro, contentWidth));
        float separatorHeight = 12f;
        float rowHeight = 26f;
        float productHeaderHeight = 24f;
        float productRowsHeight = rowHeight * productRows.Count;
        float viewHeight = localStatusHeight
            + (localStatusHeight > 0f ? BoxPadding : 0f)
            + headerHeight
            + introLabelHeight
            + introHeight
            + separatorHeight * 2f
            + productHeaderHeight
            + productRowsHeight
            + rowHeight * 6f
            + BoxPadding * 7f;
        Rect viewRect = new Rect(0f, 0f, contentWidth, Mathf.Max(viewHeight, rect.height));
        Widgets.BeginScrollView(rect, ref scrollPosDefaultDetail, viewRect);

        float y = 0f;
        Text.Font = GameFont.Small;
        if (!localStatus.NullOrEmpty())
        {
            Widgets.Label(new Rect(0f, y, contentWidth, localStatusHeight), localStatus);
            y += localStatusHeight + BoxPadding;
        }
        Widgets.Label(new Rect(0f, y, contentWidth, headerHeight), header);
        y += headerHeight + BoxPadding;

        Widgets.Label(new Rect(0f, y, contentWidth, introLabelHeight), "MEXY_Codex_AnimalIntroLabel".Translate());
        y += introLabelHeight;
        Widgets.Label(new Rect(0f, y, contentWidth, introHeight), intro);
        y += introHeight + BoxPadding;

        Color prevColor = GUI.color;
        GUI.color = ColorDividerGold;
        Widgets.DrawLineHorizontal(0f, y + separatorHeight * 0.5f, contentWidth);
        GUI.color = prevColor;
        y += separatorHeight + BoxPadding;

        Widgets.Label(new Rect(0f, y, contentWidth, rowHeight), "MEXY_Codex_AnimalDailyNutritionConsumed".Translate(dailyNutritionConsumed));
        y += rowHeight;
        Widgets.Label(new Rect(0f, y, contentWidth, rowHeight), "MEXY_Codex_AnimalGrowthTimeToAdult".Translate(adultGrowthTime));
        y += rowHeight;
        Widgets.Label(new Rect(0f, y, contentWidth, rowHeight), "MEXY_Codex_AnimalAdultMeatAmount".Translate(adultMeat));
        y += rowHeight;
        Widgets.Label(new Rect(0f, y, contentWidth, rowHeight), "MEXY_Codex_AnimalAdultLeatherAmount".Translate(adultLeather));
        y += rowHeight;
        Widgets.Label(new Rect(0f, y, contentWidth, rowHeight), "MEXY_Codex_AnimalAdultDailyMeatNutrition".Translate(adultDailyMeatNutrition));
        y += rowHeight;
        Widgets.Label(new Rect(0f, y, contentWidth, rowHeight), "MEXY_Codex_AnimalAdultDailyNutritionLoss".Translate(adultDailyNutritionLoss));
        y += rowHeight + BoxPadding;

        GUI.color = ColorDividerGold;
        Widgets.DrawLineHorizontal(0f, y + separatorHeight * 0.5f, contentWidth);
        GUI.color = prevColor;
        y += separatorHeight + BoxPadding;

        Widgets.Label(new Rect(0f, y, contentWidth, productHeaderHeight), "MEXY_Codex_AnimalProductsHeader".Translate());
        y += productHeaderHeight;
        for (int i = 0; i < productRows.Count; i++)
        {
            Widgets.Label(new Rect(0f, y, contentWidth, rowHeight), productRows[i]);
            y += rowHeight;
        }

        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(rect, scrollPosDefaultDetail.y, Mathf.Max(viewHeight, rect.height));
        Text.Font = prevFont;
        Text.WordWrap = prevWrap;
    }

    private void DrawGeneDefaultInfoPanel(Rect rect, CodexEntryRuntime entry)
    {
        GeneDef geneDef = entry?.sourceDef as GeneDef;
        if (geneDef == null)
        {
            Widgets.Label(rect, "MEXY_Codex_FilterDefaultInfo".Translate());
            return;
        }

        List<string> tags = new List<string>();
        HashSet<string> seenTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (entry.subCategories != null)
        {
            for (int i = 0; i < entry.subCategories.Count; i++)
            {
                string label = entry.subCategories[i]?.label;
                if (!label.NullOrEmpty() && seenTags.Add(label))
                    tags.Add(label);
            }
        }
        if (geneDef.displayCategory != null && seenTags.Add(geneDef.displayCategory.defName))
            tags.Add(geneDef.displayCategory.LabelCap.ToString());

        string tagText = tags.Count > 0 ? string.Join(" / ", tags) : "None";
        string header = (entry.label ?? geneDef.LabelCap.ToString()) + "  [" + tagText + "]";
        string intro = geneDef.DescriptionFull;
        if (intro.NullOrEmpty())
            intro = entry.description;
        if (intro.NullOrEmpty())
            intro = entry.shortDescription;
        if (intro.NullOrEmpty())
            intro = "MEXY_Codex_NoDescription".Translate();

        bool prevWrap = Text.WordWrap;
        GameFont prevFont = Text.Font;
        Text.WordWrap = true;
        float contentWidth = rect.width - ScrollbarWidth;
        string localStatus = null;
        if (Current.Game != null && cachedCodexManager != null)
        {
            localStatus = CachedUnlockedInSave(entry)
                ? "MEXY_Codex_LocalUnlockedStatus".Translate()
                : "MEXY_Codex_LocalLockedStatus".Translate();
        }
        string cultivationInfo = null;
        if (geneCultivationPickerMode)
        {
            GeneCultivationCostReport report = GeneCultivationReportFor(entry);
            cultivationInfo = "MEXY_GeneCultivator_DetailCostInfo".Translate(
                report.finalCost.ToString("0.#"),
                report.finalTicks.ToStringTicksToPeriod()
            );
        }

        float localStatusHeight = localStatus.NullOrEmpty() ? 0f : Mathf.Max(24f, Text.CalcHeight(localStatus, contentWidth));
        float cultivationInfoHeight = cultivationInfo.NullOrEmpty() ? 0f : Mathf.Max(24f, Text.CalcHeight(cultivationInfo, contentWidth));
        float headerHeight = Mathf.Max(28f, Text.CalcHeight(header, contentWidth));
        float introLabelHeight = 24f;
        float introHeight = Mathf.Max(72f, Text.CalcHeight(intro, contentWidth));

        float viewHeight = localStatusHeight
            + (localStatusHeight > 0f ? BoxPadding : 0f)
            + cultivationInfoHeight
            + (cultivationInfoHeight > 0f ? BoxPadding : 0f)
            + headerHeight
            + introLabelHeight
            + introHeight
            + BoxPadding * 7f;
        Rect viewRect = new Rect(0f, 0f, contentWidth, Mathf.Max(viewHeight, rect.height));
        Widgets.BeginScrollView(rect, ref scrollPosDefaultDetail, viewRect);

        float y = 0f;
        Text.Font = GameFont.Small;
        if (!localStatus.NullOrEmpty())
        {
            Widgets.Label(new Rect(0f, y, contentWidth, localStatusHeight), localStatus);
            y += localStatusHeight + BoxPadding;
        }
        if (!cultivationInfo.NullOrEmpty())
        {
            Rect cultivationRect = new Rect(0f, y, contentWidth, cultivationInfoHeight);
            Widgets.Label(cultivationRect, cultivationInfo);
            TooltipHandler.TipRegion(cultivationRect, GeneCultivationTooltipFor(entry));
            y += cultivationInfoHeight + BoxPadding;
        }
        Widgets.Label(new Rect(0f, y, contentWidth, headerHeight), header);
        y += headerHeight + BoxPadding;

        Widgets.Label(new Rect(0f, y, contentWidth, introLabelHeight), "Description");
        y += introLabelHeight;
        Widgets.Label(new Rect(0f, y, contentWidth, introHeight), intro);
        y += introHeight + BoxPadding;

        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(rect, scrollPosDefaultDetail.y, Mathf.Max(viewHeight, rect.height));
        Text.Font = prevFont;
        Text.WordWrap = prevWrap;
    }

    private void DrawGlobalDiscoveryRecords(Rect rect, List<GlobalCodexDiscoveryRecord> records)
    {
        DrawPanelFrame(rect);
        Rect inner = rect.ContractedBy(6f);
        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 22f), "MEXY_Codex_RecordsHeader".Translate());
        Rect listRect = new Rect(inner.x, inner.y + 24f, inner.width, inner.height - 24f);
        if (records == null || records.Count == 0)
        {
            Widgets.Label(listRect, "MEXY_Codex_NoRecords".Translate());
            return;
        }

        float contentWidth = listRect.width - 18f;
        List<string> rowTexts = new List<string>(records.Count);
        List<float> rowHeights = new List<float>(records.Count);
        float viewHeight = 0f;
        bool prevWrap = Text.WordWrap;
        Text.WordWrap = true;
        for (int i = 0; i < records.Count; i++)
        {
            GlobalCodexDiscoveryRecord r = records[i];
            string dateStr = CodexUIUtility.FormatGameDate(r.discoveredAtGameTick);
            string sector = r.sectorCode.NullOrEmpty() ? "MEXY_Codex_DataLost".Translate() : r.sectorCode;
            string stellar = r.stellarSystemCode.NullOrEmpty() ? "MEXY_Codex_DataLost".Translate() : r.stellarSystemCode;
            string recordHead = r.sourceSaveName.NullOrEmpty() ? "MEXY_Codex_NoDescription".Translate() : r.sourceSaveName;
            string biomePart = r.biomeDefName.NullOrEmpty()
                ? "MEXY_Codex_RecordAtUnknown".Translate()
                : "MEXY_Codex_RecordAtBiome".Translate(r.biomeDefName);
            string rowText = "MEXY_Codex_RecordLine".Translate(sector, stellar, recordHead, dateStr, biomePart);
            float rowHeight = Mathf.Max(28f, Text.CalcHeight(rowText, contentWidth) + 6f);
            rowTexts.Add(rowText);
            rowHeights.Add(rowHeight);
            viewHeight += rowHeight;
        }
        Text.WordWrap = prevWrap;

        Rect viewRect = new Rect(0f, 0f, contentWidth, Mathf.Max(viewHeight, listRect.height));
        Widgets.BeginScrollView(listRect, ref scrollPosDetailRecords, viewRect);
        prevWrap = Text.WordWrap;
        Text.WordWrap = true;
        float y = 0f;
        for (int i = 0; i < records.Count; i++)
        {
            Rect row = new Rect(0f, y, viewRect.width, rowHeights[i]);
            Widgets.Label(row, rowTexts[i]);
            y += rowHeights[i];
        }
        Text.WordWrap = prevWrap;
        Widgets.EndScrollView();
        DrawStyledVerticalScrollbar(listRect, scrollPosDetailRecords.y, Mathf.Max(viewHeight, listRect.height));
    }

    public CodexEntryRuntime GetSelectedEntry()
    {
        return selectedEntry;
    }
}
