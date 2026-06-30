using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MiliraExpandedXY;

/// <summary>
/// Shared resurrection routine extracted from ResurrectMiracle_JobDriver so other triggers (e.g., gizmos) can reuse identical logic.
/// Returns true if ResurrectionUtility.TryResurrect succeeded and applies identical side-effects, motes, sounds, and messages.
/// </summary>
internal static class ResurrectionHelper
{
    internal static bool TryDoResurrection(Corpse corpse)
    {
        if (corpse == null || corpse.Destroyed)
            return false;

        Pawn innerPawn = corpse.InnerPawn;
        if (innerPawn == null)
            return false;

        int sideEffectsDuration = 60000;
        int skillToLose = 1;

        if (corpse.GetRotStage() == RotStage.Rotting)
        {
            sideEffectsDuration *= 5;
            skillToLose = 2;
        }
        else if (corpse.GetRotStage() == RotStage.Dessicated)
        {
            sideEffectsDuration *= 10;
            skillToLose = 4;
        }

        if (!ResurrectionUtility.TryResurrect(innerPawn))
            return false;

        SoundDefOf.MechSerumUsed.PlayOneShot(SoundInfo.InMap(innerPawn));
        Messages.Message(
            "MessagePawnResurrected".Translate(innerPawn),
            innerPawn,
            MessageTypeDefOf.PositiveEvent
        );

        MoteMaker.MakeStaticMote(
            innerPawn.Position,
            innerPawn.Map,
            Defof_MEXY.Mote_ResurrectFlashOracle
        );

        // skill loss identical to job driver
        var skilllevelLost = new Dictionary<SkillDef, int>();
        for (int i = 0; i < skillToLose; i++)
        {
            var eligible = innerPawn
                .skills.skills.Where(s => !s.TotallyDisabled && s.Level > 0)
                .ToList();
            if (eligible.Count == 0)
                break;

            var skill = eligible[Rand.Range(0, eligible.Count)];
            skill.Level = Mathf.Max(0, skill.Level - 1);

            if (skilllevelLost.TryGetValue(skill.def, out int n))
                skilllevelLost[skill.def] = n + 1;
            else
                skilllevelLost[skill.def] = 1;
        }

        if (skilllevelLost.Any())
        {
            var skillLossText = string.Join("\n", skilllevelLost.Select(kvp => 
                "MEXY_Resurrection_SkillLoss".Translate(
                    innerPawn.LabelShort,
                    kvp.Value,
                    kvp.Key.label
                )
            ));
            
            Find.LetterStack.ReceiveLetter(
                "MEXY_Resurrection_SkillLoss_Letter_Title".Translate(),
                skillLossText,
                LetterDefOf.NeutralEvent,
                innerPawn
            );
        }

        // aftermath hediff identical to job driver
        HediffDef hediffDef = Defof_MEXY.MEXY_ResurrectionAftermath;
        Hediff hediff = innerPawn.health.hediffSet.GetFirstHediffOfDef(hediffDef);
        if (hediff != null)
        {
            if (hediff.TryGetComp<HediffComp_Disappears>() is { } comp)
                comp.ticksToDisappear += sideEffectsDuration;
        }
        else
        {
            Hediff hediffResurrectionAftermath = HediffMaker.MakeHediff(hediffDef, innerPawn);
            if (hediffResurrectionAftermath.TryGetComp<HediffComp_Disappears>() is { } comp)
                comp.ticksToDisappear += sideEffectsDuration;

            innerPawn.health.AddHediff(hediffResurrectionAftermath);
        }

        return true;
    }
}
