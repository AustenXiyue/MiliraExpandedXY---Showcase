using RimWorld;
using MiliraExpandedXY.Drone.Carrier;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class Hediff_DamageAbsorber : HediffWithComps
{
    public float remainingAbsorption = 500f;
    public float maxAbsorption = 500f;
    public bool invincible = false;
    public bool suppressAbsorbText = false;

    public override string SeverityLabel => invincible ? "" : string.Format("{0:0} / {1:0}", remainingAbsorption, maxAbsorption);

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref remainingAbsorption, "remainingAbsorption", 500f);
        Scribe_Values.Look(ref maxAbsorption, "maxAbsorption", 500f);
        Scribe_Values.Look(ref invincible, "invincible", false);
        Scribe_Values.Look(ref suppressAbsorbText, "suppressAbsorbText", false);
    }
    
    public virtual bool CheckPreAbsorbDamage(DamageInfo dinfo)
    {
        if (invincible)
        {
            // Drone personal shield will later translate absorbed damage into drone energy drain.
            if (pawn.Spawned && !suppressAbsorbText)
            {
                MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "Invincible!", Color.yellow, 2f);
            }
            return true;
        }
        
        if (remainingAbsorption <= 0f || dinfo.Amount <= 0f)
            return false;
        
        float absorbed = dinfo.Amount;
        remainingAbsorption -= absorbed;
        
        if (pawn.Spawned && !suppressAbsorbText)
        {
            MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "Absorbed: " + absorbed.ToString("F0"), Color.blue, 2f);
        }
        
        if (remainingAbsorption <= 0f)
        {
            pawn.health.RemoveHediff(this);
        }
        
        return true;
    }
    
    //public override string GetTooltip(Pawn pawn, bool showHediffSource)
    //{
    //    string baseTooltip = base.GetTooltip(pawn, showHediffSource);
    //    
    //    if (invincible)
    //    {
    //        return baseTooltip + "\n" + "Currently in invincible state";
    //    }
    //    
    //    return baseTooltip + "\n" + $"Remaining absorption: {remainingAbsorption:F0}/{maxAbsorption:F0}";
    //}
}

public class Hediff_DronePersonalShield : Hediff_DamageAbsorber
{
    public const float DamagePerEnergy = 10f;
    public const float HardenedMaxBillableDamagePerHit = 100f;

    public bool hardeningEnabled;
    public int maintainerOwnerPawnId = -1;
    public int maintainerDroneThingId = -1;
    public float maintainerCombatEfficiency = 1f;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref hardeningEnabled, "hardeningEnabled", false);
        Scribe_Values.Look(ref maintainerOwnerPawnId, "maintainerOwnerPawnId", -1);
        Scribe_Values.Look(ref maintainerDroneThingId, "maintainerDroneThingId", -1);
        Scribe_Values.Look(ref maintainerCombatEfficiency, "maintainerCombatEfficiency", 1f);
    }

    public override bool CheckPreAbsorbDamage(DamageInfo dinfo)
    {
        if (!invincible)
        {
            return base.CheckPreAbsorbDamage(dinfo);
        }

        if (dinfo.Amount > 0f)
        {
            if (maintainerOwnerPawnId > 0
                && maintainerDroneThingId > 0
                && pawn?.Map?.mapPawns?.AllPawnsSpawned != null)
            {
                Pawn ownerPawn = null;
                System.Collections.Generic.IReadOnlyList<Pawn> allPawns = pawn.Map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < allPawns.Count; i++)
                {
                    if (allPawns[i]?.thingIDNumber == maintainerOwnerPawnId)
                    {
                        ownerPawn = allPawns[i];
                        break;
                    }
                }

                float combatEfficiency = Mathf.Max(0.01f, maintainerCombatEfficiency);
                float billableDamage = hardeningEnabled
                    ? Mathf.Min(Mathf.Max(0f, dinfo.Amount), HardenedMaxBillableDamagePerHit)
                    : Mathf.Max(0f, dinfo.Amount);
                float energyCost = billableDamage / (DamagePerEnergy * combatEfficiency);
                if (energyCost > 0f
                    && ownerPawn != null
                    && DroneCarrierUtility.TryFindCarrierEntryForDrone(
                        ownerPawn,
                        maintainerDroneThingId,
                        out IDroneCarrier carrier,
                        out _)
                    && carrier?.State != null)
                {
                    carrier.State.currentEnergy -= energyCost;
                }
            }

            remainingAbsorption = Mathf.Max(0f, remainingAbsorption - dinfo.Amount);
        }

        if (pawn.Spawned && !suppressAbsorbText)
        {
            MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "Invincible!", Color.yellow, 2f);
        }

        if (remainingAbsorption <= 0f)
        {
            pawn.health.RemoveHediff(this);
        }

        return true;
    }
}
