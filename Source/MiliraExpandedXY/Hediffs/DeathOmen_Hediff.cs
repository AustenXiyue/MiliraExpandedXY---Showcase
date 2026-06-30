using Verse;

namespace MiliraExpandedXY.Hediffs;

public class DeathOmen_Hediff : HediffWithComps
{
    private const float DeathThresholdFraction = 0.99f;

    public override string LabelBase =>
        Severity >= def.maxSeverity * DeathThresholdFraction
            ? "MEXY_DeathOmen_Arrived".Translate().ToString()
            : base.LabelBase;

    public override void PostAdd(DamageInfo? dinfo)
    {
        base.PostAdd(dinfo);
        CheckDeathThreshold();
    }

    public override void PostTick()
    {
        base.PostTick();
        CheckDeathThreshold();
    }

    public void CheckDeathThreshold()
    {
        if (pawn == null || pawn.Dead || Severity < def.maxSeverity * DeathThresholdFraction)
        {
            return;
        }

        pawn.Kill(null, this);
    }
}
