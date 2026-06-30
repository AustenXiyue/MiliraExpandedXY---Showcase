using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace MiliraExpandedXY
{
    public class Recipe_RemoveChronicDiseases : Recipe_Surgery
    {
        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            if (billDoer != null)
            {
                // Find all chronic diseases on the pawn
                List<Hediff> chronicHediffs = pawn.health.hediffSet.hediffs
                    .Where(h => h.def.chronic && h.def.isBad) // Only remove bad chronic conditions
                    .ToList();

                if (chronicHediffs.Any())
                {
                    // Remove all chronic diseases
                    foreach (Hediff hediff in chronicHediffs)
                    {
                        pawn.health.RemoveHediff(hediff);
                    }

                    // Send success message
                    string chronicDiseaseNames = string.Join(", ", chronicHediffs.Select(h => h.def.label));
                    Messages.Message(
                        "MEXY_ChronicDiseaseCureSurgery_Success".Translate(billDoer.LabelShort, pawn.LabelShort, chronicDiseaseNames),
                        pawn,
                        MessageTypeDefOf.PositiveEvent
                    );
                }
                else
                {
                    // No chronic diseases found
                    Messages.Message(
                        "MEXY_ChronicDiseaseCureSurgery_NoChronicDiseases".Translate(pawn.LabelShort),
                        pawn,
                        MessageTypeDefOf.NeutralEvent
                    );
                }

                // Give some XP to the doctor
                //if (billDoer != null)
                //{
                //    float xpAmount = 500f;
                //    billDoer.skills?.Learn(SkillDefOf.Medicine, xpAmount);
                //}
            }
        }

        public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null)
        {
            if (!(thing is Pawn pawn))
                return false;

            // Only show this surgery if the pawn has chronic diseases
            return pawn.health.hediffSet.hediffs.Any(h => h.def.chronic && h.def.isBad);
        }
    }
}
