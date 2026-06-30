using MiliraExpandedXY.Drone.Core;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;

internal interface IDrawableExecuteModule
{
    void DrawExecutionOverlay(DroneRuntimeContext context);
}
