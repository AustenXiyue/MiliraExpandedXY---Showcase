using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY
{
    /// <summary>
    /// 全局静态 Material 缓存库
    /// </summary>
    [StaticConstructorOnStartup]
    internal static class MaterialLib
    {
        internal static readonly Material effectBladeMaterial;
        internal static readonly Material effectCradkleMaterial;
        internal static readonly Material effectGreatSwordMaterial;
        internal static readonly Material effectHammerMaterial;
        internal static readonly Material effectInnerRuneMaterial;
        internal static readonly Material effectInnerRuneWithRingMaterial;
        internal static readonly Material effectOutterRuneMaterial;
        internal static readonly Material effectOutterRuneWithRingMaterial;
        internal static readonly Material effectKnowledgeMaterial;
        internal static readonly Material effectLanceMaterial;
        internal static readonly Material effectScytheMaterial;
        internal static readonly Material effectSpearMaterial;
        internal static readonly Material effectSwordMaterial;
        internal static readonly Material effectTargetMaterial;
        internal static readonly Material effectWingMaterial;
        internal static readonly Material effectTargetMarkerMaterial;
        internal static readonly Material effectExplosionFlareMaterial;
        internal static readonly Material effectFlyFlareMaterial;
        internal static readonly Material droneBeamMaterial;
        internal static readonly Material droneTargetHaloMaterial;
        internal static readonly Material droneDiffractionRingMaterial;

        internal static readonly Material wingAngelMaterial;

        internal static readonly Material weaponKatanaMaterial;
        internal static readonly Material weaponKatanaswayingMaterial;
        internal static readonly Material weaponScytheMaterial;
        internal static readonly Material weaponScytheSlashMaterial;
        internal static readonly Material weaponHammerMaterial;
        internal static readonly Material weaponLanceMaterial;
        internal static readonly Material weaponSpearMaterial;

        // 静态构造函数：首次访问任何静态成员时自动运行一次
        static MaterialLib()
        {
            effectBladeMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/Blade",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectCradkleMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/CradleSymbol",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectGreatSwordMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/GreatSword",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectHammerMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/Hammer",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectInnerRuneMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/InnerRuneRing",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectInnerRuneWithRingMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/InnerRuneRingWithCircle",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectKnowledgeMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/Know",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectLanceMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/Lance",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectOutterRuneMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/OuterRuneRing",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectOutterRuneWithRingMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/OuterRuneRingWithCircle",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectScytheMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/Scythe",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectSpearMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/Spear",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectSwordMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/Sword",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectTargetMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/Target Circle",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            effectWingMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/Wing",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            weaponKatanaMaterial = MaterialPool.MatFrom(
                "Milira/Effect/Blade_Effect",
                ShaderDatabase.MoteGlow,
                Color.white,
                renderQueue: 3200
            );
            weaponKatanaswayingMaterial = MaterialPool.MatFrom(
                "Milira/Effect/Blade_Effect_Slash",
                ShaderDatabase.MoteGlow,
                Color.white,
                renderQueue: 3200
            );
            wingAngelMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/Valstrax/AngelEffectWing",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            weaponHammerMaterial = MaterialPool.MatFrom(
                "Milira/Effect/Hammer_Effect",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            weaponLanceMaterial = MaterialPool.MatFrom(
                "Milira/Effect/Lance_Effect",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            weaponSpearMaterial = MaterialPool.MatFrom(
                "Milira/Effect/Spear_Effect",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            weaponScytheMaterial = MaterialPool.MatFrom(
                "Milira/Effect/SicklePre_Effect",
                ShaderDatabase.MoteGlow,
                Color.white,
                renderQueue: 3200
            );
            weaponScytheSlashMaterial = MaterialPool.MatFrom(
                "Milira/Effect/Sickle_Effect",
                ShaderDatabase.MoteGlow,
                Color.white,
                renderQueue: 3200
            );
            effectTargetMarkerMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/MagicCircle/Target Circle",
                ShaderDatabase.MoteGlow,
                Color.white,
                renderQueue: 3200
            );
            effectExplosionFlareMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/ExplosionFlareSpread",
                ShaderDatabase.MoteGlow,
                new Color(0.6f, 0.6f, 0.6f, 1f),
                renderQueue: 3200
            );
            effectFlyFlareMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/Valstrax/FlyFlare",
                ShaderDatabase.MoteGlow,
                new Color(1f, 1f, 1f, 1f),
                renderQueue: 3200
            );
            droneBeamMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/WhiteLaserSET",
                ShaderDatabase.MoteGlow,
                MapMaterialRenderQueues.OrbitalBeam
            );
            droneTargetHaloMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/Dots/WhiteBackDotTransCenter",
                ShaderDatabase.MoteGlow,
                MapMaterialRenderQueues.OrbitalBeam
            );
            droneDiffractionRingMaterial = MaterialPool.MatFrom(
                "MiliraExpandedXY/Effect/Dots/WhiteBackDotRing",
                ShaderDatabase.MoteGlow,
                MapMaterialRenderQueues.OrbitalBeam
            );
        }
    }
}
