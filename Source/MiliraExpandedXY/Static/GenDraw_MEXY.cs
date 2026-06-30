using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

[StaticConstructorOnStartup]
internal static class GenDraw_MEXY
{
    private static readonly Dictionary<int, List<IntVec3>> CircleCache;

    static GenDraw_MEXY()
    {
        CircleCache = new Dictionary<int, List<IntVec3>>(201);

        for (int i = 0; i <= 200; i++)
        {
            float r = i * 0.1f;
            float rsq = r * r;
            var list = GenRadial
                .RadialPattern.Where(off => off.LengthHorizontalSquared <= rsq)
                .ToList();
            CircleCache[i] = list;
        }
    }

    internal static List<IntVec3> GetCircleOffsets(float radius)
    {
        int key = Mathf.Clamp(Mathf.RoundToInt(radius * 10f), 0, 200);
        return CircleCache[key];
    }

    internal static List<IntVec3> DrawLineRangeOptimized(
        Vector3 start,
        Vector3 end,
        float radius,
        Map map
    )
    {
        var visited = new List<IntVec3>();

        IntVec3 startCell = start.ToIntVec3();
        IntVec3 endCell = end.ToIntVec3();

        IEnumerable<IntVec3> lineCells = GenSight.PointsOnLineOfSight(startCell, endCell);

        var offsets = GetCircleOffsets(radius);

        foreach (var cell in lineCells)
        foreach (var off in offsets)
        {
            var c = cell + off;
            if (c.InBounds(map))
                visited.Add(c);
        }
        return visited;
    }

    internal static Quaternion DrawBeamPlane(
        Vector3 start,
        Vector3 end,
        float width,
        Color color,
        Material material,
        MaterialPropertyBlock propertyBlock
    )
    {
        Vector3 dir = (end - start).Yto0();
        float length = Mathf.Max(0.01f, dir.magnitude);
        Quaternion rot = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.identity;
        Vector3 scale = new(width, 1f, length);
        propertyBlock.SetColor(ShaderPropertyIDs.Color, color);

        Matrix4x4 matrix = Matrix4x4.TRS(start + dir * 0.5f, rot, scale);
        Graphics.DrawMesh(MeshPool.plane10, matrix, material, 0, null, 0, propertyBlock);
        return rot;
    }

    internal static void DrawTargetHaloPlane(
        Vector3 position,
        Quaternion rotation,
        float scale,
        Color color,
        Material material,
        MaterialPropertyBlock propertyBlock
    )
    {
        propertyBlock.SetColor(ShaderPropertyIDs.Color, color);
        Matrix4x4 matrix = Matrix4x4.TRS(position, rotation, Vector3.one * scale);
        Graphics.DrawMesh(MeshPool.plane10, matrix, material, 0, null, 0, propertyBlock);
    }

    internal static void DrawArcHighlight(
        Pawn caster,
        LocalTargetInfo target,
        float radius,
        float arcAngle,
        Color? color = null
    )
    {
        Color _color = color ?? Color.white;
        // 1. 圆心格子
        IntVec3 center = caster.Position;
        // 2. 目标方向向量在平面上的角度
        float dirAngle =
            target.Thing != null
                ? (target.Thing.DrawPos - caster.Position.ToVector3Shifted()).AngleFlat()
                : (target.Cell.ToVector3Shifted() - caster.Position.ToVector3Shifted()).AngleFlat();

        // 弧度一半
        float halfArc = arcAngle / 2f;

        // 3. 收集所有在 radius 范围内的格子
        int maxCells = GenRadial.NumCellsInRadius(radius);
        List<IntVec3> arcCells = new List<IntVec3>();
        for (int i = 0; i < maxCells; i++)
        {
            IntVec3 cell = center + GenRadial.RadialPattern[i];
            if (!cell.InBounds(caster.Map))
                continue;

            // 4. 计算从中心到该格子方向的角度
            float toCellAngle = (
                cell.ToVector3Shifted() - caster.Position.ToVector3Shifted()
            ).AngleFlat();
            // 5. 如果与 dirAngle 的差值在 ±halfArc 以内，则属于弧形区域
            float delta = Mathf.DeltaAngle(toCellAngle, dirAngle);
            if (Mathf.Abs(delta) <= halfArc)
            {
                arcCells.Add(cell);
            }
        }

        // 6. 绘制边缘高亮（也可以改成填充）
        GenDraw.DrawFieldEdges(arcCells, _color);
    }

    internal static void DrawArcHighlight(
        Map map,
        IntVec3 center,
        float directionAngle,
        float radius,
        float arcAngle,
        Color? color = null
    )
    {
        Color _color = color ?? Color.white;
        float halfArc = arcAngle / 2f;

        int maxCells = GenRadial.NumCellsInRadius(radius);
        List<IntVec3> arcCells = new List<IntVec3>(maxCells);
        for (int i = 0; i < maxCells; i++)
        {
            IntVec3 cell = center + GenRadial.RadialPattern[i];
            if (!cell.InBounds(map))
                continue;

            // 计算该格子相对于中心的角度
            float toCellAngle = (cell.ToVector3Shifted() - center.ToVector3Shifted()).AngleFlat();
            float delta = Mathf.DeltaAngle(toCellAngle, directionAngle);
            if (Mathf.Abs(delta) <= halfArc)
            {
                arcCells.Add(cell);
            }
        }

        GenDraw.DrawFieldEdges(arcCells, _color);
    }
}
