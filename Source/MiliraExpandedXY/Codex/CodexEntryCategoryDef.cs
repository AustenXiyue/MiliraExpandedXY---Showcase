using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY;

public class CodexEntryCategoryDef : Def
{
    // =============================
    // 基础信息
    // =============================

    // =============================
    // 分类层级
    // =============================
    public bool allowDirectEntries = true;

    // 父分类
    public CodexEntryCategoryDef parentCategory;

    // =============================
    // Trigger 匹配（可配置）
    // =============================

    /// <summary>触发器列表：满足后本分类才匹配。空列表表示不参与 trigger 匹配；根分类无 triggers 时可作为兜底（catch-all），在无任何带 trigger 的根命中时使用。</summary>
    public List<CodexCategoryTriggerDef> triggers;

    /// <summary>true = 任一 trigger 通过即匹配（OR）；false = 全部通过才匹配（AND）。</summary>
    public bool matchAny = false;

    // UI排序
    public int displayOrder = 0;

    // =============================
    // UI资源
    // =============================

    // 分类图标
    public string iconPath;

    // 分类背景（可选）
    public string backgroundPath;

    // 主题颜色标签
    public string colorTag;

    // =============================
    // 显示规则
    // =============================

    // 是否默认隐藏
    public bool hidden = false;

    // 只有当分类中存在已解锁条目时才显示
    public bool showOnlyWhenEntriesExist = false;

    // 是否允许在本地图鉴显示
    public bool localVisible = true;

    // 是否允许在全局图鉴显示
    public bool globalVisible = true;

    // =============================
    // 标签
    // =============================

    public List<string> tags;

    // =============================
    // Helper
    // =============================

    public bool HasParent => parentCategory != null;

    public bool HasTags => tags != null && tags.Count > 0;

    /// <summary>是否有触发器配置；有则用 trigger 判定，无则视为不参与 trigger 匹配。</summary>
    public bool HasTriggers => triggers != null && triggers.Count > 0;

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var e in base.ConfigErrors())
        {
            yield return e;
        }

        if (label.NullOrEmpty())
        {
            yield return $"CodexEntryCategoryDef {defName} has no label.";
        }

        if (HasTriggers)
        {
            for (int i = 0; i < triggers.Count; i++)
            {
                if (triggers[i] == null)
                {
                    yield return $"CodexEntryCategoryDef {defName}.triggers[{i}] is null.";
                }
            }
        }
    }
}
