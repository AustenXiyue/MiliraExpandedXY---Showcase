using Verse;

namespace MiliraExpandedXY.Events;

public interface IMEXYEvent
{
    int TickGame { get; }
}

public readonly struct OwnerManualTargetChangedEvent : IMEXYEvent
{
    public int TickGame { get; }
    public Thing Owner { get; }
    public Thing OldTarget { get; }
    public Thing NewTarget { get; }

    public OwnerManualTargetChangedEvent(int tickGame, Thing owner, Thing oldTarget, Thing newTarget)
    {
        TickGame = tickGame;
        Owner = owner;
        OldTarget = oldTarget;
        NewTarget = newTarget;
    }
}

public readonly struct PawnDownedEvent : IMEXYEvent
{
    public int TickGame { get; }
    public Pawn Pawn { get; }

    public PawnDownedEvent(int tickGame, Pawn pawn)
    {
        TickGame = tickGame;
        Pawn = pawn;
    }
}
