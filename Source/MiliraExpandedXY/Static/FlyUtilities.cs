using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using Milira;
using MiliraExpandedXY.Abilities;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY;

internal static class FlyUtilities
{
    internal static bool DoJump(
        Pawn pawn,
        LocalTargetInfo currentTarget,
        VerbProperties verbProps,
        Ability triggeringAbility = null,
        LocalTargetInfo target = default,
        ThingDef pawnFlyerOverride = null
    )
    {
        IntVec3 position = pawn.Position;
        IntVec3 cell = currentTarget.Cell;
        Vector3 vector = (cell - position).ToVector3();
        vector.Normalize();
        Map map = pawn.Map;
        bool flag = Find.Selector.IsSelected(pawn);
        MEXYSkill_PawnFlyer pawnFlyer = MakeFlyer(
            pawnFlyerOverride ?? Defof_MEXY.MEXY_PawnFlyer,
            pawn,
            cell,
            verbProps.flightEffecterDef,
            verbProps.soundLanding,
            verbProps.flyWithCarriedThing,
            null,
            triggeringAbility,
            target
        );
        if (pawnFlyer != null)
        {
            FleckMaker.ThrowDustPuff(position.ToVector3Shifted() - vector, map, 2f);
            GenSpawn.Spawn(pawnFlyer, position, map);
            if (flag)
            {
                Find.Selector.Select(pawn, playSound: false, forceDesignatorDeselect: false);
            }
            return true;
        }
        return false;
    }

    internal static MEXYSkill_PawnFlyer MakeFlyer(
        ThingDef flyingDef,
        Pawn pawn,
        IntVec3 destCell,
        EffecterDef flightEffecterDef,
        SoundDef landingSound,
        bool flyWithCarriedThing = false,
        Vector3? overrideStartVec = null,
        Ability triggeringAbility = null,
        LocalTargetInfo target = default(LocalTargetInfo)
    )
    {
        MEXYSkill_PawnFlyer pawnFlyerMEXY = (MEXYSkill_PawnFlyer)ThingMaker.MakeThing(flyingDef);
        pawnFlyerMEXY.startVec = overrideStartVec ?? pawn.TrueCenter();
        pawnFlyerMEXY.Rotation = pawn.Rotation;
        pawnFlyerMEXY.flightDistance = pawn.Position.DistanceTo(destCell);
        pawnFlyerMEXY.destCell = destCell;
        pawnFlyerMEXY.pawnWasDrafted = pawn.Drafted;
        pawnFlyerMEXY.flightEffecterDef = flightEffecterDef;
        pawnFlyerMEXY.soundLanding = landingSound;
        pawnFlyerMEXY.triggeringAbility = triggeringAbility?.def;
        pawnFlyerMEXY.target = target;
        pawnFlyerMEXY.ticksFlying = 0;
        if (pawn.drafter != null)
        {
            pawnFlyerMEXY.pawnCanFireAtWill = pawn.drafter.FireAtWill;
        }
        if (pawn.CurJob != null)
        {
            if (pawn.CurJob.def == JobDefOf.CastJump)
            {
                pawn.jobs.EndCurrentJob(JobCondition.Succeeded);
            }
            else
            {
                pawn.jobs.SuspendCurrentJob(
                    JobCondition.InterruptForced,
                    cancelBusyStances: true,
                    null
                );
            }
        }
        pawnFlyerMEXY.jobQueue = pawn.jobs.CaptureAndClearJobQueue();
        if (
            flyWithCarriedThing
            && pawn.carryTracker.CarriedThing != null
            && pawn.carryTracker.TryDropCarriedThing(
                pawn.Position,
                ThingPlaceMode.Direct,
                out pawnFlyerMEXY.carriedThing
            )
        )
        {
            if (pawnFlyerMEXY.carriedThing.holdingOwner != null)
            {
                pawnFlyerMEXY.carriedThing.holdingOwner.Remove(pawnFlyerMEXY.carriedThing);
            }
            pawnFlyerMEXY.carriedThing.DeSpawn();
        }
        if (pawn.Spawned)
        {
            pawn.DeSpawn(DestroyMode.WillReplace);
        }
        if (!pawnFlyerMEXY.innerContainer.TryAdd(pawn))
        {
            pawn.Destroy();
        }
        if (pawnFlyerMEXY.carriedThing != null)
        {
            pawnFlyerMEXY.innerContainer.TryAdd(pawnFlyerMEXY.carriedThing);
        }
        return pawnFlyerMEXY;
    }


    internal static bool CanHitTargetFrom(
        Pawn pawn,
        IntVec3 root,
        LocalTargetInfo targ,
        float range,
        bool requireLOS = true
    )
    {
        float num = range * range;
        IntVec3 cell = targ.Cell;
        if (pawn.Position.DistanceToSquared(cell) <= num)
        {
            if (requireLOS)
                return GenSight.LineOfSight(root, cell, pawn.Map);
            else
                return true;
        }
        return false;
    }

    internal static bool ValidJumpTarget(Map map, IntVec3 cell, bool requireCanPawnStand = true)
    {
        if (!cell.IsValid || !cell.InBounds(map))
        {
            return false;
        }
        if (!requireCanPawnStand)
        {
            return true;
        }
        if (cell.Impassable(map) || !cell.Walkable(map) || cell.Fogged(map))
        {
            return false;
        }
        Building edifice = cell.GetEdifice(map);
        if (edifice != null && edifice is Building_Door { Open: false })
        {
            return false;
        }
        return true;
    }

    
}
