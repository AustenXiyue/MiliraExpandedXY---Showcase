using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class ForceDecayDroneBullet : Bullet
{
    private Thing intendedShieldTarget;
    private float shieldDamageMultiplier = 1f;

    public void SetIntendedShieldTarget(Thing target, float damageMultiplier)
    {
        intendedShieldTarget = target;
        shieldDamageMultiplier = Mathf.Clamp(damageMultiplier, 1f, 1.5f);
    }

    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        if (landed)
        {
            return;
        }

        Faction referenceFaction = launcher?.Faction
            ?? (launcher as ThingWithComps)?.TryGetComp<Comp_DemoDroneRuntime>()?.OwnerThing?.Faction;
        ForceDecayShieldUtility.TryApplyChain(
            Map,
            hitThing,
            intendedShieldTarget ?? usedTarget.Thing,
            referenceFaction,
            launcher,
            equipmentDef,
            thingIDNumber,
            shieldDamageMultiplier
        );

        landed = true;
        Destroy(DestroyMode.Vanish);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref intendedShieldTarget, "intendedShieldTarget");
        Scribe_Values.Look(ref shieldDamageMultiplier, "shieldDamageMultiplier", 1f);
    }
}
