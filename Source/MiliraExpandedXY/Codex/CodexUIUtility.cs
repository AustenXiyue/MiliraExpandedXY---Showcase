using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// 图鉴 UI 用的图标、日期格式化与绘制辅助。
/// </summary>
public static class CodexUIUtility
{
    private const int TicksPerDay = 60000;
    private const int DaysPerQuadrum = 15;

    /// <summary>
    /// 获取图鉴条目的显示用图标；无则返回 null，由调用方做占位。
    /// 优先 iconPath，其次 ThingDef.uiIcon，再次 graphic.MatSingle.mainTexture。
    /// </summary>
    public static Texture2D GetEntryIcon(CodexEntryRuntime entry)
    {
        if (entry == null)
        {
            return null;
        }

        if (!entry.iconPath.NullOrEmpty())
        {
            Texture2D byPath = ContentFinder<Texture2D>.Get(entry.iconPath, reportFailure: false);
            if (byPath != null)
            {
                return byPath;
            }
        }

        if (entry.sourceDef is ThingDef thingDef)
        {
            if (thingDef.uiIcon != null)
            {
                return thingDef.uiIcon;
            }

            if (thingDef.graphic?.MatSingle?.mainTexture != null)
            {
                Texture2D tex = thingDef.graphic.MatSingle.mainTexture as Texture2D;
                if (tex != null)
                {
                    return tex;
                }
            }
        }

        if (entry.sourceDef is GeneDef geneDef && !geneDef.iconPath.NullOrEmpty())
        {
            Texture2D geneIcon = ContentFinder<Texture2D>.Get(geneDef.iconPath, reportFailure: false);
            if (geneIcon != null)
            {
                return geneIcon;
            }
        }

        if (!entry.silhouettePath.NullOrEmpty())
        {
            return ContentFinder<Texture2D>.Get(entry.silhouettePath, reportFailure: false);
        }

        return null;
    }

    /// <summary>
    /// 将游戏内 tick（TicksGame）格式化为「季节 + 日」显示，如「冬日 13日」。
    /// 无地图时用 longitude 0 的季度推算。
    /// </summary>
    public static string FormatGameDate(int gameTick)
    {
        if (gameTick < 0)
        {
            return "MEXY_Codex_DateUnknown".Translate();
        }

        int dayIndex = gameTick / TicksPerDay;
        int dayOfQuadrum = dayIndex % DaysPerQuadrum;
        int quadrumIndex = (dayIndex / DaysPerQuadrum) % 4;
        Quadrum quadrum = (Quadrum)quadrumIndex;
        string seasonLabel = quadrum.Label();
        return "MEXY_Codex_DateFormat".Translate(seasonLabel, (dayOfQuadrum + 1).ToString());
    }

    /// <summary>
    /// 在 rect 内绘制图鉴条目图标；若未解锁则灰/黑显示。
    /// </summary>
    public static void DrawEntryIcon(Rect rect, CodexEntryRuntime entry, bool unlocked)
    {
        Texture2D icon = GetEntryIcon(entry);
        if (icon == null)
        {
            Widgets.DrawRectFast(rect, new Color(0.2f, 0.2f, 0.2f));
            return;
        }

        if (unlocked)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit);
        }
        else
        {
            GUI.color = new Color(0.35f, 0.35f, 0.35f);
            GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit);
        }

        GUI.color = Color.white;
    }

    public static void DrawCodexFrame(
        Rect rect,
        Color fill,
        Color border,
        Color corner,
        float cornerLength,
        float cornerThickness
    )
    {
        if (rect.width <= 1f || rect.height <= 1f)
            return;

        if (fill.a > 0f)
            Widgets.DrawRectFast(rect, fill);

        const float borderThickness = 2f;
        Widgets.DrawRectFast(new Rect(rect.x, rect.y, rect.width, borderThickness), border);
        Widgets.DrawRectFast(
            new Rect(rect.x, rect.yMax - borderThickness, rect.width, borderThickness),
            border
        );
        Widgets.DrawRectFast(new Rect(rect.x, rect.y, borderThickness, rect.height), border);
        Widgets.DrawRectFast(
            new Rect(rect.xMax - borderThickness, rect.y, borderThickness, rect.height),
            border
        );

        float len = Mathf.Min(cornerLength, rect.width * 0.5f, rect.height * 0.5f);
        float thick = Mathf.Max(1f, cornerThickness);
        float stemLen = Mathf.Max(0f, len - thick);
        float xMin = rect.x;
        float yMin = rect.y;
        float xMax = rect.xMax;
        float yMax = rect.yMax;

        Widgets.DrawRectFast(new Rect(xMin, yMin, len, thick), corner);
        if (stemLen > 0f)
            Widgets.DrawRectFast(new Rect(xMin, yMin + thick, thick, stemLen), corner);

        Widgets.DrawRectFast(new Rect(xMax - len, yMin, len, thick), corner);
        if (stemLen > 0f)
            Widgets.DrawRectFast(new Rect(xMax - thick, yMin + thick, thick, stemLen), corner);

        Widgets.DrawRectFast(new Rect(xMin, yMax - thick, len, thick), corner);
        if (stemLen > 0f)
            Widgets.DrawRectFast(new Rect(xMin, yMax - len, thick, stemLen), corner);

        Widgets.DrawRectFast(new Rect(xMax - len, yMax - thick, len, thick), corner);
        if (stemLen > 0f)
            Widgets.DrawRectFast(new Rect(xMax - thick, yMax - len, thick, stemLen), corner);
    }

    public static void DrawFlatProgressBar(
        Rect rect,
        float fill,
        string label,
        Texture2D fillTex,
        Texture2D emptyTex
    )
    {
        TextAnchor oldAnchor = Text.Anchor;
        GameFont oldFont = Text.Font;
        Color oldColor = GUI.color;
        Widgets.FillableBar(
            rect.ContractedBy(1f),
            Mathf.Clamp01(fill),
            fillTex,
            emptyTex,
            doBorder: false
        );
        Text.Anchor = TextAnchor.MiddleCenter;
        Text.Font = GameFont.Tiny;
        GUI.color = Color.white;
        Widgets.Label(rect, label);
        GUI.color = oldColor;
        Text.Font = oldFont;
        Text.Anchor = oldAnchor;
    }

    public static void DrawRectStroke(Rect rect, Color color)
    {
        const float thickness = 2f;
        Widgets.DrawRectFast(new Rect(rect.x, rect.y, rect.width, thickness), color);
        Widgets.DrawRectFast(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
        Widgets.DrawRectFast(new Rect(rect.x, rect.y, thickness, rect.height), color);
        Widgets.DrawRectFast(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
    }

    /// <summary>
    /// 获取有条目的主分类（根分类），按 displayOrder 排序。
    /// 主分类 = entry.category.parentCategory ?? entry.category。
    /// </summary>
    public static List<CodexEntryCategoryDef> GetMainCategoriesWithEntries(IEnumerable<CodexEntryRuntime> allEntries)
    {
        HashSet<string> rootDefNames = new HashSet<string>();
        foreach (CodexEntryRuntime entry in allEntries)
        {
            if (entry?.category == null)
            {
                continue;
            }

            CodexEntryCategoryDef root = entry.category.parentCategory ?? entry.category;
            if (root != null && !root.defName.NullOrEmpty())
            {
                rootDefNames.Add(root.defName);
            }
        }

        List<CodexEntryCategoryDef> list = new List<CodexEntryCategoryDef>();
        foreach (CodexEntryCategoryDef def in DefDatabase<CodexEntryCategoryDef>.AllDefsListForReading)
        {
            if (def != null && rootDefNames.Contains(def.defName))
            {
                list.Add(def);
            }
        }

        list.Sort((a, b) => a.displayOrder.CompareTo(b.displayOrder));
        return list;
    }

    /// <summary>
    /// 获取指定主分类下的子分类，按 displayOrder 排序。
    /// </summary>
    public static List<CodexEntryCategoryDef> GetSubCategories(CodexEntryCategoryDef mainCategory)
    {
        if (mainCategory == null)
        {
            return new List<CodexEntryCategoryDef>();
        }

        List<CodexEntryCategoryDef> list = new List<CodexEntryCategoryDef>();
        foreach (CodexEntryCategoryDef def in DefDatabase<CodexEntryCategoryDef>.AllDefsListForReading)
        {
            if (def != null && def.parentCategory == mainCategory)
            {
                list.Add(def);
            }
        }

        list.Sort((a, b) => a.displayOrder.CompareTo(b.displayOrder));
        return list;
    }

    /// <summary>
    /// 获取当前有图鉴条目的分类，按 displayOrder 排序。
    /// </summary>
    public static List<CodexEntryCategoryDef> GetCategoriesWithEntries(IEnumerable<CodexEntryRuntime> allEntries)
    {
        HashSet<string> categoryDefNames = new HashSet<string>();
        foreach (CodexEntryRuntime entry in allEntries)
        {
            if (entry?.category != null && !entry.category.defName.NullOrEmpty())
            {
                categoryDefNames.Add(entry.category.defName);
            }
        }

        List<CodexEntryCategoryDef> list = new List<CodexEntryCategoryDef>();
        foreach (CodexEntryCategoryDef def in DefDatabase<CodexEntryCategoryDef>.AllDefsListForReading)
        {
            if (def != null && categoryDefNames.Contains(def.defName))
            {
                list.Add(def);
            }
        }

        list.Sort((a, b) => a.displayOrder.CompareTo(b.displayOrder));
        return list;
    }
}
