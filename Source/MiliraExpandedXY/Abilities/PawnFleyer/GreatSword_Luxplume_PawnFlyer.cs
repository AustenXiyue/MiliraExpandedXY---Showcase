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
public class GreatSword_Luxplume_PawnFlyer : MoteProjectileLaunch_PawnFlyer
{
    internal override float stage2StartRelease => 0.8f;
    internal override float wingSwayTimeRange => 0.025f;
    internal override void MoteCreation()
    {
        Vector3 tipPos =
            startVec
            + new Vector3(0f, 0f, 10f)
            + new Vector3(0f, Defof_MEXY.MEXY_GREATSWORD_LaserLauncher.Altitude, 0f);

        ProjectileLauncher_Mote mote = (ProjectileLauncher_Mote)
            MEXY_Utilities.ForceMakeStaticMote(
                startVec,
                Map,
                Defof_MEXY.MEXY_TEST_GSLaser_CHARGE,
                1f,
                makeOffscreen: false,
                0f
            );

        mote.forceExistForTicks = ticksFlightTime * (stage2StartRelease + wingSwayTimeRange - stage1CreateMote);
        mote.ignoreBaseEndOfLife = true;
        mote.projectile = Defof_MEXY.MEXY_GREATSWORD_LaserLauncher;
        mote.caster = FlyingPawn;
        mote.target = target;
        mote.hitFlags = ProjectileHitFlags.IntendedTarget;
        mote.effectivePos = tipPos;
        warmUpMotes.Add(mote);
    }
    internal override void SustainerInit()
    {
        SoundInfo soundInfo = SoundInfo.InMap(
            new TargetInfo(effectivePos.ToIntVec3(), Map),
            MaintenanceType.PerTick
        );
        sustainer = Defof_MEXY.MEXY_ChargeWarmup.TrySpawnSustainer(soundInfo);
        sustainerDelayPercen = 0.03f;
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
            MaterialLib.effectGreatSwordMaterial,
            0,
            null,
            0,
            effectMPB
        );
        var wingMatrix = Matrix4x4.TRS(
            effectSymbolLoc - new Vector3(0f, 0f, 0.05f * effectSymbolSize),
            Quaternion.identity,
            new Vector3(effectSymbolSize, 0f, effectSymbolSize)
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
    }
}
