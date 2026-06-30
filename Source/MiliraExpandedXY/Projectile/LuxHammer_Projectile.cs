using System.Collections.Generic;
using AncotLibrary;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class LuxHammer_Projectile : MeshDraw_Main_Projectile
{
    internal override bool keepTrackingTarget => false;
    float targetAngle => (destination - effectivePos).Yto0().AngleFlat();
    float easingProgress => Mathf.Clamp01(EasingUtility.EaseInQuad(flightProgress));

    public LuxHammer_Projectile()
    {
        drawTargetMarker = false;
    }

    internal override Vector3 effectivePos
    {
        get
        {
            Vector3 originPos = effectiveOrigin ?? origin;
            Vector3 vector = (destination - originPos).Yto0() * easingProgress;
            effectivePosCache = originPos.Yto0() + vector + new Vector3(0f, 1f, 0f) * def.Altitude;
            return originPos.Yto0() + vector + new Vector3(0f, 1f, 0f) * def.Altitude;
        }
    }
    internal override Quaternion rotation
    {
        get
        {
            float angleOffset = (1 - easingProgress) * 90f + 60f;

            angleOffset = targetAngle > 0f && targetAngle < 180f ? -angleOffset : angleOffset;

            return Quaternion.Euler(0f, targetAngle + angleOffset, 0f);
        }
    }
}
