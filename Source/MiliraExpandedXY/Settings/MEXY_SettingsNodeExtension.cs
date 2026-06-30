using System.Collections.Generic;
using System.Globalization;
using Verse;
using Verse.Noise;

namespace MiliraExpandedXY
{
    public enum MEXY_SettingFieldType
    {
        None,
        Bool,
        Int,
        Float,
        Percent, // 本质 float，但显示/解析为 0~100 或 0~1 由你定
        FloatRange, // "0.2~0.8" 这种
        IntRange,
        Enum, // 用 string 存 enum 名称（或 defName）
        Label, // 纯文本/分隔符（可选）
    }

    public class MEXY_SettingsField
    {
        public bool hasDefaultChanged;
        public bool hasOrder;

        /// <summary>
        /// 字段短 ID（稳定）。最终 key = "{stableKey}.{fieldId}"
        /// 例："projectileExplosive_Range"
        /// </summary>
        public string fieldId;

        /// <summary>
        /// 运行时生成出来的全局 key。不要在 XML 里手写。
        /// </summary>
        public string key;

        public string fieldLabelKey;
        public string tooltipKey;

        public MEXY_SettingFieldType type;

        public bool defaultBool;
        public int defaultInt;
        public float defaultFloat;
        public string defaultString;

        public FloatRange defaultFloatRange;
        public IntRange defaultIntRange;

        public List<string> args = new();

        public float min = float.NaN;
        public float max = float.NaN;
        public float step = float.NaN;

        public string showIfKey;
        public bool showIfBool = true;

        public int order = 0;
        public bool hide = false;

        public string DefaultValueAsString()
        {
            return type switch
            {
                MEXY_SettingFieldType.Bool => defaultBool.ToString().ToLowerInvariant(),

                MEXY_SettingFieldType.Int => defaultInt.ToString(CultureInfo.InvariantCulture),

                MEXY_SettingFieldType.Float => defaultFloat.ToString(
                    "0.00",
                    CultureInfo.InvariantCulture
                ),

                MEXY_SettingFieldType.Percent => (defaultFloat * 100f).ToString(
                    "0.##",
                    CultureInfo.InvariantCulture
                ) + "%",

                MEXY_SettingFieldType.FloatRange => string.Concat(
                    defaultFloatRange.min.ToString("0.00", CultureInfo.InvariantCulture),
                    "~",
                    defaultFloatRange.max.ToString("0.00", CultureInfo.InvariantCulture)
                ),

                MEXY_SettingFieldType.IntRange => string.Concat(
                    defaultIntRange.min.ToString(CultureInfo.InvariantCulture),
                    "~",
                    defaultIntRange.max.ToString(CultureInfo.InvariantCulture)
                ),

                MEXY_SettingFieldType.Enum => defaultString ?? string.Empty,

                _ => string.Empty,
            };
        }
    }

    public class MEXY_SettingsNodeExtension : DefModExtension
    {
        public MEXY_NodePresetDef nodePresetDef;

        // ✅ 新：支持多个（Def 上直接写）
        public List<MEXY_FieldPresetDef> fieldPresetDefs;
        public MEXY_FieldPresetDef fieldPresetDef; // XML 里直接写 <fieldPresetDef>Projectile_BasicV1</fieldPresetDef>

        public bool disablePreset = false;
        public string baseNodeKey;
        public int baseOrder = 0; // ✅ NEW

        public string mainNodeKey;
        public int mainOrder = 0;

        public string specificNodeKey;
        public int specificOrder = 0;

        public int leafOrder = 0;

        public string leafLabelKey;
        public bool hideInSettings = false;

        /// <summary>
        /// 稳定前缀：用于存档/读取定位。
        /// 强烈建议你显式写，避免 defName 改动导致 key 变化。
        /// 例："HammerLux"
        /// </summary>
        public string stableKey;

        public List<MEXY_SettingsField> fields;
    }

    public class MEXY_SettingValue : IExposable
    {
        public MEXY_SettingFieldType type;

        public bool b;
        public int i;
        public float f;

        public string s;

        public FloatRange fr;
        public IntRange ir;

        public void ExposeData()
        {
            Scribe_Values.Look(ref type, "type", MEXY_SettingFieldType.Float);

            // union 全部写没问题：不依赖 type，也不会坏；只是略冗余，但最稳。
            Scribe_Values.Look(ref b, "b", false);
            Scribe_Values.Look(ref i, "i", 0);
            Scribe_Values.Look(ref f, "f", 0f);

            Scribe_Values.Look(ref s, "s", null);

            Scribe_Values.Look(ref fr, "fr", default);
            Scribe_Values.Look(ref ir, "ir", default);
        }

        public MEXY_SettingValue() { }

        public static MEXY_SettingValue FromDefault(MEXY_SettingsField field)
        {
            var v = new MEXY_SettingValue { type = field.type };

            switch (field.type)
            {
                case MEXY_SettingFieldType.Bool:
                    v.b = field.defaultBool;
                    break;

                case MEXY_SettingFieldType.Int:
                    v.i = field.defaultInt;
                    break;

                case MEXY_SettingFieldType.Float:
                case MEXY_SettingFieldType.Percent:
                    v.f = field.defaultFloat;
                    break;

                case MEXY_SettingFieldType.FloatRange:
                    v.fr = field.defaultFloatRange;
                    break;

                case MEXY_SettingFieldType.IntRange:
                    v.ir = field.defaultIntRange;
                    break;

                case MEXY_SettingFieldType.Enum:
                    v.s = field.defaultString;
                    break;

                case MEXY_SettingFieldType.Label:
                default:
                    break;
            }

            return v;
        }
    }
}
