using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AncotLibrary;
using LudeonTK;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Static
{
    /// <summary>RimWorld 调试动作入口；含 <see cref="MiliraExpandedXY.Drone.Demo.DronePathWaypointDebug"/> 与演示无人机路径注入等。</summary>
    public static class DebugTool
    {
        [DebugAction(
            "MiliraExpandedXY",
            "Export Map Pawn Armor CSV",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.Action
        )]
        private static void ExportMapPawnArmorCsv()
        {
            Map map = Find.CurrentMap;
            if (map == null)
            {
                Messages.Message("MEXY: no current map for pawn armor CSV export.", MessageTypeDefOf.RejectInput, false);
                return;
            }

            string saveFolder = GenFilePaths.SaveDataFolderPath;
            if (string.IsNullOrEmpty(saveFolder))
            {
                Messages.Message("MEXY: save data folder is unavailable for pawn armor CSV export.", MessageTypeDefOf.RejectInput, false);
                return;
            }

            string folder = Path.Combine(saveFolder, "MiliraExpandedXY");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"MapPawnArmor_{DateTime.Now:yyyyMMdd_HHmmss}.csv");

            StringBuilder csv = new();
            csv.AppendLine(
                "pawnLabel,pawnCategory,factionTechLevel,partLabel,partDef,coverage,coverageAbs,coverageAbsWithChildren,isCorePart,hasVitalTag,armorSharp,armorBlunt,armorHeat,pawnAverageArmor,pawnLethalAverageArmor"
            );

            int pawnCount = 0;
            int rowCount = 0;
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (pawn == null
                    || pawn.Dead
                    || pawn.Faction == Faction.OfPlayer
                    || pawn.RaceProps?.body?.AllParts == null
                    || pawn.health?.hediffSet == null)
                {
                    continue;
                }

                List<(BodyPartRecord part, bool isCore, bool hasVital, float sharp, float blunt, float heat)> partRows = new();
                float weightedArmor = 0f;
                float totalCoverage = 0f;
                float weightedLethalArmor = 0f;
                float totalLethalCoverage = 0f;

                foreach (BodyPartRecord part in pawn.RaceProps.body.AllParts)
                {
                    if (part?.def == null
                        || part.def.conceptual
                        || part.def.hitPoints <= 0
                        || part.coverage <= 0f
                        || pawn.health.hediffSet.PartIsMissing(part))
                    {
                        continue;
                    }

                    bool isCore = part.IsCorePart;
                    bool hasVital = part.def.tags != null
                        && (part.def.tags.Contains(BodyPartTagDefOf.ConsciousnessSource)
                            || part.def.tags.Contains(BodyPartTagDefOf.BreathingSource)
                            || part.def.tags.Contains(BodyPartTagDefOf.BloodPumpingSource)
                            || part.def.tags.Contains(BodyPartTagDefOf.BloodFiltrationSource)
                            || part.def.tags.Contains(BodyPartTagDefOf.BloodFiltrationLiver)
                            || part.def.tags.Contains(BodyPartTagDefOf.BloodFiltrationKidney));
                    float sharp = LongbowArmorPiercingUtility.GetPartPathArmor(pawn, part, StatDefOf.ArmorRating_Sharp);
                    float blunt = LongbowArmorPiercingUtility.GetPartPathArmor(pawn, part, StatDefOf.ArmorRating_Blunt);
                    float heat = LongbowArmorPiercingUtility.GetPartPathArmor(pawn, part, StatDefOf.ArmorRating_Heat);
                    float partAverage = (sharp + blunt + heat) / 3f;
                    float coverageWeight = Mathf.Max(0f, part.coverageAbs);

                    partRows.Add((part, isCore, hasVital, sharp, blunt, heat));
                    if (coverageWeight > 0f)
                    {
                        weightedArmor += partAverage * coverageWeight;
                        totalCoverage += coverageWeight;
                        if (isCore || hasVital)
                        {
                            weightedLethalArmor += partAverage * coverageWeight;
                            totalLethalCoverage += coverageWeight;
                        }
                    }
                }

                if (partRows.Count == 0)
                {
                    continue;
                }

                pawnCount++;
                float pawnAverageArmor = totalCoverage > 0f ? weightedArmor / totalCoverage : 0f;
                float pawnLethalAverageArmor = totalLethalCoverage > 0f ? weightedLethalArmor / totalLethalCoverage : 0f;
                string pawnCategory = pawn.RaceProps.Humanlike
                    ? "Human"
                    : pawn.RaceProps.IsMechanoid
                        ? "Mechanoid"
                        : pawn.RaceProps.Insect
                            ? "Insect"
                            : pawn.RaceProps.Animal
                                ? "Animal"
                                : "Other";
                string techLevel = pawn.Faction?.def?.techLevel.ToString() ?? "None";

                foreach ((BodyPartRecord part, bool isCore, bool hasVital, float sharp, float blunt, float heat) in partRows)
                {
                    csv.Append(Csv(pawn.LabelShortCap.ToString())).Append(',');
                    csv.Append(Csv(pawnCategory)).Append(',');
                    csv.Append(Csv(techLevel)).Append(',');
                    csv.Append(Csv(part.Label)).Append(',');
                    csv.Append(Csv(part.def.defName)).Append(',');
                    csv.Append(Num(part.coverage)).Append(',');
                    csv.Append(Num(part.coverageAbs)).Append(',');
                    csv.Append(Num(part.coverageAbsWithChildren)).Append(',');
                    csv.Append(isCore).Append(',');
                    csv.Append(hasVital).Append(',');
                    csv.Append(Num(sharp)).Append(',');
                    csv.Append(Num(blunt)).Append(',');
                    csv.Append(Num(heat)).Append(',');
                    csv.Append(Num(pawnAverageArmor)).Append(',');
                    csv.AppendLine(Num(pawnLethalAverageArmor));
                    rowCount++;
                }
            }

            File.WriteAllText(path, csv.ToString(), Encoding.UTF8);
            Messages.Message($"MEXY: exported pawn armor CSV ({pawnCount} pawn(s), {rowCount} row(s)).", MessageTypeDefOf.TaskCompletion, false);

            static string Csv(string value)
            {
                value ??= string.Empty;
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            }

            static string Num(float value)
            {
                return value.ToString("0.######", CultureInfo.InvariantCulture);
            }
        }

        [DebugAction(
            "MiliraExpandedXY",
            "Craft Quality Distribution Calculator",
            allowedGameStates = AllowedGameStates.Playing,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.Action
        )]
        private static void OpenCraftQualityDistributionCalculator()
        {
            Find.WindowStack.Add(new Dialog_CraftQualityDistributionCalculator());
        }

        [DebugAction(
            "MiliraExpandedXY",
            "MEXY: Edit Flight",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.Action
        )]
        private static void OpenFlightProfileEditor()
        {
            Pawn selectedPawn = null;
            foreach (object obj in Find.Selector.SelectedObjects)
            {
                if (obj is Pawn pawn)
                {
                    selectedPawn = pawn;
                    break;
                }

                if (obj is ThingWithComps twc
                    && twc.GetComp<Comp_DemoDroneRuntime>()?.OwnerThing is Pawn ownerPawn)
                {
                    selectedPawn = ownerPawn;
                    break;
                }
            }

            Find.WindowStack.Add(new Dialog_FlightProfileEditor(selectedPawn));
        }

        [DebugAction(
            "MiliraExpandedXY",
            "Void/Mech scenario progress",
            allowedGameStates = AllowedGameStates.Playing,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.Action
        )]
        private static List<DebugActionNode> VoidMechScenarioProgress()
        {
            void Adjust(bool mechTracking, float delta)
            {
                if (!ModsConfig.AnomalyActive || Current.Game == null || Find.Scenario == null)
                {
                    Messages.Message(
                        "MEXY: void/mech scenario threat is not enabled.",
                        MessageTypeDefOf.RejectInput,
                        historical: false
                    );
                    return;
                }

                foreach (ScenPart part in Find.Scenario.AllParts)
                {
                    if (part is ScenPart_VoidConcentrationThreat threat)
                    {
                        threat.DebugOffsetProgress(mechTracking, delta);
                        string target = mechTracking ? "mechanoid tracking" : "void concentration";
                        string deltaText = delta >= 0f ? "+" + delta.ToStringPercent("F0") : delta.ToStringPercent("F0");
                        float progress = mechTracking ? threat.MechTrackingProgress : threat.VoidConcentration;
                        Messages.Message(
                            $"MEXY: {target} progress {deltaText} => {progress.ToStringPercent("F0")}.",
                            MessageTypeDefOf.TaskCompletion,
                            historical: false
                        );
                        return;
                    }
                }

                Messages.Message(
                    "MEXY: void/mech scenario threat is not enabled.",
                    MessageTypeDefOf.RejectInput,
                    historical: false
                );
            }

            DebugActionNode Node(string label, bool mechTracking, float delta)
            {
                return new DebugActionNode(
                    label,
                    DebugActionType.Action,
                    delegate { Adjust(mechTracking, delta); }
                );
            }

            return new List<DebugActionNode>
            {
                Node("Void concentration +10%", false, 0.10f),
                Node("Void concentration -10%", false, -0.10f),
                Node("Mechanoid tracking +10%", true, 0.10f),
                Node("Mechanoid tracking -10%", true, -0.10f)
            };
        }

        [DebugAction(
            "MiliraExpandedXY",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.Action
        )]
        private static void CalculateAllMiliraEnergyWeaponChargeConversionRatio()
        {
            var apparelOffsets =
                new List<(float maxChargeFactor, float tickFactor, string apparel)>();
            apparelOffsets.Add((0f, 0f, "Default"));
            foreach (var apparel in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (apparel.IsApparel && apparel.equippedStatOffsets != null)
                {
                    float maxChargeFactor = 1f;
                    float tickFactor = 1f;
                    var maxChargeStat = apparel.equippedStatOffsets.Find(s =>
                        s.stat == StatDef.Named("Ancot_WeaponMaxChargeFactor")
                    );
                    if (maxChargeStat != null)
                    {
                        maxChargeFactor = maxChargeStat.value;
                    }
                    var tickStat = apparel.equippedStatOffsets.Find(s =>
                        s.stat == StatDef.Named("Ancot_WeaponChargeTickFactor")
                    );
                    if (tickStat != null)
                    {
                        tickFactor = tickStat.value;
                    }
                    if (maxChargeFactor != 1f || tickFactor != 1f)
                    {
                        apparelOffsets.Add((maxChargeFactor, tickFactor, apparel.LabelCap));
                    }
                }
            }
            var weaponDefs =
                new List<(
                    ThingDef def,
                    CompProperties compProps,
                    float baseMaxCharge,
                    float baseTick,
                    float corrFactor,
                    float resetTime
                )>();
            foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.comps != null)
                {
                    var comp = def.comps.Find(c => c is CompProperties_WeaponCharge);
                    if (comp != null && def.statBases != null)
                    {
                        float maxCharge = def.statBases.GetStatValueFromList(
                            StatDef.Named("Ancot_WeaponMaxCharge"),
                            0f
                        );
                        float tick = def.statBases.GetStatValueFromList(
                            StatDef.Named("Ancot_WeaponChargeTick"),
                            0f
                        );
                        float corr = def.statBases.GetStatValueFromList(
                            StatDef.Named("Ancot_EnergyWeaponCorrectionFactor"),
                            1f
                        );
                        float resetTime = def.statBases.GetStatValueFromList(
                            StatDef.Named("Ancot_EnergyWeaponResetTime"),
                            0f
                        );

                        if (maxCharge > 0f && tick > 0f)
                        {
                            weaponDefs.Add((def, comp, maxCharge, tick, corr, resetTime));
                        }
                    }
                }
            }
            foreach (var (def, comp, baseMax, baseTick, corrFactor, resetTime) in weaponDefs)
            {
                // 取翻译后的名称，并固定 30 字符宽度（超长会截断，可自行处理）
                //string name = def.LabelCap.Truncate(30).ToString().PadRight(30);
                string defname = def.LabelCap;
                // 如果长度超过 30，就截取前 30 个字符，否则保留全部
                string weaponshortName = defname.Length > 30 ? defname.Substring(0, 30) : defname;
                // 最后再右侧补空格到 30 长度
                string name = weaponshortName.PadRight(30);

                foreach (var (sd1, sd2, apparel) in apparelOffsets)
                {
                    // 公式
                    double numerator = Math.Sqrt(2 * (baseTick / 60 * (1 + sd2 * corrFactor))) * 5;
                    double denominator = Math.Ceiling(Math.Sqrt(baseMax * (1 + sd1 * corrFactor)));
                    double resetF = resetTime >= 1200f ? resetTime / 1200 : 1f;
                    double result =
                        denominator != 0 ? numerator / denominator * resetF : double.NaN;

                    // 准备其它字段，固定宽度并格式化到三位小数
                    string rawName = apparel;
                    // 如果长度超过 30，就截取前 30 个字符，否则保留全部
                    string shortName = rawName.Length > 30 ? rawName.Substring(0, 30) : rawName;
                    // 最后再右侧补空格到 30 长度
                    string apparelName = shortName.PadRight(30);
                    string resultStr = double.IsNaN(result)
                        ? "  NaN".PadLeft(8)
                        : result.ToString("F3").PadLeft(8);
                    string sd1Str = sd1.ToString("F2").PadLeft(6);
                    string sd2Str = sd2.ToString("F2").PadLeft(6);
                    string baseMaxStr = baseMax.ToString("F0").PadLeft(4);
                    string baseTickStr = baseTick.ToString("F0").PadLeft(6);
                    string corrStr = corrFactor.ToString("F2").PadLeft(6);

                }
            }
        }

        [DebugAction(
            "MiliraExpandedXY",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.Action
        )]
        private static void ExportApparelAndWeaponChargeToCsv()
        {
            // —— Apparel 部分 —— //
            foreach (var apparel in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (!apparel.IsApparel || apparel.equippedStatOffsets == null)
                    continue;

                // 取值，默认 1
                float maxF = 1f;
                float tickF = 1f;
                var s1 = apparel.equippedStatOffsets.Find(s =>
                    s.stat == StatDef.Named("Ancot_WeaponMaxChargeFactor")
                );
                if (s1 != null)
                    maxF = s1.value;
                var s2 = apparel.equippedStatOffsets.Find(s =>
                    s.stat == StatDef.Named("Ancot_WeaponChargeTickFactor")
                );
                if (s2 != null)
                    tickF = s2.value;

                // 只有非默认才输出
                if (maxF != 1f || tickF != 1f)
                {
                    // 避免名字里带逗号
                    string name = apparel.LabelCap.Replace(",", "");
                }
            }

            // 空行分隔

            // —— WeaponCharge ThingDef 部分 —— //
            foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.comps == null)
                    continue;
                var comp =
                    def.comps.Find(c => c is CompProperties_WeaponCharge)
                    as CompProperties_WeaponCharge;
                if (comp == null || def.statBases == null)
                    continue;

                float baseMax = def.statBases.GetStatValueFromList(
                    StatDef.Named("Ancot_WeaponMaxCharge"),
                    0f
                );
                float baseTick = def.statBases.GetStatValueFromList(
                    StatDef.Named("Ancot_WeaponChargeTick"),
                    0f
                );
                float corr = def.statBases.GetStatValueFromList(
                    StatDef.Named("Ancot_EnergyWeaponCorrectionFactor"),
                    1f
                );
                float resetTime = def.statBases.GetStatValueFromList(
                    StatDef.Named("Ancot_EnergyWeaponResetTime"),
                    0f
                );

                // 只要有任意有效值就输出
                if (baseMax > 0f || baseTick > 0f || corr != 1f || resetTime > 0f)
                {
                    string name = def.LabelCap.Replace(",", "");
                }
            }

            // 总数提示
        }

        [DebugAction(
            "MiliraExpandedXY",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.Action
        )]
        private static void ExportAllThingPrices()
        {
            foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                // 基础物品价格
                float price = def.BaseMarketValue;
                if (price <= 0f)
                    continue;

                // 英文标识（内部defName）
                string englishName = def.defName;
                // 本地化名称，游戏语言若为中文则为中文翻译
                string localName = def.LabelCap.Replace(",", "");
                // 输出到日志，保留两位小数
            }
        }

        [DebugAction(
            "MiliraExpandedXY",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.Action
        )]
        /// <summary>切换无人机路径航点世界调试绘制。</summary>
        private static void MEXY_DemoDroneTogglePathMarkers()
        {
            DronePathWaypointDebug.ShowPathMarkers = !DronePathWaypointDebug.ShowPathMarkers;
            Messages.Message(
                DronePathWaypointDebug.ShowPathMarkers
                    ? "MEXY: 无人机路径点调试显示已开启（MetaOverlays 色块，当前节点偏黄）。"
                    : "MEXY: 无人机路径点调试显示已关闭。",
                MessageTypeDefOf.TaskCompletion,
                historical: false
            );
        }

        [DebugAction(
            "MiliraExpandedXY",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.Action
        )]
        /// <summary>对当前选中的 <see cref="Comp_DemoDroneRuntime"/> 注入三折测试路径。</summary>
        private static void MEXY_DemoDroneInjectTestPath()
        {
            foreach (object obj in Find.Selector.SelectedObjects)
            {
                if (obj is ThingWithComps twc)
                {
                    Comp_DemoDroneRuntime comp = twc.GetComp<Comp_DemoDroneRuntime>();
                    if (comp != null)
                    {
                        comp.DebugApplyTestZigzagPath();
                        Messages.Message(
                            "MEXY: 已为选中演示无人机注入三折线路径（行为层下一 tick 若 ApplyFlightCommand 会取消路径）。",
                            MessageTypeDefOf.TaskCompletion,
                            historical: false
                        );
                        return;
                    }
                }
            }

            Messages.Message(
                "MEXY: 请选中带 Comp_DemoDroneRuntime 的无人机。",
                MessageTypeDefOf.RejectInput,
                historical: false
            );
        }

        [DebugAction(
            "MiliraExpandedXY",
            "ShieldCore Break: full",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.ToolMap
        )]
        private static void ShieldCoreDebugFullBreak()
        {
            if (!MouseCellOnCurrentMap(out Map map, out IntVec3 cell))
            {
                return;
            }

            Vector3 loc = cell.ToVector3Shifted();
            Defof_MEXY.MEXY_ShieldBreakExpanding.Spawn(cell, map, 1f);
            EffecterDefOf.Shield_Break.Spawn(cell, map, 1f);
            FleckMaker.Static(loc, map, FleckDefOf.ExplosionFlash, 12f);
            for (int i = 0; i < 6; i++)
            {
                FleckMaker.ThrowDustPuff(
                    loc
                        + Vector3Utility.HorizontalVectorFromAngle(Rand.Range(0, 360))
                            * Rand.Range(0.3f, 0.6f),
                    map,
                    Rand.Range(0.8f, 1.2f)
                );
            }
        }

        [DebugAction(
            "MiliraExpandedXY",
            "ShieldCore Break: MEXY_ShieldBreakExpanding",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.ToolMap
        )]
        private static void ShieldCoreDebugBreakExpanding()
        {
            if (!MouseCellOnCurrentMap(out Map map, out IntVec3 cell))
            {
                return;
            }

            Defof_MEXY.MEXY_ShieldBreakExpanding.Spawn(cell, map, 1f);
        }

        [DebugAction(
            "MiliraExpandedXY",
            "ShieldCore Break: Shield_Break",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.ToolMap
        )]
        private static void ShieldCoreDebugShieldBreak()
        {
            if (!MouseCellOnCurrentMap(out Map map, out IntVec3 cell))
            {
                return;
            }

            EffecterDefOf.Shield_Break.Spawn(cell, map, 1f);
        }

        [DebugAction(
            "MiliraExpandedXY",
            "ShieldCore Break: ExplosionFlash",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.ToolMap
        )]
        private static void ShieldCoreDebugExplosionFlash()
        {
            if (!MouseCellOnCurrentMap(out Map map, out IntVec3 cell))
            {
                return;
            }

            FleckMaker.Static(cell.ToVector3Shifted(), map, FleckDefOf.ExplosionFlash, 12f);
        }

        [DebugAction(
            "MiliraExpandedXY",
            "ShieldCore Break: ThrowDustPuff",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.ToolMap
        )]
        private static void ShieldCoreDebugThrowDustPuff()
        {
            if (!MouseCellOnCurrentMap(out Map map, out IntVec3 cell))
            {
                return;
            }

            Vector3 loc = cell.ToVector3Shifted();
            for (int i = 0; i < 6; i++)
            {
                FleckMaker.ThrowDustPuff(
                    loc
                        + Vector3Utility.HorizontalVectorFromAngle(Rand.Range(0, 360))
                            * Rand.Range(0.3f, 0.6f),
                    map,
                    Rand.Range(0.8f, 1.2f)
                );
            }
        }

        [DebugAction(
            "MiliraExpandedXY",
            "ForceDecay: spawn mech low-shield pack field",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.ToolMap
        )]
        private static void ForceDecaySpawnMechBroadshieldProjector()
        {
            if (!MouseCellOnCurrentMap(out Map map, out IntVec3 cell))
            {
                return;
            }

            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("BroadshieldProjector")
                ?? DefDatabase<ThingDef>.GetNamedSilentFail("ShieldGeneratorBullets");
            Faction faction = Faction.OfMechanoids;
            if (def == null || faction == null)
            {
                Messages.Message(
                    $"MEXY: cannot spawn debug shield. def={(def?.defName ?? "null")} faction={(faction?.def?.defName ?? "null")}.",
                    MessageTypeDefOf.RejectInput,
                    historical: false
                );
                return;
            }

            Thing thing = GenSpawn.Spawn(def, cell, map, WipeMode.Vanish);
            thing.SetFaction(faction);
            CompProjectileInterceptor interceptor = (thing as ThingWithComps)?.TryGetComp<CompProjectileInterceptor>();
            Messages.Message(
                $"MEXY: spawned mech-faction deployed low-shield at {cell}.",
                MessageTypeDefOf.TaskCompletion,
                historical: false
            );
        }

        private static bool MouseCellOnCurrentMap(out Map map, out IntVec3 cell)
        {
            map = Find.CurrentMap;
            cell = UI.MouseCell();
            if (map != null && cell.IsValid && cell.InBounds(map))
            {
                return true;
            }

            Messages.Message(
                "MEXY: invalid target cell for shield core break debug.",
                MessageTypeDefOf.RejectInput,
                historical: false
            );
            return false;
        }

        [DebugAction(
            "MiliraExpandedXY",
            "Spawn Any Fleck Here",
            allowedGameStates = AllowedGameStates.PlayingOnMap,
            category = "MiliraExpandedXY",
            actionType = DebugActionType.Action
        )]
        private static List<DebugActionNode> SpawnAnyFleckHere()
        {
            return DefDatabase<FleckDef>
                .AllDefsListForReading.Where(def => def != null)
                .OrderBy(def => def.defName)
                .Select(def =>
                    new DebugActionNode(
                        def.defName,
                        DebugActionType.ToolMap,
                        delegate
                        {
                            Map map = Find.CurrentMap;
                            IntVec3 cell = UI.MouseCell();
                            if (map == null || !cell.IsValid || !cell.InBounds(map))
                            {
                                Messages.Message(
                                    "MEXY: invalid target cell for fleck spawn.",
                                    MessageTypeDefOf.RejectInput,
                                    historical: false
                                );
                                return;
                            }

                            FleckUtilities.SpawnFleck(def, cell.ToVector3Shifted(), map);
                            Messages.Message(
                                $"MEXY: spawned fleck {def.defName} at {cell}.",
                                MessageTypeDefOf.TaskCompletion,
                                historical: false
                            );
                        }
                    )
                )
                .ToList();
        }
    }
}
