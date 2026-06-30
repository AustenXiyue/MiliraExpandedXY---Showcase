using System.Collections.Generic;
using Verse;
using RimWorld;

namespace MiliraExpandedXY.Weapons
{
    public class RangeWeaponModesExtension : DefModExtension
    {
        public List<RangeVerbMode> modes = new List<RangeVerbMode>();
    }

    public class RangeVerbMode
    {
        public string Tag;

        public string Label;

        public string Description;

        public float PsyFocusCost = 0.002f;
        public int chargeCostPerShot = 1;
        public ThingDef projectileDef = Defof_MEXY.MEXY_Bullet_AnniStorm;
        public ThingDef projectileDefCharge= Defof_MEXY.MEXY_Bullet_AnniStorm_Charged;
        public EffecterDef fireEffecter = Defof_MEXY.Milira_PlasmaChargeFire_Forward;
        public EffecterDef fireEffecterCharge = Defof_MEXY.Milira_PlasmaChargeFire_Forward;

        public VerbProperties VerbProps;

        public RangeVerbMode() { }
    }
}
