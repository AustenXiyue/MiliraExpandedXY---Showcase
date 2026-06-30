using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class DamageAbsorber_CompUseEffect : CompUseEffect
{
    CompProperties_DamageAbsorber Props => props as CompProperties_DamageAbsorber;

    public override void DoEffect(Pawn pawn)
    {
        if (pawn == null || !pawn.Spawned)
            return;
        if (Props == null || Props.hediffDef == null)
            return;
        Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(Props.hediffDef);
        if (hediff == null)
        {
            hediff = HediffMaker.MakeHediff(Props.hediffDef, pawn);
            if (hediff is Hediff_DamageAbsorber absorber)
            {
                // 第一次使用，设置初始吸收量
                float initialAbsorption = Props.absorptionToAdd;
                absorber.maxAbsorption = initialAbsorption;
                absorber.remainingAbsorption = initialAbsorption;
                if (Props.grantInvincibility)
                {
                    absorber.invincible = true;
                }
            }
            if (Props.bodyPart != null)
            {
                BodyPartRecord bodyPartRecord = pawn
                    .RaceProps.body.GetPartsWithDef(Props.bodyPart)
                    .FirstOrFallback();
                if (bodyPartRecord != null)
                {
                    pawn.health.AddHediff(hediff, bodyPartRecord);
                }
            }
            else
            {
                pawn.health.AddHediff(hediff);
            }
        }
        else
        {
            if (hediff is Hediff_DamageAbsorber absorber)
            {
                // 直接叠加吸收量
                absorber.maxAbsorption += Props.absorptionToAdd;
                absorber.remainingAbsorption += Props.absorptionToAdd;
                
                // 如果设置了给予无敌效果
                if (Props.grantInvincibility)
                {
                    absorber.invincible = true;
                }
            }
        }
    }

    public override AcceptanceReport CanBeUsedBy(Pawn p)
    {
        if (p == null || !p.Spawned)
            return false;
        if (Props == null || Props.hediffDef == null)
            return false;
        return true;
    }
}

public class CompProperties_DamageAbsorber : CompProperties_UseEffect
{
    public HediffDef hediffDef;
    public BodyPartDef bodyPart;
    public float absorptionToAdd = 500f;
    public bool grantInvincibility = false;

    public CompProperties_DamageAbsorber()
    {
        compClass = typeof(DamageAbsorber_CompUseEffect);
    }
}
