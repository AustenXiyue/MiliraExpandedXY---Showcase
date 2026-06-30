using System.Collections.Generic;
using Verse;
using RimWorld;
using CombatExtended;
using MiliraExpandedXY;
using MiliraExpandedXY.Weapons;

namespace MiliraExpandedXYCE
{
    public class RangeWeaponModesCEExtension : RangeWeaponModesExtension
    {
    }

    public class RangeVerbModeCE : RangeVerbMode
    {
        public bool useAlteredProjectile = false;
        public VerbPropertiesCE VerbPropsCE;

        public RangeVerbModeCE() { }
    }
}
