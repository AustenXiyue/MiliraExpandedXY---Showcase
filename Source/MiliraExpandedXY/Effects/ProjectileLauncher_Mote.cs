using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Effects;

public class ProjectileLauncher_Mote : Mote
{
    internal Vector3? effectivePos = null;
    public override Vector3 DrawPos => effectivePos ?? base.DrawPos;
    internal Vector3 presetTargetOffset = Vector3.zero;
    internal float extraAngle = 0f;
    internal float? forceAngle = null;
    internal bool trackTargetPosition = false;
    internal bool warmupCompleted = false;
    internal float forceExistForTicks = 0;
    internal bool ignoreBaseEndOfLife = false;
    internal Vector3 targetPosition;
    internal ThingDef projectile;
    internal Thing caster;
    internal LocalTargetInfo target;
    internal ProjectileHitFlags hitFlags;
    internal Verb verbToCheck = null;
    internal Verb casterCurrentVerb =>
        caster is Pawn pawn
            ? pawn.stances.curStance is Stance_Busy stance_Busy
                ? stance_Busy.verb
                : null
            : null;
    internal bool interrupted =>
        (casterCurrentVerb == null || casterCurrentVerb != verbToCheck) && verbToCheck != null;
    protected override bool EndOfLife =>
        (interrupted && !warmupCompleted)
        || (!(forceExistForTicks > 0) && (base.EndOfLife || ignoreBaseEndOfLife));

    protected override void Tick()
    {
        if (forceExistForTicks > 0)
        {
            forceExistForTicks--;
        }
        base.Tick();
    }

    protected override void TimeInterval(float deltaTime)
    {
        if (trackTargetPosition && target != null)
        {
            targetPosition = target.Cell.ToVector3Shifted() + presetTargetOffset;
            exactRotation = forceAngle ?? (targetPosition - DrawPos).AngleFlat() + extraAngle;
        }

        if (EndOfLife && !base.Destroyed && projectile != null && (!interrupted || warmupCompleted))
        {
            Projectile projectileGen = (Projectile)GenSpawn.Spawn(projectile, Position, this.Map);
            if (projectileGen is CustomTrajectory_Projectile customProjectile)
            {
                customProjectile.linearScale = linearScale;
                customProjectile.effectiveOrigin = DrawPos;
                customProjectile.presetTargetOffset = presetTargetOffset;
            }
            projectileGen.Launch(caster, Position.ToVector3(), target, target, hitFlags);
            if (!base.Destroyed)
            {
                Destroy();
                return;
            }
        }
        base.TimeInterval(deltaTime);
    }
}
