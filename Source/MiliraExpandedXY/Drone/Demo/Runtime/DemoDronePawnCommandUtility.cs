using System;
using System.Collections.Generic;
using MiliraExpandedXY;
using MiliraExpandedXY.Drone.Decision.Tactics;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Demo;

/// <summary>开发/调试：枚举带 <see cref="CompProperties_DemoDroneRuntime"/> 的 ThingDef 并在宿主附近生成无人机。</summary>
public static class DemoDronePawnCommandUtility
{
    private static List<ThingDef> demoDroneDefsCached;

    /// <summary>扫描 DefDatabase 缓存所有 Demo 无人机 ThingDef。</summary>
    public static List<ThingDef> AllDemoDroneThingDefs()
    {
        if (demoDroneDefsCached != null)
        {
            return demoDroneDefsCached;
        }

        demoDroneDefsCached = new List<ThingDef>();
        foreach (ThingDef d in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (d?.comps == null)
            {
                continue;
            }

            for (int i = 0; i < d.comps.Count; i++)
            {
                if (d.comps[i] is CompProperties_DemoDroneRuntime)
                {
                    demoDroneDefsCached.Add(d);
                    break;
                }
            }
        }

        return demoDroneDefsCached;
    }

    public static List<ThingDef> EditorAddableDemoDroneThingDefs()
    {
        List<ThingDef> allDefs = AllDemoDroneThingDefs();
        List<ThingDef> result = new();
        for (int i = 0; i < allDefs.Count; i++)
        {
            ThingDef def = allDefs[i];
            if (def?.comps == null)
            {
                continue;
            }

            for (int j = 0; j < def.comps.Count; j++)
            {
                if (def.comps[j] is CompProperties_DemoDroneRuntime props && props.allowEditorDroneListAdd)
                {
                    bool researchComplete = true;
                    List<ResearchProjectDef> prerequisites = def.researchPrerequisites;
                    for (int k = 0; prerequisites != null && k < prerequisites.Count; k++)
                    {
                        if (prerequisites[k] != null && !prerequisites[k].IsFinished)
                        {
                            researchComplete = false;
                            break;
                        }
                    }

                    if (!researchComplete)
                    {
                        break;
                    }

                    result.Add(def);
                    break;
                }
            }
        }

        result.Sort((a, b) => string.Compare(
            a?.LabelCap.ToString(),
            b?.LabelCap.ToString(),
            StringComparison.OrdinalIgnoreCase
        ));
        return result;
    }

    /// <summary>在宿主附近生成无人机并 <see cref="Comp_DemoDroneRuntime.BindOwner"/>；确保调试 Hediff。</summary>
    public static Thing SpawnDemoDroneNear(Pawn owner, ThingDef droneDef)
    {
        if (owner?.Map == null || !owner.Spawned || droneDef == null)
        {
            return null;
        }

        IntVec3 spawnCell = CellFinder.RandomClosewalkCellNear(owner.Position, owner.Map, 2);
        Thing drone = ThingMaker.MakeThing(droneDef);
        GenSpawn.Spawn(drone, spawnCell, owner.Map, WipeMode.Vanish);

        Comp_DemoDroneRuntime runtimeComp = drone.TryGetComp<Comp_DemoDroneRuntime>();
        runtimeComp?.BindOwner(owner);

        EnsureDebugDroneCommandHediff(owner);
        return drone;
    }

    /// <summary>若缺失则添加 <see cref="Defof_MEXY.MEXY_DebugDroneCommandLink"/>，用于显示调试 Gizmo。</summary>
    public static void EnsureDebugDroneCommandHediff(Pawn pawn)
    {
        if (pawn == null || pawn.Dead || pawn.health?.hediffSet == null)
        {
            return;
        }

        HediffDef linkDef = Defof_MEXY.MEXY_DebugDroneCommandLink;
        if (linkDef == null)
        {
            return;
        }

        if (pawn.health.hediffSet.HasHediff(linkDef))
        {
            return;
        }

        BodyPartRecord part = pawn.health.hediffSet.GetBrain();
        if (part == null)
        {
            return;
        }

        Hediff hediff = HediffMaker.MakeHediff(linkDef, pawn, part);
        pawn.health.AddHediff(hediff, part);
    }

    /// <summary>在地图上查找已生成且 <see cref="Comp_DemoDroneRuntime.OwnerThing"/> 为 <paramref name="owner"/> 的演示无人机。</summary>
    public static List<Thing> FindOwnedSpawnedDemoDrones(Pawn owner)
    {
        List<Thing> list = new();
        if (owner?.Map == null || !owner.Spawned)
        {
            return list;
        }

        owner.Map.GetComponent<MapComponent_DemoDroneRuntimeCache>()?.AppendOwnedSpawnedDrones(owner, list);

        return list;
    }

    public static List<Thing> FindOwnedShieldNodeProjectionDrones(Pawn owner, bool requireManualTactic = false)
    {
        List<Thing> drones = FindOwnedSpawnedDemoDrones(owner);
        List<Thing> result = new();
        for (int i = 0; i < drones.Count; i++)
        {
            Thing drone = drones[i];
            if (JointShieldNodeUtility.IsShieldNodeProjectionDrone(drone, requireManualTactic))
            {
                result.Add(drone);
            }
        }

        return result;
    }

    public static List<Thing> FindOwnedShieldNodeHubDrones(Pawn owner)
    {
        List<Thing> drones = FindOwnedSpawnedDemoDrones(owner);
        List<Thing> result = new();
        for (int i = 0; i < drones.Count; i++)
        {
            Thing drone = drones[i];
            if (drone?.TryGetComp<Comp_DemoDroneRuntime>()?.HasManualShieldNodeProjectionDecisionUnit() == true)
            {
                result.Add(drone);
            }
        }

        return result;
    }

    public static List<Thing> FindOwnedShieldNodeSubgroupDrones(Pawn owner)
    {
        List<Thing> drones = FindOwnedSpawnedDemoDrones(owner);
        List<Thing> result = new();
        for (int i = 0; i < drones.Count; i++)
        {
            Thing drone = drones[i];
            if (drone?.TryGetComp<Comp_DemoDroneRuntime>()?.HasAutoShieldNodeProjectionDecisionUnit() == true)
            {
                result.Add(drone);
            }
        }

        return result;
    }

    /// <summary>
    /// 销毁地图上所有 <see cref="Comp_DemoDroneRuntime.OwnerThing"/> 为 <paramref name="owner"/> 的演示无人机；
    /// 随后移除 <see cref="Defof_MEXY.MEXY_DebugDroneCommandLink"/>（若存在）。
    /// </summary>
    /// <returns>销毁前找到的无人机数量。</returns>
    public static int DestroyAllOwnedSpawnedDemoDrones(Pawn owner)
    {
        if (owner == null)
        {
            return 0;
        }

        List<Thing> drones = FindOwnedSpawnedDemoDrones(owner);
        int count = drones.Count;
        for (int i = 0; i < drones.Count; i++)
        {
            Thing t = drones[i];
            if (t != null && !t.Destroyed)
            {
                t.Destroy(DestroyMode.Vanish);
            }
        }

        RemoveDebugDroneCommandLinkIfPresent(owner);
        return count;
    }

    /// <summary>移除调试用无人机指令连接 Hediff（若存在）。</summary>
    public static void RemoveDebugDroneCommandLinkIfPresent(Pawn pawn)
    {
        if (pawn?.health?.hediffSet == null)
        {
            return;
        }

        HediffDef linkDef = Defof_MEXY.MEXY_DebugDroneCommandLink;
        if (linkDef == null)
        {
            return;
        }

        Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(linkDef);
        if (h != null)
        {
            pawn.health.RemoveHediff(h);
        }
    }

    /// <summary>弹出浮动菜单以选中宿主名下某一架无人机。</summary>
    public static void OpenSelectDroneFloatMenu(Pawn pawn)
    {
        List<Thing> drones = FindOwnedSpawnedDemoDrones(pawn);
        if (drones.Count == 0)
        {
            Messages.Message("[MEXY DroneDemo] 当前无已生成且绑定的无人机。", MessageTypeDefOf.RejectInput, false);
            return;
        }

        List<FloatMenuOption> opts = new(drones.Count);
        foreach (Thing drone in drones)
        {
            Thing d = drone;
            string label = d.LabelCap + "  #" + d.thingIDNumber;
            opts.Add(
                new FloatMenuOption(
                    label,
                    () =>
                    {
                        Find.Selector.ClearSelection();
                        Find.Selector.Select(d);
                    }
                )
            );
        }

        Find.WindowStack.Add(new FloatMenu(opts));
    }

    public static void OpenBehaviorEditorFloatMenu(Pawn pawn)
    {
        List<Thing> drones = FindOwnedSpawnedDemoDrones(pawn);
        if (drones.Count == 0)
        {
            Messages.Message("[MEXY DroneDemo] 褰撳墠娌℃湁鍙紪鎺掔殑鏃犱汉鏈恒€?", MessageTypeDefOf.RejectInput, false);
            return;
        }

        Find.WindowStack.Add(new Dialog_DroneBehaviorEditor(pawn));
    }

    public static void OpenJointShieldCreateNodeMenu(Pawn pawn)
    {
        List<Thing> drones = FindOwnedShieldNodeHubDrones(pawn);
        if (drones.Count == 0)
        {
            Messages.Message("No shield node hub drones available.", MessageTypeDefOf.RejectInput, false);
            return;
        }

        List<FloatMenuOption> options = new(drones.Count);
        for (int i = 0; i < drones.Count; i++)
        {
            Thing drone = drones[i];
            List<Thing> selectedDrones = new() { drone };
            options.Add(
                new FloatMenuOption(
                    JointShieldDroneMenuLabel(drone),
                    () => BeginJointShieldTargeting(selectedDrones, previewExistingNode: false),
                    mouseoverGuiAction: _ => DrawJointShieldDroneHoverMarkers(selectedDrones)
                )
            );
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    public static void OpenJointShieldJoinNodeMenu(Pawn pawn)
    {
        List<Thing> drones = FindOwnedShieldNodeSubgroupDrones(pawn);
        if (drones.Count == 0)
        {
            Messages.Message("No shield node support drones available.", MessageTypeDefOf.RejectInput, false);
            return;
        }

        List<FloatMenuOption> options = new(drones.Count + 1)
        {
            new FloatMenuOption(
                "All shield support drones",
                () => BeginJointShieldTargeting(drones, previewExistingNode: true),
                mouseoverGuiAction: _ => DrawJointShieldDroneHoverMarkers(drones)
            )
        };
        for (int i = 0; i < drones.Count; i++)
        {
            Thing drone = drones[i];
            List<Thing> selectedDrones = new() { drone };
            options.Add(
                new FloatMenuOption(
                    JointShieldDroneMenuLabel(drone, includeAutoJoinState: true),
                    () => BeginJointShieldTargeting(selectedDrones, previewExistingNode: true),
                    mouseoverGuiAction: _ => DrawJointShieldDroneHoverMarkers(selectedDrones)
                )
            );
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    public static void OpenJointShieldDismissNodeMenu(Pawn pawn)
    {
        OpenJointShieldLeaveRoleMenu(
            FindOwnedShieldNodeHubDrones(pawn),
            "No shield node hub drones available.",
            null,
            includeAutoJoinState: false
        );
    }

    public static void OpenJointShieldLeaveSupportMenu(Pawn pawn)
    {
        OpenJointShieldLeaveRoleMenu(
            FindOwnedShieldNodeSubgroupDrones(pawn),
            "No shield node support drones available.",
            "All shield support drones",
            includeAutoJoinState: true
        );
    }

    public static void OpenJointShieldAutoJoinMenu(Pawn pawn)
    {
        List<Thing> drones = FindOwnedShieldNodeSubgroupDrones(pawn);
        if (drones.Count == 0)
        {
            Messages.Message("No shield node support drones available.", MessageTypeDefOf.RejectInput, false);
            return;
        }

        List<FloatMenuOption> options = new(drones.Count + 2);
        AddJointShieldAutoJoinOptions(options, drones);
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static void OpenJointShieldLeaveRoleMenu(List<Thing> drones, string emptyMessage, string allLabel, bool includeAutoJoinState)
    {
        if (drones.Count == 0)
        {
            Messages.Message(emptyMessage, MessageTypeDefOf.RejectInput, false);
            return;
        }

        List<FloatMenuOption> options = new(drones.Count + (string.IsNullOrWhiteSpace(allLabel) ? 0 : 1));
        if (!string.IsNullOrWhiteSpace(allLabel))
        {
            options.Add(
                new FloatMenuOption(
                    allLabel,
                    () => IssueJointShieldLeave(drones),
                    mouseoverGuiAction: _ => DrawJointShieldDroneHoverMarkers(drones)
                )
            );
        }

        for (int i = 0; i < drones.Count; i++)
        {
            Thing drone = drones[i];
            List<Thing> selectedDrones = new() { drone };
            options.Add(
                new FloatMenuOption(
                    JointShieldDroneMenuLabel(drone, includeAutoJoinState),
                    () => IssueJointShieldLeave(selectedDrones),
                    mouseoverGuiAction: _ => DrawJointShieldDroneHoverMarkers(selectedDrones)
                )
            );
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static string JointShieldDroneMenuLabel(Thing drone, bool includeAutoJoinState = false)
    {
        Comp_DemoDroneRuntime runtime = drone?.TryGetComp<Comp_DemoDroneRuntime>();
        int nodeId = runtime?.CurrentJointShieldNodeId ?? 0;
        string state = nodeId > 0 ? $"Node {nodeId}" : "Idle";
        if (includeAutoJoinState && runtime?.HasAutoShieldNodeProjectionDecisionUnit() == true)
        {
            state += runtime.JointShieldAutoJoinEnabled ? " / Auto Join: On" : " / Auto Join: Off";
        }

        return $"{drone.LabelCap} - {state}";
    }

    private static void AddJointShieldAutoJoinOptions(List<FloatMenuOption> options, List<Thing> drones)
    {
        bool anyEnabled = false;
        bool anyDisabled = false;
        for (int i = 0; i < drones.Count; i++)
        {
            Comp_DemoDroneRuntime runtime = drones[i]?.TryGetComp<Comp_DemoDroneRuntime>();
            if (runtime?.JointShieldAutoJoinEnabled == true)
            {
                anyEnabled = true;
            }
            else if (runtime != null)
            {
                anyDisabled = true;
            }
        }

        if (anyDisabled)
        {
            options.Add(
                new FloatMenuOption(
                    "Enable auto join: all shield support drones",
                    () => SetJointShieldAutoJoin(drones, true),
                    mouseoverGuiAction: _ => DrawJointShieldDroneHoverMarkers(drones)
                )
            );
        }

        if (anyEnabled)
        {
            options.Add(
                new FloatMenuOption(
                    "Disable auto join: all shield support drones",
                    () => SetJointShieldAutoJoin(drones, false),
                    mouseoverGuiAction: _ => DrawJointShieldDroneHoverMarkers(drones)
                )
            );
        }

        for (int i = 0; i < drones.Count; i++)
        {
            Thing drone = drones[i];
            Comp_DemoDroneRuntime runtime = drone?.TryGetComp<Comp_DemoDroneRuntime>();
            if (runtime == null)
            {
                continue;
            }

            List<Thing> selectedDrones = new() { drone };
            bool enable = !runtime.JointShieldAutoJoinEnabled;
            options.Add(
                new FloatMenuOption(
                    (enable ? "Enable auto join: " : "Disable auto join: ") + JointShieldDroneMenuLabel(drone, includeAutoJoinState: true),
                    () => SetJointShieldAutoJoin(selectedDrones, enable),
                    mouseoverGuiAction: _ => DrawJointShieldDroneHoverMarkers(selectedDrones)
                )
            );
        }
    }

    private static void BeginJointShieldTargeting(List<Thing> drones, bool previewExistingNode)
    {
        Find.Targeter.BeginTargeting(
            new TargetingParameters
            {
                canTargetLocations = true,
                canTargetBuildings = false,
                canTargetItems = false,
                canTargetPawns = false
            },
            target =>
            {
                if (!target.IsValid || !target.Cell.IsValid)
                {
                    return;
                }

                for (int i = 0; i < drones.Count; i++)
                {
                    drones[i]?.TryGetComp<Comp_DemoDroneRuntime>()?.SetJointShieldCreateOrJoinCommand(target.Cell);
                }
            },
            target =>
            {
                if (!previewExistingNode)
                {
                    return;
                }

                if (!target.IsValid || !target.Cell.IsValid)
                {
                    return;
                }

                for (int i = 0; i < drones.Count; i++)
                {
                    Thing drone = drones[i];
                    Comp_DemoDroneRuntime runtime = drone?.TryGetComp<Comp_DemoDroneRuntime>();
                    if (runtime == null || runtime.CurrentJointShieldNodeId > 0 || drone.Map == null)
                    {
                        continue;
                    }

                    int ownerPawnThingId = runtime.OwnerThing is Pawn ownerPawn ? ownerPawn.thingIDNumber : -1;
                    if (JointShieldNodeUtility.TryFindBestCoveringNode(
                            drone.Map,
                            target.Cell,
                            ownerPawnThingId,
                            75f,
                            7.5f,
                            out Comp_JointShieldNode targetNode)
                        && !targetNode.IsFull)
                    {
                        GenDraw.DrawRadiusRing(targetNode.parent.Position, targetNode.Radius, Color.yellow);
                        return;
                    }
                }
            },
            targetValidator: null,
            caster: null,
            actionWhenFinished: null,
            mouseAttachment: null,
            playSoundOnAction: true,
            onGuiAction: null,
            onUpdateAction: null
        );
    }

    private static void DrawJointShieldDroneHoverMarkers(List<Thing> drones)
    {
        MapComponent_JointShieldNodeOverlay.NotifyHoveredDrones(Find.CurrentMap, drones);
    }

    private static void IssueJointShieldLeave(List<Thing> drones)
    {
        for (int i = 0; i < drones.Count; i++)
        {
            drones[i]?.TryGetComp<Comp_DemoDroneRuntime>()?.SetJointShieldLeaveCommand();
        }
    }

    private static void SetJointShieldAutoJoin(List<Thing> drones, bool enabled)
    {
        for (int i = 0; i < drones.Count; i++)
        {
            drones[i]?.TryGetComp<Comp_DemoDroneRuntime>()?.SetJointShieldAutoJoinEnabled(enabled);
        }
    }
}
