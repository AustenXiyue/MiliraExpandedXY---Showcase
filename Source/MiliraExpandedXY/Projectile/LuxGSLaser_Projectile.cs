using System;
using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using UnityEngine.PlayerLoop;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY;

[StaticConstructorOnStartup]
public class LuxGSLaser_Projectile : MeshDraw_Main_Projectile
{
    //public Sustainer sustainer;
    internal override bool emitTrail => !showTargetMarker;
    internal int laserExistTicks = 0;
    internal int laserExistTicksMax = 2400;
    internal int targetCount = 5;
    internal List<TargetMarker> targetMarkers = new();
    internal List<Thing> targetedThings = new();
    internal float searchRange = 20f;
    internal bool showTargetMarker => flightProgress >= 0.99f;
    private static readonly MaterialPropertyBlock MatPropertyBlock = new();
    private static readonly Texture2D DistortionTex = ContentFinder<Texture2D>.Get(
        "MiliraExpandedXY/Effect/Tex/seamlessNoise"
    );
    internal Vector3 _exactPosition;
    public override Vector3 ExactPosition
    {
        get
        {
            if (_exactPosition == Vector3.zero || _exactPosition == null)
            {
                _exactPosition = origin.Yto0();
            }
            if (!Find.CameraDriver.CurrentViewRect.Contains(base.Position))
            {
                IntVec3 cameraLoc = Find.CameraDriver.MapPosition;
                if (cameraLoc.InBounds(base.Map) && !cameraLoc.Fogged(base.Map))
                {
                    _exactPosition = cameraLoc.ToVector3Shifted();
                    usedTarget = new LocalTargetInfo(cameraLoc);
                }
            }
            return _exactPosition;
        }
    }

    public LuxGSLaser_Projectile()
    {
        drawTargetMarker = false;
        forcedRotation = Quaternion.identity;
    }

    internal Vector3 effectiveDestination;
    internal override Vector3 effectivePos
    {
        get
        {
            Vector3 originPos = effectiveOrigin ?? origin;
            Vector3 vector =
                (effectiveDestination - originPos).Yto0() * Mathf.Clamp01(flightProgress);
            effectivePosCache = originPos.Yto0() + vector;
            return originPos.Yto0() + vector;
        }
    }

    protected override void Tick()
    {
        base.Tick();
        if (!showTargetMarker)
            return;
        laserExistTicks++;
        //if (sustainer == null)
        //{
        //    SustainerInit();
        //}
        //
        //if (sustainer != null && !sustainer.Ended)
        //{
        //    sustainer.Maintain();
        //}
        //sustainer.info = SoundInfo.InMap(
        //    new TargetInfo(targetMarkers[0].currentDrawPos.ToIntVec3(), Map),
        //    MaintenanceType.PerTick
        //);
        foreach (TargetMarker targetMarker in targetMarkers)
        {
            if (
                (
                    targetMarker.CheckAndHandleTargetInvalid()
                    || targetMarker.trackingDuplicated
                    || targetMarker.staticPos != null
                )
                && Find.TickManager.TicksGame % 60 == 0
            )
            {
                targetMarker.TrackClosestPawn();
            }
            targetMarker.Update();
            if (
                targetMarker.trackedThing != null
                && targetMarker.trackedThing is Pawn pawn
                && !targetMarker.relocating
                && this.IsHashIntervalTick(20)
            )
            {
                ThingDef weaponDef = null;
                if (launcher is Pawn pawnLauncher && pawnLauncher.equipment != null)
                {
                    weaponDef = pawnLauncher.equipment.Primary?.def;
                }
                DamageRouter.ApplyDamage(
                    pawn,
                    Defof_MEXY.MEXY_Heliolysis,
                    settingDamage,
                    armorPenetration: settingArmorPenetration,
                    armorPenetrationCE: settingArmorPenetrationCE,
                    instigator: launcher,
                    weaponDef: weaponDef
                );
            }
        }
    }

    //public virtual void SustainerInit()
    //{
    //    SoundInfo soundInfo = SoundInfo.InMap(
    //        new TargetInfo(DestinationCell, Map),
    //        MaintenanceType.PerTick
    //    );
    //    //sustainer = Defof_MEXY.MEXY_LaserBeamSoundEffect.TrySpawnSustainer(soundInfo);
    //}

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        base.DrawAt(drawLoc, flip);
        if (!showTargetMarker)
            return;

        foreach (TargetMarker targetMarker in targetMarkers)
        {
            targetMarker.SetAutoRotationSpeed(.5f);
            targetMarker.Draw();
        }

        Vector3 startPos = effectivePos;
        startPos.y = AltitudeLayer.MetaOverlays.AltitudeFor();

        foreach (TargetMarker marker in targetMarkers)
        {
            Vector3 endPos = marker.currentDrawPos;
            endPos.y = AltitudeLayer.MetaOverlays.AltitudeFor();

            Vector3 dir = endPos - startPos;
            float length = dir.magnitude;
            Quaternion rot = Quaternion.LookRotation(dir);
            Vector3 scale = new Vector3(1f, 1f, length);
            float num3 = 0.9f + Mathf.Sin(ticksToImpact * 0.3f) * 0.1f;
            Color color = new Color(1f, 0.961f, 0.84f, 0.95f);
            color.a *= num3;
            MatPropertyBlock.SetColor(ShaderPropertyIDs.Color, color);
            //MatPropertyBlock.SetTexture("_DistortionTex", DistortionTex);
            //MatPropertyBlock.SetVector("_distortionScrollSpeed", new Vector4(0.2f, 0.5f, 0f, 0f));
            //MatPropertyBlock.SetFloat("_distortionIntensity", 0.2f);

            // 主束绘制
            Matrix4x4 matrix = Matrix4x4.TRS(startPos + dir * 0.5f, rot, scale);
            Graphics.DrawMesh(
                MeshPool.plane10,
                matrix,
                MaterialPool.MatFrom(
                    "MiliraExpandedXY/Effect/WhiteLaser",
                    ShaderDatabase.MoteGlowDistorted,
                    MapMaterialRenderQueues.OrbitalBeam
                ),
                0,
                null,
                0,
                MatPropertyBlock
            );
            Matrix4x4 matrix2 = Matrix4x4.TRS(endPos, rot, new Vector3(3f, 3f, 3f));
            Graphics.DrawMesh(
                MeshPool.plane10,
                matrix2,
                MaterialPool.MatFrom(
                    "MiliraExpandedXY/Effect/Dots/WhiteParticle",
                    ShaderDatabase.MoteGlow,
                    MapMaterialRenderQueues.OrbitalBeam
                ),
                0,
                null,
                0,
                MatPropertyBlock
            );
            //Matrix4x4 matrix3 = Matrix4x4.TRS(endPos, rot, new Vector3(48f, 48f, 48f));
            //Graphics.DrawMesh(
            //    MeshPool.plane10,
            //    matrix3,
            //    MaterialPool.MatFrom(
            //        "Things/Mote/PowerBeam",
            //        ShaderDatabase.MoteGlow,
            //        MapMaterialRenderQueues.OrbitalBeam
            //    ),
            //    0,
            //    null,
            //    0,
            //    MatPropertyBlock
            //);
        }
    }

    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        if (laserExistTicks < laserExistTicksMax)
            return;
        Destroy();
    }

    protected override void Explode() { }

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
        IntVec3 mapSize = Map.Size;
        effectiveDestination = new Vector3(origin.x, 0f, mapSize.z + 20f);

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

        for (int i = 0; i < targetCount; i++)
        {
            TargetMarker targetMarker = new(
                MaterialLib.effectTargetMarkerMaterial,
                ShaderDatabase.MoteGlow,
                Color.white,
                Vector3.one * 0.1f,
                Map,
                launcher.Faction,
                searchRange,
                targetedThings
            );
            targetMarkers.Add(targetMarker);
            targetMarker.trackingPos = destination;
            targetMarker.TrackClosestPawn();
            targetMarker.relocating = false;
            targetMarker.SetScale(2f);
        }
    }
}
