using Verse;

namespace MiliraExpandedXY;

public class GlobalCodexDiscoveryRecord : IExposable
{
    // 对应 CodexEntryRuntime.entryId
    public string entryId;

    // 对应 CodexEntryRuntime.discoveryId
    public string discoveryId;

    // 来源存档唯一 GUID，用于去重
    public string sourceSaveGuid;

    // 来源存档名称，供 UI 展示
    public string sourceSaveName;

    // 叙事用：发现时所在星区编号（7-9 位，如 X2C-5N3-5）
    public string sectorCode;

    // 叙事用：发现时所在恒星系编号（7-9 位）
    public string stellarSystemCode;

    // 发现的现实时间
    public long discoveredAtUnixTime;

    // 来源存档里的游戏内 tick
    public int discoveredAtGameTick = -1;

    // 发现时所在生态
    public string biomeDefName;

    // 触发发现的源对象 defName
    public string discoveredDefName;

    public void ExposeData()
    {
        Scribe_Values.Look(ref entryId, "entryId");
        Scribe_Values.Look(ref discoveryId, "discoveryId");
        Scribe_Values.Look(ref sourceSaveGuid, "sourceSaveGuid");
        Scribe_Values.Look(ref sourceSaveName, "sourceSaveName");
        Scribe_Values.Look(ref sectorCode, "sectorCode");
        Scribe_Values.Look(ref stellarSystemCode, "stellarSystemCode");
        Scribe_Values.Look(ref discoveredAtUnixTime, "discoveredAtUnixTime", 0L);
        Scribe_Values.Look(ref discoveredAtGameTick, "discoveredAtGameTick", -1);
        Scribe_Values.Look(ref biomeDefName, "biomeDefName");
        Scribe_Values.Look(ref discoveredDefName, "discoveredDefName");
    }
}