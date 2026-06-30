using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Demo;

/// <summary>演示无人机实体：逻辑格随宿主，绘制位置与偏航由 <see cref="Comp_DemoDroneRuntime"/> 飞控驱动。</summary>
public class MEXY_DemoDrone : ThingWithComps
{
    /// <summary>
    /// 逻辑格钉在 owner，视觉由飞控偏移；不参与对殖民者移动的阻挡。
    /// </summary>
    public override bool BlocksPawn(Pawn pawn)
    {
        return false;
    }

    public override Vector3 DrawPos
    {
        get
        {
            Comp_DemoDroneRuntime runtime = GetComp<Comp_DemoDroneRuntime>();
            if (runtime == null)
            {
                return base.DrawPos;
            }

            Vector3 pos = runtime.GetVisualDrawPos();
            float yaw = runtime.GetCurrentYaw();
            float bank = runtime.GetBankRoll();
            Vector3 side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            pos += side * (bank / 600f);
            return pos;
        }
    }

    /// <summary>
    /// 默认 <see cref="Thing.DrawAt"/> 用 <see cref="Rotation"/>（四向），不会应用飞控里的连续 yaw。
    /// 覆盖此处用航向角绘制网格。
    /// </summary>
    /// <remarks>
    /// ThingDef 为 <c>RealtimeOnly</c> 时原版不会调用 <see cref="ThingComp.PostDraw"/>，路径调试须在每次 <see cref="DrawAt"/> 末尾显式绘制。
    /// </remarks>
    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        Comp_DemoDroneRuntime runtime = GetComp<Comp_DemoDroneRuntime>();
        if (runtime == null)
        {
            base.DrawAt(drawLoc, flip);
            return;
        }

        float yaw = runtime.GetCurrentYaw();
        Material baseMat = Graphic.MatSingleFor(this);
        if (runtime.TryGetTransitionDrawData(
                baseMat,
                out Material introDroneMat,
                out MaterialPropertyBlock introDroneBlock,
                out Material introGravityMat,
                out MaterialPropertyBlock introGravityBlock,
                out _,
                out float transitionAlpha))
        {
            Mesh droneMesh = MeshPool.GridPlane(Graphic.drawSize);
            Matrix4x4 droneMatrix = Matrix4x4.TRS(drawLoc, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            Graphics.DrawMesh(droneMesh, droneMatrix, introDroneMat, 0, null, 0, introDroneBlock);
            runtime.DrawBodyGlow(drawLoc, yaw, Graphic.drawSize, transitionAlpha, Comp_DemoDroneRuntime.SpawnIntroDroneGlowRenderQueue);

            Vector3 gravityDrawLoc = drawLoc;
            gravityDrawLoc.y = AltitudeLayer.MetaOverlays.AltitudeFor();
            Mesh gravityMesh = MeshPool.GridPlane(new Vector2(Graphic.drawSize.x * 1.5f, Graphic.drawSize.y * 1.5f));
            Matrix4x4 gravityMatrix = Matrix4x4.TRS(gravityDrawLoc, Quaternion.identity, Vector3.one);
            Graphics.DrawMesh(gravityMesh, gravityMatrix, introGravityMat, 0, null, 0, introGravityBlock);
            runtime.DrawPathWaypointDebugOverlay();
            runtime.DrawExecuteModuleOverlays();
            return;
        }

        Mesh mesh = MeshPool.GridPlane(Graphic.drawSize);
        Matrix4x4 matrix = Matrix4x4.TRS(drawLoc, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
        runtime.DrawJetFlames(drawLoc, yaw, Graphic.drawSize);
        Graphics.DrawMesh(mesh, matrix, runtime.GetDroneBodyMaterial(baseMat) ?? baseMat, 0);
        runtime.DrawBodyGlow(drawLoc, yaw, Graphic.drawSize);
        runtime.DrawAutoPierceBladeHead(drawLoc, yaw, Graphic.drawSize);
        runtime.DrawPathWaypointDebugOverlay();
        runtime.DrawExecuteModuleOverlays();
    }
}
