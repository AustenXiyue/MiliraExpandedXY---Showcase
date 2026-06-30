using System;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Combat;

/// <summary>
/// 瑙ｆ瀽銆岃窡鎵撱€嶆垬鏈娇鐢ㄧ殑鐩爣锛氫紭鍏?<see cref="DroneRuntimeContext.CurrentAttackTarget"/>锛屽惁鍒欏涓?Job/Verb 鐒︾偣锛屼笖椤诲湪鎺ユ垬璺濈鍐呫€?
/// </summary>
/// <remarks>鐢?<see cref="OwnerFollowAttackTacticModule"/> 璋冪敤銆?/remarks>
internal static class OwnerFollowCombatTargets
{
    public static bool TryResolveOwnerFollowAttackTarget(
        DroneRuntimeContext context,
        DecisionUnitSpec spec,
        AutoSeekAnchorQueryKind queryKind,
        out Pawn resolved,
        out AutoSeekAnchorQueryResult query,
        float ownerEngageCells = -1f,
        Predicate<Pawn> targetFilter = null,
        bool randomizeInitialScanAngle8Way = false
    )
    {
        resolved = ResolveOwnerFollowAttackTarget(context, ownerEngageCells, targetFilter);
        query = default;
        return resolved != null
            && AutoSeekAnchorQuery.TryFindAnchor(
                context,
                resolved,
                spec,
                queryKind,
                out query,
                randomizeInitialScanAngle8Way
            );
    }

    /// <summary>杩斿洖鍚堟硶璺熸墦鐩爣锛涙棤鍒?null銆?/summary>
    public static Pawn ResolveOwnerFollowAttackTarget(
        DroneRuntimeContext context,
        float ownerEngageCells = -1f,
        Predicate<Pawn> targetFilter = null
    )
    {
        if (context?.DroneThing == null)
        {
            return null;
        }

        if (IsValidEngageTarget(context, context.CurrentAttackTarget, ownerEngageCells, targetFilter))
        {
            return context.CurrentAttackTarget;
        }

        Pawn ownerFocus = context.GetOwnerCombatFocusPawn();
        if (IsValidEngageTarget(context, ownerFocus, ownerEngageCells, targetFilter))
        {
            return ownerFocus;
        }

        return null;
    }

    /// <summary>鍙敾鍑讳笖鐩稿瀹夸富鏈秴鍑?<paramref name="ownerEngageCells"/>銆?/summary>
    private static bool IsValidEngageTarget(
        DroneRuntimeContext context,
        Pawn pawn,
        float ownerEngageCells = -1f,
        Predicate<Pawn> targetFilter = null
    )
    {
        return context.IsPawnHostileTarget(pawn)
            && (targetFilter == null || targetFilter(pawn))
            && !OwnerEngageSpatial.IsBeyondOwnerEngageRange(context, pawn, ownerEngageCells);
    }
}
