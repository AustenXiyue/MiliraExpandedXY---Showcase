using Verse;

namespace MiliraExpandedXY.Drone.Decision;

/// <summary>XML 鍙嶅簭鍒楀寲鐢ㄧ殑 key/value 鍙傛暟椤广€?/summary>
public sealed class DecisionParamEntry : IExposable
{
    public string key;
    public string value;

    public void ExposeData()
    {
        Scribe_Values.Look(ref key, "key");
        Scribe_Values.Look(ref value, "value");
    }

    public DecisionParamEntry Clone()
    {
        return new DecisionParamEntry
        {
            key = key,
            value = value
        };
    }
}
