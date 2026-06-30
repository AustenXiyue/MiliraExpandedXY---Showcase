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
public class BurstEnergy_LuxPlume : Luxplume_PawnFlyer
{
    internal Sustainer sustainer;
    internal bool explosionDetonated = false;
    internal override bool drawContainedThing => true;
    internal float stage2StartRelease = 0.8f;
    protected override float transparencyMax => stage2StartRelease;
    Vector3 extraOffset =>
        new Vector3(
            0f,
            0f,
            2
                - (
                    Mathf.Clamp01((flightProgress - stage2StartRelease) / (1f - stage2StartRelease))
                    * 2f
                )
        );

    Vector3 localPivot = new Vector3(2f, 0f, 0f);
    Vector3 localPivot2 = new Vector3(-2f, 0f, 0f);

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        ExplosionEffect(drawLoc, 0, extraOffset, localPivot);
        ExplosionEffect(drawLoc, 0, extraOffset, localPivot2);

        base.DrawAt(drawLoc, flip);
    }

    protected override void Tick()
    {
        if (sustainer == null)
        {
            SustainerInit();
        }

        if (sustainer != null && !sustainer.Ended)
        {
            sustainer.Maintain();
        }
        if (flightProgress > 0.999f && !explosionDetonated)
        {
            List<Thing> ignoreThings = MEXY_Utilities
                    .GetMapPawns(
                        Map,
                        FlyingPawn.Faction,
                        includeSameFaction: true,
                        includeAlly: true,
                        includeHostile: false,
                        includeNeutral: false
                    )
                    .Cast<Thing>()
                    .ToList();
            ignoreThings.Add(FlyingPawn);
            DamageRouter.GenerateExplosion(
                effectivePos.ToIntVec3(),
                Map,
                FloatValue("flyerExplosive_Range", 4f),
                Defof_MEXY.MEXY_Heliolysis,
                FlyingPawn,
                (int)explosionDamageAmount,
                explosionArmorPenetration,
                explosionArmorPenetrationCE,
                Defof_MEXY.Explosion_GiantBomb,
                doSoundEffects: true,
                ignoredThings: ignoreThings
            );
            List<Thing> list = new();
            list = RadialSearchUtilities.FindAllThingsOfTypeInRadius<Thing>(
                effectivePos.ToIntVec3(),
                base.Map,
                4f,
                t => t is Building
            );
            float buildingScale = FloatValue("flyerExplosive_BuildingScale", 3f);
            for (int i = 0; i < list.Count; i++)
            {
                DamageRouter.ApplyDamage(
                    list[i],
                    Defof_MEXY.MEXY_Heliolysis,
                    (int)(buildingScale * explosionDamageAmount),
                    explosionArmorPenetration,
                    explosionArmorPenetrationCE,
                    FlyingPawn,
                    null
                );
            }
            explosionDetonated = true;
        }
        base.Tick();
    }

    internal virtual void ExplosionEffect(
        Vector3 drawLoc,
        float wingAngle,
        Vector3 extraOffset = default,
        Vector3 localPivot = default
    )
    {
        float num = wingAngle;
        Mesh mesh = MeshPool.plane10;
        num %= 360f;
        drawLoc.y = AltitudeLayer.MetaOverlays.AltitudeFor();
        Vector3 meshScale = new Vector3(4f, 0f, 4f);
        Matrix4x4 matrix = Matrix4x4.TRS(
            s: meshScale,
            pos: MEXY_Utilities.CalculatePivotedOffset(
                drawLoc,
                localPivot,
                num,
                planeFliped: false,
                positionOffset: extraOffset
            ),
            q: Quaternion.AngleAxis(0, Vector3.up)
        );
        float transparency = Mathf.Clamp(flightProgress / stage2StartRelease, 0f, 1f);
        effectMPB.SetColor("_Color", new Color(1f, 1f, 1f, transparency));
        Graphics.DrawMesh(
            mesh,
            matrix,
            MaterialLib.effectExplosionFlareMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }

    internal virtual void SustainerInit()
    {
        SoundInfo soundInfo = SoundInfo.InMap(
            new TargetInfo(effectivePos.ToIntVec3(), Map),
            MaintenanceType.PerTick
        );
        sustainer = Defof_MEXY.MEXY_ChargeWarmupTripleSpeed.TrySpawnSustainer(soundInfo);
    }
}
