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
public class Hammer_Luxplume_PawnFlyer : FlyStrike_LuxPlume
{
    internal static float knockBackDistance;
    private bool flareExplosionFlashReleased;

    public Hammer_Luxplume_PawnFlyer()
    {
        knockBackDistance = 8.7f;
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        base.DrawAt(drawLoc, flip);
        if (drawContainedThing)
        {
            float aimAngle =
                base.direction.AngleFlat() > 0f && base.direction.AngleFlat() < 180f
                    ? WeaponMeshAngleCurve(flightProgress)
                    : 0f - WeaponMeshAngleCurve(flightProgress);

            WeaponEffect(drawLoc, aimAngle);
        }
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
        Graphics.DrawMesh(mesh, matrix, MaterialLib.weaponHammerMaterial, 0);
    }

    internal override void FlareEffect(Vector3 drawLoc, float wingAngle, Vector3 extraOffset = default)
    {
        float num = wingAngle;
        Mesh mesh = MeshPool.plane10;
        num %= 360f;
        drawLoc.y = AltitudeLayer.MetaOverlays.AltitudeFor();

        float flareLastDrawProgress =
            Mathf.Floor(stage5AlittleBitBeforeLanding * ticksFlightTime) / ticksFlightTime;
        float growStart = flareLastDrawProgress - 10f / ticksFlightTime;
        float growProgress = Mathf.InverseLerp(growStart, flareLastDrawProgress, flightProgress);
        float flareScale = Mathf.Lerp(1f, 3f, Mathf.Clamp01(growProgress));
        Vector3 meshScale = new(48f * flareScale, 0f, 48f * flareScale);
        Matrix4x4 matrix = Matrix4x4.TRS(
            s: meshScale,
            pos: drawLoc,
            q: Quaternion.AngleAxis(num, Vector3.up)
        );
        Matrix4x4 matrixExtra = Matrix4x4.TRS(
            s: new Vector3(96f * flareScale, 0f, 96f * flareScale),
            pos: drawLoc,
            q: Quaternion.AngleAxis(num, Vector3.up)
        );

        effectMPB.SetColor(
            "_Color",
            new Color(1f, 1f, 1f, ExtraFlareTransparencyCurve(flightProgress))
        );
        Graphics.DrawMesh(mesh, matrix, MaterialLib.effectFlyFlareMaterial, 0);
        Graphics.DrawMesh(
            mesh,
            matrixExtra,
            MaterialLib.effectFlyFlareMaterial,
            0,
            null,
            0,
            effectMPB
        );
        Graphics.DrawMesh(
            mesh,
            matrixExtra,
            MaterialLib.effectFlyFlareMaterial,
            0,
            null,
            0,
            effectMPB
        );
        Vector3 scaleFactor = new Vector3(2, 1, 1);
        emitter1.EmitTrailConnected(
            Map,
            drawLoc,
            new List<(Vector3, FleckDef)>
            {
                (new Vector3(0f, 0f, 6f), Defof_MEXY.MEXY_JetTrailGoldFastOut),
                (new Vector3(0f, 0f, 6f), Defof_MEXY.MEXY_JetTrailRed),
            },
            scaleFactor
        );
    }

    internal override void LandingEffects()
    {
        base.LandingEffects();
        FleckCreationData landingCrackData = FleckMaker.GetDataStatic(
            DestinationPos,
            Map,
            Defof_MEXY.MEXY_HammerLux_LandingCrack,
            FloatValue("flyerExplosive_Range", 8.7f) * 2f
        );
        landingCrackData.rotation = Rand.Range(0f, 360f);
        Map.flecks.CreateFleck(landingCrackData);
        for (int i = 0; i < landingExplosionImpactedThings.Count; i++)
        {
            if (landingExplosionImpactedThings[i] is Pawn)
            {
                Pawn pawn = landingExplosionImpactedThings[i] as Pawn;
                if (pawn.Faction != FlyingPawn.Faction && !pawn.Downed)
                {
                    if (!pawn.Dead)
                    {
                        GravitationalUtility.ApplyRepulsiveForce(
                            DestinationPos.ToIntVec3(),
                            pawn,
                            knockBackDistance,
                            ignoreSize: true
                        );
                    }
                }
            }
        }
    }

    protected override void Tick()
    {
        if (flightProgress >= stage3ReachedVertex && !projectilReleased)
        {
            ReleaseProjectile(IntValue("flyer_NumProjectiles", 12));
        }
        if (flightProgress >= stage5AlittleBitBeforeLanding && !flareExplosionFlashReleased)
        {
            FleckMaker.Static(effectivePos, Map, Defof_MEXY.MEXY_HammerLux_FlareFlash, 100f);
            flareExplosionFlashReleased = true;
        }
        base.Tick();
    }

    private void ReleaseProjectile(int numToCreate)
    {
        if (projectilReleased || numToCreate <= 0)
        {
            projectilReleased = true;
            return;
        }
        float xOffset = 50f;
        float zOffset = 20f;

        ThingDef projectileDef = Defof_MEXY.MEXY_Feather_Skyfaller;
        for (int i = 0; i < numToCreate; i++)
        {
            int delayTicks = i == 0 ? 0 : Rand.RangeInclusive(0, 20);

            float x = Rand.Range(-xOffset, xOffset);
            float z = Rand.Range(0, zOffset) + 100f;
            Vector3 newPos = effectivePos + new Vector3(x, 0f, z);

            Projectile projectile = (Projectile)
                GenSpawn.Spawn(projectileDef, startVec.ToIntVec3(), Map);
            if (projectile is CustomTrajectory_Projectile customProjectile)
            {
                customProjectile.effectiveOrigin = newPos;
                customProjectile.delayTicks = delayTicks;
            }
            projectile.Launch(
                FlyingPawn,
                startVec,
                target,
                target,
                ProjectileHitFlags.IntendedTarget
            );
        }
        projectilReleased = true;
    }

    internal override void DrawEffectSymbol()
    {
        base.DrawEffectSymbol();
        var weaponMatrix = Matrix4x4.TRS(
            effectSymbolLoc,
            Quaternion.identity,
            new Vector3(effectSymbolSize * 1.5f, 0f, effectSymbolSize * 1.5f)
        );
        Graphics.DrawMesh(
            MeshPool.plane10,
            weaponMatrix,
            MaterialLib.effectHammerMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
