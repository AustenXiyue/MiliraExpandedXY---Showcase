using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.Tactics;
using MiliraExpandedXY.Drone.Demo;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

internal readonly struct OwnerFormationSlot
{
    public OwnerFormationSlot(
        int slotIndex,
        int participantCount,
        Vector3 offset,
        Vector3 anchorPos,
        Vector3 headingTargetPos,
        float yawDeg
    )
    {
        SlotIndex = slotIndex;
        ParticipantCount = participantCount;
        Offset = offset;
        AnchorPos = anchorPos;
        HeadingTargetPos = headingTargetPos;
        YawDeg = yawDeg;
    }

    public int SlotIndex { get; }
    public int ParticipantCount { get; }
    public Vector3 Offset { get; }
    public Vector3 AnchorPos { get; }
    public Vector3 HeadingTargetPos { get; }
    public float YawDeg { get; }
}

internal static class OwnerFormationUtility
{
    private static readonly HashSet<string> OwnerFormationParticipantTactics = new()
    {
        "IdleWanderNearOwner",
        "MaintainOwnerInvisibility",
        "MaintainPersonalShield",
        "ReturnHome",
        "OwnerFollowAttack",
        "GarrisonInner",
        "GarrisonOuter"
    };

    public static bool TryResolveSlot(DroneRuntimeContext context, out OwnerFormationSlot slot, Vector3? downwardNormalTargetPos = null)
    {
        slot = default;
        if (context?.DroneThing == null || context.OwnerThing == null || context.Map == null)
        {
            return false;
        }

        Comp_DemoDroneRuntime selfRuntime = context.DroneThing.TryGetComp<Comp_DemoDroneRuntime>();
        if (selfRuntime == null
            || context.Map.GetComponent<MapComponent_OwnerFormationCache>() is not MapComponent_OwnerFormationCache cache
            || !cache.TryGetParticipants(context, selfRuntime, out IReadOnlyList<Comp_DemoDroneRuntime> participants))
        {
            return false;
        }

        if (participants.Count == 0)
        {
            return false;
        }

        int slotIndex = -1;
        for (int i = 0; i < participants.Count; i++)
        {
            if (participants[i]?.parent == context.DroneThing)
            {
                slotIndex = i;
                break;
            }
        }

        if (slotIndex < 0)
        {
            return false;
        }

        OwnerFormationSettingsDef settings = OwnerFormationSettingsDef.Resolve();
        Vector3 offset = BuildSlotOffset(slotIndex, settings, out bool leftSide);
        Vector3 ownerPos = context.GetOwnerAnchorPos();
        float yawOffset = settings?.sideYawOffsetDeg ?? 15f;
        float yawDeg = 180f + (leftSide ? yawOffset : -yawOffset);
        Vector3 headingDir = YawToDirection(yawDeg);
        if (TryOrientOffsetByDownwardNormal(ownerPos, downwardNormalTargetPos, offset, out Vector3 orientedOffset, out Vector3 normalDir))
        {
            offset = orientedOffset;
            headingDir = normalDir;
            yawDeg = DirectionToYaw(headingDir);
        }

        Vector3 anchorPos = DroneAnchorUtility.ResolveAnchorPos(ownerPos, offset);
        Vector3 headingTargetPos = anchorPos + headingDir;
        headingTargetPos.y = 0f;
        slot = new OwnerFormationSlot(slotIndex, participants.Count, offset, anchorPos, headingTargetPos, yawDeg);
        return true;
    }

    public static void NotifyMembershipChanged(Pawn owner)
    {
        if (owner?.Map == null)
        {
            return;
        }

        owner.Map.GetComponent<MapComponent_OwnerFormationCache>()?.InvalidateOwner(owner.thingIDNumber);
    }

    public static void NotifyTacticChanged(DroneRuntimeContext context)
    {
        Pawn owner = context?.OwnerPawn;
        if (owner?.Map == null)
        {
            return;
        }

        owner.Map.GetComponent<MapComponent_OwnerFormationCache>()?.InvalidateOwnerForTacticChange(
            owner.thingIDNumber,
            context.CurrentTick()
        );
    }

    public static bool IsOwnerFormationParticipant(Comp_DemoDroneRuntime runtime)
    {
        string tacticId = runtime?.CurrentDecisionUnit?.TacticId;
        if (string.IsNullOrWhiteSpace(tacticId))
        {
            return false;
        }

        tacticId = tacticId.Trim();
        if (OwnerFormationParticipantTactics.Contains(tacticId))
        {
            return true;
        }

        return string.Equals(tacticId, "AutoSeekBasic", System.StringComparison.OrdinalIgnoreCase)
            && !AutoSeekBasicTacticModule.IsAutonomousTargetingEnabled(runtime.CurrentDecisionUnit);
    }

    internal static int CompareParticipants(Comp_DemoDroneRuntime left, Comp_DemoDroneRuntime right)
    {
        int leftPriority = left?.Props?.ownerFormationInnerPriority ?? 0;
        int rightPriority = right?.Props?.ownerFormationInnerPriority ?? 0;
        int priorityCompare = rightPriority.CompareTo(leftPriority);
        if (priorityCompare != 0)
        {
            return priorityCompare;
        }

        int leftId = left?.parent?.thingIDNumber ?? 0;
        int rightId = right?.parent?.thingIDNumber ?? 0;
        return leftId.CompareTo(rightId);
    }

    private static Vector3 BuildSlotOffset(int slotIndex, OwnerFormationSettingsDef settings, out bool leftSide)
    {
        leftSide = slotIndex % 2 == 0;
        int pairIndex = slotIndex / 2;
        float xMagnitude;
        float zOffset;
        switch (pairIndex)
        {
            case 0:
                xMagnitude = settings?.innerXOffset ?? 1f;
                zOffset = settings?.innerZOffset ?? 0f;
                break;
            case 1:
                xMagnitude = settings?.middleXOffset ?? 2f;
                zOffset = settings?.middleZOffset ?? 1f;
                break;
            case 2:
                xMagnitude = settings?.outerXOffset ?? 3f;
                zOffset = settings?.outerZOffset ?? 0.5f;
                break;
            default:
                int extraPairIndex = pairIndex - 3;
                xMagnitude = (settings?.extraStartXOffset ?? 4f)
                    + Mathf.Max(0f, settings?.extraXStep ?? 1f) * extraPairIndex;
                zOffset = extraPairIndex % 2 == 0
                    ? settings?.extraZOffsetA ?? 1f
                    : settings?.extraZOffsetB ?? 0.5f;
                break;
        }

        float xOffset = leftSide ? -Mathf.Abs(xMagnitude) : Mathf.Abs(xMagnitude);
        return new Vector3(xOffset, 0f, zOffset);
    }

    private static Vector3 YawToDirection(float yawDeg)
    {
        float radians = yawDeg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
    }

    private static bool TryOrientOffsetByDownwardNormal(
        Vector3 ownerPos,
        Vector3? downwardNormalTargetPos,
        Vector3 localOffset,
        out Vector3 orientedOffset,
        out Vector3 normalDir
    )
    {
        orientedOffset = localOffset;
        normalDir = Vector3.zero;
        if (!downwardNormalTargetPos.HasValue)
        {
            return false;
        }

        normalDir = downwardNormalTargetPos.Value - ownerPos;
        normalDir.y = 0f;
        if (normalDir.sqrMagnitude < 0.0001f)
        {
            normalDir = Vector3.zero;
            return false;
        }

        normalDir.Normalize();
        Vector3 baselineDir = new(-normalDir.z, 0f, normalDir.x);
        orientedOffset = baselineDir * localOffset.x + normalDir * localOffset.z;
        return true;
    }

    private static float DirectionToYaw(Vector3 direction) =>
        Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

}

public sealed class MapComponent_OwnerFormationCache : MapComponent
{
    private const int FormationCacheTicks = 180;
    private const int TacticChangeInvalidationCooldownTicks = 30;

    private readonly Dictionary<int, OwnerFormationCacheEntry> entriesByOwnerId = new();
    private readonly Dictionary<int, int> nextTacticInvalidationTickByOwnerId = new();

    public MapComponent_OwnerFormationCache(Map map)
        : base(map) { }

    public bool TryGetParticipants(
        DroneRuntimeContext context,
        Comp_DemoDroneRuntime selfRuntime,
        out IReadOnlyList<Comp_DemoDroneRuntime> participants
    )
    {
        participants = null;
        Pawn owner = context?.OwnerPawn;
        if (owner == null || owner.Map != map)
        {
            return false;
        }

        int now = context.CurrentTick();
        int ownerId = owner.thingIDNumber;
        if (!entriesByOwnerId.TryGetValue(ownerId, out OwnerFormationCacheEntry entry)
            || now >= entry.ValidUntilTick
            || !entry.IsUsable(owner, map))
        {
            entry = RefreshOwner(owner, now);
            entriesByOwnerId[ownerId] = entry;
        }

        if (OwnerFormationUtility.IsOwnerFormationParticipant(selfRuntime))
        {
            bool containsSelf = false;
            for (int i = 0; i < entry.Participants.Count; i++)
            {
                if (entry.Participants[i] == selfRuntime)
                {
                    containsSelf = true;
                    break;
                }
            }

            if (!containsSelf)
            {
                entry = RefreshOwner(owner, now);
                entriesByOwnerId[ownerId] = entry;
            }
        }

        participants = entry.Participants;
        return participants.Count > 0;
    }

    public void InvalidateOwner(int ownerThingId)
    {
        if (ownerThingId <= 0)
        {
            return;
        }

        entriesByOwnerId.Remove(ownerThingId);
    }

    public void InvalidateOwnerForTacticChange(int ownerThingId, int nowTick)
    {
        if (ownerThingId <= 0)
        {
            return;
        }

        if (nextTacticInvalidationTickByOwnerId.TryGetValue(ownerThingId, out int nextAllowedTick)
            && nowTick < nextAllowedTick)
        {
            return;
        }

        nextTacticInvalidationTickByOwnerId[ownerThingId] =
            nowTick + TacticChangeInvalidationCooldownTicks;
        InvalidateOwner(ownerThingId);
    }

    private OwnerFormationCacheEntry RefreshOwner(Pawn owner, int nowTick)
    {
        List<Comp_DemoDroneRuntime> participants = new();
        List<IDroneCarrier> carriers = DroneCarrierUtility.FindCarriers(owner);
        for (int i = 0; i < carriers.Count; i++)
        {
            List<DroneCarrierDroneEntry> entries = carriers[i]?.State?.drones;
            if (entries == null)
            {
                continue;
            }

            for (int j = 0; j < entries.Count; j++)
            {
                DroneCarrierDroneEntry entry = entries[j];
                if (!DroneCarrierUtility.TryResolveSpawnedDroneRuntime(owner, entry, out Comp_DemoDroneRuntime runtime)
                    || !IsUsableParticipant(owner, runtime)
                    || !OwnerFormationUtility.IsOwnerFormationParticipant(runtime))
                {
                    continue;
                }

                participants.Add(runtime);
            }
        }

        participants.Sort(OwnerFormationUtility.CompareParticipants);
        return new OwnerFormationCacheEntry(nowTick + FormationCacheTicks, participants);
    }

    private bool IsUsableParticipant(Pawn owner, Comp_DemoDroneRuntime runtime) =>
        owner != null
        && runtime?.parent is ThingWithComps thing
        && !thing.Destroyed
        && thing.Spawned
        && thing.Map == map
        && runtime.OwnerThing == owner;

    private sealed class OwnerFormationCacheEntry
    {
        public OwnerFormationCacheEntry(int validUntilTick, List<Comp_DemoDroneRuntime> participants)
        {
            ValidUntilTick = validUntilTick;
            Participants = participants ?? new List<Comp_DemoDroneRuntime>();
        }

        public int ValidUntilTick { get; }
        public List<Comp_DemoDroneRuntime> Participants { get; }

        public bool IsUsable(Pawn owner, Map map)
        {
            for (int i = Participants.Count - 1; i >= 0; i--)
            {
                Comp_DemoDroneRuntime runtime = Participants[i];
                if (runtime?.parent is not ThingWithComps thing
                    || thing.Destroyed
                    || !thing.Spawned
                    || thing.Map != map
                    || runtime.OwnerThing != owner
                    || !OwnerFormationUtility.IsOwnerFormationParticipant(runtime))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
