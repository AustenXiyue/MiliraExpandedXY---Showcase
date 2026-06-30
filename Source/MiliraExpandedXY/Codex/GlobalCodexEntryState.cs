using Verse;

namespace MiliraExpandedXY;

public class GlobalCodexEntryState : CodexEntryStateBase
{
    public bool permanentlyUnlocked = false;
    public bool extraContentUnlocked = false;
    public bool favorited = false;
    public string firstSourceSaveId;

    // 首次全局记录时间
    public long firstDiscoveredAtUnixTime = 0L;

    // 最近一次收到新的存档发现记录时间
    public long lastDiscoveredAtUnixTime = 0L;

    // 有多少个不同存档为该条目提供过发现记录
    public int uniqueSourceSaveCount = 0;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref permanentlyUnlocked, "permanentlyUnlocked", false);
        Scribe_Values.Look(ref extraContentUnlocked, "extraContentUnlocked", false);
        Scribe_Values.Look(ref favorited, "favorited", false);
        Scribe_Values.Look(ref firstDiscoveredAtUnixTime, "firstDiscoveredAtUnixTime", 0L);
        Scribe_Values.Look(ref lastDiscoveredAtUnixTime, "lastDiscoveredAtUnixTime", 0L);
        Scribe_Values.Look(ref uniqueSourceSaveCount, "uniqueSourceSaveCount", 0);
    }
}
