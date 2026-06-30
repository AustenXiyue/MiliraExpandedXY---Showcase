using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Library;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY;

public class LuxSpear_LandToSky_Projectile : MeshDraw_Main_Projectile
{
    internal override Vector3 effectivePos
    {
        get
        {
            return base.effectivePos
                + heightCurve.Evaluate(flightProgress) * new Vector3(0f, 0f, 1f);
        }
    }

    internal Vector3 vertexPos = Vector3.zero;
    internal override Quaternion rotation
    {
        get
        {
            if (flightProgress < customProjectile.vertexLocationPercentage)
            {
                {
                    return Quaternion.LookRotation((vertexPos - origin).Yto0());
                }
            }
            else
            {
                return Quaternion.LookRotation((destination - effectivePos).Yto0());
            }
        }
    }
    internal virtual AnimationCurve heightCurve
    {
        get
        {
            AnimationCurve heightCurve = new AnimationCurve();
            heightCurve.AddKey(0f, 0f);
            heightCurve.AddKey(
                customProjectile.vertexLocationPercentage,
                customProjectile.vertexHeight
            );
            heightCurve.AddKey(1f, 0f);
            return heightCurve;
        }
    }

    public override void Launch(
        Thing launcher,
        Vector3 origin,
        LocalTargetInfo usedTarget,
        LocalTargetInfo intendedTarget,
        ProjectileHitFlags hitFlags,
        bool preventFriendlyFire = false,
        Thing equipment = null,
        ThingDef targetCoverDef = null
    )
    {
        base.Launch(
            launcher,
            origin,
            usedTarget,
            intendedTarget,
            hitFlags,
            preventFriendlyFire,
            equipment,
            targetCoverDef
        );
        Vector3 travelled =
            (destination - origin).Yto0() * customProjectile.vertexLocationPercentage;
        Vector3 groundPos = origin.Yto0() + travelled;
        vertexPos =
            groundPos
            + heightCurve.Evaluate(customProjectile.vertexLocationPercentage)
                * new Vector3(0f, 0f, 1f);
    }

    public override void PlayLaunchSound()
    {
        if (playedLaunchSound)
            return;
        Defof_MEXY.MEXY_ProjectileLaunchAiry.PlayOneShot(
            new TargetInfo(effectivePos.ToIntVec3(), Map)
        );
        playedLaunchSound = true;
    }
}
