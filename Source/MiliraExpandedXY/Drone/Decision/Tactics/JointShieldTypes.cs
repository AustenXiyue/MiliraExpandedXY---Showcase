using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

public enum JointShieldCommandType
{
    None,
    CreateOrJoinAtCell,
    LeaveNode
}

public sealed class JointShieldCommandState : IExposable
{
    public JointShieldCommandType CommandType;
    public IntVec3 TargetCell = IntVec3.Invalid;
    public int IssuedTick = -1;

    public bool HasCommand => CommandType != JointShieldCommandType.None;

    public void SetCreateOrJoin(IntVec3 cell, int issuedTick)
    {
        CommandType = JointShieldCommandType.CreateOrJoinAtCell;
        TargetCell = cell;
        IssuedTick = issuedTick;
    }

    public void SetLeaveNode(int issuedTick)
    {
        CommandType = JointShieldCommandType.LeaveNode;
        TargetCell = IntVec3.Invalid;
        IssuedTick = issuedTick;
    }

    public void Clear()
    {
        CommandType = JointShieldCommandType.None;
        TargetCell = IntVec3.Invalid;
        IssuedTick = -1;
    }

    public void ExposeData()
    {
        Scribe_Values.Look(ref CommandType, "commandType", JointShieldCommandType.None);
        Scribe_Values.Look(ref TargetCell, "targetCell", IntVec3.Invalid);
        Scribe_Values.Look(ref IssuedTick, "issuedTick", -1);
    }
}
