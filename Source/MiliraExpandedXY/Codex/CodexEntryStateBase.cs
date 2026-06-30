using Verse;

namespace MiliraExpandedXY;

public abstract class CodexEntryStateBase : IExposable
{
    // 对应 CodexEntryRuntime.entryId
    public string entryId;

    // 对应 CodexEntryRuntime.discoveryId
    public string discoveryId;

    // 是否已解锁 / 已发现
    public bool discovered = false;

    // 首次解锁的游戏内 tick（若适用）
    public int firstDiscoverTick = -1;

    // 解锁次数或触发次数
    public int discoverCount = 0;

    public virtual void ExposeData()
    {
        Scribe_Values.Look(ref entryId, "entryId");
        Scribe_Values.Look(ref discoveryId, "discoveryId");
        Scribe_Values.Look(ref discovered, "discovered", false);
        Scribe_Values.Look(ref firstDiscoverTick, "firstDiscoverTick", -1);
        Scribe_Values.Look(ref discoverCount, "discoverCount", 0);
    }

    public virtual void NotifyDiscovered(int currentTick = -1)
    {
        discoverCount++;

        if (!discovered)
        {
            discovered = true;
            firstDiscoverTick = currentTick;
        }
    }
}