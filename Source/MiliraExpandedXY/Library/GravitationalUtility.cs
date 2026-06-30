using System.Collections.Generic;
using MiliraExpandedXY;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Library;

internal static class GravitationalUtility
{
    internal static void ApplyGravitationalForce(
        IntVec3 targetPos,
        Pawn pawn,
        float distance,
        bool ignoreSize = false
    )
    {
        float effectiveDistance = ignoreSize ? distance : Mathf.Max(0.1f, distance / pawn.BodySize);
        Vector3 dir = (targetPos - pawn.Position).ToVector3().normalized;

        Vector3 tryEndPos = pawn.Position.ToVector3() + dir * effectiveDistance;
        IntVec3 tryEndCell = tryEndPos.ToIntVec3();

        IEnumerable<IntVec3> path = GenSight.PointsOnLineOfSight(pawn.Position, tryEndCell);
        IntVec3 lastValid = pawn.Position;

        foreach (IntVec3 cell in path)
        {
            if (
                !cell.InBounds(pawn.Map)
                || !cell.Walkable(pawn.Map)
                || !GenSight.LineOfSight(pawn.PositionHeld, cell, pawn.Map)
            )
                break;

            lastValid = cell;
            if (cell == targetPos)
                break;
        }

        pawn.Position = lastValid;

        pawn.pather?.StopDead();
        pawn.jobs?.StopAll();
    }

    internal static void ApplyRepulsiveForce(
        IntVec3 targetPos,
        Pawn pawn,
        float distance,
        bool ignoreSize = false
    )
    {
        float effectiveDistance = ignoreSize ? distance : Mathf.Max(0.1f, distance / pawn.BodySize);
        Vector3 dir = (pawn.Position - targetPos).ToVector3().normalized;

        Vector3 tryEndPos = pawn.Position.ToVector3() + dir * effectiveDistance;
        IntVec3 tryEndCell = tryEndPos.ToIntVec3();

        IEnumerable<IntVec3> path = GenSight.PointsOnLineOfSight(pawn.Position, tryEndCell);
        IntVec3 lastValid = pawn.Position;
        for (int i = 0; i < distance; i++)
        {
            Vector3 vect = i * dir;
            IntVec3 intVec2 = pawn.Position + vect.ToIntVec3();
            if (!ValidKnockBackTarget(pawn.Map, intVec2))
            {
                break;
            }
            lastValid = intVec2;
        }
        

        pawn.Position = lastValid;

        pawn.pather?.StopDead();
        pawn.jobs?.StopAll();
    }

    private static bool ValidKnockBackTarget(Map map, IntVec3 cell)
    {
        if (!cell.IsValid || !cell.InBounds(map))
        {
            return false;
        }
        if (cell.Impassable(map) || !cell.Walkable(map) || cell.Fogged(map))
        {
            return false;
        }
        Building edifice = cell.GetEdifice(map);
        if (edifice != null && edifice is Building_Door { Open: false })
        {
            return false;
        }
        return true;
    }
}
