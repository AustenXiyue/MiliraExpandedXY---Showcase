using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MiliraExpandedXY;

public class CodexInfo_ModExtension : DefModExtension
{
    // =============================
    // 1) 基础参与控制
    // =============================

    // 是否允许该 Def 被图鉴系统收录
    // null = 交给自动规则判断
    public bool? codexRecordable;

    // 是否允许该对象被提取样本
    // null = 交给自动规则判断
    public bool? sampleExtractable;

    // 强制从图鉴中排除
    public bool forceExcludeFromCodex = false;

    // 未解锁前是否完全隐藏，不显示 ??? 占位
    public bool hiddenUntilDiscovered = false;


    // =============================
    // 2) 分类与排序
    // =============================

    // 覆盖自动分类结果
    public string overrideCategory;

    // 额外分类标签 / 子分类标签
    public List<string> categoryTags;

    // 显示优先级修正，数值越小越靠前
    public int displayPriority = 0;


    // =============================
    // 3) 标题与文本补充
    // =============================

    // 覆盖图鉴标题
    public string titleOverride;

    // 覆盖简短说明
    public string shortDescriptionOverride;

    // 覆盖完整说明
    public string descriptionOverride;

    // 一句短备注，例如“不寒而栗的”
    public string shortRemark;

    // 额外备注列表，可用于详情页附加观察信息
    public List<string> extraNotes;

    // 风味标签，例如：
    // "不寒而栗的" / "令人厌恶的" / "先遣队常见观察对象"
    public List<string> flavorTags;


    // =============================
    // 4) 图鉴同步与作用域
    // =============================

    // 是否只应进入本地图鉴
    public bool localOnly = false;

    // 是否只应进入全局图鉴
    public bool globalOnly = false;

    // 解锁时是否同步到全局图鉴
    public bool syncToGlobalOnDiscover = true;

    // 手动指定稳定 discoveryId
    // 不填则由运行时自动生成
    public string overrideDiscoveryId;


    // =============================
    // 5) 显示资源覆盖
    // =============================

    // 覆盖小图标
    public string iconPathOverride;

    // 覆盖详情插图
    public string illustrationPathOverride;

    // 覆盖未解锁剪影图
    public string silhouettePathOverride;

    // 主题标签，供 UI 层决定配色 / 样式
    public string themeTag;


    // =============================
    // 6) 调试 / 特殊控制
    // =============================

    // 调试时总是显示
    public bool debugAlwaysVisible = false;

    // 可作为保底开关，允许你以后对某些特殊条目走自定义逻辑
    public string customHandlerKey;
}