using System;
using System.Collections.Generic;
using System.Globalization;
using MiliraExpandedXY;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules;

internal sealed class LongbowHighExplosiveExecuteModule : ExecuteModuleBase
{
    private const string HighExplosiveParamPrefix = "module.longbowHighExplosive.";
    private const string ClusterParamPrefix = "module.longbowCluster.";
    private const string HighExplosiveProjectileDefName = "MEXY_DroneBullet_LongbowHE";
    private const string ClusterProjectileDefName = "MEXY_DroneBullet_LongbowCluster";
    private const int SmartCoverageMinAcceptableHostiles = 3;
    private const int SmartCoverageMinAcceptableScore = 30;
    private const float SmartCoverageFallbackRadiusCells = 50f;
    private const int SmartCoverageMaxFallbackHostiles = 48;
    private const int SmartCoverageMaxFallbackCandidates = 8;
    private const float FireAlignmentToleranceDegrees = 10f;
    private const int PendingAimTimeoutTicks = 45;
    private const int FacingIntentActiveTicks = 30;
    private readonly string paramPrefix;
    private readonly string defaultProjectileDefName;
    private readonly bool clusterMode;
    private ThingDef projectileDef;
    private string projectileDefName;
    private float damageAmountBase = 16f;
    private float armorPenetrationBase = 0.45f;
    private float damageMultiplier = 1f;
    private float armorPenetrationMultiplier = 1f;
    private float explosionRadius = 2.2f;
    private float spreadRadius = 7f;
    private int subExplosionCount = 12;
    private float projectileSpeedMultiplier = 1f;
    private bool identifyFriendliesEnabled = true;
    private bool smartCoverageEnabled = true;
    private int pendingTargetThingId = -1;
    private IntVec3 pendingTargetCell = IntVec3.Invalid;
    private int pendingAimStartTick = -1;

    private readonly struct SmartCoverageScore
    {
        public readonly IntVec3 Cell;
        public readonly int Score;
        public readonly int HostileCount;
        public readonly int FriendlyCount;

        public SmartCoverageScore(IntVec3 cell, int score, int hostileCount, int friendlyCount)
        {
            Cell = cell;
            Score = score;
            HostileCount = hostileCount;
            FriendlyCount = friendlyCount;
        }

        public bool IsAcceptable =>
            HostileCount >= SmartCoverageMinAcceptableHostiles
            && Score >= SmartCoverageMinAcceptableScore;
    }

    private readonly struct FallbackHostile
    {
        public readonly Pawn Pawn;
        public readonly float DistanceSq;

        public FallbackHostile(Pawn pawn, float distanceSq)
        {
            Pawn = pawn;
            DistanceSq = distanceSq;
        }
    }

    public LongbowHighExplosiveExecuteModule()
        : this("LongbowHighExplosive", HighExplosiveParamPrefix, HighExplosiveProjectileDefName, false) { }

    public LongbowHighExplosiveExecuteModule(string id, string paramPrefix, string defaultProjectileDefName, bool clusterMode)
        : base(id)
    {
        this.paramPrefix = paramPrefix;
        this.defaultProjectileDefName = defaultProjectileDefName;
        this.clusterMode = clusterMode;
    }

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        projectileDef = null;
        projectileDefName = defaultProjectileDefName;
        damageAmountBase = 16f;
        armorPenetrationBase = 0.45f;
        damageMultiplier = 1f;
        armorPenetrationMultiplier = 1f;
        explosionRadius = clusterMode ? 1f : 2.2f;
        spreadRadius = 7f;
        subExplosionCount = 12;
        projectileSpeedMultiplier = 1f;
        identifyFriendliesEnabled = true;
        smartCoverageEnabled = true;
        ClearPendingAim();

        if (instance?.Config?.parameters != null)
        {
            for (int i = 0; i < instance.Config.parameters.Count; i++)
            {
                DecisionParamEntry entry = instance.Config.parameters[i];
                string key = entry?.key?.Trim();
                string value = entry?.value?.Trim();
                if (string.IsNullOrWhiteSpace(key)
                    || string.IsNullOrWhiteSpace(value)
                    || !key.StartsWith(paramPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                switch (key.Substring(paramPrefix.Length).ToLowerInvariant())
                {
                    case "projectiledef":
                        projectileDefName = value;
                        break;
                    case "damageamountbase":
                        if (TryParseFloat(value, out float parsedDamage))
                        {
                            damageAmountBase = Mathf.Max(0f, parsedDamage);
                        }
                        break;
                    case "armorpenetrationbase":
                        if (TryParseFloat(value, out float parsedArmorPenetration))
                        {
                            armorPenetrationBase = Mathf.Max(0f, parsedArmorPenetration);
                        }
                        break;
                    case "damagemultiplierpercent":
                        if (TryParseFloat(value, out float parsedDamageMultiplier))
                        {
                            damageMultiplier = Mathf.Clamp(parsedDamageMultiplier, 50f, 200f) / 100f;
                        }
                        break;
                    case "armorpenetrationmultiplierpercent":
                        if (TryParseFloat(value, out float parsedArmorPenetrationMultiplier))
                        {
                            armorPenetrationMultiplier = Mathf.Clamp(parsedArmorPenetrationMultiplier, 50f, 200f) / 100f;
                        }
                        break;
                    case "explosionradius":
                        if (TryParseFloat(value, out float parsedRadius))
                        {
                            explosionRadius = Mathf.Max(0.1f, parsedRadius);
                        }
                        break;
                    case "spreadradius":
                        if (TryParseFloat(value, out float parsedSpreadRadius))
                        {
                            spreadRadius = Mathf.Clamp(parsedSpreadRadius, 1f, 50f);
                        }
                        break;
                    case "subexplosioncount":
                        if (int.TryParse(value, out int parsedSubExplosionCount))
                        {
                            subExplosionCount = Math.Max(1, parsedSubExplosionCount);
                        }
                        break;
                    case "projectilespeed":
                        if (TryParseFloat(value, out float parsedSpeed))
                        {
                            projectileSpeedMultiplier = Mathf.Max(0f, parsedSpeed);
                        }
                        break;
                    case "identifyfriendliesenabled":
                        if (bool.TryParse(value, out bool parsedIdentifyFriendlies))
                        {
                            identifyFriendliesEnabled = parsedIdentifyFriendlies;
                        }
                        break;
                    case "smartcoverageenabled":
                        if (bool.TryParse(value, out bool parsedSmartCoverage))
                        {
                            smartCoverageEnabled = parsedSmartCoverage;
                        }
                        break;
                }
            }
        }

        projectileDef = DefDatabase<ThingDef>.GetNamedSilentFail(projectileDefName)
            ?? DefDatabase<ThingDef>.GetNamedSilentFail(defaultProjectileDefName);
    }

    public override void ResetExecutionState()
    {
        base.ResetExecutionState();
        ClearPendingAim();
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        if (rows == null)
        {
            return;
        }

        string Resolve(string key, string fallback) =>
            context?.ResolveParamValue?.Invoke(key, fallback) ?? fallback;
        float combatEfficiency = Mathf.Max(0f, context?.CombatEfficiency ?? 1f);

        float originalExplosionDamage =
            ResolveFloat(Resolve(paramPrefix + "damageAmountBase", "16"), 16f)
            * ResolveFloat(Resolve(paramPrefix + "damageMultiplierPercent", "100"), 100f)
            / 100f;
        float effectiveExplosionDamage = Mathf.Max(0f, originalExplosionDamage * combatEfficiency);
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_ExplosionDamage_Label".Translate().ToString(),
            value = Mathf.Approximately(effectiveExplosionDamage, originalExplosionDamage)
                ? effectiveExplosionDamage.ToString("0.##", CultureInfo.InvariantCulture)
                : effectiveExplosionDamage.ToString("0.##", CultureInfo.InvariantCulture)
                    + " (" + originalExplosionDamage.ToString("0.##", CultureInfo.InvariantCulture) + ")"
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_ExplosionPenetration_Label".Translate().ToString(),
            value = FormatPercent(
                ResolveFloat(Resolve(paramPrefix + "armorPenetrationBase", "0.45"), 0.45f)
                * ResolveFloat(Resolve(paramPrefix + "armorPenetrationMultiplierPercent", "100"), 100f)
                / 100f
            )
        });
        if (clusterMode)
        {
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditorParameter_SpreadRadius_Label".Translate().ToString(),
                value = Resolve(paramPrefix + "spreadRadius", "7")
            });
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditorParameter_SubExplosionCount_Label".Translate().ToString(),
                value = Resolve(paramPrefix + "subExplosionCount", "12")
            });
        }
        else
        {
            rows.Add(new ExecuteModuleEditorInfoRow
            {
                label = "MEXY_DroneEditorParameter_ExplosionRadius_Label".Translate().ToString(),
                value = Resolve(paramPrefix + "explosionRadius", "2.2")
            });
        }
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_IFF_Label".Translate().ToString(),
            value = (
                ResolveBool(Resolve(paramPrefix + "identifyFriendliesEnabled", bool.TrueString), true)
                    ? "MEXY_DroneEditor_Info_SwitchOn"
                    : "MEXY_DroneEditor_Info_SwitchOff"
            ).Translate().ToString()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_SmartCoverage_Label".Translate().ToString(),
            value = (
                ResolveBool(Resolve(paramPrefix + "smartCoverageEnabled", bool.TrueString), true)
                    ? "MEXY_DroneEditor_Info_SwitchOn"
                    : "MEXY_DroneEditor_Info_SwitchOff"
            ).Translate().ToString()
        });
    }

    public override bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    )
    {
        int nowTick = context?.CurrentTick() ?? Find.TickManager?.TicksGame ?? 0;
        if (target == null
            || pendingTargetThingId >= 0
            && (target.thingIDNumber != pendingTargetThingId
                || nowTick - pendingAimStartTick > PendingAimTimeoutTicks))
        {
            ClearPendingAim();
        }

        if (!CanExecute(context, target, spec) || projectileDef == null)
        {
            return false;
        }

        Map map = context.Map;
        Faction referenceFaction = context.GetReferenceFaction();
        IntVec3 targetCell;
        if (pendingTargetThingId == target.thingIDNumber
            && pendingTargetCell.IsValid
            && pendingTargetCell.InBounds(map))
        {
            targetCell = pendingTargetCell;
        }
        else
        {
            targetCell = target.Position;
            if (smartCoverageEnabled)
            {
                TryFindSmartCoverageCell(map, target.Position, referenceFaction, out targetCell);
            }

            pendingTargetThingId = target.thingIDNumber;
            pendingTargetCell = targetCell;
            pendingAimStartTick = nowTick;
        }

        Vector3 aimWorld = targetCell.ToVector3Shifted();
        context.SetCombatFacingIntentWorldPos(aimWorld, nowTick + FacingIntentActiveTicks, true);
        if (!IsAlignedToAimCell(context, aimWorld, FireAlignmentToleranceDegrees))
        {
            return false;
        }

        IntVec3 spawnCell = context.GetDroneMapSpawnCell();
        Projectile projectile = (Projectile)GenSpawn.Spawn(projectileDef, spawnCell, map);
        float combatEfficiency = Mathf.Max(0f, drone?.TryGetComp<Comp_DemoDroneRuntime>()?.CombatEfficiency ?? 1f);
        float effectiveDamageMultiplier = damageMultiplier * combatEfficiency;
        if (projectile is IDroneProjectileStatOverride statOverrideProjectile)
        {
            statOverrideProjectile.SetStatOverrides(
                damageAmountBase,
                armorPenetrationBase,
                null,
                projectileDef?.projectile?.speed * projectileSpeedMultiplier,
                effectiveDamageMultiplier,
                armorPenetrationMultiplier
            );
        }

        if (projectile is LongbowHighExplosive_Bullet highExplosiveProjectile)
        {
            highExplosiveProjectile.SetExplosionSettings(
                explosionRadius,
                identifyFriendliesEnabled,
                referenceFaction
            );
        }
        else if (projectile is LongbowCluster_Bullet clusterProjectile)
        {
            clusterProjectile.SetClusterSettings(
                spreadRadius,
                subExplosionCount,
                identifyFriendliesEnabled,
                referenceFaction
            );
        }

        Thing launchCaster = caster ?? drone;
        LocalTargetInfo targetInfo = new(targetCell);
        projectile.Launch(
            launchCaster,
            drone.DrawPos,
            targetInfo,
            targetInfo,
            ProjectileHitFlags.NonTargetWorld,
            false
        );
        DroneProjectileUtility.SpawnMuzzleFlash(context, drone, aimWorld, clusterMode ? 1.35f : 1.25f);

        DroneCarrierUtility.ConsumeExecuteModuleEnergy(context, drone, Instance?.Config, spec);
        ArmCooldown();
        ClearPendingAim();
        return true;
    }

    private void ClearPendingAim()
    {
        pendingTargetThingId = -1;
        pendingTargetCell = IntVec3.Invalid;
        pendingAimStartTick = -1;
    }

    private static bool IsAlignedToAimCell(DroneRuntimeContext context, Vector3 aimWorld, float toleranceDegrees)
    {
        if (context?.Movement == null)
        {
            return true;
        }

        Vector3 from = context.Movement.VisualPos;
        from.y = 0f;
        aimWorld.y = 0f;
        Vector3 toAim = aimWorld - from;
        toAim.y = 0f;
        if (toAim.sqrMagnitude < 0.0001f)
        {
            return true;
        }

        float desiredYaw = Quaternion.LookRotation(toAim, Vector3.up).eulerAngles.y;
        float delta = Mathf.Abs(Mathf.DeltaAngle(context.Movement.GetCurrentYaw(), desiredYaw));
        return delta <= toleranceDegrees;
    }

    private bool TryFindSmartCoverageCell(Map map, IntVec3 seedCell, Faction referenceFaction, out IntVec3 result)
    {
        result = seedCell;
        if (map == null || referenceFaction == null || !seedCell.InBounds(map))
        {
            return false;
        }

        if (!TryFindLocalSmartCoverageCell(map, seedCell, referenceFaction, out SmartCoverageScore localBest))
        {
            return false;
        }

        result = localBest.Cell;
        if (localBest.IsAcceptable)
        {
            return true;
        }

        if (TryFindFallbackSmartCoverageCell(map, seedCell, referenceFaction, out SmartCoverageScore fallback))
        {
            result = fallback.Cell;
        }

        return true;
    }

    private bool TryFindLocalSmartCoverageCell(Map map, IntVec3 seedCell, Faction referenceFaction, out SmartCoverageScore best)
    {
        best = default;
        float searchRadius = Mathf.Max(1f, clusterMode ? spreadRadius : explosionRadius);
        bool found = false;
        SmartCoverageScore bestScore = default;
        float bestDistance = float.MaxValue;
        int candidateCount = GenRadial.NumCellsInRadius(searchRadius);
        for (int i = 0; i < candidateCount; i++)
        {
            IntVec3 candidate = seedCell + GenRadial.RadialPattern[i];
            if (!TryScoreSmartCoverageCell(map, candidate, referenceFaction, out SmartCoverageScore score))
            {
                continue;
            }

            float distance = candidate.DistanceToSquared(seedCell);
            if (!found
                || score.Score > bestScore.Score
                || score.Score == bestScore.Score && distance < bestDistance)
            {
                found = true;
                bestScore = score;
                bestDistance = distance;
            }
        }

        best = bestScore;
        return found;
    }

    private bool TryFindFallbackSmartCoverageCell(Map map, IntVec3 seedCell, Faction referenceFaction, out SmartCoverageScore result)
    {
        result = default;
        List<FallbackHostile> hostiles = new(SmartCoverageMaxFallbackHostiles);
        float radiusSq = SmartCoverageFallbackRadiusCells * SmartCoverageFallbackRadiusCells;
        IReadOnlyList<Pawn> allSpawned = map.mapPawns.AllPawnsSpawned;
        for (int i = 0; i < allSpawned.Count; i++)
        {
            Pawn pawn = allSpawned[i];
            if (pawn == null
                || pawn.Destroyed
                || pawn.Dead
                || !pawn.Spawned
                || pawn.Map != map
                || !pawn.HostileTo(referenceFaction))
            {
                continue;
            }

            float distanceSq = pawn.Position.DistanceToSquared(seedCell);
            if (distanceSq > radiusSq)
            {
                continue;
            }

            int insertIndex = hostiles.Count;
            for (int j = 0; j < hostiles.Count; j++)
            {
                if (distanceSq < hostiles[j].DistanceSq)
                {
                    insertIndex = j;
                    break;
                }
            }

            if (insertIndex >= SmartCoverageMaxFallbackHostiles)
            {
                continue;
            }

            hostiles.Insert(insertIndex, new FallbackHostile(pawn, distanceSq));
            if (hostiles.Count > SmartCoverageMaxFallbackHostiles)
            {
                hostiles.RemoveAt(hostiles.Count - 1);
            }
        }

        if (hostiles.Count == 0)
        {
            return false;
        }

        List<SmartCoverageScore> candidates = new(SmartCoverageMaxFallbackCandidates);
        for (int i = 0; i < hostiles.Count && candidates.Count < SmartCoverageMaxFallbackCandidates; i++)
        {
            IntVec3 candidateCell = hostiles[i].Pawn.Position;
            bool alreadyScored = false;
            for (int j = 0; j < candidates.Count; j++)
            {
                if (candidates[j].Cell == candidateCell)
                {
                    alreadyScored = true;
                    break;
                }
            }

            if (alreadyScored
                || !TryScoreSmartCoverageCell(map, candidateCell, referenceFaction, out SmartCoverageScore score)
                || !score.IsAcceptable)
            {
                continue;
            }

            candidates.Add(score);
        }

        if (candidates.Count == 0)
        {
            return false;
        }

        SmartCoverageScore best = candidates[0];
        float bestDistance = best.Cell.DistanceToSquared(seedCell);
        for (int i = 1; i < candidates.Count; i++)
        {
            SmartCoverageScore candidate = candidates[i];
            float distance = candidate.Cell.DistanceToSquared(seedCell);
            if (distance < bestDistance || distance == bestDistance && candidate.Score > best.Score)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        result = best;
        return true;
    }

    private bool TryScoreSmartCoverageCell(Map map, IntVec3 candidate, Faction referenceFaction, out SmartCoverageScore result)
    {
        result = default;
        if (!candidate.InBounds(map) || candidate.Impassable(map))
        {
            return false;
        }

        int hostileCount = 0;
        int friendlyCount = 0;
        int blastCellCount = GenRadial.NumCellsInRadius(clusterMode ? spreadRadius : explosionRadius);
        for (int i = 0; i < blastCellCount; i++)
        {
            IntVec3 blastCell = candidate + GenRadial.RadialPattern[i];
            if (!blastCell.InBounds(map))
            {
                continue;
            }

            List<Thing> things = blastCell.GetThingList(map);
            for (int j = 0; j < things.Count; j++)
            {
                if (things[j] is not Pawn pawn || pawn.Dead || !pawn.Spawned || pawn.Map != map)
                {
                    continue;
                }

                if (pawn.HostileTo(referenceFaction))
                {
                    hostileCount++;
                }
                else
                {
                    friendlyCount++;
                }
            }
        }

        result = new SmartCoverageScore(candidate, hostileCount * 10 - friendlyCount * 12, hostileCount, friendlyCount);
        return true;
    }

    private static bool TryParseFloat(string raw, out float value)
    {
        if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        return float.TryParse(raw, out value);
    }

    private static float ResolveFloat(string raw, float fallback) =>
        TryParseFloat(raw, out float parsed) ? Mathf.Max(0f, parsed) : fallback;

    private static bool ResolveBool(string raw, bool fallback) =>
        bool.TryParse(raw, out bool parsed) ? parsed : fallback;

    private static string FormatPercent(float value) =>
        (value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
}
