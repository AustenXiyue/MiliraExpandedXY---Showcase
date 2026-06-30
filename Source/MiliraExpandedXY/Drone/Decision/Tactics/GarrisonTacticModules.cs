using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

/// <summary>
/// 鍐呯幆鍗垗锛氶攣瀹氬涓讳富鍔ㄨ鎴掑崐寰勫唴鐨勬渶杩戝▉鑳侊紝鍦ㄥ唴鍦堣亴璐ｈ寖鍥村唴鏃堕€変腑锛屽惎鍔ㄥ洿缁曞涓荤殑 <see cref="OwnerGuardKiteTacticSession"/>銆?
/// </summary>
internal sealed class GarrisonInnerTacticModule : IDroneTacticModule
{
    /// <inheritdoc />
    public string Id => "GarrisonInner";

    /// <inheritdoc />
    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        GarrisonThreatQueryResult query = GarrisonThreatLogic.Resolve(context, spec);
        return query.Found ? query.EffectiveTier : 0;
    }

    /// <inheritdoc />
    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        GarrisonThreatQueryResult query = GarrisonThreatLogic.Resolve(context, spec);
        if (!query.Found || context == null || !context.IsPawnHostileTarget(query.Target))
        {
            return null;
        }

        context.TempTarget = query.Target;
        return new OwnerGuardKiteTacticSession(
            spec,
            query.Target,
            exitIfOwnerDistanceAboveCells: query.SusRingCells + 0.01f
        );
    }
}

/// <summary>
/// 澶栫幆鍗垗锛氶攣瀹氬涓绘墜杈圭殑涓▼濞佽儊锛屼粎鍦ㄤ笉灞炰簬鍐呯幆鎶ょ洃鑼冨洿鏃堕€変腑锛屾寜鑷韩灏勭▼绐楀彛姹傝В鏀诲嚮绔欎綅銆?
/// </summary>
internal sealed class GarrisonOuterTacticModule : IDroneTacticModule
{
    /// <inheritdoc />
    public string Id => "GarrisonOuter";

    /// <inheritdoc />
    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        GarrisonThreatQueryResult query = GarrisonThreatLogic.Resolve(context, spec);
        return query.Found ? query.EffectiveTier : 0;
    }

    /// <inheritdoc />
    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        GarrisonThreatQueryResult query = GarrisonThreatLogic.Resolve(context, spec);
        if (!query.Found || context == null || !context.IsPawnHostileTarget(query.Target))
        {
            return null;
        }

        context.TempTarget = query.Target;
        return new GarrisonOuterThreatTacticSession(spec, query.Target);
    }
}
