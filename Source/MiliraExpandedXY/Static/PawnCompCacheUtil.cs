// Utilities/PawnCompCacheUtil.cs
using System.Linq;
using RimWorld;
using Verse;

namespace MiliraExpandedXY
{
    internal static class PawnCompCacheUtil
    {
        internal static TComp GetEquipmentCacheComp<TComp>(Pawn pawn, ref TComp cache)
            where TComp : ThingComp
        {
            if (pawn == null)
            {
                return null;
            }
            // 如果缓存非空且仍属于同一个Pawn，就直接返回。
            if (cache != null)
            {
                var holder = cache.parent.ParentHolder;
                if ((holder as Pawn_ApparelTracker)?.pawn == pawn
                 || (holder as Pawn_EquipmentTracker)?.pawn == pawn)
                    return cache;
            }
            // 先在WornApparel里找
            cache = pawn.apparel
                ?.WornApparel
                .Select(a => a.TryGetComp<TComp>())
                .FirstOrDefault(c => c != null);

            if (cache != null)
                return cache;
            // 再在装备列表里找
            cache = pawn.equipment
                ?.AllEquipmentListForReading
                .Select(e => e.TryGetComp<TComp>())
                .FirstOrDefault(c => c != null);

            return cache;
        }
    }
}
