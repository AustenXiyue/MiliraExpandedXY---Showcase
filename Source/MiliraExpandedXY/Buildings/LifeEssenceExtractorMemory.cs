using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Buildings;

public class StandardMemoryStorageUnit : ThingWithComps
{
    private static List<SkillDef> skillDefsInDisplayOrder;

    private Dictionary<SkillDef, float> storedSkillXp = new Dictionary<SkillDef, float>();
    private List<SkillDef> skillXpKeys;
    private List<float> skillXpValues;

    internal static List<SkillDef> SkillDefsInDisplayOrder =>
        skillDefsInDisplayOrder ??= DefDatabase<SkillDef>.AllDefsListForReading
            .OrderBy(skillDef => skillDef.listOrder)
            .ToList();

    internal bool HasStoredSkillXp => storedSkillXp.Count > 0;

    public override string LabelNoCount
    {
        get
        {
            if (!HasStoredSkillXp)
            {
                return def.label;
            }

            return def.label + " (" + SkillDefsInDisplayOrder
                .Where(skillDef => StoredSkillXpFor(skillDef) > 0.0001f)
                .Select(skillDef => skillDef.label)
                .ToCommaList() + ")";
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref storedSkillXp, "storedSkillXp", LookMode.Def, LookMode.Value, ref skillXpKeys, ref skillXpValues);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            storedSkillXp ??= new Dictionary<SkillDef, float>();
            for (int i = SkillDefsInDisplayOrder.Count - 1; i >= 0; i--)
            {
                SkillDef skillDef = SkillDefsInDisplayOrder[i];
                if (storedSkillXp.TryGetValue(skillDef, out float value) && value <= 0.0001f)
                {
                    storedSkillXp.Remove(skillDef);
                }
            }
        }
    }

    public override bool CanStackWith(Thing other)
    {
        return false;
    }

    public override string GetInspectString()
    {
        string result = base.GetInspectString();
        if (!HasStoredSkillXp)
        {
            return result;
        }

        string memories = SkillDefsInDisplayOrder
            .Where(skillDef => StoredSkillXpFor(skillDef) > 0.0001f)
            .Select(skillDef => "MEXY_StandardMemoryStorageUnit_MemoryLine".Translate(skillDef.LabelCap, StoredSkillXpFor(skillDef).ToString("F0")).Resolve())
            .ToLineList();
        return result + (result.NullOrEmpty() ? "" : "\n") + "MEXY_StandardMemoryStorageUnit_StoredMemories".Translate() + ":\n" + memories;
    }

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
    {
        foreach (FloatMenuOption option in base.GetFloatMenuOptions(selPawn))
        {
            yield return option;
        }

        if (!HasStoredSkillXp)
        {
            yield return new FloatMenuOption("MEXY_StandardMemoryStorageUnit_NoStoredMemory".Translate(), null);
            yield break;
        }

        if (selPawn?.skills == null)
        {
            yield return new FloatMenuOption("MEXY_StandardMemoryStorageUnit_NoSkillTarget".Translate(), null);
            yield break;
        }

        if (this.IsForbidden(selPawn))
        {
            yield return new FloatMenuOption("CannotUseForbidden".Translate(this.LabelShort), null);
            yield break;
        }

        if (!selPawn.CanReserveAndReach(this, PathEndMode.Touch, Danger.Deadly))
        {
            yield return new FloatMenuOption("CannotUseNoPath".Translate(), null);
            yield break;
        }

        yield return new FloatMenuOption(
            "MEXY_StandardMemoryStorageUnit_Use".Translate(LabelShort),
            delegate
            {
                Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_UseStandardMemoryStorageUnit, this);
                selPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            }
        );
    }

    internal float StoredSkillXpFor(SkillDef skillDef)
    {
        return skillDef != null && storedSkillXp.TryGetValue(skillDef, out float value) ? value : 0f;
    }

    internal void SetStoredSkillXp(SkillDef skillDef, float xp)
    {
        if (skillDef == null)
        {
            return;
        }

        xp = Mathf.Clamp(xp, 0f, 5000f);
        if (xp <= 0.0001f)
        {
            storedSkillXp.Remove(skillDef);
        }
        else
        {
            storedSkillXp[skillDef] = xp;
        }
    }

    internal void ApplyToPawn(Pawn pawn)
    {
        if (pawn?.skills == null || !HasStoredSkillXp)
        {
            Messages.Message("MEXY_StandardMemoryStorageUnit_NoSkillTarget".Translate(), this, MessageTypeDefOf.RejectInput);
            return;
        }

        int appliedCount = 0;
        int skippedCount = 0;
        foreach (SkillDef skillDef in SkillDefsInDisplayOrder)
        {
            float xp = StoredSkillXpFor(skillDef);
            if (xp <= 0.0001f)
            {
                continue;
            }

            SkillRecord skill = pawn.skills.GetSkill(skillDef);
            if (skill == null || skill.TotallyDisabled)
            {
                skippedCount++;
                continue;
            }

            skill.Learn(xp, direct: true, ignoreLearnRate: true);
            appliedCount++;
        }

        if (appliedCount > 0)
        {
            Messages.Message("MEXY_StandardMemoryStorageUnit_Applied".Translate(LabelShort, pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
        }
        if (skippedCount > 0)
        {
            Messages.Message("MEXY_StandardMemoryStorageUnit_SkippedDisabled".Translate(skippedCount, pawn.LabelShortCap), pawn, MessageTypeDefOf.NeutralEvent);
        }

        Destroy(DestroyMode.Vanish);
    }
}

public class ITab_LifeEssenceExtractorMemory : ITab
{
    private readonly HashSet<SkillDef> selectedSkills = new HashSet<SkillDef>();
    private Vector2 scrollPosition;

    private LifeEssenceExtractor_ThingComp ExtractorComp =>
        (SelThing as LifeEssenceExtractor_Building)?.GetComp<LifeEssenceExtractor_ThingComp>();

    public override bool IsVisible => ExtractorComp != null && SelThing.Faction == Faction.OfPlayer;

    public ITab_LifeEssenceExtractorMemory()
    {
        size = new Vector2(520f, 620f);
        labelKey = "MEXY_LifeEssenceExtractor_MemoryTab";
    }

    protected override void FillTab()
    {
        LifeEssenceExtractor_ThingComp extractorComp = ExtractorComp;
        if (extractorComp == null)
        {
            return;
        }

        Rect inRect = new Rect(Vector2.zero, size).ContractedBy(10f);
        Text.Font = GameFont.Small;
        Rect extractButton = new Rect(inRect.x, inRect.y, 110f, 32f);
        if (Widgets.ButtonText(extractButton, "MEXY_LifeEssenceExtractor_MemoryExtract".Translate()))
        {
            if (selectedSkills.Count == 0)
            {
                Messages.Message("MEXY_LifeEssenceExtractor_NoMemorySelected".Translate(), null, MessageTypeDefOf.RejectInput);
            }
            else
            {
                extractorComp.TryExtractMemoryUnit(selectedSkills);
                selectedSkills.RemoveWhere(skillDef => extractorComp.StoredSkillXpFor(skillDef) <= 0.0001f);
            }
        }

        Rect toggleButton = new Rect(extractButton.xMax + 8f, inRect.y, 130f, 32f);
        if (Widgets.ButtonText(toggleButton, "MEXY_LifeEssenceExtractor_MemoryToggleAll".Translate()))
        {
            bool allSelected = StandardMemoryStorageUnit.SkillDefsInDisplayOrder
                .Where(skillDef => extractorComp.StoredSkillXpFor(skillDef) > 0.0001f)
                .All(selectedSkills.Contains);
            selectedSkills.Clear();
            if (!allSelected)
            {
                foreach (SkillDef skillDef in StandardMemoryStorageUnit.SkillDefsInDisplayOrder)
                {
                    if (extractorComp.StoredSkillXpFor(skillDef) > 0.0001f)
                    {
                        selectedSkills.Add(skillDef);
                    }
                }
            }
        }

        Rect outRect = new Rect(inRect.x, inRect.y + 42f, inRect.width, inRect.height - 78f);
        Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, StandardMemoryStorageUnit.SkillDefsInDisplayOrder.Count * 34f + 8f);
        Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect);
        float curY = 4f;
        foreach (SkillDef skillDef in StandardMemoryStorageUnit.SkillDefsInDisplayOrder)
        {
            float stored = extractorComp.StoredSkillXpFor(skillDef);
            Rect row = new Rect(0f, curY, viewRect.width, 30f);
            if (Mouse.IsOver(row))
            {
                Widgets.DrawHighlight(row);
            }

            bool selected = stored > 0.0001f && selectedSkills.Contains(skillDef);
            Widgets.Checkbox(row.x, row.y + 3f, ref selected, disabled: stored <= 0.0001f);
            if (selected)
            {
                selectedSkills.Add(skillDef);
            }
            else
            {
                selectedSkills.Remove(skillDef);
            }

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(row.x + 32f, row.y, row.width * 0.5f, row.height), skillDef.LabelCap);
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(row.xMax - 160f, row.y, 160f, row.height), stored.ToString("F0"));
            Text.Anchor = TextAnchor.UpperLeft;
            curY += 34f;
        }
        Widgets.EndScrollView();
    }
}

public class JobDriver_UseStandardMemoryStorageUnit : JobDriver
{
    private StandardMemoryStorageUnit MemoryUnit => TargetThingA as StandardMemoryStorageUnit;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(TargetA, job, 1, 1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDestroyedOrNull(TargetIndex.A);
        this.FailOnForbidden(TargetIndex.A);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        yield return Toils_General.Wait(60, TargetIndex.A).WithProgressBarToilDelay(TargetIndex.A);
        yield return Toils_General.Do(delegate
        {
            MemoryUnit?.ApplyToPawn(pawn);
        });
    }
}
