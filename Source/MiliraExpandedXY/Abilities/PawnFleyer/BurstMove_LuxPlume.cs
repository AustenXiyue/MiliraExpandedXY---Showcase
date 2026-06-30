using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities;

[StaticConstructorOnStartup]
public class BurstMove_LuxPlume : Luxplume_PawnFlyer
{
    protected bool startOfFlareReleased = false;
    internal override bool drawContainedThing => true;
    internal bool wingSwaySoundPlayed = false;
    internal float stage1StartLaunch = 0.2f;
    internal float stage2StartSpeedDown = 0.8f;
    protected override float transparencyMax => stage1StartLaunch;
    internal override Vector3 effectSymbolLoc => DestinationPos;
    internal float targetAngle => direction.AngleFlat();
    internal float targetDistance => (DestinationPos - startVec).MagnitudeHorizontal();
    internal virtual float wingAngle =>
        EasingUtility.InterpolateWithPivotEase(
            flightProgress,
            0, // 起始角度
            0, // 中间（pivot）角度
            -80, // 结束角度
            EasingUtility.EaseOutQuad, // 进入阶段缓动（这里用线性）
            EasingUtility.EaseOutQuad, // 主阶段缓动（这里用线性）
            0f, // rangeStart
            stage2StartSpeedDown, // rangeEnd
            stage1StartLaunch / stage2StartSpeedDown // prepareRatio = stage1ReachedLowAltitude / stage2StartLaunch
        );

    public BurstMove_LuxPlume()
    {
        EasedInterpCurve linearInterpCurve2 = new EasedInterpCurve();
        linearInterpCurve2.AddPoint(0f, 0f);
        linearInterpCurve2.AddPoint(0.55f, 0.7f);
        linearInterpCurve2.AddPoint(0.65f, 0.8f);
        linearInterpCurve2.AddPoint(stage2StartSpeedDown, 0.9f);
        linearInterpCurve2.AddPoint(1f, 1f);
        GroundPosPercentageCurve = linearInterpCurve2.Evaluate;
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (flightProgress < stage2StartSpeedDown && targetDistance > 20f)
        {
            drawLoc.y = AltitudeLayer.MetaOverlays.AltitudeFor();
            DrawAngelWing(
                drawLoc,
                targetAngle + wingAngle,
                false,
                angleWingMesh,
                angleWingTransparency
            );
            DrawAngelWing(drawLoc, targetAngle - wingAngle, true, angleWingMesh, angleWingTransparency);
        }
        base.DrawAt(drawLoc, flip);
    }

    protected override void Tick()
    {
        if (!wingSwaySoundPlayed)
        {
            Defof_MEXY.MEXY_AirySound.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
            Defof_MEXY.MEXY_WingSwayFast.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
            Defof_MEXY.MEXY_AirShockWave.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
            wingSwaySoundPlayed = true;
        }
        if (flightProgress > stage1StartLaunch && targetDistance > 20f)
        {
            ReleaseStartOfFlare();
        }
        base.Tick();
    }

    private void ReleaseStartOfFlare()
    {
        if (startOfFlareReleased)
        {
            return;
        }

        FleckCreationData data = FleckMaker.GetDataStatic(
            effectivePos,
            Map,
            Defof_MEXY.MEXY_RingShockWave
        );
        Vector3 vector = DestinationPos - effectivePos;
        float angle = vector.AngleFlat();
        data.rotation = angle;
        Map.flecks.CreateFleck(data);

        startOfFlareReleased = true;
    }
}
