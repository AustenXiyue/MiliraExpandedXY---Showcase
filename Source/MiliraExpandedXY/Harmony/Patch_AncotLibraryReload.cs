using HarmonyLib;
using AncotLibrary;
using MiliraExpandedXY;
using Verse;

namespace MiliraExpandedXY.Harmony
{
    [HarmonyPatch(typeof(CompApparelReloadable_Custom), nameof(CompApparelReloadable_Custom.ReloadFrom))]
    public static class Patch_CompApparelReloadable_Custom_ReloadFrom
    {
        public static bool Prefix(CompApparelReloadable_Custom __instance, Thing ammo)
        {
            // 如果是我们的组件且使用新充电逻辑，则使用自定义方法
            if (__instance is MEXY_SharedChargeGizmoComp comp && comp.PropsTyped.chargesPerAmmo > 0)
            {
                comp.ReloadFromCustom(ammo);
                return false; // 跳过原方法
            }
            return true; // 执行原方法
        }
    }

    [HarmonyPatch(typeof(CompApparelReloadable_Custom), nameof(CompApparelReloadable_Custom.NeedsReload))]
    public static class Patch_CompApparelReloadable_Custom_NeedsReload
    {
        public static bool Prefix(CompApparelReloadable_Custom __instance, bool allowForcedReload, ref bool __result)
        {
            // 如果是我们的组件且使用新充电逻辑，则使用自定义方法
            if (__instance is MEXY_SharedChargeGizmoComp comp && comp.PropsTyped.chargesPerAmmo > 0)
            {
                __result = comp.NeedsReloadCustom(allowForcedReload);
                return false; // 跳过原方法
            }
            return true; // 执行原方法
        }
    }

    [HarmonyPatch(typeof(CompApparelReloadable_Custom), nameof(CompApparelReloadable_Custom.MinAmmoNeeded))]
    public static class Patch_CompApparelReloadable_Custom_MinAmmoNeeded
    {
        public static bool Prefix(CompApparelReloadable_Custom __instance, bool allowForcedReload, ref int __result)
        {
            // 如果是我们的组件且使用新充电逻辑，则使用自定义方法
            if (__instance is MEXY_SharedChargeGizmoComp comp && comp.PropsTyped.chargesPerAmmo > 0)
            {
                __result = comp.GetMinAmmoNeededCustom(allowForcedReload);
                return false; // 跳过原方法
            }
            return true; // 执行原方法
        }
    }

    [HarmonyPatch(typeof(CompApparelReloadable_Custom), nameof(CompApparelReloadable_Custom.MaxAmmoNeeded))]
    public static class Patch_CompApparelReloadable_Custom_MaxAmmoNeeded
    {
        public static bool Prefix(CompApparelReloadable_Custom __instance, bool allowForcedReload, ref int __result)
        {
            // 如果是我们的组件且使用新充电逻辑，则使用自定义方法
            if (__instance is MEXY_SharedChargeGizmoComp comp && comp.PropsTyped.chargesPerAmmo > 0)
            {
                __result = comp.GetMaxAmmoNeededCustom(allowForcedReload);
                return false; // 跳过原方法
            }
            return true; // 执行原方法
        }
    }
}
