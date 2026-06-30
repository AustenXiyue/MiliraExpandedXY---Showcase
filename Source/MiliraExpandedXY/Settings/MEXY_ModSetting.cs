using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class MEXY_ModSetting : ModSettings
{
    // 你自己的存储：key -> value
    public Dictionary<string, MEXY_SettingValue> values = new();

    public bool didInitDefaults;

    // ------- runtime cache (Initialize 生成) -------
    private List<Def> _defsWithExt;
    private Dictionary<string, List<Def>> _baseNodes;

    // ✅ NEW: main -> specific list
    private Dictionary<(string baseKey, string mainKey), List<string>> _mainNodes;

    // ✅ NEW: specific -> defs
    private Dictionary<
        (string baseKey, string mainKey, string specificKey),
        List<Def>
    > _specificNodes;

    // UI state
    private Vector2 _scroll;
    private string _selectedBaseKey;
    private string _selectedMainKey;
    private string _selectedSpecificKey; // ✅ NEW
    private Def _selectedLeaf;

    // order caches
    private Dictionary<string, int> _baseOrder; // baseKey -> order
    private Dictionary<(string baseKey, string mainKey), int> _mainOrder; // (base, main) -> order
    private Dictionary<(string baseKey, string mainKey, string specificKey), int> _specificOrder; // -> order

    // key -> schema field（用于默认值/类型/percent规则等）
    private Dictionary<string, MEXY_SettingsField> _schemaByKey;

    private string GetStableKeyFor(Def def, MEXY_SettingsNodeExtension ext)
    {
        // 强烈建议 stableKey 在 XML 里显式提供；这里给一个兜底
        return !ext.stableKey.NullOrEmpty() ? ext.stableKey : def.defName;
    }

    private void NormalizeKeysOnDef(Def def)
    {
        var ext = def.GetModExtension<MEXY_SettingsNodeExtension>();
        if (ext == null)
            return;
        ApplyNodePreset(ext); // ✅ 先应用 nodePreset，确保分组 key/order 不丢
        // ✅ 先合并 preset
        var effective = BuildEffectiveFields(def, ext);
        ext.fields = effective; // <- 关键：写回去

        if (ext.fields == null)
            return;

        string stable = GetStableKeyFor(def, ext);

        for (int i = 0; i < ext.fields.Count; i++)
        {
            var f = ext.fields[i];
            if (f == null)
                continue;

            if (f.type == MEXY_SettingFieldType.Label)
            {
                f.key = null;
                continue;
            }
            // ✅ 新增：None 直接判非法并跳过（不给 key，避免进入 schema）
            if (f.type == MEXY_SettingFieldType.None)
            {
                f.key = null;
                continue;
            }
            if (f.fieldId.NullOrEmpty())
            {
                f.key = null;
                continue;
            }

            f.key = $"{stable}.{f.fieldId}";
        }
    }

    private List<MEXY_SettingsField> BuildEffectiveFields(Def def, MEXY_SettingsNodeExtension ext)
    {
        ext.fields ??= new List<MEXY_SettingsField>();
        if (ext.disablePreset)
            return ext.fields;

        // ✅ 收集 presets（按顺序）
        var presets = new List<MEXY_FieldPresetDef>();

        // 1) ext.fieldPresetDefs
        if (ext.fieldPresetDefs != null && ext.fieldPresetDefs.Count > 0)
            presets.AddRange(ext.fieldPresetDefs.Where(x => x != null));

        // 2) 兼容旧 ext.fieldPresetDef
        if (presets.Count == 0 && ext.fieldPresetDef != null)
            presets.Add(ext.fieldPresetDef);

        if (presets.Count == 0)
            return ext.fields;

        // ✅ 合并容器：fieldId -> field
        var map = new Dictionary<string, MEXY_SettingsField>();

        // ---------- 先叠加多个 preset ----------
        // 规则：后面的 preset 覆盖前面的（但 type 冻结：冲突就报错并跳过覆盖）
        foreach (var presetDef in presets)
        {
            var list = presetDef?.fields;
            if (list == null || list.Count == 0)
                continue;

            foreach (var p in list)
            {
                if (p == null || p.fieldId.NullOrEmpty())
                    continue;

                if (!map.TryGetValue(p.fieldId, out var existing))
                {
                    map[p.fieldId] = CloneField(p);
                    continue;
                }

                // ✅ type 冲突：拒绝（你当前体系里 type 很关键）
                if (p.type != MEXY_SettingFieldType.None && existing.type != p.type)
                {
                    continue;
                }

                // ✅ 允许后一个 preset 覆盖一些属性（建议沿用 ApplyOverride 的规则）
                ApplyOverride(existing, p);
            }
        }

        // ---------- 再用 XML(ext.fields) 覆盖/新增 ----------
        foreach (var x in ext.fields)
        {
            if (x == null)
                continue;

            if (x.type == MEXY_SettingFieldType.Label)
                continue;

            if (x.fieldId.NullOrEmpty())
            {
                continue;
            }

            if (map.TryGetValue(x.fieldId, out var baseField))
            {
                if (x.type != MEXY_SettingFieldType.None && x.type != baseField.type)
                {
                    continue;
                }

                ApplyOverride(baseField, x);
            }
            else
            {
                if (x.type == MEXY_SettingFieldType.None)
                {
                    continue;
                }
                map[x.fieldId] = x;
            }
        }

        var merged = map.Values.ToList();
        merged.Sort((a, b) => a.order.CompareTo(b.order));

        foreach (var label in ext.fields.Where(f => f?.type == MEXY_SettingFieldType.Label))
            merged.Add(label);

        merged.Sort((a, b) => a.order.CompareTo(b.order));
        return merged;
    }

    private static MEXY_SettingsField CloneField(MEXY_SettingsField src)
    {
        return new MEXY_SettingsField
        {
            hasDefaultChanged = src.hasDefaultChanged,
            hasOrder = src.hasOrder,

            fieldId = src.fieldId,
            fieldLabelKey = src.fieldLabelKey,
            tooltipKey = src.tooltipKey,
            type = src.type,

            defaultBool = src.defaultBool,
            defaultInt = src.defaultInt,
            defaultFloat = src.defaultFloat,
            defaultString = src.defaultString,
            defaultFloatRange = src.defaultFloatRange,
            defaultIntRange = src.defaultIntRange,

            args = src.args != null ? new List<string>(src.args) : new List<string>(),

            min = src.min,
            max = src.max,
            step = src.step,
            showIfKey = src.showIfKey,
            showIfBool = src.showIfBool,
            order = src.order,
            hide = src.hide,
        };
    }

    private static void ApplyOverride(MEXY_SettingsField dst, MEXY_SettingsField ov)
    {
        if (!ov.fieldLabelKey.NullOrEmpty())
            dst.fieldLabelKey = ov.fieldLabelKey;
        if (!ov.tooltipKey.NullOrEmpty())
            dst.tooltipKey = ov.tooltipKey;

        // ✅ 默认值覆盖：压缩为一个 flag
        if (ov.hasDefaultChanged)
        {
            switch (dst.type) // type 已被 preset 固化，所以用 dst.type 最稳
            {
                case MEXY_SettingFieldType.Bool:
                    dst.defaultBool = ov.defaultBool;
                    break;
                case MEXY_SettingFieldType.Int:
                    dst.defaultInt = ov.defaultInt;
                    break;
                case MEXY_SettingFieldType.Float:
                case MEXY_SettingFieldType.Percent:
                    dst.defaultFloat = ov.defaultFloat;
                    break;
                case MEXY_SettingFieldType.FloatRange:
                    dst.defaultFloatRange = ov.defaultFloatRange;
                    break;
                case MEXY_SettingFieldType.IntRange:
                    dst.defaultIntRange = ov.defaultIntRange;
                    break;
                case MEXY_SettingFieldType.Enum:
                    dst.defaultString = ov.defaultString; // 允许覆盖成 null/空：看你是否接受
                    break;
            }

            dst.hasDefaultChanged = true;
        }

        if (ov.args != null && ov.args.Count > 0)
            dst.args = new List<string>(ov.args);

        if (!float.IsNaN(ov.min))
            dst.min = ov.min;
        if (!float.IsNaN(ov.max))
            dst.max = ov.max;
        if (!float.IsNaN(ov.step))
            dst.step = ov.step;

        if (!ov.showIfKey.NullOrEmpty())
            dst.showIfKey = ov.showIfKey;
        dst.showIfBool = ov.showIfBool;

        if (ov.hasOrder)
        {
            dst.order = ov.order;
            dst.hasOrder = true;
        }

        dst.hide = ov.hide;
    }

    /// <summary>
    /// 构建 schema 索引：遍历所有挂了 MEXY_SettingsNodeExtension 的 Def，把 fields 挂到 key->field。
    /// 在 Initialize() 或游戏加载后调用一次即可。
    /// </summary>
    public void BuildSchemaIndex()
    {
        _schemaByKey = new Dictionary<string, MEXY_SettingsField>();

        void AddFieldsFromDefs<TDef>()
            where TDef : Def
        {
            foreach (var def in DefDatabase<TDef>.AllDefsListForReading)
            {
                var ext = def.GetModExtension<MEXY_SettingsNodeExtension>();
                if (ext == null)
                    continue;

                NormalizeKeysOnDef(def);

                if (ext.fields == null)
                    continue;

                foreach (var f in ext.fields)
                {
                    if (f == null)
                        continue;
                    if (f.type == MEXY_SettingFieldType.Label)
                        continue;
                    if (f.key.NullOrEmpty())
                        continue;

                    if (_schemaByKey.ContainsKey(f.key))
                    {
                        continue;
                    }

                    _schemaByKey.Add(f.key, f);
                }
            }
        }
        AddFieldsFromDefs<ThingDef>();
        AddFieldsFromDefs<AbilityDef>();
    }

    private bool TryGetSchema(string key, out MEXY_SettingsField field)
    {
        field = null;
        if (key.NullOrEmpty())
            return false;
        if (_schemaByKey == null)
            BuildSchemaIndex();
        return _schemaByKey.TryGetValue(key, out field) && field != null;
    }

    private bool TryGetStored(string key, out MEXY_SettingValue v)
    {
        v = null;
        if (values == null || key.NullOrEmpty())
            return false;
        return values.TryGetValue(key, out v) && v != null;
    }

    private MEXY_SettingValue GetStoredOrDefault(string key, out MEXY_SettingsField schema)
    {
        if (TryGetStored(key, out var v))
        {
            TryGetSchema(key, out schema);
            return v;
        }

        if (TryGetSchema(key, out schema))
            return MEXY_SettingValue.FromDefault(schema);

        schema = null;
        return null;
    }

    public bool GetBool(string key, bool fallback = false)
    {
        var v = GetStoredOrDefault(key, out var s);
        if (v == null)
            return fallback;
        return v.b;
    }

    public int GetInt(string key, int fallback = 0, bool clampToSchemaMinMax = false)
    {
        var v = GetStoredOrDefault(key, out var s);
        if (v == null)
            return fallback;
        int i = v.i;
        if (clampToSchemaMinMax && s != null)
        {
            if (s.min != 0 || s.max != 0) // int 没有 NaN，min/max 默认为 0，特殊处理一下
            {
                if (!float.IsNaN(s.min))
                    i = Mathf.Max(i, Mathf.RoundToInt(s.min));
                if (!float.IsNaN(s.max))
                    i = Mathf.Min(i, Mathf.RoundToInt(s.max));
            }
        }
        return i;
    }

    public float GetFloat(string key, float fallback = 0f, bool clampToSchemaMinMax = false)
    {
        var v = GetStoredOrDefault(key, out var s);
        if (v == null)
            return fallback;

        float f = v.f;

        if (clampToSchemaMinMax && s != null)
        {
            if (!float.IsNaN(s.min))
                f = Mathf.Max(f, s.min);
            if (!float.IsNaN(s.max))
                f = Mathf.Min(f, s.max);
        }

        return f;
    }

    /// <summary>
    /// Percent: 默认约定为“存储 0~1”，返回值也按 0~1 返回。
    /// 如需返回 0~100，可把 return100=true 或在 args 中 store01=false 自己约定。
    /// </summary>
    public float GetPercent01(string key, float fallback01 = 0f)
    {
        var v = GetStoredOrDefault(key, out var s);
        if (v == null)
            return fallback01;

        // 如果 schema 类型不是 Percent，也允许读（兼容）
        float stored = v.f;

        // 允许 schema/args 决定 store01
        bool store01 = true;
        if (s != null)
            store01 = GetArgBool(s, "store01", true);

        return store01 ? stored : (stored / 100f);
    }

    public FloatRange GetFloatRange(string key, FloatRange fallback = default)
    {
        var v = GetStoredOrDefault(key, out var s);
        if (v == null)
            return fallback;
        return v.fr;
    }

    public IntRange GetIntRange(string key, IntRange fallback = default)
    {
        var v = GetStoredOrDefault(key, out var s);
        if (v == null)
            return fallback;
        return v.ir;
    }

    /// <summary>
    /// Enum 或 DefName：都用 string 返回。fallback 建议传一个稳定值（比如默认 defName）。
    /// </summary>
    public string GetString(string key, string fallback = null)
    {
        var v = GetStoredOrDefault(key, out var s);
        if (v == null)
            return fallback;
        return v.s ?? fallback;
    }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref didInitDefaults, "didInitDefaults", false);
        Scribe_Collections.Look(ref values, "values", LookMode.Value, LookMode.Deep);

        values ??= new Dictionary<string, MEXY_SettingValue>();
    }

    /// <summary>
    /// 构建 Def 索引与分组缓存。只做“发现/聚合”，不改 values。
    /// </summary>
    public void Initialize()
    {
        BuildDefIndex();

        if (_selectedBaseKey.NullOrEmpty())
        {
            _selectedBaseKey = _baseNodes
                .Keys.OrderBy(k => GetBaseOrder(k))
                .ThenBy(k => k)
                .FirstOrDefault();

            _selectedMainKey = null;
            _selectedSpecificKey = null;
            _selectedLeaf = null;
        }
    }

    /// <summary>
    /// 只负责把默认值写入 values（一般只在首次运行调用）。
    /// </summary>
    public void ResetToDefault()
    {
        values ??= new Dictionary<string, MEXY_SettingValue>();
        values.Clear();

        if (_defsWithExt == null)
            BuildDefIndex();

        foreach (var def in _defsWithExt)
        {
            var ext = def.GetModExtension<MEXY_SettingsNodeExtension>();
            if (ext == null)
                continue;

            NormalizeKeysOnDef(def); // 这里会注入 preset 并生成 keys

            if (ext.fields == null)
                continue;

            foreach (var f in ext.fields)
            {
                if (f == null)
                    continue;
                if (f.hide)
                    continue;
                if (f.type == MEXY_SettingFieldType.Label)
                    continue;
                if (f.key.NullOrEmpty())
                    continue;

                values[f.key] = MEXY_SettingValue.FromDefault(f);
            }
        }
    }

    /// <summary>
    /// 把当前 values 应用到运行时。你可以在这里：
    /// - 更新你自己的 settingsMap（skill/weapon）
    /// - 或者直接在 Def 的可运行组件上写入缓存
    /// </summary>
    public void NotifyAllDefs()
    {
        if (_defsWithExt == null)
            BuildDefIndex();

        foreach (var def in _defsWithExt)
        {
            ApplyToDef(def);
        }
    }

    // =========================
    // UI
    // =========================
    public void DoSettingsWindowContents(Rect inRect)
    {
        if (_defsWithExt == null)
            BuildDefIndex();

        // 左侧三层导航（base->main->leaf），右侧 fields
        var leftRect = new Rect(inRect.x, inRect.y, 280f, inRect.height);
        var rightRect = new Rect(inRect.x + 290f, inRect.y, inRect.width - 290f, inRect.height);

        DrawLeftNav(leftRect);
        DrawRightFields(rightRect);
    }

    private static string TranslateNodeLabel(string key)
    {
        if (key.NullOrEmpty())
            return "<?>";

        var translated = key.Translate();
        return translated.NullOrEmpty() ? key : translated;
    }

    private void DrawLeftNav(Rect rect)
    {
        Widgets.DrawMenuSection(rect);

        var inner = rect.ContractedBy(8f);
        var listing = new Listing_Standard();
        listing.Begin(inner);

        listing.Label("Base Node");
        listing.Gap(2f);

        // base list
        foreach (var baseKey in _baseNodes.Keys.OrderBy(k => GetBaseOrder(k)).ThenBy(k => k))
        {
            bool selected = baseKey == _selectedBaseKey;
            var label = TranslateNodeLabel(baseKey);
            if (listing.RadioButton(label, selected))
            {
                _selectedBaseKey = baseKey;
                _selectedMainKey = null;
                _selectedSpecificKey = null;
                _selectedLeaf = null;
            }
        }

        listing.Gap(8f);
        listing.GapLine();
        listing.Label("Main Node");
        listing.Gap(2f);

        // main list under selected base
        if (!_selectedBaseKey.NullOrEmpty())
        {
            var mains = _mainNodes
                .Keys.Where(k => k.baseKey == _selectedBaseKey)
                .Select(k => k.mainKey)
                .Distinct()
                .OrderBy(m => GetMainOrder(_selectedBaseKey, m))
                .ThenBy(m => m);

            foreach (var mainKey in mains)
            {
                bool selected = mainKey == _selectedMainKey;
                var label = TranslateNodeLabel(mainKey);
                if (listing.RadioButton(label, selected))
                {
                    _selectedMainKey = mainKey;
                    _selectedSpecificKey = null;
                    _selectedLeaf = null;
                }
            }
        }

        listing.Gap(8f);
        listing.GapLine();
        listing.Label("Specific Node");
        listing.Gap(2f);

        if (!_selectedBaseKey.NullOrEmpty() && !_selectedMainKey.NullOrEmpty())
        {
            var mk = (_selectedBaseKey, _selectedMainKey);
            if (_mainNodes.TryGetValue(mk, out var specifics))
            {
                foreach (
                    var spec in specifics
                        .OrderBy(s => GetSpecificOrder(_selectedBaseKey, _selectedMainKey, s))
                        .ThenBy(s => s)
                )
                {
                    bool selected = spec == _selectedSpecificKey;
                    var label = TranslateNodeLabel(spec);
                    if (listing.RadioButton(label, selected))
                    {
                        _selectedSpecificKey = spec;
                        _selectedLeaf = null;
                    }
                }
            }
        }

        listing.Gap(8f);
        listing.GapLine();
        listing.Label("Leaf (Def)");
        listing.Gap(2f);

        if (
            !_selectedBaseKey.NullOrEmpty()
            && !_selectedMainKey.NullOrEmpty()
            && !_selectedSpecificKey.NullOrEmpty()
        )
        {
            var sk = (_selectedBaseKey, _selectedMainKey, _selectedSpecificKey);
            if (_specificNodes.TryGetValue(sk, out var defs))
            {
                foreach (var def in defs.OrderBy(d => GetLeafOrder(d)).ThenBy(d => d.defName))
                {
                    bool selected = def == _selectedLeaf;
                    string label = GetLeafLabel(def);

                    if (listing.RadioButton(label, selected))
                        _selectedLeaf = def;
                }
            }
        }

        listing.End();
    }

    private void DrawRightFields(Rect rect)
    {
        Widgets.DrawMenuSection(rect);
        var inner = rect.ContractedBy(8f);

        if (_selectedLeaf == null)
        {
            Widgets.Label(inner, "Select a leaf (Def) on the left to edit its fields.");
            return;
        }

        var ext = _selectedLeaf.GetModExtension<MEXY_SettingsNodeExtension>();
        if (ext == null)
        {
            Widgets.Label(inner, "Selected Def has no MEXY_SettingsNodeExtension.");
            return;
        }
        NormalizeKeysOnDef(_selectedLeaf);
        if (ext.fields == null || ext.fields.Count == 0)
        {
            Widgets.Label(inner, "No fields defined on this Def.");
            return;
        }
        // Scroll view for many fields
        float viewHeight = Mathf.Max(inner.height, (ext.fields.Count + 4) * 28f);
        var viewRect = new Rect(0f, 0f, inner.width - 16f, viewHeight);

        Widgets.BeginScrollView(inner, ref _scroll, viewRect);

        var listing = new Listing_Standard();
        listing.Begin(viewRect);

        // 标题
        listing.Label($"Def: {_selectedLeaf.defName}");
        listing.GapLine();

        // 这里直接调用你之前的 renderer
        DrawFieldsForDef(listing, ext.fields);

        listing.End();
        Widgets.EndScrollView();
    }

    // =========================
    // Index / helpers
    // =========================
    private void BuildDefIndex()
    {
        _baseOrder = new Dictionary<string, int>();
        _mainOrder = new Dictionary<(string, string), int>();
        _specificOrder = new Dictionary<(string, string, string), int>();

        _defsWithExt = new List<Def>();
        CollectDefsWithExt<ThingDef>();
        CollectDefsWithExt<AbilityDef>();

        _baseNodes = new Dictionary<string, List<Def>>();
        _mainNodes = new Dictionary<(string baseKey, string mainKey), List<string>>();
        _specificNodes =
            new Dictionary<(string baseKey, string mainKey, string specificKey), List<Def>>();

        foreach (var def in _defsWithExt)
        {
            var ext = def.GetModExtension<MEXY_SettingsNodeExtension>();
            if (ext == null || ext.hideInSettings)
                continue;

            ApplyNodePreset(ext); // ✅ 先应用 nodePreset，确保分组 key/order 不丢

            string baseKey = ext.baseNodeKey ??= "MEXY_DefaultNode";
            string mainKey = ext.mainNodeKey ??= "MEXY_DefaultMainNode";
            string specificKey = ext.specificNodeKey ??= "MEXY_DefaultSpecificNode";

            // ✅ order cache（同组多个 def：取最小 order，让“最靠前”生效）
            SetMin(_baseOrder, baseKey, ext.baseOrder);
            var mk = (baseKey, mainKey);
            SetMin(_mainOrder, mk, ext.mainOrder);
            var sk = (baseKey, mainKey, specificKey);
            SetMin(_specificOrder, sk, ext.specificOrder);

            // base -> defs
            if (!_baseNodes.TryGetValue(baseKey, out var listB))
            {
                listB = new List<Def>();
                _baseNodes[baseKey] = listB;
            }
            listB.Add(def);

            // (base, main) -> specific list
            if (!_mainNodes.TryGetValue(mk, out var specList))
            {
                specList = new List<string>();
                _mainNodes[mk] = specList;
            }
            if (!specList.Contains(specificKey))
                specList.Add(specificKey);

            // (base, main, specific) -> defs
            if (!_specificNodes.TryGetValue(sk, out var listS))
            {
                listS = new List<Def>();
                _specificNodes[sk] = listS;
            }
            listS.Add(def);
        }
    }

    private void CollectDefsWithExt<TDef>()
        where TDef : Def
    {
        foreach (var def in DefDatabase<TDef>.AllDefsListForReading)
        {
            if (def == null)
                continue;
            var ext = def.GetModExtension<MEXY_SettingsNodeExtension>();
            if (ext == null)
                continue;
            _defsWithExt.Add(def);
        }
    }

    private static int GetLeafOrder(Def def)
    {
        var ext = def.GetModExtension<MEXY_SettingsNodeExtension>();
        return ext?.leafOrder ?? 0;
    }

    private static string GetLeafLabel(Def def)
    {
        var ext = def.GetModExtension<MEXY_SettingsNodeExtension>();

        if (ext != null && !ext.leafLabelKey.NullOrEmpty())
            return ext.leafLabelKey.Translate();

        // fallback：label / defName
        return def.label ?? def.defName;
    }

    // =========================
    // Apply hook (你填入实际映射)
    // =========================
    private void ApplyToDef(Def def)
    {
        // 这里给你一个通用模式：
        // - 遍历 def 的 ext.fields
        // - 用 key 在 values 里取玩家值
        // - 把结果写入你自己的运行时缓存（skillSettingsMap / weaponSettingsMap等）
        //
        // 由于你“每个 field.key 对应哪个运行时字段”的映射策略
        // 目前还没定（可能是你 field.key 内含路径/或者 args里有 targetPath），
        // 所以这里先给空实现 + 典型写法注释。

        var ext = def.GetModExtension<MEXY_SettingsNodeExtension>();
        if (ext?.fields == null)
            return;

        foreach (var f in ext.fields)
        {
            if (f == null || f.key.NullOrEmpty() || f.hide)
                continue;

            var v = GetValueOrDefault(f, ensureStored: false);
            if (v == null)
                continue;

            // TODO: 你在这里把 v 写入你的运行时结构
            // 示例（伪代码）：
            // if (def is ThingDef thingDef)
            //     ApplyWeaponField(thingDef, f, v);
            if (def is LuxPlumeSkill_AbilityDef skillDef)
            {
                skillDef.OnModSettingsSaved();
                return;
            }
        }
    }

    /// <summary>
    /// 读取玩家值；没有则使用默认值。
    /// ensureStored=true 时，会把默认值也写入 values，确保后续逻辑统一走字典。
    /// </summary>
    public MEXY_SettingValue GetValueOrDefault(MEXY_SettingsField field, bool ensureStored = true)
    {
        if (field == null || field.key.NullOrEmpty())
            return null;

        if (values != null && values.TryGetValue(field.key, out var v) && v != null)
        {
            // 如果 schema 类型变了，尽量“温和修复”：保持值但更新 type（你也可以选择直接重置默认）
            if (v.type != field.type)
                v.type = field.type;

            return v;
        }

        var def = MEXY_SettingValue.FromDefault(field);

        if (ensureStored)
        {
            values ??= new Dictionary<string, MEXY_SettingValue>();
            values[field.key] = def;
        }

        return def;
    }

    public void SetValueFromUI(MEXY_SettingsField field, MEXY_SettingValue newValue)
    {
        if (field == null || field.key.NullOrEmpty() || newValue == null)
            return;

        values ??= new Dictionary<string, MEXY_SettingValue>();

        // 强制以 schema 的 type 为准
        newValue.type = field.type;

        // ✅ clamp by schema min/max (if provided)
        switch (field.type)
        {
            case MEXY_SettingFieldType.Int:
            {
                int v = newValue.i;
                if (!float.IsNaN(field.min))
                    v = Mathf.Max(v, Mathf.RoundToInt(field.min));
                if (!float.IsNaN(field.max))
                    v = Mathf.Min(v, Mathf.RoundToInt(field.max));
                newValue.i = v;
                break;
            }
            case MEXY_SettingFieldType.Float:
            {
                float v = newValue.f;
                if (!float.IsNaN(field.min))
                    v = Mathf.Max(v, field.min);
                if (!float.IsNaN(field.max))
                    v = Mathf.Min(v, field.max);
                newValue.f = v;
                break;
            }
            case MEXY_SettingFieldType.FloatRange:
            {
                var r = newValue.fr;
                if (!float.IsNaN(field.min))
                {
                    r.min = Mathf.Max(r.min, field.min);
                    r.max = Mathf.Max(r.max, field.min);
                }
                if (!float.IsNaN(field.max))
                {
                    r.min = Mathf.Min(r.min, field.max);
                    r.max = Mathf.Min(r.max, field.max);
                }
                if (r.max < r.min)
                    (r.min, r.max) = (r.max, r.min);
                newValue.fr = r;
                break;
            }
            case MEXY_SettingFieldType.IntRange:
            {
                var r = newValue.ir;
                if (!float.IsNaN(field.min))
                {
                    int mn = Mathf.RoundToInt(field.min);
                    r.min = Mathf.Max(r.min, mn);
                    r.max = Mathf.Max(r.max, mn);
                }
                if (!float.IsNaN(field.max))
                {
                    int mx = Mathf.RoundToInt(field.max);
                    r.min = Mathf.Min(r.min, mx);
                    r.max = Mathf.Min(r.max, mx);
                }
                if (r.max < r.min)
                    (r.min, r.max) = (r.max, r.min);
                newValue.ir = r;
                break;
            }
        }

        values[field.key] = newValue;
    }

    public void SetBool(MEXY_SettingsField field, bool val)
    {
        if (field == null || field.key.NullOrEmpty())
            return;
        SetValueFromUI(field, new MEXY_SettingValue { b = val });
    }

    public void SetInt(MEXY_SettingsField field, int val)
    {
        if (field == null || field.key.NullOrEmpty())
            return;
        SetValueFromUI(field, new MEXY_SettingValue { i = val });
    }

    public void SetFloat(MEXY_SettingsField field, float val)
    {
        if (field == null || field.key.NullOrEmpty())
            return;
        SetValueFromUI(field, new MEXY_SettingValue { f = val });
    }

    public void SetString(MEXY_SettingsField field, string val)
    {
        if (field == null || field.key.NullOrEmpty())
            return;
        SetValueFromUI(field, new MEXY_SettingValue { s = val });
    }

    public void SetFloatRange(MEXY_SettingsField field, FloatRange val)
    {
        if (field == null || field.key.NullOrEmpty())
            return;
        SetValueFromUI(field, new MEXY_SettingValue { fr = val });
    }

    public void SetIntRange(MEXY_SettingsField field, IntRange val)
    {
        if (field == null || field.key.NullOrEmpty())
            return;
        SetValueFromUI(field, new MEXY_SettingValue { ir = val });
    }

    // ---------- UI buffers（避免每个字段一个 Buffer 字段） ----------
    // key -> text buffer (for numeric input)
    private Dictionary<string, string> _buffers;

    private string GetBuffer(string key, string fallback = null)
    {
        _buffers ??= new Dictionary<string, string>();
        if (!_buffers.TryGetValue(key, out var s) || s == null)
        {
            s = fallback;
            _buffers[key] = s;
        }
        return s;
    }

    private void SetBuffer(string key, string value)
    {
        _buffers ??= new Dictionary<string, string>();
        _buffers[key] = value;
    }

    // ---------- Args parsing ----------
    // args item format: "k=v" or "k"
    private static bool TryGetArg(List<string> args, string k, out string v)
    {
        v = null;
        if (args == null || args.Count == 0 || k.NullOrEmpty())
            return false;

        for (int i = 0; i < args.Count; i++)
        {
            var s = args[i];
            if (s.NullOrEmpty())
                continue;

            int eq = s.IndexOf('=');
            if (eq < 0)
            {
                if (string.Equals(s.Trim(), k, StringComparison.OrdinalIgnoreCase))
                {
                    v = "true";
                    return true;
                }
                continue;
            }

            var key = s.Substring(0, eq).Trim();
            if (!string.Equals(key, k, StringComparison.OrdinalIgnoreCase))
                continue;

            v = s.Substring(eq + 1).Trim();
            return true;
        }
        return false;
    }

    private static bool GetArgBool(MEXY_SettingsField f, string k, bool fallback)
    {
        if (TryGetArg(f.args, k, out var v))
        {
            if (bool.TryParse(v, out var b))
                return b;
            if (v == "1")
                return true;
            if (v == "0")
                return false;
        }
        return fallback;
    }

    private static float GetArgFloat(MEXY_SettingsField f, string k, float fallback)
    {
        if (TryGetArg(f.args, k, out var v))
        {
            if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var x))
                return x;
        }
        return fallback;
    }

    private static int GetArgInt(MEXY_SettingsField f, string k, int fallback)
    {
        if (TryGetArg(f.args, k, out var v))
        {
            if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var x))
                return x;
        }
        return fallback;
    }

    private static string GetArgString(MEXY_SettingsField f, string k, string fallback)
    {
        if (TryGetArg(f.args, k, out var v))
            return v;
        return fallback;
    }

    // ---------- Label / tooltip helpers ----------
    private static string ResolveLabel(MEXY_SettingsField field)
    {
        if (!field.fieldLabelKey.NullOrEmpty())
            return field.fieldLabelKey.Translate(field.DefaultValueAsString()); // 如果 fieldLabelKey 不是翻译 key，也会原样返回（RimWorld Translate 的常见行为）
        return field.key ?? "<?>"; // 兜底
    }

    private static string ResolveTooltip(MEXY_SettingsField field)
    {
        if (!field.tooltipKey.NullOrEmpty())
            return field.tooltipKey.Translate();
        return null;
    }

    private void ApplyNodePreset(MEXY_SettingsNodeExtension ext)
    {
        var p = ext?.nodePresetDef;
        if (p == null)
            return;

        if (ext.baseNodeKey.NullOrEmpty() && !p.baseNodeKey.NullOrEmpty())
            ext.baseNodeKey = p.baseNodeKey;
        if (ext.baseOrder == 0 && p.baseOrder != 0)
            ext.baseOrder = p.baseOrder;

        if (ext.mainNodeKey.NullOrEmpty() && !p.mainNodeKey.NullOrEmpty())
            ext.mainNodeKey = p.mainNodeKey;
        if (ext.mainOrder == 0 && p.mainOrder != 0)
            ext.mainOrder = p.mainOrder;

        if (ext.specificNodeKey.NullOrEmpty() && !p.specificNodeKey.NullOrEmpty())
            ext.specificNodeKey = p.specificNodeKey;
        if (ext.specificOrder == 0 && p.specificOrder != 0)
            ext.specificOrder = p.specificOrder;

        if (ext.leafOrder == 0 && p.leafOrder != 0)
            ext.leafOrder = p.leafOrder;

        if (ext.leafLabelKey.NullOrEmpty() && !p.leafLabelKey.NullOrEmpty())
            ext.leafLabelKey = p.leafLabelKey;

        // ✅ 兼容旧字段：如果 ext.fieldPresetDefs 为空，但 ext.fieldPresetDef 有值，转成 list
        if (
            (ext.fieldPresetDefs == null || ext.fieldPresetDefs.Count == 0)
            && ext.fieldPresetDef != null
        )
            ext.fieldPresetDefs = new List<MEXY_FieldPresetDef> { ext.fieldPresetDef };

        // ✅ 从 nodePreset 注入（只在 ext 没写任何 preset 时才注入）
        if (
            (ext.fieldPresetDefs == null || ext.fieldPresetDefs.Count == 0)
            && p.fieldPresetDefs != null
            && p.fieldPresetDefs.Count > 0
        )
        {
            ext.fieldPresetDefs = new List<MEXY_FieldPresetDef>(p.fieldPresetDefs);
        }
    }

    // ---------- Conditional visibility via args ----------
    // args:
    //   showIf=Some.Key
    //   showIfBool=true/false (default true)
    private bool ShouldShowField(MEXY_SettingsField field)
    {
        if (field == null)
            return false;
        if (field.hide)
            return false;

        var showIfKey = GetArgString(field, "showIf", null);
        if (showIfKey.NullOrEmpty())
            return true;

        bool desired = GetArgBool(field, "showIfBool", true);

        // showIfKey 指向一个 Bool 字段（存储在 values 里）
        if (values != null && values.TryGetValue(showIfKey, out var v) && v != null)
        {
            // 如果目标字段不是 Bool，你也可以扩展为 string/enum 等判断；这里先按 bool 处理
            return v.b == desired;
        }

        // 没找到依赖字段：默认不隐藏（更宽容）
        return true;
    }

    // ---------- Entry point: draw all fields for a leaf ----------
    public void DrawFieldsForDef(Listing_Standard listing, List<MEXY_SettingsField> fields)
    {
        if (fields == null || fields.Count == 0)
            return;

        foreach (var field in fields.OrderBy(f => f.order))
        {
            if (!ShouldShowField(field))
                continue;
            DrawField(listing, field);
        }
    }

    // ---------- Core: draw one field ----------
    public void DrawField(Listing_Standard listing, MEXY_SettingsField field)
    {
        if (listing == null || field == null)
            return;

        // label + tooltip
        string label = ResolveLabel(field);
        string tooltip = ResolveTooltip(field);

        // 缩进（args: indent=1/2/3）
        int indent = GetArgInt(field, "indent", 0);
        if (indent > 0)
            listing.Indent(indent);

        try
        {
            switch (field.type)
            {
                case MEXY_SettingFieldType.Label:
                    DrawLabel(listing, label, tooltip, field);
                    break;

                case MEXY_SettingFieldType.Bool:
                    DrawBool(listing, field, label, tooltip);
                    break;

                case MEXY_SettingFieldType.Int:
                    DrawInt(listing, field, label, tooltip);
                    break;

                case MEXY_SettingFieldType.Float:
                    DrawFloat(listing, field, label, tooltip);
                    break;

                case MEXY_SettingFieldType.Percent:
                    DrawPercent(listing, field, label, tooltip);
                    break;

                case MEXY_SettingFieldType.FloatRange:
                    DrawFloatRange(listing, field, label, tooltip);
                    break;

                case MEXY_SettingFieldType.IntRange:
                    DrawIntRange(listing, field, label, tooltip);
                    break;

                case MEXY_SettingFieldType.Enum:
                    DrawEnum(listing, field, label, tooltip);
                    break;
            }
        }
        finally
        {
            if (indent > 0)
                listing.Outdent(indent);
        }
    }

    // ---------- Individual drawers ----------
    private void DrawLabel(
        Listing_Standard listing,
        string label,
        string tooltip,
        MEXY_SettingsField field
    )
    {
        // args:
        //   style=header / normal
        //   gap=6 (extra gap)
        string style = GetArgString(field, "style", "normal");
        if (style.Equals("header", StringComparison.OrdinalIgnoreCase))
            listing.Label(label, tooltip: tooltip);
        else
            listing.Label(label, tooltip: tooltip);

        float gap = GetArgFloat(field, "gap", 0f);
        if (!float.IsNaN(gap) && gap > 0f)
            listing.Gap(gap);
    }

    private void DrawBool(
        Listing_Standard listing,
        MEXY_SettingsField field,
        string label,
        string tooltip
    )
    {
        var v = GetValueOrDefault(field);
        bool cur = v?.b ?? field.defaultBool;

        bool next = cur;
        listing.CheckboxLabeled(label, ref next, tooltip);

        if (next != cur)
            SetBool(field, next);
    }

    private void DrawInt(
        Listing_Standard listing,
        MEXY_SettingsField field,
        string label,
        string tooltip
    )
    {
        var v = GetValueOrDefault(field);
        int cur = v?.i ?? field.defaultInt;

        // args:
        //   ui=text / slider (default text)
        //   min/max/step can be in field or args
        string ui = GetArgString(field, "ui", "text");

        if (ui.Equals("slider", StringComparison.OrdinalIgnoreCase))
        {
            int min = !float.IsNaN(field.min) ? (int)field.min : GetArgInt(field, "min", 0);
            int max = !float.IsNaN(field.max) ? (int)field.max : GetArgInt(field, "max", 100);

            int next = (int)listing.SliderLabeled(label, cur, min, max, tooltip: tooltip);
            if (next != cur)
                SetInt(field, next);
        }
        else
        {
            int minClamp = !float.IsNaN(field.min) ? Mathf.RoundToInt(field.min) : int.MinValue;
            int maxClamp = !float.IsNaN(field.max) ? Mathf.RoundToInt(field.max) : int.MaxValue;

            if (
                DrawIntTextDelayed(
                    listing,
                    field,
                    label,
                    tooltip,
                    cur,
                    minClamp,
                    maxClamp,
                    out var committed
                )
            )
            {
                SetInt(field, committed);
            }
        }
    }

    private void DrawFloat(
        Listing_Standard listing,
        MEXY_SettingsField field,
        string label,
        string tooltip
    )
    {
        var v = GetValueOrDefault(field);
        float cur = v?.f ?? field.defaultFloat;

        // args:
        //   ui=text / slider (default text)
        //   min/max/step can be in field or args
        string ui = GetArgString(field, "ui", "text");

        float min = !float.IsNaN(field.min) ? field.min : GetArgFloat(field, "min", 0f);
        float max = !float.IsNaN(field.max) ? field.max : GetArgFloat(field, "max", 1f);
        float step = !float.IsNaN(field.step) ? field.step : GetArgFloat(field, "step", 0f);

        if (ui.Equals("slider", StringComparison.OrdinalIgnoreCase))
        {
            float next = listing.SliderLabeled(label, cur, min, max, tooltip: tooltip);
            if (!float.IsNaN(step) && step > 0f)
                next = Mathf.Round(next / step) * step;

            if (!Mathf.Approximately(next, cur))
                SetFloat(field, next);
        }
        else
        {
            float minClamp = !float.IsNaN(field.min) ? field.min : float.NaN;
            float maxClamp = !float.IsNaN(field.max) ? field.max : float.NaN;

            bool clamp = GetArgBool(field, "clamp", false);
            float extraMin = clamp ? min : float.NaN;
            float extraMax = clamp ? max : float.NaN;

            if (
                DrawFloatTextDelayed(
                    listing,
                    field,
                    label,
                    tooltip,
                    cur,
                    minClamp,
                    maxClamp,
                    extraMin,
                    extraMax,
                    out var committed
                )
            )
            {
                if (!float.IsNaN(step) && step > 0f)
                    committed = Mathf.Round(committed / step) * step;

                if (!float.IsNaN(minClamp))
                    committed = Mathf.Max(committed, minClamp);
                if (!float.IsNaN(maxClamp))
                    committed = Mathf.Min(committed, maxClamp);
                if (clamp)
                {
                    if (!float.IsNaN(extraMin))
                        committed = Mathf.Max(committed, extraMin);
                    if (!float.IsNaN(extraMax))
                        committed = Mathf.Min(committed, extraMax);
                }

                if (!Mathf.Approximately(committed, cur))
                    SetFloat(field, committed);
            }
        }
    }

    private void DrawPercent(
        Listing_Standard listing,
        MEXY_SettingsField field,
        string label,
        string tooltip
    )
    {
        var v = GetValueOrDefault(field);
        float curStored = v?.f ?? field.defaultFloat;

        // 默认：存 0~1；显示 0~100
        // args:
        //   store01=true/false (default true)
        //   ui=text/slider (default slider)
        bool store01 = GetArgBool(field, "store01", true);
        string ui = GetArgString(field, "ui", "slider");

        float curDisplay = store01 ? (curStored * 100f) : curStored;

        // slider 默认 0~200（可改）
        float min = !float.IsNaN(field.min) ? field.min : GetArgFloat(field, "min", 0f);
        float max = !float.IsNaN(field.max) ? field.max : GetArgFloat(field, "max", 400f);
        float step = !float.IsNaN(field.step) ? field.step : GetArgFloat(field, "step", 1f);

        float nextDisplay;

        if (ui.Equals("text", StringComparison.OrdinalIgnoreCase))
        {
            string bufKey = field.key + "#p";
            string buf = GetBuffer(
                bufKey,
                curDisplay.ToString("0.##", CultureInfo.InvariantCulture)
            );

            listing.Label(label, tooltip: tooltip);
            nextDisplay = curDisplay;
            listing.TextFieldNumeric(ref nextDisplay, ref buf, float.MinValue, float.MaxValue);
            SetBuffer(bufKey, buf);
        }
        else
        {
            nextDisplay = listing.SliderLabeled(
                $"{label}: {curDisplay:0.##}%",
                curDisplay,
                min,
                max,
                tooltip: tooltip
            );
        }

        if (!float.IsNaN(step) && step > 0f)
            nextDisplay = Mathf.Round(nextDisplay / step) * step;

        float nextStored = store01 ? (nextDisplay / 100f) : nextDisplay;

        if (!Mathf.Approximately(nextStored, curStored))
            SetFloat(field, nextStored);
    }

    private void DrawFloatRange(
        Listing_Standard listing,
        MEXY_SettingsField field,
        string label,
        string tooltip
    )
    {
        var v = GetValueOrDefault(field);
        var cur = v != null ? v.fr : field.defaultFloatRange;

        // args:
        //   clamp=true
        bool clamp = GetArgBool(field, "clamp", false);
        float minClamp = GetArgFloat(field, "minClamp", float.NaN);
        float maxClamp = GetArgFloat(field, "maxClamp", float.NaN);

        listing.Label(label, tooltip: tooltip);

        // 两个输入框：min/max
        float a = cur.min;
        float b = cur.max;

        string bufAKey = field.key + "#fr_min";
        string bufBKey = field.key + "#fr_max";
        string bufA = GetBuffer(bufAKey, a.ToString("0.###", CultureInfo.InvariantCulture));
        string bufB = GetBuffer(bufBKey, b.ToString("0.###", CultureInfo.InvariantCulture));

        listing.TextFieldNumeric(ref a, ref bufA, float.MinValue, float.MaxValue);
        listing.TextFieldNumeric(ref b, ref bufB, float.MinValue, float.MaxValue);

        SetBuffer(bufAKey, bufA);
        SetBuffer(bufBKey, bufB);

        if (clamp)
        {
            if (!float.IsNaN(minClamp))
            {
                a = Mathf.Max(a, minClamp);
                b = Mathf.Max(b, minClamp);
            }
            if (!float.IsNaN(maxClamp))
            {
                a = Mathf.Min(a, maxClamp);
                b = Mathf.Min(b, maxClamp);
            }
        }

        if (b < a)
            (a, b) = (b, a);

        var next = new FloatRange(a, b);
        if (next.min != cur.min || next.max != cur.max)
            SetFloatRange(field, next);
    }

    private void DrawIntRange(
        Listing_Standard listing,
        MEXY_SettingsField field,
        string label,
        string tooltip
    )
    {
        var v = GetValueOrDefault(field);
        var cur = v != null ? v.ir : field.defaultIntRange;

        // args:
        //   clamp=true
        bool clamp = GetArgBool(field, "clamp", false);
        int minClamp = GetArgInt(field, "minClamp", int.MinValue);
        int maxClamp = GetArgInt(field, "maxClamp", int.MaxValue);

        listing.Label(label, tooltip: tooltip);

        int a = cur.min;
        int b = cur.max;

        string bufAKey = field.key + "#ir_min";
        string bufBKey = field.key + "#ir_max";
        string bufA = GetBuffer(bufAKey, a.ToString(CultureInfo.InvariantCulture));
        string bufB = GetBuffer(bufBKey, b.ToString(CultureInfo.InvariantCulture));

        listing.TextFieldNumeric(ref a, ref bufA, int.MinValue, int.MaxValue);
        listing.TextFieldNumeric(ref b, ref bufB, int.MinValue, int.MaxValue);

        SetBuffer(bufAKey, bufA);
        SetBuffer(bufBKey, bufB);

        if (clamp)
        {
            if (a < minClamp)
                a = minClamp;
            if (b < minClamp)
                b = minClamp;
            if (a > maxClamp)
                a = maxClamp;
            if (b > maxClamp)
                b = maxClamp;
        }

        if (b < a)
            (a, b) = (b, a);

        var next = new IntRange(a, b);
        if (next.min != cur.min || next.max != cur.max)
            SetIntRange(field, next);
    }

    private void DrawEnum(
        Listing_Standard listing,
        MEXY_SettingsField field,
        string label,
        string tooltip
    )
    {
        // args:
        //   options=Single|Burst|Auto
        //   labels=单发|点射|全自动   (可选)
        //   labelPct=0.5            (可选，ButtonTextLabeledPct 使用)
        // 默认值：field.defaultString

        var v = GetValueOrDefault(field);
        string cur = v?.s ?? field.defaultString ?? "";

        string optRaw = GetArgString(field, "options", null);
        if (optRaw.NullOrEmpty())
        {
            // 没有 options，就退化成显示当前值
            listing.Label($"{label}: {cur}", tooltip: tooltip);
            return;
        }

        var options = optRaw
            .Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => !s.NullOrEmpty())
            .ToList();
        if (options.Count == 0)
        {
            listing.Label($"{label}: {cur}", tooltip: tooltip);
            return;
        }

        // labels 可选：用于显示文本
        string labelsRaw = GetArgString(field, "labels", null);
        List<string> labels = null;
        if (!labelsRaw.NullOrEmpty())
            labels = labelsRaw
                .Split(new[] { '|' }, StringSplitOptions.None)
                .Select(s => s.Trim())
                .ToList();

        // 当前显示文本
        string curDisplay = ResolveEnumDisplay(cur, options, labels);

        // 用 ButtonTextLabeledPct 画一个 “label + button”
        float labelPct = GetArgFloat(field, "labelPct", 0.5f);

        if (listing.ButtonTextLabeledPct(label, curDisplay, labelPct, tooltip: tooltip))
        {
            var menu = BuildEnumMenu(field, options, labels);
            Find.WindowStack.Add(new FloatMenu(menu));
        }
    }

    private List<FloatMenuOption> BuildEnumMenu(
        MEXY_SettingsField field,
        List<string> options,
        List<string> labels
    )
    {
        var list = new List<FloatMenuOption>(options.Count);

        for (int i = 0; i < options.Count; i++)
        {
            string opt = options[i];
            string display =
                (labels != null && i < labels.Count && !labels[i].NullOrEmpty()) ? labels[i] : opt;

            list.Add(
                new FloatMenuOption(
                    display,
                    () =>
                    {
                        SetString(field, opt);
                    }
                )
            );
        }

        return list;
    }

    private static string ResolveEnumDisplay(string cur, List<string> options, List<string> labels)
    {
        int idx = options.IndexOf(cur);
        if (idx < 0)
            idx = 0;

        if (labels != null && idx < labels.Count && !labels[idx].NullOrEmpty())
            return labels[idx];

        return options[idx];
    }

    private int GetBaseOrder(string baseKey)
    {
        return (baseKey != null && _baseOrder != null && _baseOrder.TryGetValue(baseKey, out var o))
            ? o
            : 0;
    }

    private int GetMainOrder(string baseKey, string mainKey)
    {
        var k = (baseKey, mainKey);
        return (_mainOrder != null && _mainOrder.TryGetValue(k, out var o)) ? o : 0;
    }

    private int GetSpecificOrder(string baseKey, string mainKey, string specificKey)
    {
        var k = (baseKey, mainKey, specificKey);
        return (_specificOrder != null && _specificOrder.TryGetValue(k, out var o)) ? o : 0;
    }

    private static void SetMin<TKey>(Dictionary<TKey, int> dict, TKey key, int value)
    {
        if (dict == null)
            return;
        if (dict.TryGetValue(key, out var cur))
            dict[key] = Math.Min(cur, value);
        else
            dict[key] = value;
    }

    private static bool IsCommitKeyEvent()
    {
        if (Event.current == null)
            return false;
        if (Event.current.type != EventType.KeyDown)
            return false;
        return Event.current.keyCode == KeyCode.Return
            || Event.current.keyCode == KeyCode.KeypadEnter;
    }

    private static bool IsFocused(string controlName)
    {
        return GUI.GetNameOfFocusedControl() == controlName;
    }

    private bool DrawIntTextDelayed(
        Listing_Standard listing,
        MEXY_SettingsField field,
        string label,
        string tooltip,
        int curValue,
        int minClamp,
        int maxClamp,
        out int committedValue
    )
    {
        committedValue = curValue;

        // 1) buffer 只代表“正在编辑的文本”
        string bufKey = field.key + "#i";
        string buf = GetBuffer(bufKey, curValue.ToString(CultureInfo.InvariantCulture));

        // 2) 画 label
        listing.Label(label, tooltip: tooltip);

        // 3) 画 TextField（不要用 TextFieldNumeric，否则它会更积极地改你的 buf）
        string control = bufKey + "#ctrl";
        GUI.SetNextControlName(control);
        var rect = listing.GetRect(Text.LineHeight);
        string newBuf = Widgets.TextField(rect, buf);

        // 4) 保存 buffer（编辑阶段只做这个）
        if (newBuf != buf)
        {
            buf = newBuf;
            SetBuffer(bufKey, buf);
        }

        // 5) 判断是否提交：回车 或 失焦（上一帧 focused，这一帧不 focused）
        bool focusedNow = IsFocused(control);
        bool commitByEnter = focusedNow && IsCommitKeyEvent();
        // ↑ 这一句本身拿不到“上一帧”，所以下面用一个 focus cache 更稳（见下一段）

        // ——用 focus cache：key -> wasFocused
        _focusCache ??= new Dictionary<string, bool>();
        _focusCache.TryGetValue(control, out bool wasFocused);
        _focusCache[control] = focusedNow;

        bool commit = commitByEnter || (wasFocused && !focusedNow);

        if (!commit)
            return false;

        // 6) 提交时：允许空字符串 => 0（或 minClamp）
        int parsed;
        if (buf.NullOrEmpty())
        {
            parsed = 0;
        }
        else if (!int.TryParse(buf, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
        {
            // parse 失败：回滚到当前值（也可以选择置 0）
            parsed = curValue;
        }

        // 7) clamp
        if (parsed < minClamp)
            parsed = minClamp;
        if (parsed > maxClamp)
            parsed = maxClamp;

        committedValue = parsed;

        // 8) 提交后把 buffer 同步成最终值（这时候改字符串不会影响输入体验，因为已经提交了）
        buf = committedValue.ToString(CultureInfo.InvariantCulture);
        SetBuffer(bufKey, buf);

        // 9) 如果按了回车，吃掉事件，避免“回车触发别的控件”
        if (commitByEnter)
            Event.current.Use();

        return committedValue != curValue;
    }

    private bool DrawFloatTextDelayed(
        Listing_Standard listing,
        MEXY_SettingsField field,
        string label,
        string tooltip,
        float curValue,
        float minClamp,
        float maxClamp,
        float extraMin,
        float extraMax,
        out float committedValue
    )
    {
        committedValue = curValue;

        string bufKey = field.key + "#f";
        string buf = GetBuffer(bufKey, curValue.ToString("0.###", CultureInfo.InvariantCulture));

        listing.Label(label, tooltip: tooltip);

        string control = bufKey + "#ctrl";
        GUI.SetNextControlName(control);
        var rect = listing.GetRect(Text.LineHeight);
        string newBuf = Widgets.TextField(rect, buf);

        if (newBuf != buf)
        {
            buf = newBuf;
            SetBuffer(bufKey, buf);
        }

        _focusCache ??= new Dictionary<string, bool>();
        _focusCache.TryGetValue(control, out bool wasFocused);
        bool focusedNow = IsFocused(control);
        _focusCache[control] = focusedNow;

        bool commitByEnter = focusedNow && IsCommitKeyEvent();
        bool commitByDefocus = wasFocused && !focusedNow;
        bool commit = commitByEnter || commitByDefocus;

        if (!commit)
            return false;

        float parsed;
        if (buf.NullOrEmpty())
        {
            parsed = 0f;
        }
        else if (!float.TryParse(buf, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
        {
            parsed = curValue;
        }

        if (!float.IsNaN(minClamp))
            parsed = Mathf.Max(parsed, minClamp);
        if (!float.IsNaN(maxClamp))
            parsed = Mathf.Min(parsed, maxClamp);

        if (!float.IsNaN(extraMin))
            parsed = Mathf.Max(parsed, extraMin);
        if (!float.IsNaN(extraMax))
            parsed = Mathf.Min(parsed, extraMax);

        committedValue = parsed;

        buf = committedValue.ToString("0.###", CultureInfo.InvariantCulture);
        SetBuffer(bufKey, buf);

        if (commitByEnter)
            Event.current.Use();

        return !Mathf.Approximately(committedValue, curValue);
    }

    // 需要一个 focus cache 字典
    private Dictionary<string, bool> _focusCache;

    public void CommitAllEditingBuffers()
    {
        if (_buffers == null || _buffers.Count == 0)
            return;

        // 确保 schema 已就绪
        if (_schemaByKey == null)
            BuildSchemaIndex();

        // 收集 Range 的两端
        var frTemp = new Dictionary<string, (string a, string b)>();
        var irTemp = new Dictionary<string, (string a, string b)>();

        foreach (var kv in _buffers)
        {
            string bufKey = kv.Key;
            string text = kv.Value ?? "";

            int sharp = bufKey.LastIndexOf('#');
            if (sharp < 0)
                continue;

            string fieldKey = bufKey.Substring(0, sharp);
            string suffix = bufKey.Substring(sharp); // "#i" "#f" "#p" "#fr_min" ...

            if (!TryGetSchema(fieldKey, out var field) || field == null)
                continue;

            // Label/None 不提交
            if (
                field.type == MEXY_SettingFieldType.Label
                || field.type == MEXY_SettingFieldType.None
            )
                continue;

            switch (suffix)
            {
                case "#i":
                {
                    if (field.type != MEXY_SettingFieldType.Int)
                        break;

                    if (
                        !int.TryParse(
                            text,
                            NumberStyles.Integer,
                            CultureInfo.InvariantCulture,
                            out var parsed
                        )
                    )
                        parsed =
                            GetValueOrDefault(field, ensureStored: false)?.i ?? field.defaultInt;

                    // clamp by schema
                    if (!float.IsNaN(field.min))
                        parsed = Mathf.Max(parsed, Mathf.RoundToInt(field.min));
                    if (!float.IsNaN(field.max))
                        parsed = Mathf.Min(parsed, Mathf.RoundToInt(field.max));

                    SetValueFromUI(field, new MEXY_SettingValue { i = parsed });
                    break;
                }

                case "#f":
                {
                    if (field.type != MEXY_SettingFieldType.Float)
                        break;

                    if (
                        !float.TryParse(
                            text,
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out var parsed
                        )
                    )
                        parsed =
                            GetValueOrDefault(field, ensureStored: false)?.f ?? field.defaultFloat;

                    if (!float.IsNaN(field.min))
                        parsed = Mathf.Max(parsed, field.min);
                    if (!float.IsNaN(field.max))
                        parsed = Mathf.Min(parsed, field.max);

                    // step（如果你希望强制步进）
                    if (!float.IsNaN(field.step) && field.step > 0f)
                        parsed = Mathf.Round(parsed / field.step) * field.step;

                    SetValueFromUI(field, new MEXY_SettingValue { f = parsed });
                    break;
                }

                case "#p":
                {
                    if (field.type != MEXY_SettingFieldType.Percent)
                        break;

                    // 允许输入 "5%" 这种
                    var cleaned = text.Replace("%", "").Trim();

                    if (
                        !float.TryParse(
                            cleaned,
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out var display
                        )
                    )
                    {
                        float curStored =
                            GetValueOrDefault(field, ensureStored: false)?.f ?? field.defaultFloat;
                        bool store01Fallback = GetArgBool(field, "store01", true);
                        display = store01Fallback ? (curStored * 100f) : curStored;
                    }

                    // clamp/step 用 display 范围
                    float min = !float.IsNaN(field.min) ? field.min : 0f;
                    float max = !float.IsNaN(field.max) ? field.max : 200f;
                    if (!float.IsNaN(min))
                        display = Mathf.Max(display, min);
                    if (!float.IsNaN(max))
                        display = Mathf.Min(display, max);
                    if (!float.IsNaN(field.step) && field.step > 0f)
                        display = Mathf.Round(display / field.step) * field.step;

                    bool store01 = GetArgBool(field, "store01", true);
                    float stored = store01 ? (display / 100f) : display;

                    SetValueFromUI(field, new MEXY_SettingValue { f = stored });
                    break;
                }

                case "#fr_min":
                case "#fr_max":
                {
                    if (field.type != MEXY_SettingFieldType.FloatRange)
                        break;

                    if (!frTemp.TryGetValue(fieldKey, out var pair))
                        pair = (null, null);

                    if (suffix == "#fr_min")
                        pair.a = text;
                    else
                        pair.b = text;

                    frTemp[fieldKey] = pair;
                    break;
                }

                case "#ir_min":
                case "#ir_max":
                {
                    if (field.type != MEXY_SettingFieldType.IntRange)
                        break;

                    if (!irTemp.TryGetValue(fieldKey, out var pair))
                        pair = (null, null);

                    if (suffix == "#ir_min")
                        pair.a = text;
                    else
                        pair.b = text;

                    irTemp[fieldKey] = pair;
                    break;
                }
            }
        }

        // 统一提交 Range（需要两端）
        foreach (var kv in frTemp)
        {
            if (
                !TryGetSchema(kv.Key, out var field)
                || field.type != MEXY_SettingFieldType.FloatRange
            )
                continue;

            var cur = GetValueOrDefault(field, ensureStored: false)?.fr ?? field.defaultFloatRange;

            float a = cur.min,
                b = cur.max;

            if (!string.IsNullOrEmpty(kv.Value.a))
                float.TryParse(kv.Value.a, NumberStyles.Float, CultureInfo.InvariantCulture, out a);
            if (!string.IsNullOrEmpty(kv.Value.b))
                float.TryParse(kv.Value.b, NumberStyles.Float, CultureInfo.InvariantCulture, out b);

            if (!float.IsNaN(field.min))
            {
                a = Mathf.Max(a, field.min);
                b = Mathf.Max(b, field.min);
            }
            if (!float.IsNaN(field.max))
            {
                a = Mathf.Min(a, field.max);
                b = Mathf.Min(b, field.max);
            }
            if (b < a)
                (a, b) = (b, a);

            SetValueFromUI(field, new MEXY_SettingValue { fr = new FloatRange(a, b) });
        }

        foreach (var kv in irTemp)
        {
            if (
                !TryGetSchema(kv.Key, out var field)
                || field.type != MEXY_SettingFieldType.IntRange
            )
                continue;

            var cur = GetValueOrDefault(field, ensureStored: false)?.ir ?? field.defaultIntRange;

            int a = cur.min,
                b = cur.max;

            if (!string.IsNullOrEmpty(kv.Value.a))
                int.TryParse(kv.Value.a, NumberStyles.Integer, CultureInfo.InvariantCulture, out a);
            if (!string.IsNullOrEmpty(kv.Value.b))
                int.TryParse(kv.Value.b, NumberStyles.Integer, CultureInfo.InvariantCulture, out b);

            if (!float.IsNaN(field.min))
            {
                int mn = Mathf.RoundToInt(field.min);
                a = Mathf.Max(a, mn);
                b = Mathf.Max(b, mn);
            }
            if (!float.IsNaN(field.max))
            {
                int mx = Mathf.RoundToInt(field.max);
                a = Mathf.Min(a, mx);
                b = Mathf.Min(b, mx);
            }
            if (b < a)
                (a, b) = (b, a);

            SetValueFromUI(field, new MEXY_SettingValue { ir = new IntRange(a, b) });
        }
    }
}
