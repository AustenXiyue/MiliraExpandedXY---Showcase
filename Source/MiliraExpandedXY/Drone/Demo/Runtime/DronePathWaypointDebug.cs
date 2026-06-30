using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Demo;

/// <summary>开发模式：在路径点世界位置绘制色块（由 <see cref="MEXY_DemoDrone.DrawAt"/> 经 <see cref="Comp_DemoDroneRuntime.DrawPathWaypointDebugOverlay"/> 调用）。</summary>
public static class DronePathWaypointDebug
{
    /// <summary>开发菜单开关：是否绘制路径航点。</summary>
    public static bool ShowPathMarkers;

    private const float MarkerScale = 0.38f;
    private const float PredictiveMarkerScale = 0.68f;

    private static readonly Color PredictiveMarkerColor = new(1f, 0.55f, 0.05f, 0.95f);
    private static Mesh predictiveTriangleMesh;

    private static readonly Color[] Palette =
    {
        new(1f, 0.2f, 0.2f, 0.88f),
        new(0.2f, 1f, 0.25f, 0.88f),
        new(0.25f, 0.45f, 1f, 0.88f),
        new(1f, 0.85f, 0.2f, 0.88f),
        new(1f, 0.25f, 1f, 0.88f),
        new(0.2f, 1f, 1f, 0.88f),
    };

    private static readonly Dictionary<Color, Material> MaterialCache = new();

    /// <summary>在世界坐标绘制路径点立方体；<paramref name="currentIndex"/> 高亮当前索引。</summary>
    public static void DrawWorldMarkers(
        IReadOnlyList<Vector3> positions,
        int currentIndex,
        Vector3? predictiveStartPosition = null,
        float predictiveStartYawDeg = 0f
    )
    {
        if (positions == null || positions.Count == 0)
        {
            return;
        }

        float y = AltitudeLayer.MetaOverlays.AltitudeFor() + 0.08f;

        for (int i = 0; i < positions.Count; i++)
        {
            Vector3 p = positions[i];
            p.y = y;
            Color c = i == currentIndex
                ? new Color(1f, 1f, 0.35f, 0.95f)
                : Palette[i % Palette.Length];
            Matrix4x4 matrix = Matrix4x4.TRS(
                p,
                Quaternion.identity,
                new Vector3(MarkerScale, 1f, MarkerScale)
            );
            Graphics.DrawMesh(MeshPool.plane10, matrix, GetMaterial(c), 0);
        }

        if (predictiveStartPosition.HasValue)
        {
            Vector3 p = predictiveStartPosition.Value;
            p.y = y + 0.02f;
            Matrix4x4 matrix = Matrix4x4.TRS(
                p,
                Quaternion.Euler(0f, predictiveStartYawDeg, 0f),
                new Vector3(PredictiveMarkerScale, 1f, PredictiveMarkerScale)
            );
            Graphics.DrawMesh(PredictiveTriangleMesh, matrix, GetMaterial(PredictiveMarkerColor), 0);
        }
    }

    private static Mesh PredictiveTriangleMesh
    {
        get
        {
            if (predictiveTriangleMesh == null)
            {
                predictiveTriangleMesh = new Mesh
                {
                    vertices = new[]
                    {
                        new Vector3(0f, 0f, 0.58f),
                        new Vector3(-0.48f, 0f, -0.36f),
                        new Vector3(0.48f, 0f, -0.36f)
                    },
                    triangles = new[] { 0, 2, 1 },
                    normals = new[] { Vector3.up, Vector3.up, Vector3.up },
                    uv = new[] { new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) }
                };
            }

            return predictiveTriangleMesh;
        }
    }

    /// <summary>按颜色缓存 Solid 材质，减少分配。</summary>
    private static Material GetMaterial(Color color)
    {
        if (!MaterialCache.TryGetValue(color, out Material mat))
        {
            mat = SolidColorMaterials.SimpleSolidColorMaterial(color);
            MaterialCache[color] = mat;
        }

        return mat;
    }
}
