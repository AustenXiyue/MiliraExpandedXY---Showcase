using System;
using System.Collections.Generic;
using System.Linq;
using MiliraExpandedXY.Apparels;
using RimWorld;
using UnityEngine;
using Verse;
using AncotLibrary;

namespace MiliraExpandedXY;

public class ScytheLux_CompAbilityEffect : CompAbilityEffect
{
    private PsyonicTuner_Main_ThingComp cachedTunerComp = null;
    public const float focusCostPerTarget = 0.05f;
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        GenDraw.DrawRadiusRing(target.Cell, 20f);
        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }
    public override float PsyfocusCostForTarget(LocalTargetInfo target)
    {
        var scythePawns = RadialSearchUtilities.FindAllPawnsInRadius(
            target.Cell,
            parent.pawn.Map,
            20f,
            p => !p.Dead && !p.Downed && p.Faction != parent.pawn.Faction
        );
        cachedTunerComp = PawnCompCacheUtil.GetEquipmentCacheComp(
            parent.pawn,
            ref cachedTunerComp
        );
        float currentCharge = cachedTunerComp?.Charge ?? 0;
        float CurrentPsyfocus = parent.pawn.psychicEntropy.CurrentPsyfocus;
        int maxTarget = (int)((currentCharge / focusCostPerTarget / 100) + (CurrentPsyfocus / focusCostPerTarget));
        int numPawns = Mathf.Min(maxTarget, scythePawns.Count);
        return numPawns * focusCostPerTarget;
    }

    public override string ExtraLabelMouseAttachment(LocalTargetInfo target)
    {
        var scythePawns = RadialSearchUtilities.FindAllPawnsInRadius(
            target.Cell,
            parent.pawn.Map,
            20f,
            p => !p.Dead && !p.Downed && p.Faction != parent.pawn.Faction
        );
        cachedTunerComp = PawnCompCacheUtil.GetEquipmentCacheComp(
            parent.pawn,
            ref cachedTunerComp
        );
        float currentCharge = cachedTunerComp?.Charge ?? 0;
        float CurrentPsyfocus = parent.pawn.psychicEntropy.CurrentPsyfocus;
        int maxTarget = (int)((currentCharge / focusCostPerTarget / 100) + (CurrentPsyfocus / focusCostPerTarget));

        int numPawns = Mathf.Min(maxTarget, scythePawns.Count);

        string text1 = "ScytheLux_CompLabel_TunerCharge".Translate() + ": " + currentCharge.ToString("0.##");
        string text2 = "ScytheLux_CompLabel_Psyfocus".Translate() + ": " + (CurrentPsyfocus * 100).ToString("0.##");
        string text3 = "ScytheLux_CompLabel_FocusCostPerTarget".Translate() + ": " + (focusCostPerTarget * 100).ToString("0.##");
        string text4 = "ScytheLux_CompLabel_MaxTarget".Translate() + ": " + maxTarget;
        string text5 = "ScytheLux_CompLabel_TargetCount".Translate() + ": " + numPawns;

        string finalText = $"{text1}\n{text2}\n{text3}\n{text4}\n{text5}";

        return finalText;
    }
}

public class CompProperties_ScytheLux_CompAbilityEffect : CompProperties_AbilityEffect
{
    public override bool OverridesPsyfocusCost => true;

    public CompProperties_ScytheLux_CompAbilityEffect()
    {
        compClass = typeof(ScytheLux_CompAbilityEffect);
    }
}
