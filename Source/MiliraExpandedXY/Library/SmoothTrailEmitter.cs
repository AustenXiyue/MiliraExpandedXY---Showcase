using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Library;
internal class SmoothTrailEmitter
{
    private readonly Queue<Vector3> positionHistory = new();
    private readonly int maxHistory;
    private Vector3 lastPos;
    private float lastRotation;

    internal SmoothTrailEmitter(int maxHistory = 4, float initialRotation = 0f)
    {
        this.maxHistory = maxHistory;
        lastRotation = initialRotation;
    }

    internal void AddPosition(Vector3 newPos)
    {
        if (positionHistory.Count == 0 || positionHistory.Peek() != newPos)
        {
            positionHistory.Enqueue(newPos);
            if (positionHistory.Count > maxHistory)
            {
                positionHistory.Dequeue();
            }
        }
    }

    internal bool ReadyToEmit => positionHistory.Count >= maxHistory;

    internal void EmitTrailConnected(
        Map map,
        Vector3 currentPos,
        List<(Vector3, FleckDef)> fleckDatas,
        Vector3 scaleFactor = default,
        float widthFactor = 1f)
    {
        if (lastPos == Vector3.zero || lastPos == null)
        {
            lastPos = currentPos;
            return;
        }
        if (MEXY_Utilities.IsCloseEnough(currentPos, lastPos))
        {
            return;
        }
        //Vector3 vectorOffset = (currentPos - lastPos).Yto0().magnitude < 1f
        //? (currentPos - lastPos).normalized
        //: (currentPos - lastPos);
        Vector3 vectorOffset = (currentPos - lastPos).normalized;
        foreach (var (localPivot, fleckData) in fleckDatas)
        {
            FleckUtilities.CreateConnectorFleck(lastPos - vectorOffset, currentPos, fleckData, map, null, widthFactor, scaleFactor, localPivot);
        }
        lastPos = currentPos;
    }
    internal void EmitTrail(
        Map map,
        Vector3 currentPos,
        List<(Vector3, FleckDef)> fleckDatas,
        Vector3 scaleFactor,
        float maxDelta = 15f,
        float segmentPerCell = 1f
        )
    {
        if (!ReadyToEmit) return;

        Vector3[] points = positionHistory.ToArray();

        float rawRotation = Mathf.Atan2((currentPos - lastPos).x, (currentPos - lastPos).z) * Mathf.Rad2Deg;
        if (lastPos == Vector3.zero || lastPos == null)
        {
            lastPos = currentPos;
            return;
        }
        if (MEXY_Utilities.IsCloseEnough(currentPos, lastPos))
        {
            return;
        }
        for (int s = 0; s < segmentPerCell; s++)
        {
            float t = s / (float)segmentPerCell;
            Vector3 interpPos = CurveUtils.CatmullRom(points[0], points[1], points[2], points[3], t);
            EmitAt(map, interpPos, rawRotation, fleckDatas, scaleFactor, maxDelta);
        }
        lastPos = currentPos;
    }
    internal void EmitTrail(
        Map map,
        Vector3 currentPos,
        List<(Vector3, FleckDef)> fleckDatas,
        Vector3 scaleFactor,
        float maxDelta = 15f)
    {
        if (!ReadyToEmit) return;

        float rawRotation = Mathf.Atan2((currentPos - lastPos).x, (currentPos - lastPos).z) * Mathf.Rad2Deg;
        if (lastPos == Vector3.zero || lastPos == null)
        {
            lastPos = currentPos;
            return;
        }
        if (MEXY_Utilities.IsCloseEnough(currentPos, lastPos))
        {
            return;
        }
        EmitAt(map, currentPos, rawRotation, fleckDatas, scaleFactor, maxDelta);
        lastPos = currentPos;
    }

    private void EmitAt(Map map, Vector3 position, float targetRotation, List<(Vector3, FleckDef)> fleckDatas, Vector3 scaleFactor, float maxDelta = 15f)
    {
        float delta = Mathf.DeltaAngle(lastRotation, targetRotation);
        float clampedDelta = Mathf.Clamp(delta, -maxDelta, maxDelta);
        float smoothedRotation = lastRotation + clampedDelta;

        lastRotation = smoothedRotation;

        foreach (var (localPivot, fleckData) in fleckDatas)
        {
            Vector3 adjustedPosition = MEXY_Utilities.CalculatePivotedOffset(position, localPivot, smoothedRotation, planeFliped: false);
            var data = FleckMaker.GetDataStatic(adjustedPosition, map, fleckData);
            data.rotation = smoothedRotation;
            Vector3 adjustedFactor = scaleFactor;
            data.exactScale = adjustedFactor;
            map.flecks.CreateFleck(data);
        }
    }

}
