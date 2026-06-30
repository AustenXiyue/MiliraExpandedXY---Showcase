using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Abilities;

public class Blade_Lux_PawnFlyer_Verb_CastAbility : LuxPlumeSkill_Verb_CastAbility
{
    private const float BladeIIRange = 21f;
    private const float BladeIIGatherRange = 11f;
    private const float BladeIIConeAngle = 180f;

    public int CurrentPhase => ability.maxCharges - ability.RemainingCharges;
    public override bool requirePawnAbleToStand => CurrentPhase == 0;
    public override bool ignoreRange => CurrentPhase == 2;
    public override float EffectiveRange
    {
        get
        {
            if (ignoreRange)
            {
                if (caster == null || caster.Map == null)
                {
                    return 999.1f;
                }
                return caster.Map.Size.x + 0.1f;
            }
            else if (CurrentPhase == 1)
                return 8.1f;
            return verbProps.range + ((verbProps.range % 1 == 0) ? 0.1f : 0f);
        }
    }

    private ThingDef GetFlyerDef() =>
        CurrentPhase switch
        {
            1 => Defof_MEXY.MEXY_BladeI_PawnFlyer,
            2 => Defof_MEXY.MEXY_BladeII_PawnFlyer,
            0 => Defof_MEXY.MEXY_BladeIV_PawnFlyer,
            _ => null,
        };

    protected override bool TryCastShot()
    {
        if (!base.TryCastShot())
            return false;

        ThingDef flyerDef = GetFlyerDef();
        return FlyUtilities.DoJump(
            CasterPawn,
            currentTarget,
            verbProps,
            ability,
            base.CurrentTarget,
            flyerDef
        );
    }

    public override void DrawHighlight(LocalTargetInfo target)
    {
        base.DrawHighlight(target);
        drawPhasePreview(target);
    }

    private void drawPhasePreview(LocalTargetInfo target)
    {
        if (!target.IsValid || caster == null || caster.Map == null)
            return;
        if (CurrentPhase == 0)
        {
            List<IntVec3> visitedCell = GenDraw_MEXY.DrawLineRangeOptimized(
                caster.Position.ToVector3Shifted(),
                target.CenterVector3,
                //MiliraExpandedXY.Instance.MEXY_ModSetting
                //    .abilitySettingsMap.TryGetValue(
                //        Defof_MEXY
                //            .MEXY_BladeI_PawnFlyer?.GetModExtension<CustomPawnFlyer_ModExtension>()
                //            .configDictKey
                //    )
                //    ?.flyerDirect_Range ?? 1.9f,
                1.9f,
                caster.Map
            );
            GenDraw.DrawFieldEdges(visitedCell, Color.red);
            GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
        }
        else if (CurrentPhase == 1)
        {
            Vector3 direction = (target.Cell - caster.Position).ToVector3();
            if (direction.sqrMagnitude < 0.001f)
            {
                direction = caster.Rotation.FacingCell.ToVector3();
            }
            direction.Normalize();
            GenDraw_MEXY.DrawArcHighlight(
                caster.Map,
                caster.Position,
                direction.AngleFlat(),
                BladeIIRange,
                BladeIIConeAngle,
                Color.yellow
            );
            GenDraw_MEXY.DrawArcHighlight(
                caster.Map,
                caster.Position,
                direction.AngleFlat(),
                BladeIIGatherRange,
                BladeIIConeAngle,
                Color.red
            );
            GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
        }
        else if (CurrentPhase == 2)
        {
            Vector3 direction = (target.Cell - caster.Position).ToVector3().normalized;
            Vector3 tipPos = caster.Position.ToVector3Shifted() - direction * 2f;
            GenDraw_MEXY.DrawArcHighlight(
                caster.Map,
                tipPos.ToIntVec3(),
                direction.AngleFlat(),
                (
                    //MiliraExpandedXY.Instance.MEXY_ModSetting
                    //    .abilitySettingsMap.TryGetValue(
                    //        Defof_MEXY
                    //            .MEXY_BladeIV_PawnFlyer?.GetModExtension<CustomPawnFlyer_ModExtension>()
                    //            .configDictKey
                    //    )
                    //    ?.flyerDirect_Range ?? 10f
                    10f
                ) + 3f - 0.1f,
                180f,
                Color.yellow
            );
            GenDraw_MEXY.DrawArcHighlight(
                caster.Map,
                tipPos.ToIntVec3(),
                direction.AngleFlat(),
                //(MiliraExpandedXY.Instance.MEXY_ModSetting
                //    .abilitySettingsMap.TryGetValue(
                //        Defof_MEXY
                //            .MEXY_BladeIV_PawnFlyer?.GetModExtension<CustomPawnFlyer_ModExtension>()
                //            .configDictKey
                //    )
                //    ?.flyerDirect_Range ?? 10f) - 0.1f,
                9.9f,
                170f,
                Color.red
            );
            //GenDraw.DrawRadiusRing(tipPos.ToIntVec3(), 13f, Color.white);
            GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
            GenDraw.DrawTargetHighlightWithLayer(
                tipPos.ToIntVec3().ToVector3Shifted(),
                AltitudeLayer.MetaOverlays
            );
        }
    }
}
