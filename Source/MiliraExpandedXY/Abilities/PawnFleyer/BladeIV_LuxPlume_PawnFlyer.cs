using System.Collections.Generic;
using MiliraExpandedXY.Effects;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Abilities;

[StaticConstructorOnStartup]
public class BladeIV_LuxPlume_PawnFlyer : BaseBladePawnFlyer
{
    private const string WhiteSlashKatanaKey = "katana1";
    private const float WhiteSlashRotationOffset = 0f;
    private const float WhiteSlashDefaultScale = 8f;
    private const float WhiteSlashExplosionRadius = 13.9f;
    private const float WhiteSlashExplosionHalfAngle = 135f;
    private const string GoldDistortionSlashKatana1Key = "katana1";
    private const float GoldDistortionSlashRotationOffset = 0f;
    private const float GoldDistortionSlashDefaultScale = 8f;

    private float katanaBaseLength => FloatValue("flyerDirect_Range", 10f);
    private bool whiteSlashTriggered;
    private bool goldDistortionSlashKatana1Triggered;

    internal float finalKatanaSwingStart = 0.7f;
    internal override float angleWingTransparencyMax =>
        finalKatanaSwingStart + (1 - finalKatanaSwingStart) * counterSwayPoint;
    internal override Vector3 effectSymbolLoc => effectivePos;
    internal override IntVec3 dropOfPos => availableCell;
    internal virtual float wingAngle =>
        EasingUtility.InterpolateWithPivotEase(
            flightProgress,
            0f, // 起始角度
            30, // 中间（pivot）角度
            -10f, // 结束角度
            EasingUtility.EaseOutQuad, // 进入阶段缓动（这里用线性）
            EasingUtility.EaseOutQuad, // 主阶段缓动（这里用线性）
            0.0f,
            1f,
            finalKatanaSwingStart + (1 - finalKatanaSwingStart) * counterSwayPoint
        );
    internal IntVec3 availableCell;

    internal override void RecomputePosition()
    {
        if (positionLastComputedTick != ticksFlying)
        {
            positionLastComputedTick = ticksFlying;
            groundPos = Vector3.LerpUnclamped(
                startVec,
                availableCell.ToVector3Shifted(),
                GroundPosPercentageCurve(flightProgress)
            );
            effectivePos = GetFlightHeight(groundPos, flightProgress);
        }
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        //根据startVec到destCell的方向，朝反方向尝试前进2格，如果无法反向前进2格，就反向前进1格，如果还是不行，就返回startVec
        IntVec3 newCell = (startVec - direction * 2f).ToIntVec3();
        if (newCell.InBounds(map) && newCell.Walkable(map))
        {
            availableCell = newCell;
        }
        else
        {
            newCell = (startVec - direction).ToIntVec3();
            if (newCell.InBounds(map) && newCell.Walkable(map))
            {
                availableCell = newCell;
            }
            else
            {
                availableCell = startVec.ToIntVec3();
            }
        }
    }

    protected override bool ShouldEmitGoldDistortionSlash(KatanaInfo katana)
    {
        return katana.Key != GoldDistortionSlashKatana1Key;
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        base.DrawAt(drawLoc, flip);
        if (flightProgress < angleWingTransparencyMin)
            return;
        AngelWingEffect(drawLoc, wingAngle, default);
    }

    protected override void Tick()
    {
        if (flightProgress < angleWingTransparencyMin)
            return;
        int emitAmount =
            flightProgress > finalKatanaSwingStart + (1 - finalKatanaSwingStart) * counterSwayPoint
                ? 4
                : 1;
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

        foreach (KatanaInfo k in katanas)
        {
            bool isWhiteSlashKatana = k.Key == WhiteSlashKatanaKey;
            bool isGoldDistortionSlashKatana1 = k.Key == GoldDistortionSlashKatana1Key;
            bool isGoldDistortionSlashKatana = isGoldDistortionSlashKatana1;
            if (!isWhiteSlashKatana && !isGoldDistortionSlashKatana)
            {
                continue;
            }

            float whiteSlashStart = k.SwingStart + (k.SwingEnd - k.SwingStart) * counterSwayPoint;
            float goldDistortionSlashStart =
                k.SwingStart + (k.SwingEnd - k.SwingStart) * counterSwayPoint;
            if (flightProgress < whiteSlashStart && flightProgress < goldDistortionSlashStart)
            {
                continue;
            }

            if (isWhiteSlashKatana && flightProgress >= whiteSlashStart && !whiteSlashTriggered)
            {
                whiteSlashTriggered = true;
                ThingDef moteDef = Defof_MEXY.MEXY_Mote_WhiteSlashAnimated;
                if (moteDef != null && Map != null)
                {
                    float whiteSlashRotation =
                        (DestinationPos - effectivePos).AngleFlat() + WhiteSlashRotationOffset + 180f;
                    float whiteSlashScale =
                        moteDef.GetModExtension<AnimatedFrameMoteExtension>()?.spawnScale
                        ?? WhiteSlashDefaultScale;
                    Vector3 explosionOrigin = effectivePos;
                    float explosionDirection = (DestinationPos - effectivePos).AngleFlat();
                    Thing explosionInstigator = FlyingPawn;
                    float explosionRadius = WhiteSlashExplosionRadius;
                    int explosionDamage = Mathf.RoundToInt(k.damageAmount);
                    float explosionArmorPenetration = k.damageArmorPenetration;
                    AnimatedFrame_Mote whiteSlashMote =
                        MEXY_Utilities.ForceMakeStaticMote(
                            effectivePos,
                            Map,
                            moteDef,
                            whiteSlashScale,
                            true,
                            whiteSlashRotation
                        ) as AnimatedFrame_Mote;
                    bool isLeft = DirectionUtils.GetDirection(direction) == QuadDirection.Left;
                    whiteSlashMote?.SetMirrorHorizontal(!isLeft);
                    int explosionTriggerTick = 40;
                    if (explosionTriggerTick >= 0)
                    {
                        whiteSlashMote?.RegisterTimedCallback(explosionTriggerTick, mote =>
                            TriggerWhiteSlashExplosion(
                                mote,
                                explosionInstigator,
                                explosionOrigin,
                                explosionDirection,
                                explosionRadius,
                                explosionDamage,
                                explosionArmorPenetration
                            )
                        );
                    }
                }
            }

            if (
                isGoldDistortionSlashKatana
                && flightProgress >= goldDistortionSlashStart
                && !goldDistortionSlashKatana1Triggered
            )
            {
                goldDistortionSlashKatana1Triggered = true;

                ThingDef moteDef = Defof_MEXY.MEXY_Mote_GoldDistortionSlashAnimated;
                if (moteDef != null && Map != null)
                {
                    Vector3 goldDistortionSlashOrigin = effectivePos;
                    float goldDistortionSlashRotation =
                        (DestinationPos - goldDistortionSlashOrigin).AngleFlat()
                        + GoldDistortionSlashRotationOffset
                        + 180f;
                    float goldDistortionSlashScale =
                        moteDef.GetModExtension<AnimatedFrameMoteExtension>()?.spawnScale
                        ?? GoldDistortionSlashDefaultScale;
                    AnimatedFrame_Mote goldDistortionSlashMote =
                        MEXY_Utilities.ForceMakeStaticMote(
                            goldDistortionSlashOrigin,
                            Map,
                            moteDef,
                            goldDistortionSlashScale,
                            true,
                            goldDistortionSlashRotation
                        ) as AnimatedFrame_Mote;
                    float goldDistortionSlashAngleDelta = Mathf.DeltaAngle(k.AngleA, k.AngleB);
                    bool goldDistortionSlashMirrorHorizontal =
                        goldDistortionSlashAngleDelta < 0f;
                    goldDistortionSlashMote?.SetMirrorHorizontal(
                        goldDistortionSlashMirrorHorizontal
                    );
                }
            }
        }

        base.Tick();
    }

    private void TriggerWhiteSlashExplosion(
        AnimatedFrame_Mote mote,
        Thing instigator,
        Vector3 origin,
        float directionAngle,
        float radius,
        int damage,
        float armorPenetration
    )
    {
        Map map = mote?.Map ?? Map;
        if (map == null || instigator == null)
        {
            return;
        }

        IntVec3 center = origin.ToIntVec3();
        List<IntVec3> sectorCells = new();
        foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, true))
        {
            if (!cell.InBounds(map))
            {
                continue;
            }

            Vector3 offset = cell.ToVector3Shifted() - origin;
            if (
                offset.sqrMagnitude <= 0.001f
                || Mathf.Abs(Mathf.DeltaAngle(directionAngle, offset.AngleFlat()))
                    <= WhiteSlashExplosionHalfAngle
            )
            {
                sectorCells.Add(cell);
            }
        }

        ExplosionGenerator_MoteAttached explosionMote =
            MEXY_Utilities.ForceMakeStaticMote(
                origin,
                map,
                Defof_MEXY.MEXY_Mote_ExplosionGenerator,
                1f,
                makeOffscreen: true
            ) as ExplosionGenerator_MoteAttached;
        if (explosionMote == null)
        {
            return;
        }

        explosionMote.targetPosition = center;
        explosionMote.map = map;
        explosionMote.radius = radius;
        explosionMote.explosionTicksRange = 0f;
        explosionMote.damType = Defof_MEXY.MEXY_Heliolysis_LongFleck;
        explosionMote.instigator = instigator;
        explosionMote.damAmount = damage;
        explosionMote.armorPenetration = armorPenetration;
        explosionMote.explosionSound = Defof_MEXY.Explosion_GiantBomb;
        explosionMote.ignoredThings = new List<Thing> { instigator };
        explosionMote.doSoundEffects = true;
        explosionMote.damageFalloff = false;
        explosionMote.applyDamageToExplosionCellsNeighbors = false;
        explosionMote.overrideCells = sectorCells;
        explosionMote.cameraShakeFactor = 1f;
    }

    protected override void InitializeKatanas()
    {
        bool isLeft = DirectionUtils.GetDirection(direction) == QuadDirection.Left;
        katanas = new List<KatanaInfo>
        {
            new() {
                Key = "katana1",
                LocalOffset = new Vector3(0f, 0f, 0f),
                DirectionalDistance = 1.5f,
                SwingStart = finalKatanaSwingStart,
                SwingEnd = 1f,
                soundDef = Defof_MEXY.MEXY_SwordSlashMajor,
                AngleA = isLeft ? 90f : -90f,
                AnglePivot = isLeft ? 135 : -135f,
                AngleB = isLeft ? -135f : 135f,
                Length = katanaBaseLength + 2f,
                PlaneFlipped = isLeft,
                FleckData = new List<(FleckDef, int, float)>
                {
                    (Defof_MEXY.MEXY_SlashTrail_Gold_120, 2, 0.7f),
                    (Defof_MEXY.MEXY_SlashTrail_Gold_80, 1, 0.7f),
                    (Defof_MEXY.MEXY_SlashTrail_Red_120, 2, 0.7f),
                    (Defof_MEXY.MEXY_SlashTrail_Red_80, 1, 0.7f),
                    (Defof_MEXY.MEXY_SlashTrailRight_Gold_120, 2, 0.7f),
                    (Defof_MEXY.MEXY_SlashTrailRight_Gold_80, 1, 0.7f),
                    (Defof_MEXY.MEXY_SlashTrailRight_Red_120, 2, 0.7f),
                    (Defof_MEXY.MEXY_SlashTrailRight_Red_80, 1, 0.7f),
                    (Defof_MEXY.MEXY_SlashFade_Red_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFade_Red_80, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFade_Gold_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFade_Gold_80, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Red_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Red_80, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Gold_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Gold_80, 1, 0.5f),
                },
                RadiusRange = new Vector2(katanaBaseLength * 0.9f, katanaBaseLength * 1.25f),
                BaseScale = new Vector2(2f, 2f),
                damageAmount = damageAmount / 2f,
                damageArmorPenetration = armorPenetration,
                damageArmorPenetrationCE = armorPenetrationCE,
            },
            new() {
                Key = "katana2",
                LocalOffset = new Vector3(-2f, 0f, 0f),
                DirectionalDistance = 0.5f,
                SwingStart = 0.1f,
                SwingEnd = 0.35f,
                soundDef = Defof_MEXY.MEXY_SwordSlashShort,
                AngleA = 45f,
                AnglePivot = 67.5f,
                AngleB = -67.5f,
                Length = katanaBaseLength - 2f,
                PlaneFlipped = true,
                FleckData = new List<(FleckDef, int, float)>
                {
                    (Defof_MEXY.MEXY_SlashFade_Red_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFade_Red_80, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFade_Gold_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFade_Gold_80, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Red_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Red_80, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Gold_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Gold_80, 1, 0.5f),
                },
                RadiusRange = new Vector2(
                    (katanaBaseLength - 2) * 0.9f,
                    (katanaBaseLength - 2) * 1.25f
                ),
                BaseScale = new Vector2(1f, 1f),
                damageAmount = damageAmount / 2f,
                damageArmorPenetration = armorPenetration,
                damageArmorPenetrationCE = armorPenetrationCE,
            },
            new() {
                Key = "katana3",
                LocalOffset = new Vector3(2f, 0f, 0f),
                DirectionalDistance = 0.5f,
                SwingStart = 0.35f,
                SwingEnd = finalKatanaSwingStart,
                soundDef = Defof_MEXY.MEXY_SwordSlashShort,
                AngleA = -45f,
                AnglePivot = -67.5f,
                AngleB = 67.5f,
                Length = katanaBaseLength - 2f,
                PlaneFlipped = false,
                FleckData = new List<(FleckDef, int, float)>
                {
                    (Defof_MEXY.MEXY_SlashFade_Red_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFade_Red_80, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFade_Gold_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFade_Gold_80, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Red_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Red_80, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Gold_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Gold_80, 1, 0.5f),
                },
                RadiusRange = new Vector2(
                    (katanaBaseLength - 2) * 0.9f,
                    (katanaBaseLength - 2) * 1.25f
                ),
                BaseScale = new Vector2(1f, 1f),
                damageAmount = damageAmount / 2f,
                damageArmorPenetration = armorPenetration,
                damageArmorPenetrationCE = armorPenetrationCE,
            },
        };
    }

    public BladeIV_LuxPlume_PawnFlyer()
    {
        // GroundPosPercentageCurve 单独设定
        EasedInterpCurve curve = new();
        curve.AddPoint(0f, 0f);
        curve.AddPoint(0.1f, 1f);
        curve.AddPoint(1f, 1f);
        GroundPosPercentageCurve = curve.Evaluate;
    }

    internal override void DrawEffectSymbol()
    {
        base.DrawEffectSymbol();
        Vector3 meshScale = new Vector3(effectSymbolSize, 0f, effectSymbolSize);
        float transparency = Mathf.Clamp(flightProgress / 0.3f, 0f, 0.75f);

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
            new Vector3(effectSymbolSize, 0f, effectSymbolSize)
        );
        Graphics.DrawMesh(
            MeshPool.plane10,
            weaponMatrix,
            MaterialLib.effectBladeMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
