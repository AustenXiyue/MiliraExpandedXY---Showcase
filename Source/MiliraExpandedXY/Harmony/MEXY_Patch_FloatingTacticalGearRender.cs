using HarmonyLib;
using MiliraExpandedXY;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Harmony;

[HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.RenderAsPack))]
public static class MEXY_Patch_FloatingTacticalGearRender
{
    public static void Postfix(Apparel apparel, ref bool __result)
    {
        ApparelLayerDef layer = apparel?.def?.apparel?.LastLayer;
        if (!__result && (layer == Defof_MEXY.MEXY_FloatingTacticalGear || layer == Defof_MEXY.MEXY_IntegratedTacticalGear))
        {
            __result = true;
        }
    }
}
