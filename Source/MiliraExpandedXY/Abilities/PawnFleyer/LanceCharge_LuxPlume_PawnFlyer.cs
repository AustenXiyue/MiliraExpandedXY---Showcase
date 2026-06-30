using System;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities;

[StaticConstructorOnStartup]
public class LanceCharge_LuxPlume_PawnFlyer : MEXYSkill_PawnFlyer
{
    internal Sustainer sustainer;
    internal bool launchSoundPlayed = false;
    protected bool startOfFlareReleased = false;
    internal override bool drawContainedThing => true;
    internal override float angleWingTransparencyMax => stage1StartLaunch;
    internal virtual float wingDisplayEnd => stage1StartLaunch + (1 - stage1StartLaunch) * 0.4f;
    internal float stage1StartLaunch = 0.5f;
    internal Func<float, float> flightCurve;

    //public int subWeaponCountRaw => skillSetting?.projectileCount ?? 12;
    internal int subWeaponCountRaw => IntValue("flyer_NumProjectiles", 12);
    private List<SubWeaponInfo> subWeapons = new();
    private HashSet<IntVec3> visitedCells = new HashSet<IntVec3>();
    private HashSet<IntVec3> visitedCellsmain = new HashSet<IntVec3>();
    internal override Vector3 effectSymbolLoc =>
        DestinationPos.Yto0() + new Vector3(0f, AltitudeLayer.MetaOverlays.AltitudeFor(), 0f);

    internal float targetAngle => direction.AngleFlat();
    internal virtual float wingAngle =>
        EasingUtility.InterpolateWithPivotEase(
            flightProgress,
            -45, // 起始角度
            0, // 中间（pivot）角度
            -100, // 结束角度
            EasingUtility.EaseOutQuad, // 进入阶段缓动（这里用线性）
            EasingUtility.EaseInQuad, // 主阶段缓动（这里用线性）
            0f, // rangeStart
            wingDisplayEnd, // rangeEnd
            stage1StartLaunch // prepareRatio = stage1ReachedLowAltitude / stage2StartLaunch
        );

    internal struct SubWeaponInfo
    {
        internal Func<Vector3, Vector3, Vector3> OffsetCalculator;
        internal Func<float, float> FlightCurve;
        internal float PrepareRatio;
        internal float EndRatio;
        internal float FadeOutRatio;
        internal TargetMarker Marker;

        internal SubWeaponInfo(
            Func<Vector3, Vector3, Vector3> offsetCalculator,
            Func<float, float> flightCurve,
            float prepareRatio,
            float endRatio,
            float fadeOutRatio,
            TargetMarker marker
        )
        {
            OffsetCalculator = offsetCalculator;
            FlightCurve = flightCurve;
            PrepareRatio = prepareRatio;
            EndRatio = endRatio;
            FadeOutRatio = fadeOutRatio;
            Marker = marker;
        }
    }

    public LanceCharge_LuxPlume_PawnFlyer()
    {
        flightCurve = t =>
            EasingUtility.InterpolateWithPivotEase(
                t,
                valueStart: 0f,
                valuePivot: -0.2f,
                valueEnd: 1f,
                easePrepare: EasingUtility.EaseOutQuad,
                easeMain: EasingUtility.EaseInQuad,
                prepareRatio: stage1StartLaunch
            );
        GroundPosPercentageCurve = flightCurve;
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        GenerateSubWeapons();
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (flightProgress < 0.999f)
        {
            WeaponEffect(
                drawLoc + direction * 2f,
                targetAngle,
                flightProgress,
                stage1StartLaunch,
                1,
                3f
            );

            for (int i = 0; i < subWeapons.Count; i++)
            {
                var info = subWeapons[i];
                Vector3 offset = info.OffsetCalculator(startVec, DestinationPos);
                float progress = info.FlightCurve(flightProgress);
                Vector3 subWeaponPos = startVec + (DestinationPos - startVec) * progress + offset;

                WeaponEffect(
                    subWeaponPos,
                    targetAngle,
                    flightProgress,
                    info.PrepareRatio,
                    info.FadeOutRatio
                );

                // predict final end position and update marker
                Vector3 predictedEnd =
                    startVec
                    + (DestinationPos - startVec) * info.EndRatio
                    + info.OffsetCalculator(startVec, DestinationPos);
                info.Marker.SetTarget(predictedEnd);
                info.Marker.Update();
                info.Marker.Draw();
            }
            if (flightProgress < wingDisplayEnd)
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
        }
        base.DrawAt(drawLoc, flip);
    }

    internal virtual void WeaponEffect(
        Vector3 drawLoc,
        float aimAngle,
        float weaponProgress,
        float prepareRatio,
        float fadeOutRatio = 1f,
        float size = 1f
    )
    {
        float num = aimAngle;
        Mesh mesh =
            aimAngle > 20f && aimAngle < 160f ? MeshPool.plane10
            : !(aimAngle > 200f) || !(aimAngle < 340f) ? MeshPool.plane10
            : MeshPool.plane10Flip;
        num %= 360f;

        drawLoc.y = AltitudeLayer.PawnUnused.AltitudeFor();

        float baseTransparency =
            weaponProgress < prepareRatio ? (weaponProgress / prepareRatio) : 1f;

        if (weaponProgress > fadeOutRatio)
        {
            float t = (weaponProgress - fadeOutRatio) / (1f - fadeOutRatio);
            baseTransparency = 1f - t;
        }

        baseTransparency = Mathf.Clamp01(baseTransparency);

        effectMPB.SetColor("_Color", new Color(1f, 1f, 1f, baseTransparency));
        Matrix4x4 matrix = Matrix4x4.TRS(
            s: new Vector3(2f * size, 0f, 4f * size),
            pos: drawLoc,
            q: Quaternion.AngleAxis(num, Vector3.up)
        );
        Graphics.DrawMesh(mesh, matrix, MaterialLib.weaponLanceMaterial, 0, null, 0, effectMPB);
    }

    protected override void Tick()
    {
        if (sustainer == null)
        {
            SustainerInit();
        }
        if (sustainer != null && !sustainer.Ended && flightProgress < stage1StartLaunch + 0.1f)
        {
            sustainer.Maintain();
        }
        if (!launchSoundPlayed && flightProgress > stage1StartLaunch)
        {
            launchSoundPlayed = true;

            Defof_MEXY.MEXY_AirySound.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
            //Defof_MEXY.MEXY_WingSwayFast.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
            Defof_MEXY.MEXY_Landing.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
            Defof_MEXY.MEXY_AirShockWave.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
        }
        if (flightProgress < wingDisplayEnd)
        {
            int emitAmount = flightProgress > stage1StartLaunch ? 4 : 0;
            EmitFleckBurst(
                targetAngle - wingAngle,
                targetAngle - wingAngle + 90f,
                emitAmount,
                angleWingMesh.x / 2
            );
            EmitFleckBurst(
                targetAngle + wingAngle,
                targetAngle + wingAngle - 90f,
                emitAmount,
                angleWingMesh.x / 2
            );
        }
        if (flightProgress > (stage1StartLaunch + wingDisplayEnd) * 0.5f)
            ReleaseStartOfFlare();

        if (flightProgress > stage1StartLaunch)
        {
            MEXY_Utilities.ApplyRadialDamage<Pawn>(
                center: effectivePos + direction * 2f,
                radius: FloatValue("flyerDirect_Range", 3.7f),
                map: Map,
                instigator: FlyingPawn,
                visitedCells: visitedCellsmain,
                damageDef: Defof_MEXY.MEXY_Heliolysis,
                damageAmount: damageAmount,
                armorPenetration: armorPenetration,
                armorPenetrationCE: armorPenetrationCE,
                MEXY_Utilities.FactionalValidator(
                    FlyingPawn.Faction,
                    includeSame: false,
                    includeAlly: false,
                    includeHostile: true,
                    includeNeutral: true
                ),
                false
            //visualFleck: Defof_MEXY.MEXY_WingEffect_Thrown_Particle_Big
            );

            for (int i = 0; i < subWeapons.Count; i++)
            {
                var info = subWeapons[i];
                if (flightProgress < info.PrepareRatio)
                    continue;

                float prog = info.FlightCurve(flightProgress);
                Vector3 offset = info.OffsetCalculator(startVec, DestinationPos);
                Vector3 worldPos = startVec + (DestinationPos - startVec) * prog + offset;

                // predict and set marker to final end position
                Vector3 predictedEnd =
                    startVec + (DestinationPos - startVec) * info.EndRatio + offset;
                info.Marker.SetTarget(predictedEnd);

                MEXY_Utilities.ApplyRadialDamage<Pawn>(
                    center: worldPos,
                    radius: FloatValue("flyerSubDirect_Range", 3.7f),
                    map: Map,
                    instigator: FlyingPawn,
                    visitedCells: visitedCells,
                    damageDef: Defof_MEXY.MEXY_Heliolysis,
                    damageAmount: FloatValue("flyerSubDirect_Damage", 10f),
                    armorPenetration: FloatValue("flyerSubDirect_Penetration", 0f),
                    armorPenetrationCE: FloatValue("flyerSubDirect_CEPenetration", 0f),
                    MEXY_Utilities.FactionalValidator(
                        FlyingPawn.Faction,
                        includeSame: false,
                        includeAlly: false,
                        includeHostile: true,
                        includeNeutral: true
                    ),
                    false
                //visualFleck: Defof_MEXY.MEXY_WingEffect_Thrown_Particle_Big
                );
            }
        }
        base.Tick();
    }

    internal virtual void SustainerInit()
    {
        SoundInfo soundInfo = SoundInfo.InMap(
            new TargetInfo(effectivePos.ToIntVec3(), Map),
            MaintenanceType.PerTick
        );
        sustainer = Defof_MEXY.MEXY_ChargeWarmupTripleSpeed.TrySpawnSustainer(soundInfo);
    }

    private void ReleaseStartOfFlare()
    {
        if (startOfFlareReleased)
            return;

        FleckCreationData data = FleckMaker.GetDataStatic(
            effectivePos,
            Map,
            Defof_MEXY.MEXY_RingShockWave
        );
        data.rotation = (DestinationPos - effectivePos).AngleFlat();
        Map.flecks.CreateFleck(data);
        startOfFlareReleased = true;
    }

    private void GenerateSubWeapons()
    {
        subWeapons.Clear();
        visitedCells.Clear();
        visitedCellsmain.Clear();

        int count = Mathf.FloorToInt(subWeaponCountRaw / 2f) * 2;
        if (count == 0)
            return;

        int groupCount = count / 2;
        float groupDistance = 1f;

        for (int g = 0; g < groupCount; g++)
        {
            int groupNumber = g + 1;
            float distanceFromPawn = groupDistance * groupNumber;
            float pivot,
                valueEnd,
                prepareRatio,
                fadeOutRatio;
            if (groupCount >= 5)
            {
                pivot = -0.3f / groupCount * groupNumber;
                valueEnd = 1.3f - 0.3f / groupCount * groupNumber;
                prepareRatio = stage1StartLaunch + 0.3f / groupCount * groupNumber;
                fadeOutRatio = 0.6f + 0.3f / groupCount * groupNumber;
            }
            else
            {
                pivot = -0.05f * groupNumber;
                valueEnd = 1.2f - 0.05f * groupNumber;
                prepareRatio = stage1StartLaunch + 0.05f * groupNumber;
                fadeOutRatio = 0.6f + 0.05f * groupNumber;
            }

            Func<float, float> groupFlightCurve = t =>
                EasingUtility.InterpolateWithPivotEase(
                    t,
                    valueStart: 0f,
                    valuePivot: pivot,
                    valueEnd: valueEnd,
                    easePrepare: EasingUtility.EaseOutQuad,
                    easeMain: EasingUtility.EaseInQuad,
                    prepareRatio: prepareRatio
                );

            // left marker
            TargetMarker leftMarker = new TargetMarker(
                "MiliraExpandedXY/Effect/Dots/GoldParticle",
                null,
                null,
                null,
                Map,
                FlyingPawn.Faction
            );
            leftMarker.LockNow();
            subWeapons.Add(
                new SubWeaponInfo(
                    (eff, dest) =>
                    {
                        Vector3 forward = (dest - eff).normalized;
                        Vector3 right = Vector3.Cross(Vector3.up, forward);
                        return -right * distanceFromPawn;
                    },
                    groupFlightCurve,
                    prepareRatio,
                    valueEnd,
                    fadeOutRatio,
                    leftMarker
                )
            );

            // right marker
            TargetMarker rightMarker = new TargetMarker(
                "MiliraExpandedXY/Effect/Dots/GoldParticle",
                null,
                null,
                null,
                Map,
                FlyingPawn.Faction
            );
            rightMarker.LockNow();
            subWeapons.Add(
                new SubWeaponInfo(
                    (eff, dest) =>
                    {
                        Vector3 forward = (dest - eff).normalized;
                        Vector3 right = Vector3.Cross(Vector3.up, forward);
                        return right * distanceFromPawn;
                    },
                    groupFlightCurve,
                    prepareRatio,
                    valueEnd,
                    fadeOutRatio,
                    rightMarker
                )
            );
        }
    }

    internal override void LandingEffects()
    {
        // 构建忽略列表
        List<Thing> ignoreList = MEXY_Utilities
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
        ignoreList.Add(FlyingPawn);

        DamageRouter.GenerateExplosion(
            DestinationPos.ToIntVec3(),
            Map,
            //skillSetting?.flyerExplosive_Range ?? 4f,
            FloatValue("flyerExplosive_Range", 4f),
            Defof_MEXY.MEXY_Heliolysis,
            FlyingPawn,
            (int)explosionDamageAmount,
            explosionArmorPenetration,
            explosionArmorPenetrationCE,
            Defof_MEXY.Explosion_GiantBomb,
            doSoundEffects: true,
            ignoredThings: ignoreList
        );

        // 子武器爆炸（半径 2f）
        foreach (var info in subWeapons)
        {
            // 预测此子武器的终点位置
            Vector3 predictedEnd =
                startVec
                + (DestinationPos - startVec) * info.EndRatio
                + info.OffsetCalculator(startVec, DestinationPos);
            //if predicted End is outside of map bounds, skip this subweapon
            if (!predictedEnd.InBounds(Map))
                continue;

            DamageRouter.GenerateExplosion(
                predictedEnd.ToIntVec3(),
                Map,
                FloatValue("flyerSubExplosive_Range", 4f),
                Defof_MEXY.MEXY_Heliolysis,
                FlyingPawn,
                (int)FloatValue("flyerSubExplosive_Damage", 10f),
                FloatValue("flyerSubExplosive_Penetration", 0f),
                FloatValue("flyerSubExplosive_CEPenetration", 0f),
                Defof_MEXY.Explosion_GiantBomb,
                doSoundEffects: true,
                ignoredThings: ignoreList
            );
        }

        // 调用基类逻辑
        base.LandingEffects();
    }

    internal override void DrawEffectSymbol()
    {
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
            new Vector3(effectSymbolSize * 1.5f, 0f, effectSymbolSize * 1.5f)
        );
        Graphics.DrawMesh(
            MeshPool.plane10,
            weaponMatrix,
            MaterialLib.effectLanceMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
