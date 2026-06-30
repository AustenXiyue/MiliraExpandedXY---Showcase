using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY;

public class MEXY_NodePresetDef : Def
{
    public string baseNodeKey;
    public int baseOrder;

    public string mainNodeKey;
    public int mainOrder;

    public string specificNodeKey;
    public int specificOrder;

    public int leafOrder;
    public string leafLabelKey;

    // ✅ 改为多个 preset，可组合
    public List<MEXY_FieldPresetDef> fieldPresetDefs;

    public List<string> defaultFieldArgs;
}
