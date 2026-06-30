using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class AllParts_DamageWorker_AddInjury : NoEffect_DamageWorker_AddInjury
{
    public override DamageResult Apply(DamageInfo dinfo, Thing thing)
    {
        if (!(thing is Pawn pawn))
        {
            return base.Apply(dinfo, thing);
        }

        return ApplyToPawnAllParts(dinfo, pawn);
    }

    private DamageResult ApplyToPawnAllParts(DamageInfo dinfo, Pawn pawn)
    {
        if (dinfo.Amount <= 0f)
        {
            return new DamageResult();
        }

        if (!DebugSettings.enablePlayerDamage && pawn.Faction == Faction.OfPlayer)
        {
            return new DamageResult();
        }

        DamageResult damageResult = new DamageResult();
        damageResult.totalDamageDealt = 0f;
        damageResult.wounded = false;
        damageResult.hitThing = pawn;
        damageResult.parts = new List<BodyPartRecord>();
        damageResult.hediffs = new List<Hediff>();

        // 获取所有可以受伤的身体部位
        List<BodyPartRecord> allParts = new List<BodyPartRecord>();
        GetAllValidBodyParts(pawn.RaceProps.body.corePart, allParts);

        // 对每个部位施加相同的伤害（无视护甲）
        foreach (BodyPartRecord part in allParts)
        {
            if (pawn.health.hediffSet.GetPartHealth(part) > 0f)
            {
                // 创建针对特定部位的伤害信息，无视护甲
                DamageInfo partDinfo = new DamageInfo(
                    dinfo.Def,
                    dinfo.Amount,
                    dinfo.ArmorPenetrationInt,
                    dinfo.Angle,
                    dinfo.Instigator,
                    part,
                    dinfo.Weapon,
                    dinfo.Category,
                    dinfo.IntendedTarget
                );
                
                // 设置无视护甲
                partDinfo.SetIgnoreArmor(true);

                // 应用伤害到特定部位
                DamageResult partResult = ApplyDamageToSinglePart(partDinfo, pawn, part);
                
                // 合并结果
                if (partResult.wounded)
                {
                    damageResult.wounded = true;
                }
                
                damageResult.totalDamageDealt += partResult.totalDamageDealt;
                
                if (partResult.parts != null)
                {
                    damageResult.parts.AddRange(partResult.parts);
                }
                
                if (partResult.hediffs != null)
                {
                    damageResult.hediffs.AddRange(partResult.hediffs);
                }

                // 检查是否爆头（如果是头部）
                if (IsHeadshot(partDinfo, pawn, part))
                {
                    damageResult.headshot = true;
                }
            }
        }

        // 应用特殊效果
        if (damageResult.wounded)
        {
            ApplySpecialEffectsToAllParts(pawn, damageResult.totalDamageDealt, dinfo, damageResult);
        }

        return damageResult;
    }

    private void GetAllValidBodyParts(BodyPartRecord part, List<BodyPartRecord> result)
    {
        if (part != null && CanPartBeDamaged(part))
        {
            result.Add(part);
            
            if (part.parts != null)
            {
                foreach (BodyPartRecord childPart in part.parts)
                {
                    GetAllValidBodyParts(childPart, result);
                }
            }
        }
    }

    private bool CanPartBeDamaged(BodyPartRecord part)
    {
        // 检查部位是否可以被伤害
        if (part == null || part.def == null)
            return false;
            
        // 排除一些不应该被直接伤害的部位
        // 这些通常是抽象的或内部的部位
        if (part.def.conceptual)
            return false;
            
        // 排除一些特定的不可伤害部位
        // 基于部位标签来判断
        if (part.def.tags != null)
        {
            // 排除一些内部或抽象部位
            foreach (var tag in part.def.tags)
            {
                if (tag.defName == "MetabolismSource" || 
                    tag.defName == "BloodPumpingSource" ||
                    tag.defName == "BreathingSource")
                {
                    // 这些是重要的功能性部位，但检查是否真的不能被伤害
                    // 实际上这些部位通常是可以被伤害的
                    continue;
                }
            }
        }
        
        // 检查部位是否有足够的覆盖率
        // 覆盖率为0的部位通常是抽象的
        if (part.coverage <= 0f)
            return false;
            
        // 检查部位是否有健康值
        // 这是最重要的检查
        return part.def.hitPoints > 0;
    }

    private DamageResult ApplyDamageToSinglePart(DamageInfo dinfo, Pawn pawn, BodyPartRecord part)
    {
        DamageResult result = new DamageResult();
        result.parts = new List<BodyPartRecord>();
        result.hediffs = new List<Hediff>();

        float partHealth = pawn.health.hediffSet.GetPartHealth(part);
        if (partHealth <= 0f)
        {
            return result;
        }

        float actualDamage = Mathf.Min(dinfo.Amount, partHealth);
        
        // 创建伤害
        HediffDef hediffDef = HealthUtility.GetHediffDefFromDamage(dinfo.Def, pawn, part);
        Hediff hediff = HediffMaker.MakeHediff(hediffDef, pawn, part);
        hediff.Severity = actualDamage;
        
        // 应用伤害 Hediff
        pawn.health.AddHediff(hediff, part, dinfo, result);
        
        result.parts.Add(part);
        result.hediffs.Add(hediff);
        result.totalDamageDealt = actualDamage;
        result.wounded = true;
        result.hitThing = pawn;

        return result;
    }

    private bool IsHeadshot(DamageInfo dinfo, Pawn pawn, BodyPartRecord part)
    {
        return part.groups != null && 
               part.groups.Contains(BodyPartGroupDefOf.FullHead) && 
               dinfo.Def.ExternalViolenceFor(pawn);
    }

    protected virtual void ApplySpecialEffectsToAllParts(Pawn pawn, float totalDamage, DamageInfo dinfo, DamageResult result)
    {
        // 这里可以添加特殊效果，比如震荡、流血等
        // 基类的特殊效果处理
    }
}
