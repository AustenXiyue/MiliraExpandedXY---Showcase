using System.Xml;
using CombatExtended;
using Verse;

namespace MiliraExpandedXYCE;

public class Charged_AmmoLink : AmmoLink
{
    public ThingDef chargedProjectile;
    public ThingDef alteredProjectile;
    public ThingDef alteredChargedProjectile;

    public Charged_AmmoLink()
    {
    }

    public Charged_AmmoLink(AmmoDef ammo, ThingDef projectile, ThingDef chargedProjectile = null, ThingDef alteredProjectile = null, ThingDef alteredChargedProjectile = null)
        : base(ammo, projectile)
    {
        this.chargedProjectile = chargedProjectile;
        this.alteredProjectile = alteredProjectile;
        this.alteredChargedProjectile = alteredChargedProjectile;
    }

    public override string ToString()
    {
        return "(" + ((ammo == null) ? "null" : ammo.defName) + " -> " + ((projectile == null) ? "null" : projectile.defName) + ")";
    }

    public override int GetHashCode()
    {
        //return ammo.shortHash + projectile.shortHash << 16;
        return ammo.shortHash + projectile.shortHash << 16
            + chargedProjectile.shortHash << 32
            + alteredProjectile.shortHash  << 48
            + alteredChargedProjectile.shortHash << 64;
    }
}