using Verse;

namespace MiliraExpandedXY;

public class CodexSyncPayload
{
    // 条目标识
    public string entryId;
    public string discoveryId;

    // 来源存档信息
    public string sourceSaveGuid;
    public string sourceSaveName;

    // 叙事用：星区编号、恒星系编号
    public string sectorCode;
    public string stellarSystemCode;

    // 发现上下文
    public string biomeDefName;
    public string discoveredDefName;

    // 时间信息
    public long discoveredAtUnixTime;
    public int discoveredAtGameTick = -1;

    public bool IsValid =>
        !entryId.NullOrEmpty()
        && !discoveryId.NullOrEmpty()
        && !sourceSaveGuid.NullOrEmpty();
}