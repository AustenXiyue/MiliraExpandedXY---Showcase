using Verse;

namespace MiliraExpandedXY;

public class LocalCodexDiscoveryRecord : IExposable
{
    // 对应 CodexEntryRuntime.entryId
    public string entryId;

    // 对应 CodexEntryRuntime.discoveryId
    public string discoveryId;

    // 当前存档名称（可选，但我建议保留，方便导出和调试）
    public string sourceSaveName;

    // 首次发现的现实时间
    public long discoveredAtUnixTime;

    // 首次发现的游戏内 tick
    public int discoveredAtGameTick = -1;

    // 首次发现时所在生态
    public string biomeDefName;

    // 触发发现的源对象 defName
    public string discoveredDefName;

    public void ExposeData()
    {
        Scribe_Values.Look(ref entryId, "entryId");
        Scribe_Values.Look(ref discoveryId, "discoveryId");
        Scribe_Values.Look(ref sourceSaveName, "sourceSaveName");
        Scribe_Values.Look(ref discoveredAtUnixTime, "discoveredAtUnixTime", 0L);
        Scribe_Values.Look(ref discoveredAtGameTick, "discoveredAtGameTick", -1);
        Scribe_Values.Look(ref biomeDefName, "biomeDefName");
        Scribe_Values.Look(ref discoveredDefName, "discoveredDefName");
    }
}