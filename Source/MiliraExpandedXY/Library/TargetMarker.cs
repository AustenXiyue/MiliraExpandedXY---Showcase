using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Library;

internal class TargetMarker
{
    internal Vector3? staticPos;
    internal Thing trackedThing;
    internal bool trackedPawnDown = false;
    internal bool trackingDuplicated = false;

    internal Material mat;
    internal Shader shader;
    private Color colorSet;
    private float scale = 1f;
    private float angle = 0f;
    private Vector3 trackingSpeed;
    private float speedBonusFactor = 2f;
    private float speedReductionFactor = 0.5f;
    private float accelerateThresholdRatio = 0.66f;
    private float decelerateThresholdRatio = 0.33f;
    private Vector3 lastPosBeforeTracking = Vector3.zero;
    internal bool relocating = true;
    internal AltitudeLayer AltitudeLayer = AltitudeLayer.MetaOverlays;
    internal Vector3 currentDrawPos => trackingPos + AltitudeLayer.AltitudeFor() * Vector3.up;
    internal Vector3 trackingPos;
    internal Map map;
    internal Faction faction;
    internal float searchRange = 10f;
    internal List<Thing> globalTargetedThings;
    private float autoRotationSpeed = 0f;

    internal TargetMarker(
        string matPath,
        Shader shader = null,
        Color? colorOverride = null,
        Vector3? trackingSpeed = null,
        Map map = null,
        Faction faction = null,
        float searchRange = 10f,
        List<Thing> globalTargetedThings = null
    )
    {
        Material template = MaterialPool.MatFrom(
            matPath,
            shader ?? ShaderDatabase.Mote,
            colorOverride ?? Color.white
        );
        this.mat = new Material(template);
        this.shader = shader ?? ShaderDatabase.Mote;
        this.colorSet = colorOverride ?? Color.white;
        this.trackingSpeed = trackingSpeed ?? Vector3.one * 0.075f;
        this.map = map;
        this.faction = faction;
        this.searchRange = searchRange;
        this.globalTargetedThings = globalTargetedThings ?? new List<Thing>();
    }

    internal TargetMarker(
        Material mat,
        Shader shader = null,
        Color? colorOverride = null,
        Vector3? trackingSpeed = null,
        Map map = null,
        Faction faction = null,
        float searchRange = 10f,
        List<Thing> globalTargetedThings = null
    )
    {
        this.mat = new Material(mat);
        this.shader = shader ?? ShaderDatabase.Mote;
        this.colorSet = colorOverride ?? Color.white;
        this.trackingSpeed = trackingSpeed ?? Vector3.one * 0.075f;
        this.map = map;
        this.faction = faction;
        this.searchRange = searchRange;
        this.globalTargetedThings = globalTargetedThings ?? new List<Thing>();
    }

    internal void UpdateMaterial(string matPath, Shader shader = null, Color? colorOverride = null)
    {
        mat = MaterialPool.MatFrom(matPath, shader ?? this.shader, colorOverride ?? this.colorSet);
        this.shader = shader ?? this.shader;
        this.colorSet = colorOverride ?? this.colorSet;
    }

    internal void SetTarget(Vector3 pos)
    {
        staticPos = pos;
        trackedThing = null;
    }

    internal void SetTarget(Thing thing)
    {
        trackedThing = thing;
        staticPos = null;
        if (trackedThing is Pawn pawn && !pawn.Dead && !pawn.Downed)
        {
            trackedPawnDown = false;
        }
    }

    internal void SetScale(float s) => scale = s;

    internal void SetAlpha(float a) =>
        mat.color = new Color(mat.color.r, mat.color.g, mat.color.b, a);

    internal void SetAngle(float a) => angle = a;

    internal void SetColor(Color c) => mat.color = c;

    internal void SetShader(Shader s) => mat.shader = s;

    internal void SetAutoRotationSpeed(float speed) => autoRotationSpeed = speed;

    internal void SetTrackingSpeed(Vector3 speed) => trackingSpeed = speed;

    internal void LockNow()
    {
        relocating = false;
    }

    internal void ForceUnlock()
    {
        relocating = true;
    }

    internal void Update()
    {
        if (Find.TickManager.Paused)
            return;
        Vector3 target = (staticPos ?? trackedThing?.DrawPos ?? trackingPos).Yto0();
        if (relocating)
        {
            float currentDistance = Vector3.Distance(trackingPos, target);
            Vector3 dir = (target - trackingPos).normalized;

            float totalDistance = Vector3.Distance(lastPosBeforeTracking, target);
            float speedBonus = 1f;

            float accRatio = Mathf.Clamp(accelerateThresholdRatio, 0.51f, 1f);
            float decRatio = Mathf.Clamp(decelerateThresholdRatio, 0f, 0.49f);

            float accThreshold = totalDistance * accRatio;
            float decThreshold = totalDistance * decRatio;

            if (currentDistance >= accThreshold)
            {
                float t = Mathf.Clamp01(
                    (currentDistance - accThreshold) / (totalDistance * (1f - accRatio))
                );
                speedBonus = Mathf.Lerp(1f, speedBonusFactor, t);
            }
            else if (currentDistance <= decThreshold)
            {
                float t = Mathf.Clamp01(
                    (decThreshold - currentDistance) / (totalDistance * decRatio)
                );
                speedBonus = Mathf.Lerp(1f, speedReductionFactor, t);
            }

            trackingPos += dir * trackingSpeed.Yto0().magnitude * speedBonus;

            if (currentDistance < new Vector3(0.1f, 0.1f, 0.1f).Yto0().magnitude)
            {
                relocating = false;
                trackingPos = target;
            }
        }
        else
        {
            trackingPos = target;
        }
        angle += autoRotationSpeed;
        angle %= 360f;
    }

    internal void Draw()
    {
        Graphics.DrawMesh(
            MeshPool.plane10,
            Matrix4x4.TRS(
                currentDrawPos,
                Quaternion.Euler(0f, angle % 360, 0f),
                Vector3.one * scale
            ),
            mat,
            0
        );
    }

    internal void TrackClosestPawn()
    {
        relocating = true;

        // 1. 缓存重复用的数据
        var centerVec = trackingPos.Yto0();
        float maxRange2 = searchRange * searchRange;
        var relationFilter = MEXY_Utilities.RelationFilter(faction, includeHostile: true);

        Pawn primary = null; // 未被跟踪的最佳候选
        float bestPrimaryDist2 = float.MaxValue;
        Pawn secondary = null; // 已被跟踪但符合关系的候选
        float bestSecondaryDist2 = float.MaxValue;

        // 2. 单次遍历所有 Pawn
        foreach (var pawn in map.mapPawns.AllPawnsSpawned)
        {
            if (pawn.Dead || pawn.Downed)
                continue;
            if (!relationFilter(pawn))
                continue;

            // 水平距离平方
            float dist2 = (pawn.DrawPos.Yto0() - centerVec).sqrMagnitude;
            if (dist2 > maxRange2)
                continue;

            bool isDuplicate = globalTargetedThings.Contains(pawn);
            // 2.1 未被跟踪的候选
            if (!isDuplicate)
            {
                if (dist2 < bestPrimaryDist2)
                {
                    bestPrimaryDist2 = dist2;
                    primary = pawn;
                }
            }
            // 2.2 已被跟踪的候选
            else
            {
                if (dist2 < bestSecondaryDist2)
                {
                    bestSecondaryDist2 = dist2;
                    secondary = pawn;
                }
            }
        }

        // 3. 选定目标
        var targetPawn = primary ?? secondary;
        trackingDuplicated = primary == null && secondary != null;

        if (targetPawn != null)
        {
            lastPosBeforeTracking = trackingPos;
            if (!globalTargetedThings.Contains(targetPawn))
                globalTargetedThings.Add(targetPawn);

            SetTarget(targetPawn);
            trackedPawnDown = false;
        }
    }

    internal bool CheckAndHandleTargetInvalid()
    {
        if (trackedThing is Pawn pawn && (pawn.Dead || pawn.Downed))
        {
            if (!trackedPawnDown)
            {
                trackedPawnDown = true;
                globalTargetedThings.Remove(trackedThing);
                trackedThing = null;
            }
        }

        return trackedPawnDown || (trackedThing == null && staticPos == null);
    }
}
