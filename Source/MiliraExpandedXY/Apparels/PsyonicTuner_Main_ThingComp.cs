// PsyonicTuner_Main_ThingComp.cs
// ────────────────────────────────────────────────────────────────────────────────
// 万能灵能调谐器（Psyonic Tuner）
//
// 功能：
// • 储存自身 Charge，并按阈值持续补给：
//     - Pawn Psyfocus     (↑) | Entropy (↓)
//     - Weapon Charge     (Primary 远程 & 近战)
//     - Shield Energy     (自定义护盾)
// • 所有补给都会 **消耗本组件 Charge**
// • 转换比率由 CompProperties_PsyonicTuner 提供，XML 中可单独调节
//
//   ratioPsyfocus  : 1  → 1 Charge  → +1 %Psyfocus
//   ratioEntropy   : 4  → 1 Charge  → −4 Entropy
//   ratioWeapon    : 2  → 1 Charge  → +2 WeaponCharge
//   ratioShield    : 1  → 1 Charge  → +1 ShieldEnergy
// ────────────────────────────────────────────────────────────────────────────────

using System.Collections.Generic;
using AncotLibrary;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Apparels
{
    /*──────────────────────────────
     *   CompProperties
     *────────────────────────────*/
    public class CompProperties_PsyonicTuner : CompProperties
    {
        public float ratioPsyfocus = 1f; // Charge ➞ +%Psyfocus
        public float ratioEntropy = 8f; // Charge ➞ -Entropy
        public float ratioShield = 0.2f; // Charge ➞ +ShieldEnergy
        public int fullTunedTicks = 900000; // 60000 ticks = 1000 seconds = 16.67 minutes = a game day, therefore 900000 ticks = 15 game days, which is a season

        public CompProperties_PsyonicTuner()
        {
            compClass = typeof(PsyonicTuner_Main_ThingComp);
        }
    }

    /*──────────────────────────────
     *   Main ThingComp
     *────────────────────────────*/
    public class PsyonicTuner_Main_ThingComp : ThingComp, IEquipmentChangeListener
    {
        /*──────── 快捷访问 ────────*/
        internal CompProperties_PsyonicTuner Props => (CompProperties_PsyonicTuner)props;
        private Pawn Pawn => ResolvePawn();
        private ShieldCore_Main_CompShield shieldC;
        private int shieldLastDetectTick = -1;
        private ShieldCore_Main_CompShield Shield
        {
            get
            {
                int curTick = Find.TickManager.TicksGame;
                if (curTick - shieldLastDetectTick > 3600)
                {
                    shieldC = PawnCompCacheUtil.GetEquipmentCacheComp(Pawn, ref shieldC);
                    shieldLastDetectTick = curTick;
                }
                return shieldC;
            }
        }

        /*──────── 运行期数据 ────────*/
        private float _charge;

        /*──────── 阈值设置 ────────*/
        internal float regenThreshold = 1f;
        internal float entropyThreshold = 0f;
        internal float weaponThreshold = 0.5f;
        internal float shieldThreshold = 0.5f;

        internal bool enableRegen = false;
        internal bool enableEntropy = false;
        internal bool enableWeapon = false;
        internal bool enableShield = false;

        /*──────── 调谐器规格 ────────*/
        internal float weaponChargeRatioForDisplay = 0f;
        internal int maxLevelTicks => Props.fullTunedTicks;
        internal float wearedTicks = 0;
        internal float MaxCharge =>
            (int)parent.GetStatValue(Defof_MEXY.MEXY_PsyonicTunerMaxCharge)
            * (0.25f + wearedTicks / maxLevelTicks * 0.75f);
        internal float ChargeRate
        {
            get
            {
                float TunerRate = parent.GetStatValue(Defof_MEXY.MEXY_PsyonicTunerChargeRate);
                float baseRate;
                if (Pawn == null)
                    baseRate = 0f;
                else if (Pawn.jobs?.curDriver is JobDriver_Meditate driver)
                {
                    float focusGain = MeditationUtility.PsyfocusGainPerTick(
                        Pawn,
                        driver.Focus.Thing
                    );
                    baseRate = focusGain;
                    if (Pawn.psychicEntropy.CurrentPsyfocus > 0.99f)
                    {
                        baseRate *= 3f;
                    }
                    else
                    {
                        baseRate *= 2f;
                    }
                }
                else
                {
                    baseRate = Pawn.GetStatValue(StatDefOf.MeditationFocusGain) / 60000f;
                }

                return TunerRate * baseRate * 60f * 100f;
            }
        }

        internal int ChargeInterval => 60;

        internal float Charge
        {
            get => _charge;
            set => _charge = Mathf.Clamp(value, 0f, MaxCharge);
        }

        internal Color BarColor => new(0.35f, 0.35f, 0.20f);

        /*──────────────────────────────
         *  序列化
         *────────────────────────────*/
        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref _charge, "chargeInt", 0f);
            Scribe_Values.Look(ref wearedTicks, "wearedTicks", 0);

            Scribe_Values.Look(ref regenThreshold, "regenTh", 0.5f);
            Scribe_Values.Look(ref entropyThreshold, "entropyTh", 0.5f);
            Scribe_Values.Look(ref weaponThreshold, "weaponTh", 0.5f);
            Scribe_Values.Look(ref shieldThreshold, "shieldTh", 0.5f);

            // 新键
            Scribe_Values.Look(ref enableRegen, "enRegen", false, true);
            Scribe_Values.Look(ref enableEntropy, "enEntropy", false, true);
            Scribe_Values.Look(ref enableWeapon, "enWeapon", false, true);
            Scribe_Values.Look(ref enableShield, "enShield", false, true);
        }

        /*──────────────────────────────
         *  Tick
         *────────────────────────────*/
        public override void CompTick()
        {
            base.CompTick();
            if (Pawn == null)
                return;

            wearedTicks = Mathf.Min(
                wearedTicks + (Pawn.jobs?.curDriver is JobDriver_Meditate ? 5 : 1),
                maxLevelTicks
            );
            if (parent.IsHashIntervalTick(ChargeInterval))
            {
                Charge = Mathf.Min(Charge + ChargeRate, MaxCharge);
                MaintainPsyfocus();
                MaintainWeapon();
                MaintainShield();
            }
        }

        /*──────────────────────────────
         *  Psyfocus / Entropy
         *────────────────────────────*/
        private void MaintainPsyfocus()
        {
            if (Pawn.psychicEntropy == null)
                return;
            if (!enableRegen && !enableEntropy)
                return;

            float targetPsyRatio = regenThreshold;
            float targetEntRatio = entropyThreshold;

            /*—— Psyfocus ——*/
            if (enableRegen)
            {
                float curPsy = Pawn.psychicEntropy.CurrentPsyfocus;
                if (curPsy < targetPsyRatio)
                {
                    float needPsy = (targetPsyRatio - curPsy) * 100f; // 转成百分比
                    float needTuner = needPsy / Props.ratioPsyfocus;
                    float spent = Spend(needTuner);
                    Pawn.psychicEntropy.OffsetPsyfocusDirectly(spent * Props.ratioPsyfocus / 100f);
                }
            }

            /*—— Entropy ——*/
            if (enableEntropy)
            {
                float curEnt = Pawn.psychicEntropy.EntropyValue;
                float maxEnt = Pawn.psychicEntropy.MaxEntropy;
                float targetEnt = targetEntRatio * maxEnt;

                if (curEnt > targetEnt)
                {
                    float toRemove = curEnt - targetEnt;
                    float needTuner = toRemove / Props.ratioEntropy;
                    float spent = Spend(needTuner);
                    Pawn.psychicEntropy.TryAddEntropy(-spent * Props.ratioEntropy);
                }
            }
        }

        /*──────────────────────────────
         *  Weapon Charge
         *────────────────────────────*/
        private void MaintainWeapon()
        {
            if (Pawn.equipment?.Primary is not ThingWithComps primary)
                return;

            var comp = primary.GetComp<CompWeaponCharge>();
            if (comp == null)
                return;

            float weaponChargeCost = primary.GetStatValue(Defof_MEXY.MEXY_EnergyRefillCost);
            if (weaponChargeCost <= 0f)
                weaponChargeCost = 0.2f;
            weaponChargeRatioForDisplay = weaponChargeCost;
            int leftTicks = comp.ticksToReset;

            if (!enableWeapon)
                return;
            // 1. 正在激活状态：执行“正常填充”逻辑
            if (leftTicks == -1)
            {
                // 与旧逻辑一致：当没有在冷却时才消耗调谐器给武器充能
                int targetCharge = Mathf.RoundToInt(comp.maxCharge * weaponThreshold);
                if (comp.Charge < targetCharge)
                {
                    int needWeapon = targetCharge - comp.Charge;

                    float needTuner = needWeapon * weaponChargeCost;
                    float spent = Spend(needTuner);
                    comp.Charge = Mathf.Min(
                        targetCharge,
                        comp.Charge + Mathf.RoundToInt(spent / weaponChargeCost)
                    );
                }
                return;
            }

            {
                CompProperties_WeaponCharge weaponProp = (CompProperties_WeaponCharge)comp.props;
                float chargeOnReset = weaponProp.chargeOnResetRatio * comp.maxCharge;

                float fullTunerCost = chargeOnReset * weaponChargeCost * 2;

                float ratio = (float)leftTicks / comp.StartingTicksToReset;

                float tunerToSpend = fullTunerCost * ratio;
                bool success = ConsumeCharge(tunerToSpend);
                if (!success)
                {
                    return;
                }

                comp.Reset();
            }
        }

        /*──────────────────────────────
         *  Shield Charge
         *────────────────────────────*/
        private void MaintainShield()
        {
            if (!enableShield || Shield == null || Shield.ShieldState != ShieldState.Active)
                return;

            float targetEnergy = Shield.EnergyMax * shieldThreshold;
            if (Shield.Energy >= targetEnergy)
                return;

            float needEnergy = targetEnergy - Shield.Energy;
            float needTuner = needEnergy / Props.ratioShield;
            float spent = Spend(needTuner);
            Shield.SetEnergy(
                Mathf.Min(Shield.Energy + spent * Props.ratioShield, Shield.EnergyMax)
            );
        }

        /*──────────────────────────────
         *  Charge 操作
         *────────────────────────────*/
        private float Spend(float need)
        {
            float spent = Mathf.Min(Charge, need);
            Charge -= spent;
            return spent;
        }

        internal bool ConsumeCharge(float need)
        {
            if (need <= 0f)
                return true;

            if (Charge < need)
            {
                return false;
            }

            Charge -= need;
            return true;
        }

        internal void AddCharge(float amount)
        {
            if (amount <= 0f)
                return;

            Charge = Mathf.Min(Charge + amount, MaxCharge);
        }

        /*──────────────────────────────
         *  Interfaces & Helpers
         *────────────────────────────*/

        public override string TransformLabel(string label)
        {
            return base.TransformLabel(label)
                + "("
                + (wearedTicks / maxLevelTicks).ToString("P1")
                + ")";
        }

        public override string GetDescriptionPart()
        {
            return TuningLevelString();
        }

        public override string CompInspectStringExtra()
        {
            return TuningLevelString();
        }

        private string TuningLevelString()
        {
            return "MEXY_TuningLevel".Translate()
                + ": "
                + (wearedTicks / maxLevelTicks).ToString("P1")
                + " ("
                + (wearedTicks / 60).ToString("F0")
                + " / "
                + (maxLevelTicks / 60).ToString("F0")
                + ")";
        }

        public void Notify_EquipmentChanged(Pawn pawn)
        {
            shieldC = null;
            shieldLastDetectTick = -1;
        }

        public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
        {
            yield return new StatDrawEntry(
                StatCategoryDefOf.Apparel,
                "MEXY_MindTunerLevel".Translate(),
                (wearedTicks / 60).ToString("F0") + " / " + (maxLevelTicks / 60).ToString("F0"),
                "",
                5700
            );
        }

        /*──────────────────────────────
         *  Util
         *────────────────────────────*/
        private Pawn ResolvePawn() =>
            parent switch
            {
                Apparel ap => ap.Wearer,
                Pawn p => p,
                _ => null,
            };
    }
}
