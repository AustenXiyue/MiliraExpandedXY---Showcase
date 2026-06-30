using Verse;

namespace MiliraExpandedXY.Drone.Core;

/// <summary>
/// <see cref="ProfileTestSettingStorage"/> 持久化的根对象：四套可独立编辑的 <see cref="FlightKinematicsProfile"/>。
/// </summary>
public class ProfileTestSettingSaveData : IExposable
{
    /// <summary>默认/通用飞控剖面。</summary>
    public FlightKinematicsProfile defaultProfile;

    /// <summary>穿刺前准备剖面。</summary>
    public FlightKinematicsProfile piercingPrep;

    /// <summary>穿刺奔跑主段剖面。</summary>
    public FlightKinematicsProfile piercingRun;

    /// <inheritdoc />
    public void ExposeData()
    {
        Scribe_Deep.Look(ref defaultProfile, "defaultProfile");
        Scribe_Deep.Look(ref piercingPrep, "piercingPrep");
        Scribe_Deep.Look(ref piercingRun, "piercingRun");
    }
}
