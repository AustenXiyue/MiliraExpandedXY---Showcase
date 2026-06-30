using System.Collections.Generic;
using MiliraExpandedXY.Drone.Decision.Xml;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Demo;

/// <summary>
/// ThingDef-backed runtime configuration for demo drones.
/// </summary>
/// <remarks>
/// Weapon fire alignment is configured per execute module, not here.
/// </remarks>
public class CompProperties_DemoDroneRuntime : CompProperties
{
    /// <summary>
    /// 默认决策单元列表。每个条目描述一个可由运行时控制器评估的战术行为、主执行模块、权重、维持强度、打断强度、轮询层级和参数。
    /// 未在 XML 中配置时使用 <see cref="DefaultDecisionUnitConfigs.Build"/>；显式配置空列表则表示该无人机默认没有决策单元。
    /// </summary>
    public List<DecisionUnitConfig> decisionUnits;

    /// <summary>
    /// 默认已安装的执行模块 id 列表，用于生成新无人机或编辑器草稿的初始模块配置。
    /// 未配置时会从所有 <see cref="DroneExecuteModuleDef"/> 生成列表；若仍为空则回退到 <c>None</c>。
    /// </summary>
    public List<string> defaultInstalledExecuteModuleIds;

    /// <summary>
    /// 编辑器建造该无人机平台时消耗的资源列表。未配置或配置为空时回退为 1 钢铁。
    /// 只用于编辑器成本汇总，不影响运行时战斗表现。
    /// </summary>
    public List<ThingDefCountClass> editorBuildCostList;

    /// <summary>
    /// 编辑器拆除或返还该无人机平台时返还的资源列表。未配置或配置为空时回退为 1 钢铁。
    /// </summary>
    public List<ThingDefCountClass> editorRefundList;

    /// <summary>
    /// 是否允许该 ThingDef 出现在无人机编辑器的可添加平台列表中。
    /// 调试原型或内部模板通常保持为 false。
    /// </summary>
    public bool allowEditorDroneListAdd;

    public float combatEfficiency = 1f;

    public float upgradePowerCostMultiplier = 1f;

    /// <summary>
    /// Base multiplier applied to execute module energy consumption for this drone platform.
    /// </summary>
    public float energyConsumptionMultiplier = 1f;

    public int ownerFormationInnerPriority = 100;

    /// <summary>
    /// 执行模块优化槽数量。编辑器和运行时会将负值钳制为 0。
    /// 用于限制或展示该平台可投入执行模块优化的槽位上限。
    /// </summary>
    public int executeModuleOptimizationSlots = 1;

    /// <summary>
    /// 决策优化槽数量。编辑器和运行时会将负值钳制为 0。
    /// 用于限制或展示该平台可投入决策单元优化的槽位上限。
    /// </summary>
    public int decisionOptimizationSlots = 2;

    /// <summary>
    /// Optional body glow overlay texture. When blank, the drone body is drawn normally without the extra glow pass.
    /// </summary>
    public string bodyGlowTexPath;

    public Color bodyGlowColor = Color.white;

    public float bodyGlowAlpha = 1f;

    public float bodyGlowScale = 1f;

    public float bodyGlowOuterAlpha = 0.0f;

    public float bodyGlowOuterScale = 1.16f;

    public Color droneColor = new(1f, 1f, 94f / 255f, 1f);

    public bool autoPierceBladeHeadEnabled = true;

    public string autoPierceBladeHeadGlowTexPath = "MiliraExpandedXY/Effect/drone/BladeHeadGlow";

    public float autoPierceBladeHeadAlpha = 0.75f;

    public float autoPierceBladeHeadFadeResponsePerSecond = 9f;

    public Vector2 autoPierceBladeHeadTextureSize = new(512f, 512f);

    public Vector2 autoPierceBladeHeadPivotPixelPosition = new(256f, 256f);

    public Vector2 autoPierceBladeHeadDrawSize = new(1.35f, 1.35f);

    public float autoPierceBladeHeadBodyReferenceSize = 1.35f;

    public Vector2 autoPierceBladeHeadPivotTextureSize = Vector2.zero;

    public Vector2 autoPierceBladeHeadPixelPosition = new(-1f, -1f);

    public Vector3 autoPierceBladeHeadPivot = Vector3.zero;

    public Vector2 muzzlePivotTextureSize = Vector2.zero;

    public Vector2 muzzlePixelPosition = new(-1f, -1f);

    public Vector3 muzzlePivot = new(0f, 0f, 0.45f);

    public float muzzleBodyReferenceSize = 1.35f;

    public Vector2 muzzleFlashTextureSize = new(512f, 512f);

    public Vector2 muzzleFlashPivotPixelPosition = new(256f, 490f);

    public float muzzleFlashAlpha = 0.8f;

    public Vector2 muzzleFlashScaleMultiplier = new(0.8f, 0.8f);

    /// <summary>
    /// 是否绘制喷焰视觉效果。关闭后 <see cref="Comp_DemoDroneRuntime.DrawJetFlames"/> 会直接返回。
    /// </summary>
    public bool jetFlamesEnabled = true;

    /// <summary>
    /// 喷焰贴图路径，传入 <see cref="MaterialPool.MatFrom"/> 并使用 <see cref="ShaderDatabase.MoteGlow"/> 绘制。
    /// 空白路径会跳过喷焰绘制。
    /// </summary>
    public string jetFlameTexPath = "MiliraExpandedXY/Effect/drone/jetflamebasegold";

    /// <summary>
    /// 喷焰贴图原始像素尺寸。用于把 <see cref="jetFlameRootPixelPosition"/> 换算成绘制平面中的根部偏移。
    /// 单位为像素，任一轴过小会按 0.01 保护。
    /// </summary>
    public Vector2 jetFlameTextureSize = new(256f, 256f);

    /// <summary>
    /// 喷焰根部在贴图中的像素坐标。该点会对齐到喷口位置，使火焰从喷口向外延伸。
    /// 坐标原点为贴图左上角，X 向右，Y 向下。
    /// </summary>
    public Vector2 jetFlameRootPixelPosition = new(128f, 44f);

    /// <summary>
    /// 机体喷口定位参考图的像素尺寸。两个轴都大于 0 时启用像素喷口定位；
    /// 否则回退使用各喷口的本地 <c>Vector3</c> pivot。
    /// </summary>
    public Vector2 jetPivotTextureSize = new(512f,512f);

    /// <summary>
    /// 主推进喷口在参考图中的像素坐标。任一坐标小于 0 时回退到 <see cref="jetMainPivot"/>。
    /// </summary>
    public Vector2 jetMainPixelPosition = new(-1f, -1f);

    /// <summary>
    /// 右前 RCS 喷口在参考图中的像素坐标。任一坐标小于 0 时回退到 <see cref="jetRcsRightFrontPivot"/>。
    /// </summary>
    public Vector2 jetRcsRightFrontPixelPosition = new(-1f, -1f);

    /// <summary>
    /// 左前 RCS 喷口在参考图中的像素坐标。任一坐标小于 0 时回退到 <see cref="jetRcsLeftFrontPivot"/>。
    /// </summary>
    public Vector2 jetRcsLeftFrontPixelPosition = new(-1f, -1f);

    /// <summary>
    /// 右后 RCS 喷口在参考图中的像素坐标。任一坐标小于 0 时回退到 <see cref="jetRcsRightRearPivot"/>。
    /// </summary>
    public Vector2 jetRcsRightRearPixelPosition = new(-1f, -1f);

    /// <summary>
    /// 左后 RCS 喷口在参考图中的像素坐标。任一坐标小于 0 时回退到 <see cref="jetRcsLeftRearPivot"/>。
    /// </summary>
    public Vector2 jetRcsLeftRearPixelPosition = new(-1f, -1f);

    /// <summary>
    /// 主推进喷口的本地偏移回退值。X/Z 为相对机体中心的世界格偏移，Y 保持 0。
    /// 当未启用像素喷口定位或主喷口像素坐标无效时使用。
    /// </summary>
    public Vector3 jetMainPivot = new(0f, 0f, 0.52f);

    /// <summary>
    /// 右前 RCS 喷口的本地偏移回退值。X/Z 为相对机体中心的世界格偏移，Y 保持 0。
    /// </summary>
    public Vector3 jetRcsRightFrontPivot = new(-0.34f, 0f, -0.34f);

    /// <summary>
    /// 左前 RCS 喷口的本地偏移回退值。X/Z 为相对机体中心的世界格偏移，Y 保持 0。
    /// </summary>
    public Vector3 jetRcsLeftFrontPivot = new(0.34f, 0f, -0.34f);

    /// <summary>
    /// 右后 RCS 喷口的本地偏移回退值。X/Z 为相对机体中心的世界格偏移，Y 保持 0。
    /// </summary>
    public Vector3 jetRcsRightRearPivot = new(-0.34f, 0f, 0.34f);

    /// <summary>
    /// 左后 RCS 喷口的本地偏移回退值。X/Z 为相对机体中心的世界格偏移，Y 保持 0。
    /// </summary>
    public Vector3 jetRcsLeftRearPivot = new(0.34f, 0f, 0.34f);

    /// <summary>
    /// 主推进喷焰在功率为 1、缩放前的基础绘制尺寸，X 为宽度，Y 为长度，单位为世界格。
    /// 实际尺寸还会乘以机体缩放、飞行 profile 的主喷焰倍率和当前视觉功率。
    /// </summary>
    public Vector2 jetMainDrawSize = new(0.504f, 1.394f);

    /// <summary>
    /// RCS 喷焰在功率为 1、缩放前的基础绘制尺寸，X 为宽度，Y 为长度，单位为世界格。
    /// 实际尺寸还会乘以机体缩放、飞行 profile 的 RCS 倍率和当前视觉功率。
    /// </summary>
    public Vector2 jetRcsDrawSize = new(0.22f, 0.42f);

    /// <summary>
    /// 主推进喷焰相对机体朝向的本地角度，单位为度。
    /// 绘制时会与当前 yaw 合成，并按贴图根部对齐到主喷口。
    /// </summary>
    public float jetMainLocalAngleDeg = 180f;

    /// <summary>
    /// 右前 RCS 喷焰相对机体朝向的本地角度，单位为度。
    /// </summary>
    public float jetRcsRightFrontLocalAngleDeg = 45f;

    /// <summary>
    /// 左前 RCS 喷焰相对机体朝向的本地角度，单位为度。
    /// </summary>
    public float jetRcsLeftFrontLocalAngleDeg = -45f;

    /// <summary>
    /// 右后 RCS 喷焰相对机体朝向的本地角度，单位为度。
    /// </summary>
    public float jetRcsRightRearLocalAngleDeg = 135f;

    /// <summary>
    /// 左后 RCS 喷焰相对机体朝向的本地角度，单位为度。
    /// </summary>
    public float jetRcsLeftRearLocalAngleDeg = -135f;

    /// <summary>
    /// 喷焰定位与尺寸缩放的参考机体尺寸，单位为世界格。
    /// 当前机体绘制尺寸会与该值比较，用于按不同无人机图像大小等比例移动喷口和缩放喷焰。
    /// </summary>
    public float jetFlameBodyReferenceSize = 1.35f;

    /// <summary>
    /// 主推进喷焰允许的最大机头指向误差，单位为度。
    /// Directional 模式下，机头与目标方向偏差超过该值时不会点亮主推进喷焰。
    /// </summary>
    public float jetMainMaxAngleErrorDeg = 8f;

    /// <summary>
    /// 触发喷焰响应的最小 tick 级加速度阈值。小于该值的速度变化会被当作静止噪声过滤。
    /// 该值也用于 Omni 模式 RCS 移动喷焰的最小加速度换算。
    /// </summary>
    public float jetMinAccelPerTick = 0.00001f;

    /// <summary>
    /// 主推进喷焰的速度归一化参考值，单位为 cells/s。
    /// 当前水平速度达到该值时，速度负载项约等于 1。
    /// </summary>
    public float jetMainSpeedReferenceCellsPerSecond = 20f;

    /// <summary>
    /// 普通飞行时主推进喷焰的加速度需求归一化参考值，单位为 cells/s^2。
    /// 值越低，同样加速度下主喷焰越容易达到高功率。
    /// </summary>
    public float jetMainAccelReferenceCellsPerSecondSq = 200f;

    /// <summary>
    /// <c>PiercingRun</c> 段使用的主推进加速度归一化参考值，单位为 cells/s^2。
    /// 运行时会取它和普通参考值中的较大者，避免高速突进时喷焰过早饱和。
    /// </summary>
    public float jetMainPierceAccelReferenceCellsPerSecondSq = 1000f;

    /// <summary>
    /// 主推进喷焰在满功率时允许达到的最大长度倍率。实际倍率随视觉功率从 1 插值到该值。
    /// </summary>
    public float jetMainMaxLengthMultiplier = 2.8f;

    /// <summary>
    /// 主推进喷焰在满功率时允许达到的最大宽度倍率。实际倍率随视觉功率从 1 插值到该值。
    /// </summary>
    public float jetMainMaxWidthMultiplier = 1.55f;

    /// <summary>
    /// Directional 制动时 RCS 喷焰的速度归一化参考值，单位为 cells/s。
    /// 当前水平速度越接近该值，前向 RCS 制动喷焰越强。
    /// </summary>
    public float jetRcsBrakeSpeedReferenceCellsPerSecond = 20f;

    /// <summary>
    /// Directional 制动时 RCS 喷焰的减速度潜力归一化参考值，单位为 cells/s^2。
    /// 值越低，同样减速度能力下制动喷焰越强。
    /// </summary>
    public float jetRcsDecelReferenceCellsPerSecondSq = 250f;

    /// <summary>
    /// RCS 喷焰在满功率时允许达到的最大长度倍率。实际倍率随视觉功率从 1 插值到该值。
    /// </summary>
    public float jetRcsMaxLengthMultiplier = 2.4f;

    /// <summary>
    /// RCS 喷焰在满功率时允许达到的最大宽度倍率。实际倍率随视觉功率从 1 插值到该值。
    /// </summary>
    public float jetRcsMaxWidthMultiplier = 1.45f;

    /// <summary>
    /// <c>PiercingRun</c> 段的喷焰视觉强化倍率。主喷焰和 RCS 喷焰都会至少按 1 倍处理。
    /// </summary>
    public float jetPierceVisualMultiplier = 1.35f;

    /// <summary>
    /// 喷焰绘制的最小视觉功率阈值。所有喷口功率都不高于该值时整批跳过绘制；
    /// 单个喷口功率不高于该值时跳过该喷口。
    /// </summary>
    public float jetFlameMinDrawPower = 0.015f;

    public bool jetMainTrailEnabled = true;

    public string jetMainTrailTexPath = "MiliraExpandedXY/Effect/trail/EnergyTrail5";

    public int jetMainTrailMaxPoints = 60;

    public int jetMainTrailHoldTicks = 8;

    public int jetMainTrailFadeTicks = 30;

    public int jetMainTrailSampleIntervalTicks = 1;

    public float jetMainTrailMinSampleDistance = 0.05f;

    public float jetMainTrailWidth = 1f;

    public float jetMainTrailLengthPowerMultiplier = 1f;

    public float jetMainTrailMinPower = 0.015f;

    public float jetMainTrailHeadFadeStrength = 0.01f;

    public Color jetMainTrailTailColor = new(1f, 0.72f, 0.22f, 1f);

    public Color jetMainTrailHeadColor = new(1f, 0.96f, 0.78f, 1f);

    /// <summary>
    /// 触发转向 RCS 喷焰的 yaw 变化阈值，单位为度。
    /// 当前 tick 实际偏航变化小于等于该值时不会因为转向点亮 RCS。
    /// </summary>
    public float jetRcsTurnAngleThresholdDeg = 1f;

    /// <summary>
    /// Omni 模式下允许转向 RCS 喷焰出现的最高水平速度，单位为 cells/s。
    /// 小于等于 0 表示不按速度限制；Directional 模式不受此限制。
    /// </summary>
    public float jetRcsOmniTurnMaxSpeedCellsPerSecond = 60f;

    /// <summary>
    /// Omni 平移时 RCS 喷焰的加速度归一化参考值，单位为 cells/s^2。
    /// 控制侧移/纵移加速度对 RCS 视觉功率的贡献。
    /// </summary>
    public float jetRcsOmniMoveAccelReferenceCellsPerSecondSq = 120f;

    /// <summary>
    /// Omni 平移时 RCS 喷焰的持续速度归一化参考值，单位为 cells/s。
    /// 与 <see cref="jetRcsOmniMoveSustainPowerWeight"/> 共同决定匀速移动时是否保留少量喷焰。
    /// </summary>
    public float jetRcsOmniMoveSpeedReferenceCellsPerSecond = 2f;

    /// <summary>
    /// Omni 平移时速度维持项的权重。0 表示只根据加速度点亮 RCS；
    /// 值越高，匀速侧移或纵移时 RCS 喷焰越容易持续显示。
    /// </summary>
    public float jetRcsOmniMoveSustainPowerWeight = 0.2f;

    public CompProperties_DemoDroneRuntime()
    {
        compClass = typeof(Comp_DemoDroneRuntime);
    }

    public List<DecisionUnitConfig> ResolveDecisionUnitConfigs() =>
        decisionUnits != null
            ? decisionUnits
            : DefaultDecisionUnitConfigs.Build();

    public List<string> ResolveDefaultInstalledExecuteModuleIds()
    {
        if (defaultInstalledExecuteModuleIds != null)
        {
            return defaultInstalledExecuteModuleIds;
        }

        List<DroneExecuteModuleDef> fromDefs = DefDatabase<DroneExecuteModuleDef>.AllDefsListForReading;
        if (fromDefs != null && fromDefs.Count > 0)
        {
            List<string> ids = new(fromDefs.Count);
            for (int i = 0; i < fromDefs.Count; i++)
            {
                string id = fromDefs[i]?.defName?.Trim();
                if (!string.IsNullOrWhiteSpace(id))
                {
                    ids.Add(id);
                }
            }

            if (ids.Count > 0)
            {
                return ids;
            }
        }

        return new List<string> { "None" };
    }

    public List<ThingDefCountClass> ResolveEditorBuildCostList() =>
        editorBuildCostList != null && editorBuildCostList.Count > 0
            ? editorBuildCostList
            : new List<ThingDefCountClass> { new(ThingDefOf.Steel, 1) };

    public List<ThingDefCountClass> ResolveEditorRefundList() =>
        editorRefundList != null && editorRefundList.Count > 0
            ? editorRefundList
            : new List<ThingDefCountClass> { new(ThingDefOf.Steel, 1) };
}
