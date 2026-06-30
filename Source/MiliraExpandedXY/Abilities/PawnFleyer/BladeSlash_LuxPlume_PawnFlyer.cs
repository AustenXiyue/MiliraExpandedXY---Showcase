using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Abilities;

[StaticConstructorOnStartup]
public class BladeSlash_LuxPlume_PawnFlyer : BaseBladePawnFlyer
{
    internal override float angleWingTransparencyMax => counterSwayPoint;
    internal override Vector3 effectSymbolLoc => startVec;
    internal override IntVec3 dropOfPos => startVec.ToIntVec3();

    protected override void InitializeKatanas()
    {
        bool isLeft = DirectionUtils.GetDirection(direction) == QuadDirection.Left;
        List<KatanaInfo> candidates = new List<KatanaInfo>
        {
            new KatanaInfo
            {
                Key = "katana3",
                LocalOffset = new Vector3(0f, 0f, 0f),
                DirectionalDistance = 0.5f,
                SwingStart = 0.1f,
                SwingEnd = 1f,
                soundDef = Defof_MEXY.MEXY_SwordSlashShort,
                AngleA = isLeft ? 45f : -45f,
                AnglePivot = isLeft ? 67.5f : -67.5f,
                AngleB = isLeft ? -67.5f : 67.5f,
                Length = FloatValue("flyerDirect_Range", 8f),
                PlaneFlipped = isLeft,
                FleckData = new List<(FleckDef, int, float)>
                {
                    (Defof_MEXY.MEXY_SlashFade_Red_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFade_Red_80, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFade_Gold_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFade_Gold_80, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Red_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Red_80, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Gold_120, 1, 0.5f),
                    (Defof_MEXY.MEXY_SlashFadeRight_Gold_80, 1, 0.5f),
                },
                RadiusRange = new Vector2(8f, 10.5f),
                BaseScale = new Vector2(1f, 1f),
                damageAmount = damageAmount,
                damageArmorPenetration = armorPenetration,
                damageArmorPenetrationCE = armorPenetrationCE,
            },
        };

        // --- 这里随机选择一把
        KatanaInfo chosenKatana = candidates.RandomElement();

        katanas = new List<KatanaInfo> { chosenKatana };
    }

    internal override void DrawEffectSymbol()
    {
        base.DrawEffectSymbol();
        Vector3 meshScale = new Vector3(effectSymbolSize, 0f, effectSymbolSize);
        float transparency = Mathf.Clamp(flightProgress / 0.3f, 0f, 0.75f);

        effectMPB.SetColor("_Color", new Color(1f, 1f, 1f, transparency));

        var wingMatrix = Matrix4x4.TRS(
            effectSymbolLoc - new Vector3(0f, 0f, 0.05f * effectSymbolSize),
            Quaternion.identity,
            meshScale
        );
        Graphics.DrawMesh(
            MeshPool.plane10,
            wingMatrix,
            MaterialLib.effectWingMaterial,
            0,
            null,
            0,
            effectMPB
        );

        var circleMatrix = Matrix4x4.TRS(effectSymbolLoc, Quaternion.identity, meshScale);
        Graphics.DrawMesh(
            MeshPool.plane10,
            circleMatrix,
            MaterialLib.effectInnerRuneWithRingMaterial,
            0,
            null,
            0,
            effectMPB
        );

        var weaponMatrix = Matrix4x4.TRS(
            effectSymbolLoc,
            Quaternion.identity,
            new Vector3(effectSymbolSize, 0f, effectSymbolSize)
        );
        Graphics.DrawMesh(
            MeshPool.plane10,
            weaponMatrix,
            MaterialLib.effectBladeMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
