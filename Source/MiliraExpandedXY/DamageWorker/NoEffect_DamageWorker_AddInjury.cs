using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY;

public class NoEffect_DamageWorker_AddInjury : DamageWorker_AddInjury
{
    public override void ExplosionStart(Explosion explosion, List<IntVec3> cellsToAffect)
    {
        if (def.explosionHeatEnergyPerCell > float.Epsilon)
        {
            GenTemperature.PushHeat(explosion.Position, explosion.Map, def.explosionHeatEnergyPerCell * (float)cellsToAffect.Count);
        }
    }
}