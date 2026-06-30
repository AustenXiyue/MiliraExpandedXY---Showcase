using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Library;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class MeshDraw_Main_Projectile : CustomTrajectory_Projectile
{
    internal Quaternion? forcedRotation;
    internal virtual Quaternion rotation
    {
        get
        {
            return forcedRotation ?? Quaternion.LookRotation((destination - effectivePos).Yto0());
        }
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        Mesh mesh = MeshPool.GridPlane(
                def.graphicData.drawSize * new Vector2(linearScale.x, linearScale.z)
            );
        Matrix4x4 matrix = Matrix4x4.TRS(
            s: Vector3.one,
            pos: effectivePos,
            q: rotation
        );
        Graphics.DrawMesh(
            mesh,
            matrix,
            DrawMat,
            0
        );
        base.DrawAt(drawLoc, flip);
    }
}
