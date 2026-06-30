using System;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

// 1. 定义枚举
internal enum QuadDirection
{
    Up,
    Right,
    Down,
    Left,
}

// 2. 工具类
internal static class DirectionUtils
{
    /// <summary>
    /// 把一个 [0,360) 的角度映射到上下左右四个象限
    /// </summary>
    internal static QuadDirection GetDirection(float angle)
    {
        // 归一到 [0,360)
        float dir = angle % 360f;
        if (dir < 0f)
            dir += 360f;

        if (dir < 45f || dir >= 315f)
            return QuadDirection.Up;
        if (dir < 135f)
            return QuadDirection.Right;
        if (dir < 225f)
            return QuadDirection.Down;
        return QuadDirection.Left;
    }

    /// <summary>
    /// 从 Vector3 方向（只取 x,z 分量）计算象限
    /// </summary>
    internal static QuadDirection GetDirection(Vector3 vec) => GetDirection(vec.AngleFlat());

    /// <summary>
    /// 是否垂直（Up 或 Down）
    /// </summary>
    private static bool IsVertical(QuadDirection dir) =>
        dir == QuadDirection.Up || dir == QuadDirection.Down;

    /// <summary>
    /// 重载：直接判断一个角度是否垂直
    /// </summary>
    internal static bool IsVertical(float angle) => IsVertical(GetDirection(angle));

    /// <summary>
    /// 重载：直接判断一个 Vector3 是否垂直
    /// </summary>
    internal static bool IsVertical(Vector3 vec) => IsVertical(vec.AngleFlat());
}
