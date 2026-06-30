using System.Collections.Generic;
using System.Linq;
using System.Text;
using AncotLibrary;
using CombatExtended;
using MiliraExpandedXY.Weapons;
using RimWorld;
using Verse;

namespace MiliraExpandedXYCE;

/// <summary>
/// WeaponCharge - 多模式 & 充能版（单栏显示）
/// </summary>
public class MultiModeCE_CompWeaponCharge : CompWeaponCharge
{
    
}

/* 保持 CompProperties 派生不变 */
public class CompProperties_MultiModeWeaponChargeCE : CompProperties_WeaponCharge
{
    public CompProperties_MultiModeWeaponChargeCE()
    {
        compClass = typeof(MultiModeCE_CompWeaponCharge);
    }
    public override IEnumerable<StatDrawEntry> SpecialDisplayStats(StatRequest req)
    {
        // 这里 req.Thing 可能为 null，所以直接用 req.Def
        var def = req.Def as ThingDef;
        if (def == null)
            yield break;

        var ext = def.GetModExtension<RangeWeaponModesCEExtension>();
        if (ext == null || ext.modes.NullOrEmpty())
            yield break;

        var sb = new StringBuilder();
        foreach (RangeVerbModeCE mode in ext.modes)
        {
            var v = mode.VerbProps as VerbPropertiesCE;
            sb.AppendLine($"{mode.Label.Translate()}({mode.Tag.Translate()}):");
            sb.AppendLine($"    {"MEXY_PsyfocusCostPerShot".Translate(mode.PsyFocusCost.ToString("P1"))}");
            sb.AppendLine($"    {"MEXY_ChargeCostPerShot".Translate(mode.chargeCostPerShot.ToString())}");
            if (v.ammoConsumedPerShotCount != 1)
                sb.AppendLine($"    {"MEXY_AmmoCostPerShot".Translate(v.ammoConsumedPerShotCount.ToString())}");
            if (mode.useAlteredProjectile)
                sb.AppendLine($"    {"MEXY_UseAlteredProjectile".Translate()}");
            if (v.burstShotCount != 1)
            {
                sb.AppendLine($"    {"MEXY_BurstCount".Translate(v.burstShotCount.ToString())}");
                sb.AppendLine($"    {"MEXY_TickPerBurst".Translate((v.ticksBetweenBurstShots / 60f).ToString("F1") + "MEXY_Second".Translate())}");
            }
            sb.AppendLine($"    {"MEXY_Warmup".Translate(v.warmupTime.ToString() + "MEXY_Second".Translate())}");
            sb.AppendLine($"    {"MEXY_Range".Translate(v.range.ToString())}");
            sb.AppendLine($"    {"MEXY_Recoil".Translate(v.recoilAmount.ToString())}");
            sb.AppendLine();
        }

        yield return new StatDrawEntry(
            StatCategoryDefOf.Weapon_Ranged,
            "MEXY_MultiShootMode".Translate(),
            ext.modes.Count.ToString(),
            sb.ToString().TrimEnd(),
            5700
        );
    }
}
