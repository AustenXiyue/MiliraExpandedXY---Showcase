using System;
using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using Milira;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities;

public class FlyStrike_LuxPlume : MEXYSkill_PawnFlyer
{
    internal TargetMarker targetMarker;
    internal SmoothTrailEmitter emitter1;
    protected bool projectilReleased = false;
    protected bool outOfFlareRleased = false;
    protected bool startOfFlareReleased = false;
    protected bool playedLaunchSound = false;
    protected bool playedLandingImpact = false;
    protected bool playedLanding = false;
    protected float stage1ReachedLowAltitude = 0.05f;
    protected float stage2StartLaunch = 0.07f;
    protected float stage25BetweenLaunchAndVertex = 0.09f;
    protected float stage3ReachedVertex = 0.47f;
    protected float stage4StartLanding = 0.6f;
    protected float stage5AlittleBitBeforeLanding = 0.985f;
    internal override float angleWingTransparencyMax => stage2StartLaunch;
    internal List<Thing> landingExplosionImpactedThings = new List<Thing>();
    internal List<Thing> landingDirectlyImpactedThings = new List<Thing>();

    internal float wingAngle
    {
        get
        {
            float prepareRatio = stage1ReachedLowAltitude / stage25BetweenLaunchAndVertex;
            float wingAngle = EasingUtility.InterpolateWithPivotEase(
                flightProgress,
                0f, // 起始角度
                30f, // 中间（pivot）角度
                -45f, // 结束角度
                EasingUtility.EaseOutQuad, // 进入阶段缓动（这里用线性）
                EasingUtility.EaseInQuad, // 主阶段缓动（这里用线性）
                0f, // rangeStart
                stage25BetweenLaunchAndVertex, // rangeEnd
                prepareRatio // prepareRatio = stage1ReachedLowAltitude / stage2StartLaunch
            );
            return wingAngle;
        }
    }
    internal override bool drawContainedThing =>
        flightProgress < stage25BetweenLaunchAndVertex
        || flightProgress > stage5AlittleBitBeforeLanding;
    internal override Vector3 effectSymbolLoc =>
        DestinationPos.Yto0() + new Vector3(0f, AltitudeLayer.MetaOverlays.AltitudeFor(), 0f);

    internal override float effectSymbolSize => 2f;
    protected Func<float, float> ExtraFlareTransparencyCurve;

    protected Func<float, float> WeaponMeshAngleCurve;

    public FlyStrike_LuxPlume()
    {
        emitter1 = new SmoothTrailEmitter();
    }

    protected virtual void RebuildFlyStrikeCurves()
    {
        EasedInterpCurve linearInterpCurve = new();
        linearInterpCurve.AddPoint(0f, 0f, EasingUtility.EaseOutQuad);
        linearInterpCurve.AddPoint(stage1ReachedLowAltitude, 20f);
        linearInterpCurve.AddPoint(stage2StartLaunch, 20f, EasingUtility.EaseInQuadFast);
        linearInterpCurve.AddPoint(stage3ReachedVertex, 310f);
        linearInterpCurve.AddPoint(stage4StartLanding, 310f, EasingUtility.EaseInQuad);
        linearInterpCurve.AddPoint(1f, 0f);
        FlightCurveHeight = linearInterpCurve.Evaluate;

        EasedInterpCurve linearInterpCurve2 = new EasedInterpCurve();
        linearInterpCurve2.AddPoint(0f, 0f);
        linearInterpCurve2.AddPoint(stage4StartLanding, 0f, EasingUtility.EaseInQuad);
        linearInterpCurve2.AddPoint(1f, 1f);
        GroundPosPercentageCurve = linearInterpCurve2.Evaluate;

        EasedInterpCurve linearInterpCurve3 = new EasedInterpCurve();
        linearInterpCurve3.AddPoint(0f, 0f);
        linearInterpCurve3.AddPoint(stage2StartLaunch, 0f);
        linearInterpCurve3.AddPoint(stage2StartLaunch + 0.01f, 1f);
        linearInterpCurve3.AddPoint(stage2StartLaunch + 0.05f, 0f);
        linearInterpCurve3.AddPoint(stage5AlittleBitBeforeLanding - 0.05f, 0f);
        linearInterpCurve3.AddPoint(stage5AlittleBitBeforeLanding - 0.04f, 1f);
        linearInterpCurve3.AddPoint(stage5AlittleBitBeforeLanding, 0f);
        ExtraFlareTransparencyCurve = linearInterpCurve3.Evaluate;

        AnimationCurve animationCurve3 = new AnimationCurve();
        animationCurve3.AddKey(0f, 90f);
        animationCurve3.AddKey(0.1f, 180f);
        animationCurve3.AddKey(0.2f, 240f);
        animationCurve3.AddKey(0.3f, 280f);
        animationCurve3.AddKey(0.4f, 305f);
        animationCurve3.AddKey(0.5f, 315f);
        animationCurve3.AddKey(0.6f, 315f);
        animationCurve3.AddKey(0.7f, 315f);
        animationCurve3.AddKey(0.8f, 330f);
        animationCurve3.AddKey(0.9f, 360f);
        animationCurve3.AddKey(1f, 420f);
        WeaponMeshAngleCurve = animationCurve3.Evaluate;
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        targetMarker?.SetTarget(DestinationPos);
        targetMarker?.Update();
        float alpha = Mathf.Clamp01(flightProgress / 0.3f);
        targetMarker?.SetAlpha(alpha);
        targetMarker?.SetScale(6 * (1f - flightProgress) + 1f);
        targetMarker?.SetAutoRotationSpeed(flightProgress * flightProgress * 3f);
        targetMarker?.Draw();

        if (flightProgress > stage2StartLaunch && flightProgress < stage5AlittleBitBeforeLanding)
        {
            FlareEffect(drawLoc, 0f);
        }

        if (drawContainedThing)
        {
            if (flightProgress < stage3ReachedVertex + 0.05f)
            {
                AngelWingEffect(drawLoc, wingAngle, default);
            }
        }

        base.DrawAt(drawLoc, flip);
    }

    internal override void DrawEffectSymbol()
    {
        Vector3 meshScale = new Vector3(effectSymbolSize, 0f, effectSymbolSize);
        float transparency = Mathf.Clamp(flightProgress / stage1ReachedLowAltitude, 0f, 0.75f);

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
    }

    internal virtual void FlareEffect(Vector3 drawLoc, float wingAngle, Vector3 extraOffset = default)
    {
        float num = wingAngle;
        Mesh mesh = MeshPool.plane10;
        num %= 360f;
        drawLoc.y = AltitudeLayer.MetaOverlays.AltitudeFor();
        Vector3 meshScale = new(48f, 0f, 48f);
        Matrix4x4 matrix = Matrix4x4.TRS(
            s: meshScale,
            pos: drawLoc,
            q: Quaternion.AngleAxis(num, Vector3.up)
        );
        Matrix4x4 matrixExtra = Matrix4x4.TRS(
            s: new Vector3(96f, 0f, 96f),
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

    protected override void Tick()
    {
        if (flightProgress > stage1ReachedLowAltitude)
        {
            PlayLaunchSound();
        }
        if (flightProgress > stage2StartLaunch)
        {
            ReleaseStartOfFlare();
        }
        if (flightProgress > stage5AlittleBitBeforeLanding - 0.155f)
        {
            PlayLandingSound();
        }
        if (flightProgress > stage5AlittleBitBeforeLanding - 0.03f)
        {
            PlayLandingImpactSound();
        }
        if (flightProgress >= stage5AlittleBitBeforeLanding + 0.001f)
        {
            ReleaseOutOfFlare();
        }

        int emitAmount =
            flightProgress
            > (
                stage1ReachedLowAltitude
                + (stage25BetweenLaunchAndVertex - stage1ReachedLowAltitude) * 0.1f
            )
                ? 3
                : 1;
        if (flightProgress < stage3ReachedVertex + 0.05f && drawContainedThing)
        {
            float featherAngle = wingAngle - 135f;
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
        base.Tick();
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        ResolveFlyStrikeTiming();
        RebuildFlyStrikeCurves();
        targetMarker = new TargetMarker(
            "MiliraExpandedXY/Effect/MagicCircle/Target Circle",
            ShaderDatabase.MoteGlow,
            null,
            null,
            map,
            FlyingPawn.Faction
        );
        targetMarker?.SetTarget(DestinationPos);
        targetMarker.relocating = false;
    }

    private void ResolveFlyStrikeTiming()
    {
        FlyStrikeTiming timing = pawnFlyerExtension?.flyStrikeTiming;
        if (timing == null)
        {
            return;
        }

        float lowAltitudeTicks = Mathf.Max(timing.lowAltitudeTicks, 0f);
        float preLaunchTicks = Mathf.Max(timing.preLaunchTicks, 0f);
        float launchBlendTicks = Mathf.Max(timing.launchBlendTicks, 0f);
        float ascentTicks = Mathf.Max(timing.ascentTicks, 0f);
        float vertexHoldTicks = Mathf.Max(timing.vertexHoldTicks, 0f);
        float landingApproachTicks = Mathf.Max(timing.landingApproachTicks, 0f);
        float landingFinishTicks = Mathf.Max(timing.landingFinishTicks, 0f);
        float total =
            lowAltitudeTicks
            + preLaunchTicks
            + launchBlendTicks
            + ascentTicks
            + vertexHoldTicks
            + landingApproachTicks
            + landingFinishTicks;
        if (total <= 0f)
        {
            return;
        }

        ticksFlightTime = Mathf.Max(1, Mathf.RoundToInt(total));
        stage1ReachedLowAltitude = lowAltitudeTicks / total;
        stage2StartLaunch = (lowAltitudeTicks + preLaunchTicks) / total;
        stage25BetweenLaunchAndVertex =
            (lowAltitudeTicks + preLaunchTicks + launchBlendTicks) / total;
        stage3ReachedVertex =
            (lowAltitudeTicks + preLaunchTicks + launchBlendTicks + ascentTicks) / total;
        stage4StartLanding =
            (
                lowAltitudeTicks
                + preLaunchTicks
                + launchBlendTicks
                + ascentTicks
                + vertexHoldTicks
            ) / total;
        stage5AlittleBitBeforeLanding =
            (
                lowAltitudeTicks
                + preLaunchTicks
                + launchBlendTicks
                + ascentTicks
                + vertexHoldTicks
                + landingApproachTicks
            ) / total;
    }

    private void ReleaseOutOfFlare()
    {
        if (outOfFlareRleased)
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

        outOfFlareRleased = true;
    }

    internal override void LandingEffects()
    {
        float explosionRadius = FloatValue("flyerExplosive_Range", 8.7f);
        DamageRouter.GenerateExplosion(
            DestinationPos.ToIntVec3(),
            Map,
            explosionRadius,
            Defof_MEXY.MEXY_Heliolysis,
            FlyingPawn,
            0,
            0,
            0,
            Defof_MEXY.Explosion_GiantBomb,
            doSoundEffects: true,
            propagationSpeed : 999
        );
        FleckMaker.Static(DestinationPos, Map, Defof_MEXY.MEXY_HammerLux_FlareFlash, 160f);
        FleckMaker.Static(DestinationPos, Map, Defof_MEXY.MEXY_FlashMechBandGold);
        FleckMaker.Static(DestinationPos, Map, Defof_MEXY.MEXY_Mote_GoldFlashStrong, 24f);
        FleckMaker.Static(DestinationPos, Map, Defof_MEXY.MEXY_BlastMechBandGoldLine);
        landingExplosionImpactedThings = RadialSearchUtilities.FindAllThingsOfTypeInRadius<Thing>(
            DestinationPos.ToIntVec3(),
            Map,
            explosionRadius,
            t =>
            {
                if (t is Building)
                    return true;
                bool isValidPawn = t is not Pawn pawn || (!pawn.Downed && !pawn.Dead);
                var factionValidator = MEXY_Utilities.FactionalValidator(
                    FlyingPawn.Faction,
                    includeSame: false,
                    includeAlly: false,
                    includeHostile: true,
                    includeNeutral: true
                );
                return isValidPawn && factionValidator(t);
            }
        );
        for (int i = 0; i < landingExplosionImpactedThings.Count; i++)
        {
            //AncotUtility.DoDamage(
            //    landingExplosionImpactedThings[i],
            //    Defof_MEXY.MEXY_Heliolysis,
            //    explosionDamageAmount,
            //    explosionArmorPenetration
            //);
            DamageRouter.ApplyDamage(
                landingExplosionImpactedThings[i],
                Defof_MEXY.MEXY_Heliolysis,
                explosionDamageAmount,
                explosionArmorPenetration,
                explosionArmorPenetrationCE,
                FlyingPawn,
                null
            );
            if (landingExplosionImpactedThings[i] is Pawn pawn)
                //AncotUtility.DoDamage(
                //    pawn,
                //    DamageDefOf.Stun,
                //    explosionDamageAmount * skillSetting?.flyerExplosive_StunRatio ?? 0f,
                //    explosionArmorPenetration,
                //    FlyingPawn
                //);
                DamageRouter.ApplyDamage(
                    pawn,
                    DamageDefOf.Stun,
                    explosionDamageAmount * FloatValue("flyerExplosive_StunRatio", 0f),
                    explosionArmorPenetration,
                    explosionArmorPenetrationCE,
                    FlyingPawn,
                    null
                );

            if (landingExplosionImpactedThings[i] is Building building)
                //AncotUtility.DoDamage(
                //    building,
                //    Defof_MEXY.MEXY_Heliolysis,
                //    explosionDamageAmount * skillSetting?.flyerExplosive_BuildingScale ?? 0f,
                //    explosionArmorPenetration
                //);
                DamageRouter.ApplyDamage(
                    building,
                    Defof_MEXY.MEXY_Heliolysis,
                    explosionDamageAmount * FloatValue("flyerExplosive_BuildingScale", 0f),
                    explosionArmorPenetration,
                    explosionArmorPenetrationCE,
                    FlyingPawn,
                    null
                );
        }

        landingDirectlyImpactedThings = MEXY_Utilities.ApplyRadialDamage<Thing>(
            DestinationPos,
            FloatValue("flyerDirect_Range", 8.7f),
            Map,
            FlyingPawn,
            new HashSet<IntVec3>(),
            Defof_MEXY.MEXY_Heliolysis,
            damageAmount,
            armorPenetration,
            armorPenetrationCE,
            t =>
            {
                if (t is Building)
                    return true;
                bool isValidPawn = t is not Pawn pawn || (!pawn.Downed && !pawn.Dead);
                var factionValidator = MEXY_Utilities.FactionalValidator(
                    FlyingPawn.Faction,
                    includeSame: false,
                    includeAlly: false,
                    includeHostile: true,
                    includeNeutral: true
                );
                return isValidPawn && factionValidator(t);
            }
        );
        for (int i = 0; i < landingDirectlyImpactedThings.Count; i++)
        {
            if (landingDirectlyImpactedThings[i] is Pawn pawn)
                //AncotUtility.DoDamage(
                //    pawn,
                //    DamageDefOf.Stun,
                //    damageAmount * skillSetting?.flyerDirect_StunRatio ?? 0f,
                //    armorPenetration,
                //    FlyingPawn
                //);
                DamageRouter.ApplyDamage(
                    pawn,
                    DamageDefOf.Stun,
                    //damageAmount * skillSetting?.flyerDirect_StunRatio ?? 0f,
                    damageAmount * FloatValue("flyerDirect_StunRatio", 0f),
                    armorPenetration,
                    armorPenetrationCE,
                    FlyingPawn,
                    null
                );

            if (landingDirectlyImpactedThings[i] is Building)
                //AncotUtility.DoDamage(
                //    landingDirectlyImpactedThings[i],
                //    Defof_MEXY.MEXY_Heliolysis,
                //    damageAmount * skillSetting?.flyerDirect_BuildingScale ?? 0f,
                //    armorPenetration
                //);
                DamageRouter.ApplyDamage(
                    landingDirectlyImpactedThings[i],
                    Defof_MEXY.MEXY_Heliolysis,
                    damageAmount * FloatValue("flyerDirect_BuildingScale", 0f),
                    armorPenetration,
                    armorPenetrationCE,
                    FlyingPawn,
                    null
                );
        }

        FleckMaker.Static(
            DestinationPos,
            base.Map,
            Defof_MEXY.MEXY_Building_TrapRepulsiveDistortion_Long
        );
        base.LandingEffects();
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
        data.rotation = 0f;
        Map.flecks.CreateFleck(data);
        startOfFlareReleased = true;
    }

    private void PlayLaunchSound()
    {
        if (playedLaunchSound)
        {
            return;
        }
        Defof_MEXY.MEXY_StartLaunch.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
        Defof_MEXY.MEXY_LongAirySound.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
        Defof_MEXY.MEXY_WingSwayFast.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
        playedLaunchSound = true;
    }

    private void PlayLandingSound()
    {
        if (playedLanding)
        {
            return;
        }
        Defof_MEXY.MEXY_Landing.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
        playedLanding = true;
    }

    private void PlayLandingImpactSound()
    {
        if (playedLandingImpact)
        {
            return;
        }
        Defof_MEXY.MEXY_LandingImpact.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
        playedLandingImpact = true;
    }
}
