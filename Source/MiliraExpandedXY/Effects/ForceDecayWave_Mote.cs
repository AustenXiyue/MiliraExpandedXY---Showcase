using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Effects;

public class ForceDecayWave_Mote : Mote
{
    private const int FadeInTicks = 6;
    private const int SolidTicks = 6;
    private const int FadeOutTicks = 18;
    public const int LifetimeTicks = FadeInTicks + SolidTicks + FadeOutTicks;
    private const float VisibleDiameterCompensation = 1.45f;

    private readonly MaterialPropertyBlock propertyBlock = new();
    private float startDiameter = 1f;
    private float endDiameter = 1f;
    private int ageTicks;
    private bool initialized;

    protected override bool EndOfLife => ageTicks >= LifetimeTicks;

    internal void Initialize(float startDiameter, float endDiameter)
    {
        this.startDiameter = Mathf.Max(0.1f, startDiameter);
        this.endDiameter = Mathf.Max(this.startDiameter, endDiameter);
        ageTicks = 0;
        Scale = this.startDiameter;
        initialized = true;
    }

    protected override void Tick()
    {
        float progress = Mathf.Clamp01(ageTicks / (float)LifetimeTicks);
        Scale = Mathf.Lerp(startDiameter, endDiameter, progress);
        ageTicks++;
        base.Tick();
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (!initialized)
        {
            return;
        }

        float progress = Mathf.Clamp01(ageTicks / (float)LifetimeTicks);
        float diameter = Mathf.Lerp(startDiameter, endDiameter, progress) * VisibleDiameterCompensation;
        float alpha;
        if (ageTicks < FadeInTicks)
        {
            alpha = Mathf.Clamp01(ageTicks / (float)FadeInTicks);
        }
        else if (ageTicks < FadeInTicks + SolidTicks)
        {
            alpha = 1f;
        }
        else
        {
            alpha = 1f - Mathf.Clamp01((ageTicks - FadeInTicks - SolidTicks) / (float)FadeOutTicks);
        }

        drawLoc.y = AltitudeLayer.LightingOverlay.AltitudeFor();
        Color color = Graphic?.color ?? Color.white;
        color.a *= alpha;
        propertyBlock.SetColor(ShaderPropertyIDs.Color, color);
        Matrix4x4 matrix = Matrix4x4.TRS(
            drawLoc,
            Quaternion.Euler(0f, exactRotation, 0f),
            new Vector3(diameter, 1f, diameter)
        );
        Graphics.DrawMesh(MeshPool.plane10, matrix, Graphic.MatSingleFor(this), 0, null, 0, propertyBlock);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref startDiameter, "startDiameter", 1f);
        Scribe_Values.Look(ref endDiameter, "endDiameter", 1f);
        Scribe_Values.Look(ref ageTicks, "ageTicks", 0);
        Scribe_Values.Look(ref initialized, "initialized", false);
    }
}
