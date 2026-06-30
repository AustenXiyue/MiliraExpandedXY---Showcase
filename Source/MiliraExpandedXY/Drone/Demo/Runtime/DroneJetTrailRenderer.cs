using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Demo;

internal sealed class DroneJetTrailRenderer
{
    private struct TrailPoint
    {
        public Vector3 Position;
        public int Tick;
        public float Power;

        public TrailPoint(Vector3 position, int tick, float power)
        {
            Position = position;
            Tick = tick;
            Power = power;
        }
    }

    private readonly List<TrailPoint> points = new();
    private readonly List<Vector3> vertices = new();
    private readonly List<Vector2> uvs = new();
    private readonly List<Color> colors = new();
    private readonly List<int> triangles = new();
    private readonly MaterialPropertyBlock propertyBlock = new();

    private Mesh mesh;
    private Material material;
    private string materialPath;
    private int materialRenderQueue;
    private int lastSampleTick = -999999;
    private bool meshReady;

    public bool HasActiveTrail => points.Count > 0;

    public void Clear()
    {
        points.Clear();
        vertices.Clear();
        uvs.Clear();
        colors.Clear();
        triangles.Clear();
        mesh?.Clear();
        lastSampleTick = -999999;
        meshReady = false;
    }

    public void Tick(
        CompProperties_DemoDroneRuntime props,
        Vector3 nozzleWorldPos,
        float visualPower,
        int nowTick,
        float bodyScale
    )
    {
        meshReady = false;
        if (props == null || !props.jetMainTrailEnabled)
        {
            Clear();
            return;
        }

        string texPath = props.jetMainTrailTexPath;
        if (string.IsNullOrWhiteSpace(texPath))
        {
            Clear();
            return;
        }

        int holdTicks = Mathf.Max(0, props.jetMainTrailHoldTicks);
        int fadeTicks = Mathf.Max(1, props.jetMainTrailFadeTicks);
        int totalTicks = holdTicks + fadeTicks;
        float power = Mathf.Clamp01(visualPower * Mathf.Max(0f, props.jetMainTrailLengthPowerMultiplier));
        bool active = power > Mathf.Max(0f, props.jetMainTrailMinPower);
        if (active && ShouldSample(nozzleWorldPos, nowTick, props))
        {
            AddPoint(nozzleWorldPos, nowTick, power, Mathf.Max(2, props.jetMainTrailMaxPoints));
        }

        for (int i = points.Count - 1; i >= 0; i--)
        {
            if (nowTick - points[i].Tick > totalTicks)
            {
                points.RemoveAt(i);
            }
        }

        if (points.Count < 2)
        {
            return;
        }

        Vector2 baselineJetMainDrawSize = new(2.5f, 2.5f);
        Vector2 jetMainDrawSize = props.jetMainDrawSize;
        float jetMainDrawScale = (
            Mathf.Max(0.01f, jetMainDrawSize.x) / baselineJetMainDrawSize.x
            + Mathf.Max(0.01f, jetMainDrawSize.y) / baselineJetMainDrawSize.y
        ) * 0.5f;

        BuildMesh(
            nowTick,
            holdTicks,
            fadeTicks,
            Mathf.Max(0.001f, props.jetMainTrailWidth) * Mathf.Max(0.01f, bodyScale) * jetMainDrawScale,
            props.jetMainTrailHeadFadeStrength,
            props.jetMainTrailTailColor,
            props.jetMainTrailHeadColor
        );
        if (vertices.Count < 4 || triangles.Count < 6)
        {
            return;
        }

        meshReady = true;
    }

    public void Draw(CompProperties_DemoDroneRuntime props, int renderQueue)
    {
        if (!meshReady || props == null || !props.jetMainTrailEnabled)
        {
            return;
        }

        string texPath = props.jetMainTrailTexPath;
        if (string.IsNullOrWhiteSpace(texPath))
        {
            return;
        }

        if (material == null
            || !string.Equals(materialPath, texPath, System.StringComparison.Ordinal)
            || materialRenderQueue != renderQueue)
        {
            material = MaterialPool.MatFrom(texPath, ShaderDatabase.MoteGlow, Color.white, renderQueue: renderQueue);
            materialPath = texPath;
            materialRenderQueue = renderQueue;
        }

        propertyBlock.SetColor(ShaderPropertyIDs.Color, props.jetMainTrailHeadColor);
        propertyBlock.SetColor("_Color", props.jetMainTrailHeadColor);
        Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0, null, 0, propertyBlock);
    }

    private bool ShouldSample(Vector3 nozzleWorldPos, int nowTick, CompProperties_DemoDroneRuntime props)
    {
        if (nowTick - lastSampleTick < Mathf.Max(1, props.jetMainTrailSampleIntervalTicks))
        {
            return false;
        }

        if (points.Count == 0)
        {
            return true;
        }

        Vector3 delta = nozzleWorldPos - points[points.Count - 1].Position;
        return delta.sqrMagnitude >= Mathf.Max(0f, props.jetMainTrailMinSampleDistance) * Mathf.Max(0f, props.jetMainTrailMinSampleDistance);
    }

    private void AddPoint(Vector3 position, int tick, float power, int maxPoints)
    {
        points.Add(new TrailPoint(position, tick, power));
        lastSampleTick = tick;
        while (points.Count > maxPoints)
        {
            points.RemoveAt(0);
        }
    }

    private void BuildMesh(
        int nowTick,
        int holdTicks,
        int fadeTicks,
        float width,
        float headFadeStrength,
        Color tailColor,
        Color headColor
    )
    {
        mesh ??= new Mesh { name = "MEXY_DroneJetTrail" };
        vertices.Clear();
        uvs.Clear();
        colors.Clear();
        triangles.Clear();

        int count = points.Count;
        float clampedHeadFadeStrength = Mathf.Clamp01(headFadeStrength);
        float headFadeStart = 1f - clampedHeadFadeStrength;
        for (int i = 0; i < count; i++)
        {
            Vector3 prev = points[Mathf.Max(0, i - 1)].Position;
            Vector3 next = points[Mathf.Min(count - 1, i + 1)].Position;
            Vector3 tangent = (next - prev).Yto0();
            if (tangent.sqrMagnitude < 0.0001f)
            {
                tangent = Vector3.forward;
            }

            tangent.Normalize();
            Vector3 side = new(-tangent.z, 0f, tangent.x);
            float progress = count <= 1 ? 1f : i / (float)(count - 1);
            int ageTicks = nowTick - points[i].Tick;
            float ageFade = ageTicks <= holdTicks
                ? 1f
                : 1f - Mathf.Clamp01((ageTicks - holdTicks) / (float)fadeTicks);
            float tailFade = Mathf.SmoothStep(0f, 1f, progress);
            float headFade = 1f;
            if (clampedHeadFadeStrength > 0f)
            {
                float headFadeProgress = Mathf.Clamp01((progress - headFadeStart) / clampedHeadFadeStrength);
                headFade = 1f - Mathf.SmoothStep(0f, 1f, headFadeProgress);
            }

            float alpha = points[i].Power * ageFade * tailFade * headFade;
            float endTaper = Mathf.Sin(progress * Mathf.PI);
            float powerWidth = Mathf.Lerp(0.7f, 1f, points[i].Power * ageFade);
            float localWidth = width * Mathf.Lerp(0.25f, 1f, endTaper) * powerWidth;
            Color color = Color.Lerp(tailColor, headColor, progress);
            color.a = alpha;

            vertices.Add(points[i].Position - side * localWidth * 0.5f);
            vertices.Add(points[i].Position + side * localWidth * 0.5f);
            uvs.Add(new Vector2(progress, 0f));
            uvs.Add(new Vector2(progress, 1f));
            colors.Add(color);
            colors.Add(color);
        }

        for (int i = 0; i < count - 1; i++)
        {
            int v = i * 2;
            triangles.Add(v);
            triangles.Add(v + 2);
            triangles.Add(v + 1);
            triangles.Add(v + 1);
            triangles.Add(v + 2);
            triangles.Add(v + 3);
            triangles.Add(v + 1);
            triangles.Add(v + 2);
            triangles.Add(v);
            triangles.Add(v + 3);
            triangles.Add(v + 2);
            triangles.Add(v + 1);
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }
}
