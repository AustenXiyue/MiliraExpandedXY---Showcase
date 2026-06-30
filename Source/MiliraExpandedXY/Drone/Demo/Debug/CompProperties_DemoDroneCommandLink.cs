using Verse;

namespace MiliraExpandedXY.Drone.Demo;

/// <summary>演示用 Hediff Comp 属性：将殖民者与无人机命令链关联。</summary>
public class CompProperties_DemoDroneCommandLink : HediffCompProperties
{
    /// <summary>绑定 <see cref="HediffComp_DemoDroneCommandLink"/> 类型。</summary>
    public CompProperties_DemoDroneCommandLink()
    {
        compClass = typeof(HediffComp_DemoDroneCommandLink);
    }
}
