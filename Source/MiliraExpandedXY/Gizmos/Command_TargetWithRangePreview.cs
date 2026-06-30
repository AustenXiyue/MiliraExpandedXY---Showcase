using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

/// <summary>
/// Advanced Command_Target that supports custom preview drawing during targeting phase.
/// Similar to how abilities with CompAbilityEffect work.
/// </summary>
public class Command_TargetWithRangePreview : Command_Target
{
    public float displayRange = -1f;
    public Pawn rangeCenter;
    public Action<LocalTargetInfo, Pawn> customPreviewDraw;
    public Color rangeColor = Color.white;
    public int chargeCost = 0;
    public MEXY_SharedChargeGizmoComp chargeContext;

    public override string TopRightLabel
    {
        get
        {
            if (chargeCost > 0 && chargeContext != null)
            {
                return $"{"SharedChargeCost".Translate()}: {chargeCost:0.#}";
                
            }
            return base.TopRightLabel;
        }
    }

    public Command_TargetWithRangePreview()
    {
        // Set up the onUpdate callback to draw range and custom preview during targeting
        onUpdate = DrawPreview;
    }

    //public override void GizmoUpdateOnMouseover()
    //{
    //    DrawRangeOnly();
    //    base.GizmoUpdateOnMouseover();
    //}

    private void DrawRangeOnly()
    {
        if (rangeCenter != null && displayRange > 0f)
        {
            GenDraw.DrawRadiusRing(rangeCenter.Position, displayRange, rangeColor);
        }
    }

    private void DrawPreview(LocalTargetInfo target)
    {
        // Draw the basic range ring
        DrawRangeOnly();
        
        // Draw custom preview if provided
        if (customPreviewDraw != null && target.IsValid)
        {
            customPreviewDraw(target, rangeCenter);
        }
    }
}
