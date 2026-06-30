using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml;
using CombatExtended;
using CombatExtended.Compatibility;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MiliraExpandedXYCE;

[HarmonyPatch(typeof(AmmoLink), nameof(AmmoLink.LoadDataFromXmlCustom))]
static class Patch_AmmoLink_LoadDataFromXmlCustom
{
    // Prefix 如果返回 false，就跳过原方法
    static bool Prefix(AmmoLink __instance, XmlNode xmlRoot)
    {
        // 只拦截我们自定义的子类
        if (__instance.GetType() == typeof(Charged_AmmoLink))
        {
            var self = (Charged_AmmoLink)__instance;
            foreach (XmlNode node in xmlRoot.ChildNodes)
            {
                switch (node.Name)
                {
                    case "ammo":
                    case "projectile":
                    case "chargedProjectile":
                    case "alteredProjectile":
                    case "alteredChargedProjectile":
                        DirectXmlCrossRefLoader.RegisterObjectWantsCrossRef(
                            self,
                            node.Name,
                            node.InnerText
                        );
                        break;
                    default:
                        break;
                }
            }
            return false; // 跳过 AmmoLink 原来的实现
        }
        // 其他 AmmoLink 还是走老逻辑
        return true;
    }
}

[HarmonyPatch(typeof(StatWorker_Caliber))]
[HarmonyPatch(nameof(StatWorker_Caliber.GetExplanationUnfinalized))]
[HarmonyPriority(Priority.Last)]
internal static class Patch_Caliber_SkipChargedReadout
{
    private static Thing Gun(StatRequest req) =>
        (req.Thing as Building_Turret)?.GetGun() ?? req.Thing;

    /*──────────────── 新 Section ────────────────*/
    private class Section
    {
        public string Indent; // 原缩进
        public string Key; // 标签关键字（例: "利器穿透"）
        public string FirstLine; // 标签行 *含数值*
        public List<string> Extra; // 后续多行数值（可为空）

        public Section(string indent, string key, string firstLine)
        {
            Indent = indent;
            Key = key;
            FirstLine = firstLine;
            Extra = new List<string>();
        }
    }

    /*───────── 把读数拆成 Section 列表 ─────────*/
    private static List<Section> ParseReadout(string readout)
    {
        var secs = new List<Section>();
        Section cur = null;

        foreach (var raw in readout.TrimEnd().Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;

            int idx = raw.IndexOf(':');
            if (idx >= 0) // 标签行
            {
                if (cur != null)
                    secs.Add(cur);

                int indentLen = raw.TakeWhile(char.IsWhiteSpace).Count();
                string indent = raw.Substring(0, indentLen);
                string key = raw.Substring(indentLen, idx - indentLen).Trim();

                cur = new Section(indent, key, raw); // 首行原样保存
            }
            else // 追加数值行
            {
                cur?.Extra.Add(raw);
            }
        }
        if (cur != null)
            secs.Add(cur);
        return secs;
    }

    /*───────── 输出一段 Section ─────────*/
    private static void PrintSection(StringBuilder sb, Section sec)
    {
        sb.AppendLine(sec.FirstLine);
        foreach (var v in sec.Extra)
            sb.AppendLine(v);
    }

    /*──────────────── 新版 AppendProjectile ────────────────*/
    private static void AppendProjectile(
        StringBuilder sb,
        Thing gun,
        ThingDef proj,
        ThingDef projCharged
    )
    {
        if (proj == null)
            return;

        // 标题
        sb.AppendLine($"{proj.LabelCap}:");

        // 解析两份读数
        var baseSecs = ParseReadout(proj.GetProjectileReadout(gun));
        var chargedSecs =
            projCharged != null
                ? ParseReadout(projCharged.GetProjectileReadout(gun))
                : new List<Section>();

        var chargedMap = chargedSecs.ToDictionary(s => s.Key);

        // “充能”前缀（可本地化）
        string chargedPrefix = "MEXY_Charged".Translate(); // 例: "充能"

        /*—— 输出 ——*/
        foreach (var sec in baseSecs)
        {
            // —— 输出普通段落
            PrintSection(sb, sec);

            // —— 充能段落（若存在）
            if (chargedMap.TryGetValue(sec.Key, out var chg))
            {
                // 把首行的 “Key:” 替换为 “充能Key:”
                string rest = chg.FirstLine.Substring(chg.FirstLine.IndexOf(':')); // 包括冒号及后续
                string chargedLine = $"{sec.Indent}{chargedPrefix}{sec.Key}{rest}";

                sb.AppendLine(chargedLine);
                foreach (var v in chg.Extra)
                    sb.AppendLine(v);
            }
        }
    }

    private static string GetLabelKey(string line)
    {
        int idxColon = line.IndexOf(':');
        if (idxColon < 0)
            return null;
        return line.Substring(0, idxColon).Trim();
    }

    private static string ToChargedLine(string original)
    {
        int indentLen = original.TakeWhile(char.IsWhiteSpace).Count();
        string indent = original.Substring(0, indentLen);
        string rest = original.Substring(indentLen);
        return $"{indent}{"MEXY_Charged".Translate()}{rest}";
    }

    private static void Postfix(StatRequest __0, ref string __result)
    {
        Thing gunThing = (__0.Thing as Building_Turret)?.GetGun() ?? __0.Thing;
        // 如果没有 instance，就用 def
        ThingDef gunDef = gunThing?.def ?? (__0.Def as ThingDef);

        // 如果这个 def 没有挂 SkipChargedReadout，就跳过
        if (gunDef?.GetModExtension<SkipChargedReadout>() == null)
            return;

        var propCharge = gunDef.GetCompProperties<CompProperties_AmmoUser>();

        var ammoSet = propCharge.ammoSet;
        if (ammoSet == null)
        {
            __result = "<?>";
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine(ammoSet.LabelCap.Resolve());
        sb.AppendLine();
        sb.AppendLine();

        foreach (var link in ammoSet.ammoTypes.OfType<Charged_AmmoLink>())
        {
            AppendProjectile(sb, gunThing, link.projectile, link.chargedProjectile);
            sb.AppendLine();
            AppendProjectile(sb, gunThing, link.alteredProjectile, link.alteredChargedProjectile);
            sb.AppendLine();
            sb.AppendLine();
        }

        __result = sb.ToString().TrimEndNewlines();
    }
}

[HarmonyPatch(typeof(AmmoUtility))]
[HarmonyPatch(
    nameof(AmmoUtility.GetExplosionArmorPenetration),
    new Type[] { typeof(ProjectileProperties) }
)]
static class Patch_AmmoUtility_GetExplosionArmorPenetration_Postfix
{
    // Postfix 在原方法执行完后调用
    static void Postfix(ProjectileProperties props, ref float __result)
    {
        if (props is ExplosiveProjectilePropertiesCE myProps)
        {
            // 覆盖原方法的返回值
            __result = myProps.armorPenetrationBlunt;
        }
    }
}
