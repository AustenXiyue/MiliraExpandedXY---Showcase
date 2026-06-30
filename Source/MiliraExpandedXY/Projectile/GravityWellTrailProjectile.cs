using MiliraExpandedXY.Effects;
using RimWorld;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY;

public interface IDroneGravityTrailBudgetMultiplier
{
    void SetGravityTrailBudgetMultiplier(float multiplier);
}

public class GravityWellTrailProjectile : CustomTrajectory_Projectile, IDroneGravityTrailBudgetMultiplier
{
    private const float MinDistance = 0.01f;

    private GravityWellTrail_Mote trailMote;
    private Vector3 trailStart;
    private float trailDistance = MinDistance;
    private bool trailReleased;
    private Vector3 fixedDirection = Vector3.forward;
    private Vector3 lastScanPos;
    private float penetrationSpent;
    private float qualityFactor = 1f;
    private float gravityTrailBudgetMultiplier = 1f;
    private float qualityAdjustedPenetrationBudget;
    private bool qualityAdjustedPenetrationBudgetCached;
    private bool pierceTerminated;
    private readonly HashSet<IntVec3> passedCells = new();
    private readonly HashSet<IntVec3> checkedHitCells = new();
    private readonly HashSet<int> hitThingIds = new();
    private readonly List<IntVec3> scanCells = new();
    private readonly List<Thing> tmpHitThings = new();
    private readonly List<CompProjectileInterceptor> interceptorCandidates = new();
    private bool interceptorCandidatesCached;
    private static readonly IntVec3[] HitCellOffsets =
    {
        IntVec3.Zero,
        IntVec3.North,
        IntVec3.South,
        IntVec3.East,
        IntVec3.West,
    };

    internal override bool keepTrackingTarget => false;
    internal override bool emitTrail => false;
    public override int DamageAmount
    {
        get
        {
            float pool = Mathf.Max(0f, QualityAdjustedPenetrationBudget - penetrationSpent);
            if (customProjectile?.gravityTrailProgrammedSingleHit == true)
                pool *= Mathf.Max(0f, customProjectile.gravityTrailProgrammedDamagePoolMultiplier);

            return Mathf.Max(1, Mathf.CeilToInt(pool));
        }
    }
    private int TrailDamageAmount => def.projectile.GetDamageAmount(equipment);

    public GravityWellTrailProjectile()
    {
        drawTargetMarker = false;
    }

    public void SetGravityTrailBudgetMultiplier(float multiplier)
    {
        gravityTrailBudgetMultiplier = Mathf.Max(0f, multiplier);
        qualityAdjustedPenetrationBudget = customProjectile.gravityTrailPenetrationBudget * qualityFactor * gravityTrailBudgetMultiplier;
        qualityAdjustedPenetrationBudgetCached = true;
    }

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

        qualityFactor = Mathf.Max(0f, equipment?.GetStatValue(StatDefOf.RangedWeapon_DamageMultiplier) ?? 1f);
        qualityAdjustedPenetrationBudget = customProjectile.gravityTrailPenetrationBudget * qualityFactor * gravityTrailBudgetMultiplier;
        qualityAdjustedPenetrationBudgetCached = true;
        trailStart = (effectiveOrigin ?? origin).Yto0();
        Vector3 targetVector = (destination.Yto0() - trailStart).Yto0();
        fixedDirection =
            targetVector.sqrMagnitude > 0.0001f ? targetVector.normalized : Vector3.forward;

        trailDistance = Mathf.Max(MinDistance, customProjectile.gravityTrailMaxDistance);
        destination = trailStart + fixedDirection * trailDistance;
        float ticksToTravel = trailDistance / def.projectile.SpeedTilesPerTick;
        speedMaxImpactTick = Mathf.Max(1, Mathf.CeilToInt(ticksToTravel));
        ticksToImpact = speedMaxImpactTick;
        lastScanPos = trailStart;
        CacheInterceptorCandidates();

        TryCreateTrailMote();
        UpdateTrailMote();
    }

    protected override void Tick()
    {
        if (pierceTerminated)
            return;

        base.Tick();
        if (Destroyed || pierceTerminated)
            return;

        Vector3 currentPos = effectivePos.Yto0();
        ScanSegment(lastScanPos, currentPos);
        lastScanPos = currentPos;
        UpdateTrailMote();
    }

    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        if (!pierceTerminated)
            ScanSegment(lastScanPos, destination.Yto0());
        TerminatePierce(destination.Yto0());
    }

    protected override void Explode()
    {
        TerminatePierce(effectivePos.Yto0());
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        ReleaseTrail(effectivePos.Yto0());
        base.Destroy(mode);
    }

    private void ScanSegment(Vector3 start, Vector3 end)
    {
        if (Map == null || pierceTerminated)
            return;

        CustomProjectile_ModExtension ext = customProjectile;
        float penetrationBudget = QualityAdjustedPenetrationBudget;
        Vector3 scanEnd = end;
        CompProjectileInterceptor interceptTarget = null;
        Vector3 interceptPos = end;
        if (TryFindInterceptorHit(start, end, out interceptTarget, out interceptPos))
            scanEnd = interceptPos;

        Vector3 segment = (scanEnd - start).Yto0();
        float segmentLengthSq = segment.sqrMagnitude;
        IntVec3 startCell = start.ToIntVec3();
        IntVec3 endCell = scanEnd.ToIntVec3();
        scanCells.Clear();
        checkedHitCells.Clear();
        scanCells.AddRange(GenSight.PointsOnLineOfSight(startCell, endCell));
        if (scanCells.Count == 0)
            scanCells.Add(endCell);

        if (scanCells.Count > 1)
        {
            bool ordered = true;
            float previousDistanceSq = (scanCells[0].ToVector3Shifted() - start).sqrMagnitude;
            for (int i = 1; i < scanCells.Count; i++)
            {
                float distanceSq = (scanCells[i].ToVector3Shifted() - start).sqrMagnitude;
                if (distanceSq + 0.0001f < previousDistanceSq)
                {
                    ordered = false;
                    break;
                }
                previousDistanceSq = distanceSq;
            }

            if (!ordered)
            {
                scanCells.Reverse();
                ordered = true;
                previousDistanceSq = (scanCells[0].ToVector3Shifted() - start).sqrMagnitude;
                for (int i = 1; i < scanCells.Count; i++)
                {
                    float distanceSq = (scanCells[i].ToVector3Shifted() - start).sqrMagnitude;
                    if (distanceSq + 0.0001f < previousDistanceSq)
                    {
                        ordered = false;
                        break;
                    }
                    previousDistanceSq = distanceSq;
                }

                if (!ordered)
                    scanCells.SortBy(c => (c.ToVector3Shifted() - start).sqrMagnitude);
            }
        }

        foreach (IntVec3 cell in scanCells)
        {
            Vector3 cellPos = cell.ToVector3Shifted();
            Vector3 releasePos = cellPos;
            if (segmentLengthSq > 0.0001f)
            {
                float projectedProgress = Mathf.Clamp01(
                    Vector3.Dot((cellPos - start).Yto0(), segment) / segmentLengthSq
                );
                releasePos = start + segment * projectedProgress;
            }

            if (!cell.InBounds(Map))
            {
                TerminatePierce(releasePos);
                return;
            }

            if (passedCells.Add(cell))
            {
                penetrationSpent += ext.gravityTrailCellCost;
                if (CheckBudget(releasePos, penetrationBudget))
                    return;
            }

            bool programmedSingleHit = ext.gravityTrailProgrammedSingleHit;
            Thing programmedIntendedThing = intendedTarget.Thing;
            foreach (IntVec3 offset in HitCellOffsets)
            {
                IntVec3 hitCell = cell + offset;
                if (!checkedHitCells.Add(hitCell) || !hitCell.InBounds(Map))
                    continue;

                tmpHitThings.Clear();
                tmpHitThings.AddRange(hitCell.GetThingList(Map));
                for (int i = 0; i < tmpHitThings.Count; i++)
                {
                    Thing thing = tmpHitThings[i];
                    if (programmedSingleHit && thing != programmedIntendedThing)
                        continue;

                    if (thing == launcher || thing.Destroyed || !hitThingIds.Add(thing.thingIDNumber))
                        continue;

                    if (thing is Pawn pawn)
                    {
                        if (pawn.Dead || pawn.Downed)
                            continue;

                        if (programmedSingleHit)
                        {
                            ApplyProgrammedHit(pawn, releasePos);
                            return;
                        }

                        float bodySize = Mathf.Max(0.01f, pawn.BodySize);
                        DamageRouter.ApplyDamage(
                            pawn,
                            def.projectile.damageDef,
                            TrailDamageAmount * Mathf.Sqrt(bodySize),
                            ArmorPenetration,
                            ArmorPenetration,
                            launcher,
                            equipmentDef
                        );

                        GenerateMiniExplosion(pawn);

                        penetrationSpent += ext.gravityTrailPawnCost * bodySize;
                        if (CheckBudget(releasePos, penetrationBudget))
                            return;
                    }
                    else if (thing is Building building)
                    {
                        if (programmedSingleHit)
                        {
                            ApplyProgrammedHit(building, releasePos);
                            return;
                        }

                        DamageRouter.ApplyDamage(
                            building,
                            def.projectile.damageDef,
                            TrailDamageAmount,
                            ArmorPenetration,
                            ArmorPenetration,
                            launcher,
                            equipmentDef
                        );

                        penetrationSpent += ext.gravityTrailBuildingCost;
                        if (CheckBudget(releasePos, penetrationBudget))
                            return;
                    }
                }
            }
        }

        if (interceptTarget != null && !pierceTerminated)
        {
            Vector3 checkEnd = GetInterceptorCheckEnd(start, interceptPos, end);
            if (interceptTarget.CheckIntercept(this, start, checkEnd))
                TerminatePierce(interceptPos);
        }
    }

    private void ApplyProgrammedHit(Thing thing, Vector3 releasePos)
    {
        DamageDef damageDef = customProjectile.gravityTrailProgrammedDamageDef ?? def.projectile.damageDef;
        float damagePool =
            Mathf.Max(0f, QualityAdjustedPenetrationBudget - penetrationSpent)
            * Mathf.Max(0f, customProjectile.gravityTrailProgrammedDamagePoolMultiplier);

        if (thing is Pawn pawn)
            GenerateMiniExplosion(pawn);

        float programmedDamage = thing is Building && def?.defName == "MEXY_DroneBullet_SkyfallLongSkyArrow"
            ? damagePool * 5f
            : damagePool;

        DamageRouter.ApplyDamage(
            thing,
            damageDef,
            programmedDamage,
            ArmorPenetration,
            ArmorPenetration,
            launcher,
            equipmentDef
        );
        TerminatePierce(releasePos);
    }

    private void GenerateMiniExplosion(Pawn pawn)
    {
        def.projectile.soundExplode?.PlayOneShot(new TargetInfo(pawn.Position, Map));
    }

    private bool CheckBudget(Vector3 releasePos, float penetrationBudget)
    {
        if (penetrationSpent < penetrationBudget)
            return false;

        TerminatePierce(releasePos);
        return true;
    }

    private void CacheInterceptorCandidates()
    {
        interceptorCandidates.Clear();
        interceptorCandidatesCached = true;
        if (customProjectile?.gravityTrailInterceptProjectiles != true || Map == null)
            return;

        Vector3 start = trailStart;
        Vector3 end = destination.Yto0();
        List<Thing> things = Map.listerThings.ThingsInGroup(ThingRequestGroup.ProjectileInterceptor);
        for (int i = 0; i < things.Count; i++)
        {
            if (things[i] is not ThingWithComps thing || thing == launcher || thing.Destroyed)
                continue;

            CompProjectileInterceptor candidate = thing.TryGetComp<CompProjectileInterceptor>();
            if (candidate == null || candidate.parent?.Map != Map || !TryGetInterceptorProgress(candidate, start, end, out _))
                continue;

            interceptorCandidates.Add(candidate);
        }
    }

    private bool TryFindInterceptorHit(
        Vector3 start,
        Vector3 end,
        out CompProjectileInterceptor interceptor,
        out Vector3 hitPos
    )
    {
        interceptor = null;
        hitPos = end;
        if (customProjectile?.gravityTrailInterceptProjectiles != true || Map == null)
            return false;

        if (!interceptorCandidatesCached)
            CacheInterceptorCandidates();

        Vector3 segment = (end - start).Yto0();
        float segmentLengthSq = segment.sqrMagnitude;
        if (segmentLengthSq <= 0.0001f)
            return false;

        float bestProgress = float.MaxValue;
        for (int i = 0; i < interceptorCandidates.Count; i++)
        {
            CompProjectileInterceptor candidate = interceptorCandidates[i];
            Thing parent = candidate.parent;
            if (parent == null || parent == launcher || parent.Destroyed)
                continue;

            if (!CanHitInterceptor(candidate, start, end))
                continue;

            if (
                TryGetInterceptorProgress(candidate, start, end, out float progress)
                && progress < bestProgress
            )
            {
                bestProgress = progress;
                interceptor = candidate;
            }
        }

        if (interceptor == null)
            return false;

        hitPos = start + segment * bestProgress;
        return true;
    }

    private bool CanHitInterceptor(CompProjectileInterceptor interceptor, Vector3 start, Vector3 end)
    {
        if (!interceptor.Active)
            return false;

        CompProperties_ProjectileInterceptor props = interceptor.Props;
        if (!CompProjectileInterceptor.InterceptsProjectile(props, this))
            return false;

        Thing parent = interceptor.parent;
        if (parent?.Map != Map)
            return false;

        if (launcher == null && !props.interceptNonHostileProjectiles)
            return false;

        if (parent.Faction != null)
        {
            if (launcher != null && launcher.Spawned && !launcher.HostileTo(parent.Faction))
                return false;
            if (launcher != null && !launcher.Spawned && launcher.Faction != null && !launcher.Faction.HostileTo(parent.Faction))
                return false;
        }

        Vector3 center = parent.Position.ToVector3Shifted();
        if (!props.interceptOutgoingProjectiles && (center - start.Yto0()).sqrMagnitude <= props.radius * props.radius)
            return false;

        return true;
    }

    private static bool TryGetInterceptorProgress(
        CompProjectileInterceptor interceptor,
        Vector3 start,
        Vector3 end,
        out float progress
    )
    {
        progress = 0f;
        Vector3 center = interceptor.parent.Position.ToVector3Shifted();
        Vector2 start2 = new(start.x, start.z);
        Vector2 end2 = new(end.x, end.z);
        Vector2 center2 = new(center.x, center.z);
        Vector2 direction = end2 - start2;
        Vector2 offset = start2 - center2;
        float a = Vector2.Dot(direction, direction);
        float b = 2f * Vector2.Dot(offset, direction);
        float c = Vector2.Dot(offset, offset) - interceptor.Props.radius * interceptor.Props.radius;
        float discriminant = b * b - 4f * a * c;
        if (a <= 0.0001f || discriminant < 0f)
            return false;

        float sqrt = Mathf.Sqrt(discriminant);
        float t1 = (-b - sqrt) / (2f * a);
        float t2 = (-b + sqrt) / (2f * a);
        bool t1Valid = t1 >= 0f && t1 <= 1f;
        bool t2Valid = t2 >= 0f && t2 <= 1f;
        if (!t1Valid && !t2Valid)
            return false;

        progress = t1Valid ? t1 : t2;
        if (t2Valid)
            progress = Mathf.Min(progress, t2);
        return true;
    }

    private static Vector3 GetInterceptorCheckEnd(Vector3 start, Vector3 interceptPos, Vector3 end)
    {
        Vector3 remaining = (end - interceptPos).Yto0();
        if (remaining.sqrMagnitude > 0.0001f)
            return interceptPos + remaining.normalized * Mathf.Min(0.25f, remaining.magnitude);

        Vector3 segment = (interceptPos - start).Yto0();
        return segment.sqrMagnitude > 0.0001f
            ? interceptPos + segment.normalized * 0.01f
            : interceptPos;
    }

    private void TerminatePierce(Vector3 releasePos)
    {
        if (pierceTerminated)
            return;

        pierceTerminated = true;
        ReleaseTrail(releasePos);
        if (!Destroyed)
            Destroy();
    }

    private void TryCreateTrailMote()
    {
        ThingDef moteDef = customProjectile?.gravityTrailMoteDef;
        if (moteDef == null || Map == null || !trailStart.ToIntVec3().InBounds(Map))
            return;

        trailMote = ThingMaker.MakeThing(moteDef) as GravityWellTrail_Mote;
        if (trailMote == null)
            return;

        trailMote.Initialize(trailStart, effectivePos, customProjectile.gravityTrailWidth);
        GenSpawn.Spawn(trailMote, trailStart.ToIntVec3(), Map);
    }

    private void UpdateTrailMote(Vector3? forcedEnd = null, float? forcedRefraction = null)
    {
        if (trailMote == null || trailMote.Destroyed || trailReleased)
            return;

        Vector3 currentEnd = forcedEnd ?? effectivePos.Yto0();
        float penetrationBudget = QualityAdjustedPenetrationBudget;
        float progress =
            penetrationBudget <= 0f
                ? 1f
                : Mathf.Clamp01(penetrationSpent / penetrationBudget);
        trailMote.UpdateTrail(
            currentEnd,
            forcedRefraction ?? Mathf.Lerp(0f, customProjectile.gravityTrailMinRefraction, progress)
        );
    }

    private float QualityAdjustedPenetrationBudget =>
        qualityAdjustedPenetrationBudgetCached
            ? qualityAdjustedPenetrationBudget
            : customProjectile.gravityTrailPenetrationBudget * qualityFactor * gravityTrailBudgetMultiplier;

    private void ReleaseTrail(Vector3 finalEnd)
    {
        if (trailReleased)
            return;

        trailReleased = true;
        if (trailMote == null || trailMote.Destroyed)
            return;

        trailMote.UpdateTrail(finalEnd, customProjectile.gravityTrailMinRefraction);
        trailMote.Release(
            customProjectile.gravityTrailMinRefraction,
            customProjectile.gravityTrailHoldTicks,
            customProjectile.gravityTrailFadeTicks
        );
        trailMote = null;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref gravityTrailBudgetMultiplier, "gravityTrailBudgetMultiplier", 1f);
    }
}
