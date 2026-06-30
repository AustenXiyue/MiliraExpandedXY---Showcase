using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using Milira;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Abilities;

public class Spear_Luxplume_PawnFlyer : FlyStrike_LuxPlume
{
    internal float cachedAngle = 0f;
    private bool flareExplosionFlashReleased;

    protected override void RebuildFlyStrikeCurves()
    {
        base.RebuildFlyStrikeCurves();
        AnimationCurve animationCurve3 = new AnimationCurve();
        animationCurve3.AddKey(0f, 180);
        animationCurve3.AddKey(stage1ReachedLowAltitude, 135);
        WeaponMeshAngleCurve = animationCurve3.Evaluate;
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        base.DrawAt(drawLoc, flip);
        if (drawContainedThing)
        {
            float aimAngle =
                flightProgress < stage3ReachedVertex
                    ? direction.AngleFlat() > 0f && direction.AngleFlat() < 180f
                        ? WeaponMeshAngleCurve(flightProgress)
                        : 0f - WeaponMeshAngleCurve(flightProgress)
                    : (DestinationPos - effectivePos).AngleFlat();

            cachedAngle = flightProgress < 0.999f ? aimAngle : cachedAngle;

            WeaponEffect(drawLoc, cachedAngle);
        }
    }

    internal virtual void WeaponEffect(Vector3 drawLoc, float aimAngle)
    {
        float num = aimAngle % 360f;
        Mesh mesh = aimAngle > 0f && aimAngle < 180f ? MeshPool.plane10 : MeshPool.plane10Flip;
        drawLoc.y = AltitudeLayer.PawnUnused.AltitudeFor();
        Matrix4x4 matrix = Matrix4x4.TRS(
            s: new Vector3(12f, 0f, 12f),
            pos: drawLoc,
            q: Quaternion.AngleAxis(num, Vector3.up)
        );
        Graphics.DrawMesh(mesh, matrix, MaterialLib.weaponSpearMaterial, 0);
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
        for (int i = 0; i < landingDirectlyImpactedThings.Count; i++)
        {
            if (landingDirectlyImpactedThings[i] is Pawn)
            {
                Pawn pawn = landingDirectlyImpactedThings[i] as Pawn;
                if (pawn.Faction != FlyingPawn.Faction && !pawn.Downed)
                {
                    //AncotUtility.DoDamage(
                    //    pawn,
                    //    Defof_MEXY.MEXY_Heliolysis,
                    //    damageAmount,
                    //    armorPenetration,
                    //    FlyingPawn
                    //);
                    DamageRouter.ApplyDamage(
                        pawn,
                        Defof_MEXY.MEXY_Heliolysis,
                        damageAmount,
                        explosionArmorPenetration,
                        explosionArmorPenetrationCE,
                        FlyingPawn,
                        null
                    );
                    //AncotUtility.DoDamage(
                    //    pawn,
                    //    Defof_MEXY.MEXY_Heliolysis,
                    //    damageAmount,
                    //    armorPenetration,
                    //    FlyingPawn
                    //);
                    DamageRouter.ApplyDamage(
                        pawn,
                        Defof_MEXY.MEXY_Heliolysis,
                        damageAmount,
                        armorPenetration,
                        armorPenetrationCE,
                        FlyingPawn,
                        null
                    );
                }
            }
        }

        base.LandingEffects();
        FleckCreationData landingCrackData = FleckMaker.GetDataStatic(
            DestinationPos,
            Map,
            Defof_MEXY.MEXY_SpearLux_LandingCrack,
            FloatValue("flyerExplosive_Range", 3.5f) * 3f
        );
        landingCrackData.rotation = Rand.Range(0f, 360f);
        Map.flecks.CreateFleck(landingCrackData);
    }

    protected override void Tick()
    {
        if (ticksFlying >= Mathf.Max(0, Mathf.RoundToInt(stage3ReachedVertex * ticksFlightTime) - 60) && !projectilReleased)
        {
            ReleaseProjectile(IntValue("flyer_NumProjectiles", 4));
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
        if (projectilReleased)
        {
            return;
        }
        float xOffset = 10;
        float zOffset = 20f;

        ThingDef projectileDef = Defof_MEXY.MEXY_Skyfaller_SpearLux;

        for (int i = 0; i < numToCreate; i++)
        {
            int delayTicks =
                numToCreate <= 1 ? 0 : Mathf.RoundToInt(Mathf.Lerp(0f, 136f, i / (float)(numToCreate - 1)));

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
            MaterialLib.effectSpearMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
