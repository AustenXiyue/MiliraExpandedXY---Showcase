using System.Collections.Generic;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

internal static class JointShieldNodeRegistry
{
    private sealed class MapNodeState
    {
        public int NextStableSequence = 1;
        public readonly Dictionary<int, Comp_JointShieldNode> NodesById = new();
    }

    private static readonly Dictionary<int, MapNodeState> StateByMapId = new();

    public static int AllocateStableSequence(Map map)
    {
        if (map == null)
        {
            return 0;
        }

        MapNodeState state = GetOrCreateState(map.uniqueID);
        int sequence = state.NextStableSequence;
        state.NextStableSequence++;
        return sequence;
    }

    public static void RegisterNode(Comp_JointShieldNode node)
    {
        if (node?.parent?.Map == null)
        {
            return;
        }

        MapNodeState state = GetOrCreateState(node.parent.Map.uniqueID);
        state.NodesById[node.NodeId] = node;
    }

    public static void DeregisterNode(Comp_JointShieldNode node)
    {
        if (node?.parent?.Map == null)
        {
            return;
        }

        int mapId = node.parent.Map.uniqueID;
        if (!StateByMapId.TryGetValue(mapId, out MapNodeState state))
        {
            return;
        }

        state.NodesById.Remove(node.NodeId);
        if (state.NodesById.Count == 0)
        {
            StateByMapId.Remove(mapId);
        }
    }

    public static bool TryResolveNode(Map map, int nodeId, out Comp_JointShieldNode node)
    {
        node = null;
        if (map == null || nodeId <= 0)
        {
            return false;
        }

        if (!StateByMapId.TryGetValue(map.uniqueID, out MapNodeState state))
        {
            return false;
        }

        if (!state.NodesById.TryGetValue(nodeId, out node) || !IsActiveNode(node, map))
        {
            node = null;
            return false;
        }

        return true;
    }

    public static List<Comp_JointShieldNode> GetActiveNodes(Map map)
    {
        List<Comp_JointShieldNode> result = new();
        if (map == null || !StateByMapId.TryGetValue(map.uniqueID, out MapNodeState state))
        {
            return result;
        }

        List<int> staleIds = null;
        foreach (KeyValuePair<int, Comp_JointShieldNode> pair in state.NodesById)
        {
            Comp_JointShieldNode node = pair.Value;
            if (!IsActiveNode(node, map))
            {
                staleIds ??= new List<int>();
                staleIds.Add(pair.Key);
                continue;
            }

            result.Add(node);
        }

        if (staleIds != null)
        {
            for (int i = 0; i < staleIds.Count; i++)
            {
                state.NodesById.Remove(staleIds[i]);
            }
        }

        return result;
    }

    private static MapNodeState GetOrCreateState(int mapId)
    {
        if (!StateByMapId.TryGetValue(mapId, out MapNodeState state))
        {
            state = new MapNodeState();
            StateByMapId[mapId] = state;
        }

        return state;
    }

    private static bool IsActiveNode(Comp_JointShieldNode node, Map map)
    {
        return node?.parent != null
            && !node.parent.Destroyed
            && node.parent.Spawned
            && node.parent.Map == map;
    }
}
