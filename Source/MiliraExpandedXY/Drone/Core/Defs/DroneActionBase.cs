using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Core;

public abstract class DroneActionBase
{
    public string Id { get; }

    public int Tier { get; }

    protected DroneActionBase(string id, int tier)
    {
        Id = id;
        Tier = tier;
    }

    public virtual void OnEnter(DroneRuntimeContext context)
    {
    }

    public virtual void TickActing(DroneRuntimeContext context)
    {
    }

    public virtual bool ShouldExit(DroneRuntimeContext context)
    {
        return false;
    }

    public virtual void OnExit(DroneRuntimeContext context, bool interrupted)
    {
    }

    public virtual void TickWeapon(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster
    )
    {
    }

    public virtual Pawn PeekDemoProjectileTarget(DroneRuntimeContext context)
    {
        return null;
    }

    public virtual bool TryGetAnchorOffset(out Vector3 offset)
    {
        offset = Vector3.zero;
        return false;
    }
}
