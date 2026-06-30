using System;
using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities;

public class MEXYSkill_PawnFlyer : Thing, IThingHolder
{
    protected override int MaxTickIntervalRate => 1;
    internal float finalDamageMultiplier = 1f;
    internal float angleWingTransparency =>
        Mathf.Clamp(
            (flightProgress - angleWingTransparencyMin)
                / (angleWingTransparencyMax - angleWingTransparencyMin),
            0f,
            0.75f
        );

    internal virtual float angleWingTransparencyMin => 0.0f;
    internal virtual float angleWingTransparencyMax => 0.8f;
    internal virtual Vector3 angleWingMesh => new Vector3(8f, 0f, 8f);
    internal virtual float effectSymbolProgress => 1f;
    internal virtual float effectSymbolSize => 4f;
    internal virtual Vector3 effectSymbolLoc =>
        startVec.Yto0() + new Vector3(0f, AltitudeLayer.MetaOverlays.AltitudeFor(), 0f);
    protected MaterialPropertyBlock effectMPB;
    protected Func<float, float> FlightCurveHeight;

    protected Func<float, float> GroundPosPercentageCurve;

    protected ThingWithComps weapon => FlyingPawn.equipment.Primary;

    protected QualityCategory quality =>
        weapon?.TryGetComp<CompQuality>()?.Quality ?? QualityCategory.Normal;
    protected MEXY_ModSetting Settings => MiliraExpandedXY.Instance.MEXY_ModSetting;
    protected float FloatValue(string fieldId, float fallback = 0f, bool clamp = true) =>
        SettingsKeyUtility.GetFloat(Settings, def, fieldId, fallback, clamp);

    protected int IntValue(string fieldId, int fallback = 0, bool clamp = true) =>
        SettingsKeyUtility.GetInt(Settings, def, fieldId, fallback, clamp);

    protected float damageAmount =>
        AncotUtility.QualityFactor(quality)
        * FloatValue("flyerDirect_Damage", pawnFlyerExtension.directDamage)
        * finalDamageMultiplier;
    protected float explosionDamageAmount =>
        AncotUtility.QualityFactor(quality)
        * FloatValue("flyerExplosive_Damage", pawnFlyerExtension.explosionDamage)
        * finalDamageMultiplier;

    protected float armorPenetration =>
        AncotUtility.QualityFactor(quality)
        * FloatValue("flyerDirect_Penetration", pawnFlyerExtension.armorPenetration);
    protected float armorPenetrationCE =>
        AncotUtility.QualityFactor(quality)
        * FloatValue("flyerDirect_CEPenetration", armorPenetration);
    protected float explosionArmorPenetration =>
        AncotUtility.QualityFactor(quality)
        * FloatValue("flyerExplosive_Penetration", pawnFlyerExtension.explosionPenetration);
    protected float explosionArmorPenetrationCE =>
        AncotUtility.QualityFactor(quality)
        * FloatValue("flyerExplosive_CEPenetration", explosionArmorPenetration);

    internal ThingOwner<Thing> innerContainer;

    internal Vector3 startVec;

    internal IntVec3 destCell;

    internal float flightDistance;

    internal bool pawnWasDrafted;

    internal bool pawnCanFireAtWill = true;
    internal int ticksFlightTime = 120;

    internal int ticksFlying;

    internal JobQueue jobQueue;

    internal EffecterDef flightEffecterDef;

    internal SoundDef soundLanding;

    internal Thing carriedThing;

    internal LocalTargetInfo target;

    internal AbilityDef triggeringAbility;

    internal Effecter flightEffecter;

    internal int positionLastComputedTick = -1;

    internal Vector3 groundPos;

    internal Vector3 effectivePos;

    internal Vector3 direction => (DestinationPos - startVec).normalized;

    internal float flightProgress => ticksFlying / (float)ticksFlightTime;

    internal Thing FlyingThing
    {
        get
        {
            if (innerContainer.InnerListForReading.Count <= 0)
            {
                return null;
            }
            return innerContainer.InnerListForReading[0];
        }
    }

    internal Pawn FlyingPawn => FlyingThing as Pawn;

    internal Thing CarriedThing => carriedThing;

    public override Vector3 DrawPos
    {
        get
        {
            RecomputePosition();
            return effectivePos;
        }
    }
    internal virtual IntVec3 dropOfPos => destCell;

    internal virtual Vector3 DestinationPos
    {
        get
        {
            Thing flyingThing = FlyingThing;
            if (target.Pawn != null)
            {
                return target.Pawn.TrueCenter();
            }
            else if (target.Thing != null)
            {
                return target.Thing.TrueCenter();
            }
            else
            {
                return GenThing.TrueCenter(
                    destCell,
                    flyingThing.Rotation,
                    flyingThing.def.size,
                    flyingThing.def.Altitude
                );
            }
        }
    }

    internal virtual bool drawContainedThing => false;
    public CustomPawnFlyer_ModExtension pawnFlyerExtension =>
        def.GetModExtension<CustomPawnFlyer_ModExtension>();

    public MEXYSkill_PawnFlyer()
    {
        FlightCurveHeight = (t) => 0f; // 不升高
        GroundPosPercentageCurve = (t) => t; // 线性前进

        innerContainer = new ThingOwner<Thing>(this);
        effectMPB = new MaterialPropertyBlock();
    }

    internal virtual void RecomputePosition()
    {
        if (!Find.CameraDriver.CurrentViewRect.Contains(base.Position))
        {
            IntVec3 cameraLoc = Find.CameraDriver.MapPosition;
            if (cameraLoc.InBounds(base.Map) && !cameraLoc.Fogged(base.Map))
            {
                Position = cameraLoc;
            }
        }
        if (positionLastComputedTick != ticksFlying)
        {
            positionLastComputedTick = ticksFlying;
            groundPos = Vector3.LerpUnclamped(
                startVec,
                DestinationPos,
                GroundPosPercentageCurve(flightProgress)
            );
            effectivePos = GetFlightHeight(
                groundPos + def.Altitude * new Vector3(0f, 1f, 0f),
                flightProgress
            );
        }
    }

    internal virtual Vector3 GetFlightHeight(Vector3 basePos, float flightProgress)
    {
        float tempHeight = FlightCurveHeight(flightProgress);
        float mapHeight = Map.Size.z + 20f;
        float height = Mathf.Min(basePos.z + tempHeight, mapHeight);
        return new Vector3(basePos.x, basePos.y, height);
    }

    public ThingOwner GetDirectlyHeldThings()
    {
        return innerContainer;
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        flightEffecter?.Cleanup();
        base.Destroy(mode);
    }

    public void GetChildHolders(List<IThingHolder> outChildren)
    {
        ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        if (!respawningAfterLoad)
        {
            float a = Mathf.Max(flightDistance, 1f) / pawnFlyerExtension.flightSpeed;
            a = Mathf.Max(a, pawnFlyerExtension.flightDurationMin);
            ticksFlightTime = a.SecondsToTicks();
            ticksFlying = 0;
        }
        if (!pawnFlyerExtension.useSpeed)
        {
            ticksFlightTime = pawnFlyerExtension.FlyerDurationTicks;
        }
        float pawnPsyonicSensitivity = FlyingPawn?.GetStatValue(StatDefOf.PsychicSensitivity) ?? 1f;
        float fixedBonus = (float)
            DiminishingUtility.Compute(
                pawnPsyonicSensitivity,
                baseValue: 1f,
                maxIncrease: 2f,
                halfPoint: 3f
            );
        float overdriveUnitBonus =
            FlyingPawn?.GetStatValue(Defof_MEXY.MEXY_CognitionOverdriveBonus) ?? 0f;
        finalDamageMultiplier = fixedBonus * (1 + overdriveUnitBonus);
    }

    protected virtual void RespawnPawn()
    {
        Thing flyingThing = FlyingThing;
        LandingEffects();
        innerContainer.TryDrop(
            flyingThing,
            dropOfPos,
            flyingThing.MapHeld,
            ThingPlaceMode.Direct,
            out var lastResultingThing,
            null,
            null,
            playDropSound: false
        );
        Pawn pawn = flyingThing as Pawn;
        if (pawn?.drafter != null)
        {
            pawn.drafter.Drafted = pawnWasDrafted;
            pawn.drafter.FireAtWill = pawnCanFireAtWill;
        }
        if (pawn != null)
        {
            List<IDroneCarrier> carriers = DroneCarrierUtility.FindCarriers(pawn);
            for (int i = 0; i < carriers.Count; i++)
            {
                if (carriers[i]?.State != null)
                {
                    carriers[i].State.ownerWasDrafted = pawn.Drafted;
                }
            }
        }
        flyingThing.Rotation = base.Rotation;
        if (
            carriedThing != null
            && innerContainer.TryDrop(
                carriedThing,
                dropOfPos,
                flyingThing.MapHeld,
                ThingPlaceMode.Direct,
                out lastResultingThing,
                null,
                null,
                playDropSound: false
            )
            && pawn != null
        )
        {
            carriedThing.DeSpawn();
            pawn.carryTracker.TryStartCarry(carriedThing);
        }
        if (pawn == null)
        {
            return;
        }
        if (jobQueue != null)
        {
            pawn.jobs.RestoreCapturedJobs(jobQueue);
        }
        pawn.jobs.CheckForJobOverride();
        if (def.pawnFlyer.stunDurationTicksRange != IntRange.Zero)
        {
            pawn.stances.stunner.StunFor(
                def.pawnFlyer.stunDurationTicksRange.RandomInRange,
                null,
                addBattleLog: false,
                showMote: false
            );
        }
        if (triggeringAbility == null)
        {
            return;
        }
        Ability ability = pawn.abilities.GetAbility(triggeringAbility);
        if (ability?.comps == null)
        {
            return;
        }
        foreach (AbilityComp comp in ability.comps)
        {
            if (comp is ICompAbilityEffectOnJumpCompleted compAbilityEffectOnJumpCompleted)
            {
                compAbilityEffectOnJumpCompleted.OnJumpCompleted(startVec.ToIntVec3(), target);
            }
        }
    }

    internal virtual void LandingEffects()
    {
        soundLanding?.PlayOneShot(new TargetInfo(base.Position, base.Map));
        //FleckMaker.ThrowDustPuff(DestinationPos + Gen.RandomHorizontalVector(0.5f), base.Map, 2f);
    }

    //bool triggeredLog = false;

    protected override void Tick()
    {
        if (flightEffecter == null && flightEffecterDef != null)
        {
            flightEffecter = flightEffecterDef.Spawn();
            flightEffecter.Trigger(this, target.ToTargetInfo(base.Map));
        }
        else
        {
            flightEffecter?.EffectTick(this, target.ToTargetInfo(base.Map));
        }
        if (ticksFlying >= ticksFlightTime)
        {
            RespawnPawn();
            Destroy();
        }
        else
        {
            if (ticksFlying % 5 == 0)
            {
                CheckDestination();
            }
            //TODO: innerContainer.ThingOwnerTick();
        }
        ticksFlying++;
    }

    internal virtual void CheckDestination()
    {
        if (target.Pawn != null)
        {
            destCell = target.Pawn.TrueCenter().ToIntVec3();
        }
        else if (target.Thing != null)
        {
            destCell = target.Thing.TrueCenter().ToIntVec3();
        }
        else
        {
            if (FlyUtilities.ValidJumpTarget(base.Map, destCell))
            {
                return;
            }
            int num = GenRadial.NumCellsInRadius(3.9f);
            for (int i = 0; i < num; i++)
            {
                IntVec3 cell = destCell + GenRadial.RadialPattern[i];
                if (FlyUtilities.ValidJumpTarget(base.Map, cell))
                {
                    destCell = cell;
                    break;
                }
            }
        }
    }

    internal virtual void AngelWingEffect(
        Vector3 drawLoc,
        float wingAngle,
        Vector3 extraOffset = default
    )
    {
        bool isVertical = DirectionUtils.IsVertical(direction);

        float num = wingAngle % 360f;
        drawLoc.y = AltitudeLayer.MetaOverlays.AltitudeFor();

        // 绘制函数

        if (isVertical)
        {
            // 上下方向：同时画左翼（flip）和右翼（normal）
            DrawAngelWing(drawLoc, num, false, angleWingMesh, angleWingTransparency);
            DrawAngelWing(drawLoc, -num, true, angleWingMesh, angleWingTransparency);
        }
        else
        {
            bool flipped = DirectionUtils.GetDirection(direction) == QuadDirection.Left;
            // 水平方向：保持原逻辑，只画一片
            DrawAngelWing(
                drawLoc,
                flipped ? -num : num,
                planeFlipped: flipped,
                angleWingMesh,
                angleWingTransparency
            );
        }
    }

    internal void DrawAngelWing(
        Vector3 drawLoc,
        float angle,
        bool planeFlipped,
        Vector3 meshScale,
        float alpha = 1f
    )
    {
        float num = angle % 360f;
        Mesh mesh = planeFlipped ? MeshPool.plane10Flip : MeshPool.plane10;

        // 计算偏移时，将 planeFlipped 传入，以保证左右偏移正确
        Vector3 pivotedPos = MEXY_Utilities.CalculatePivotedOffset(
            drawLoc,
            new Vector3(3f, 0f, -1.28f),
            num,
            planeFliped: planeFlipped,
            positionOffset: default
        );

        Matrix4x4 matrix = Matrix4x4.TRS(
            s: meshScale,
            pos: pivotedPos,
            q: Quaternion.AngleAxis(num, Vector3.up)
        );
        effectMPB.SetColor("_Color", new Color(1f, 1f, 1f, alpha));

        Graphics.DrawMesh(
            mesh,
            matrix,
            MaterialLib.wingAngelMaterial,
            0,
            null,
            0,
            effectMPB,
            false,
            false
        );
    }

    internal virtual void EmitFleckBurst(
        float wingAngle = 0f,
        float featherAngle = 0f,
        int amount = 1,
        float length = 0
    )
    {
        var modExt = def.GetModExtension<DirectionalFleck_ModExtension>();
        if (
            modExt == null
            || !modExt.FleckConfigDict.TryGetValue("wingFeather", out var fleckConfig)
        )
            return;
        // 计算偏移
        Vector3 offset =
            Quaternion.Euler(0f, featherAngle, 0f) * Vector3.forward * fleckConfig.offsetLength;

        Vector3 wingOffset = Quaternion.Euler(0f, wingAngle, 0f) * Vector3.forward * length;

        for (int i = 0; i < amount; i++)
        {
            // 计算干净的角度范围
            float minA = Mathf.Repeat(featherAngle + fleckConfig.angleRange.min, 360f);
            float maxA = Mathf.Repeat(featherAngle + fleckConfig.angleRange.max, 360f);
            var angleRange = new FloatRange(minA, maxA);

            // 真正发射
            FleckUtilities.EmitDirectionalBurst(
                fleckConfig.fleckDef,
                effectivePos + offset + wingOffset,
                this.Map,
                angleRange,
                fleckConfig.speedRange,
                fleckConfig.scaleRange,
                fleckConfig.rotationRange,
                fleckConfig.rotationRateRange,
                fleckConfig.positionRadiusRange,
                fleckConfig.fleckUsesAngleForVelocity,
                fleckConfig.rotateTowardsCenter,
                fleckConfig.count,
                fleckConfig.ticksBetweenBursts
            );
        }
    }

    public override void DynamicDrawPhaseAt(DrawPhase phase, Vector3 drawLoc, bool flip = false)
    {
        RecomputePosition();
        if (drawContainedThing)
        {
            FlyingPawn?.DynamicDrawPhaseAt(phase, effectivePos);
        }
        base.DynamicDrawPhaseAt(phase, drawLoc, flip);
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (flightProgress < effectSymbolProgress)
        {
            DrawEffectSymbol();
        }
        if (drawContainedThing)
        {
            if (FlyingPawn != null)
            {
                DrawEquipmentAiming(
                    FlyingPawn.equipment.Primary,
                    effectivePos,
                    direction.AngleFlat()
                );
            }
        }
    }

    internal void DrawEquipmentAiming(Thing eq, Vector3 drawLoc, float aimAngle)
    {
        if (eq == null)
        {
            return;
        }

        bool planeFlipped = false;
        float num = aimAngle - 90f;
        Mesh mesh;
        if (aimAngle > 0f && aimAngle < 180f)
        {
            mesh = MeshPool.plane10;
            num += eq.def.equippedAngleOffset;
        }
        else
        {
            mesh = MeshPool.plane10Flip;
            num -= 180f;
            num -= eq.def.equippedAngleOffset;
            planeFlipped = true;
        }

        num %= 360f;
        Material material =
            (!(eq.Graphic is Graphic_StackCount graphic_StackCount))
                ? eq.Graphic.MatSingleFor(eq)
                : graphic_StackCount.SubGraphicForStackCount(1, eq.def).MatSingleFor(eq);
        Vector3 pivotedPos = MEXY_Utilities.CalculatePivotedOffset(
            drawLoc,
            new Vector3(-0.25f * eq.Graphic.drawSize.x, 0f, -0.25f * eq.Graphic.drawSize.y),
            num,
            planeFliped: planeFlipped,
            positionOffset: default
        );
        Matrix4x4 matrix = Matrix4x4.TRS(
            s: new Vector3(eq.Graphic.drawSize.x, 0f, eq.Graphic.drawSize.y),
            pos: pivotedPos,
            q: Quaternion.AngleAxis(num, Vector3.up)
        );
        Graphics.DrawMesh(mesh, matrix, material, 0);
    }

    internal virtual void DrawEffectSymbol() { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref startVec, "startVec");
        Scribe_Values.Look(ref destCell, "destCell");
        Scribe_Values.Look(ref flightDistance, "flightDistance", 0f);
        Scribe_Values.Look(ref pawnWasDrafted, "pawnWasDrafted", defaultValue: false);
        Scribe_Values.Look(ref pawnCanFireAtWill, "pawnCanFireAtWill", defaultValue: true);
        Scribe_Values.Look(ref ticksFlightTime, "ticksFlightTime", 0);
        Scribe_Values.Look(ref ticksFlying, "ticksFlying", 0);
        Scribe_Defs.Look(ref flightEffecterDef, "flightEffecterDef");
        Scribe_Defs.Look(ref soundLanding, "soundLanding");
        Scribe_Defs.Look(ref triggeringAbility, "triggeringAbility");
        Scribe_References.Look(ref carriedThing, "carriedThing");
        Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
        Scribe_Deep.Look(ref jobQueue, "jobQueue");
        Scribe_TargetInfo.Look(ref target, "target");
    }
}
