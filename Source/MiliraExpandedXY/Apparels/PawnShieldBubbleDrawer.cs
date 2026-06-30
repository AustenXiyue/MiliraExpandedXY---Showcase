using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Apparels;

[StaticConstructorOnStartup]
internal static class PawnShieldBubbleDrawer
{
    private const int MaxShaderHits = 8;
    private const float PawnShieldAltitudeOffset = 0.035f;
    private const float ShieldDrawRadiusScale = 1.5f;
    private const float ShieldBreathCycleSeconds = 6f;
    private const float ShieldBreathAlphaMin = 0.1f;
    private const float ShieldBreathAlphaMax = 1f;

    internal static readonly Color DefaultDroneShieldColor = new(0.2f, 0.4f, 0.6f, 1f);
    internal const float DefaultDroneShieldSize = 1.55f * 1.35f;

    private static readonly Material BubbleMat = MaterialPool.MatFrom(
        "MiliraExpandedXY/Shield_Core/ShieldBubbleArcho",
        ShaderDatabase.Transparent,
        renderQueue: 3200
    );

    private static readonly MaterialPropertyBlock PropertyBlock = new();
    private static readonly Vector4[] EmptyHitVectors = new Vector4[MaxShaderHits];

    private static readonly int LineColorId = Shader.PropertyToID("_LineColor");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    private static readonly int VertexGlowColorId = Shader.PropertyToID("_VertexGlowColor");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int FaceColorId = Shader.PropertyToID("_FaceColor");
    private static readonly int OuterHaloColorId = Shader.PropertyToID("_OuterHaloColor");
    private static readonly int BandColorId = Shader.PropertyToID("_BandColor");
    private static readonly int HitColorId = Shader.PropertyToID("_HitColor");
    private static readonly int ShaderTimeId = Shader.PropertyToID("_ShaderTime");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int BandSpeedId = Shader.PropertyToID("_BandSpeed");
    private static readonly int BandCoreWidthId = Shader.PropertyToID("_BandCoreWidth");
    private static readonly int BandFadeWidthId = Shader.PropertyToID("_BandFadeWidth");
    private static readonly int BandAlphaId = Shader.PropertyToID("_BandAlpha");
    private static readonly int BandIntensityId = Shader.PropertyToID("_BandIntensity");
    private static readonly int BandFresnelPowerId = Shader.PropertyToID("_BandFresnelPower");
    private static readonly int BandFresnelAlphaId = Shader.PropertyToID("_BandFresnelAlpha");
    private static readonly int BandFresnelIntensityId = Shader.PropertyToID("_BandFresnelIntensity");
    private static readonly int BandFresnelUseRotatedNormalId = Shader.PropertyToID("_BandFresnelUseRotatedNormal");
    private static readonly int BandPhaseOffsetId = Shader.PropertyToID("_BandPhaseOffset");
    private static readonly int FaceAlphaId = Shader.PropertyToID("_FaceAlpha");
    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private static readonly int EdgeFeatherId = Shader.PropertyToID("_EdgeFeather");
    private static readonly int SuppressEdgeFeatherProtrusionsId = Shader.PropertyToID("_SuppressEdgeFeatherProtrusions");
    private static readonly int AspectId = Shader.PropertyToID("_Aspect");
    private static readonly int HexScaleId = Shader.PropertyToID("_HexScale");
    private static readonly int LineWidthId = Shader.PropertyToID("_LineWidth");
    private static readonly int LineSoftnessId = Shader.PropertyToID("_LineSoftness");
    private static readonly int LineBrightnessId = Shader.PropertyToID("_LineBrightness");
    private static readonly int LineAlphaId = Shader.PropertyToID("_LineAlpha");
    private static readonly int GlowWidthId = Shader.PropertyToID("_GlowWidth");
    private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");
    private static readonly int GlowAlphaId = Shader.PropertyToID("_GlowAlpha");
    private static readonly int GlowFalloffId = Shader.PropertyToID("_GlowFalloff");
    private static readonly int HexContrastPowerId = Shader.PropertyToID("_HexContrastPower");
    private static readonly int HexSphericalProjectionId = Shader.PropertyToID("_HexSphericalProjection");
    private static readonly int VertexGlowSizeId = Shader.PropertyToID("_VertexGlowSize");
    private static readonly int VertexGlowIntensityId = Shader.PropertyToID("_VertexGlowIntensity");
    private static readonly int VertexGlowAlphaId = Shader.PropertyToID("_VertexGlowAlpha");
    private static readonly int RimWidthId = Shader.PropertyToID("_RimWidth");
    private static readonly int RimIntensityId = Shader.PropertyToID("_RimIntensity");
    private static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
    private static readonly int OuterHaloWidthId = Shader.PropertyToID("_OuterHaloWidth");
    private static readonly int OuterHaloInnerOverlapId = Shader.PropertyToID("_OuterHaloInnerOverlap");
    private static readonly int OuterHaloIntensityId = Shader.PropertyToID("_OuterHaloIntensity");
    private static readonly int OuterHaloAlphaId = Shader.PropertyToID("_OuterHaloAlpha");
    private static readonly int OuterHaloPowerId = Shader.PropertyToID("_OuterHaloPower");
    private static readonly int MicroAlphaId = Shader.PropertyToID("_MicroAlpha");
    private static readonly int HitCountId = Shader.PropertyToID("_HitCount");
    private static readonly int HitDirsId = Shader.PropertyToID("_HitDirs");
    private static readonly int HitDataId = Shader.PropertyToID("_HitData");
    private static readonly int HitTangentsId = Shader.PropertyToID("_HitTangents");

    internal static void DrawPawnBubble(Pawn pawn, float size, Color color, Vector3 offset)
    {
        if (pawn == null || !pawn.Spawned)
        {
            return;
        }

        Vector3 drawPos = pawn.Drawer.DrawPos;
        drawPos.y = AltitudeLayer.MetaOverlays.AltitudeFor() + PawnShieldAltitudeOffset;
        drawPos += offset;
        DrawBubbleAt(drawPos, size, color);
    }

    internal static void DrawShieldCoreBubble(
        Pawn pawn,
        float size,
        Vector3 offset,
        ShieldCoreHexShieldPalette palette,
        Vector4[] hitDirs,
        Vector4[] hitData,
        Vector4[] hitTangents,
        int hitCount,
        Color fallbackColor
    )
    {
        if (pawn == null || !pawn.Spawned)
        {
            return;
        }

        Material material = GravityWellLoader.HexShieldMat;
        if (material == null)
        {
            DrawPawnBubble(pawn, size, fallbackColor, offset);
            return;
        }

        Vector3 drawPos = pawn.Drawer.DrawPos;
        drawPos.y = AltitudeLayer.MetaOverlays.AltitudeFor() + PawnShieldAltitudeOffset;
        drawPos += offset;
        float scaledSize = size * ShieldDrawRadiusScale;
        Vector3 scale = new(scaledSize, 1f, scaledSize);
        Matrix4x4 matrix = Matrix4x4.TRS(drawPos, Quaternion.identity, scale);
        float shaderTime = Find.TickManager.TicksGame / 60f;
        float breathCycle = Mathf.Repeat(shaderTime / ShieldBreathCycleSeconds, 1f);
        float breathProgress = breathCycle < 0.5f ? breathCycle * 2f : (1f - breathCycle) * 2f;
        float breathAlpha = Mathf.Lerp(
            ShieldBreathAlphaMin,
            ShieldBreathAlphaMax,
            EasingUtility.EaseInOutQuad(breathProgress)
        );

        PropertyBlock.Clear();
        if (palette == ShieldCoreHexShieldPalette.Resonance)
        {
            PropertyBlock.SetColor(LineColorId, new Color(3.635f, 3.387f, 0f, 1f));
            PropertyBlock.SetColor(GlowColorId, new Color(1.681f, 0.625f, 0f, 1f));
            PropertyBlock.SetColor(RimColorId, new Color(1.999966f, 0.502609f, 0.51308f, 1f));
            PropertyBlock.SetColor(FaceColorId, new Color(1f, 0.10196079f, 0.07843138f, 1f));
            PropertyBlock.SetColor(OuterHaloColorId, new Color(2.358f, 0.198f, 0f, 1f));
            PropertyBlock.SetColor(BandColorId, new Color(2.8f, 0.42f, 0.22f, 1f));
            PropertyBlock.SetColor(HitColorId, new Color(3f, 0.62f, 0.34f, 1f));
        }
        else
        {
            PropertyBlock.SetColor(LineColorId, new Color(0f, 3.368607f, 3.63505f, 1f));
            PropertyBlock.SetColor(GlowColorId, new Color(0f, 0.522572f, 3.564687f, 1f));
            PropertyBlock.SetColor(RimColorId, new Color(0f, 1.369981f, 2.670066f, 1f));
            PropertyBlock.SetColor(FaceColorId, new Color(0.07843137f, 0.3372549f, 1f, 1f));
            PropertyBlock.SetColor(OuterHaloColorId, new Color(0f, 0.241334f, 1.646241f, 1f));
            PropertyBlock.SetColor(BandColorId, new Color(0.45f, 1.15f, 2.8f, 1f));
            PropertyBlock.SetColor(HitColorId, new Color(0.65f, 1.25f, 3.2f, 1f));
        }

        PropertyBlock.SetFloat(ShaderTimeId, shaderTime);
        PropertyBlock.SetFloat(FadeId, 0f);
        PropertyBlock.SetFloat(BandSpeedId, 0f);
        PropertyBlock.SetFloat(BandCoreWidthId, 0f);
        PropertyBlock.SetFloat(BandFadeWidthId, 0f);
        PropertyBlock.SetFloat(BandIntensityId, 0f);
        PropertyBlock.SetFloat(BandAlphaId, 0.84f * breathAlpha);
        PropertyBlock.SetFloat(BandFresnelIntensityId, 1.52f);
        PropertyBlock.SetFloat(BandFresnelPowerId, 4.86f);
        PropertyBlock.SetFloat(BandFresnelAlphaId, 1.16f * breathAlpha);
        PropertyBlock.SetFloat(BandFresnelUseRotatedNormalId, 0f);
        PropertyBlock.SetFloat(BandPhaseOffsetId, 0.073f);
        PropertyBlock.SetFloat(FaceAlphaId, 0.22f * breathAlpha);
        PropertyBlock.SetFloat(RadiusId, 0.735f);
        PropertyBlock.SetFloat(EdgeFeatherId, 0.062f);
        PropertyBlock.SetFloat(SuppressEdgeFeatherProtrusionsId, 1f);
        PropertyBlock.SetFloat(AspectId, 1f);
        PropertyBlock.SetFloat(HexScaleId, 2.4f);
        PropertyBlock.SetFloat(LineWidthId, 0.0213f);
        PropertyBlock.SetFloat(LineSoftnessId, 0.0228f);
        PropertyBlock.SetFloat(LineBrightnessId, 5.51f);
        PropertyBlock.SetFloat(LineAlphaId, breathAlpha);
        PropertyBlock.SetFloat(GlowWidthId, 0.144f);
        PropertyBlock.SetFloat(GlowIntensityId, 1f);
        PropertyBlock.SetFloat(GlowAlphaId, breathAlpha);
        PropertyBlock.SetFloat(GlowFalloffId, 1.54f);
        PropertyBlock.SetFloat(HexContrastPowerId, 8f);
        PropertyBlock.SetFloat(HexSphericalProjectionId, 1f);
        PropertyBlock.SetFloat(VertexGlowSizeId, 0.001f);
        PropertyBlock.SetFloat(VertexGlowIntensityId, 0f);
        PropertyBlock.SetFloat(VertexGlowAlphaId, 0f);
        PropertyBlock.SetFloat(RimWidthId, 0.5f);
        PropertyBlock.SetFloat(RimIntensityId, 0f);
        PropertyBlock.SetFloat(RimPowerId, 8f);
        PropertyBlock.SetFloat(OuterHaloWidthId, 0.3f);
        PropertyBlock.SetFloat(OuterHaloInnerOverlapId, 0.3f);
        PropertyBlock.SetFloat(OuterHaloIntensityId, 1.6f);
        PropertyBlock.SetFloat(OuterHaloAlphaId, 0.22f * breathAlpha);
        PropertyBlock.SetFloat(OuterHaloPowerId, 2.2f);
        PropertyBlock.SetFloat(MicroAlphaId, 0.45f * breathAlpha);

        int count = Mathf.Clamp(hitCount, 0, MaxShaderHits);
        PropertyBlock.SetFloat(HitCountId, count);
        PropertyBlock.SetVectorArray(HitDirsId, hitDirs ?? EmptyHitVectors);
        PropertyBlock.SetVectorArray(HitDataId, hitData ?? EmptyHitVectors);
        PropertyBlock.SetVectorArray(HitTangentsId, hitTangents ?? EmptyHitVectors);

        Graphics.DrawMesh(
            MeshPool.plane10,
            matrix,
            material,
            0,
            null,
            0,
            PropertyBlock,
            false,
            false,
            false
        );
    }

    internal static bool HasVisibleApparelShield(Pawn pawn)
    {
        if (pawn?.apparel?.WornApparel == null)
        {
            return false;
        }

        for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
        {
            ShieldCore_Main_CompShield shield = pawn.apparel.WornApparel[i].TryGetComp<ShieldCore_Main_CompShield>();
            if (shield != null && shield.ShieldState == ShieldState.Active)
            {
                return true;
            }
        }

        return false;
    }

    public static void DrawBubbleAt(Vector3 drawPos, float size, Color color)
    {
        float angle = Rand.Range(0f, 360f);
        float scaledSize = size * ShieldDrawRadiusScale;
        Vector3 scale = new(scaledSize, 1f, scaledSize);
        Matrix4x4 matrix = Matrix4x4.TRS(drawPos, Quaternion.AngleAxis(angle, Vector3.up), scale);
        float shaderTime = Find.TickManager.TicksGame / 60f;
        float breathCycle = Mathf.Repeat(shaderTime / ShieldBreathCycleSeconds, 1f);
        float breathProgress = breathCycle < 0.5f ? breathCycle * 2f : (1f - breathCycle) * 2f;
        float breathAlpha = Mathf.Lerp(
            ShieldBreathAlphaMin,
            ShieldBreathAlphaMax,
            EasingUtility.EaseInOutQuad(breathProgress)
        );
        color.a *= breathAlpha;
        PropertyBlock.Clear();
        PropertyBlock.SetColor("_Color", color);
        Graphics.DrawMesh(
            MeshPool.plane10,
            matrix,
            BubbleMat,
            0,
            null,
            0,
            PropertyBlock,
            false,
            false,
            false
        );
    }
}
