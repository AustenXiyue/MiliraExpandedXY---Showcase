using AncotLibrary;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY;

public class SolarisExplosion_CompAbilityEffect : CompAbilityEffect
{
    CompProperties_SolarisExplosion_CompAbilityEffect Props_Comp => (CompProperties_SolarisExplosion_CompAbilityEffect)props;
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
        Thing TargetThing = target.Thing;
        Pawn caster = parent.pawn;
        Defof_MEXY.MEXY_AetheriumJudicate.PlayOneShotOnCamera();
        List<Thing> ignoreList = MEXY_Utilities
            .GetMapPawns(
                caster.Map,
                caster.Faction,
                includeSameFaction: true,
                includeAlly: true,
                includeHostile: false,
                includeNeutral: false
            )
            .Cast<Thing>()
            .ToList();
        ignoreList.Add(caster);

        SolarisExplosionWarmup_Mote warmupMote =
            MEXY_Utilities.ForceMakeStaticMote(
                target.CenterVector3,
                caster.Map,
                Defof_MEXY.MEXY_Mote_SolarisExplosionWarmup,
                1f,
                makeOffscreen: true
            ) as SolarisExplosionWarmup_Mote;
        warmupMote?.Initialize(
            target.CenterVector3,
            TargetThing,
            caster.Map,
            Props_Comp.explosionRadius,
            caster,
            (int)Props_Comp.damageAmount,
            Props_Comp.armorPenetration,
            ignoreList,
            Props_Comp.explosionTicksRange,
            Props_Comp.aimingMoteMaxScale,
            Props_Comp.warmupMoteInitialStrength,
            Props_Comp.warmupMoteContractStartStrength,
            Props_Comp.warmupMoteFlareStrength,
            Props_Comp.warmupMoteInitialHoleSize,
            Props_Comp.warmupMoteFlareHoleSize
        );
        //add Defof_MEXY.MEXY_NeuroOverload to caster
        if (
            Props_Comp.applyNeuroOverload
            && caster != null
            && caster.health != null
            && caster.health.hediffSet != null
        )
        {
            Hediff hediff = HediffMaker.MakeHediff(Defof_MEXY.MEXY_NeuroOverload, caster);
            hediff.Severity = Defof_MEXY.MEXY_NeuroOverload.maxSeverity;
            caster.health.AddHediff(hediff);
        }
    }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        GenDraw.DrawRadiusRing(target.Cell, 36f, Color.yellow);
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }
}

[StaticConstructorOnStartup]
public class SolarisExplosionWarmup_Mote : Mote
{
    private const int InitialEffectTick = 1;
    private const int ContractStartTick = 250;
    private const int FlareTick = 260;
    private const int ExplosionTick = 261;
    private const int DiffractionRingFadeTicks = 60;
    private const int PullIntervalTicks = 15;
    private const float PeriodicPullDistance = 0f;
    private const float ContractPullDistance = 20f;
    private const float DiffractionRingScale = 125;
    private static readonly Material DiffractionRingMaterial = MaterialPool.MatFrom(
        "MiliraExpandedXY/Effect/Dots/WhiteBackDotRing",
        ShaderDatabase.MoteGlow,
        MapMaterialRenderQueues.OrbitalBeam
    );

    private readonly MaterialPropertyBlock propertyBlock = new();
    private readonly MaterialPropertyBlock diffractionRingPropertyBlock = new();
    private Vector3 targetPosition;
    private Thing targetThing;
    private Map targetMap;
    private Thing instigator;
    private List<Thing> ignoredThings;
    private float radius;
    private int damageAmount;
    private float armorPenetration;
    private float explosionTicksRange;
    private float maxScale = 50f;
    private int ticksAlive;
    private bool initialized;
    private bool initialEffectsSpawned;
    private bool flareSpawned;
    private bool explosionTriggered;
    private bool contractPullApplied;
    private int lastPeriodicPullTick = -999999;
    private float initialStrength = -0.2f;
    private float contractStartStrength = -0.45f;
    private float flareStrength = -1f;
    private float initialHoleSize = 0.01f;
    private float flareHoleSize = 0.33f;
    private float currentStrength = -0.2f;
    private float currentHoleSize = 0.01f;
    private float currentScale = 1f;

    protected override bool EndOfLife =>
        ticksAlive >= ExplosionTick + Mathf.CeilToInt(explosionTicksRange) + DiffractionRingFadeTicks
        || base.EndOfLife;

    public void Initialize(
        Vector3 targetPosition,
        Thing targetThing,
        Map targetMap,
        float radius,
        Thing instigator,
        int damageAmount,
        float armorPenetration,
        List<Thing> ignoredThings,
        float explosionTicksRange,
        float maxScale,
        float initialStrength,
        float contractStartStrength,
        float flareStrength,
        float initialHoleSize,
        float flareHoleSize
    )
    {
        this.targetPosition = targetPosition;
        this.targetThing = targetThing;
        this.targetMap = targetMap;
        this.radius = radius;
        this.instigator = instigator;
        this.damageAmount = damageAmount;
        this.armorPenetration = armorPenetration;
        this.ignoredThings = ignoredThings;
        this.explosionTicksRange = explosionTicksRange;
        this.maxScale = Mathf.Max(1f, maxScale);
        this.initialStrength = initialStrength;
        this.contractStartStrength = contractStartStrength;
        this.flareStrength = flareStrength;
        this.initialHoleSize = Mathf.Max(0f, initialHoleSize);
        this.flareHoleSize = Mathf.Max(0f, flareHoleSize);
        currentStrength = initialStrength;
        currentHoleSize = this.initialHoleSize;
        currentScale = 1f;
        Scale = currentScale;
        initialized = true;
    }

    protected override void Tick()
    {
        if (!initialized || targetMap == null)
        {
            Destroy(DestroyMode.Vanish);
            return;
        }

        ticksAlive++;
        exactPosition = targetPosition;

        if (!initialEffectsSpawned && ticksAlive >= InitialEffectTick)
        {
            initialEffectsSpawned = true;
            FleckUtilities.SpawnFleck(
                Defof_MEXY.MEXY_Mote_PowerBeam,
                targetPosition,
                targetMap,
                rotation: Rand.Range(0f, 360f),
                rotationRate: Rand.Range(-10f, 10f),
                scale: 50f
            );
            FleckUtilities.SpawnFleck(
                Defof_MEXY.MEXY_Fleck_TargetCircle,
                targetPosition,
                targetMap,
                rotation: Rand.Range(0f, 1f),
                scale: 20f
            );
            FleckUtilities.SpawnFleck(
                Defof_MEXY.MEXY_Mote_InnerRuneRing,
                targetPosition,
                targetMap,
                rotation: Rand.Range(0f, 1f),
                scale: 10f
            );
            FleckUtilities.SpawnFleck(
                Defof_MEXY.MEXY_VoidNodeCollapseContractRingSlow,
                targetPosition,
                targetMap,
                scale: 10f
            );
            ApplySolarisPull(PeriodicPullDistance);
            lastPeriodicPullTick = ticksAlive;
        }

        if (initialEffectsSpawned && !explosionTriggered)
        {
            if (ticksAlive < ContractStartTick && ticksAlive - lastPeriodicPullTick >= PullIntervalTicks)
            {
                ApplySolarisPull(PeriodicPullDistance);
                lastPeriodicPullTick = ticksAlive;
            }

            if (!contractPullApplied && ticksAlive >= ContractStartTick - 3f)
            {
                contractPullApplied = true;
                ApplySolarisPull(ContractPullDistance);
            }
        }

        if (ticksAlive < ContractStartTick)
        {
            float progress = Mathf.Clamp01(
                (ticksAlive - InitialEffectTick) / (float)(ContractStartTick - InitialEffectTick)
            );
            currentScale = Mathf.Lerp(1f, maxScale, progress);
            Scale = currentScale;
            currentStrength = Mathf.Lerp(initialStrength, contractStartStrength, progress);
            currentHoleSize = initialHoleSize;
        }
        else
        {
            float progress = Mathf.Clamp01(
                (ticksAlive - ContractStartTick) / (float)(FlareTick - ContractStartTick)
            );
            currentScale = Mathf.Lerp(maxScale, maxScale * 0.1f, progress);
            Scale = currentScale;
            currentStrength = Mathf.Lerp(contractStartStrength, flareStrength, progress);
            currentHoleSize = Mathf.Lerp(initialHoleSize, flareHoleSize, progress);
        }

        if (!flareSpawned && ticksAlive >= FlareTick)
        {
            flareSpawned = true;
            FleckUtilities.SpawnFleck(
                Defof_MEXY.MEXY_DisruptorFlareGlow,
                targetPosition,
                targetMap,
                scale: 7.5f
            );
            Defof_MEXY.MEXY_AetheriumJudicateAfterExplosion.PlayOneShot(
                new TargetInfo(targetPosition.ToIntVec3(), targetMap)
            );
        }

        if (!explosionTriggered && ticksAlive >= ExplosionTick)
        {
            explosionTriggered = true;
            MEXY_Utilities.DetonationExplosionAttachedMote(
                targetPosition,
                targetThing,
                targetMap,
                0f,
                radius,
                Defof_MEXY.MEXY_Heliolysis_LongFleck,
                instigator,
                damageAmount,
                armorPenetration,
                Defof_MEXY.Explosion_GiantBomb,
                null,
                0f,
                true,
                true,
                ignoredThings,
                true,
                explosionTicksRange,
                attachToTarget: false,
                3f
            );
        }

        if (
            explosionTriggered
            && ticksAlive >= ExplosionTick + Mathf.CeilToInt(explosionTicksRange) + DiffractionRingFadeTicks
        )
        {
            Destroy(DestroyMode.Vanish);
            return;
        }

        base.Tick();
    }

    private void ApplySolarisPull(float pullDistance)
    {
        if (targetMap?.mapPawns == null || instigator == null)
            return;

        IntVec3 centerCell = targetPosition.ToIntVec3();
        foreach (Pawn pawn in targetMap.mapPawns.AllPawnsSpawned)
        {
            if (
                pawn == null
                || pawn.Dead
                || pawn.Downed
                || !pawn.Spawned
                || pawn.Map != targetMap
                || pawn.health == null
                || !pawn.HostileTo(instigator)
                || pawn.Position.DistanceTo(centerCell) > radius
            )
            {
                continue;
            }

            if (pawn.health.hediffSet.GetFirstHediffOfDef(Defof_MEXY.MEXY_BladeII_PreventMove) == null)
            {
                pawn.health.AddHediff(Defof_MEXY.MEXY_BladeII_PreventMove);
            }

            if (!pawn.InMentalState)
            {
                pawn.mindState?.mentalStateHandler?.TryStartMentalState(
                    MentalStateDefOf.PanicFlee,
                    forceWake: true
                );
            }

            ForceMovementUtility.ApplyGravitationalForce(
                centerCell,
                pawn,
                pullDistance,
                null,
                ignoreResistance: true
            );
        }
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (!initialized)
            return;

        drawLoc.y = AltitudeLayer.MetaOverlays.AltitudeFor();
        if (initialEffectsSpawned)
        {
            int fadeStartTick = ExplosionTick + Mathf.CeilToInt(explosionTicksRange);
            float ringAlpha =
                ticksAlive <= fadeStartTick
                    ? 1f
                    : 1f
                        - Mathf.Clamp01(
                            (ticksAlive - fadeStartTick) / (float)DiffractionRingFadeTicks
                        );
            diffractionRingPropertyBlock.SetColor(
                ShaderPropertyIDs.Color,
                new Color(1f, 1f, 0.65f, ringAlpha)
            );
            Matrix4x4 ringMatrix = Matrix4x4.TRS(
                drawLoc,
                Quaternion.Euler(0f, exactRotation, 0f),
                Vector3.one * DiffractionRingScale
            );
            Graphics.DrawMesh(
                MeshPool.plane10,
                ringMatrix,
                DiffractionRingMaterial,
                0,
                null,
                0,
                diffractionRingPropertyBlock
            );
        }

        if (!explosionTriggered)
        {
            Mesh mesh = MeshPool.GridPlane(Graphic.drawSize);
            Matrix4x4 matrix = Matrix4x4.TRS(
                drawLoc,
                Quaternion.Euler(0f, exactRotation, 0f),
                new Vector3(currentScale, 1f, currentScale)
            );
            propertyBlock.SetFloat("_Strength", currentStrength);
            propertyBlock.SetFloat("_HoleSize", currentHoleSize);
            Graphics.DrawMesh(mesh, matrix, Graphic.MatSingleFor(this), 0, null, 0, propertyBlock);
        }
    }
}

public class CompProperties_SolarisExplosion_CompAbilityEffect : CompProperties_AbilityEffect
{
    public float explosionTicksRange = 120f;
    public float damageAmount = 1000;
    public float armorPenetration = 10f;
    public float explosionRadius = 36f;
    public float aimingMoteMaxScale = 60f;
    public bool applyNeuroOverload = true;
    public float warmupMoteInitialStrength = -0.2f;
    public float warmupMoteContractStartStrength = -0.45f;
    public float warmupMoteFlareStrength = -1f;
    public float warmupMoteInitialHoleSize = 0.01f;
    public float warmupMoteFlareHoleSize = 0.1f;
    public CompProperties_SolarisExplosion_CompAbilityEffect()
    {
        compClass = typeof(SolarisExplosion_CompAbilityEffect);
    }
}
