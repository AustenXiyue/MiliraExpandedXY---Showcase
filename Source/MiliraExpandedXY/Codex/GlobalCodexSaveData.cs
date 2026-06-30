using Verse;

namespace MiliraExpandedXY;

public class GlobalCodexSaveData : IExposable
{
    public int dataVersion = 1;
    public GlobalCodexDatabase globalDatabase = new();

    public void ExposeData()
    {
        Scribe_Values.Look(ref dataVersion, "dataVersion", 1);
        Scribe_Deep.Look(ref globalDatabase, "globalDatabase");

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            globalDatabase ??= new GlobalCodexDatabase();
        }
    }
}