using System.Collections.Generic;
using AncotLibrary;
using RimWorld;
using RimWorld.Utility;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// 合并的组件：管理共享充电池并提供相关的gizmo界面
/// 继承自CompApparelReloadable_Custom以获得充电功能，同时提供gizmo管理
/// </summary>
public class MEXY_SharedChargeGizmoComp : CompApparelReloadable_Custom
{
    private SharedChargeGizmoComp_Props propsTyped;

    internal SharedChargeGizmoComp_Props PropsTyped =>
        propsTyped ??= (SharedChargeGizmoComp_Props)props;

    // 充电管理方法 (从原MEXY_SharedChargesReloadable移植)
    internal int GetRemainingCharges() => remainingCharges;

    internal bool TryConsumeCharges(int amount)
    {
        if (amount <= 0)
            return true;
        int cur = GetRemainingCharges();
        if (cur < amount)
            return false;
        SetRemainingCharges(cur - amount);
        return true;
    }

    internal void SetRemainingCharges(int value)
    {
        remainingCharges = value;
    }

    // 自定义的充电逻辑，用于支持一个ammo填充多个charge
    internal void ReloadFromCustom(Thing ammo)
    {
        if (PropsTyped.chargesPerAmmo > 0)
        {
            // 新逻辑：一个ammo填充多个charge
            ReloadFromAmmoToCharges(ammo);
        }
        else
        {
            // 使用基类的重装载逻辑
            base.ReloadFrom(ammo);
        }
    }

    private void ReloadFromAmmoToCharges(Thing ammo)
    {
        int ammoNeeded = GetMinAmmoNeededCustom(allowForcedReload: true);
        if (ammo.stackCount < ammoNeeded)
        {
            return;
        }

        int chargesPerAmmo = PropsTyped.chargesPerAmmo;
        int maxPossibleCharges = targetCharges;
        int currentCharges = base.RemainingCharges;
        int chargesNeeded = maxPossibleCharges - currentCharges;
        
        // 根据优化策略计算需要消耗的弹药数量和充能数量
        int ammoToConsume;
        int chargesToAdd;
        
        switch (PropsTyped.overchargeStrategy)
        {
            case OverchargeStrategy.Refuse:
                // 拒绝浪费策略：计算最大可能使用的弹药数量而不浪费充能
                int maxAmmoCanUseWithoutWaste = chargesNeeded / chargesPerAmmo;
                // 限制为可用的弹药数量
                ammoToConsume = Mathf.Min(maxAmmoCanUseWithoutWaste, ammo.stackCount);
                chargesToAdd = ammoToConsume * chargesPerAmmo;
                break;
                
            default: // OverchargeStrategy.None
                // 默认策略：允许浪费
                ammoToConsume = Mathf.CeilToInt((float)chargesNeeded / chargesPerAmmo);
                ammoToConsume = Mathf.Min(ammoToConsume, ammo.stackCount);
                chargesToAdd = ammoToConsume * chargesPerAmmo;
                chargesToAdd = Mathf.Min(chargesToAdd, chargesNeeded); // 防止超过目标值
                break;
        }
        
        // 消耗ammo并添加charges
        ammo.SplitOff(ammoToConsume).Destroy();
        SetRemainingCharges(currentCharges + chargesToAdd);

        if (Props.soundReload != null)
        {
            Props.soundReload.PlayOneShot(new TargetInfo(parent.Position, parent.Map));
        }
    }

    internal int GetMinAmmoNeededCustom(bool allowForcedReload)
    {
        if (PropsTyped.chargesPerAmmo > 0)
        {
            // 新逻辑：根据优化策略计算最少需要的ammo数量
            if (!NeedsReloadCustom(allowForcedReload))
            {
                return 0;
            }

            int chargesNeeded = targetCharges - base.RemainingCharges;
            
            switch (PropsTyped.overchargeStrategy)
            {
                case OverchargeStrategy.Refuse:
                    // 拒绝浪费策略：只要能使用至少1个弹药而不浪费，就返回1
                    int maxAmmoCanUse = chargesNeeded / PropsTyped.chargesPerAmmo;
                    if (maxAmmoCanUse > 0)
                    {
                        return 1; // 最少需要1个就够了
                    }
                    else
                    {
                        return 0; // 连1个都会浪费，不需要充能
                    }
                    
                default: // OverchargeStrategy.None
                    // 默认策略：需要足够的ammo来填满
                    return Mathf.CeilToInt((float)chargesNeeded / PropsTyped.chargesPerAmmo);
            }
        }
        else
        {
            // 使用基类的逻辑
            return base.MinAmmoNeeded(allowForcedReload);
        }
    }

    internal bool NeedsReloadCustom(bool allowForcedReload)
    {
        if (PropsTyped.chargesPerAmmo > 0)
        {
            if (AmmoDef == null)
            {
                return false;
            }

            if (base.RemainingCharges >= targetCharges)
            {
                return allowForcedReload && base.RemainingCharges == 0;
            }

            // 检查是否能够进行不浪费的充能
            int chargesNeeded = targetCharges - base.RemainingCharges;
            if (PropsTyped.overchargeStrategy == OverchargeStrategy.Refuse)
            {
                // 计算最大可能的不浪费充能次数
                int maxAmmoCanUse = chargesNeeded / PropsTyped.chargesPerAmmo;
                return maxAmmoCanUse > 0; // 只要能使用至少1个弹药而不浪费就可以充能
            }

            return true;
        }
        else
        {
            return base.NeedsReload(allowForcedReload);
        }
    }

    internal int GetMaxAmmoNeededCustom(bool allowForcedReload)
    {
        if (PropsTyped.chargesPerAmmo > 0)
        {
            if (!NeedsReloadCustom(allowForcedReload))
            {
                return 0;
            }

            int chargesNeeded = targetCharges - base.RemainingCharges;
            
            switch (PropsTyped.overchargeStrategy)
            {
                case OverchargeStrategy.Refuse:
                    // 拒绝浪费策略：返回最大可能的不浪费充能次数
                    int maxAmmoCanUse = chargesNeeded / PropsTyped.chargesPerAmmo;
                    return maxAmmoCanUse; // 返回实际可以使用的最大数量
                    
                default: // OverchargeStrategy.None
                    return Mathf.CeilToInt((float)chargesNeeded / PropsTyped.chargesPerAmmo);
            }
        }
        else
        {
            // 使用基类的逻辑
            return base.MaxAmmoNeeded(allowForcedReload);
        }
    }

    // Gizmo管理 (从原SharedChargeGizmoContainer_Comp移植)
    public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
    {
        // 如果使用了新的充电逻辑，提供自定义的重装载gizmo
        // 对于传统逻辑，使用基类的gizmo
        foreach (var baseGizmo in base.CompGetWornGizmosExtra())
            yield return baseGizmo;

        // Only show gizmos for player pawns
        if (Wearer == null || Wearer.Faction != Faction.OfPlayer)
            yield break;

        // Build a local list to avoid mutating Props (which may be null/empty) and avoid duplicates per tick
        List<GizmoEntryBase> entries = new();
        if (PropsTyped?.gizmos != null && PropsTyped.gizmos.Count > 0)
        {
            entries.AddRange(PropsTyped.gizmos);
        }

        // Provide default resurrect gizmo even if not configured in XML
        //entries.Add(
        //    new ResurrectGizmoEntry
        //    {
        //        labelKey = "MEXY_OracleAmulet_Resurrect",
        //        descKey = "MEXY_OracleAmulet_Resurrect_Desc",
        //    }
        //);

        foreach (var entry in entries)
        {
            if (entry == null)
                continue;
            foreach (var g in entry.BuildGizmos(this))
                yield return g;
        }
    }
}

public class SharedChargeGizmoComp_Props : CompProperties_ApparelReloadable_Custom
{
    public List<GizmoEntryBase> gizmos;

    public int chargesPerAmmo = 0;

    public OverchargeStrategy overchargeStrategy = OverchargeStrategy.Refuse;


    public SharedChargeGizmoComp_Props()
    {
        compClass = typeof(MEXY_SharedChargeGizmoComp);
    }
}

/// <summary>
/// 过充优化策略
/// </summary>
public enum OverchargeStrategy
{
    None,    // 默认行为，可能浪费
    Refuse   // 如果会浪费则拒绝重装载
}

/// <summary>
/// Base class for a gizmo definition entry. Derive and override BuildGizmos to create one or more Gizmos.
/// </summary>
public abstract class GizmoEntryBase
{
    public string labelKey;
    public string descKey;
    public string iconPath;
    public SoundDef clickSound;
    public float order = -99f;
    public int jobTicks = 600; // Default wait time for jobs, configurable from XML

    protected Texture2D ResolveIcon()
    {
        if (string.IsNullOrEmpty(iconPath))
            return null;
        return ContentFinder<Texture2D>.Get(iconPath, reportFailure: false);
    }

    public abstract IEnumerable<Gizmo> BuildGizmos(MEXY_SharedChargeGizmoComp ctx);
}
