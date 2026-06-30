using MiliraExpandedXY.Drone.Enums;
using Verse;

namespace MiliraExpandedXY.Drone.Core;

/// <summary>
/// 无人机飞控参数：按「表现 → 共有目标逻辑 → Omni 动力学 → Directional 推进 → 模式交接 → 转向 → 到点」分区，便于对照
/// <see cref="DroneHorizontalFlightSolver"/> 与 <see cref="Movement.DroneMovementRuntime"/>。
/// </summary>
/// <remarks>
/// 静态预设（如 <see cref="DefaultProfile"/>）供模板拷贝；运行时可调 <see cref="ProfileTestSettingStorage.LiveDefault"/> 等持久化副本。
/// <see cref="Demo.Dialog_FlightProfileEditor"/> 与战术会话（穿刺等）可切换不同剖面。
/// </remarks>
public sealed class FlightKinematicsProfile : IExposable
{
    #region 静态预设

    private static FlightKinematicsProfile CreateKinematicsTemplate(string profileId)
    {
        FlightKinematicsProfile profile = new()
        {
            ProfileId = profileId,
            CoastAndDirectionalEntryDecelCellsPerSecondSq = 200f,
            BodyYawUseStepLimitedTurn = false,
            BodyYawMaxTurnStepDegPerTick = 999f,
            SpringFrequencyHz = 1.5f,
            DampingRatio = 1.5f,
            RelativeVelocityDamping = 0.5f,
            LinearDrag = 1.3f,
            TargetVelocityLerp = 0.17f,
            TargetVelocityDeadzonePerTick = 0.0007f,
            SnapDistance = 0.015f,
            SnapSpeedPerTick = 0.0028f,
            SnapTargetSpeedPerTick = 0.0015f,
            OmniMaxSpeedCellsPerSecond = 12f,
            DirectionalForwardAccelCellsPerSecondSq = 75f,
            DirectionalEnterAccelAngleDeg = 60f,
            DirectionalAlignThrustExponent = 2.2f,
            DirectionalMisalignCoastBrake = 0.8f,
            DirectionalDragLinear = 0.34f,
            DirectionalClampVelocityHeadingTurnRate = false,
            DirectionalEnableMisalignmentSlowdown = false,
            DirectionalEnableVelocitySteering = true,
            DirectionalBrakePlanningSafetyFactor = 2f,
            EnablePathSpeedConstraintPlanner = true,
            EnablePathLegProjectionAdvance = true,
            DirectionalToOmniHandoffReachTicks = 15,
            JetMainSizeMultiplier = 1.5f
        };

        if (profileId == "PiercingPrep")
        {
            profile.DirectionalBrakePlanningSafetyFactor = 1.15f;
            profile.DirectionalForwardAccelCellsPerSecondSq = 500f;
            profile.DirectionalVelocitySteeringAccelCellsPerSecondSq = 1000f;
            profile.JetMainSizeMultiplier = 2f;
            profile.SpringFrequencyHz = 1f;
        }
        else if (profileId == "PiercingRun")
        {
            profile.DirectionalBrakePlanningSafetyFactor = 1.15f;
            profile.DirectionalEnterAccelAngleDeg = 1f;
            profile.DirectionalForwardAccelCellsPerSecondSq = 3000f;
            profile.DirectionalForwardDecelCellsPerSecondSq = 500f;
            profile.DirectionalVelocitySteeringAccelCellsPerSecondSq = 1000f;
            profile.JetMainSizeMultiplier = 2.5f;
            profile.SafetyAccelCapCellsPerSecondSq = 9999f;
            profile.SpringFrequencyHz = 1f;
        }

        return profile;
    }

    /// <summary>
    /// 待命绕点：固定朝上、有限加减速；绘制层呼吸沿世界 Z 起伏（适配俯视相机）。
    /// </summary>
    public static readonly FlightKinematicsProfile DefaultProfile = CreateKinematicsTemplate("DefaultProfile");

    public static readonly FlightKinematicsProfile PiercingPrep = CreateKinematicsTemplate("PiercingPrep");

    public static readonly FlightKinematicsProfile PiercingRun = CreateKinematicsTemplate("PiercingRun");

    #endregion

    #region 标识与无指令滑行

    /// <summary>
    /// 预设/实例标识，仅用于日志与调试展示，不参与求解。
    /// </summary>
    public string ProfileId { get; set; } = "Default";

    /// <summary>
    /// 【作用】无移动指令时的水平滑行减速，以及 Directional 入模对齐阶段 <c>ApplyDirectionalEntryBrake</c> 的减速度基准（cells/s²）。
    /// 与 <see cref="DirectionalForwardDecelCellsPerSecondSq"/>（定向飞行主求解里的制动/未对准刹车等）是两套入口，勿混用。
    /// 调大：无指令/入模刹停更快。调小：漂移更久。
    /// </summary>
    public float CoastAndDirectionalEntryDecelCellsPerSecondSq { get; set; } = 200f;

    /// <summary>
    /// 【作用】仅影响绘制用机身偏航 <c>currentYawDeg</c> 是否按固定步长追 <see cref="DroneMovementRuntime"/> 中的 <c>DesiredYaw</c>（战斗/Idle 朝向），与定向速度航向求解无关。
    /// 开启：用 <see cref="BodyYawMaxTurnStepDegPerTick"/> 做 <c>MoveTowardsAngle</c>。关闭：用策略的 turnLerp 插值（<c>UpdateFacingFromStrategy</c>）。
    /// </summary>
    public bool BodyYawUseStepLimitedTurn { get; set; }

    /// <summary>
    /// 【作用】<see cref="BodyYawUseStepLimitedTurn"/> 为 true 时，每 tick 机身偏航最大变化（度/tick）。不影响 <see cref="DirectionalClampVelocityHeadingTurnRate"/> 曲线。
    /// </summary>
    public float BodyYawMaxTurnStepDegPerTick { get; set; } = 999f;

    #endregion

    #region 绘制 / 悬停表现

    /// <summary>
    /// 是否在绘制高度上叠加 Z 向正弦「呼吸」；仅影响视觉，不改碰撞或逻辑位置。
    /// 开启：上下浮动。关闭：仅用 <see cref="HoverBase"/> 静态抬高。
    /// </summary>
    public bool UseHoverBobbing { get; set; } = true;

    /// <summary>
    /// 叠加在绘制 Y（Altitude + 此项）上的静态抬高。
    /// 调大：机体整体画得更高。调小：更贴近地面/默认高度。
    /// </summary>
    public float HoverBase { get; set; } = 0f;

    /// <summary>
    /// 开启呼吸时叠在绘制世界 Z 上的 sin 振幅。
    /// 调大：上下摆动幅度大。调小：几乎静止（仍受频率影响）。
    /// </summary>
    public float HoverAmplitude { get; set; } = 0.0375f;

    /// <summary>
    /// 呼吸频率（Hz，完整 sin 周期/秒）；内部按 TicksGame 与 60TPS 换算相位。
    /// 调大：抖动更快。调小：起伏更慢、更沉。
    /// </summary>
    public float HoverBobSpeed { get; set; } = 0.2f;

    /// <summary>
    /// Hover 频率同步键：&lt;0 时各机独立相位；&gt;=0 时同键共享频率倍率，便于编队同拍。
    /// 调大键值：仅改变分组，不改变单台振幅（需与同键其它实例一致才「齐步」）。
    /// </summary>
    public int HoverSyncFrequencyKey { get; set; } = -1;

    /// <summary>
    /// 是否沿世界 X 轴做绘制向正弦摆动。
    /// 开启：左右轻微漂移感。关闭：X 向仅用 <see cref="HoverXBase"/>。
    /// </summary>
    public bool UseHoverXBobbing { get; set; } = true;

    /// <summary>
    /// 叠加在绘制世界 X 上的静态偏移。
    /// 调大/调小：整体左右平移绘制位置（视觉）。
    /// </summary>
    public float HoverXBase { get; set; } = 0f;

    /// <summary>
    /// X 轴呼吸振幅。
    /// 调大：左右摆动明显。调小：几乎不动。
    /// </summary>
    public float HoverXAmplitude { get; set; } = 0.075f;

    /// <summary>
    /// X 轴呼吸频率（Hz）。
    /// 调大：左右晃更快。调小：更慢。
    /// </summary>
    public float HoverXBobSpeed { get; set; } = 0.2f;

    public float JetMainSizeMultiplier { get; set; } = 1f;

    public float JetRcsSizeMultiplier { get; set; } = 1f;

    public float JetRcsOmniPowerMultiplier { get; set; } = 0.5f;

    public float JetMainGrowResponsePerSecond { get; set; } = 22f;

    public float JetMainShrinkResponsePerSecond { get; set; } = 8f;

    public float JetRcsGrowResponsePerSecond { get; set; } = 22f;

    public float JetRcsShrinkResponsePerSecond { get; set; } = 8f;

    #endregion

    #region 目标速度估计与贴合（水平共有）

    /// <summary>
    /// 目标速度估计一阶低通系数（0~1）。
    /// 调大：更紧跟目标速度变化，估计更「神经质」、噪声大。调小：估计更平滑、滞后明显。
    /// </summary>
    public float TargetVelocityLerp { get; set; } = 0.35f;

    /// <summary>
    /// 目标速度估计死区（cells/tick），低于则视为零以抑制抖动。
    /// 调大：更容易把慢速当静止，跟点更稳但可能迟钝。调小：更敏感，易微颤。
    /// </summary>
    public float TargetVelocityDeadzonePerTick { get; set; } = 0.0004f;

    /// <summary>
    /// 目标近静止时允许直接贴合（吸附）的距离阈值（cells）。
    /// 调大：更远就开始贴点，易「瞬移」感、停得死。调小：要靠动力学自己磨近，可能留小误差。
    /// </summary>
    public float SnapDistance { get; set; } = 0.012f;

    /// <summary>
    /// 触发贴合所需的自身水平速度上限（cells/tick）。
    /// 调大：较快时仍可能吸附。调小：只有很慢才贴，减少高速掠过时的误吸附。
    /// </summary>
    public float SnapSpeedPerTick { get; set; } = 0.003f;

    /// <summary>
    /// 触发贴合所需的目标估计速度上限（cells/tick）。
    /// 调大：目标稍动仍尝试贴。调小：目标一动就退出贴合，更保守。
    /// </summary>
    public float SnapTargetSpeedPerTick { get; set; } = 0.002f;

    #endregion

    #region 数值安全

    /// <summary>
    /// 单 tick 加速度模长的安全夹紧上限（cells/s²），防止异常参数导致速度爆炸；一般高于玩法用的 Omni 加速度上限。
    /// 调大：更难触顶，极端误差下仍可能飙速。调小：更保守，但过低会限制正常机动峰值。
    /// </summary>
    public float SafetyAccelCapCellsPerSecondSq { get; set; } = 420f;

    #endregion

    #region Omni 水平动力学（弹簧–阻尼–阻力）

    /// <summary>
    /// Omni 弹簧刚度对应的频率（Hz）；越高等效「橡皮筋」越紧。
    /// 调大：更快贴向目标、跟手强，易过冲/振荡。调小：松软、飘逸，到位慢。
    /// </summary>
    public float SpringFrequencyHz { get; set; } = 2.8f;

    /// <summary>
    /// 阻尼比；≈1 接近临界阻尼，&gt;1 过阻尼更「粘」。
    /// 调大：振荡抑制强，但可能显得拖沓。调小：更弹、更易抖（尤其配合高频弹簧）。
    /// </summary>
    public float DampingRatio { get; set; } = 1.05f;

    /// <summary>
    /// 相对目标速度的阻尼增益，越大越强迫自身速度贴近目标估计速度。
    /// 调大：跟速好，共速快；对目标加速度突变更敏感。调小：相对滑动多，编队同速差。
    /// </summary>
    public float RelativeVelocityDamping { get; set; } = 2f;

    /// <summary>
    /// Omni 线性阻力系数（与阻尼项并列），按当前速度施加反向增量。
    /// 调大：高速时衰减快、更「沉」。调小：滑行远、更滑。
    /// </summary>
    public float LinearDrag { get; set; } = 0.7f;

    /// <summary>
    /// Omni 水平速率上限（cells/s）；部分模式分界 reach 估算亦参考此速度。≤0 时不做 Omni 速率夹紧。
    /// 调大：允许更快漂移/跟随。调小：全向段更慢、更稳。
    /// </summary>
    public float OmniMaxSpeedCellsPerSecond { get; set; } = 8f;

    /// <summary>
    /// Omni 合成加速度模长上限（cells/s²）；≤0 表示不限制（仍受 <see cref="SafetyAccelCapCellsPerSecondSq"/>）。
    /// 调大：冲刺更猛。调小：加速柔和、不易飙。
    /// </summary>
    public float OmniMaxAccelCellsPerSecondSq { get; set; } = 180f;

    #endregion

    #region Directional 推进与姿态相关减速

    /// <summary>
    /// 【作用】定向模式下是否按 <see cref="DirectionalVelocityHeadingTurnRateCurve"/> 等限制**水平速度方向**每 tick 最大转角（求解器内，非机身绘制偏航）。
    /// 开启：调用 <see cref="DroneHorizontalFlightSolver.ResolveDirectionalTurnRateDegPerTick"/>。关闭：该路径不夹速度航向转角。
    /// </summary>
    public bool DirectionalClampVelocityHeadingTurnRate { get; set; } = true;

    /// <summary>
    /// 是否按「对准锥」缩放前向推力（夹角大则推力衰减）。
    /// 开启：先对准再加速。关闭：对准锥权重恒为 1（未对准区推力缩放仍可叠乘，见 <see cref="DroneHorizontalFlightSolver"/> 内 <c>ComputeDirectionalAngleGating</c>）。
    /// </summary>
    public bool DirectionalEnableAlignConeThrustScaling { get; set; } = true;

    /// <summary>
    /// 是否启用未对准滑行减速、抑制区加刹/加阻与硬刹停逻辑。
    /// 开启：大偏角会明显减速甚至刹停；抑制区推力倍率与对准锥相乘。关闭：该组恒等、前向推力仅受对准锥与其它项影响。
    /// </summary>
    public bool DirectionalEnableMisalignmentSlowdown { get; set; } = false;

    // --- 速度矢量转向（水平动量朝目标方位修正，可选）---

    /// <summary>
    /// 是否在 Directional 下将水平速度矢量向当前目标方位 <c>targetDir</c> 修正（限幅加速度）。
    /// 关闭：与旧版一致。开启：可减轻冲过航点后「先大刹再转向」的断裂感；可与 <see cref="DroneFlightStrategy.DirectionalOmniBlend"/> 同时使用。
    /// </summary>
    public bool DirectionalEnableVelocitySteering { get; set; }

    /// <summary>
    /// 矢量转向允许的最大加速度（cells/s²），按 tick 换算为速度增量上限。
    /// 调大：改向更猛。调小：修正更柔和。
    /// </summary>
    public float DirectionalVelocitySteeringAccelCellsPerSecondSq { get; set; } = 100f;

    /// <summary>
    /// 水平速率低于该值（cells/s）时不做矢量转向，抑制贴点微颤。
    /// </summary>
    public float DirectionalVelocitySteeringMinSpeedCellsPerSecond { get; set; } = 0.5f;

    /// <summary>
    /// 对矢量修正增量的缩放（0~1）。调小：整体减弱转向修正。
    /// </summary>
    public float DirectionalVelocitySteeringWeight { get; set; } = 0.5f;

    /// <summary>
    /// 目标速率在「全保留当前水平速率」与「沿目标方向的投影速率」之间插值（0~1）。
    /// 1：目标速率为当前 <c>|v_xy|</c>，纯改向。0：目标速率为 <c>|v_xy|·max(0,cos(误差角))</c>，大侧偏时侧向修正峰值更低。
    /// </summary>
    public float DirectionalVelocitySteeringSpeedPreserve { get; set; } = 1f;

    /// <summary>
    /// 为 true 且处于到点制动区时跳过矢量转向，避免与到达刹车对撕。
    /// </summary>
    public bool DirectionalVelocitySteeringDisableInArrivalBrake { get; set; } = true;

    /// <summary>
    /// Directional 前向加速度（cells/s²）。
    /// 调大：冲刺更猛。调小：加速肉、更易被阻力/制动压住。
    /// </summary>
    public float DirectionalForwardAccelCellsPerSecondSq { get; set; } = 75f;

    /// <summary>
    /// 【作用】定向飞行主求解中的基准减速度（cells/s²）：到点制动、未对准刹车、抑制/硬刹叠乘、部分规划等；<b>不含</b>无指令滑行与入模刹车（见 <see cref="CoastAndDirectionalEntryDecelCellsPerSecondSq"/>）。
    /// </summary>
    public float DirectionalForwardDecelCellsPerSecondSq { get; set; } = 210f;

    /// <summary>
    /// 每 tick 对速度施加的线性阻力系数；并参与侧向过冲阻尼基准（见求解器）。
    /// 调大：侧滑与高速衰减更快。调小：更滑、转弯外漂明显。
    /// </summary>
    public float DirectionalDragLinear { get; set; } = 0.22f;

    /// <summary>
    /// 是否启用 Directional 硬速度上限（与 <see cref="DirectionalMaxSpeedCellsPerSecond"/> 联用）。
    /// 开启：超速会被夹到上限。关闭：仅受加速度/阻力与其它逻辑限制。
    /// </summary>
    public bool DirectionalHasHardSpeedCap { get; set; }

    /// <summary>
    /// Directional 水平速率上限（cells/s）；仅当 <see cref="DirectionalHasHardSpeedCap"/> 为 true 且本值 &gt;0 时生效。
    /// 调大：允许更快直飞。调小：封顶更低、更稳。
    /// </summary>
    public float DirectionalMaxSpeedCellsPerSecond { get; set; } = 20f;

    /// <summary>
    /// 制动规划安全系数（≥1）：放大估算制动距离与 Omni 交接 tick/距离预算。
    /// 调大：更早进制动区、更保守，可能提前掉速。调小：更贴理论距离，可能欠刹。
    /// </summary>
    public float DirectionalBrakePlanningSafetyFactor { get; set; } = 1.15f;

    // --- 角度门控：对准锥形状（与未对准组在求解器内合成为前向推力倍率）---

    /// <summary>
    /// 机头与目标方位差小于该半锥角（度）时视为「对准区」，区外对准锥推力权重为 0。
    /// 调大：更宽锥，斜飞时仍易给推力。调小：更窄，更强调先转向。
    /// </summary>
    public float DirectionalEnterAccelAngleDeg { get; set; } = 60f;

    /// <summary>
    /// 对准区内推力权重按 (1 - angle/cone)^N 计算；N 越大，大偏角时推力衰减越狠。
    /// 调大：更坚持先转向再加速。调小：锥内推力曲线更平、斜向也肯加速。
    /// </summary>
    public float DirectionalAlignThrustExponent { get; set; } = 1f;

    // --- 未对准：滑行减速 + 抑制区加刹/加阻（推力倍率与对准锥相乘）---

    /// <summary>
    /// 未对准时沿速度方向的滑行刹车强度，为 <see cref="DirectionalForwardDecelCellsPerSecondSq"/> 的比例系数（0 关闭该项）。
    /// 调大：歪着飞时更快掉速。调小：更敢带速度转弯。
    /// </summary>
    public float DirectionalMisalignCoastBrake { get; set; } = 0.45f;

    /// <summary>
    /// 机头与目标方位差超过该角度（度）起进入「抑制区」插值，逐步加刹与加阻。
    /// 调大：更晚才压制推力。调小：更早开始削弱推力与加速。
    /// </summary>
    public float DirectionalMisalignSuppressAngleDeg { get; set; } = 65;

    /// <summary>
    /// 抑制区角度上界（度），达到时抑制强度拉满。
    /// 调大：渐变区间更宽，过渡柔和。调小：更快打满抑制。
    /// </summary>
    public float DirectionalMisalignSuppressMaxAngleDeg { get; set; } = 105f;

    /// <summary>
    /// 抑制满档时保留的推力比例（0~1）。
    /// 调大：大偏角仍保留较多前推。调小：更接近先刹再转。
    /// </summary>
    public float DirectionalMisalignThrustScaleAtMax { get; set; } = 0.4f;

    /// <summary>
    /// 抑制区叠加上去的额外减速系数上限（相对 decelPerTick）。
    /// 调大：歪飞时刹得更死。调小：抑制主要靠推力缩放，减速叠加轻。
    /// </summary>
    public float DirectionalMisalignExtraBrakeMultiplier { get; set; } = 0.5f;

    /// <summary>
    /// 抑制区额外阻力倍数上限（与基础 <see cref="DirectionalDragLinear"/> 相乘插值）。
    /// 调大：大偏角时速度更快被阻力吃掉。调小：阻力惩罚轻。
    /// </summary>
    public float DirectionalMisalignExtraDragMultiplier { get; set; } = 1.6f;

    // --- 硬刹停（大偏角；仅在未对准组启用时参与角度门控）---

    /// <summary>
    /// 机头与目标方位差 ≥ 该角度（度）时进入硬刹停模式。
    /// 调大：更难触发硬刹，可长时间大侧滑。调小：稍歪就重刹。
    /// </summary>
    public float DirectionalHardStopAngleDeg { get; set; } = 128f;

    /// <summary>
    /// 硬刹停时叠在刹车项上的减速倍数。
    /// 调大：几乎钉死速度。调小：硬刹仍保留一定滑动。
    /// </summary>
    public float DirectionalHardStopDecelMultiplier { get; set; } = 3.2f;

    /// <summary>
    /// 硬刹停时阻力相对基础的额外倍数。
    /// 调大：速度更快被磨掉。调小：硬刹主要靠 decel 项。
    /// </summary>
    public float DirectionalHardStopDragMultiplier { get; set; } = 6f;

    /// <summary>
    /// 硬刹停时是否强制前向推力为 0（仍可能被最小推力地板覆盖，见求解器）。
    /// 开启：典型「刹停再转向」。关闭：硬刹仍可保留部分推力。
    /// </summary>
    public bool DirectionalHardStopDisableThrust { get; set; } = true;

    #endregion

    #region Directional→Omni 交接走廊（Predictive 目标速率上限）

    /// <summary>
    /// 【作用】Directional→Omni 交接走廊内 Predictive 压速的目标速率上限（cells/s）；仅运行时 Omni 交接支路读取。≤0 关闭该支路限速贡献。
    /// </summary>
    public float DirectionalToOmniHandoffMaxSpeedCellsPerSecond { get; set; } = 3f;

    #endregion

    #region Predictive 动力学形状（路径 lookahead 与 D→Omni 交接共用）

    /// <summary>
    /// 【作用】任意 Predictive 进区内按 (限速 cap−当前速) 缩放前向推力的增益；<b>路径 lookahead 与 Directional→Omni 交接 Predictive 共用</b>（原名 OmniHandoff 易误解）。
    /// </summary>
    public float PredictiveSpeedCapThrustHeadroomGain { get; set; } = 2.2f;

    /// <summary>
    /// 【作用】Predictive 区内相对 cap 的超速带宽比例，用于拉回刹车；<b>路径与交接支路共用</b>。
    /// </summary>
    public float PredictiveOverspeedBrakeBand { get; set; } = 0.18f;

    #endregion

    #region 定向速度航向转角上限（每 60 tick 计量；非机身绘制偏航）

    /// <summary>
    /// 【作用】定向模式下限制**速度航向**转角时，在低速端（相对 <see cref="DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond"/>）每 60 tick 允许的最大转角（度/60tick）。
    /// </summary>
    public float DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed { get; set; } = 360f;

    /// <summary>
    /// 【作用】速度达到参照速端时，与 <see cref="DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed"/> 插值得到的每 60 tick 最大转角（度/60tick）。
    /// </summary>
    public float DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed { get; set; } = 60f;

    /// <summary>
    /// 【作用】上述转角插值的参照水平速率（cells/s）；&gt;0 时优先于 <see cref="DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier"/> × Omni 上限。
    /// </summary>
    public float DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond { get; set; } = 30f;

    /// <summary>
    /// 【作用】当 <see cref="DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond"/> ≤0 时，参照速 = <see cref="OmniMaxSpeedCellsPerSecond"/> × 本系数。
    /// </summary>
    public float DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier { get; set; } = 6;

    /// <summary>
    /// 【作用】定向速度航向转角上限随速率插值的曲线形状（与 <see cref="BodyYawUseStepLimitedTurn"/> 机身偏航无关）。
    /// </summary>
    public DroneTurnRateCurveType DirectionalVelocityHeadingTurnRateCurve { get; set; } = DroneTurnRateCurveType.Quadratic;

    #endregion

    #region 速度约束（路径 lookahead / 到达默认；Omni 交接开关见下方字段）

    /// <summary>
    /// 是否启用沿路径 lookahead 的速度约束（终点/需减速节点）；实现见 <c>DroneMovementRuntime</c> 内路径 lookahead。
    /// </summary>
    public bool EnablePathSpeedConstraintPlanner { get; set; } = true;

    /// <summary>
    /// 为 true 时，除进入航点到达半径外，若机体已沿当前段朝下一航点足够靠前（弦向投影），也视为到达当前航点。
    /// 缓解 Directional 高速沿密折线切弯时「未进小圆却超前」导致回头追点。
    /// </summary>
    public bool EnablePathLegProjectionAdvance { get; set; }

    /// <summary>
    /// 【作用】是否启用 Directional→Omni 交接走廊内的 Predictive 压速（上限 <see cref="DirectionalToOmniHandoffMaxSpeedCellsPerSecond"/>）；与路径 lookahead 独立。
    /// </summary>
    public bool EnableDirectionalToOmniHandoffSpeedCap { get; set; } = true;

    /// <summary>
    /// 【作用】仅交接压速：<c>EvaluateHandoffApproachZone</c> 的走廊距离/时间门（tick）；与航点到达半径无关。
    /// </summary>
    public int DirectionalToOmniHandoffReachTicks { get; set; } = 60;

    /// <summary>
    /// 路径节点未写 <c>SegmentTargetSpeed</c> 时的默认到达目标速率（cells/s）；通常为 0。
    /// </summary>
    public float DefaultArrivalTargetSpeedCellsPerSecond { get; set; } = 0f;

    /// <summary>
    /// 路径节点未写 <c>SegmentSpeedApproachMode</c> 时的默认模式（Predictive / HardBrake）。
    /// </summary>
    public DroneSpeedApproachMode DefaultArrivalApproachMode { get; set; } = DroneSpeedApproachMode.Predictive;

    /// <summary>
    /// 仅 <see cref="DroneSpeedApproachMode.Predictive"/>：<see cref="DroneHorizontalFlightSolver.IsSpeedConstraintInZone"/> 叠在估算制动距离上的裕度（cells）。
    /// </summary>
    public float PredictiveApproachBufferCells { get; set; } = 0.35f;

    /// <summary>
    /// 仅 <see cref="DroneSpeedApproachMode.HardBrake"/>：<see cref="DroneHorizontalFlightSolver.IsSpeedConstraintInZone"/> 叠在估算制动距离上的裕度（cells）；与航点 <c>ReachRadiusCells</c> 无关。
    /// </summary>
    public float ArrivalStopDistanceCells { get; set; } = 1f;

    /// <summary>
    /// Directional 抵点时叠加入侧向速度阻尼（与 <see cref="DirectionalDragLinear"/> 共同参与）；不区分 Predictive/HardBrake。
    /// </summary>
    public float ArrivalOvershootCorrectionGain { get; set; } = 0.18f;

    #endregion

    #region 调试

    /// <summary>
    /// 是否在日志/覆盖层中输出 Omni↔Directional 等模式切换（实现依赖调用方）。
    /// 开启：便于排查抖切；关闭：减少刷屏。
    /// </summary>
    public bool DebugShowModeTransitions { get; set; } = false;

    /// <summary>
    /// 是否显示转向率调试信息。
    /// 开启：便于对照 <see cref="DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed"/> 等；关闭：安静。
    /// </summary>
    public bool DebugShowTurnRate { get; set; } = false;

    /// <summary>
    /// 是否显示制动规划调试信息。
    /// 开启：便于看制动距离与触发；关闭：安静。
    /// </summary>
    public bool DebugShowBrakingPlan { get; set; } = false;

    /// <summary>
    /// 调试日志节流间隔（tick）；调大输出更稀，调小更密。
    /// </summary>

    #endregion
    public FlightKinematicsProfile CopyValuesFrom(FlightKinematicsProfile src)
    {
        CopyValuesFrom(src, this);
        return this;
    }

    public static void CopyValuesFrom(FlightKinematicsProfile src, FlightKinematicsProfile dst)
    {
        if (src == null || dst == null)
        {
            return;
        }

        dst.ProfileId = src.ProfileId;
        dst.CoastAndDirectionalEntryDecelCellsPerSecondSq = src.CoastAndDirectionalEntryDecelCellsPerSecondSq;
        dst.BodyYawUseStepLimitedTurn = src.BodyYawUseStepLimitedTurn;
        dst.BodyYawMaxTurnStepDegPerTick = src.BodyYawMaxTurnStepDegPerTick;
        dst.UseHoverBobbing = src.UseHoverBobbing;
        dst.HoverBase = src.HoverBase;
        dst.HoverAmplitude = src.HoverAmplitude;
        dst.HoverBobSpeed = src.HoverBobSpeed;
        dst.HoverSyncFrequencyKey = src.HoverSyncFrequencyKey;
        dst.UseHoverXBobbing = src.UseHoverXBobbing;
        dst.HoverXBase = src.HoverXBase;
        dst.HoverXAmplitude = src.HoverXAmplitude;
        dst.HoverXBobSpeed = src.HoverXBobSpeed;
        dst.JetMainSizeMultiplier = src.JetMainSizeMultiplier;
        dst.JetRcsSizeMultiplier = src.JetRcsSizeMultiplier;
        dst.JetRcsOmniPowerMultiplier = src.JetRcsOmniPowerMultiplier;
        dst.JetMainGrowResponsePerSecond = src.JetMainGrowResponsePerSecond;
        dst.JetMainShrinkResponsePerSecond = src.JetMainShrinkResponsePerSecond;
        dst.JetRcsGrowResponsePerSecond = src.JetRcsGrowResponsePerSecond;
        dst.JetRcsShrinkResponsePerSecond = src.JetRcsShrinkResponsePerSecond;
        dst.TargetVelocityLerp = src.TargetVelocityLerp;
        dst.TargetVelocityDeadzonePerTick = src.TargetVelocityDeadzonePerTick;
        dst.SnapDistance = src.SnapDistance;
        dst.SnapSpeedPerTick = src.SnapSpeedPerTick;
        dst.SnapTargetSpeedPerTick = src.SnapTargetSpeedPerTick;
        dst.SafetyAccelCapCellsPerSecondSq = src.SafetyAccelCapCellsPerSecondSq;
        dst.SpringFrequencyHz = src.SpringFrequencyHz;
        dst.DampingRatio = src.DampingRatio;
        dst.RelativeVelocityDamping = src.RelativeVelocityDamping;
        dst.LinearDrag = src.LinearDrag;
        dst.OmniMaxSpeedCellsPerSecond = src.OmniMaxSpeedCellsPerSecond;
        dst.OmniMaxAccelCellsPerSecondSq = src.OmniMaxAccelCellsPerSecondSq;
        dst.DirectionalClampVelocityHeadingTurnRate = src.DirectionalClampVelocityHeadingTurnRate;
        dst.DirectionalEnableAlignConeThrustScaling = src.DirectionalEnableAlignConeThrustScaling;
        dst.DirectionalEnableMisalignmentSlowdown = src.DirectionalEnableMisalignmentSlowdown;
        dst.DirectionalEnableVelocitySteering = src.DirectionalEnableVelocitySteering;
        dst.DirectionalVelocitySteeringAccelCellsPerSecondSq = src.DirectionalVelocitySteeringAccelCellsPerSecondSq;
        dst.DirectionalVelocitySteeringMinSpeedCellsPerSecond = src.DirectionalVelocitySteeringMinSpeedCellsPerSecond;
        dst.DirectionalVelocitySteeringWeight = src.DirectionalVelocitySteeringWeight;
        dst.DirectionalVelocitySteeringSpeedPreserve = src.DirectionalVelocitySteeringSpeedPreserve;
        dst.DirectionalVelocitySteeringDisableInArrivalBrake = src.DirectionalVelocitySteeringDisableInArrivalBrake;
        dst.DirectionalForwardAccelCellsPerSecondSq = src.DirectionalForwardAccelCellsPerSecondSq;
        dst.DirectionalForwardDecelCellsPerSecondSq = src.DirectionalForwardDecelCellsPerSecondSq;
        dst.DirectionalDragLinear = src.DirectionalDragLinear;
        dst.DirectionalHasHardSpeedCap = src.DirectionalHasHardSpeedCap;
        dst.DirectionalMaxSpeedCellsPerSecond = src.DirectionalMaxSpeedCellsPerSecond;
        dst.DirectionalBrakePlanningSafetyFactor = src.DirectionalBrakePlanningSafetyFactor;
        dst.DirectionalEnterAccelAngleDeg = src.DirectionalEnterAccelAngleDeg;
        dst.DirectionalAlignThrustExponent = src.DirectionalAlignThrustExponent;
        dst.DirectionalMisalignCoastBrake = src.DirectionalMisalignCoastBrake;
        dst.DirectionalMisalignSuppressAngleDeg = src.DirectionalMisalignSuppressAngleDeg;
        dst.DirectionalMisalignSuppressMaxAngleDeg = src.DirectionalMisalignSuppressMaxAngleDeg;
        dst.DirectionalMisalignThrustScaleAtMax = src.DirectionalMisalignThrustScaleAtMax;
        dst.DirectionalMisalignExtraBrakeMultiplier = src.DirectionalMisalignExtraBrakeMultiplier;
        dst.DirectionalMisalignExtraDragMultiplier = src.DirectionalMisalignExtraDragMultiplier;
        dst.DirectionalHardStopAngleDeg = src.DirectionalHardStopAngleDeg;
        dst.DirectionalHardStopDecelMultiplier = src.DirectionalHardStopDecelMultiplier;
        dst.DirectionalHardStopDragMultiplier = src.DirectionalHardStopDragMultiplier;
        dst.DirectionalHardStopDisableThrust = src.DirectionalHardStopDisableThrust;
        dst.DirectionalToOmniHandoffMaxSpeedCellsPerSecond = src.DirectionalToOmniHandoffMaxSpeedCellsPerSecond;
        dst.PredictiveSpeedCapThrustHeadroomGain = src.PredictiveSpeedCapThrustHeadroomGain;
        dst.PredictiveOverspeedBrakeBand = src.PredictiveOverspeedBrakeBand;
        dst.DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed = src.DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed;
        dst.DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed = src.DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed;
        dst.DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond = src.DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond;
        dst.DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier = src.DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier;
        dst.DirectionalVelocityHeadingTurnRateCurve = src.DirectionalVelocityHeadingTurnRateCurve;
        dst.EnablePathSpeedConstraintPlanner = src.EnablePathSpeedConstraintPlanner;
        dst.EnablePathLegProjectionAdvance = src.EnablePathLegProjectionAdvance;
        dst.EnableDirectionalToOmniHandoffSpeedCap = src.EnableDirectionalToOmniHandoffSpeedCap;
        dst.DirectionalToOmniHandoffReachTicks = src.DirectionalToOmniHandoffReachTicks;
        dst.DefaultArrivalTargetSpeedCellsPerSecond = src.DefaultArrivalTargetSpeedCellsPerSecond;
        dst.DefaultArrivalApproachMode = src.DefaultArrivalApproachMode;
        dst.PredictiveApproachBufferCells = src.PredictiveApproachBufferCells;
        dst.ArrivalStopDistanceCells = src.ArrivalStopDistanceCells;
        dst.ArrivalOvershootCorrectionGain = src.ArrivalOvershootCorrectionGain;
        dst.DebugShowModeTransitions = src.DebugShowModeTransitions;
        dst.DebugShowTurnRate = src.DebugShowTurnRate;
        dst.DebugShowBrakingPlan = src.DebugShowBrakingPlan;
    }

    public void ExposeData()
    {
        string profileId = ProfileId;
        Scribe_Values.Look(ref profileId, "profileId", "Default");
        ProfileId = profileId;

        float f;
        f = CoastAndDirectionalEntryDecelCellsPerSecondSq;
        Scribe_Values.Look(ref f, "maxDecelCellsPerSecondSq", 200f);
        CoastAndDirectionalEntryDecelCellsPerSecondSq = f;

        bool bo;
        bo = BodyYawUseStepLimitedTurn;
        Scribe_Values.Look(ref bo, "limitTurnRate", false);
        BodyYawUseStepLimitedTurn = bo;

        f = BodyYawMaxTurnStepDegPerTick;
        Scribe_Values.Look(ref f, "turnRateLimitDegPerTick", 999f);
        BodyYawMaxTurnStepDegPerTick = f;

        bo = UseHoverBobbing;
        Scribe_Values.Look(ref bo, "useHoverBobbing", true);
        UseHoverBobbing = bo;

        f = HoverBase;
        Scribe_Values.Look(ref f, "hoverBase", 0.5f);
        HoverBase = f;

        f = HoverAmplitude;
        Scribe_Values.Look(ref f, "hoverAmplitude", 0.0375f);
        HoverAmplitude = f;

        f = HoverBobSpeed;
        Scribe_Values.Look(ref f, "hoverBobSpeed", 0.2f);
        HoverBobSpeed = f;

        int iv = HoverSyncFrequencyKey;
        Scribe_Values.Look(ref iv, "hoverSyncFrequencyKey", -1);
        HoverSyncFrequencyKey = iv;

        bo = UseHoverXBobbing;
        Scribe_Values.Look(ref bo, "useHoverXBobbing", true);
        UseHoverXBobbing = bo;

        f = HoverXBase;
        Scribe_Values.Look(ref f, "hoverXBase", 0f);
        HoverXBase = f;

        f = HoverXAmplitude;
        Scribe_Values.Look(ref f, "hoverXAmplitude", 0.075f);
        HoverXAmplitude = f;

        f = HoverXBobSpeed;
        Scribe_Values.Look(ref f, "hoverXBobSpeed", 0.2f);
        HoverXBobSpeed = f;

        f = JetMainSizeMultiplier;
        Scribe_Values.Look(ref f, "jetMainSizeMultiplier", 1f);
        JetMainSizeMultiplier = f;

        f = JetRcsSizeMultiplier;
        Scribe_Values.Look(ref f, "jetRcsSizeMultiplier", 1f);
        JetRcsSizeMultiplier = f;

        f = JetRcsOmniPowerMultiplier;
        Scribe_Values.Look(ref f, "jetRcsOmniPowerMultiplier", 0.5f);
        JetRcsOmniPowerMultiplier = f;

        f = JetMainGrowResponsePerSecond;
        Scribe_Values.Look(ref f, "jetMainGrowResponsePerSecond", 22f);
        JetMainGrowResponsePerSecond = f;

        f = JetMainShrinkResponsePerSecond;
        Scribe_Values.Look(ref f, "jetMainShrinkResponsePerSecond", 8f);
        JetMainShrinkResponsePerSecond = f;

        f = JetRcsGrowResponsePerSecond;
        Scribe_Values.Look(ref f, "jetRcsGrowResponsePerSecond", 22f);
        JetRcsGrowResponsePerSecond = f;

        f = JetRcsShrinkResponsePerSecond;
        Scribe_Values.Look(ref f, "jetRcsShrinkResponsePerSecond", 8f);
        JetRcsShrinkResponsePerSecond = f;

        f = TargetVelocityLerp;
        Scribe_Values.Look(ref f, "targetVelocityLerp", 0.35f);
        TargetVelocityLerp = f;

        f = TargetVelocityDeadzonePerTick;
        Scribe_Values.Look(ref f, "targetVelocityDeadzonePerTick", 0.0004f);
        TargetVelocityDeadzonePerTick = f;

        f = SnapDistance;
        Scribe_Values.Look(ref f, "snapDistance", 0.012f);
        SnapDistance = f;

        f = SnapSpeedPerTick;
        Scribe_Values.Look(ref f, "snapSpeedPerTick", 0.003f);
        SnapSpeedPerTick = f;

        f = SnapTargetSpeedPerTick;
        Scribe_Values.Look(ref f, "snapTargetSpeedPerTick", 0.002f);
        SnapTargetSpeedPerTick = f;

        f = SafetyAccelCapCellsPerSecondSq;
        Scribe_Values.Look(ref f, "safetyAccelCapCellsPerSecondSq", 420f);
        SafetyAccelCapCellsPerSecondSq = f;

        f = SpringFrequencyHz;
        Scribe_Values.Look(ref f, "springFrequencyHz", 2.8f);
        SpringFrequencyHz = f;

        f = DampingRatio;
        Scribe_Values.Look(ref f, "dampingRatio", 1.05f);
        DampingRatio = f;

        f = RelativeVelocityDamping;
        Scribe_Values.Look(ref f, "relativeVelocityDamping", 2f);
        RelativeVelocityDamping = f;

        f = LinearDrag;
        Scribe_Values.Look(ref f, "linearDrag", 0.7f);
        LinearDrag = f;

        f = OmniMaxSpeedCellsPerSecond;
        Scribe_Values.Look(ref f, "omniMaxSpeedCellsPerSecond", 8f);
        OmniMaxSpeedCellsPerSecond = f;

        f = OmniMaxAccelCellsPerSecondSq;
        Scribe_Values.Look(ref f, "omniMaxAccelCellsPerSecondSq", 180f);
        OmniMaxAccelCellsPerSecondSq = f;

        bo = DirectionalClampVelocityHeadingTurnRate;
        Scribe_Values.Look(ref bo, "directionalEnableYawTurnRateLimit", true);
        DirectionalClampVelocityHeadingTurnRate = bo;

        bo = DirectionalEnableAlignConeThrustScaling;
        Scribe_Values.Look(ref bo, "directionalEnableAlignConeThrustScaling", true);
        DirectionalEnableAlignConeThrustScaling = bo;

        bo = DirectionalEnableMisalignmentSlowdown;
        Scribe_Values.Look(ref bo, "directionalEnableMisalignmentSlowdown", false);
        DirectionalEnableMisalignmentSlowdown = bo;

        bo = DirectionalEnableVelocitySteering;
        Scribe_Values.Look(ref bo, "directionalEnableVelocitySteering", false);
        DirectionalEnableVelocitySteering = bo;

        f = DirectionalVelocitySteeringAccelCellsPerSecondSq;
        Scribe_Values.Look(ref f, "directionalVelocitySteeringAccelCellsPerSecondSq", 100f);
        DirectionalVelocitySteeringAccelCellsPerSecondSq = f;

        f = DirectionalVelocitySteeringMinSpeedCellsPerSecond;
        Scribe_Values.Look(ref f, "directionalVelocitySteeringMinSpeedCellsPerSecond", 0.5f);
        DirectionalVelocitySteeringMinSpeedCellsPerSecond = f;

        f = DirectionalVelocitySteeringWeight;
        Scribe_Values.Look(ref f, "directionalVelocitySteeringWeight", 0.5f);
        DirectionalVelocitySteeringWeight = f;

        f = DirectionalVelocitySteeringSpeedPreserve;
        Scribe_Values.Look(ref f, "directionalVelocitySteeringSpeedPreserve", 1f);
        DirectionalVelocitySteeringSpeedPreserve = f;

        bo = DirectionalVelocitySteeringDisableInArrivalBrake;
        Scribe_Values.Look(ref bo, "directionalVelocitySteeringDisableInArrivalBrake", true);
        DirectionalVelocitySteeringDisableInArrivalBrake = bo;

        f = DirectionalForwardAccelCellsPerSecondSq;
        Scribe_Values.Look(ref f, "directionalForwardAccelCellsPerSecondSq", 75f);
        DirectionalForwardAccelCellsPerSecondSq = f;

        f = DirectionalForwardDecelCellsPerSecondSq;
        Scribe_Values.Look(ref f, "directionalForwardDecelCellsPerSecondSq", 210f);
        DirectionalForwardDecelCellsPerSecondSq = f;

        f = DirectionalDragLinear;
        Scribe_Values.Look(ref f, "directionalDragLinear", 0.22f);
        DirectionalDragLinear = f;

        bo = DirectionalHasHardSpeedCap;
        Scribe_Values.Look(ref bo, "directionalHasHardSpeedCap", false);
        DirectionalHasHardSpeedCap = bo;

        f = DirectionalMaxSpeedCellsPerSecond;
        Scribe_Values.Look(ref f, "directionalMaxSpeedCellsPerSecond", 20f);
        DirectionalMaxSpeedCellsPerSecond = f;

        f = DirectionalBrakePlanningSafetyFactor;
        Scribe_Values.Look(ref f, "directionalBrakePlanningSafetyFactor", 1.15f);
        DirectionalBrakePlanningSafetyFactor = f;

        f = DirectionalEnterAccelAngleDeg;
        Scribe_Values.Look(ref f, "directionalEnterAccelAngleDeg", 60f);
        DirectionalEnterAccelAngleDeg = f;

        f = DirectionalAlignThrustExponent;
        Scribe_Values.Look(ref f, "directionalAlignThrustExponent", 1f);
        DirectionalAlignThrustExponent = f;

        f = DirectionalMisalignCoastBrake;
        Scribe_Values.Look(ref f, "directionalMisalignCoastBrake", 0.45f);
        DirectionalMisalignCoastBrake = f;

        f = DirectionalMisalignSuppressAngleDeg;
        Scribe_Values.Look(ref f, "directionalMisalignSuppressAngleDeg", 65f);
        DirectionalMisalignSuppressAngleDeg = f;

        f = DirectionalMisalignSuppressMaxAngleDeg;
        Scribe_Values.Look(ref f, "directionalMisalignSuppressMaxAngleDeg", 105f);
        DirectionalMisalignSuppressMaxAngleDeg = f;

        f = DirectionalMisalignThrustScaleAtMax;
        Scribe_Values.Look(ref f, "directionalMisalignThrustScaleAtMax", 0.4f);
        DirectionalMisalignThrustScaleAtMax = f;

        f = DirectionalMisalignExtraBrakeMultiplier;
        Scribe_Values.Look(ref f, "directionalMisalignExtraBrakeMultiplier", 0.5f);
        DirectionalMisalignExtraBrakeMultiplier = f;

        f = DirectionalMisalignExtraDragMultiplier;
        Scribe_Values.Look(ref f, "directionalMisalignExtraDragMultiplier", 1.6f);
        DirectionalMisalignExtraDragMultiplier = f;

        f = DirectionalHardStopAngleDeg;
        Scribe_Values.Look(ref f, "directionalHardStopAngleDeg", 128f);
        DirectionalHardStopAngleDeg = f;

        f = DirectionalHardStopDecelMultiplier;
        Scribe_Values.Look(ref f, "directionalHardStopDecelMultiplier", 3.2f);
        DirectionalHardStopDecelMultiplier = f;

        f = DirectionalHardStopDragMultiplier;
        Scribe_Values.Look(ref f, "directionalHardStopDragMultiplier", 6f);
        DirectionalHardStopDragMultiplier = f;

        bo = DirectionalHardStopDisableThrust;
        Scribe_Values.Look(ref bo, "directionalHardStopDisableThrust", true);
        DirectionalHardStopDisableThrust = bo;

        f = DirectionalToOmniHandoffMaxSpeedCellsPerSecond;
        Scribe_Values.Look(ref f, "omniHandoffMaxSpeedCellsPerSecond", 3f);
        DirectionalToOmniHandoffMaxSpeedCellsPerSecond = f;

        f = PredictiveSpeedCapThrustHeadroomGain;
        Scribe_Values.Look(ref f, "omniHandoffThrustHeadroomGain", 2.2f);
        PredictiveSpeedCapThrustHeadroomGain = f;

        f = PredictiveOverspeedBrakeBand;
        Scribe_Values.Look(ref f, "omniHandoffOverspeedBrakeBand", 0.18f);
        PredictiveOverspeedBrakeBand = f;

        f = DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed;
        Scribe_Values.Look(ref f, "turnRateAtZeroSpeedDegPer60Ticks", 360f);
        DirectionalVelocityHeadingTurnMaxDegPer60TicksLowSpeed = f;

        f = DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed;
        Scribe_Values.Look(ref f, "turnRateMinDegPer60Ticks", 60f);
        DirectionalVelocityHeadingTurnMaxDegPer60TicksAtRefSpeed = f;

        f = DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond;
        Scribe_Values.Look(ref f, "turnRateMinAtSpeedCellsPerSecond", 30f);
        DirectionalVelocityHeadingTurnRefSpeedCellsPerSecond = f;

        f = DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier;
        Scribe_Values.Look(ref f, "turnRateMinAtOmniSpeedMultiplier", 6f);
        DirectionalVelocityHeadingTurnRefSpeedOmniCapMultiplier = f;

        DroneTurnRateCurveType curve = DirectionalVelocityHeadingTurnRateCurve;
        Scribe_Values.Look(ref curve, "turnRateCurveType", DroneTurnRateCurveType.Quadratic);
        DirectionalVelocityHeadingTurnRateCurve = curve;

        bo = EnablePathSpeedConstraintPlanner;
        Scribe_Values.Look(ref bo, "enablePathSpeedConstraintPlanner", true);
        EnablePathSpeedConstraintPlanner = bo;

        bo = EnablePathLegProjectionAdvance;
        Scribe_Values.Look(ref bo, "enablePathLegProjectionAdvance", true);
        EnablePathLegProjectionAdvance = bo;

        bo = EnableDirectionalToOmniHandoffSpeedCap;
        Scribe_Values.Look(ref bo, "enableOmniHandoffSpeedConstraint", true);
        EnableDirectionalToOmniHandoffSpeedCap = bo;

        iv = DirectionalToOmniHandoffReachTicks;
        Scribe_Values.Look(ref iv, "speedConstraintHandoffReachTicks", 60);
        DirectionalToOmniHandoffReachTicks = iv;

        f = DefaultArrivalTargetSpeedCellsPerSecond;
        Scribe_Values.Look(ref f, "defaultArrivalTargetSpeedCellsPerSecond", 0f);
        DefaultArrivalTargetSpeedCellsPerSecond = f;

        DroneSpeedApproachMode approach = DefaultArrivalApproachMode;
        Scribe_Values.Look(ref approach, "defaultArrivalApproachMode", DroneSpeedApproachMode.Predictive);
        DefaultArrivalApproachMode = approach;

        f = PredictiveApproachBufferCells;
        Scribe_Values.Look(ref f, "predictiveApproachBufferCells", 0.35f);
        PredictiveApproachBufferCells = f;

        f = ArrivalStopDistanceCells;
        Scribe_Values.Look(ref f, "arrivalStopDistanceCells", 1f);
        ArrivalStopDistanceCells = f;

        f = ArrivalOvershootCorrectionGain;
        Scribe_Values.Look(ref f, "arrivalOvershootCorrectionGain", 0.18f);
        ArrivalOvershootCorrectionGain = f;

        bo = DebugShowModeTransitions;
        Scribe_Values.Look(ref bo, "debugShowModeTransitions", false);
        DebugShowModeTransitions = bo;

        bo = DebugShowTurnRate;
        Scribe_Values.Look(ref bo, "debugShowTurnRate", false);
        DebugShowTurnRate = bo;

        bo = DebugShowBrakingPlan;
        Scribe_Values.Look(ref bo, "debugShowBrakingPlan", false);
        DebugShowBrakingPlan = bo;

    }
}
