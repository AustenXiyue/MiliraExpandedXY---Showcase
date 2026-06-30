using System.Collections.Generic;
using System.Text;
using AncotLibrary;
using MiliraExpandedXY.Weapons;
using RimWorld;
using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// WeaponCharge - 多模式 & 充能版（单栏显示）
/// </summary>
public class MultiMode_CompWeaponCharge : CompWeaponCharge
{
}

/* 保持 CompProperties 派生不变 */
public class CompProperties_MultiModeWeaponCharge : CompProperties_WeaponCharge
{
    public CompProperties_MultiModeWeaponCharge()
    {
        compClass = typeof(MultiMode_CompWeaponCharge);
    }

    public override IEnumerable<StatDrawEntry> SpecialDisplayStats(StatRequest req)
    {
        if (req.Def is not ThingDef def)
            yield break;

        var ext = def.GetModExtension<RangeWeaponModesExtension>();
        if (ext == null || ext.modes.NullOrEmpty())
            yield break;

        var sb = new StringBuilder();
        foreach (var mode in ext.modes)
        {
            // --- 标题（模式名） ---
            sb.AppendLine(mode.Label.Translate() + $"({mode.Tag.Translate()})" + ":");

            // --- 数值 ---
            sb.AppendLine($"    {"MEXY_PsyfocusCostPerShot".Translate(mode.PsyFocusCost.ToString("P1"))}");
            sb.AppendLine($"    {"MEXY_ChargeCostPerShot".Translate(mode.chargeCostPerShot.ToString())}");

            VerbProperties v = mode.VerbProps;
            if (v.burstShotCount != 1)
            {
                sb.AppendLine($"    {"MEXY_BurstCount".Translate(v.burstShotCount.ToString())}");
                sb.AppendLine(
                    $"    {"MEXY_TickPerBurst".Translate((v.ticksBetweenBurstShots / 60f).ToString("F1") + "MEXY_Second".Translate())}"
                );
            }
            sb.AppendLine(
                $"    {"MEXY_Warmup".Translate(v.warmupTime.ToString() + "MEXY_Second".Translate())}"
            );
            sb.AppendLine($"    {"MEXY_Range".Translate(v.range.ToString())}");

            // 原始 projectile
            AppendProjectileInfoStatic(sb, "MEXY_Projectile".Translate(), mode.projectileDef, req.Thing);

            // 充能 projectile（若有）
            AppendProjectileInfoStatic(
                sb,
                "MEXY_ProjectileCharged".Translate(),
                mode.projectileDefCharge,
                req.Thing
            );

            sb.AppendLine(); // 空行分隔模式
        }

        yield return new StatDrawEntry(
            StatCategoryDefOf.Weapon,
            "MEXY_MultiShootMode".Translate(), // 左侧标签
            ext.modes.Count.ToString(),
            sb.ToString().TrimEnd(), // 详情
            5700 // 排序
        );
    }

    /* 静态帮助方法：写 projectile 主属性（用于研究面板预览） */
    private static void AppendProjectileInfoStatic(StringBuilder sb, string tag, ThingDef proj, Thing weapon)
    {
        if (proj == null)
            return;

        var p = proj.projectile;
        sb.AppendLine($"    {tag}:");
        sb.AppendLine(
            $"        {"MEXY_DamageAmount".Translate($"{p.GetDamageAmount(weapon)} ({p.damageDef?.label ?? "-"})")}"
        );
        sb.AppendLine(
            $"        {"MEXY_Penetration".Translate(p.GetArmorPenetration(weapon).ToStringPercent())}"
        );
        sb.AppendLine(
            $"        {"MEXY_ProjectileSpeed".Translate(p.speed == 999 ? "MEXY_ProjectInstantHit".Translate() : p.speed.ToString())}"
        );
    }
}
