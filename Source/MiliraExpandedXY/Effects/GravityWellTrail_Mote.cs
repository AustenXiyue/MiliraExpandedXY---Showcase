using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Effects;

[StaticConstructorOnStartup]
public class GravityWellTrail_Mote : Mote
{
    private const float MinLength = 0.01f;
    private const float StartTrimDistance = 0.75f;
    private const float LaserTrailAlpha = 0.8f;
    private const float LaserTrailWidthMultiplier = 10f;
    private const int LaserTrailRenderQueue = 9901;
    private static readonly Material LaserTrailMaterial = MaterialPool.MatFrom(
        "MiliraExpandedXY/Effect/WhiteLaserSEME",
        ShaderDatabase.MoteGlow,
        LaserTrailRenderQueue
    );

    private readonly MaterialPropertyBlock propertyBlock = new();
    private Vector3 start;
    private Vector3 end;
    private float width = 0.3f;
    private float refraction;
    private float impactRefraction;
    private int holdTicks;
    private int fadeTicks;
    private int ticksSinceRelease;
    private bool initialized;
    private bool released;

    protected override bool EndOfLife => released && ticksSinceRelease >= holdTicks + fadeTicks;

    internal void Initialize(Vector3 start, Vector3 end, float width)
    {
        this.start = start.Yto0();
        this.end = end.Yto0();
        this.width = Mathf.Max(0.01f, width);
        initialized = true;
        UpdateDrawData();
    }

    internal void UpdateTrail(Vector3 currentEnd, float refraction)
    {
        if (released)
            return;

        end = currentEnd.Yto0();
        this.refraction = refraction;
        UpdateDrawData();
    }

    internal void Release(float finalRefraction, int holdTicks, int fadeTicks)
    {
        released = true;
        refraction = finalRefraction;
        impactRefraction = finalRefraction;
        this.holdTicks = Mathf.Max(0, holdTicks);
        this.fadeTicks = Mathf.Max(1, fadeTicks);
        ticksSinceRelease = 0;
        UpdateDrawData();
    }

    protected override void Tick()
    {
        if (released)
        {
            ticksSinceRelease++;
            if (ticksSinceRelease > holdTicks)
            {
                float progress = Mathf.Clamp01((ticksSinceRelease - holdTicks) / (float)fadeTicks);
                refraction = Mathf.Lerp(impactRefraction, 0f, progress);
            }
        }

        base.Tick();
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (!initialized)
            return;

        Vector3 rawVector = (end - start).Yto0();
        float rawLength = rawVector.magnitude;
        float trimDistance = rawLength > MinLength
            ? Mathf.Min(StartTrimDistance, rawLength - MinLength)
            : 0f;
        Vector3 drawStart = trimDistance > 0f
            ? start + rawVector.normalized * trimDistance
            : start;
        Vector3 vector = (end - drawStart).Yto0();
        float length = Mathf.Max(MinLength, vector.magnitude);
        float angle = vector.sqrMagnitude > 0.0001f ? vector.AngleFlat() : exactRotation;
        Vector3 center = drawStart + vector * 0.5f;
        center.y = DrawPos.y;
        Quaternion rotation = Quaternion.Euler(0f, angle - 90f, 0f);
        Quaternion laserRotation = vector.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(vector)
            : Quaternion.Euler(0f, angle, 0f);
        Matrix4x4 matrix = Matrix4x4.TRS(
            center,
            rotation,
            new Vector3(length, 1f, width)
        );

        propertyBlock.SetColor(ShaderPropertyIDs.Color, Color.white);
        propertyBlock.SetFloat("_Refraction", refraction);
        Graphics.DrawMesh(MeshPool.plane10, matrix, Graphic.MatSingleFor(this), 0, null, 0, propertyBlock);

        float alpha = LaserTrailAlpha;
        if (released && ticksSinceRelease > holdTicks)
        {
            alpha *= 1f - Mathf.Clamp01((ticksSinceRelease - holdTicks) / (float)fadeTicks);
        }

        if (alpha <= 0f)
            return;

        propertyBlock.SetColor(ShaderPropertyIDs.Color, new Color(0.25f, 0.85f, 1f, alpha));
        Matrix4x4 laserMatrix = Matrix4x4.TRS(
            center,
            laserRotation,
            new Vector3(width * LaserTrailWidthMultiplier, 1f, length)
        );
        Graphics.DrawMesh(MeshPool.plane10, laserMatrix, LaserTrailMaterial, 0, null, 0, propertyBlock);
    }

    private void UpdateDrawData()
    {
        Vector3 vector = (end - start).Yto0();
        exactPosition = start + vector * 0.5f;
        exactPosition.y = def.Altitude;
        if (vector.sqrMagnitude > 0.0001f)
            exactRotation = vector.AngleFlat() - 90f;
    }
}
