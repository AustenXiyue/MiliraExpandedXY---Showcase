using System.Collections.Generic;
using MiliraExpandedXY.Library;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Path;

/// <summary>
/// 三次 Bézier 穿刺接入 / 反向回归折线（水平 XZ，Y 置 0）。几何见 Agent Plan/PierceLinePlanner.txt。
/// </summary>
/// <remarks>自动热穿刺等战术在构建接近/退出折线时调用；Detour/边缘锚点等实现在 partial 文件中。</remarks>
public static partial class PierceLinePlanner
{
    private const float EpsilonLength = 1e-4f;
    private const float EpsilonAngleRad = 1e-4f;

    public struct PierceLineSampling
    {
        /// <summary>曲线段上 Bézier 参数 t=k/(N+1) 的内点个数（不含 p0、p3）；N=0 时仅有终点。</summary>
        public int InteriorSampleCount;

        public static PierceLineSampling Default => new PierceLineSampling
        {
            InteriorSampleCount = 6
        };
    }

    /// <summary>
    /// 正向接入：D → J（穿刺线段上 u 处），控制点 P1=D+aN，P2=J-bT。
    /// </summary>
    public static List<Vector3> BuildApproachPolyline(
        Vector3 pierceStartS,
        Vector3 pierceEndE,
        Vector3 dronePosD,
        float joinParameterU,
        float lateralStrengthA,
        float approachAlongNegTStrengthB,
        PierceLineSampling sampling,
        bool includeStartPoint = false
    )
    {
        pierceStartS.y = 0f;
        pierceEndE.y = 0f;
        dronePosD.y = 0f;

        if (!TryBuildApproachControls(
                pierceStartS,
                pierceEndE,
                dronePosD,
                joinParameterU,
                lateralStrengthA,
                approachAlongNegTStrengthB,
                out Vector3 p0,
                out Vector3 p1,
                out Vector3 p2,
                out Vector3 p3))
        {
            return new List<Vector3> { pierceStartS };
        }

        return SampleCubicPolyline(p0, p1, p2, p3, sampling, includeStartPoint);
    }

    /// <summary>
    /// 圆弧接入（Legacy）：圆过无人机 D 与穿刺起点 S；κ_max 对应最小半径 R_min。
    /// 若几何圆半径 R_geom &lt; R_min，则 D 直线到圆上入弧点 Q，再接圆弧 Q→S。
    /// useMajorArc 为 true 时尝试走大弧；若大弧在终点与穿刺方向 +t 对齐差于小弧，则自动用小弧。
    /// approachPerpOffsetCells 仅保留 API 兼容。
    /// 输出默认不含终点 pierceStartS（由行为层 PierceEntry 追加）。
    /// </summary>
    public static List<Vector3> BuildApproachCircularArcPolyline_Legacy(
        Vector3 pierceStartS,
        Vector3 pierceEndE,
        Vector3 dronePosD,
        float approachSideSign,
        float approachPerpOffsetCells,
        float maxCurvatureKappa,
        PierceLineSampling sampling,
        bool includeStartPoint = true,
        bool includeTerminalPoint = false,
        bool useMajorArc = true
    )
    {
        _ = approachPerpOffsetCells;
        pierceStartS.y = 0f;
        pierceEndE.y = 0f;
        dronePosD.y = 0f;

        Vector3 v = pierceEndE - pierceStartS;
        float l = v.magnitude;
        if (l < EpsilonLength)
        {
            return new List<Vector3>();
        }

        if (!(maxCurvatureKappa > 0f))
        {
            return new List<Vector3>();
        }

        float side = approachSideSign >= 0f ? 1f : -1f;
        Vector3 t = v / l;
        Vector3 n = new Vector3(-t.z, 0f, t.x);
        float nLenSq = n.sqrMagnitude;
        if (nLenSq < EpsilonLength)
        {
            return new List<Vector3>();
        }
        n /= Mathf.Sqrt(nLenSq);

        float rMin = 1f / maxCurvatureKappa;
        if (!(rMin > 1e-3f))
        {
            return new List<Vector3>();
        }

        Vector3 S = pierceStartS;
        Vector3 D = dronePosD;
        Vector3 u = D - S;
        if (u.sqrMagnitude < EpsilonLength * EpsilonLength)
        {
            return new List<Vector3>();
        }

        // Center lies on S + R*m, |m|=1, m ⟂ t; prefer approach side, flip if u·m <= 0.
        Vector3 m = side * n;
        float um = Vector3.Dot(u, m);
        if (um <= 1e-5f)
        {
            m = -m;
            um = Vector3.Dot(u, m);
        }
        if (um <= 1e-5f)
        {
            return new List<Vector3>();
        }

        float rGeom = (u.sqrMagnitude) / (2f * um);
        if (!(rGeom > 1e-3f) || float.IsNaN(rGeom) || float.IsInfinity(rGeom))
        {
            return new List<Vector3>();
        }

        bool clamped = rGeom + 1e-4f < rMin;
        float rUse = clamped ? rMin : rGeom;
        Vector3 C = S + (rUse * m);
        C.y = 0f;

        if (clamped)
        {
            Vector3 dc = D - C;
            float distDc = dc.magnitude;
            if (distDc < 1e-4f)
            {
                return new List<Vector3>();
            }
            Vector3 Q = C + (rUse * (dc / distDc));
            Q.y = 0f;

            float arcSweepSign = PickArcSweepSign(C, Q, S, t);
            List<Vector3> arcInterior = SampleCircularArcPolyline(
                C,
                Q,
                S,
                arcSweepSign,
                sampling,
                includeStartPoint: false,
                includeTerminalPoint,
                useMajorArc,
                t
            );
            if (arcInterior == null)
            {
                return new List<Vector3>();
            }

            List<Vector3> merged = new List<Vector3>();
            if (includeStartPoint)
            {
                merged.Add(D);
            }
            if (HorizontalDistanceXZ(D, Q) > 1e-3f)
            {
                merged.Add(Q);
            }
            merged.AddRange(arcInterior);
            if (includeTerminalPoint)
            {
                Vector3 lastPt = merged.Count > 0 ? merged[merged.Count - 1] : D;
                EnsureTerminal(merged, ref lastPt, S);
            }
            return merged;
        }

        if (Mathf.Abs((D - C).magnitude - rUse) > 0.05f * Mathf.Max(rUse, 1f))
        {
            return new List<Vector3>();
        }

        float sweepSign = PickArcSweepSign(C, D, S, t);
        return SampleCircularArcPolyline(C, D, S, sweepSign, sampling, includeStartPoint, includeTerminalPoint, useMajorArc, t);
    }

    /// <summary>
    /// 边缘锚点接入：锚点 A=D、B=沿 -t 至距边 margin；|D-B|&lt;minSep 则折线 [D,B]；否则过 D、B 且圆心在过 B 垂直于 t 的直线上求圆，采样 D→B 弧；出界则换另一弧或退回直线。
    /// 返回点列含 D（若 includeStartPoint）与内点至 B（含终点 B）；不含穿刺起点。
    /// </summary>
    public static List<Vector3> BuildEdgeAnchoredApproachPolyline(
        Vector3 dronePosD,
        Vector3 anchorB,
        Vector3 pierceTangentT,
        float maxCurvatureKappa,
        PierceLineSampling sampling,
        float minSeparationStraightCells,
        Map map,
        float edgeMarginCells,
        bool includeStartPoint = true
    )
    {
        dronePosD.y = 0f;
        anchorB.y = 0f;
        Flatten(ref pierceTangentT);
        if (pierceTangentT.sqrMagnitude > 1e-8f)
        {
            pierceTangentT.Normalize();
        }

        float distDb = HorizontalDistanceXZ(dronePosD, anchorB);
        if (distDb < minSeparationStraightCells)
        {
            List<Vector3> straight = new List<Vector3>();
            if (includeStartPoint)
            {
                straight.Add(dronePosD);
            }
            straight.Add(anchorB);
            return straight;
        }

        if (map == null || !MapBoundsUtility.TryGetInnerPlayBounds(map, edgeMarginCells, out _, out _, out _, out _))
        {
            return BuildStraightDB(dronePosD, anchorB, includeStartPoint);
        }

        if (!TryComputeCircleThroughDAndBWithCenterOnBNormal(dronePosD, anchorB, pierceTangentT, maxCurvatureKappa, out Vector3 centerC, out float radiusR))
        {
            return BuildStraightDB(dronePosD, anchorB, includeStartPoint);
        }

        if (TrySampleArcDbInInnerRect(centerC, radiusR, dronePosD, anchorB, sampling, map, edgeMarginCells, preferShortArc: true, includeStartPoint, out List<Vector3> arcPts))
        {
            return arcPts;
        }
        if (TrySampleArcDbInInnerRect(centerC, radiusR, dronePosD, anchorB, sampling, map, edgeMarginCells, preferShortArc: false, includeStartPoint, out arcPts))
        {
            return arcPts;
        }

        return BuildStraightDB(dronePosD, anchorB, includeStartPoint);
    }

    private static List<Vector3> BuildStraightDB(Vector3 D, Vector3 B, bool includeStartPoint)
    {
        List<Vector3> list = new List<Vector3>();
        if (includeStartPoint)
        {
            list.Add(D);
        }
        list.Add(B);
        return list;
    }

    /// <summary>圆心位于过 B、法向 ⊥ pierceTangentT 的直线上，且过 D、B；受 κ_max 最小半径约束（放大圆心距使 R≥R_min 时可能不再过 D，则失败退回直线）。</summary>
    private static bool TryComputeCircleThroughDAndBWithCenterOnBNormal(
        Vector3 D,
        Vector3 B,
        Vector3 pierceTangentT,
        float maxCurvatureKappa,
        out Vector3 centerC,
        out float radiusR)
    {
        centerC = default;
        radiusR = 0f;
        Vector3 n = new Vector3(-pierceTangentT.z, 0f, pierceTangentT.x);
        if (n.sqrMagnitude < 1e-10f)
        {
            return false;
        }
        n.Normalize();

        Vector3 w = B - D;
        float wn1 = Vector3.Dot(w, n);
        float wn2 = Vector3.Dot(w, -n);
        Vector3 nUse = n;
        float wn = wn1;
        if (Mathf.Abs(wn1) < Mathf.Abs(wn2))
        {
            nUse = -n;
            wn = wn2;
        }
        if (Mathf.Abs(wn) < 1e-5f)
        {
            return false;
        }

        float h = -(w.sqrMagnitude) / (2f * wn);
        float rGeom = Mathf.Abs(h);
        if (!(rGeom > 1e-3f))
        {
            return false;
        }

        float rMin = maxCurvatureKappa > 1e-8f ? (1f / maxCurvatureKappa) : 0f;
        if (rMin > 1e-3f && rGeom + 1e-4f < rMin)
        {
            return false;
        }

        centerC = B + (h * nUse);
        centerC.y = 0f;
        radiusR = rGeom;
        float err = Mathf.Abs((D - centerC).magnitude - radiusR) + Mathf.Abs((B - centerC).magnitude - radiusR);
        return err < 0.15f * Mathf.Max(radiusR, 1f);
    }

    private static bool TrySampleArcDbInInnerRect(
        Vector3 centerC,
        float radiusR,
        Vector3 D,
        Vector3 B,
        PierceLineSampling sampling,
        Map map,
        float edgeMarginCells,
        bool preferShortArc,
        bool includeStartPoint,
        out List<Vector3> points
    )
    {
        points = null;
        if (!MapBoundsUtility.TryGetInnerPlayBounds(map, edgeMarginCells, out float minX, out float maxX, out float minZ, out float maxZ))
        {
            return false;
        }

        Vector2 c = new Vector2(centerC.x, centerC.z);
        Vector2 d2 = new Vector2(D.x, D.z);
        Vector2 b2 = new Vector2(B.x, B.z);
        Vector2 rd = d2 - c;
        Vector2 rb = b2 - c;
        float angD = Mathf.Atan2(rd.y, rd.x);
        float angB = Mathf.Atan2(rb.y, rb.x);

        float dCcw = DeltaAngleRad(angD, angB, true);
        float dCw = DeltaAngleRad(angD, angB, false);
        float delta;
        if (preferShortArc)
        {
            delta = Mathf.Abs(dCcw) <= Mathf.Abs(dCw) ? dCcw : dCw;
        }
        else
        {
            delta = Mathf.Abs(dCcw) >= Mathf.Abs(dCw) ? dCcw : dCw;
        }

        if (Mathf.Abs(delta) < EpsilonAngleRad)
        {
            return false;
        }

        int n = Mathf.Max(0, sampling.InteriorSampleCount);
        List<Vector3> result = new List<Vector3>(n + 2);
        if (includeStartPoint)
        {
            result.Add(D);
        }
        for (int k = 1; k <= n; k++)
        {
            float f = k / (float)(n + 1);
            float ang = angD + (delta * f);
            Vector3 pt = new Vector3(c.x + Mathf.Cos(ang) * radiusR, 0f, c.y + Mathf.Sin(ang) * radiusR);
            if (!MapBoundsUtility.IsPointInsideBounds(pt, minX, maxX, minZ, maxZ))
            {
                return false;
            }
            result.Add(pt);
        }
        if (!MapBoundsUtility.IsPointInsideBounds(B, minX, maxX, minZ, maxZ))
        {
            return false;
        }
        if (result.Count == 0 || HorizontalDistanceXZ(result[result.Count - 1], B) > 1e-4f)
        {
            result.Add(B);
        }
        points = result;
        return true;
    }

    /// <summary>
    /// 反向回归：从靠近 E 的 D 出发，先沿穿刺方向 T，再拐回 S。P1=D+aExit*T，P2=S+bExit*T（bExit 会按路径长度软限制）。
    /// </summary>
    public static List<Vector3> BuildReturnPolyline(
        Vector3 pierceStartS,
        Vector3 pierceEndE,
        Vector3 dronePosD,
        float alongPierceStrengthAExit,
        float hookTowardEStrengthBExit,
        PierceLineSampling sampling,
        bool includeStartPoint = false,
        bool clampBToSpan = true
    )
    {
        pierceStartS.y = 0f;
        pierceEndE.y = 0f;
        dronePosD.y = 0f;

        Vector3 v = pierceEndE - pierceStartS;
        float l = v.magnitude;
        if (l < EpsilonLength)
        {
            return new List<Vector3> { pierceStartS };
        }

        Vector3 t = v / l;
        float b = hookTowardEStrengthBExit;
        if (clampBToSpan)
        {
            b = Mathf.Min(b, l * 0.99f);
        }

        Vector3 p0 = dronePosD;
        Vector3 p1 = dronePosD + alongPierceStrengthAExit * t;
        Vector3 p2 = pierceStartS + b * t;
        Vector3 p3 = pierceStartS;

        return SampleCubicPolyline(p0, p1, p2, p3, sampling, includeStartPoint);
    }

    /// <summary>使用路径长度 L 将 α、β 转为 a、b。</summary>
    public static void NormalizedToAbsoluteStrengths(float pathLengthL, float alpha, float beta, out float a, out float b)
    {
        a = alpha * pathLengthL;
        b = beta * pathLengthL;
    }

    public static bool TryBuildApproachControls(
        Vector3 pierceStartS,
        Vector3 pierceEndE,
        Vector3 dronePosD,
        float joinParameterU,
        float lateralStrengthA,
        float approachAlongNegTStrengthB,
        out Vector3 p0,
        out Vector3 p1,
        out Vector3 p2,
        out Vector3 p3
    )
    {
        p0 = default;
        p1 = default;
        p2 = default;
        p3 = default;

        Vector3 v = pierceEndE - pierceStartS;
        float l = v.magnitude;
        if (l < EpsilonLength)
        {
            return false;
        }

        Vector3 tang = v / l;
        Vector3 n1 = new Vector3(-tang.z, 0f, tang.x);
        if (n1.sqrMagnitude > EpsilonLength)
        {
            n1.Normalize();
        }
        else
        {
            return false;
        }

        float u = Mathf.Clamp01(joinParameterU);
        Vector3 j = pierceStartS + u * v;

        Vector3 w = dronePosD - j;
        float s = Vector3.Dot(w, n1);
        Vector3 n = s >= 0f ? n1 : -n1;

        p0 = dronePosD;
        p1 = dronePosD + lateralStrengthA * n;
        p2 = j - approachAlongNegTStrengthB * tang;
        p3 = j;
        return true;
    }

    public static Vector3 EvaluateCubicBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        t = Mathf.Clamp01(t);
        float u = 1f - t;
        float uu = u * u;
        float tt = t * t;
        return (uu * u * p0) + (3f * uu * t * p1) + (3f * u * tt * p2) + (tt * t * p3);
    }

    /// <summary>角速度方向与 SampleCircularArcPolyline 一致：θ 增大为 CCW，切向 (-sin θ, cos θ)（XZ）。</summary>
    private static Vector3 ArcMotionTangentAtEnd(float angS, float signedDelta)
    {
        Vector3 dTheta = new Vector3(-Mathf.Sin(angS), 0f, Mathf.Cos(angS));
        if (dTheta.sqrMagnitude > 1e-10f)
        {
            dTheta.Normalize();
        }
        return signedDelta > 0f ? dTheta : -dTheta;
    }

    /// <summary>
    /// 在终点 S 处，沿弧前进方向切线对齐穿刺方向 +t：CCW 时切线为 (-sin θ, cos θ)（XZ 平面角 θ）。
    /// </summary>
    private static float PickArcSweepSign(Vector3 centerC, Vector3 startPt, Vector3 endS, Vector3 pierceTangentT)
    {
        _ = startPt;
        Flatten(ref centerC);
        Flatten(ref endS);
        Vector2 rs = new Vector2(endS.x - centerC.x, endS.z - centerC.z);
        float angS = Mathf.Atan2(rs.y, rs.x);
        Vector3 tangCcw = new Vector3(-Mathf.Sin(angS), 0f, Mathf.Cos(angS));
        if (tangCcw.sqrMagnitude > 1e-10f)
        {
            tangCcw.Normalize();
        }
        bool useCcw = Vector3.Dot(tangCcw, pierceTangentT) >= Vector3.Dot(-tangCcw, pierceTangentT);
        return useCcw ? 1f : -1f;
    }

    private static List<Vector3> SampleCubicPolyline(
        Vector3 p0,
        Vector3 p1,
        Vector3 p2,
        Vector3 p3,
        PierceLineSampling sampling,
        bool includeStartPoint
    )
    {
        Flatten(ref p0);
        Flatten(ref p1);
        Flatten(ref p2);
        Flatten(ref p3);

        int n = Mathf.Max(0, sampling.InteriorSampleCount);

        List<Vector3> result = new List<Vector3>();
        Vector3 last = p0;

        if (includeStartPoint)
        {
            result.Add(p0);
            last = p0;
        }

        for (int k = 1; k <= n; k++)
        {
            float t = k / (float)(n + 1);
            Vector3 pt = EvaluateCubicBezier(p0, p1, p2, p3, t);
            Flatten(ref pt);
            result.Add(pt);
            last = pt;
        }

        EnsureTerminal(result, ref last, p3);
        return result;
    }

    private static List<Vector3> SampleCircularArcPolyline(
        Vector3 centerC,
        Vector3 startP,
        Vector3 endS,
        float sideSign,
        PierceLineSampling sampling,
        bool includeStartPoint,
        bool includeTerminalPoint,
        bool useMajorArc = false,
        Vector3 pierceTangentAlign = default
    )
    {
        Flatten(ref centerC);
        Flatten(ref startP);
        Flatten(ref endS);

        Vector2 c = new Vector2(centerC.x, centerC.z);
        Vector2 p = new Vector2(startP.x, startP.z);
        Vector2 s = new Vector2(endS.x, endS.z);

        Vector2 rp = p - c;
        Vector2 rs = s - c;
        float rS = rs.magnitude;
        float rP = rp.magnitude;
        float r = 0.5f * (rP + rS);
        if (r < 1e-3f || rp.sqrMagnitude < 1e-6f)
        {
            return new List<Vector3>();
        }
        if (Mathf.Abs(rP - rS) > 0.08f * Mathf.Max(r, 1f))
        {
            return new List<Vector3>();
        }

        float angP = Mathf.Atan2(rp.y, rp.x);
        float angS = Mathf.Atan2(rs.y, rs.x);

        // +1 = CCW, -1 = CW（由 PickArcSweepSign 按终点切线对齐穿刺方向选定）。
        bool ccw = sideSign >= 0f;
        float deltaMinor = DeltaAngleRad(angP, angS, ccw);
        float delta = deltaMinor;
        if (useMajorArc && Mathf.Abs(deltaMinor) < Mathf.PI - 1e-2f)
        {
            float deltaMajor = deltaMinor > 0f ? deltaMinor - (Mathf.PI * 2f) : deltaMinor + (Mathf.PI * 2f);
            if (pierceTangentAlign.sqrMagnitude > 1e-8f)
            {
                Vector3 tEndMinor = ArcMotionTangentAtEnd(angS, deltaMinor);
                Vector3 tEndMajor = ArcMotionTangentAtEnd(angS, deltaMajor);
                float alignMinor = Vector3.Dot(tEndMinor, pierceTangentAlign);
                float alignMajor = Vector3.Dot(tEndMajor, pierceTangentAlign);
                delta = alignMajor > alignMinor ? deltaMajor : deltaMinor;
            }
            else
            {
                delta = deltaMajor;
            }
        }
        if (Mathf.Abs(delta) < EpsilonAngleRad)
        {
            // Degenerate: no meaningful arc.
            return includeStartPoint ? new List<Vector3> { startP } : new List<Vector3>();
        }

        int n = Mathf.Max(0, sampling.InteriorSampleCount);
        List<Vector3> result = new List<Vector3>(n + (includeStartPoint ? 1 : 0) + (includeTerminalPoint ? 1 : 0));

        if (includeStartPoint)
        {
            result.Add(startP);
        }

        // Sample interior points only; behavior layer typically appends endS as the PierceEntry node.
        for (int k = 1; k <= n; k++)
        {
            float f = k / (float)(n + 1);
            float ang = angP + (delta * f);
            Vector3 pt = new Vector3(c.x + Mathf.Cos(ang) * r, 0f, c.y + Mathf.Sin(ang) * r);
            result.Add(pt);
        }

        if (includeTerminalPoint)
        {
            result.Add(endS);
        }

        return result;
    }

    private static float DeltaAngleRad(float from, float to, bool ccw)
    {
        float d = to - from;
        float twoPi = Mathf.PI * 2f;
        // Normalize to (-2π, 2π) first.
        d = Mathf.Repeat(d + Mathf.PI, twoPi) - Mathf.PI;
        if (ccw)
        {
            // Ensure positive rotation.
            if (d < 0f) d += twoPi;
        }
        else
        {
            // Ensure negative rotation.
            if (d > 0f) d -= twoPi;
        }
        return d;
    }

    private static void EnsureTerminal(List<Vector3> result, ref Vector3 last, Vector3 terminal)
    {
        Flatten(ref terminal);
        if (result.Count == 0)
        {
            result.Add(terminal);
            last = terminal;
            return;
        }

        if (HorizontalDistanceXZ(result[result.Count - 1], terminal) > 1e-5f)
        {
            result.Add(terminal);
            last = terminal;
        }
    }

    private static void Flatten(ref Vector3 v)
    {
        v.y = 0f;
    }

    private static float HorizontalDistanceXZ(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
