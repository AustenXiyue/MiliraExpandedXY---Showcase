using RimWorld;
using Verse;

namespace MiliraExpandedXY;

public class ScenPart_DistantMonolithGeneration : ScenPart_DisableMapGen
{
    private const float PreferredMinDistanceFromPlayerStart = 80f;
    private const float FallbackMinDistanceFromPlayerStart = 45f;

    private static readonly LargeBuildingSpawnParms StructureSpawnParms = new()
    {
        minDistToEdge = 10,
        attemptSpawnLocationType = SpawnLocationType.Outdoors,
        attemptNotUnderBuildings = true,
        canSpawnOnImpassable = false
    };

    private static readonly LargeBuildingSpawnParms StructureSpawnParmsLoose = new()
    {
        minDistToEdge = 10,
        attemptSpawnLocationType = SpawnLocationType.Outdoors,
        attemptNotUnderBuildings = true,
        canSpawnOnImpassable = false
    };

    public override void PostMapGenerate(Map map)
    {
        if (!ModsConfig.AnomalyActive || !Find.Anomaly.GenerateMonolith || Find.GameInfo.startingTile != map.Tile)
        {
            return;
        }

        if (TryFindDistantCell(map, PreferredMinDistanceFromPlayerStart, out IntVec3 cell)
            || TryFindDistantCell(map, FallbackMinDistanceFromPlayerStart, out cell))
        {
            GenStep_Monolith.GenerateMonolith(cell, map);
            return;
        }

        if (!LargeBuildingCellFinder.TryFindCell(
                out cell,
                map,
                StructureSpawnParmsLoose.ForThing(ThingDefOf.VoidMonolith),
                null,
                c => ScattererValidator_AvoidSpecialThings.IsValid(c, map),
                forceRecalculate: true))
        {
            Log.Error("Failed to generate distant monolith.");
            return;
        }

        Log.Warning("Failed to find a distant void monolith location; falling back to a loose monolith spawn location.");
        GenStep_Monolith.GenerateMonolith(cell, map);
    }

    private static bool TryFindDistantCell(Map map, float minDistanceFromPlayerStart, out IntVec3 cell)
    {
        return LargeBuildingCellFinder.TryFindCell(
            out cell,
            map,
            StructureSpawnParms.ForThing(ThingDefOf.VoidMonolith),
            null,
            c => !c.InHorDistOf(MapGenerator.PlayerStartSpot, minDistanceFromPlayerStart)
                && ScattererValidator_AvoidSpecialThings.IsValid(c, map),
            forceRecalculate: true);
    }
}
