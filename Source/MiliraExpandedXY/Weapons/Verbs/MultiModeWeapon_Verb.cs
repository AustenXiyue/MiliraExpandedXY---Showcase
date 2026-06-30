using System.Reflection;
using AncotLibrary;
using MiliraExpandedXY.Apparels;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Weapons
{
    public class MultiModeWeapon_Verb : Verb_Shoot, IMultiModeVerb
    {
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

                var mode = Extension.modes[currentModeIndex];

                if (CompWeaponCharge == null)
                {
                    return mode.projectileDef;
                }

                if (EnoughCharge)
                {
                    return mode.projectileDefCharge;
                }
                else
                {
                    return mode.projectileDef;
                }
            }
        }
        public virtual bool EnoughCharge
        {
            get
            {
                if (Extension == null || currentModeIndex >= Extension.modes.Count)
                {
                    return true;
                }
                var mode = Extension.modes[currentModeIndex];
                if (CompWeaponCharge == null)
                {
                    return true;
                }
                return CompWeaponCharge.Charge > mode.chargeCostPerShot
                    || mode.chargeCostPerShot == 0;
            }
        }

        public RangeWeaponModesExtension Extension
        {
            get
            {
                if (_cachedExt == null && EquipmentSource?.def != null)
                {
                    _cachedExt = EquipmentSource.def.GetModExtension<RangeWeaponModesExtension>();
                }
                return _cachedExt;
            }
        }
        private RangeWeaponModesExtension _cachedExt;

        // 切换模式
        public void SetMode(int idx)
        {
            var ext = this.EquipmentSource?.def.GetModExtension<RangeWeaponModesExtension>();
            if (ext == null || idx < 0 || idx >= ext.modes.Count)
                return;

            // 记录当前模式索引
            currentModeIndex = idx;
            var mode = ext.modes[idx];

            // 切换到新的 VerbProperties
            this.verbProps = mode.VerbProps;
            this.verbProps.isPrimary = true;

            // —— 清除 1.6 中对 BurstShotCount 和 TicksBetweenBurstShots 的私有缓存 ——
            var verbType = typeof(Verb);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            // 对应 BurstShotCount
            verbType.GetField("cachedBurstShotCount", flags)?.SetValue(this, (int?)null);
            // 对应 TicksBetweenBurstShots
            verbType.GetField("cachedTicksBetweenBurstShots", flags)?.SetValue(this, (int?)null);

            // 重置内部状态：剩余子弹数、下次射击计时等
            this.Reset();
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

        protected override bool TryCastShot()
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
                    -Extension.modes[currentModeIndex].PsyFocusCost
                );
                if (EnoughCharge)
                {
                    Extension
                        .modes[currentModeIndex]
                        .fireEffecterCharge?.Spawn(caster, CurrentTarget.ToTargetInfo(caster.Map));
                    if (CompWeaponCharge != null)
                    {
                        CompWeaponCharge.Charge = Mathf.Max(
                            0,
                            CompWeaponCharge.Charge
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
}
