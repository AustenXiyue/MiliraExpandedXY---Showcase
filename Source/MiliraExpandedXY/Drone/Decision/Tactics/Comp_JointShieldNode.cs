using System.Collections.Generic;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal class Comp_JointShieldNode : ThingComp
{
    private const int MaxSupporterMembers = 6;
    private const int EnergySettlementIntervalTicks = 10;
    private const float MinDamageTakenMultiplier = 0.7f;
    private const float DamageTakenMultiplierReductionPerSupporter = 0.05f;
    public const float BaseEnergyToStrengthRatio = 20f;
    private const float MinNonDamageEfficiency = 0.01f;
    private const float LegacyDefaultHardeningMaxLossPerHit = 30f;
    private const int MaxShieldHits = 8;
    private const int DefaultHitLifeTicks = 27;
    private const float DefaultHitStrength = 1f;
    private const float DefaultHitRadiusRadians = 0.28f;
    private const float DefaultHitFeatherRadians = 0.075f;
    private const float DefaultHitRingWidthRadians = 0.055f;
    private const float VisualHitRadiusScale = 0.92f;
    public const float ShieldNodeAltitudeOffset = 0.06f;

    private static readonly float DefaultHitSectorHalfAngleRadians = 58f * Mathf.Deg2Rad;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int HitCountId = Shader.PropertyToID("_HitCount");
    private static readonly int HitDirsId = Shader.PropertyToID("_HitDirs");
    private static readonly int HitDataId = Shader.PropertyToID("_HitData");
    private static readonly int HitTangentsId = Shader.PropertyToID("_HitTangents");
    private static readonly int ShaderTimeId = Shader.PropertyToID("_ShaderTime");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    private List<int> assignedDroneIds = new();
    private readonly List<ThingWithComps> supporterDroneRefs = new();
    private readonly List<ShieldHit> shieldHits = new(MaxShieldHits);
    private readonly Vector4[] hitDirs = new Vector4[MaxShieldHits];
    private readonly Vector4[] hitData = new Vector4[MaxShieldHits];
    private readonly Vector4[] hitTangents = new Vector4[MaxShieldHits];
    private MaterialPropertyBlock hexShieldPropertyBlock;
    private MaterialPropertyBlock supportBeamPropertyBlock;
    private ThingWithComps creatorDroneRef;
    private bool droneRefsDirty = true;
    private bool hitArraysInitialized;
    private bool initialized;
    private bool destroying;
    private JointShieldLifecycleState lifecycleState = JointShieldLifecycleState.Active;
    private int lifecycleTicks;
    private int lastEnergySettlementTick;

    public int NodeId;
    public int CreatorDroneThingId;
    public int OwnerPawnThingId;
    public int StableSequence;
    public int MaxMembers = MaxSupporterMembers;
    public float Radius = 7.5f;
    public float StrengthPerDrone = 1000f;
    public float RechargePerDronePerTick = 1f;
    public float BreakPenalty = 1500f;
    public bool HardeningEnabled;
    public float HardeningBillableDamageCap = Hediff_DronePersonalShield.HardenedMaxBillableDamagePerHit;
    public float StrengthPoolMultiplier = 1f;
    public float RechargeSpeedMultiplier = 1f;
    public float CurrentStrength;
    public float MaxStrength;

    public bool IsFull => SupporterCount >= MaxMembers;

    public int MemberCount => assignedDroneIds.Count;

    public int CreatorDroneId => CreatorDroneThingId;

    public bool CanAcceptSupport => !destroying && lifecycleState == JointShieldLifecycleState.Active;

    public bool ContainsDrone(int droneThingId) => assignedDroneIds.Contains(droneThingId);

    private CompProperties_JointShieldNode Props => props as CompProperties_JointShieldNode;

    private enum JointShieldLifecycleState
    {
        FadingIn,
        Active,
        FadingOut
    }

    private struct ShieldHit
    {
        public Vector3 Dir;
        public Vector3 Tangent;
        public int AgeTicks;
        public int LifeTicks;
        public float Strength;
        public float RadiusRadians;
        public float FeatherRadians;
        public float RingWidthRadians;
        public float SectorHalfAngleRadians;
    }

    private int SupporterCount
    {
        get
        {
            if (assignedDroneIds.Count == 0)
            {
                return 0;
            }

            return assignedDroneIds.Contains(CreatorDroneThingId)
                ? Mathf.Max(0, assignedDroneIds.Count - 1)
                : assignedDroneIds.Count;
        }
    }

    private float DamageTakenMultiplier =>
        Mathf.Max(
            MinDamageTakenMultiplier,
            1f - Mathf.Min(MaxSupporterMembers, SupporterCount) * DamageTakenMultiplierReductionPerSupporter
        );

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        if (NodeId <= 0)
        {
            NodeId = parent.thingIDNumber;
        }

        if (StableSequence <= 0 && parent.Map != null)
        {
            StableSequence = JointShieldNodeRegistry.AllocateStableSequence(parent.Map);
        }

        if (parent.Map != null)
        {
            JointShieldNodeRegistry.RegisterNode(this);
        }
    }

    public override void PostDestroy(DestroyMode mode, Map previousMap)
    {
        JointShieldNodeRegistry.DeregisterNode(this);
        base.PostDestroy(mode, previousMap);
    }

    public override void CompTick()
    {
        base.CompTick();
        if (destroying || parent.Map == null)
        {
            return;
        }

        if (!TryResolveCreator(out ThingWithComps creatorThing, out Comp_DemoDroneRuntime creatorRuntime)
            || !creatorRuntime.IsShieldNodeProjectionActive())
        {
            DestroyNode(broken: false);
            return;
        }

        bool membershipChanged = false;
        for (int i = assignedDroneIds.Count - 1; i >= 0; i--)
        {
            int droneThingId = assignedDroneIds[i];
            if (!JointShieldNodeUtility.TryResolveDrone(parent.Map, droneThingId, out ThingWithComps droneThing))
            {
                RemoveDrone(droneThingId, clearRuntimeState: false);
                membershipChanged = true;
                continue;
            }

            Comp_DemoDroneRuntime runtime = droneThing.TryGetComp<Comp_DemoDroneRuntime>();
            if (runtime == null || !runtime.IsShieldNodeProjectionActive() || runtime.CurrentJointShieldNodeId != NodeId)
            {
                RemoveDrone(droneThingId, clearRuntimeState: true);
                membershipChanged = true;
            }
        }

        if (assignedDroneIds.Count == 0)
        {
            DestroyNode(broken: false);
            return;
        }

        if (lifecycleState == JointShieldLifecycleState.FadingIn)
        {
            int fadeInTicks = Mathf.Max(0, Props?.fadeInTicks ?? 30);
            lifecycleTicks++;
            if (lifecycleTicks >= fadeInTicks)
            {
                lifecycleState = JointShieldLifecycleState.Active;
                lifecycleTicks = 0;
            }
        }
        else if (lifecycleState == JointShieldLifecycleState.FadingOut)
        {
            int fadeOutTicks = Mathf.Max(0, Props?.fadeOutTicks ?? 30);
            lifecycleTicks++;
            if (lifecycleTicks >= fadeOutTicks)
            {
                DestroyNode(broken: false);
                return;
            }
        }

        if (membershipChanged)
        {
            RecalculateMaxStrengthFromMembers();
        }

        SettleEnergyAndRecharge();

        TickShieldHits();
    }

    public bool Initialize(
        ThingWithComps creatorDrone,
        Pawn ownerPawn,
        float radius,
        int maxMembers,
        float strengthPerDrone,
        float rechargePerDrone,
        float breakPenalty,
        bool hardeningEnabled,
        float hardeningBillableDamageCap,
        float strengthPoolMultiplier,
        float rechargeSpeedMultiplier
    )
    {
        if (initialized)
        {
            return true;
        }

        if (creatorDrone == null || ownerPawn == null)
        {
            return false;
        }

        NodeId = parent.thingIDNumber;
        CreatorDroneThingId = creatorDrone.thingIDNumber;
        OwnerPawnThingId = ownerPawn.thingIDNumber;
        Radius = Mathf.Max(0.5f, radius);
        MaxMembers = Mathf.Clamp(maxMembers, 1, MaxSupporterMembers);
        StrengthPerDrone = Mathf.Max(1f, strengthPerDrone);
        RechargePerDronePerTick = Mathf.Max(0f, rechargePerDrone);
        BreakPenalty = Mathf.Max(0f, breakPenalty);
        HardeningEnabled = hardeningEnabled;
        HardeningBillableDamageCap = Mathf.Max(0f, hardeningBillableDamageCap);
        StrengthPoolMultiplier = Mathf.Clamp(strengthPoolMultiplier, 1f, 2f);
        RechargeSpeedMultiplier = Mathf.Clamp(rechargeSpeedMultiplier, 1f, 2f);
        StableSequence = parent.Map != null ? JointShieldNodeRegistry.AllocateStableSequence(parent.Map) : 0;
        CurrentStrength = 0f;
        MaxStrength = 0f;
        lifecycleState = JointShieldLifecycleState.FadingIn;
        lifecycleTicks = 0;
        lastEnergySettlementTick = Find.TickManager?.TicksGame ?? 0;

        float creatorStrength = EffectiveStrengthForDrone(creatorDrone);
        float creationCost = EnergyCostForStrength(creatorStrength, creatorDrone);
        if (!DroneCarrierUtility.TryConsumeCarrierEnergyForDrone(ownerPawn, creatorDrone.thingIDNumber, creationCost))
        {
            return false;
        }

        initialized = true;
        assignedDroneIds.Add(creatorDrone.thingIDNumber);
        creatorDroneRef = creatorDrone;
        MaxStrength = creatorStrength;
        CurrentStrength = creatorStrength;
        creatorDrone.TryGetComp<Comp_DemoDroneRuntime>()?.SetCurrentJointShieldNode(NodeId);
        JointShieldNodeRegistry.RegisterNode(this);
        return true;
    }

    public bool AddDrone(ThingWithComps drone, bool autoJoined = false)
    {
        if (destroying || drone == null || drone.Map != parent.Map)
        {
            return false;
        }

        bool isCreator = drone.thingIDNumber == CreatorDroneThingId;
        if (!isCreator && !CanAcceptSupport)
        {
            return false;
        }

        if (assignedDroneIds.Contains(drone.thingIDNumber))
        {
            if (isCreator)
            {
                creatorDroneRef = drone;
            }
            else if (!supporterDroneRefs.Contains(drone))
            {
                supporterDroneRefs.Add(drone);
            }

            drone.TryGetComp<Comp_DemoDroneRuntime>()?.SetCurrentJointShieldNode(NodeId, !isCreator && autoJoined);
            return true;
        }

        if (!isCreator && SupporterCount >= MaxMembers)
        {
            return false;
        }

        Pawn ownerPawn = ResolveOwnerPawnForDrone(drone);
        if (!DroneCarrierUtility.HasPositiveCarrierEnergyForDrone(ownerPawn, drone.thingIDNumber))
        {
            return false;
        }

        assignedDroneIds.Add(drone.thingIDNumber);
        if (isCreator)
        {
            creatorDroneRef = drone;
        }
        else
        {
            supporterDroneRefs.Add(drone);
        }

        RecalculateMaxStrengthFromMembers();
        drone.TryGetComp<Comp_DemoDroneRuntime>()?.SetCurrentJointShieldNode(NodeId, !isCreator && autoJoined);
        return true;
    }

    public void RemoveDrone(int droneThingId, bool clearRuntimeState)
    {
        if (!assignedDroneIds.Remove(droneThingId))
        {
            return;
        }

        if (droneThingId == CreatorDroneThingId)
        {
            creatorDroneRef = null;
        }
        else
        {
            for (int i = supporterDroneRefs.Count - 1; i >= 0; i--)
            {
                ThingWithComps droneRef = supporterDroneRefs[i];
                if (droneRef == null || droneRef.Destroyed || droneRef.thingIDNumber == droneThingId)
                {
                    supporterDroneRefs.RemoveAt(i);
                }
            }
        }

        if (clearRuntimeState && JointShieldNodeUtility.TryResolveDrone(parent.Map, droneThingId, out ThingWithComps droneThing))
        {
            droneThing.TryGetComp<Comp_DemoDroneRuntime>()?.ClearCurrentJointShieldNode(NodeId);
        }

        RecalculateMaxStrengthFromMembers();

        if (droneThingId == CreatorDroneThingId)
        {
            DestroyNode(broken: false);
        }
    }

    public bool CoversCell(IntVec3 cell)
    {
        return cell.IsValid && cell.InBounds(parent.Map) && parent.Position.DistanceTo(cell) <= Radius + 0.1f;
    }

    public float DistanceToOwner(Pawn ownerPawn)
    {
        if (ownerPawn == null || !ownerPawn.Spawned || ownerPawn.Map != parent.Map)
        {
            return float.MaxValue;
        }

        return ownerPawn.Position.DistanceTo(parent.Position);
    }

    public bool TryGetMemberOrbitPose(
        int droneThingId,
        float edgeInsetCells,
        float headingLookAheadCells,
        out Vector3 anchorPos,
        out Vector3 headingTargetPos
    )
    {
        anchorPos = parent.DrawPos;
        anchorPos.y = 0f;
        headingTargetPos = anchorPos;
        if (droneThingId <= 0 || assignedDroneIds.Count == 0)
        {
            return false;
        }

        Vector3 center = parent.DrawPos;
        center.y = 0f;
        if (droneThingId == CreatorDroneThingId)
        {
            anchorPos = center;
            headingTargetPos = center + Vector3.forward * Mathf.Max(0.1f, headingLookAheadCells);
            return assignedDroneIds.Contains(droneThingId);
        }

        int supporterSlotIndex = -1;
        bool foundSupporter = false;
        for (int i = 0; i < assignedDroneIds.Count; i++)
        {
            int assignedDroneId = assignedDroneIds[i];
            if (assignedDroneId == CreatorDroneThingId)
            {
                continue;
            }

            supporterSlotIndex++;
            if (assignedDroneId == droneThingId)
            {
                foundSupporter = true;
                break;
            }
        }

        int supporterCount = SupporterCount;
        if (supporterCount <= 0 || supporterSlotIndex < 0 || !foundSupporter)
        {
            return false;
        }

        float angleDegrees = 90f;
        if (supporterCount > 1)
        {
            float stepAngle = 360f / supporterCount;
            angleDegrees = 90f - supporterSlotIndex * stepAngle;
        }

        float angleRadians = angleDegrees * Mathf.Deg2Rad;
        float orbitScale = Mathf.Max(0.1f, Props?.orbitRadiusScale ?? 1f);
        float orbitRadius = Mathf.Max(0.1f, Radius * orbitScale - Mathf.Max(0f, edgeInsetCells));
        Vector3 outward = new(Mathf.Cos(angleRadians), 0f, Mathf.Sin(angleRadians));
        anchorPos = center + outward * orbitRadius;
        headingTargetPos = center;
        return true;
    }

    public bool DrawHexShieldAt(Vector3 drawLoc, float fillPercent)
    {
        Material material = GravityWellLoader.HexShieldMat;
        if (material == null)
        {
            return false;
        }

        if (!hitArraysInitialized)
        {
            PushHitArrays();
        }

        hexShieldPropertyBlock ??= new MaterialPropertyBlock();
        Color tint = Color.Lerp(
            new Color(0.25f, 0.4f, 0.55f, 0.55f),
            new Color(0.35f, 0.85f, 1f, 1f),
            Mathf.Clamp01(fillPercent)
        );
        hexShieldPropertyBlock.SetColor(ColorId, tint);
        hexShieldPropertyBlock.SetColor(ShaderPropertyIDs.Color, tint);
        hexShieldPropertyBlock.SetFloat(ShaderTimeId, Find.TickManager.TicksGame / 60f);
        float shaderFade = lifecycleState switch
        {
            JointShieldLifecycleState.FadingIn => 1f - Mathf.Clamp01(lifecycleTicks / (float)Mathf.Max(1, Props?.fadeInTicks ?? 30)),
            JointShieldLifecycleState.FadingOut => Mathf.Clamp01(lifecycleTicks / (float)Mathf.Max(1, Props?.fadeOutTicks ?? 30)),
            _ => 0f
        };
        hexShieldPropertyBlock.SetFloat(FadeId, shaderFade);

        float visualScale = Mathf.Max(0.1f, Props?.visualRadiusScale ?? 1f);
        float size = Mathf.Max(1f, Radius * 2.05f * visualScale);
        Vector3 pos = drawLoc;
        pos.y = AltitudeLayer.MetaOverlays.AltitudeFor() + ShieldNodeAltitudeOffset;
        Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(size, 1f, size));
        Graphics.DrawMesh(MeshPool.plane10, matrix, material, 0, null, 0, hexShieldPropertyBlock, false, false, false);
        DrawSupportBeams();
        return true;
    }

    public override string CompInspectStringExtra()
    {
        return $"Strength: {CurrentStrength:0}/{MaxStrength:0}\nMembers: {MemberCount}/{MaxMembers + 1}\nSupporters: {SupporterCount}/{MaxMembers}\nDamage Taken: {DamageTakenMultiplier:P0}\nRadius: {Radius:0.0}\nState: {lifecycleState}";
    }

    public void AddShieldHit(Vector3 worldHitPoint, Vector3 worldDirection)
    {
        if (destroying || parent == null)
        {
            return;
        }

        if (shieldHits.Count >= MaxShieldHits)
        {
            RemoveOldestShieldHit();
        }

        Vector3 center = parent.DrawPos;
        float radius = Mathf.Max(0.01f, Radius);
        Vector2 p = new((worldHitPoint.x - center.x) / radius, (worldHitPoint.z - center.z) / radius);
        if (p.sqrMagnitude < 1e-6f && worldDirection.sqrMagnitude > 1e-6f)
        {
            Vector3 horizontalDirection = worldDirection.Yto0();
            if (horizontalDirection.sqrMagnitude > 1e-6f)
            {
                p = new Vector2(horizontalDirection.x, horizontalDirection.z).normalized * VisualHitRadiusScale;
            }
        }

        float maxRadius = Mathf.Min(0.999f, VisualHitRadiusScale);
        if (p.sqrMagnitude > maxRadius * maxRadius)
        {
            p = p.normalized * maxRadius;
        }

        float z = Mathf.Sqrt(Mathf.Max(0f, 1f - Vector2.Dot(p, p)));
        Vector3 dir = new(p.x, p.y, z);
        dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;

        Vector3 horizontal = worldDirection.Yto0();
        Vector3 tangent = p.sqrMagnitude > 1e-6f
            ? new Vector3(p.x, p.y, 0f)
            : horizontal.sqrMagnitude > 1e-6f
                ? new Vector3(-horizontal.x, -horizontal.z, 0f)
                : Vector3.right;
        tangent = Vector3.ProjectOnPlane(tangent.sqrMagnitude > 1e-6f ? tangent.normalized : Vector3.right, dir);
        if (tangent.sqrMagnitude < 1e-6f)
        {
            tangent = Vector3.ProjectOnPlane(Vector3.up, dir);
        }

        shieldHits.Add(new ShieldHit
        {
            Dir = dir,
            Tangent = tangent.normalized,
            AgeTicks = 0,
            LifeTicks = DefaultHitLifeTicks,
            Strength = DefaultHitStrength,
            RadiusRadians = DefaultHitRadiusRadians,
            FeatherRadians = DefaultHitFeatherRadians,
            RingWidthRadians = DefaultHitRingWidthRadians,
            SectorHalfAngleRadians = DefaultHitSectorHalfAngleRadians
        });
        PushHitArrays();
    }

    public void NotifyBlockedProjectile(float damageAmount, Vector3 worldHitPoint = default, Vector3 worldDirection = default)
    {
        if (destroying || CurrentStrength <= 0f)
        {
            return;
        }

        float billableDamage = Mathf.Max(1f, damageAmount);
        if (HardeningEnabled)
        {
            billableDamage = Mathf.Min(billableDamage, HardeningBillableDamageCap);
        }

        float strengthLoss = Mathf.Max(0f, billableDamage) * DamageTakenMultiplier;
        CurrentStrength -= strengthLoss;
        AddShieldHit(worldHitPoint == default ? parent.DrawPos : worldHitPoint, worldDirection);
        SoundDefOf.EnergyShield_AbsorbDamage.PlayOneShot(new TargetInfo(parent.Position, parent.Map));
        if (CurrentStrength <= 0f)
        {
            BreakNode();
        }
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref initialized, "initialized", false);
        Scribe_Values.Look(ref NodeId, "nodeId", 0);
        Scribe_Values.Look(ref CreatorDroneThingId, "creatorDroneThingId", -1);
        Scribe_Values.Look(ref OwnerPawnThingId, "ownerPawnThingId", -1);
        Scribe_Values.Look(ref StableSequence, "stableSequence", 0);
        Scribe_Values.Look(ref MaxMembers, "maxMembers", MaxSupporterMembers);
        Scribe_Values.Look(ref Radius, "radius", 7.5f);
        Scribe_Values.Look(ref StrengthPerDrone, "strengthPerDrone", 1000f);
        Scribe_Values.Look(ref RechargePerDronePerTick, "rechargePerDronePerTick", 1f);
        Scribe_Values.Look(ref BreakPenalty, "breakPenalty", 1500f);
        Scribe_Values.Look(ref HardeningEnabled, "hardeningEnabled", false);
        Scribe_Values.Look(ref HardeningBillableDamageCap, "hardeningBillableDamageCap", Hediff_DronePersonalShield.HardenedMaxBillableDamagePerHit);
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            float legacyHardeningMaxLoss = HardeningBillableDamageCap;
            Scribe_Values.Look(ref legacyHardeningMaxLoss, "hardeningMaxLossPerHit", HardeningBillableDamageCap);
            HardeningBillableDamageCap = Mathf.Approximately(legacyHardeningMaxLoss, LegacyDefaultHardeningMaxLossPerHit)
                ? Hediff_DronePersonalShield.HardenedMaxBillableDamagePerHit
                : Mathf.Max(0f, legacyHardeningMaxLoss);
        }
        Scribe_Values.Look(ref StrengthPoolMultiplier, "strengthPoolMultiplier", 1f);
        Scribe_Values.Look(ref RechargeSpeedMultiplier, "rechargeSpeedMultiplier", 1f);
        Scribe_Values.Look(ref CurrentStrength, "currentStrength", 0f);
        Scribe_Values.Look(ref MaxStrength, "maxStrength", 0f);
        Scribe_Values.Look(ref lifecycleState, "lifecycleState", JointShieldLifecycleState.Active);
        Scribe_Values.Look(ref lifecycleTicks, "lifecycleTicks", 0);
        Scribe_Values.Look(ref lastEnergySettlementTick, "lastEnergySettlementTick", 0);
        Scribe_Collections.Look(ref assignedDroneIds, "assignedDroneIds", LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            MaxMembers = Mathf.Clamp(MaxMembers, 1, MaxSupporterMembers);
            creatorDroneRef = null;
            supporterDroneRefs.Clear();
            droneRefsDirty = true;
        }
    }

    private void SettleEnergyAndRecharge()
    {
        int now = Find.TickManager?.TicksGame ?? 0;
        if (lastEnergySettlementTick <= 0)
        {
            lastEnergySettlementTick = now;
            return;
        }

        int elapsedTicks = now - lastEnergySettlementTick;
        if (elapsedTicks < EnergySettlementIntervalTicks)
        {
            return;
        }

        lastEnergySettlementTick = now;
        RecalculateMaxStrengthFromMembers();
        if (destroying || assignedDroneIds.Count == 0)
        {
            return;
        }

        for (int i = assignedDroneIds.Count - 1; i >= 0; i--)
        {
            int droneThingId = assignedDroneIds[i];
            if (!JointShieldNodeUtility.TryResolveDrone(parent.Map, droneThingId, out ThingWithComps droneThing)
                || !DroneCarrierUtility.HasPositiveCarrierEnergyForDrone(ResolveOwnerPawnForDrone(droneThing), droneThingId))
            {
                if (droneThingId == CreatorDroneThingId)
                {
                    DestroyNode(broken: false);
                    return;
                }

                RemoveDrone(droneThingId, clearRuntimeState: true);
            }
        }

        if (destroying || CurrentStrength <= 0f || CurrentStrength >= MaxStrength || RechargePerDronePerTick <= 0f)
        {
            return;
        }

        for (int i = assignedDroneIds.Count - 1; i >= 0 && CurrentStrength < MaxStrength; i--)
        {
            int droneThingId = assignedDroneIds[i];
            if (!JointShieldNodeUtility.TryResolveDrone(parent.Map, droneThingId, out ThingWithComps droneThing))
            {
                continue;
            }

            float rechargeStrength = Mathf.Min(
                MaxStrength - CurrentStrength,
                RechargePerDronePerTick * RechargeSpeedMultiplier * elapsedTicks * NonDamageEfficiencyForDrone(droneThing)
            );
            float cost = EnergyCostForStrength(rechargeStrength, droneThing);
            Pawn ownerPawn = ResolveOwnerPawnForDrone(droneThing);
            if (DroneCarrierUtility.TryConsumeCarrierEnergyForDrone(ownerPawn, droneThingId, cost))
            {
                CurrentStrength = Mathf.Min(MaxStrength, CurrentStrength + rechargeStrength);
                continue;
            }

            if (droneThingId == CreatorDroneThingId)
            {
                DestroyNode(broken: false);
                return;
            }

            RemoveDrone(droneThingId, clearRuntimeState: true);
        }
    }

    private void RecalculateMaxStrengthFromMembers()
    {
        float maxStrength = 0f;
        for (int i = 0; i < assignedDroneIds.Count; i++)
        {
            if (JointShieldNodeUtility.TryResolveDrone(parent.Map, assignedDroneIds[i], out ThingWithComps droneThing))
            {
                maxStrength += EffectiveStrengthForDrone(droneThing);
            }
        }

        MaxStrength = Mathf.Max(0f, maxStrength);
        CurrentStrength = Mathf.Min(CurrentStrength, MaxStrength);
    }

    private float EffectiveStrengthForDrone(ThingWithComps drone)
    {
        return StrengthPerDrone * StrengthPoolMultiplier * NonDamageEfficiencyForDrone(drone);
    }

    private float EnergyCostForStrength(float strength, ThingWithComps drone)
    {
        if (strength <= 0f)
        {
            return 0f;
        }

        return strength / (BaseEnergyToStrengthRatio * NonDamageEfficiencyForDrone(drone));
    }

    private float NonDamageEfficiencyForDrone(ThingWithComps drone)
    {
        return Mathf.Max(MinNonDamageEfficiency, drone?.TryGetComp<Comp_DemoDroneRuntime>()?.NonDamageEfficiency ?? 1f);
    }

    private Pawn ResolveOwnerPawnForDrone(ThingWithComps drone)
    {
        Pawn ownerPawn = drone?.TryGetComp<Comp_DemoDroneRuntime>()?.OwnerThing as Pawn;
        if (ownerPawn != null)
        {
            return ownerPawn;
        }

        if (OwnerPawnThingId > 0 && parent?.Map?.listerThings?.AllThings != null)
        {
            for (int i = 0; i < parent.Map.listerThings.AllThings.Count; i++)
            {
                if (parent.Map.listerThings.AllThings[i] is Pawn pawn
                    && pawn.thingIDNumber == OwnerPawnThingId
                    && !pawn.Destroyed)
                {
                    return pawn;
                }
            }
        }

        return null;
    }

    private void ApplyBreakPenaltyEnergyLoss()
    {
        if (assignedDroneIds.Count == 0)
        {
            return;
        }

        if (BreakPenalty <= 0f)
        {
            return;
        }

        float strengthLossPerDrone = BreakPenalty / assignedDroneIds.Count;
        for (int i = 0; i < assignedDroneIds.Count; i++)
        {
            int droneThingId = assignedDroneIds[i];
            if (!JointShieldNodeUtility.TryResolveDrone(parent.Map, droneThingId, out ThingWithComps droneThing))
            {
                continue;
            }

            float cost = EnergyCostForStrength(strengthLossPerDrone, droneThing);
            DroneCarrierUtility.TryConsumeCarrierEnergyForDrone(
                ResolveOwnerPawnForDrone(droneThing),
                droneThingId,
                cost,
                requireFullCost: false
            );
        }
    }

    private void TickShieldHits()
    {
        if (shieldHits.Count == 0)
        {
            return;
        }

        for (int i = shieldHits.Count - 1; i >= 0; i--)
        {
            ShieldHit hit = shieldHits[i];
            hit.AgeTicks++;
            if (hit.AgeTicks >= hit.LifeTicks)
            {
                shieldHits.RemoveAt(i);
            }
            else
            {
                shieldHits[i] = hit;
            }
        }

        PushHitArrays();
    }

    private void RemoveOldestShieldHit()
    {
        int oldestIndex = 0;
        float oldestAge = -1f;
        for (int i = 0; i < shieldHits.Count; i++)
        {
            ShieldHit hit = shieldHits[i];
            float age = hit.LifeTicks > 0 ? hit.AgeTicks / (float)hit.LifeTicks : 1f;
            if (age > oldestAge)
            {
                oldestAge = age;
                oldestIndex = i;
            }
        }

        shieldHits.RemoveAt(oldestIndex);
    }

    private void PushHitArrays()
    {
        hexShieldPropertyBlock ??= new MaterialPropertyBlock();
        for (int i = 0; i < MaxShieldHits; i++)
        {
            hitDirs[i] = Vector4.zero;
            hitData[i] = Vector4.zero;
            hitTangents[i] = Vector4.zero;
        }

        int count = Mathf.Min(shieldHits.Count, MaxShieldHits);
        for (int i = 0; i < count; i++)
        {
            ShieldHit hit = shieldHits[i];
            float remaining = hit.LifeTicks > 0 ? Mathf.Clamp01(1f - hit.AgeTicks / (float)hit.LifeTicks) : 0f;
            float fade = remaining * remaining * (3f - 2f * remaining);
            float strength = Mathf.Max(0f, hit.Strength) * fade;
            hitDirs[i] = new Vector4(hit.Dir.x, hit.Dir.y, hit.Dir.z, strength);
            hitData[i] = new Vector4(hit.RadiusRadians, hit.FeatherRadians, hit.RingWidthRadians, hit.SectorHalfAngleRadians);
            hitTangents[i] = new Vector4(hit.Tangent.x, hit.Tangent.y, hit.Tangent.z, 0f);
        }

        hexShieldPropertyBlock.SetFloat(HitCountId, count);
        hexShieldPropertyBlock.SetVectorArray(HitDirsId, hitDirs);
        hexShieldPropertyBlock.SetVectorArray(HitDataId, hitData);
        hexShieldPropertyBlock.SetVectorArray(HitTangentsId, hitTangents);
        hitArraysInitialized = true;
    }

    private void DrawSupportBeams()
    {
        if (parent.Map == null || assignedDroneIds.Count <= 1)
        {
            return;
        }

        CompProperties_JointShieldNode p = Props;
        float width = Mathf.Max(0f, p?.supportBeamWidth ?? 0.16f);
        float alpha = Mathf.Clamp01(p?.supportBeamAlpha ?? 0.72f);
        float coreAlpha = Mathf.Clamp01(p?.supportBeamCoreAlpha ?? 0.38f);
        float readyDistance = Mathf.Max(0f, p?.supportBeamReadyDistanceCells ?? 0.7f);
        float readyEdgeInset = Mathf.Max(0f, p?.supportBeamReadyEdgeInsetCells ?? 1f);
        float readyDistanceSq = readyDistance * readyDistance;
        if (width <= 0f || (alpha <= 0f && coreAlpha <= 0f))
        {
            return;
        }

        EnsureDroneRefs();
        if (supporterDroneRefs.Count == 0)
        {
            return;
        }

        Vector3 end = parent.DrawPos;
        end.y = AltitudeLayer.MetaOverlays.AltitudeFor() + ShieldNodeAltitudeOffset + 0.012f;
        supportBeamPropertyBlock ??= new MaterialPropertyBlock();
        for (int i = supporterDroneRefs.Count - 1; i >= 0; i--)
        {
            ThingWithComps supportDrone = supporterDroneRefs[i];
            if (supportDrone == null || supportDrone.Destroyed || supportDrone.Map != parent.Map)
            {
                supporterDroneRefs.RemoveAt(i);
                droneRefsDirty = true;
                continue;
            }

            Vector3 start = supportDrone.DrawPos;
            start.y = end.y;
            if (readyDistance > 0f
                && TryGetMemberOrbitPose(supportDrone.thingIDNumber, readyEdgeInset, 1f, out Vector3 anchorPos, out _)
                && (supportDrone.DrawPos - anchorPos).Yto0().sqrMagnitude > readyDistanceSq)
            {
                continue;
            }

            Color droneColor = supportDrone.TryGetComp<Comp_DemoDroneRuntime>()?.Props?.droneColor
                ?? new Color(0.78f, 1f, 0.84f, 1f);
            if (alpha > 0f)
            {
                droneColor.a = alpha;
                GenDraw_MEXY.DrawBeamPlane(start, end, width, droneColor, MaterialLib.droneBeamMaterial, supportBeamPropertyBlock);
            }

            if (coreAlpha > 0f)
            {
                Color coreColor = Color.white;
                coreColor.a = coreAlpha;
                GenDraw_MEXY.DrawBeamPlane(start, end, width * 0.55f, coreColor, MaterialLib.droneBeamMaterial, supportBeamPropertyBlock);
            }
        }
    }

    private void EnsureDroneRefs()
    {
        if (!droneRefsDirty
            && (CreatorDroneThingId <= 0
                || (creatorDroneRef != null && !creatorDroneRef.Destroyed && creatorDroneRef.Map == parent.Map)))
        {
            return;
        }

        creatorDroneRef = null;
        supporterDroneRefs.Clear();
        if (parent.Map == null)
        {
            droneRefsDirty = true;
            return;
        }

        for (int i = 0; i < assignedDroneIds.Count; i++)
        {
            int droneId = assignedDroneIds[i];
            if (!JointShieldNodeUtility.TryResolveDrone(parent.Map, droneId, out ThingWithComps drone))
            {
                continue;
            }

            if (droneId == CreatorDroneThingId)
            {
                creatorDroneRef = drone;
            }
            else
            {
                supporterDroneRefs.Add(drone);
            }
        }

        droneRefsDirty = false;
    }

    public void BeginDismiss()
    {
        if (destroying || lifecycleState == JointShieldLifecycleState.FadingOut)
        {
            return;
        }

        for (int i = assignedDroneIds.Count - 1; i >= 0; i--)
        {
            int droneId = assignedDroneIds[i];
            if (droneId != CreatorDroneThingId)
            {
                RemoveDrone(droneId, clearRuntimeState: true);
            }
        }

        lifecycleState = JointShieldLifecycleState.FadingOut;
        lifecycleTicks = 0;
        shieldHits.Clear();
        PushHitArrays();
    }

    private void BreakNode()
    {
        if (parent.Map != null)
        {
            Defof_MEXY.MEXY_ShieldBreakExpanding?.SpawnAttached(parent, parent.Map, 1f);
            EffecterDefOf.Shield_Break.SpawnAttached(parent, parent.Map, Mathf.Max(1f, Radius / 2f));
            FleckMaker.Static(parent.DrawPos, parent.Map, FleckDefOf.ExplosionFlash, 10f);
        }

        ApplyBreakPenaltyEnergyLoss();
        DestroyNode(broken: true);
    }

    private void DestroyNode(bool broken)
    {
        if (destroying)
        {
            return;
        }

        destroying = true;
        for (int i = 0; i < assignedDroneIds.Count; i++)
        {
            int droneThingId = assignedDroneIds[i];
            if (!JointShieldNodeUtility.TryResolveDrone(parent.Map, droneThingId, out ThingWithComps droneThing))
            {
                continue;
            }

            Comp_DemoDroneRuntime runtime = droneThing.TryGetComp<Comp_DemoDroneRuntime>();
            if (runtime == null)
            {
                continue;
            }

            runtime.ClearCurrentJointShieldNode(NodeId);
            runtime.ClearJointShieldCommand();
            runtime.ForceStopCurrentAction(interrupted: true);
        }

        assignedDroneIds.Clear();
        creatorDroneRef = null;
        supporterDroneRefs.Clear();
        droneRefsDirty = true;
        CurrentStrength = 0f;
        MaxStrength = 0f;
        if (!parent.Destroyed)
        {
            parent.Destroy(DestroyMode.Vanish);
        }
    }

    private bool TryResolveCreator(out ThingWithComps creatorThing, out Comp_DemoDroneRuntime creatorRuntime)
    {
        creatorThing = null;
        creatorRuntime = null;
        EnsureDroneRefs();
        creatorThing = creatorDroneRef;
        if (creatorThing == null || creatorThing.Destroyed || creatorThing.Map != parent.Map)
        {
            return false;
        }

        creatorRuntime = creatorThing.TryGetComp<Comp_DemoDroneRuntime>();
        return creatorRuntime != null;
    }
}

public class CompProperties_JointShieldNode : CompProperties
{
    public float visualRadiusScale = 1f;
    public float orbitRadiusScale = 1f;
    public float supportBeamWidth = 0.16f;
    public float supportBeamAlpha = 0.72f;
    public float supportBeamCoreAlpha = 0.38f;
    public float supportBeamReadyDistanceCells = 0.7f;
    public float supportBeamReadyEdgeInsetCells = 1f;
    public int fadeInTicks = 30;
    public int fadeOutTicks = 30;

    public CompProperties_JointShieldNode()
    {
        compClass = typeof(Comp_JointShieldNode);
    }
}
