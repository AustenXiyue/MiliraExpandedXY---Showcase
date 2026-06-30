using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class CustomProjectile_ModExtension : DefModExtension
{
    public int maxExpectedLifeTicks = 0;
    public bool useSpeed = false;
    public bool scaleDrawSizeWithDamageMultiplier = true;
    public bool scaleSpeedWithArmorPenetrationMultiplier = true;

    public bool useRandomTimeOffset = true;
    public bool useRandomTargetOffset = true;

    public int randomTimeOffsetRange = 25;
    public float randomTargetOffsetRange = 7.1f;

    public float vertexLocationPercentage = 0.5f;

    public float vertexHeight = 0;

    public string weaponMatPath = string.Empty;
    public bool weaponShaderGlow = false;
    public Color weaponMatColor = Color.white;

    public int multiExplodeCount = 0;
    public int multiExplodeInterval = 0;
    public float multiExplodeRangeDecay = 0f;
    public float multiExplodeRangeDecayPercent = 0f;
    public float multiExplodeDamageDecay = 0f;
    public float multiExplodeDamageDecayPercent = 0f;

    public List<TrackFleckInfo> trackFleckInfos;

    public EffecterDef landingEffecterDef;

    public ThingDef gravityTrailMoteDef;
    public float gravityTrailWidth = 1f;
    public int gravityTrailHoldTicks = 30;
    public int gravityTrailFadeTicks = 45;
    public float gravityTrailMinRefraction = -0.5f;
    public float gravityTrailPenetrationBudget = 100f;
    public float gravityTrailCellCost = 1f;
    public float gravityTrailPawnCost = 20f;
    public float gravityTrailBuildingCost = 35f;
    public float gravityTrailMiniExplosionRadius = 0.5f;
    public int gravityTrailMiniExplosionDamage = 3;
    public float gravityTrailMiniExplosionArmorPenetration = 0f;
    public float gravityTrailMaxDistance = 150f;
    public bool gravityTrailInterceptProjectiles = false;
    public bool gravityTrailProgrammedSingleHit = false;
    public float gravityTrailProgrammedDamagePoolMultiplier = 2f;
    public DamageDef gravityTrailProgrammedDamageDef;

}

    public class TrackFleckInfo
    {
        public FleckDef fleckDef;
        public float width = 1f;
        public Color color = Color.white;
        public float phase = 0f;
        public float amplitude = 0f;
        public float frequency = 0f;
        public bool useLine = false;
        public bool backVector = true;
        public bool useCosine = true;
        public int ticksPerFleck = 1;

        public bool Enabled => fleckDef != null;
    }
