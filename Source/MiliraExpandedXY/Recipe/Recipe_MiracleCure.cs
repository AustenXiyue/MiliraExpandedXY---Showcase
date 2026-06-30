using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MiliraExpandedXY
{
    public class Recipe_MiracleCure : Recipe_Surgery
    {
        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            if (billDoer != null)
            {
                TaggedString healingResult = null;
                bool treatedMindCondition = false;
                
                // First priority: Check and cure CrumbledMind
                Hediff crumbledMind = pawn.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamedSilentFail("CrumbledMind"));
                if (crumbledMind != null)
                {
                    pawn.health.RemoveHediff(crumbledMind);
                    healingResult = "MEXY_MiracleCure_CuredCrumbledMind".Translate(pawn.LabelShort);
                    treatedMindCondition = true;
                }
                
                // Second priority: Check and cure CrumblingMind (only if CrumbledMind wasn't found)
                if (!treatedMindCondition)
                {
                    Hediff crumblingMind = pawn.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamedSilentFail("CrumblingMind"));
                    if (crumblingMind != null)
                    {
                        pawn.health.RemoveHediff(crumblingMind);
                        healingResult = "MEXY_MiracleCure_CuredCrumblingMind".Translate(pawn.LabelShort);
                        treatedMindCondition = true;
                    }
                }
                
                // Only apply vanilla healing if no mind condition was treated
                if (!treatedMindCondition)
                {
                    healingResult = HealthUtility.FixWorstHealthCondition(pawn);
                }

                // Send result message
                if (healingResult != null)
                {
                    Messages.Message(
                        healingResult,
                        pawn,
                        MessageTypeDefOf.PositiveEvent
                    );
                }
                else
                {
                    // No health condition to cure
                    Messages.Message(
                        "MEXY_MiracleCure_NoConditionToCure".Translate(pawn.LabelShort),
                        pawn,
                        MessageTypeDefOf.NeutralEvent
                    );
                }

                // Give some XP to the doctor
                //if (billDoer != null)
                //{
                //    float xpAmount = 1000f;
                //    billDoer.skills?.Learn(SkillDefOf.Medicine, xpAmount);
                //}
            }
        }

        public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null)
        {
            if (thing is not Pawn pawn)
                return false;

            // Check if there's any health condition that can be fixed by resurrector mech serum
            if (HealthUtility.TryGetWorstHealthCondition(pawn, out var _, out var _))
                return true;
                
            // Check for CrumbledMind
            if (pawn.health.hediffSet.HasHediffOrWillBecome(HediffDefOf.CrumbledMind))
                return true;
                
            // Check for CrumblingMind
            if (pawn.health.hediffSet.HasHediffOrWillBecome(HediffDefOf.CrumblingMind))
                return true;


            return false;
        }
    }
}
