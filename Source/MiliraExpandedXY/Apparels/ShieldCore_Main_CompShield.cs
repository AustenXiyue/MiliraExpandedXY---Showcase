using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY.Apparels;

[StaticConstructorOnStartup]
public class ShieldCore_Main_CompShield : CompShield
{
    private const int MaxShieldHits = 8;
    private const int DefaultHitLifeTicks = 27;
    private const float DefaultHitStrength = 1f;
    private const float DefaultHitRadiusRadians = 0.28f;
    private const float DefaultHitFeatherRadians = 0.075f;
    private const float DefaultHitRingWidthRadians = 0.055f;
    private const float VisualHitRadiusScale = 0.9f;
    private const float VisualDrawSizeScale = 1.35f;

    private static readonly float DefaultHitSectorHalfAngleRadians = 58f * Mathf.Deg2Rad;

    private Vector3 impactAngleVect;

    private int lastAbsorbDamageTick = -9999;
    private readonly List<ShieldCoreHit> shieldHits = new(MaxShieldHits);
    private readonly Vector4[] hitDirs = new Vector4[MaxShieldHits];
    private readonly Vector4[] hitData = new Vector4[MaxShieldHits];
    private readonly Vector4[] hitTangents = new Vector4[MaxShieldHits];
    private int activeHitCount;

    internal float boostCooldown = 0f;
    internal float boostDuration = 0f;
    internal bool neuroLinked = false;

    //public float EnergyMax =>
    //    parent.GetStatValue(StatDefOf.EnergyShieldEnergyMax) * (boostDuration >= 1 ? 2 : 1);
    internal float EnergyMax =>
        parent.GetStatValue(StatDefOf.EnergyShieldEnergyMax)
        * (boostDuration >= 1 ? 2 : (boostCooldown >= 1 ? 0.1f : 1));

    internal float EnergyGainPerTick =>
        parent.GetStatValue(StatDefOf.EnergyShieldRechargeRate)
        / 60f
        * (boostCooldown >= 1 && boostDuration <= 1 ? 0.1f : 1);

    //public float EnergyGainPerTick =>
    //    parent.GetStatValue(StatDefOf.EnergyShieldRechargeRate) * (boostCooldown >= 1 ? 0 : 1);
    internal new CompProperties_ShieldCore_Main Props => (CompProperties_ShieldCore_Main)props;

    private struct ShieldCoreHit
    {
        public Vector3 Dir;
        public Vector3 Tangent;
        public int AgeTicks;
        public int LifeTicks;
        public float Strength;
        public float RadiusRadians;
        public float FeatherRadians;
        public float RingWidthRadians;
        public float SectorHalfAngleRadians;
    }

    public override void CompDrawWornExtras()
    {
        if (base.IsApparel)
        {
            Draw();
        }
    }

    private void Draw()
    {
        if (base.ShieldState == ShieldState.Active && base.ShouldDisplay)
        {
            float num = base.Props.maxDrawSize;
            Vector3 offset = Vector3.zero;
            int num2 = Find.TickManager.TicksGame - lastAbsorbDamageTick;
            if (num2 < 8)
            {
                float num3 = (float)(8 - num2) / 8f * 0.05f;
                offset += impactAngleVect * num3;
                num -= num3;
            }

            FillHitArrays();
            PawnShieldBubbleDrawer.DrawShieldCoreBubble(
                base.PawnOwner,
                num * VisualDrawSizeScale,
                offset,
                Props.hexShieldPalette,
                hitDirs,
                hitData,
                hitTangents,
                activeHitCount,
                Props.barColor
            );
        }
    }

    public override void CompTick()
    {
        if (PawnOwner == null)
        {
            energy = 0f;
        }
        else if (ShieldState == ShieldState.Resetting)
        {
            ticksToReset--;
            if (ticksToReset <= 0)
            {
                Reset();
            }
        }
        else if (ShieldState == ShieldState.Active)
        {
            energy += EnergyGainPerTick;
            if (energy > EnergyMax)
            {
                energy = EnergyMax;
            }
        }
        //boostCooldown--;
        //boostDuration--;
        if (boostDuration > 0)
        {
            boostDuration--;
        }
        else
        {
            boostCooldown--;
            if (boostCooldown < 0)
            {
                boostCooldown = 0f;
            }
            neuroLinked = false;
        }

        TickShieldHits();
    }

    private void AbsorbedDamage(DamageInfo dinfo)
    {
        SoundDefOf.EnergyShield_AbsorbDamage.PlayOneShot(
            new TargetInfo(base.PawnOwner.Position, base.PawnOwner.Map)
        );
        impactAngleVect = Vector3Utility.HorizontalVectorFromAngle(dinfo.Angle);
        Vector3 loc = base.PawnOwner.TrueCenter() + impactAngleVect.RotatedBy(180f) * 0.5f;
        AddShieldHit(loc, impactAngleVect);
        float num = Mathf.Min(10f, 2f + dinfo.Amount / 10f);
        FleckMaker.Static(loc, base.PawnOwner.Map, FleckDefOf.ExplosionFlash, num);
        int num2 = (int)num;
        for (int i = 0; i < num2; i++)
        {
            FleckMaker.ThrowDustPuff(loc, base.PawnOwner.Map, Rand.Range(0.8f, 1.2f));
        }
        lastAbsorbDamageTick = Find.TickManager.TicksGame;
        KeepDisplaying();
    }

    private void AddShieldHit(Vector3 worldHitPoint, Vector3 worldDirection)
    {
        if (PawnOwner == null)
        {
            return;
        }

        if (shieldHits.Count >= MaxShieldHits)
        {
            int oldestIndex = 0;
            float oldestAge = -1f;
            for (int i = 0; i < shieldHits.Count; i++)
            {
                ShieldCoreHit hit = shieldHits[i];
                float age = hit.LifeTicks > 0 ? hit.AgeTicks / (float)hit.LifeTicks : 1f;
                if (age > oldestAge)
                {
                    oldestAge = age;
                    oldestIndex = i;
                }
            }

            shieldHits.RemoveAt(oldestIndex);
        }

        Vector3 center = PawnOwner.Drawer.DrawPos;
        float drawSize = base.Props.maxDrawSize * VisualDrawSizeScale;
        float radius = Mathf.Max(0.01f, drawSize * 0.5f);
        Vector2 p = new((worldHitPoint.x - center.x) / radius, (worldHitPoint.z - center.z) / radius);
        Vector3 horizontalDirection = worldDirection.Yto0();
        if (horizontalDirection.sqrMagnitude > 1e-6f)
        {
            p = new Vector2(-horizontalDirection.x, -horizontalDirection.z).normalized * VisualHitRadiusScale;
        }
        else if (p.sqrMagnitude < 1e-6f)
        {
            p = Vector2.up * VisualHitRadiusScale;
        }

        float maxRadius = Mathf.Min(0.999f, VisualHitRadiusScale);
        if (p.sqrMagnitude > maxRadius * maxRadius)
        {
            p = p.normalized * maxRadius;
        }

        float z = Mathf.Sqrt(Mathf.Max(0f, 1f - Vector2.Dot(p, p)));
        Vector3 dir = new(p.x, p.y, z);
        dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;

        Vector3 tangent = p.sqrMagnitude > 1e-6f ? new Vector3(p.x, p.y, 0f) : Vector3.right;
        tangent = Vector3.ProjectOnPlane(tangent.normalized, dir);
        if (tangent.sqrMagnitude < 1e-6f)
        {
            tangent = Vector3.ProjectOnPlane(Vector3.up, dir);
        }

        shieldHits.Add(new ShieldCoreHit
        {
            Dir = dir,
            Tangent = tangent.normalized,
            AgeTicks = 0,
            LifeTicks = DefaultHitLifeTicks,
            Strength = DefaultHitStrength,
            RadiusRadians = DefaultHitRadiusRadians,
            FeatherRadians = DefaultHitFeatherRadians,
            RingWidthRadians = DefaultHitRingWidthRadians,
            SectorHalfAngleRadians = DefaultHitSectorHalfAngleRadians
        });
    }

    private void TickShieldHits()
    {
        if (shieldHits.Count == 0)
        {
            return;
        }

        for (int i = shieldHits.Count - 1; i >= 0; i--)
        {
            ShieldCoreHit hit = shieldHits[i];
            hit.AgeTicks++;
            if (hit.AgeTicks >= hit.LifeTicks)
            {
                shieldHits.RemoveAt(i);
            }
            else
            {
                shieldHits[i] = hit;
            }
        }
    }

    private void FillHitArrays()
    {
        for (int i = 0; i < MaxShieldHits; i++)
        {
            hitDirs[i] = Vector4.zero;
            hitData[i] = Vector4.zero;
            hitTangents[i] = Vector4.zero;
        }

        activeHitCount = Mathf.Min(shieldHits.Count, MaxShieldHits);
        for (int i = 0; i < activeHitCount; i++)
        {
            ShieldCoreHit hit = shieldHits[i];
            float remaining = hit.LifeTicks > 0 ? Mathf.Clamp01(1f - hit.AgeTicks / (float)hit.LifeTicks) : 0f;
            float fade = remaining * remaining * (3f - 2f * remaining);
            float strength = Mathf.Max(0f, hit.Strength) * fade;
            hitDirs[i] = new Vector4(hit.Dir.x, hit.Dir.y, hit.Dir.z, strength);
            hitData[i] = new Vector4(hit.RadiusRadians, hit.FeatherRadians, hit.RingWidthRadians, hit.SectorHalfAngleRadians);
            hitTangents[i] = new Vector4(hit.Tangent.x, hit.Tangent.y, hit.Tangent.z, 0f);
        }
    }

    private void Break()
    {
        Defof_MEXY.MEXY_ShieldBreakExpanding.SpawnAttached(parent, parent.MapHeld, 1);
        float scale = Mathf.Lerp(base.Props.minDrawSize, base.Props.maxDrawSize, energy);
        EffecterDefOf.Shield_Break.SpawnAttached(parent, parent.MapHeld, scale);
        FleckMaker.Static(
            base.PawnOwner.TrueCenter(),
            base.PawnOwner.Map,
            FleckDefOf.ExplosionFlash,
            12f
        );
        for (int i = 0; i < 6; i++)
        {
            FleckMaker.ThrowDustPuff(
                base.PawnOwner.TrueCenter()
                    + Vector3Utility.HorizontalVectorFromAngle(Rand.Range(0, 360))
                        * Rand.Range(0.3f, 0.6f),
                base.PawnOwner.Map,
                Rand.Range(0.8f, 1.2f)
            );
        }
        energy = 0f;
        shieldHits.Clear();
        activeHitCount = 0;
        ticksToReset = Props.startingTicksToReset;
    }

    public void RefillToFull()
    {
        energy = EnergyMax;
    }

    public void SetBoostDuration(int duration)
    {
        boostDuration = duration;
    }

    public void SetCooldown(int cooldown)
    {
        boostCooldown = cooldown;
    }

    public void DecreaseCooldown(int cooldown)
    {
        boostCooldown -= cooldown;
        if (boostCooldown < 0)
        {
            boostCooldown = 0f;
        }
    }

    private void Reset()
    {
        if (base.PawnOwner.Spawned)
        {
            SoundDefOf.EnergyShield_Reset.PlayOneShot(
                new TargetInfo(base.PawnOwner.Position, base.PawnOwner.Map)
            );
            FleckMaker.ThrowLightningGlow(base.PawnOwner.TrueCenter(), base.PawnOwner.Map, 3f);
        }
        ticksToReset = -1;
        energy = Props.energyOnReset;
    }

    public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
    {
        absorbed = false;
        if (
            base.ShieldState != ShieldState.Active
            || base.PawnOwner == null
            || dinfo.Def == DamageDefOf.SurgicalCut
        )
        {
            return;
        }
        if (dinfo.Def == DamageDefOf.Extinguish || dinfo.Def == DamageDefOf.EMP)
        {
            AbsorbedDamage(dinfo);
            absorbed = true;
            return;
        }
        float energyLoss = Mathf.Min(
            dinfo.Amount * base.Props.energyLossPerDamage,
            Props.maxEnergyCostPerHit
        );
        energy -= energyLoss;
        if (energy < 0f)
        {
            Break();
        }
        else
        {
            AbsorbedDamage(dinfo);
        }
        absorbed = true;
    }

    public void ConsumeEnergyFromDamage(float damageAmount)
    {
        if (ShieldState != ShieldState.Active || PawnOwner == null)
        {
            return;
        }
        float energyLoss = Mathf.Min(
            damageAmount * Props.energyLossPerDamage,
            Props.maxEnergyCostPerHit
        );
        energy -= energyLoss;
        if (energy < 0f)
        {
            Break();
        }
    }

    public void SetEnergy(float energy)
    {
        this.energy = energy;
    }

    public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
    {
        yield break;
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        yield break;
    }
}

public class CompProperties_ShieldCore_Main : CompProperties_Shield
{
    public int boostDurationTicks = 15000;
    public int boostCooldownTicks = 60000;
    public HediffDef shieldBoostHediff;
    public Color barColor = new Color(0.2f, 0.4f, 0.6f);
    public float maxEnergyCostPerHit = 0.5f;
    public ShieldCoreHexShieldPalette hexShieldPalette = ShieldCoreHexShieldPalette.Tuning;

    public CompProperties_ShieldCore_Main()
    {
        compClass = typeof(ShieldCore_Main_CompShield);
    }
}

public enum ShieldCoreHexShieldPalette
{
    Tuning,
    Resonance
}
