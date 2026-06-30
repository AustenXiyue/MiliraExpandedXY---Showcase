using HarmonyLib;
using MiliraExpandedXY;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Harmony
{
    /// <summary>
    /// 当请求的 shader 路径包含 "XiyueCustomShader" 时，从本 mod 的 AssetBundle 中按名称查找 shader，
    /// 不依赖 RimWorld 的 Assets/Data/ModFolder/Shaders/ 路径约定，适配发布后玩家本地文件夹名不一致的情况。
    /// 同时兼容旧路径 "GravityWell" / "Custom/GravityWell"。
    /// </summary>
    [HarmonyPatch(typeof(ShaderDatabase), "TryLoadShader")]
    public static class Patch_ShaderDatabase_TryLoadShader
    {
        public static bool Prefix(string shaderPath, ref Shader result, ref bool __result)
        {
            Shader ours = null;

            if (shaderPath != null && shaderPath.IndexOf(GravityWellLoader.XiyueCustomShaderPrefix, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ours = GravityWellLoader.FindShaderInModBundles(shaderPath);
            }
            else if (shaderPath == "GravityWell" || shaderPath == "Custom/GravityWell")
            {
                ours = GravityWellLoader.GravityWellShader;
            }

            if (ours == null)
            {
                return true;
            }

            result = ours;
            __result = true;
            return false;
        }
    }
}
