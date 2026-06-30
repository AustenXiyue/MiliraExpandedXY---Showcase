using System.Linq;
using AncotLibrary;
using MiliraExpandedXY.Apparels;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class RiftEdgeLux_CompAbilityEffect : CompAbilityEffect
{
    public const float FocusCostPerTarget = 0.33f;
    public const float EntropyGainPerTarget = 10f;
    public const float TargetRadius = 20f;
    public const int MaxTargets = 5;

    private PsyonicTuner_Main_ThingComp cachedTunerComp;

    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest) { }

    public override void DrawEffectPreview(LocalTargetInfo target)
    {
        GenDraw.DrawRadiusRing(target.Cell, TargetRadius);
        GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
    }

    public override bool AICanTargetNow(LocalTargetInfo target)
    {
        return false;
    }

    public override float PsyfocusCostForTarget(LocalTargetInfo target)
    {
        return TargetCountFor(target) * FocusCostPerTarget;
    }

    public override string ExtraLabelMouseAttachment(LocalTargetInfo target)
    {
        if (parent?.pawn?.Map == null)
        {
            return string.Empty;
        }

        cachedTunerComp = PawnCompCacheUtil.GetEquipmentCacheComp(
            parent.pawn,
            ref cachedTunerComp
        );
        float currentCharge = cachedTunerComp?.Charge ?? 0f;
        float currentPsyfocus = parent.pawn.psychicEntropy.CurrentPsyfocus;
        int targetCount = TargetCountFor(target);

        string text1 =
            "ScytheLux_CompLabel_TunerCharge".Translate() + ": " + currentCharge.ToString("0.##");
        string text2 =
            "ScytheLux_CompLabel_Psyfocus".Translate()
            + ": "
            + (currentPsyfocus * 100f).ToString("0.##");
        string text3 =
            "ScytheLux_CompLabel_FocusCostPerTarget".Translate()
            + ": "
            + (FocusCostPerTarget * 100f).ToString("0.##");
        string text4 = "ScytheLux_CompLabel_MaxTarget".Translate() + ": " + MaxTargets;
        string text5 = "ScytheLux_CompLabel_TargetCount".Translate() + ": " + targetCount;
        string text6 =
            "NeuralHeatLetter".Translate()
            + ": "
            + (targetCount * EntropyGainPerTarget).ToString("0.##");

        return $"{text1}\n{text2}\n{text3}\n{text4}\n{text5}\n{text6}";
    }

    public int TargetCountFor(LocalTargetInfo target)
    {
        if (parent?.pawn?.Map == null)
        {
            return 0;
        }

        return RadialSearchUtilities
            .FindAllPawnsInRadius(
                target.Cell,
                parent.pawn.Map,
                TargetRadius,
                p => !p.Dead && !p.Downed && p.Faction != parent.pawn.Faction
            )
            .OrderBy(p => p.Position.DistanceToSquared(target.Cell))
            .Take(MaxTargets)
            .Count();
    }
}

public class CompProperties_RiftEdgeLux_CompAbilityEffect : CompProperties_AbilityEffect
{
    public override bool OverridesPsyfocusCost => true;
    public bool spaceSlashRampDrivesOffsetPixels;

    public CompProperties_RiftEdgeLux_CompAbilityEffect()
    {
        compClass = typeof(RiftEdgeLux_CompAbilityEffect);
    }
}
