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
public abstract class BaseBladePawnFlyer : MEXYSkill_PawnFlyer
{
    private static readonly bool EmitKatanaFlecks = false;
    private const float GoldDistortionSlashDefaultScale = 8f;

    internal override bool drawContainedThing => true;
    protected float counterSwayPoint = 0.4f;
    protected float swayDelay = 0.05f;
    protected Dictionary<string, bool> katanaTriggerFlags = new();
    private readonly Dictionary<string, bool> goldDistortionSlashTriggerFlags = new();

    protected class KatanaInfo
    {
        internal string Key;
        internal Vector3 LocalOffset;
        internal float DirectionalDistance;
        public float SwingStart,
            SwingEnd;
        public float AngleA,
            AnglePivot,
            AngleB;
        internal float Length;
        public bool PlaneFlipped,
            SoundPlayed;
        internal SoundDef soundDef;
        internal HashSet<IntVec3> DamagedCells = new();
        internal List<(FleckDef def, int count, float size)> FleckData;
        internal Vector2 RadiusRange;
        internal Vector2 BaseScale;
        internal float damageAmount;
        internal float damageArmorPenetration;
        internal float damageArmorPenetrationCE;
    }

    protected List<KatanaInfo> katanas = new();

    protected abstract void InitializeKatanas();

    protected BaseBladePawnFlyer()
    {
        GroundPosPercentageCurve = t => 0f;
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        // 公共落点计算
        Vector3 dir = (base.DestinationPos - startVec).normalized;
        destCell = (startVec + dir * 13f).ToIntVec3();
        InitializeKatanas();
    }

    internal override Vector3 DestinationPos =>
        GenThing.TrueCenter(
            destCell,
            FlyingThing.Rotation,
            FlyingThing.def.size,
            FlyingThing.def.Altitude
        );

    protected override void Tick()
    {
        foreach (var k in katanas)
        {
            // 触发尾迹
            if (EmitKatanaFlecks)
            {
                TryTriggerKatanaFlecks(
                    k.Key,
                    k.SwingStart + (k.SwingEnd - k.SwingStart) * counterSwayPoint + swayDelay,
                    k.SwingEnd,
                    angleRangeDeg: 60f,
                    fleckDataList: k.FleckData,
                    radiusRange: k.RadiusRange,
                    baseScale: k.BaseScale,
                    overrideOrigin: GetKatanaWorldPosition(k.LocalOffset, k.DirectionalDistance)
                );
            }
            TryTriggerGoldDistortionSlash(k);
            if (flightProgress >= k.SwingStart && !k.SoundPlayed)
            {
                k.SoundPlayed = true;
                k.soundDef?.PlayOneShot(new TargetInfo(effectivePos.ToIntVec3(), Map));
            }
            // 伤害判定
            if (
                flightProgress >= (k.SwingStart + (k.SwingEnd - k.SwingStart) * counterSwayPoint)
                && flightProgress <= k.SwingEnd
            )
            {
                float angle =
                    EasingUtility.InterpolateWithPivotEase(
                        flightProgress,
                        k.AngleA,
                        k.AnglePivot,
                        k.AngleB,
                        EasingUtility.EaseOutQuad,
                        EasingUtility.EaseInOutQuad,
                        k.SwingStart,
                        k.SwingEnd,
                        counterSwayPoint
                    ) + (DestinationPos - effectivePos).AngleFlat();

                MEXY_Utilities.ApplyLineSwingDamage<Pawn>(
                    GetKatanaWorldPosition(k.LocalOffset, k.DirectionalDistance),
                    angle,
                    k.Length + 2f,
                    Map,
                    FlyingPawn,
                    k.DamagedCells,
                    DamageDefOf.Cut,
                    k.damageAmount,
                    k.damageArmorPenetration,
                    k.damageArmorPenetrationCE,
                    t => t.Faction != FlyingPawn.Faction
                );
            }
        }

        base.Tick();
    }

    protected virtual bool ShouldEmitGoldDistortionSlash(KatanaInfo katana)
    {
        return true;
    }

    private void TryTriggerGoldDistortionSlash(KatanaInfo katana)
    {
        if (!ShouldEmitGoldDistortionSlash(katana))
        {
            return;
        }

        if (!goldDistortionSlashTriggerFlags.ContainsKey(katana.Key))
        {
            goldDistortionSlashTriggerFlags[katana.Key] = false;
        }

        float start = katana.SwingStart + (katana.SwingEnd - katana.SwingStart) * counterSwayPoint;
        if (goldDistortionSlashTriggerFlags[katana.Key] || flightProgress < start)
        {
            return;
        }

        goldDistortionSlashTriggerFlags[katana.Key] = true;
        ThingDef moteDef = Defof_MEXY.MEXY_Mote_GoldDistortionSlashSmallAnimated;
        if (moteDef == null || Map == null)
        {
            return;
        }

        Vector3 origin = GetKatanaWorldPosition(katana.LocalOffset, katana.DirectionalDistance);
        float rotation = (DestinationPos - origin).AngleFlat() + 180f;
        float scale =
            moteDef.GetModExtension<AnimatedFrameMoteExtension>()?.spawnScale
            ?? GoldDistortionSlashDefaultScale;
        AnimatedFrame_Mote mote =
            MEXY_Utilities.ForceMakeStaticMote(origin, Map, moteDef, scale, true, rotation)
            as AnimatedFrame_Mote;
        bool mirrorHorizontal = Mathf.DeltaAngle(katana.AngleA, katana.AngleB) > 0f;
        mote?.SetMirrorHorizontal(mirrorHorizontal);
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        foreach (var k in katanas)
        {
            if (flightProgress >= k.SwingStart - 0.05f)
            {
                // 计算角度与位置
                float angle =
                    EasingUtility.InterpolateWithPivotEase(
                        flightProgress,
                        k.AngleA,
                        k.AnglePivot,
                        k.AngleB,
                        EasingUtility.EaseOutQuad,
                        EasingUtility.EaseInOutQuad,
                        k.SwingStart,
                        k.SwingEnd,
                        counterSwayPoint
                    ) + (DestinationPos - effectivePos).AngleFlat();

                Vector3 origin = GetKatanaWorldPosition(k.LocalOffset, k.DirectionalDistance);
                Vector3 drawPos = MEXY_Utilities.CalculatePivotedOffset(
                    origin,
                    default,
                    angle,
                    planeFliped: k.PlaneFlipped
                );

                // 根据进度切换材质
                bool swayingPhase =
                    flightProgress
                        >= (
                            k.SwingStart
                            + (k.SwingEnd - k.SwingStart) * counterSwayPoint
                            + swayDelay
                        )
                    && flightProgress <= (k.SwingEnd - swayDelay);

                DrawKatana(
                    drawPos,
                    new Vector3(k.Length, 0f, k.Length * 2),
                    angle,
                    swayingPhase,
                    k.PlaneFlipped
                );
            }
        }

        base.DrawAt(drawLoc, flip);
    }

    protected void DrawKatana(
        Vector3 drawPos,
        Vector3 size,
        float angleDeg,
        bool swaying,
        bool flip = false
    )
    {
        Mesh mesh = flip ? MeshPool.plane10Flip : MeshPool.plane10;
        drawPos.y = AltitudeLayer.MetaOverlays.AltitudeFor();
        Matrix4x4 mat4 = Matrix4x4.TRS(
            drawPos,
            Quaternion.AngleAxis(angleDeg % 360f, Vector3.up),
            size
        );
        Graphics.DrawMesh(
            mesh,
            mat4,
            swaying ? MaterialLib.weaponKatanaswayingMaterial : MaterialLib.weaponKatanaMaterial,
            0
        );
    }

    private void TryTriggerKatanaFlecks(
        string triggerKey,
        float start,
        float end,
        float angleRangeDeg,
        List<(FleckDef, int, float)> fleckDataList,
        Vector2 radiusRange,
        Vector2 baseScale = default,
        Vector3? overrideOrigin = null,
        Vector3? overrideTarget = null
    )
    {
        if (!katanaTriggerFlags.ContainsKey(triggerKey))
            katanaTriggerFlags[triggerKey] = false;

        if (!katanaTriggerFlags[triggerKey] && flightProgress >= start && flightProgress <= end)
        {
            katanaTriggerFlags[triggerKey] = true;
            TriggerKatanaFlecksInSector(
                origin: overrideOrigin ?? effectivePos,
                target: overrideTarget ?? DestinationPos,
                fleckData: fleckDataList,
                angleRange: angleRangeDeg,
                map: Map,
                radiusRange: radiusRange,
                baseScale: baseScale
            );
        }
    }

    internal void TriggerKatanaFlecksInSector(
        Vector3 origin,
        Vector3 target,
        List<(FleckDef def, int count, float sizeRandomOffset)> fleckData,
        float angleRange,
        Map map,
        Vector2 radiusRange,
        Vector2 baseScale = default
    )
    {
        if (baseScale == Vector2.zero)
            baseScale = Vector2.one;
        Vector3 forward = (target - origin).normalized;
        foreach (var (def, count, sizeRand) in fleckData)
        {
            for (int i = 0; i < count; i++)
            {
                float angleOffset = UnityEngine.Random.Range(-angleRange / 2f, angleRange / 2f);
                float dist = UnityEngine.Random.Range(radiusRange.x, radiusRange.y);
                Quaternion rot = Quaternion.Euler(0, angleOffset, 0);
                Vector3 pos = origin + rot * forward * dist;
                float ang = (pos - origin).AngleFlat();
                float rx = UnityEngine.Random.Range(1 - sizeRand, 1 + sizeRand);
                float rz = UnityEngine.Random.Range(1 - sizeRand, 1 + sizeRand);
                Vector3 scale = new Vector3(rx * baseScale.x, 1f, rz * baseScale.y);
                FleckUtilities.SpawnFleck(def, pos, map, rotation: ang, exactScale: scale);
            }
        }
    }

    protected Vector3 GetKatanaWorldPosition(Vector3 localOffset, float directionalDistance = 0f)
    {
        Vector3 forward = (DestinationPos - effectivePos).normalized;
        float baseAngle = forward.AngleFlat();
        Quaternion rot = Quaternion.Euler(0, baseAngle, 0);
        return effectivePos + rot * localOffset + forward * directionalDistance;
    }
}
