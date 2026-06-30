using Verse;

namespace MiliraExpandedXY;

public class NoOp_DamageWorker : DamageWorker
{
    public override DamageResult Apply(DamageInfo dinfo, Thing victim)
    {
        return new DamageResult();
    }
}
