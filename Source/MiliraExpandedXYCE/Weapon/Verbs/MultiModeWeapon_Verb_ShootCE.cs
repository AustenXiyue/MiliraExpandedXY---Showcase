using System.Drawing.Printing;
using AncotLibrary;
using CombatExtended;
using MiliraExpandedXY;
using MiliraExpandedXY.Apparels;
using MiliraExpandedXY.Weapons;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXYCE;

public class MultiModeWeapon_Verb_ShootCE : Verb_ShootCE, IMultiModeVerb
{
    public bool initialized = false;
    public override float EffectiveRange
    {
        get
        {
            float r = base.EffectiveRange;

            float frac = r % 1f;

            if (Mathf.Approximately(frac, 0f))
            {
                return r + 0.1f;
            }
            return r;
        }
    }
    private int currentModeIndex = 0;
    public int CurrentModeIndex => currentModeIndex;
    public CompWeaponCharge CompWeaponCharge => EquipmentSource.GetComp<CompWeaponCharge>();
    public override ThingDef Projectile
    {
        get
        {
            if (Extension == null || currentModeIndex >= Extension.modes.Count)
            {
                return base.Projectile;
            }
            var mode = Extension.modes[currentModeIndex] as RangeVerbModeCE;
            AmmoLink ammoLink = CompAmmo?.Props.ammoSet.ammoTypes?.FirstOrDefault(x =>
                x.ammo == CompAmmo.CurrentAmmo
            );
            if (ammoLink == null)
            {
                return base.Projectile;
            }
            if (ammoLink is not Charged_AmmoLink chargedAmmoLink)
            {
                return ammoLink.projectile;
            }
            else
            {
                if (mode.useAlteredProjectile)
                {
                    if (EnoughCharge)
                    {
                        return chargedAmmoLink.alteredChargedProjectile
                            ?? chargedAmmoLink.alteredProjectile;
                    }
                    else
                    {
                        return chargedAmmoLink.alteredProjectile;
                    }
                }
                else
                {
                    if (EnoughCharge)
                    {
                        return chargedAmmoLink.chargedProjectile ?? ammoLink.projectile;
                    }
                    else
                    {
                        return ammoLink.projectile;
                    }
                }
            }
        }
    }
    public virtual bool EnoughCharge
    {
        get
        {
            if (Extension == null || currentModeIndex >= Extension.modes.Count)
            {
                return false;
            }
            var mode = Extension.modes[currentModeIndex];
            if (CompWeaponCharge == null)
            {
                return false;
            }
            return CompWeaponCharge.charge > mode.chargeCostPerShot || mode.chargeCostPerShot == 0;
        }
    }

    public RangeWeaponModesExtension Extension
    {
        get
        {
            if (_cachedExt == null && EquipmentSource?.def != null)
            {
                _cachedExt = EquipmentSource.def.GetModExtension<RangeWeaponModesCEExtension>();
            }
            return _cachedExt;
        }
    }
    private RangeWeaponModesExtension _cachedExt;

    // 切换模式
    public void SetMode(int idx)
    {
        var ext = Extension;
        if (ext == null || idx < 0 || idx >= ext.modes.Count)
            return;
        currentModeIndex = idx;
        var mode = ext.modes[idx];
        verbProps = mode.VerbProps;
        verbProps.isPrimary = true;
        CasterPawn?.stances?.SetStance(new Stance_Mobile());
        Reset();
    }

    public override void VerbTickCE()
    {
        if (!initialized)
        {
            initialized = true;
            if (Extension != null && Extension.modes.Count > 0)
            {
                SetMode(0);
            }
        }
        base.VerbTickCE();
    }

    public override bool TryStartCastOn(
        LocalTargetInfo castTarg,
        LocalTargetInfo destTarg,
        bool surpriseAttack = false,
        bool canHitNonTargetPawns = true,
        bool preventFriendlyFire = false,
        bool nonInterruptingSelfCast = false
    )
    {
        if (Extension == null || currentModeIndex >= Extension.modes.Count)
        {
            SetMode(0);
            return false;
        }

        return base.TryStartCastOn(
            castTarg,
            destTarg,
            surpriseAttack,
            canHitNonTargetPawns,
            preventFriendlyFire,
            nonInterruptingSelfCast
        );
    }

    public override bool TryCastShot()
    {
        if (
            CasterPawn?.psychicEntropy.CurrentPsyfocus
                < Extension.modes[currentModeIndex].PsyFocusCost
            && Extension.modes[currentModeIndex].PsyFocusCost > 0
        )
        {
            SetMode(0);
            return false;
        }
        bool castSuccess = base.TryCastShot();
        if (castSuccess)
        {
            CasterPawn.psychicEntropy.OffsetPsyfocusDirectly(
                Extension.modes[currentModeIndex].PsyFocusCost
            );
            if (EnoughCharge)
            {
                Extension
                    .modes[currentModeIndex]
                    .fireEffecterCharge?.Spawn(caster, CurrentTarget.ToTargetInfo(caster.Map));
                if (CompWeaponCharge != null)
                {
                    CompWeaponCharge.charge = Mathf.Max(
                        0,
                        CompWeaponCharge.charge
                            - Extension.modes[currentModeIndex].chargeCostPerShot
                    );
                }
            }
            else
            {
                Extension
                    .modes[currentModeIndex]
                    .fireEffecter?.Spawn(caster, CurrentTarget.ToTargetInfo(caster.Map));
            }
        }
        return castSuccess;
    }
}
