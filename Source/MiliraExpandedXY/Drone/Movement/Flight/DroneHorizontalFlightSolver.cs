using System;
using MiliraExpandedXY.Drone.Enums;
using UnityEngine;

namespace MiliraExpandedXY.Drone.Core;

/// <summary>
/// 水平飞控：统一以「每 tick 速度增量」合成 Omni 弹簧项与 Directional 推进项。
/// </summary>
/// <remarks>
/// 仅被 <see cref="Movement.DroneMovementRuntime"/> 调用；参数来自 <see cref="FlightKinematicsProfile"/> 与当前 <see cref="DroneFlightStrategy"/>。
/// </remarks>
internal static class DroneHorizontalFlightSolver
{
    private const float TicksPerSecond = 60f;
    private const float TickDeltaSeconds = 1f / TicksPerSecond;
    private const float Tau = Mathf.PI * 2f;

    /// <summary><see cref="ComputeOmniVelocityDelta"/> 输出的诊断量（距离误差、加速度分量等）。</summary>
    internal struct OmniAccelDiagnostics
    {
        internal float DistanceError;
        internal float SpringAccelMag;
        internal float DragAccelMag;
        internal float RelativeSpeed;
    }

    /// <summary>
    /// 统一速度约束的“入区”判定：给定当前速率、目标限速与剩余距离，计算所需制动距离并考虑缓冲带。
    /// </summary>
    internal static bool IsSpeedConstraintInZone(
        FlightKinematicsProfile profile,
        float currentSpeedCellsPerSecond,
        float targetSpeedCellsPerSecond,
        float remainDistanceCells,
        DroneSpeedApproachMode approachMode,
        out float brakingDistanceCells
    )
    {
        EstimateSpeedChangeBrakingTicksAndDistance(
            profile,
            currentSpeedCellsPerSecond,
            targetSpeedCellsPerSecond,
            out _,
            out float dNeed
        );
        brakingDistanceCells = dNeed;
        float buffer = approachMode == DroneSpeedApproachMode.HardBrake
            ? profile.ArrivalStopDistanceCells
            : profile.PredictiveApproachBufferCells;
        return remainDistanceCells <= dNeed + buffer;
    }

    /// <summary>
    /// 全向弹簧–阻尼–线性阻力产生的本 tick 速度增量。顺序：玩法 Omni 加速度上限 → Safety 上限。
    /// </summary>
    internal static Vector3 ComputeOmniVelocityDelta(
        Vector3 visualPos,
        Vector3 velocity,
        Vector3 targetPos,
        Vector3 targetVelocity,
        FlightKinematicsProfile profile,
        out OmniAccelDiagnostics diag
    )
    {
        targetPos.y = 0f;
        targetVelocity.y = 0f;
        Vector3 error = targetPos - visualPos;
        error.y = 0f;
        float distance = error.magnitude;

        float omega = Math.Max(0.05f, profile.SpringFrequencyHz) * Tau * TickDeltaSeconds;
        float zeta = Math.Max(0.05f, profile.DampingRatio);
        float relDamping = Math.Max(0f, profile.RelativeVelocityDamping);
        float linearDrag = Math.Max(0f, profile.LinearDrag) * TickDeltaSeconds;

        Vector3 relativeVelocity = velocity - targetVelocity;
        relativeVelocity.y = 0f;
        Vector3 springAccel = error * (omega * omega);
        Vector3 dampingAccel = -relativeVelocity * (2f * zeta * omega * relDamping);
        Vector3 dragAccel = -velocity * linearDrag;
        Vector3 accel = springAccel + dampingAccel + dragAccel;

        if (profile.OmniMaxAccelCellsPerSecondSq > 0f)
        {
            float omniGameplayCap = profile.OmniMaxAccelCellsPerSecondSq * TickDeltaSeconds * TickDeltaSeconds;
            accel = Vector3.ClampMagnitude(accel, omniGameplayCap);
        }

        float safetyCapPerTickSq = Math.Max(0.0001f, profile.SafetyAccelCapCellsPerSecondSq * TickDeltaSeconds * TickDeltaSeconds);
        accel = Vector3.ClampMagnitude(accel, safetyCapPerTickSq);

        diag.DistanceError = distance;
        diag.SpringAccelMag = springAccel.magnitude;
        diag.DragAccelMag = (dampingAccel + dragAccel).magnitude;
        diag.RelativeSpeed = relativeVelocity.magnitude;

        return accel;
    }

    /// <summary>
    /// Directional 减速度 + 线性阻力下从当前水平速率减至目标速率的 tick 数与位移（均已乘 DirectionalBrakePlanningSafetyFactor）。
    /// </summary>
    internal static void EstimateSpeedChangeBrakingTicksAndDistance(
        FlightKinematicsProfile profile,
        float speedCellsPerSecond,
        float targetSpeedCellsPerSecond,
        out int ticksOut,
        out float distanceCellsOut
    )
    {
        float cap = Mathf.Max(0f, targetSpeedCellsPerSecond);
        if (speedCellsPerSecond <= cap + 0.02f)
        {
            ticksOut = 0;
            distanceCellsOut = 0f;
            return;
        }

        float spt = speedCellsPerSecond / TicksPerSecond;
        float capPt = cap / TicksPerSecond;
        float decelPerTick = profile.DirectionalForwardDecelCellsPerSecondSq * TickDeltaSeconds * TickDeltaSeconds;
        float dragMul = Mathf.Max(0f, 1f - profile.DirectionalDragLinear * TickDeltaSeconds);
        float dist = 0f;
        int ticks = 0;
        while (spt > capPt + 0.0005f && ticks < 7200)
        {
            dist += spt;
            spt = Mathf.MoveTowards(spt, capPt, decelPerTick);
            spt *= dragMul;
            ticks++;
        }

        float f = Mathf.Max(1f, profile.DirectionalBrakePlanningSafetyFactor);
        ticksOut = Mathf.CeilToInt(ticks * f);
        distanceCellsOut = dist * f;
    }

    /// <summary>
    /// 由机头—目标夹角驱动的对准锥、未对准推力缩放与附加刹车/阻力/硬刹参数；最终前向推力倍率 = <see cref="AlignConeThrustWeight"/> × <see cref="MisalignThrustScale"/>。
    /// </summary>
    private readonly struct DirectionalAngleGating
    {
        public float AlignConeThrustWeight { get; }
        public float MisalignThrustScale { get; }
        public float ThrustMultiplier { get; }
        public float CoastBrake { get; }
        public float ExtraBrake { get; }
        public float ExtraDragMul { get; }
        public bool HardStop { get; }
        public float HardStopDecelMul { get; }
        public float HardStopDragMul { get; }

        internal DirectionalAngleGating(
            float alignConeThrustWeight,
            float misalignThrustScale,
            float thrustMultiplier,
            float coastBrake,
            float extraBrake,
            float extraDragMul,
            bool hardStop,
            float hardStopDecelMul,
            float hardStopDragMul
        )
        {
            AlignConeThrustWeight = alignConeThrustWeight;
            MisalignThrustScale = misalignThrustScale;
            ThrustMultiplier = thrustMultiplier;
            CoastBrake = coastBrake;
            ExtraBrake = extraBrake;
            ExtraDragMul = extraDragMul;
            HardStop = hardStop;
            HardStopDecelMul = hardStopDecelMul;
            HardStopDragMul = hardStopDragMul;
        }
    }

    /// <summary>
    /// 集中计算角度门控（与编辑器「Directional 角度门控推进」栏对应）；关闭某项时该项退化为恒等不影响乘积。
    /// </summary>
    private static DirectionalAngleGating ComputeDirectionalAngleGating(
        FlightKinematicsProfile profile,
        float angleToTargetDeg
    )
    {
        float alignConeThrustWeight;
        if (profile.DirectionalEnableAlignConeThrustScaling)
        {
            float accelConeDeg = Mathf.Max(0.1f, profile.DirectionalEnterAccelAngleDeg);
            float alignLinear = angleToTargetDeg <= accelConeDeg
                ? Mathf.Clamp01(1f - angleToTargetDeg / accelConeDeg)
                : 0f;
            float exp = Mathf.Max(0.5f, profile.DirectionalAlignThrustExponent);
            alignConeThrustWeight = Mathf.Pow(alignLinear, exp);
        }
        else
        {
            alignConeThrustWeight = 1f;
        }

        float coastBrake;
        float misalignThrustScale;
        float extraBrake;
        float extraDragMul;
        bool hardStop;
        float hardStopDecelMul;
        float hardStopDragMul;
        if (profile.DirectionalEnableMisalignmentSlowdown)
        {
            coastBrake = Mathf.Clamp01(profile.DirectionalMisalignCoastBrake);
            float suppressStart = Mathf.Max(0f, profile.DirectionalMisalignSuppressAngleDeg);
            float suppressEnd = Mathf.Max(suppressStart + 0.01f, profile.DirectionalMisalignSuppressMaxAngleDeg);
            float suppressT = Mathf.Clamp01((angleToTargetDeg - suppressStart) / (suppressEnd - suppressStart));
            float thrustScaleAtMax = Mathf.Clamp01(profile.DirectionalMisalignThrustScaleAtMax);
            misalignThrustScale = Mathf.Lerp(1f, thrustScaleAtMax, suppressT);
            extraBrake = Mathf.Max(0f, profile.DirectionalMisalignExtraBrakeMultiplier) * suppressT;
            extraDragMul = Mathf.Lerp(1f, Mathf.Max(1f, profile.DirectionalMisalignExtraDragMultiplier), suppressT);
            hardStop = angleToTargetDeg >= Mathf.Max(0f, profile.DirectionalHardStopAngleDeg);
            hardStopDecelMul = hardStop
                ? Mathf.Max(0f, profile.DirectionalHardStopDecelMultiplier)
                : 0f;
            hardStopDragMul = hardStop ? Mathf.Max(1f, profile.DirectionalHardStopDragMultiplier) : 1f;
        }
        else
        {
            coastBrake = 0f;
            misalignThrustScale = 1f;
            extraBrake = 0f;
            extraDragMul = 1f;
            hardStop = false;
            hardStopDecelMul = 0f;
            hardStopDragMul = 1f;
        }

        return new DirectionalAngleGating(
            alignConeThrustWeight,
            misalignThrustScale,
            alignConeThrustWeight * misalignThrustScale,
            coastBrake,
            extraBrake,
            extraDragMul,
            hardStop,
            hardStopDecelMul,
            hardStopDragMul
        );
    }

    /// <summary>
    /// 指向性机动：更新航向并返回本 tick 速度增量（相对传入的 velocity 状态）。
    /// </summary>
    internal static Vector3 ComputeDirectionalVelocityDelta(
        Vector3 visualPos,
        Vector3 velocity,
        ref float yawDeg,
        Vector3 targetPos,
        FlightKinematicsProfile profile,
        in DroneSegmentSpeedConstraint speedConstraint,
        float forceMinThrustScale,
        out float desiredYawDeg,
        out float angleToTargetDeg,
        out float turnRateDegPerTick,
        out float brakingDistanceCells,
        out bool brakingApplied
    )
    {
        Vector3 toTarget = targetPos - visualPos;
        toTarget.y = 0f;
        Vector3 targetDir = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : ForwardByYaw(yawDeg);
        float movementYaw = Quaternion.LookRotation(targetDir, Vector3.up).eulerAngles.y;
        desiredYawDeg = movementYaw;

        float speedCellsPerSecond = new Vector2(velocity.x, velocity.z).magnitude * TicksPerSecond;
        float turnPerTick;
        if (profile.DirectionalClampVelocityHeadingTurnRate)
        {
            turnPerTick = ResolveDirectionalTurnRateDegPerTick(profile, speedCellsPerSecond);
        }
        else
        {
            turnPerTick = Mathf.Max(
                0.01f,
                profile.DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed / TicksPerSecond
            );
        }

        yawDeg = Mathf.MoveTowardsAngle(yawDeg, movementYaw, turnPerTick);

        turnRateDegPerTick = turnPerTick;
        angleToTargetDeg = Mathf.Abs(Mathf.DeltaAngle(yawDeg, movementYaw));

        Vector3 forward = ForwardByYaw(yawDeg);
        Vector3 v = velocity;
        Vector3 lateral = v - Vector3.Project(v, forward);
        float lateralDamping = Mathf.Clamp01(
            (profile.DirectionalDragLinear + profile.ArrivalOvershootCorrectionGain) * TickDeltaSeconds * 8f
        );
        v -= lateral * lateralDamping;

        float accelPerTick = profile.DirectionalForwardAccelCellsPerSecondSq * TickDeltaSeconds * TickDeltaSeconds;
        float decelPerTick = profile.DirectionalForwardDecelCellsPerSecondSq * TickDeltaSeconds * TickDeltaSeconds;

        brakingApplied = false;
        brakingDistanceCells = 0f;
        bool inHardBrakeZone = false;
        bool inPredictiveZone = false;

        if (speedConstraint.Active)
        {
            bool inZone = IsSpeedConstraintInZone(
                profile,
                speedCellsPerSecond,
                speedConstraint.TargetSpeedCellsPerSecond,
                speedConstraint.RemainDistanceCells,
                speedConstraint.ApproachMode,
                out float dNeed
            );
            brakingDistanceCells = dNeed;
            if (inZone)
            {
                brakingApplied = true;
                if (speedConstraint.ApproachMode == DroneSpeedApproachMode.HardBrake)
                {
                    inHardBrakeZone = true;
                }
                else
                {
                    inPredictiveZone = true;
                }
            }
        }

        bool disableVelocitySteeringForBrake =
            profile.DirectionalVelocitySteeringDisableInArrivalBrake && inHardBrakeZone;

        if (
            profile.DirectionalEnableVelocitySteering
            && !disableVelocitySteeringForBrake
        )
        {
            float minSpeed = Mathf.Max(0f, profile.DirectionalVelocitySteeringMinSpeedCellsPerSecond);
            Vector2 vH = new(v.x, v.z);
            float speedPt = vH.magnitude;
            float speedCs = speedPt * TicksPerSecond;
            if (speedCs >= minSpeed && speedPt > 1e-8f)
            {
                Vector3 vDir = new(vH.x / speedPt, 0f, vH.y / speedPt);
                float angleVelToTargetDeg = Mathf.Acos(Mathf.Clamp(Vector3.Dot(vDir, targetDir), -1f, 1f)) * Mathf.Rad2Deg;
                if (angleVelToTargetDeg >= 0.5f)
                {
                    float cosAlign = Mathf.Max(0f, Vector3.Dot(vDir, targetDir));
                    float preserve = Mathf.Clamp01(profile.DirectionalVelocitySteeringSpeedPreserve);
                    float targetSpeedCs = Mathf.Lerp(speedCs * cosAlign, speedCs, preserve);
                    float targetSpeedPt = targetSpeedCs / TicksPerSecond;
                    Vector3 desiredHoriz = targetDir * targetSpeedPt;
                    Vector3 currentHoriz = new(v.x, 0f, v.z);
                    Vector3 correction = desiredHoriz - currentHoriz;
                    float maxSteerPerTick = Mathf.Max(
                        0f,
                        profile.DirectionalVelocitySteeringAccelCellsPerSecondSq * TickDeltaSeconds * TickDeltaSeconds
                    );
                    float w = Mathf.Clamp01(profile.DirectionalVelocitySteeringWeight);
                    if (maxSteerPerTick > 0f && w > 0f)
                    {
                        correction = Vector3.ClampMagnitude(correction, maxSteerPerTick * w);
                        v += correction;
                    }
                }
            }
        }

        DirectionalAngleGating angleGating = ComputeDirectionalAngleGating(profile, angleToTargetDeg);

        float forcedThrustFloor = Mathf.Clamp01(forceMinThrustScale);
        float thrustMul = angleGating.ThrustMultiplier;
        if (forcedThrustFloor > 0f)
        {
            thrustMul = Mathf.Max(thrustMul, forcedThrustFloor);
            angleGating = new DirectionalAngleGating(
                angleGating.AlignConeThrustWeight,
                angleGating.MisalignThrustScale,
                thrustMul,
                angleGating.CoastBrake,
                angleGating.ExtraBrake,
                angleGating.ExtraDragMul,
                angleGating.HardStop,
                0f,
                1f
            );
        }
        else if (angleGating.HardStop && profile.DirectionalHardStopDisableThrust)
        {
            thrustMul = 0f;
        }

        float capCs = speedConstraint.Active ? speedConstraint.TargetSpeedCellsPerSecond : 0f;
        if (
            inPredictiveZone
            && capCs >= 0f
            && !inHardBrakeZone
        )
        {
            float speedCsNow = new Vector2(v.x, v.z).magnitude * TicksPerSecond;
            float headroomDen = Mathf.Max(0.05f, capCs > 0.01f ? capCs : 0.05f);
            float headroom = Mathf.Clamp01((capCs - speedCsNow) / headroomDen);
            float gain = Mathf.Max(0.1f, profile.PredictiveSpeedCapThrustHeadroomGain);
            float thrustScale = headroom <= 0f ? 0f : Mathf.SmoothStep(0f, 1f, headroom * gain);
            thrustMul *= thrustScale;
        }

        if (!inHardBrakeZone)
        {
            if (thrustMul > 0f)
            {
                v += forward * (accelPerTick * thrustMul);
            }

            float bleed = forcedThrustFloor > 0f
                ? 0f
                : (1f - angleGating.AlignConeThrustWeight) * angleGating.CoastBrake + angleGating.ExtraBrake;
            if (angleGating.HardStopDecelMul > 0f)
            {
                bleed += angleGating.HardStopDecelMul;
            }
            if (bleed > 0f)
            {
                v = Vector3.MoveTowards(v, Vector3.zero, decelPerTick * bleed);
            }
        }
        else
        {
            ApplyHorizontalSpeedHardBrake(ref v, decelPerTick, speedConstraint.TargetSpeedCellsPerSecond);
        }

        float dragMul = Math.Max(angleGating.ExtraDragMul, angleGating.HardStopDragMul);
        v += -v * Math.Max(0f, profile.DirectionalDragLinear) * dragMul * TickDeltaSeconds;

        if (
            inPredictiveZone
            && capCs >= 0f
            && !inHardBrakeZone
        )
        {
            float capPt = capCs / TicksPerSecond;
            Vector2 h = new(v.x, v.z);
            float m = h.magnitude;
            if (m > capPt + 1e-5f)
            {
                Vector3 horizTarget = new(h.x / m * capPt, 0f, h.y / m * capPt);
                float band = Mathf.Max(0.02f, capPt * profile.PredictiveOverspeedBrakeBand);
                float over = m - capPt;
                float brakeK = Mathf.Clamp01(over / band);
                v = Vector3.MoveTowards(
                    v,
                    new Vector3(horizTarget.x, v.y, horizTarget.z),
                    decelPerTick * Mathf.Lerp(0.12f, 1f, brakeK)
                );
            }
        }

        if (profile.DirectionalHasHardSpeedCap && profile.DirectionalMaxSpeedCellsPerSecond > 0f)
        {
            float maxPerTick = profile.DirectionalMaxSpeedCellsPerSecond * TickDeltaSeconds;
            v = Vector3.ClampMagnitude(v, maxPerTick);
        }

        return v - velocity;
    }

    /// <summary>
    /// 将水平速率沿当前水平方向收至目标（cells/s）；HardBrake 主路径。
    /// </summary>
    private static void ApplyHorizontalSpeedHardBrake(ref Vector3 v, float decelPerTick, float targetSpeedCellsPerSecond)
    {
        float targetPt = Mathf.Max(0f, targetSpeedCellsPerSecond) / TicksPerSecond;
        Vector2 h = new(v.x, v.z);
        float m = h.magnitude;
        if (m <= targetPt + 1e-6f)
        {
            return;
        }

        Vector2 dir = m > 1e-8f ? h / m : Vector2.right;
        h = Vector2.MoveTowards(h, dir * targetPt, decelPerTick);
        v = new Vector3(h.x, v.y, h.y);
    }

    /// <summary>
    /// 按当前水平速率在 <see cref="FlightKinematicsProfile.DirectionalVelocityHeadingTurnRateCurve"/> 上插值，得到本 tick 允许的最大**速度航向**变化（度/tick）。
    /// </summary>
    /// <remarks>由 <see cref="ComputeDirectionalVelocityDelta"/> 在启用 Directional 转弯率限制时调用。</remarks>
    public static float ResolveDirectionalTurnRateDegPerTick(FlightKinematicsProfile profile, float speedCellsPerSecond)
    {
        float minAtSpeed = profile.DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond > 0f
            ? profile.DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond
            : Math.Max(0.01f, profile.OmniMaxSpeedCellsPerSecond * profile.DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier);
        float t = Mathf.Clamp01(speedCellsPerSecond / Math.Max(0.01f, minAtSpeed));
        switch (profile.DirectionalVelocityHeadingTurnRateCurve)
        {
            case DroneTurnRateCurveType.Quadratic:
                t *= t;
                break;
            case DroneTurnRateCurveType.SmoothStep:
                t = t * t * (3f - 2f * t);
                break;
        }

        float per60 = Mathf.Lerp(profile.DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed, profile.DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed, t);
        return Math.Max(0.01f, per60 / TicksPerSecond);
    }

    private static Vector3 ForwardByYaw(float yawDeg)
    {
        return Quaternion.Euler(0f, yawDeg, 0f) * Vector3.forward;
    }
}
