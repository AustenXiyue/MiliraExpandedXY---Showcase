using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Demo;

public static class DroneProjectileUtility
{
    private const string DefaultProjectileDefName = "MEXY_Bullet_AnniStorm";
    private const string MuzzleFlashGoldFleckDefName = "MEXY_DroneFireMuzzle_Gold";
    private const string MuzzleFlashRedFleckDefName = "MEXY_DroneFireMuzzle_Red";
    private const string MuzzleFlashBlueFleckDefName = "MEXY_DroneFireMuzzle_Blue";
    private static readonly List<IntVec3> TempShootLinePoints = new();
    private static readonly Dictionary<string, FleckDef> MuzzleFlashFleckDefs = new(StringComparer.Ordinal);

    public static bool TryLaunchAtTarget(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Thing target,
        ThingDef projectileDef,
        SimpleShotProfile simpleProfile,
        bool requireAlignedToTargetBeforeFire,
        float fireAlignmentToleranceDegrees,
        Action<Projectile> configureProjectile = null
    )
    {
        return TryLaunchAtTarget(
            context,
            drone,
            caster,
            target,
            projectileDef,
            simpleProfile,
            requireAlignedToTargetBeforeFire,
            fireAlignmentToleranceDegrees,
            out _,
            configureProjectile
        );
    }

    public static bool TryLaunchAtTarget(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Thing target,
        ThingDef projectileDef,
        SimpleShotProfile simpleProfile,
        bool requireAlignedToTargetBeforeFire,
        float fireAlignmentToleranceDegrees,
        out ShotLaunchResult launchResult,
        Action<Projectile> configureProjectile = null
    )
    {
        launchResult = default;
        if (context == null || drone == null || drone.Destroyed || !drone.Spawned || drone.Map == null)
        {
            return false;
        }

        if (!context.IsThingAttackable(target))
        {
            return false;
        }

        projectileDef ??= ResolveProjectileDef(DefaultProjectileDefName);
        if (projectileDef == null)
        {
            return false;
        }

        if (requireAlignedToTargetBeforeFire
            && !IsHorizontalYawWithinToleranceToTarget(context, target, fireAlignmentToleranceDegrees))
        {
            return false;
        }

        IntVec3 spawnCell = context.GetDroneMapSpawnCell();
        Projectile projectile = (Projectile)GenSpawn.Spawn(projectileDef, spawnCell, drone.Map);
        configureProjectile?.Invoke(projectile);
        Thing launchCaster = caster ?? drone;
        LocalTargetInfo intendedTarget = new(target);
        if (simpleProfile != null)
        {
            launchResult = new ShotLaunchResult(LaunchSimpleLike(context, projectile, launchCaster, target, intendedTarget, spawnCell, simpleProfile));
            SpawnMuzzleFlash(context, drone, target.DrawPos);
            return true;
        }

        projectile.Launch(launchCaster, drone.DrawPos, intendedTarget, intendedTarget, ProjectileHitFlags.IntendedTarget);
        SpawnMuzzleFlash(context, drone, target.DrawPos);
        launchResult = new ShotLaunchResult(true);
        return true;
    }

    public readonly struct ShotLaunchResult
    {
        public ShotLaunchResult(bool directHitExpected)
        {
            DirectHitExpected = directHitExpected;
        }

        public bool DirectHitExpected { get; }
    }

    public sealed class SimpleShotProfile
    {
        public bool canMiss = true;
        public float baseHitChance = 0.65f;
        public float forcedMissRadius = 0f;
        public bool forcedMissEvenDispersal;
        public bool canHitNonTargetPawns = false;
        public bool preventFriendlyFire;
    }

    public static float ApplyDiminishingHitChanceMultiplier(float baseHitChance, float multiplier)
    {
        baseHitChance = Mathf.Clamp01(baseHitChance);
        if (multiplier <= 1f)
        {
            return Mathf.Clamp01(baseHitChance * Mathf.Max(0f, multiplier));
        }

        float boost = Mathf.Clamp01((float)DiminishingUtility.Compute(multiplier, 1.0, 1.0, 1.15) - 1f);
        return Mathf.Clamp(baseHitChance + (1f - baseHitChance) * boost, 0f, 0.9999f);
    }

    private static ThingDef ResolveProjectileDef(string defName)
    {
        return string.IsNullOrWhiteSpace(defName) ? null : DefDatabase<ThingDef>.GetNamedSilentFail(defName.Trim());
    }

    public static void SpawnMuzzleFlash(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Vector3 targetWorld,
        float scale = 1f
    )
    {
        Map map = context?.Map ?? drone?.Map;
        if (map == null || drone == null)
        {
            return;
        }

        Comp_DemoDroneRuntime runtime = drone.TryGetComp<Comp_DemoDroneRuntime>();
        CompProperties_DemoDroneRuntime props = runtime?.Props;
        string fleckDefName = MuzzleFlashGoldFleckDefName;
        string jetTexPath = props?.jetFlameTexPath;
        if (!string.IsNullOrWhiteSpace(jetTexPath))
        {
            if (jetTexPath.IndexOf("blue", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fleckDefName = MuzzleFlashBlueFleckDefName;
            }
            else if (jetTexPath.IndexOf("red", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fleckDefName = MuzzleFlashRedFleckDefName;
            }
        }

        if (!MuzzleFlashFleckDefs.TryGetValue(fleckDefName, out FleckDef fleckDef))
        {
            fleckDef = DefDatabase<FleckDef>.GetNamedSilentFail(fleckDefName);
            MuzzleFlashFleckDefs[fleckDefName] = fleckDef;
        }

        if (fleckDef == null)
        {
            return;
        }

        Vector3 origin = drone.DrawPos;
        origin.y = 0f;
        targetWorld.y = 0f;
        Vector3 toTarget = targetWorld - origin;
        float rotation = toTarget.sqrMagnitude > 0.0001f
            ? toTarget.AngleFlat()
            : context?.Movement?.GetCurrentYaw() ?? 0f;
        float bodyYaw = context?.Movement?.GetCurrentYaw() ?? rotation;
        Vector2 bodyDrawSize = drone.Graphic?.drawSize ?? Vector2.one;
        float refSize = Mathf.Max(0.01f, props?.muzzleBodyReferenceSize ?? 1.35f);
        float scaleX = bodyDrawSize.x / refSize;
        float scaleZ = bodyDrawSize.y / refSize;
        Vector3 pivotScale = new(scaleX, 1f, scaleZ);
        Vector3 localOffset = props?.muzzlePivot ?? new Vector3(0f, 0f, 0.45f);
        Vector2 pivotTextureSize = props?.muzzlePivotTextureSize ?? Vector2.zero;
        if (pivotTextureSize.x <= 0f || pivotTextureSize.y <= 0f)
        {
            pivotTextureSize = props?.jetPivotTextureSize ?? Vector2.zero;
        }

        Vector2 pixelPosition = props?.muzzlePixelPosition ?? new Vector2(-1f, -1f);
        if (pivotTextureSize.x > 0f && pivotTextureSize.y > 0f && (pixelPosition.x != -1f || pixelPosition.y != -1f))
        {
            localOffset = new Vector3(
                (pixelPosition.x - pivotTextureSize.x * 0.5f) / pivotTextureSize.x * refSize,
                0f,
                (pivotTextureSize.y * 0.5f - pixelPosition.y) / pivotTextureSize.y * refSize
            );
        }

        Vector3 muzzlePos = origin + Quaternion.Euler(0f, bodyYaw, 0f) * Vector3.Scale(localOffset, pivotScale);
        Vector2 flashScaleMultiplier = props?.muzzleFlashScaleMultiplier ?? new Vector2(0.8f, 0.8f);
        float fleckWidth = Mathf.Max(0.01f, scale * Mathf.Max(0f, flashScaleMultiplier.x));
        float fleckHeight = Mathf.Max(0.01f, scale * Mathf.Max(0f, flashScaleMultiplier.y));
        Vector2 flashTextureSize = props?.muzzleFlashTextureSize ?? new Vector2(256f, 256f);
        Vector2 flashPivot = props?.muzzleFlashPivotPixelPosition ?? new Vector2(128f, 213f);
        if (flashTextureSize.x > 0f && flashTextureSize.y > 0f)
        {
            Vector3 pivotLocalOffset = new(
                (flashPivot.x / flashTextureSize.x - 0.5f) * fleckWidth,
                0f,
                (0.5f - flashPivot.y / flashTextureSize.y) * fleckHeight
            );
            muzzlePos -= Quaternion.Euler(0f, rotation, 0f) * pivotLocalOffset;
        }

        muzzlePos.y = AltitudeLayer.MoteOverhead.AltitudeFor();

        Color color = Color.white;
        color.a = Mathf.Clamp01(props?.muzzleFlashAlpha ?? 0.8f);
        FleckUtilities.SpawnFleck(
            fleckDef,
            muzzlePos,
            map,
            rotation: rotation,
            colorOverride: color,
            exactScale: new Vector3(fleckWidth, 1f, fleckHeight)
        );
    }

    private static bool LaunchSimpleLike(
        DroneRuntimeContext context,
        Projectile projectile,
        Thing launchCaster,
        Thing target,
        LocalTargetInfo intendedTarget,
        IntVec3 spawnCell,
        SimpleShotProfile profile
    )
    {
        Map map = context.Map;
        Vector3 drawPos = context.DroneThing.DrawPos;
        ShootLine shootLine = new(spawnCell, target.Position);
        Thing randomCoverToMissInto = GetRandomCoverToMissInto(target, spawnCell, map);
        ThingDef targetCoverDef = randomCoverToMissInto?.def;

        if (profile.canMiss && !Rand.Chance(ComputeSimpleHitChance(profile)))
        {
            if (profile.forcedMissRadius > 0.5f)
            {
                float adjustedForcedMiss = VerbUtility.CalculateAdjustedForcedMiss(profile.forcedMissRadius, target.Position - spawnCell);
                if (adjustedForcedMiss > 0.5f)
                {
                    IntVec3 forcedMissTarget = GetForcedMissTarget(target.Position, spawnCell, adjustedForcedMiss, profile.forcedMissEvenDispersal);
                    if (forcedMissTarget != target.Position)
                    {
                        ProjectileHitFlags forcedMissFlags = ProjectileHitFlags.NonTargetWorld;
                        if (Rand.Chance(0.5f))
                        {
                            forcedMissFlags = ProjectileHitFlags.All;
                        }

                        if (!profile.canHitNonTargetPawns)
                        {
                            forcedMissFlags &= ~ProjectileHitFlags.NonTargetPawns;
                        }

                        projectile.Launch(launchCaster, drawPos, forcedMissTarget, intendedTarget, forcedMissFlags, profile.preventFriendlyFire);
                        return false;
                    }
                }
            }

            bool flyOverhead = projectile.def.projectile?.flyOverhead ?? false;
            shootLine.ChangeDestToMissWild(Mathf.Max(0.0201f, profile.baseHitChance), flyOverhead, map);
            ProjectileHitFlags missFlags = ProjectileHitFlags.NonTargetWorld;
            if (Rand.Chance(0.5f) && profile.canHitNonTargetPawns)
            {
                missFlags |= ProjectileHitFlags.NonTargetPawns;
            }

            projectile.Launch(launchCaster, drawPos, shootLine.Dest, intendedTarget, missFlags, profile.preventFriendlyFire, null, targetCoverDef);
            return false;
        }

        ProjectileHitFlags directHitFlags = ProjectileHitFlags.IntendedTarget;
        if (profile.canHitNonTargetPawns)
        {
            directHitFlags |= ProjectileHitFlags.NonTargetPawns;
        }

        if (target.def.Fillage == FillCategory.Full)
        {
            directHitFlags |= ProjectileHitFlags.NonTargetWorld;
        }

        projectile.Launch(launchCaster, drawPos, intendedTarget, intendedTarget, directHitFlags, profile.preventFriendlyFire, null, targetCoverDef);
        return true;
    }

    public static float ComputeSimpleHitChance(SimpleShotProfile profile)
    {
        if (profile == null || !profile.canMiss)
        {
            return 1f;
        }

        return Mathf.Clamp01(profile.baseHitChance);
    }

    private static IntVec3 GetForcedMissTarget(IntVec3 targetCell, IntVec3 sourceCell, float forcedMissRadius, bool forcedMissEvenDispersal)
    {
        if (forcedMissEvenDispersal)
        {
            TempShootLinePoints.Clear();
            for (int i = 0; i < GenRadial.NumCellsInRadius(forcedMissRadius); i++)
            {
                IntVec3 candidate = targetCell + GenRadial.RadialPattern[i];
                if (candidate.IsValid)
                {
                    TempShootLinePoints.Add(candidate);
                }
            }

            TempShootLinePoints.Sort((a, b) => b.DistanceToSquared(sourceCell).CompareTo(a.DistanceToSquared(sourceCell)));
            if (TempShootLinePoints.Count > 0)
            {
                IntVec3 result = TempShootLinePoints[TempShootLinePoints.Count - 1];
                TempShootLinePoints.Clear();
                return result;
            }
        }

        int maxExclusive = GenRadial.NumCellsInRadius(forcedMissRadius);
        int index = Rand.Range(0, maxExclusive);
        return targetCell + GenRadial.RadialPattern[index];
    }

    private static Thing GetRandomCoverToMissInto(Thing target, IntVec3 sourceCell, Map map)
    {
        List<CoverInfo> covers = CoverUtility.CalculateCoverGiverSet(new LocalTargetInfo(target), sourceCell, map);
        if (covers != null && covers.TryRandomElementByWeight(c => c.BlockChance, out CoverInfo result))
        {
            return result.Thing;
        }

        return null;
    }

    private static bool IsHorizontalYawWithinToleranceToTarget(
        DroneRuntimeContext context,
        Thing target,
        float toleranceDegrees
    )
    {
        if (context == null || target == null)
        {
            return false;
        }

        Vector3 toTarget = target.DrawPos - context.Movement.VisualPos;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.0001f)
        {
            return true;
        }

        float bearingDeg = Quaternion.LookRotation(toTarget, Vector3.up).eulerAngles.y;
        float delta = Math.Abs(Mathf.DeltaAngle(context.Movement.GetCurrentYaw(), bearingDeg));
        return delta <= Math.Max(0f, toleranceDegrees);
    }
}
