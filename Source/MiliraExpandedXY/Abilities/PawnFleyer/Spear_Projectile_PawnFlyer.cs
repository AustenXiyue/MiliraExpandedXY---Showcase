using System;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Linq;
using AncotLibrary;
using Milira;
using MiliraExpandedXY.Effects;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities;

[StaticConstructorOnStartup]
public class Spear_Projectile_PawnFlyer : MoteProjectileLaunch_PawnFlyer
{
    internal override void MoteCreation()
    {
        float vertexPercentage = Defof_MEXY
            .MEXY_LandToSky_Spear.GetModExtension<CustomProjectile_ModExtension>()
            .vertexLocationPercentage;
        float vertexHeight = Defof_MEXY
            .MEXY_LandToSky_Spear.GetModExtension<CustomProjectile_ModExtension>()
            .vertexHeight;
        Vector3 expectedVertex =
            startVec
            + (target.Cell.ToVector3() - startVec).Yto0() * vertexPercentage
            + vertexHeight * new Vector3(0f, 0f, 1f);

        Vector3 offset = expectedVertex - startVec;
        offset.y = 0f;
        offset.Normalize();

        int projectileNum = Mathf.Max(1, IntValue("flyer_NumProjectiles", 6));
        bool hasOddProjectileCount = projectileNum % 2 != 0;
        int pairedProjectileCount = hasOddProjectileCount
            ? Mathf.Max(0, projectileNum - 3)
            : projectileNum;
        int pairGroupCount = Mathf.Max(1, pairedProjectileCount / 2);
        int launchGroupCount = hasOddProjectileCount
            ? Mathf.Max(1, (projectileNum - 1) / 2)
            : pairGroupCount;
        int releaseDelayTicks = Mathf.Max(
            0,
            Mathf.RoundToInt(ticksFlightTime * (stage2StartRelease - stage1CreateMote))
        ) + 10;
        int launchGroupSpacingTicks = Mathf.Max(
            1,
            Mathf.RoundToInt(ticksFlightTime * (1f - stage2StartRelease) / launchGroupCount)
        );

        for (int i = 0; i < projectileNum; i++)
        {
            int launchGroupIndex;
            if (hasOddProjectileCount && i >= pairedProjectileCount)
            {
                launchGroupIndex = launchGroupCount - 1;
            }
            else
            {
                launchGroupIndex = i < pairGroupCount ? i : i - pairGroupCount;
            }

            Vector3 motePosition =
                startVec
                + Quaternion.Euler(0, i * (360 / projectileNum), 0) * offset * 10f
                + new Vector3(0f, Defof_MEXY.MEXY_LandToSky_Spear.Altitude, 0f);

            Vector3 vertex =
                motePosition
                + (target.Cell.ToVector3() - motePosition) * vertexPercentage
                + new Vector3(0f, 0f, vertexHeight);

            float angle = (vertex - motePosition).AngleFlat();
            ProjectileLauncher_Mote mote = (ProjectileLauncher_Mote)
                MEXY_Utilities.ForceMakeStaticMote(
                    startVec,
                    Map,
                    Defof_MEXY.MEXY_TEST_SPEAR_CHARGE,
                    1f,
                    makeOffscreen: false,
                    angle
                );
            mote.forceExistForTicks =
                releaseDelayTicks + launchGroupSpacingTicks * launchGroupIndex;
            mote.ignoreBaseEndOfLife = true;
            mote.projectile = Defof_MEXY.MEXY_LandToSky_Spear;
            mote.caster = FlyingPawn;
            mote.target = target;
            mote.hitFlags = ProjectileHitFlags.IntendedTarget;
            mote.effectivePos = motePosition;
            warmUpMotes.Add(mote);
        }
    }

    internal override void DrawEffectSymbol()
    {
        base.DrawEffectSymbol();
        var weaponMatrix = Matrix4x4.TRS(
            effectSymbolLoc,
            Quaternion.identity,
            new Vector3(effectSymbolSize * 1.5f, 0f, effectSymbolSize * 1.5f)
        );
        Graphics.DrawMesh(
            MeshPool.plane10,
            weaponMatrix,
            MaterialLib.effectSpearMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
