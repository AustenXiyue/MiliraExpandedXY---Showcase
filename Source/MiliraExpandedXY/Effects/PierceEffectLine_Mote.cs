using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Effects;

[StaticConstructorOnStartup]
public class PierceEffectLine_Mote : Mote
{
    private const float MinLength = 0.01f;
    private const float MaxAlpha = 0.4f;
    private const int HoldTicks = 30;
    private const int FadeOutTicks = 30;
    private const float TexturePixels = 1024f;
    private const float EndGapPixels = 265f;
    private const float SideGapPixels = 437f;
    private const float LengthGapCompensation = TexturePixels / (TexturePixels - EndGapPixels * 2f);
    private const float WidthGapCompensation = TexturePixels / (TexturePixels - SideGapPixels * 2f) / 4f;
    private const float WidthToLength = 0.18f;
    private const float MinWidth = 3f;
    private const float MaxWidth = 10f;
    private const int SpaceSlashCutRenderQueue = 9902;
    private const float SpaceSlashCutMinIntensity = 1f;
    private const float SpaceSlashCutMaxIntensity = 2f;
    private const float SpaceSlashCutOffsetPixels = 50f;
    private const float SpaceSlashCutSeamPixels = 0f;
    private const float SpaceSlashCutEdgeFadePixels = 5f;
    private const float SpaceSlashCutEndFadePixels = 45f;

    private static Material spaceSlashCutMaterial;
    private static bool spaceSlashCutMaterialLoaded;
    private static bool spaceSlashCutShaderMissingLogged;
    private readonly MaterialPropertyBlock propertyBlock = new();
    private readonly MaterialPropertyBlock spaceSlashCutPropertyBlock = new();
    private Vector3 start;
    private Vector3 end;
    private int ageTicks;
    private int fadeOutStartTick = -1;
    private bool initialized;
    private bool manualFadeOut;
    private float spaceSlashCutIntensity = SpaceSlashCutMaxIntensity;
    private float spaceSlashCutInvertSides;
    private bool spaceSlashCutIntensityRampEnabled;
    private int spaceSlashCutIntensityRampStartAgeTick;
    private int spaceSlashCutIntensityRampDurationTicks = 1;
    private float spaceSlashCutIntensityRampStartScale;
    private float spaceSlashCutIntensityRampEndScale = 1f;
    private bool spaceSlashCutSecondIntensityRampEnabled;
    private int spaceSlashCutSecondIntensityRampStartAgeTick;
    private int spaceSlashCutSecondIntensityRampDurationTicks = 1;
    private float spaceSlashCutSecondIntensityRampStartScale;
    private float spaceSlashCutSecondIntensityRampEndScale = 1f;
    private int spaceSlashCutFadeOutDelayTicks;
    private int spaceSlashCutRenderQueue = SpaceSlashCutRenderQueue;
    private bool spaceSlashCutRampDrivesOffsetPixels;
    private float spaceSlashCutOffsetPixelScale = 1f;
    private bool drawPierceLine = true;
    private float pierceLineWidthScale = 1f;
    private float widthScale = 1f;

    protected int AgeTicks => ageTicks;
    protected virtual float CurrentLengthScale => 1f;
    internal bool DrawSpaceSlashCut { get; set; }

    internal void RandomizeSpaceSlashCut()
    {
        spaceSlashCutIntensity = Rand.Range(SpaceSlashCutMinIntensity, SpaceSlashCutMaxIntensity);
        spaceSlashCutInvertSides = Rand.Chance(0.5f) ? 1f : 0f;
    }

    internal void ConfigureSpaceSlashCutIntensityRamp(int startAgeTick, int durationTicks)
    {
        ConfigureSpaceSlashCutIntensityRamp(startAgeTick, durationTicks, 0f, 1f);
    }

    internal void ConfigureSpaceSlashCutIntensityRamp(
        int startAgeTick,
        int durationTicks,
        float startScale,
        float endScale
    )
    {
        spaceSlashCutIntensityRampEnabled = true;
        spaceSlashCutIntensityRampStartAgeTick = Mathf.Max(0, startAgeTick);
        spaceSlashCutIntensityRampDurationTicks = Mathf.Max(1, durationTicks);
        spaceSlashCutIntensityRampStartScale = Mathf.Max(0f, startScale);
        spaceSlashCutIntensityRampEndScale = Mathf.Max(0f, endScale);
    }

    internal void ConfigureSpaceSlashCutSecondIntensityRamp(
        int startAgeTick,
        int durationTicks,
        float startScale,
        float endScale
    )
    {
        spaceSlashCutSecondIntensityRampEnabled = true;
        spaceSlashCutSecondIntensityRampStartAgeTick = Mathf.Max(0, startAgeTick);
        spaceSlashCutSecondIntensityRampDurationTicks = Mathf.Max(1, durationTicks);
        spaceSlashCutSecondIntensityRampStartScale = Mathf.Max(0f, startScale);
        spaceSlashCutSecondIntensityRampEndScale = Mathf.Max(0f, endScale);
    }

    internal void ConfigureSpaceSlashCut(
        float intensity,
        float invertSides,
        bool drawPierceLine,
        int renderQueue
    )
    {
        spaceSlashCutIntensity = Mathf.Max(0f, intensity);
        spaceSlashCutInvertSides = Mathf.Clamp01(invertSides);
        this.drawPierceLine = drawPierceLine;
        spaceSlashCutRenderQueue = Mathf.Max(0, renderQueue);
    }

    internal void ConfigureSpaceSlashCutFadeOutDelay(int delayTicks)
    {
        spaceSlashCutFadeOutDelayTicks = Mathf.Max(0, delayTicks);
    }

    internal void ConfigureSpaceSlashCutRampTarget(bool driveOffsetPixels)
    {
        spaceSlashCutRampDrivesOffsetPixels = driveOffsetPixels;
    }

    internal void ConfigureSpaceSlashCutOffsetPixelScale(float scale)
    {
        spaceSlashCutOffsetPixelScale = Mathf.Max(0f, scale);
    }

    internal void ConfigureWidthScale(float scale)
    {
        widthScale = Mathf.Max(0.01f, scale);
    }

    internal void ConfigurePierceLineVisible(bool visible)
    {
        drawPierceLine = visible;
    }

    internal void ConfigurePierceLineWidthScale(float scale)
    {
        pierceLineWidthScale = Mathf.Max(0.01f, scale);
    }

    private static Material SpaceSlashCutMaterial
    {
        get
        {
            if (!spaceSlashCutMaterialLoaded)
            {
                spaceSlashCutMaterialLoaded = true;
                Shader shader = GravityWellLoader.FindShaderInModBundles(
                    "XiyueCustomShader/SpaceSlashCut"
                );
                if (shader != null)
                {
                    spaceSlashCutMaterial = new Material(shader)
                    {
                        name = "MEXY_SpaceSlashCutPierceEffect",
                        renderQueue = SpaceSlashCutRenderQueue,
                    };
                }
                else if (!spaceSlashCutShaderMissingLogged)
                {
                    spaceSlashCutShaderMissingLogged = true;
                }
            }

            return spaceSlashCutMaterial;
        }
    }

    protected override bool EndOfLife =>
        manualFadeOut
            ? fadeOutStartTick >= 0
                && ageTicks
                    >= fadeOutStartTick
                        + FadeOutTicks
                        + (DrawSpaceSlashCut ? spaceSlashCutFadeOutDelayTicks : 0)
            : ageTicks
                >= HoldTicks
                    + FadeOutTicks
                    + (DrawSpaceSlashCut ? spaceSlashCutFadeOutDelayTicks : 0);

    internal void Initialize(Vector3 start, Vector3 end) => Initialize(start, end, false);

    internal void Initialize(Vector3 start, Vector3 end, bool manualFadeOut)
    {
        ageTicks = 0;
        fadeOutStartTick = -1;
        this.manualFadeOut = manualFadeOut;
        spaceSlashCutIntensityRampEnabled = false;
        spaceSlashCutIntensityRampStartScale = 0f;
        spaceSlashCutIntensityRampEndScale = 1f;
        spaceSlashCutSecondIntensityRampEnabled = false;
        spaceSlashCutSecondIntensityRampStartScale = 0f;
        spaceSlashCutSecondIntensityRampEndScale = 1f;
        spaceSlashCutFadeOutDelayTicks = 0;
        spaceSlashCutRenderQueue = SpaceSlashCutRenderQueue;
        spaceSlashCutRampDrivesOffsetPixels = false;
        spaceSlashCutOffsetPixelScale = 1f;
        drawPierceLine = true;
        pierceLineWidthScale = 1f;
        UpdateLine(start, end);
    }

    internal void UpdateLine(Vector3 start, Vector3 end)
    {
        this.start = start.Yto0();
        this.end = end.Yto0();
        initialized = true;
        Vector3 vector = (this.end - this.start).Yto0();
        exactPosition = this.start + vector * 0.5f;
        exactPosition.y = def.Altitude;
        if (vector.sqrMagnitude > 0.0001f)
        {
            exactRotation = vector.AngleFlat();
        }
    }

    internal void BeginFadeOut()
    {
        manualFadeOut = true;
        if (fadeOutStartTick < 0)
        {
            fadeOutStartTick = ageTicks;
        }
    }

    protected override void Tick()
    {
        ageTicks++;
        base.Tick();
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (!initialized)
        {
            return;
        }

        Vector3 vector = (end - start).Yto0();
        float length = vector.magnitude;
        float currentLengthScale = Mathf.Clamp(CurrentLengthScale, 0f, 1f);
        float visibleLength = length * currentLengthScale;
        if (visibleLength < MinLength)
        {
            return;
        }

        float alpha = MaxAlpha;
        if (manualFadeOut)
        {
            if (fadeOutStartTick >= 0)
            {
                alpha *= 1f - Mathf.Clamp01((ageTicks - fadeOutStartTick) / (float)FadeOutTicks);
            }
        }
        else if (ageTicks > HoldTicks)
        {
            alpha *= 1f - Mathf.Clamp01((ageTicks - HoldTicks) / (float)FadeOutTicks);
        }

        float spaceSlashAlpha = alpha;
        if (DrawSpaceSlashCut && spaceSlashCutFadeOutDelayTicks > 0)
        {
            spaceSlashAlpha = MaxAlpha;
            if (manualFadeOut)
            {
                if (fadeOutStartTick >= 0)
                {
                    int fadeStartTick = fadeOutStartTick + spaceSlashCutFadeOutDelayTicks;
                    spaceSlashAlpha *= 1f
                        - Mathf.Clamp01((ageTicks - fadeStartTick) / (float)FadeOutTicks);
                }
            }
            else if (ageTicks > HoldTicks + spaceSlashCutFadeOutDelayTicks)
            {
                int fadeStartTick = HoldTicks + spaceSlashCutFadeOutDelayTicks;
                spaceSlashAlpha *= 1f
                    - Mathf.Clamp01((ageTicks - fadeStartTick) / (float)FadeOutTicks);
            }
        }

        if (alpha <= 0f && (!DrawSpaceSlashCut || spaceSlashAlpha <= 0f))
        {
            return;
        }

        Vector3 center = start + vector * 0.5f;
        center.y = DrawPos.y;
        float drawLength = visibleLength * LengthGapCompensation;
        float drawWidth =
            Mathf.Clamp(visibleLength * WidthToLength, MinWidth, MaxWidth)
            * WidthGapCompensation
            * widthScale;

        Matrix4x4 matrix = Matrix4x4.TRS(
            center,
            Quaternion.LookRotation(vector),
            new Vector3(drawWidth, 1f, drawLength)
        );

        if (DrawSpaceSlashCut && spaceSlashAlpha > 0f)
        {
            Material spaceSlashMaterial = SpaceSlashCutMaterial;
            if (spaceSlashMaterial != null)
            {
                spaceSlashMaterial.renderQueue = spaceSlashCutRenderQueue;
                Matrix4x4 spaceSlashMatrix = Matrix4x4.TRS(
                    center,
                    Quaternion.LookRotation(vector) * Quaternion.Euler(0f, 90f, 0f),
                    new Vector3(drawLength, 1f, drawWidth)
                );
                float intensityRampScale = spaceSlashCutIntensityRampEnabled
                    ? Mathf.Lerp(
                        spaceSlashCutIntensityRampStartScale,
                        spaceSlashCutIntensityRampEndScale,
                        Mathf.Clamp01(
                            (ageTicks - spaceSlashCutIntensityRampStartAgeTick)
                                / (float)spaceSlashCutIntensityRampDurationTicks
                        )
                    )
                    : 1f;
                if (spaceSlashCutSecondIntensityRampEnabled)
                {
                    float secondRampScale = Mathf.Lerp(
                        spaceSlashCutSecondIntensityRampStartScale,
                        spaceSlashCutSecondIntensityRampEndScale,
                        Mathf.Clamp01(
                            (ageTicks - spaceSlashCutSecondIntensityRampStartAgeTick)
                                / (float)spaceSlashCutSecondIntensityRampDurationTicks
                        )
                    );
                    intensityRampScale = Mathf.Max(intensityRampScale, secondRampScale);
                }
                spaceSlashCutPropertyBlock.Clear();
                spaceSlashCutPropertyBlock.SetFloat(
                    "_Intensity",
                    spaceSlashCutIntensity
                        * (spaceSlashCutRampDrivesOffsetPixels ? 1f : intensityRampScale)
                        * Mathf.Clamp01(spaceSlashAlpha / MaxAlpha)
                );
                spaceSlashCutPropertyBlock.SetFloat(
                    "_OffsetPixels",
                    SpaceSlashCutOffsetPixels
                        * spaceSlashCutOffsetPixelScale
                        * (spaceSlashCutRampDrivesOffsetPixels ? intensityRampScale : 1f)
                );
                spaceSlashCutPropertyBlock.SetFloat("_SeamPixels", SpaceSlashCutSeamPixels);
                spaceSlashCutPropertyBlock.SetFloat(
                    "_EdgeFadePixels",
                    SpaceSlashCutEdgeFadePixels
                );
                spaceSlashCutPropertyBlock.SetFloat("_EndFadePixels", SpaceSlashCutEndFadePixels);
                spaceSlashCutPropertyBlock.SetFloat("_InvertSides", spaceSlashCutInvertSides);
                Graphics.DrawMesh(
                    MeshPool.plane10,
                    spaceSlashMatrix,
                    spaceSlashMaterial,
                    0,
                    null,
                    0,
                    spaceSlashCutPropertyBlock
                );
            }
        }

        if (drawPierceLine && alpha > 0f)
        {
            Color color = Graphic?.color ?? Color.white;
            color.a *= alpha;
            propertyBlock.SetColor(ShaderPropertyIDs.Color, color);
            Matrix4x4 pierceLineMatrix = Matrix4x4.TRS(
                center,
                Quaternion.LookRotation(vector),
                new Vector3(drawWidth * pierceLineWidthScale, 1f, drawLength)
            );
            Graphics.DrawMesh(
                MeshPool.plane10,
                pierceLineMatrix,
                Graphic.MatSingleFor(this),
                0,
                null,
                0,
                propertyBlock
            );
        }
    }
}

public class ScythePierceEffectLine_Mote : PierceEffectLine_Mote
{
    private const int GrowthTicks = 4;
    private const float InitialLengthScale = 0.1f;

    protected override float CurrentLengthScale
    {
        get
        {
            float t = Mathf.Clamp01(AgeTicks / (float)GrowthTicks);
            float easedT = 1f - ((1f - t) * (1f - t));
            return Mathf.Lerp(InitialLengthScale, 1f, easedT);
        }
    }
}
