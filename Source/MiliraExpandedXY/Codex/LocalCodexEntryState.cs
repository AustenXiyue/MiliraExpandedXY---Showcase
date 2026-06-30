using Verse;

namespace MiliraExpandedXY;

public class LocalCodexEntryState : CodexEntryStateBase
{
    // 是否已经将本地发现同步到全局图鉴
    public bool syncedToGlobal = false;

    // 当前存档中是否已提取过样本
    public bool sampleExtracted = false;

    // 当前存档中的局部分析阶段 / 揭示阶段
    public int revealStage = 0;

    // 最后一次发现 tick
    public int lastDiscoverTick = -1;

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref syncedToGlobal, "syncedToGlobal", false);
        Scribe_Values.Look(ref sampleExtracted, "sampleExtracted", false);
        Scribe_Values.Look(ref revealStage, "revealStage", 0);
        Scribe_Values.Look(ref lastDiscoverTick, "lastDiscoverTick", -1);
    }

    public override void NotifyDiscovered(int currentTick = -1)
    {
        base.NotifyDiscovered(currentTick);
        lastDiscoverTick = currentTick;
    }
}