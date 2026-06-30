using System;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Linq;
using AncotLibrary;
using JetBrains.Annotations;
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
public class ScytheSlash_LuxPlume_PawnFlyer : MEXYSkill_PawnFlyer
{
    internal override bool drawContainedThing => true;
    internal override IntVec3 dropOfPos => startVec.ToIntVec3();
    protected float preDelay = 0.0f;
    protected float scytheSwingStart = 0.3f;
    protected bool soundEffectPlayed = false;
    protected float damageStart = 0.6f;
    protected float scytheSwingEnd = 0.94f;
    protected float finalEnd = 1.0f;

    protected HediffDef scytheMarkHediffDef = Defof_MEXY.MEXY_ScytheMark;

    protected HashSet<IntVec3> damagedCells = new HashSet<IntVec3>();
    float maxScaleXZ => FloatValue("flyerDirect_Range", 26f);

    protected float CurrentScytheScaleXZ
    {
        get
        {
            //Vector3 dir = DestinationPos - effectivePos;
            //float dist = dir.magnitude;
            //float maxScaleXZ = Mathf.Clamp(dist, 0f, 100f);

            if (flightProgress < preDelay)
            {
                return 0;
            }
            else if (flightProgress < scytheSwingStart)
            {
                // 阶段1：特效出现，慢-快-慢放大到75%
                float t = Mathf.InverseLerp(preDelay, scytheSwingStart, flightProgress);
                float easedT = EasingUtility.EaseInOutQuad(t);
                return Mathf.Lerp(0, maxScaleXZ * 0.75f, easedT);
            }
            else if (flightProgress < damageStart)
            {
                // 阶段2：蓄力结束后继续放大到100%
                float t = Mathf.InverseLerp(scytheSwingStart, damageStart, flightProgress);
                float easedT = EasingUtility.EaseInOutQuad(t);
                return Mathf.Lerp(maxScaleXZ * 0.75f, maxScaleXZ, easedT);
            }
            else if (flightProgress < scytheSwingEnd)
            {
                // 阶段3：伤害判定阶段，保持最大尺寸
                return maxScaleXZ;
            }
            else if (flightProgress <= finalEnd)
            {
                // 阶段4：挥舞结束后，慢-快-慢缩小到40%
                float t = Mathf.InverseLerp(scytheSwingEnd, finalEnd, flightProgress);
                float easedT = EasingUtility.EaseInOutQuad(t);
                return Mathf.Lerp(maxScaleXZ, maxScaleXZ * 0.4f, easedT);
            }
            else
            {
                return maxScaleXZ * 0.4f;
            }
        }
    }

    protected float CurrentScytheAngle =>
        EasingUtility.InterpolateWithPivotEase(
            flightProgress,
            -90f,
            -135f,
            135f,
            EasingUtility.EaseOutQuad,
            EasingUtility.EaseInQuad,
            preDelay,
            finalEnd,
            scytheSwingStart
        ) + (DestinationPos - effectivePos).AngleFlat();

    public ScytheSlash_LuxPlume_PawnFlyer()
    {
        GroundPosPercentageCurve = (t) => 0f;
    }

    protected override void Tick()
    {
        if (flightProgress > scytheSwingStart && !soundEffectPlayed)
        {
            soundEffectPlayed = true;
            Defof_MEXY.MEXY_ScytheChainMain.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
        }

        if (flightProgress >= damageStart && flightProgress <= scytheSwingEnd)
        {
            List<Pawn> damagedPawn = MEXY_Utilities.ApplyLineSwingDamage<Pawn>(
                effectivePos,
                CurrentScytheAngle,
                Mathf.Ceil(CurrentScytheScaleXZ),
                Map,
                FlyingPawn,
                damagedCells,
                Defof_MEXY.MEXY_Heliolysis,
                damageAmount,
                armorPenetration,
                armorPenetrationCE,
                t => t.Faction != FlyingPawn.Faction
            );

            foreach (Pawn pawn in damagedPawn)
            {
                if (pawn == null || pawn.Dead)
                    continue;
                float add = Rand.Range(0f, 1f) switch
                {
                    <= 0.4f => 1f,
                    <= 0.7f => 2f,
                    <= 0.9f => 3f,
                    _ => 4f,
                };
                Hediff existingHediff = pawn.health.hediffSet.GetFirstHediffOfDef(
                    scytheMarkHediffDef
                );
                if (existingHediff == null)
                {
                    BodyPartRecord part = pawn.RaceProps.body.AllParts[0];
                    if (part != null)
                    {
                        existingHediff = pawn.health.AddHediff(scytheMarkHediffDef, part);
                        existingHediff.Severity = add;
                    }
                }
                else
                {
                    existingHediff.Severity = Mathf.Clamp(existingHediff.Severity + add, 1f, 10f);
                }
            }
        }
        base.Tick();
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        float currentScaleXZ = CurrentScytheScaleXZ * 2f;

        Vector3 drawPos = MEXY_Utilities.CalculatePivotedOffset(
            effectivePos,
            default,
            CurrentScytheAngle,
            planeFliped: false
        );
        drawPos.y = AltitudeLayer.MetaOverlays.AltitudeFor();

        Material materialToUse =
            (flightProgress >= damageStart && flightProgress <= scytheSwingEnd)
                ? MaterialLib.weaponScytheSlashMaterial
                : MaterialLib.weaponScytheMaterial;

        Vector3 scytheScale = new Vector3(currentScaleXZ, 1f, currentScaleXZ);
        Matrix4x4 matrix = Matrix4x4.TRS(
            drawPos,
            Quaternion.Euler(0f, CurrentScytheAngle, 0f),
            scytheScale
        );
        Graphics.DrawMesh(MeshPool.plane10, matrix, materialToUse, 0);

        base.DrawAt(drawLoc, flip);
    }

    internal override void DrawEffectSymbol()
    {
        Vector3 meshScale = new Vector3(effectSymbolSize, 0f, effectSymbolSize);
        float transparency = Mathf.Clamp(flightProgress / scytheSwingStart, 0f, 0.75f);

        effectMPB.SetColor("_Color", new Color(1f, 1f, 1f, transparency));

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
            new Vector3(effectSymbolSize * 1.5f, 0f, effectSymbolSize * 1.5f)
        );
        Graphics.DrawMesh(
            MeshPool.plane10,
            weaponMatrix,
            MaterialLib.effectScytheMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
