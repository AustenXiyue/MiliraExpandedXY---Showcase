using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class MiracleRegeneration_Hediff : HediffWithComps
{
    private float hpRemaining = 100;

    private float hpCapacity = 100;

    public override string SeverityLabel =>
        string.Format("{0:0} / {1:0}{2}", hpRemaining, hpCapacity, "HP".Translate());

    public override bool ShouldRemove => hpRemaining <= 0f;

    public float GetRemainingHp() => hpRemaining;

    public float GetHpCapacity() => hpCapacity;

    public void SetHpCapacity(float amount) => hpCapacity = amount;

    public void SetHpRemaining(float amount) => hpRemaining = amount;

    public void AddHpCapacity(float amount) => hpCapacity += amount;

    public void AddHpRemaining(float amount) =>
        hpRemaining = Mathf.Min(hpRemaining + amount, hpCapacity);

    public override void Notify_Regenerated(float hp)
    {
        hpRemaining = Mathf.Max(hpRemaining - hp, 0f);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref hpRemaining, "hpRemaining", 0f);
        Scribe_Values.Look(ref hpCapacity, "hpCapacity", 0f);
    }
}
