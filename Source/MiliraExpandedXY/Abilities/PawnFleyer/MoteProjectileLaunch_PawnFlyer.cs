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
public class MoteProjectileLaunch_PawnFlyer : MEXYSkill_PawnFlyer
{
    internal Sustainer sustainer;
    internal float sustainerDelayPercen = 0.1f;

    FleckConfig fleckConfig =>
        (def.GetModExtension<DirectionalFleck_ModExtension>()?.FleckConfigDict["concentrateEnergy"])
        ?? default;
    internal bool projectileMoteCreated = false;
    internal bool projectileLaunched = false;
    internal bool wingSwaySoundPlayed = false;
    internal override bool drawContainedThing => true;
    internal override IntVec3 dropOfPos => startVec.ToIntVec3();
    internal virtual float stage1CreateMote => 0.01f;
    internal virtual float stage2StartRelease => 0.6f;
    internal virtual float wingSwayTimeRange => 0.1f;
    protected List<ProjectileLauncher_Mote> warmUpMotes = new List<ProjectileLauncher_Mote>();

    protected virtual float transparencyMax => stage2StartRelease;
    internal virtual float wingAngle =>
        EasingUtility.InterpolateWithPivotEase(
            flightProgress,
            0f, // 起始角度
            30f, // 中间（pivot）角度
            -10f, // 结束角度
            EasingUtility.EaseOutQuad, // 进入阶段缓动（这里用线性）
            EasingUtility.EaseOutQuad, // 主阶段缓动（这里用线性）
            0f, // rangeStart
            stage2StartRelease + wingSwayTimeRange, // rangeEnd
            stage2StartRelease / (stage2StartRelease + wingSwayTimeRange) // prepareRatio = stage1ReachedLowAltitude / stage2StartLaunch
        );

    public MoteProjectileLaunch_PawnFlyer()
    {
        GroundPosPercentageCurve = (t) => 0;
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (flightProgress < stage2StartRelease + wingSwayTimeRange)
        {
            AngelWingEffect(drawLoc, wingAngle, default);
        }

        base.DrawAt(drawLoc, flip);
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
    }

    protected override void Tick()
    {
        if (sustainer == null)
        {
            SustainerInit();
        }

        if (sustainer != null && !sustainer.Ended && flightProgress < stage2StartRelease + sustainerDelayPercen)
        {
            sustainer.Maintain();
        }
        if (flightProgress > stage2StartRelease && !wingSwaySoundPlayed)
        {
            Defof_MEXY.MEXY_AirySound.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
            wingSwaySoundPlayed = true;
        }
        if (flightProgress < stage2StartRelease + wingSwayTimeRange)
        {
            int emitAmount = flightProgress > stage2StartRelease ? 8 : 1;
            float featherAngle = wingAngle - 120f;
            if (DirectionUtils.IsVertical(direction))
            {
                EmitFleckBurst(-wingAngle, -featherAngle, emitAmount, angleWingMesh.x / 2);
                EmitFleckBurst(wingAngle, featherAngle, emitAmount, angleWingMesh.x / 2);
            }
            else
            {
                bool flipped = DirectionUtils.GetDirection(direction) == QuadDirection.Left;
                EmitFleckBurst(
                    flipped ? -wingAngle : wingAngle,
                    flipped ? -featherAngle : featherAngle,
                    emitAmount,
                    angleWingMesh.x / 2
                );
            }
        }
        if (flightProgress < stage2StartRelease && !fleckConfig.Equals(default(FleckConfig)))
        {
            FleckUtilities.EmitDirectionalBurst(
                fleckConfig.fleckDef,
                effectivePos,
                Map,
                fleckConfig.angleRange,
                fleckConfig.speedRange,
                fleckConfig.scaleRange,
                fleckConfig.rotationRange,
                fleckConfig.rotationRateRange,
                fleckConfig.positionRadiusRange,
                fleckConfig.fleckUsesAngleForVelocity,
                fleckConfig.rotateTowardsCenter,
                fleckConfig.count,
                fleckConfig.ticksBetweenBursts
            );
        }
        if (flightProgress > stage1CreateMote && !projectileMoteCreated)
        {
            MoteCreation();
            projectileMoteCreated = true;
        }

        if (flightProgress > stage2StartRelease && !projectileLaunched)
        {
            MoteLaunch();
            projectileLaunched = true;
        }
        base.Tick();
    }

    internal virtual void SustainerInit()
    {
        SoundInfo soundInfo = SoundInfo.InMap(
            new TargetInfo(effectivePos.ToIntVec3(), Map),
            MaintenanceType.PerTick
        );
        sustainer = Defof_MEXY.MEXY_ChargeWarmupDoubleSpeed.TrySpawnSustainer(soundInfo);
    }

    internal virtual void MoteCreation() { }

    internal virtual void MoteLaunch()
    {
        if (warmUpMotes.Count == 0)
            return;
        foreach (ProjectileLauncher_Mote mote in warmUpMotes)
        {
            mote.warmupCompleted = true;
        }
        warmUpMotes.Clear();
    }

    internal override void DrawEffectSymbol()
    {
        Vector3 meshScale = new Vector3(effectSymbolSize, 0f, effectSymbolSize);
        float transparency = Mathf.Clamp(flightProgress / transparencyMax, 0f, 0.75f);

        effectMPB.SetColor("_Color", new Color(1f, 1f, 1f, transparency));

        var circleMatrix = Matrix4x4.TRS(effectSymbolLoc, Quaternion.identity, meshScale);
        Graphics.DrawMesh(
            MeshPool.plane10,
            circleMatrix,
            MaterialLib.effectInnerRuneMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
