using System.Collections.Generic;
using System.Linq;
using Milira;
using MiliraExpandedXY.Effects;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities
{
    [StaticConstructorOnStartup]
    public class LanceVolly_LuxPlume_PawnFlyer : MEXYSkill_PawnFlyer
    {
        private TargetMarker targetMarker;

        private struct LanceData
        {
            internal Vector3 startPos;
            internal float launchTime;
            internal float fadeInStartTime;
            internal float fadeInEndTime;
            internal HashSet<IntVec3> visitedCells;
            internal bool soundPlayed;
            internal bool pierceEffectSpawned;
            internal PierceEffectLine_Mote goldPierceEffectMote;
            internal PierceEffectLine_Mote redPierceEffectMote;
        }

        private List<LanceData> lances = new();
        internal float prepareEnd = 0.3f;
        internal float launchPhaseEnd = 0.99f;
        internal float maxFlightProgress = 2f;
        internal float lanceFlyTime;
        internal float lanceVisualTime;

        internal override bool drawContainedThing => false;
        internal override Vector3 effectSymbolLoc => DestinationPos;

        public LanceVolly_LuxPlume_PawnFlyer()
        {
            GroundPosPercentageCurve = (t) => 0f;
        }

        internal void InitializeLances(int lanceCount, float radius)
        {
            float availableTime = launchPhaseEnd - prepareEnd;
            float launchInterval = availableTime / (lanceCount + 1);
            lanceVisualTime = availableTime / 9f;
            // Keep the visual cadence stable while making the pierce travel faster.
            lanceFlyTime = lanceVisualTime * 0.5f;
            float fadeInDuration = launchInterval * 7f;
            lances.Clear();

            var startPositions = new List<Vector3>();
            for (int i = 0; i < lanceCount; i++)
            {
                float angle = 360f / lanceCount * i;
                Vector3 offset =
                    new Vector3(
                        Mathf.Cos(angle * Mathf.Deg2Rad),
                        0f,
                        Mathf.Sin(angle * Mathf.Deg2Rad)
                    ) * radius;

                startPositions.Add(DestinationPos + offset);
            }

            for (int i = startPositions.Count - 1; i > 0; i--)
            {
                int swapIndex = Rand.RangeInclusive(0, i);
                (startPositions[i], startPositions[swapIndex]) = (
                    startPositions[swapIndex],
                    startPositions[i]
                );
            }

            for (int i = 0; i < startPositions.Count; i++)
            {
                float launchTime = prepareEnd + launchInterval * i;
                float fadeInStartTime = Mathf.Max(0f, launchTime - fadeInDuration);
                lances.Add(
                    new LanceData
                    {
                        startPos = startPositions[i],
                        launchTime = launchTime,
                        fadeInStartTime = fadeInStartTime,
                        fadeInEndTime = launchTime,
                        visitedCells = new HashSet<IntVec3>(),
                    }
                );
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            InitializeLances(IntValue("flyer_NumProjectiles", 16), 37.5f);

            targetMarker = new TargetMarker(
                "MiliraExpandedXY/Effect/MagicCircle/InnerRuneRing",
                ShaderDatabase.MoteGlow,
                null,
                null,
                map,
                FlyingPawn.Faction
            );
            targetMarker?.SetTarget(DestinationPos);
            targetMarker.relocating = false;
        }

        protected override void Tick()
        {
            base.Tick();

            if (Map == null || FlyingPawn == null)
                return;

            for (int i = 0; i < lances.Count; i++)
            {
                LanceData lance = lances[i];
                if (flightProgress > lance.launchTime && !lance.soundPlayed)
                {
                    Defof_MEXY.MEXY_LanceCharge.PlayOneShot(
                        new TargetInfo(lance.startPos.ToIntVec3(), Map)
                    );
                    lance.soundPlayed = true;
                }
                if (flightProgress > lance.launchTime && !lance.pierceEffectSpawned)
                {
                    ThingDef goldPierceEffectDef = DefDatabase<ThingDef>.GetNamedSilentFail(
                        "MEXY_Mote_ScythePierceLine_Gold"
                    );
                    ThingDef redPierceEffectDef = DefDatabase<ThingDef>.GetNamedSilentFail(
                        "MEXY_Mote_ScythePierceLine_Red"
                    );
                    Vector3 lancePos = CalculateLancePosition(lance, flightProgress);
                    Vector3 effectCenter = (lance.startPos + lancePos) * 0.5f;
                    effectCenter.y = 0f;
                    if (
                        goldPierceEffectDef != null
                        && redPierceEffectDef != null
                        && effectCenter.InBounds(Map)
                    )
                    {
                        PierceEffectLine_Mote goldMote =
                            ThingMaker.MakeThing(goldPierceEffectDef) as PierceEffectLine_Mote;
                        PierceEffectLine_Mote redMote =
                            ThingMaker.MakeThing(redPierceEffectDef) as PierceEffectLine_Mote;
                        if (goldMote != null && redMote != null)
                        {
                            goldMote.ConfigureWidthScale(0.5f);
                            goldMote.Initialize(lance.startPos, lancePos);
                            GenSpawn.Spawn(goldMote, effectCenter.ToIntVec3(), Map);
                            redMote.ConfigureWidthScale(0.5f);
                            redMote.Initialize(lance.startPos, lancePos);
                            GenSpawn.Spawn(redMote, effectCenter.ToIntVec3(), Map);
                            lance.goldPierceEffectMote = goldMote;
                            lance.redPierceEffectMote = redMote;
                            lance.pierceEffectSpawned = true;
                        }
                    }
                }
                if (
                    lance.goldPierceEffectMote != null
                    && !lance.goldPierceEffectMote.Destroyed
                    && flightProgress > lance.launchTime
                )
                {
                    lance.goldPierceEffectMote.UpdateLine(
                        lance.startPos,
                        CalculateLancePosition(lance, flightProgress)
                    );
                }
                if (
                    lance.redPierceEffectMote != null
                    && !lance.redPierceEffectMote.Destroyed
                    && flightProgress > lance.launchTime
                )
                {
                    lance.redPierceEffectMote.UpdateLine(
                        lance.startPos,
                        CalculateLancePosition(lance, flightProgress)
                    );
                }
                float t = Mathf.Clamp01((flightProgress - lance.launchTime) / lanceFlyTime);
                float easedT = EasingUtility.EaseInQuad(t) * 1.5f;

                if (easedT > 0.01f && easedT < 1.5f)
                {
                    List<Pawn> damagedPawn = MEXY_Utilities.ApplyRadialDamage<Pawn>(
                        center: CalculateLancePosition(lance, flightProgress),
                        radius: FloatValue("flyerDirect_Range", 3.7f) * 0.5f,
                        map: Map,
                        instigator: FlyingPawn,
                        visitedCells: lance.visitedCells,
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
                        visualFleck: false
                    );
                }

                lances[i] = lance;
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            {
                targetMarker?.SetTarget(DestinationPos);
                targetMarker?.Update();
                float alpha = Mathf.Clamp01(flightProgress / 0.3f);
                targetMarker?.SetAlpha(alpha);
                targetMarker?.SetScale(15 * (1f - flightProgress) + 1f);
                targetMarker?.Draw();
            }
            foreach (var lance in lances)
            {
                float alpha = CalculateLanceAlpha(lance, flightProgress);

                if (alpha > 0f)
                {
                    Vector3 pos = CalculateLancePosition(lance, flightProgress);
                    Vector3 direction = (DestinationPos - lance.startPos).normalized;
                    float angle = direction.ToAngleFlat() + 90f;
                    Vector3 scale = new Vector3(3f, 1f, 9f);
                    Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.Euler(0f, angle, 0f), scale);

                    effectMPB.Clear();
                    effectMPB.SetColor("_Color", new Color(1f, 1f, 1f, alpha));

                    Graphics.DrawMesh(
                        MeshPool.plane10,
                        matrix,
                        MaterialLib.weaponLanceMaterial,
                        0,
                        null,
                        0,
                        effectMPB
                    );
                }
            }

            base.DrawAt(drawLoc, flip);
        }

        internal override void LandingEffects()
        {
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
                //skillSetting?.flyerExplosive_Range ?? 5f,
                FloatValue("flyerExplosive_Range", 5f),
                Defof_MEXY.MEXY_Heliolysis,
                FlyingPawn,
                (int)explosionDamageAmount,
                explosionArmorPenetration,
                explosionArmorPenetrationCE,
                Defof_MEXY.Explosion_GiantBomb,
                doSoundEffects: true,
                ignoredThings: ignoreList
            );

            base.LandingEffects();
        }

        private Vector3 CalculateLancePosition(LanceData lance, float flightProgress)
        {
            Vector3 start = lance.startPos;
            Vector3 end = DestinationPos;

            float t = Mathf.Clamp01((flightProgress - lance.launchTime) / lanceFlyTime);
            float easedT = EasingUtility.EaseInQuad(t) * 1.5f;

            return start + (end - start) * easedT;
        }

        private float CalculateLanceAlpha(LanceData lance, float flightProgress)
        {
            if (flightProgress < lance.fadeInStartTime)
            {
                return 0f;
            }
            if (flightProgress < lance.fadeInEndTime)
            {
                float t = Mathf.InverseLerp(
                    lance.fadeInStartTime,
                    lance.fadeInEndTime,
                    flightProgress
                );
                return Mathf.Lerp(0f, 1f, t);
            }
            else
            {
                float progress = EasingUtility.EaseInQuad(
                    Mathf.Clamp01((flightProgress - lance.launchTime) / lanceFlyTime)
                ) * 1.5f;

                if (progress <= 1f)
                    return 1f;

                float fadeOutProgress = Mathf.InverseLerp(1f, 1.5f, progress);
                if (fadeOutProgress <= 1f)
                    return Mathf.Lerp(1f, 0f, fadeOutProgress);

                return 0f;
            }
        }

        internal override void DrawEffectSymbol()
        {
            Vector3 meshScale = new Vector3(effectSymbolSize, 0f, effectSymbolSize);
            float transparency = Mathf.Clamp(flightProgress / prepareEnd, 0f, 0.75f);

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
}
