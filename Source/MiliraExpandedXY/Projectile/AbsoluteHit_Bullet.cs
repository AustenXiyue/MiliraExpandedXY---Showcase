using System;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Library;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY;

public class AbsoluteHit_Bullet : Bullet
{   
    protected override int MaxTickIntervalRate => 1;
    public CustomProjectile_ModExtension Props =>
        def.GetModExtension<CustomProjectile_ModExtension>();
    protected override void DrawAt(Vector3 drawLoc, bool flip = false) { }

    protected override void Tick()
    {
        base.Tick();
        Impact(usedTarget.Thing, blockedByShield: false);
        landed = true;
        
    }
    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        Props.landingEffecterDef?.Spawn().Trigger(new TargetInfo(destination.ToIntVec3(), Map), launcher);
        base.Impact(hitThing, blockedByShield);
    }
    public override void Launch(
        Thing launcher,
        Vector3 origin,
        LocalTargetInfo usedTarget,
        LocalTargetInfo intendedTarget,
        ProjectileHitFlags hitFlags,
        bool preventFriendlyFire = false,
        Thing equipment = null,
        ThingDef targetCoverDef = null
    )
    {
        base.Launch(
            launcher,
            origin,
            usedTarget,
            intendedTarget,
            hitFlags,
            preventFriendlyFire,
            equipment,
            targetCoverDef
        );
        HitFlags = ProjectileHitFlags.IntendedTarget;
    }
}
