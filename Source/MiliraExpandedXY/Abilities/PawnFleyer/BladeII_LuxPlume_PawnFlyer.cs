using System.Collections.Generic;
using AncotLibrary;
using MiliraExpandedXY.Library;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Abilities;

[StaticConstructorOnStartup]
public class BladeII_LuxPlume_PawnFlyer : MEXYSkill_PawnFlyer
{
    private const float ConeRadius = 21f;
    private const float GatherRadius = 8f;
    private const float ConeAngle = 180f;

    internal bool explosionDetonated = false;
    internal override bool drawContainedThing => true;
    internal override Vector3 effectSymbolLoc => DestinationPos;
    internal override IntVec3 dropOfPos => startVec.ToIntVec3();

    public BladeII_LuxPlume_PawnFlyer()
    {
        GroundPosPercentageCurve = (t) => 0;
    }

    protected override void Tick()
    {
        if (flightProgress > 0.999f && !explosionDetonated)
        {
            IntVec3 originCell = startVec.ToIntVec3();
            Vector3 coneDirection = (destCell - originCell).ToVector3();
            if (coneDirection.sqrMagnitude < 0.001f)
            {
                coneDirection = (DestinationPos - startVec).Yto0();
            }
            if (coneDirection.sqrMagnitude < 0.001f)
            {
                coneDirection = FlyingPawn?.Rotation.FacingCell.ToVector3() ?? Vector3.forward;
            }
            coneDirection.Normalize();
            float coneAngle = coneDirection.AngleFlat();
            IntVec3 pullOffset = new IntVec3(
                Mathf.RoundToInt(coneDirection.x),
                0,
                Mathf.RoundToInt(coneDirection.z)
            );
            if (pullOffset == IntVec3.Zero)
            {
                pullOffset = FlyingPawn?.Rotation.FacingCell ?? IntVec3.North;
            }
            IntVec3 pullCell = originCell + pullOffset;
            if (!FlyUtilities.ValidJumpTarget(Map, pullCell))
            {
                pullCell = originCell;
            }

            List<Pawn> pawns = RadialSearchUtilities.FindAllPawnsInRadius(
                originCell,
                Map,
                ConeRadius,
                pawn =>
                    MEXY_Utilities.RelationFilter(
                        FlyingPawn.Faction,
                        includeHostile: true
                    )(pawn)
                    && !pawn.Dead
                    && !pawn.Downed
                    && Mathf.Abs(
                        Mathf.DeltaAngle(
                            (pawn.Position.ToVector3Shifted() - originCell.ToVector3Shifted())
                                .AngleFlat(),
                            coneAngle
                        )
                    ) <= ConeAngle * 0.5f
            );
            foreach (Pawn pawn in pawns)
            {
                float pullDistance = Mathf.Max(0f, pawn.Position.DistanceTo(originCell) - GatherRadius);
                if (pullDistance > 0f)
                {
                    GravitationalUtility.ApplyGravitationalForce(
                        pullCell,
                        pawn,
                        pullDistance,
                        ignoreSize: true
                    );
                }
                Hediff existingHediff = pawn.health.hediffSet.GetFirstHediffOfDef(
                    Defof_MEXY.MEXY_BladeII_PreventMove
                );
                if (existingHediff == null)
                {
                    BodyPartRecord part = pawn.RaceProps.body.AllParts[0];
                    if (part != null)
                    {
                        existingHediff = pawn.health.AddHediff(
                            Defof_MEXY.MEXY_BladeII_PreventMove,
                            part
                        );
                    }
                }
            }
            Effecter effecter = Defof_MEXY.MEXY_TrapAttractiveActivated.Spawn();
            effecter.Trigger(
                new TargetInfo(pullCell, Map),
                new TargetInfo(pullCell, Map)
            );
            effecter.Cleanup();

            explosionDetonated = true;
        }
        base.Tick();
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
