using CombatExtended;
using MiliraExpandedXY;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXYCE;

public class CustomBullet_BulletCE : BulletCE
{
    protected CustomBulletCE_ModExtension ext => def.GetModExtension<CustomBulletCE_ModExtension>();

    public override void Impact(Thing hitThing)
    {
        ext?.landingEffecterDef?.Spawn()
            .Trigger(
                new TargetInfo(intendedTarget.Cell, Map),
                launcher
            );
        base.Impact(hitThing);
    }
}
