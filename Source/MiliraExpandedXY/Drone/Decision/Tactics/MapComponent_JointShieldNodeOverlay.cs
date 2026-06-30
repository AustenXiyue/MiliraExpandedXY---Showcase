using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

public class MapComponent_JointShieldNodeOverlay : MapComponent
{
    private const int HoverMarkerHoldTicks = 2;
    private static readonly List<int> HoveredDroneIds = new();
    private static Map hoveredDroneMap;
    private static int hoveredDroneExpireTick;

    public MapComponent_JointShieldNodeOverlay(Map map)
        : base(map) { }

    public static void NotifyHoveredDrones(Map map, List<Thing> drones)
    {
        if (map == null || drones == null)
        {
            return;
        }

        HoveredDroneIds.Clear();
        for (int i = 0; i < drones.Count; i++)
        {
            Thing drone = drones[i];
            if (drone?.Spawned == true && drone.Map == map)
            {
                HoveredDroneIds.Add(drone.thingIDNumber);
            }
        }

        hoveredDroneMap = map;
        hoveredDroneExpireTick = (Find.TickManager?.TicksGame ?? 0) + HoverMarkerHoldTicks;
    }

    public override void MapComponentDraw()
    {
        if (Find.CurrentMap != map
            || hoveredDroneMap != map
            || HoveredDroneIds.Count == 0
            || (Find.TickManager?.TicksGame ?? 0) > hoveredDroneExpireTick)
        {
            return;
        }

        for (int i = 0; i < HoveredDroneIds.Count; i++)
        {
            if (JointShieldNodeUtility.TryResolveDrone(map, HoveredDroneIds[i], out ThingWithComps drone))
            {
                GenDraw.DrawRadiusRing(drone.DrawPos.ToIntVec3(), 0.35f, Color.yellow);
            }
        }
    }

    public override void MapComponentOnGUI()
    {
        if (Find.CurrentMap != map)
        {
            return;
        }

        List<Comp_JointShieldNode> nodes = JointShieldNodeRegistry.GetActiveNodes(map);
        if (nodes.Count == 0)
        {
            return;
        }

        TextAnchor oldAnchor = Text.Anchor;
        GameFont oldFont = Text.Font;
        Color oldColor = GUI.color;
        Text.Anchor = TextAnchor.UpperCenter;
        Text.Font = GameFont.Tiny;
        GUI.color = Color.white;

        for (int i = 0; i < nodes.Count; i++)
        {
            Comp_JointShieldNode node = nodes[i];
            if (node?.parent == null || node.parent.Destroyed || !node.parent.Spawned || node.parent.Map != map || node.MaxStrength <= 0f)
            {
                continue;
            }

            Vector3 drawPos = node.parent.Position.ToVector3Shifted();
            drawPos.z += 0.15f;
            string label = $"{node.CurrentStrength:0}/{node.MaxStrength:0}\nD:{node.MemberCount}/{node.MaxMembers}";
            GenMapUI.DrawText(new Vector2(drawPos.x, drawPos.z), label, Color.white);
        }

        GUI.color = oldColor;
        Text.Font = oldFont;
        Text.Anchor = oldAnchor;
    }
}
