using System;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Library;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class LandToSky_Main_Projectile : CustomTrajectory_Projectile
{
    private SmoothTrailEmitter trailEmitter;
    private List<Vector3> curvePoints = new List<Vector3>();
    private List<Vector3> fixedCurvePoints = new List<Vector3>();
    private List<Vector3> dynamicCurvePoints = new List<Vector3>();
    internal int backValue = 0;

    internal override Vector3 effectivePos
    {
        get
        {
            if (curvePoints.Count == 0)
            {
                return origin.Yto0();
            }
            float exactIndex = Mathf.Clamp01(flightProgress) * (curvePoints.Count - 1);
            int indexFloor = Mathf.FloorToInt(exactIndex);
            int indexCeil = Mathf.Clamp(indexFloor + 1, 0, curvePoints.Count - 1);

            float t = exactIndex - indexFloor;

            Vector3 interpolatedPos = Vector3.Lerp(
                curvePoints[indexFloor],
                curvePoints[indexCeil],
                t
            );
            return interpolatedPos + backCurve.Evaluate(flightProgress) * new Vector3(1f, 0f, 0f);
        }
    }

    public Vector3 vertexPos
    {
        get
        {
            float MapHeight = Map.Size.z + 80f;
            //return origin.Yto0() + (destination - origin).Yto0() * customProjectile.vertexLocationPercentage + new Vector3(0f, 0f, customProjectile.vertexHeight);
            Vector3 tempVec3 =
                origin.Yto0()
                + (destination - origin).Yto0() * customProjectile.vertexLocationPercentage;
            tempVec3.z = MapHeight;
            return tempVec3;
        }
    }

    public LandToSky_Main_Projectile()
    {
        playedLaunchSound = true;
        trailEmitter = new SmoothTrailEmitter();
    }

    public virtual AnimationCurve backCurve
    {
        get
        {
            AnimationCurve backCurve = new AnimationCurve();
            backCurve.AddKey(0f, 0f);
            backCurve.AddKey(0.2f, backValue);
            backCurve.AddKey(0.8f, 0f);
            return backCurve;
        }
    }

    public virtual AnimationCurve scaleCurve
    {
        get
        {
            AnimationCurve scaleCurve = new AnimationCurve();
            scaleCurve.AddKey(0f, 0.1f);
            scaleCurve.AddKey(0.3f, 1f);
            return scaleCurve;
        }
    }

    protected override void Tick()
    {
        UpdateDynamicCurve();
        //trailEmitter.EmitTrail(Map, effectivePos, new List<(Vector3, FleckDef)> { (new Vector3(0f,0f,3f), Defof_MEXY.FeatherBrightFlashTrail) }, new Vector3(scaleCurve.Evaluate(flightProgress), scaleCurve.Evaluate(flightProgress), scaleCurve.Evaluate(flightProgress) * 2.5f), 15f);
        trailEmitter.EmitTrailConnected(
            Map,
            effectivePos,
            new List<(Vector3, FleckDef)>
            {
                (new Vector3(0f, 0f, 3f), Defof_MEXY.FeatherBrightFlashTrail),
            },
            new Vector3(
                scaleCurve.Evaluate(flightProgress),
                scaleCurve.Evaluate(flightProgress),
                Mathf.Clamp01(scaleCurve.Evaluate(flightProgress) * 2.5f)
            )
        );
        base.Tick();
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
        BuildInitialCurve(origin.Yto0(), vertexPos);
    }

    private void BuildInitialCurve(Vector3 start, Vector3 vertex)
    {
        List<Vector3> controlPoints = new() { start.Yto0(), vertex };
        fixedCurvePoints = CurveUtils.GetCurvePoints(controlPoints, 10f);
        fixedCurvePoints.Add(vertex);
    }

    private void UpdateDynamicCurve()
    {
        if (usedTarget == null || usedTarget.CenterVector3 == null)
            return;
        Vector3 newDestination = usedTarget.CenterVector3 + targetOffset;
        destination = newDestination;
        if (
            dynamicCurvePoints.Count > 0
            && MEXY_Utilities.IsCloseEnough(
                newDestination,
                dynamicCurvePoints[dynamicCurvePoints.Count - 1]
            )
        )
            return;
        List<Vector3> controlPoints = new() { vertexPos, newDestination };
        dynamicCurvePoints = CurveUtils.GetCurvePoints(controlPoints, 10f);
        dynamicCurvePoints.Add(newDestination);
        curvePoints.Clear();
        curvePoints.AddRange(fixedCurvePoints);
        curvePoints.AddRange(dynamicCurvePoints);
    }
}
