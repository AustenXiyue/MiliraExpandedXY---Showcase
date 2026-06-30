using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Library;

internal class ArcCurveTrailEmitter
{
    private readonly List<TrackFleckInfo> fleckInfos;
    private readonly Map map;
    private readonly Dictionary<int, Vector3> lastPositions = new();
    private float tickProvider => Find.TickManager.TicksGame;

    internal ArcCurveTrailEmitter(List<TrackFleckInfo> fleckInfos, Map map)
    {
        this.fleckInfos = fleckInfos;
        this.map = map;
    }

    internal void Initialize(Vector3 initialBasePosition, Vector3 direction)
    {
        if (fleckInfos == null || fleckInfos.Count == 0)
            return;
        for (int i = 0; i < fleckInfos.Count; i++)
        {
            var info = fleckInfos[i];
            if (info.Enabled)
            {
                lastPositions[i] = ApplyOffset(initialBasePosition, direction, info);
            }
        }
    }

    internal void UpdateTrail(Vector3 basePosition, Vector3 direction)
    {
        if (fleckInfos == null || fleckInfos.Count == 0)
            return;
        if (lastPositions.Count == 0) {
            Initialize(basePosition, direction);
            return;
        }
        for (int i = 0; i < fleckInfos.Count; i++)
        {
            var info = fleckInfos[i];
            if (!info.Enabled || tickProvider % info.ticksPerFleck != 0)
                continue;

            Vector3 start = lastPositions[i];
            Vector3 end = ApplyOffset(basePosition, direction, info);
            Vector3 offset = info.backVector
                ? (end - start).Yto0().magnitude < 1f
                    ? (end - start).normalized
                    : (end - start)
                : Vector3.zero;

            FleckUtilities.CreateConnectorFleck(
                start - offset,
                end,
                info.fleckDef,
                map,
                info.color,
                info.width
            );

            lastPositions[i] = end;
        }
    }

    private Vector3 ApplyOffset(Vector3 basePosition, Vector3 dir, TrackFleckInfo info)
    {
        float phaseShift = Mathf.PI * 0.5f * info.phase;
        float oscillation = info.useCosine
            ? Mathf.Cos(tickProvider * info.frequency + phaseShift)
            : Mathf.Sin(tickProvider * info.frequency + phaseShift);

        return basePosition + Quaternion.Euler(0f, 90f, 0f) * dir * info.amplitude * oscillation;
    }
}
