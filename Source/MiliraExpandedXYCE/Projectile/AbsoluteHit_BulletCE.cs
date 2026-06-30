using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXYCE;

public class AbsoluteHit_BulletCE : CustomBullet_BulletCE
{
    public override void DrawAt(Vector3 drawLoc, bool flip = false) { }

    public override void Tick()
    {
        if (intendedTarget.HasThing)
        {
            ExactPosition = intendedTarget.Thing.DrawPos;
            Position = intendedTarget.Thing.Position;
            Impact(intendedTarget.Thing);
        }
        else
        {
            ExactPosition = intendedTarget.Cell.ToVector3Shifted();
            Position = intendedTarget.Cell;
            Impact(null);
        }
        landed = true;
        base.Tick();
    }
}
