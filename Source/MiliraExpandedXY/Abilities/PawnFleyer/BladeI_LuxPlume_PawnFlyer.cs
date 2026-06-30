using System;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Linq;
using AncotLibrary;
using Milira;
using MiliraExpandedXY.Effects;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities;

[StaticConstructorOnStartup]
public class BladeI_LuxPlume_PawnFlyer : MEXYSkill_PawnFlyer
{
    protected bool startOfFlareReleased = false;
    internal override bool drawContainedThing => true;
    internal bool wingSwaySoundPlayed = false;
    internal override Vector3 effectSymbolLoc => DestinationPos;
    internal float stage1StartLaunch = 0.1f;
    internal float stage2StartSpeedDown = 0.8f;

    private HashSet<IntVec3> visitedCells = new HashSet<IntVec3>();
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

    public BladeI_LuxPlume_PawnFlyer()
    {
        EasedInterpCurve linearInterpCurve2 = new EasedInterpCurve();
        linearInterpCurve2.AddPoint(0f, 0f);
        linearInterpCurve2.AddPoint(stage1StartLaunch, 0f, ease: EasingUtility.EaseOutQuad);
        linearInterpCurve2.AddPoint(1f, 1f);
        GroundPosPercentageCurve = linearInterpCurve2.Evaluate;
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (flightProgress < stage2StartSpeedDown && targetDistance > 20)
        {
            drawLoc.y = AltitudeLayer.MetaOverlays.AltitudeFor();
            DrawAngelWing(
                drawLoc,
                targetAngle + wingAngle,
                false,
                angleWingMesh,
                angleWingTransparency
            );
            DrawAngelWing(
                drawLoc,
                targetAngle - wingAngle,
                true,
                angleWingMesh,
                angleWingTransparency
            );
        }

        if (flightProgress < 0.999f)
        {
            WeaponEffect(drawLoc, targetAngle);
        }
        base.DrawAt(drawLoc, flip);
    }

    internal virtual void WeaponEffect(Vector3 drawLoc, float aimAngle)
    {
        float num = aimAngle;
        Mesh mesh =
            aimAngle > 20f && aimAngle < 160f ? MeshPool.plane10
            : !(aimAngle > 200f) || !(aimAngle < 340f) ? MeshPool.plane10
            : MeshPool.plane10Flip;
        num %= 360f;
        drawLoc.y = AltitudeLayer.PawnUnused.AltitudeFor();
        Matrix4x4 matrix = Matrix4x4.TRS(
            s: new Vector3(4f, 0f, 8f),
            pos: drawLoc,
            q: Quaternion.AngleAxis(num, Vector3.up)
        );
        Graphics.DrawMesh(mesh, matrix, MaterialLib.weaponKatanaMaterial, 0);
    }

    protected override void Tick()
    {
        if (!wingSwaySoundPlayed)
        {
            Defof_MEXY.MEXY_AirySound.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
            Defof_MEXY.MEXY_WingSwayFast.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
            Defof_MEXY.MEXY_AirShockWave.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
            Defof_MEXY.MEXY_SwordSlashMajor.PlayOneShot(
                new TargetInfo(effectivePos.ToIntVec3(), Map)
            );
            wingSwaySoundPlayed = true;
        }
        if (flightProgress > stage1StartLaunch && targetDistance > 20f)
        {
            ReleaseStartOfFlare();
        }
        if (flightProgress > stage1StartLaunch)
        {
            MEXY_Utilities.ApplyRadialDamage<Pawn>(
                center: effectivePos,
                radius: FloatValue("flyerDirect_Range", 1.9f),
                map: Map,
                instigator: FlyingPawn,
                visitedCells: visitedCells,
                damageDef: Defof_MEXY.MEXY_Heliolysis,
                damageAmount: damageAmount,
                armorPenetration: armorPenetration,
                armorPenetrationCE: armorPenetrationCE,
                t => t.Faction != FlyingPawn.Faction,
                visualFleck: false
            );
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

    internal override void DrawEffectSymbol()
    {
        base.DrawEffectSymbol();
        Vector3 meshScale = new Vector3(effectSymbolSize, 0f, effectSymbolSize);
        float transparency = Mathf.Clamp(flightProgress / stage1StartLaunch, 0f, 0.75f);

        effectMPB.SetColor("_Color", new Color(1f, 1f, 1f, transparency));

        var wingMatrix = Matrix4x4.TRS(
            effectSymbolLoc - new Vector3(0f, 0f, 0.05f * effectSymbolSize),
            Quaternion.identity,
            meshScale
        );
        Graphics.DrawMesh(
            MeshPool.plane10,
            wingMatrix,
            MaterialLib.effectWingMaterial,
            0,
            null,
            0,
            effectMPB
        );

        var circleMatrix = Matrix4x4.TRS(effectSymbolLoc, Quaternion.identity, meshScale);
        Graphics.DrawMesh(
            MeshPool.plane10,
            circleMatrix,
            MaterialLib.effectInnerRuneWithRingMaterial,
            0,
            null,
            0,
            effectMPB
        );

        var weaponMatrix = Matrix4x4.TRS(
            effectSymbolLoc,
            Quaternion.identity,
            new Vector3(effectSymbolSize, 0f, effectSymbolSize)
        );
        Graphics.DrawMesh(
            MeshPool.plane10,
            weaponMatrix,
            MaterialLib.effectBladeMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
