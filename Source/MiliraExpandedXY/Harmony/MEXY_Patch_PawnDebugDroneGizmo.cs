using System;
using System.Collections.Generic;
using HarmonyLib;
using MiliraExpandedXY;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Demo;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Harmony;

[HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
public static class MEXY_Patch_PawnDebugDroneGizmo
{
    private const float JointShieldGizmoOrder = 10f;

    [HarmonyPostfix]
    private static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
    {
        if (__instance == null)
        {
            return;
        }

        __result = AppendDebugGizmo(__result, __instance);
    }

    private static IEnumerable<Gizmo> AppendDebugGizmo(IEnumerable<Gizmo> source, Pawn pawn)
    {
        if (source != null)
        {
            foreach (Gizmo gizmo in source)
            {
                yield return gizmo;
            }
        }

        bool hasDroneCarrier = DroneCarrierUtility.HasAnyCarrier(pawn);

        if (!hasDroneCarrier && pawn.Map != null && pawn.Spawned)
        {
            bool hasShieldHubDrones = DemoDronePawnCommandUtility.FindOwnedShieldNodeHubDrones(pawn).Count > 0;
            List<Thing> shieldSubgroupDrones = DemoDronePawnCommandUtility.FindOwnedShieldNodeSubgroupDrones(pawn);
            bool hasShieldSubgroupDrones = shieldSubgroupDrones.Count > 0;
            if (hasShieldHubDrones)
            {
                yield return new Command_DualAction
                {
                    defaultLabel = "Shield Node",
                    defaultDesc = "Left-click: order shield node hub drones to create a shield node.\nRight-click: order shield node hub drones to dismiss their shield node.",
                    Order = JointShieldGizmoOrder,
                    action = () => DemoDronePawnCommandUtility.OpenJointShieldCreateNodeMenu(pawn),
                    rightClickAction = () => DemoDronePawnCommandUtility.OpenJointShieldDismissNodeMenu(pawn)
                };
            }

            if (hasShieldSubgroupDrones)
            {
                yield return new Command_DualAction
                {
                    defaultLabel = "Shield Support",
                    defaultDesc = "Left-click: order shield node support drones to join an existing shield node.\nRight-click: order shield node support drones to leave their shield node.",
                    Order = JointShieldGizmoOrder + 1f,
                    action = () => DemoDronePawnCommandUtility.OpenJointShieldJoinNodeMenu(pawn),
                    rightClickAction = () => DemoDronePawnCommandUtility.OpenJointShieldLeaveSupportMenu(pawn)
                };

                yield return new Command_Action
                {
                    defaultLabel = "Auto Join",
                    defaultDesc = "Open shield support auto-join controls.",
                    Order = JointShieldGizmoOrder + 2f,
                    action = () => DemoDronePawnCommandUtility.OpenJointShieldAutoJoinMenu(pawn)
                };
            }
        }

        if (!Prefs.DevMode || pawn.Map == null || !pawn.Spawned)
        {
            yield break;
        }

        if (DebugSettings.godMode)
        {
            yield return new Command_Action
            {
                defaultLabel = "MEXY: Kill Efficiency",
                defaultDesc = "Open a bullet kill-efficiency calculator using this pawn's current body, apparel, armor, and health.",
                action = () => Find.WindowStack.Add(new Dialog_KillEfficiencyCalculator(pawn))
            };

            CodexEntryRuntime codexEntry = ResolveCodexEntryForPawn(pawn);
            Command_Action lightCodexEntry = new Command_Action
            {
                defaultLabel = "MEXY: Light Codex Entry",
                defaultDesc = codexEntry == null
                    ? "No Codex entry was found for this pawn kind or race."
                    : $"Mark this pawn's Codex entry as discovered: {codexEntry.label ?? codexEntry.entryId}.",
                action = () => LightCodexEntryForPawn(pawn)
            };
            if (codexEntry == null)
                lightCodexEntry.Disable("No matching Codex entry.");
            yield return lightCodexEntry;
        }

    }

    private sealed class Command_DualAction : Command_Action
    {
        public Action rightClickAction;

        public override void ProcessInput(Event ev)
        {
            if (ev?.button == 1 && rightClickAction != null)
            {
                rightClickAction();
                return;
            }

            base.ProcessInput(ev);
        }
    }

    private static CodexEntryRuntime ResolveCodexEntryForPawn(Pawn pawn)
    {
        if (pawn == null || Current.Game == null)
            return null;
        CodexManager manager = Current.Game.GetComponent<CodexManager>();
        if (manager == null)
            return null;

        CodexEntryRuntime raceMatch = null;
        foreach (CodexEntryRuntime entry in manager.AllEntries())
        {
            if (entry == null)
                continue;
            if (pawn.kindDef != null
                && entry.sourceType == CodexEntrySourceType.PawnKindDef
                && entry.sourceDef == pawn.kindDef)
            {
                return entry;
            }
            if (raceMatch == null
                && pawn.def != null
                && entry.sourceType == CodexEntrySourceType.ThingDef
                && entry.sourceDef == pawn.def)
            {
                raceMatch = entry;
            }
        }

        return raceMatch;
    }

    private static void LightCodexEntryForPawn(Pawn pawn)
    {
        CodexEntryRuntime entry = ResolveCodexEntryForPawn(pawn);
        if (entry == null)
        {
            Messages.Message(
                "[MEXY Codex] No matching Codex entry was found for this pawn.",
                MessageTypeDefOf.RejectInput,
                false
            );
            return;
        }

        CodexManager manager = Current.Game?.GetComponent<CodexManager>();
        if (manager == null)
        {
            Messages.Message(
                "[MEXY Codex] CodexManager is not available.",
                MessageTypeDefOf.RejectInput,
                false
            );
            return;
        }

        bool discovered = manager.NotifyEntryDiscovered(
            entry.entryId,
            pawn.Map?.Biome?.defName,
            entry.sourceDefName ?? pawn.kindDef?.defName ?? pawn.def?.defName
        );
        Messages.Message(
            discovered
                ? $"[MEXY Codex] Discovered: {entry.label ?? entry.entryId}."
                : $"[MEXY Codex] Failed to discover: {entry.label ?? entry.entryId}.",
            discovered ? MessageTypeDefOf.TaskCompletion : MessageTypeDefOf.RejectInput,
            false
        );
    }

}
