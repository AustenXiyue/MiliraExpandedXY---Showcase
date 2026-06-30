using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

public sealed class OwnerFormationSettingsDef : Def
{
    private const string SettingsDefName = "MEXY_OwnerFormationSettings_Default";

    public float innerXOffset = 0.75f;
    public float innerZOffset = 0f;
    public float middleXOffset = 1f;
    public float middleZOffset = 1f;
    public float outerXOffset = 1.75f;
    public float outerZOffset = 0.5f;
    public float extraStartXOffset = 2.5f;
    public float extraXStep = 0.75f;
    public float extraZOffsetA = 1f;
    public float extraZOffsetB = 0.5f;
    public float sideYawOffsetDeg = 15f;

    public static OwnerFormationSettingsDef Resolve() =>
        DefDatabase<OwnerFormationSettingsDef>.GetNamedSilentFail(SettingsDefName)
        ?? new OwnerFormationSettingsDef();
}
