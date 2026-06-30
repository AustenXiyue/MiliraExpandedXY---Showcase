using MiliraExpandedXY.Drone.Core;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Combat;

/// <summary>主人接敌原点与最大接敌半径相关的空间判定（原 <c>Bhv_ScanNearestEnemyInRadius</c> 静态方法）�?/summary>
/// <remarks><see cref="CombatThreatQueries"/> �?<see cref="OwnerFollowCombatTargets"/>、战斗战术会话共用�?/remarks>
public static class OwnerEngageSpatial
{
    /// <summary>取宿主脚底格；无宿主时用无人机逻辑格�?/summary>
    public static IntVec3 ResolveOwnerEngageOriginCell(DroneRuntimeContext context)
    {
        if (context?.DroneThing == null)
        {
            return IntVec3.Invalid;
        }

        return context.OwnerThing != null ? context.OwnerThing.Position : context.GetDroneLogicCell();
    }

    public static bool IsBeyondOwnerEngageRange(DroneRuntimeContext context, Thing target, float maxOwnerEngageCells = -1f)
    {
        if (context == null || target == null)
        {
            return true;
        }
        if (maxOwnerEngageCells < 0f)
        {
            return false;
        }

        IntVec3 origin = ResolveOwnerEngageOriginCell(context);
        if (!origin.IsValid)
        {
            return true;
        }

        return origin.DistanceTo(target.Position) > maxOwnerEngageCells;
    }
}
