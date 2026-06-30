using System.Collections.Generic;
using MiliraExpandedXY;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities
{
    [StaticConstructorOnStartup]
    public class RoundSlash_LuxPlume : Luxplume_PawnFlyer
    {
        internal override bool drawContainedThing => true;
        internal bool wingSwaySoundPlayed = false;
        internal bool soundEffectPlayed = false;
        internal float stage2StartRelease = 0.5f;
        protected override float transparencyMax => stage2StartRelease;
        internal override IntVec3 dropOfPos => startVec.ToIntVec3();
        private Vector3 slashPivot = new Vector3(3f, 0f, -1.28f);
        float baseAngle => direction.AngleFlat();

        internal HashSet<IntVec3> leftDamagedCells = new HashSet<IntVec3>();
        internal HashSet<IntVec3> rightDamagedCells = new HashSet<IntVec3>();
        internal virtual float wingAngle =>
            EasingUtility.InterpolateWithPivotEase(
                flightProgress,
                -60,
                -115,
                45f,
                EasingUtility.EaseOutQuad,
                EasingUtility.EaseInQuad,
                prepareRatio: stage2StartRelease
            );

        public RoundSlash_LuxPlume()
        {
            GroundPosPercentageCurve = (t) => 0;
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            DrawAngelWing(
                drawLoc,
                baseAngle - wingAngle,
                true,
                angleWingMesh,
                angleWingTransparency
            );
            DrawAngelWing(
                drawLoc,
                baseAngle + wingAngle,
                false,
                angleWingMesh,
                angleWingTransparency
            );
            base.DrawAt(drawLoc, flip);
        }

        protected override void Tick()
        {
            if (!wingSwaySoundPlayed)
            {
                wingSwaySoundPlayed = true;
                Defof_MEXY.MEXY_LongAirySound.PlayOneShot(
                    new TargetInfo(effectivePos.ToIntVec3(), Map)
                );
            }
            if (flightProgress > stage2StartRelease && !soundEffectPlayed)
            {
                soundEffectPlayed = true;
                Defof_MEXY.MEXY_SwordSlashMajor.PlayOneShot(
                    new TargetInfo(effectivePos.ToIntVec3(), Map)
                );
            }
            int emitAmount =
                flightProgress > (stage2StartRelease + (1 - stage2StartRelease) * 0.3f) ? 1 : 0;
            EmitFleckBurst(
                baseAngle - wingAngle,
                baseAngle - wingAngle,
                emitAmount,
                angleWingMesh.x * 0.33f
            );
            EmitFleckBurst(
                baseAngle + wingAngle,
                baseAngle + wingAngle,
                emitAmount,
                angleWingMesh.x * 0.33f
            );
            // 同样用 dynamicOffset 计算伤害方向
            float dynamicOffset = EasingUtility.InterpolateWithPivotEase(
                flightProgress,
                150,
                180,
                0,
                EasingUtility.EaseOutQuad,
                EasingUtility.EaseInQuad,
                prepareRatio: stage2StartRelease
            );

            if (flightProgress > stage2StartRelease)
            {
                float angleLeft = baseAngle + dynamicOffset;
                float angleRight = baseAngle - dynamicOffset;
                List<Pawn> pawnsImpacted = new List<Pawn>();
                // 左侧伤害
                pawnsImpacted.AddRange(
                    MEXY_Utilities.ApplyLineSwingDamage<Pawn>(
                        MEXY_Utilities.CalculatePivotedOffset(
                            effectivePos,
                            new Vector3(1f, 0f, 0f),
                            angleLeft,
                            new Vector3(0f, 0f, 0f),
                            planeFliped: true
                        ),
                        baseAngle + dynamicOffset,
                        FloatValue("flyerDirect_Range", 8f),
                        Map,
                        FlyingPawn,
                        leftDamagedCells,
                        DamageDefOf.Cut,
                        damageAmount,
                        armorPenetration,
                        armorPenetrationCE,
                        t => t.Faction != FlyingPawn.Faction
                    )
                );
                // 右侧伤害
                pawnsImpacted.AddRange(
                    MEXY_Utilities.ApplyLineSwingDamage<Pawn>(
                        MEXY_Utilities.CalculatePivotedOffset(
                            effectivePos,
                            new Vector3(1f, 0f, 0f),
                            angleRight,
                            new Vector3(0f, 0f, 0f),
                            planeFliped: false
                        ),
                        baseAngle - dynamicOffset,
                        FloatValue("flyerDirect_Range", 8f),
                        Map,
                        FlyingPawn,
                        rightDamagedCells,
                        DamageDefOf.Cut,
                        damageAmount,
                        armorPenetration,
                        armorPenetrationCE,
                        t => t.Faction != FlyingPawn.Faction
                    )
                );

                for (int i = 0; i < pawnsImpacted.Count; i++)
                {
                    Pawn pawn = pawnsImpacted[i];
                    if (pawn.Faction != FlyingPawn.Faction && !pawn.Downed)
                    {
                        if (!pawn.Dead)
                        {
                            GravitationalUtility.ApplyRepulsiveForce(
                                effectivePos.ToIntVec3(),
                                pawn,
                                FloatValue("flyerDirect_Range", 8f),
                                ignoreSize: true
                            );
                        }
                    }
                }
            }
            base.Tick();
        }

        internal void DrawSlashWing(Vector3 center, float angle, bool mirrored)
        {
            center.y = AltitudeLayer.MetaOverlays.AltitudeFor();

            Mesh mesh = mirrored ? MeshPool.plane10Flip : MeshPool.plane10;

            Vector3 scale = new Vector3(8, 0f, 8);
            Vector3 offset = new(0f, 0f, 0f);

            Vector3 finalPos = MEXY_Utilities.CalculatePivotedOffset(
                center,
                slashPivot,
                angle,
                offset,
                mirrored
            );
            Quaternion rot = Quaternion.AngleAxis(angle, Vector3.up);

            Matrix4x4 matrix = Matrix4x4.TRS(finalPos, rot, scale);
            Graphics.DrawMesh(mesh, matrix, MaterialLib.wingAngelMaterial, 0);
        }
    }
}
