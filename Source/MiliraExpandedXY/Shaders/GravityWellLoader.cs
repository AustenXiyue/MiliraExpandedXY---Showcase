using System.IO;
using System.Linq;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY
{
    [StaticConstructorOnStartup]
    internal static class GravityWellLoader
    {
        internal const string XiyueCustomShaderPrefix = "XiyueCustomShader";

        internal static Material GravityMat;
        internal static Material HexShieldMat;

        internal static Shader GravityWellShader { get; private set; }
        internal static Shader HexShieldShader { get; private set; }

        internal static Shader FindShaderInModBundles(string requestedPath)
        {
            ModContentPack ourMod = (MiliraExpandedXY.Instance as Mod)?.Content;
            ourMod ??= LoadedModManager.RunningModsListForReading
                .FirstOrDefault(m => m.PackageIdPlayerFacing == "XiyueYM.MiliraExpandedXY.Dev");
            if (ourMod?.assetBundles?.loadedAssetBundles == null)
            {
                return null;
            }

            string nameToMatch = requestedPath;
            if (requestedPath.Contains(XiyueCustomShaderPrefix))
            {
                int idx = requestedPath.IndexOf(XiyueCustomShaderPrefix, System.StringComparison.OrdinalIgnoreCase);
                int start = idx + XiyueCustomShaderPrefix.Length;
                if (start < requestedPath.Length && requestedPath[start] == '/')
                {
                    start++;
                }

                nameToMatch = start < requestedPath.Length ? requestedPath.Substring(start) : requestedPath;
            }

            foreach (AssetBundle bundle in ourMod.assetBundles.loadedAssetBundles)
            {
                if (bundle == null)
                {
                    continue;
                }

                Shader[] shaders = bundle.LoadAllAssets<Shader>();
                if (shaders == null)
                {
                    continue;
                }

                foreach (Shader shader in shaders)
                {
                    if (shader == null)
                    {
                        continue;
                    }

                    if (string.Equals(shader.name, nameToMatch, System.StringComparison.OrdinalIgnoreCase)
                        || string.Equals(shader.name, requestedPath, System.StringComparison.OrdinalIgnoreCase)
                        || string.Equals(shader.name, "Custom/" + nameToMatch, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return shader;
                    }
                }
            }

            return null;
        }

        internal static Material FindMaterialInModBundles(string requestedPathOrName)
        {
            if (string.IsNullOrEmpty(requestedPathOrName))
            {
                return null;
            }

            foreach (AssetBundle loadedBundle in AssetBundle.GetAllLoadedAssetBundles())
            {
                Material material = FindMaterialInBundle(loadedBundle, requestedPathOrName);
                if (material != null)
                {
                    return material;
                }
            }

            AssetBundle gravityBundle = GetOrLoadBundle("gravitywell");
            return FindMaterialInBundle(gravityBundle, requestedPathOrName);
        }

        static GravityWellLoader()
        {
            AssetBundle gravityBundle = GetOrLoadBundle("gravitywell");
            if (gravityBundle != null)
            {
                GravityMat = gravityBundle.LoadAsset<Material>("GravityWellMaterial")
                    ?? gravityBundle.LoadAsset<Material>("Assets/Shader/GravityWellMaterial");
                if (GravityMat != null)
                {
                    GravityWellShader = GravityMat.shader;
                }

                if (GravityWellShader == null)
                {
                    Shader[] shaders = gravityBundle.LoadAllAssets<Shader>();
                    if (shaders != null && shaders.Length > 0)
                    {
                        GravityWellShader = shaders[0];
                    }
                }
            }

            LoadHexShieldAssets();
        }

        static AssetBundle GetOrLoadBundle(string bundleName)
        {
            AssetBundle loadedBundle = AssetBundle.GetAllLoadedAssetBundles()
                .FirstOrDefault(x => string.Equals(x.name, bundleName, System.StringComparison.OrdinalIgnoreCase));
            if (loadedBundle != null)
            {
                return loadedBundle;
            }

            string rootDir = (MiliraExpandedXY.Instance as Mod)?.Content?.RootDir
                ?? Path.Combine(GenFilePaths.ModsFolderPath, "MiliraExpandedXY");
            string bundlePath = Path.Combine(rootDir, "Data", "AssetBundles", bundleName);
            return File.Exists(bundlePath) ? AssetBundle.LoadFromFile(bundlePath) : null;
        }

        static void LoadHexShieldAssets()
        {
            HexShieldMat = FindMaterialInLoadedBundles("MAT_HexShield_Final")
                ?? FindMaterialInLoadedBundles("ShieldTestMat 5");

            if (HexShieldMat == null)
            {
                HexShieldMat = LoadHexShieldMaterial(GetOrLoadBundle("hexshield"))
                    ?? LoadHexShieldMaterial(GetOrLoadBundle("gravitywell"));
            }

            if (HexShieldMat != null)
            {
                ApplyHexShieldInspectorDefaults(HexShieldMat);
                HexShieldShader = HexShieldMat.shader;
            }
        }

        static Material FindMaterialInLoadedBundles(string materialName)
        {
            foreach (AssetBundle loadedBundle in AssetBundle.GetAllLoadedAssetBundles())
            {
                Material material = FindMaterialInBundle(loadedBundle, materialName);
                if (material != null)
                {
                    return material;
                }
            }

            return null;
        }

        static Material LoadHexShieldMaterial(AssetBundle bundle)
        {
            if (bundle == null)
            {
                return null;
            }

            return FindMaterialInBundle(bundle, "MAT_HexShield_Final")
                ?? FindMaterialInBundle(bundle, "ShieldTestMat 5")
                ?? bundle.LoadAsset<Material>("Assets/Shader/MAT_HexShield_Final")
                ?? bundle.LoadAsset<Material>("Assets/Shader/ShieldTestMat 5");
        }

        static Material FindMaterialInBundle(AssetBundle bundle, string materialName)
        {
            Material material = bundle.LoadAsset<Material>(materialName);
            if (material != null)
            {
                return material;
            }

            Material[] materials = bundle.LoadAllAssets<Material>();
            if (materials == null)
            {
                return null;
            }

            foreach (Material candidate in materials)
            {
                if (candidate != null && string.Equals(candidate.name, materialName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }

            return null;
        }

        static void ApplyHexShieldInspectorDefaults(Material material)
        {
            SetColor("_LineColor", new Color(0.25f, 0.85f, 1.6f, 1f));
            SetColor("_GlowColor", new Color(0.35f, 0.95f, 2f, 1f));
            SetColor("_RimColor", new Color(0.5f, 1f, 2f, 1f));
            SetColor("_FaceColor", new Color(0.07843137f, 0.38039216f, 1f, 1f));
            SetColor("_OuterHaloColor", new Color(0.25f, 0.85f, 2.4f, 1f));
            SetColor("_BandColor", new Color(0.45f, 1.15f, 2.8f, 1f));
            SetColor("_HitColor", new Color(0.65f, 1.25f, 3.2f, 1f));

            SetFloat("_FaceAlpha", 0.3f);
            SetFloat("_Fade", 0f);
            SetFloat("_Radius", 0.808f);
            SetFloat("_EdgeFeather", 0.062f);
            SetFloat("_Aspect", 1f);

            SetFloat("_HexScale", 7.5f);
            SetFloat("_LineWidth", 0.001f);
            SetFloat("_LineSoftness", 0.003f);
            SetFloat("_LineBrightness", 0f);
            SetFloat("_LineAlpha", 0f);
            SetFloat("_GlowWidth", 0.167f);
            SetFloat("_GlowIntensity", 4.48f);
            SetFloat("_GlowAlpha", 1f);
            SetFloat("_GlowFalloff", 3.34f);
            SetFloat("_HexContrastPower", 1f);

            SetFloat("_VertexGlowSize", 0.045f);
            SetFloat("_VertexGlowIntensity", 2f);
            SetFloat("_VertexGlowAlpha", 0.55f);

            SetVector("_FlowDirection", new Vector4(1f, 1f, 0f, 0f));
            SetFloat("_FlowSpeed", 0.25f);
            SetFloat("_PatternRotation", 0f);

            SetFloat("_RimWidth", 0.5f);
            SetFloat("_RimIntensity", 0.8f);
            SetFloat("_RimPower", 8f);

            SetFloat("_OuterHaloWidth", 0.303f);
            SetFloat("_OuterHaloInnerOverlap", 0.3f);
            SetFloat("_OuterHaloIntensity", 1.6f);
            SetFloat("_OuterHaloAlpha", 0.28f);
            SetFloat("_OuterHaloPower", 2.2f);

            SetFloat("_BandSpeed", 0.23f);
            SetFloat("_BandCoreWidth", 0.093f);
            SetFloat("_BandFadeWidth", 0.271f);
            SetFloat("_BandIntensity", 0.68f);
            SetFloat("_BandAlpha", 0.84f);
            SetFloat("_BandFresnelIntensity", 1.52f);
            SetFloat("_BandFresnelPower", 4.86f);
            SetFloat("_BandFresnelAlpha", 1.16f);
            SetFloat("_BandFresnelUseRotatedNormal", 0f);
            SetFloat("_BandPhaseOffset", 0.073f);

            SetFloat("_MicroHexDensity", 4.7f);
            SetFloat("_MicroInset", 0.077f);
            SetFloat("_MicroPlateGap", 0.055f);
            SetFloat("_MicroPlateFeather", 0.08f);
            SetFloat("_MicroPlateCenterPower", 8f);
            SetFloat("_MicroPlateIntensity", 1.49f);
            SetFloat("_MicroGlowIntensity", 16f);
            SetFloat("_MicroAlpha", 0.55f);
            SetVector("_MicroFlowDirection", Vector4.zero);
            SetFloat("_MicroFlowScale", 0.1f);
            SetFloat("_MicroFlowSpeed", 0f);
            SetFloat("_MicroFlowStrength", 0f);
            SetFloat("_MicroFlowContrast", 0.2f);

            SetFloat("_HitUseRotatedNormal", 0f);
            SetFloat("_HitRadius", 0.28f);
            SetFloat("_HitFeather", 0.075f);
            SetFloat("_HitRingWidth", 0.055f);
            SetFloat("_HitSectorHalfAngle", 58f);
            SetFloat("_HitSectorSoftness", 16f);
            SetFloat("_HitSectorStrength", 1f);
            SetFloat("_HitMicroSectorStrength", 0.25f);
            SetFloat("_HitCenterRadiusRatio", 0.28f);
            SetFloat("_HitCenterIntensity", 2f);
            SetFloat("_HitEdgeIntensity", 4.5f);
            SetFloat("_HitFresnelIntensity", 5f);
            SetFloat("_HitFresnelPower", 3.2f);
            SetFloat("_HitLineBoost", 1.35f);
            SetFloat("_HitMicroReveal", 1f);
            SetFloat("_HitMicroBoost", 1.8f);
            SetFloat("_HitAlpha", 0.75f);

            SetFloat("_SurfaceRotX", 0f);
            SetFloat("_SurfaceRotY", 0f);
            SetFloat("_SurfaceRotZ", 0f);
            SetVector("_AutoRotate", Vector4.zero);
            material.renderQueue = MapMaterialRenderQueues.OrbitalBeam + 1;

            void SetFloat(string propertyName, float value)
            {
                if (material.HasProperty(propertyName))
                {
                    material.SetFloat(propertyName, value);
                }
            }

            void SetVector(string propertyName, Vector4 value)
            {
                if (material.HasProperty(propertyName))
                {
                    material.SetVector(propertyName, value);
                }
            }

            void SetColor(string propertyName, Color value)
            {
                if (material.HasProperty(propertyName))
                {
                    material.SetColor(propertyName, value);
                }
            }
        }
    }
}
