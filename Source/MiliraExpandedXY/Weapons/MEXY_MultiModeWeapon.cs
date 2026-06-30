using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Weapons
{
    public class MEXY_MultiModeWeaponDef : ThingDef
    {
        public override IEnumerable<StatDrawEntry> SpecialDisplayStats(StatRequest req)
        {
            foreach (StatDrawEntry item in base.SpecialDisplayStats(req))
            {
                if (item.category != StatCategoryDefOf.Weapon_Ranged)
                {
                    yield return item;
                }
            }
        }
    }

    public class MEXY_MultiModeWeapon : ThingWithComps
    {
        public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
        {
            foreach (StatDrawEntry item in base.SpecialDisplayStats())
            {
                if (item.category != StatCategoryDefOf.Weapon_Ranged)
                {
                    yield return item;
                }
            }
        }
    }
}
