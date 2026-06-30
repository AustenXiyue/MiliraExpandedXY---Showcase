using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY.Buildings;

public class EssenceCultivationPod_Building : Building, ISuspendableThingHolder, IThingHolderWithDrawnPawn
{
    internal const float HealFuelCost = 40f;
    internal const float ResurrectFuelCost = 80f;
    internal const int CycleTicks = GenDate.TicksPerDay * 3;
    private const float TexturePixels = 512f;

    private ThingOwner<Thing> innerContainer;
    private EssenceCultivationMode currentMode = EssenceCultivationMode.None;
    private EssenceCultivationPendingLoadMode pendingLoadMode = EssenceCultivationPendingLoadMode.None;
    private Thing pendingLoadTarget;
    private int ticksRemaining;
    private int ticksTotal;
    private float corpseDamageRatio;
    private bool soulAscensionSynchronizedResurrection;

    private EssenceCultivationPodGraphicExtension GraphicExtension => def.GetModExtension<EssenceCultivationPodGraphicExtension>();

    public EssenceCultivationPod_Building()
    {
        innerContainer = new ThingOwner<Thing>(this, oneStackOnly: true);
    }

    internal bool CycleActive => currentMode != EssenceCultivationMode.None && HeldThing != null;
    public Thing HeldThing => innerContainer.Count > 0 ? innerContainer[0] : null;
    public Pawn HeldPawn => HeldThing as Pawn ?? (HeldThing as Corpse)?.InnerPawn;
    public bool IsContentsSuspended => true;
    public float HeldPawnDrawPos_Y => AltitudeLayer.Pawn.AltitudeFor() + (GraphicExtension?.pawnAltitudeOffset ?? -0.035f);
    public float HeldPawnBodyAngle => HeldThing is Corpse ? Rot4.North.AsAngle : Rotation.Opposite.AsAngle;
    public PawnPosture HeldPawnPosture => HeldThing is Corpse ? PawnPosture.LayingOnGroundFaceUp : PawnPosture.Standing;

    internal string DebugHeldThingLabel => HeldThing == null
        ? "null"
        : $"{HeldThing.LabelShort} holder={HeldThing.ParentHolder?.GetType().Name ?? "null"} spawned={HeldThing.Spawned} destroyed={HeldThing.Destroyed}";

    private bool PoweredOn
    {
        get
        {
            CompPowerTrader power = this.GetComp<CompPowerTrader>();
            CompFlickable flickable = this.GetComp<CompFlickable>();
            return (power == null || power.PowerOn) && (flickable == null || flickable.SwitchIsOn);
        }
    }

    internal bool HasPendingLoad => pendingLoadMode != EssenceCultivationPendingLoadMode.None && pendingLoadTarget != null;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
        Scribe_Values.Look(ref currentMode, "currentMode", EssenceCultivationMode.None);
        Scribe_Values.Look(ref pendingLoadMode, "pendingLoadMode", EssenceCultivationPendingLoadMode.None);
        Scribe_References.Look(ref pendingLoadTarget, "pendingLoadTarget");
        Scribe_Values.Look(ref ticksRemaining, "ticksRemaining", 0);
        Scribe_Values.Look(ref ticksTotal, "ticksTotal", 0);
        Scribe_Values.Look(ref corpseDamageRatio, "corpseDamageRatio", 0f);
        Scribe_Values.Look(ref soulAscensionSynchronizedResurrection, "soulAscensionSynchronizedResurrection", false);
        if (Scribe.mode == LoadSaveMode.PostLoadInit && innerContainer == null)
        {
            innerContainer = new ThingOwner<Thing>(this, oneStackOnly: true);
        }
    }

    protected override void Tick()
    {
        base.Tick();
        if (HasPendingLoad && !IsPendingLoadTargetStillValid())
        {
            ClearPendingLoad();
        }
        if (!CycleActive || !PoweredOn)
        {
            return;
        }

        ticksRemaining--;
        if (ticksRemaining <= 0)
        {
            FinishCycle();
        }
    }

    public override string GetInspectString()
    {
        string text = base.GetInspectString();
        List<string> lines = new List<string>();
        if (CycleActive)
        {
            float progress = ticksTotal > 0 ? 1f - ticksRemaining / (float)ticksTotal : 1f;
            lines.Add(
                "MEXY_EssencePod_InspectCycle".Translate(
                    ("MEXY_EssencePod_Mode_" + currentMode).Translate(),
                    HeldPawn?.LabelShort ?? HeldThing.LabelShort,
                    ticksRemaining.ToStringTicksToPeriod(),
                    progress.ToStringPercent()
                )
            );
        }
        if (HasPendingLoad)
        {
            lines.Add("MEXY_EssencePod_InspectPendingLoad".Translate(("MEXY_EssencePod_Mode_" + pendingLoadMode).Translate(), pendingLoadTarget.LabelShort));
        }
        if (!PoweredOn && (CycleActive || HasPendingLoad))
        {
            lines.Add("MEXY_EssencePod_PausedNoPower".Translate());
        }

        if (lines.Count == 0)
        {
            return text;
        }
        string line = string.Join("\n", lines);
        return text.NullOrEmpty() ? line : text + "\n" + line;
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (Gizmo gizmo in base.GetGizmos())
        {
            yield return gizmo;
        }

        yield return new Gizmo_EssenceCultivationPodPanel(this);

        Command_Action debugFinish = new Command_Action
        {
            defaultLabel = "Debug: finish cycle",
            defaultDesc = "Immediately complete the current essence cultivation cycle.",
            icon = null,
            action = FinishCycle,
        };
        if (!Prefs.DevMode || !DebugSettings.godMode)
        {
            yield break;
        }
        if (!CycleActive)
        {
            debugFinish.Disable("No active cycle.");
        }
        yield return debugFinish;
    }

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
    {
        foreach (FloatMenuOption option in base.GetFloatMenuOptions(selPawn))
        {
            yield return option;
        }

        if (selPawn == null || selPawn.Dead || selPawn.Downed || !selPawn.Spawned)
        {
            yield break;
        }

        string healingReason = CannotUsePawnForDirectHealing(selPawn);
        string healingLabel = "MEXY_EssencePod_FloatMenuEnterHealing".Translate(LabelShort)
            + (healingReason == null ? "" : ": " + healingReason);
        yield return new FloatMenuOption(
            healingLabel,
            healingReason == null ? () => OrderDirectHealingPawn(selPawn) : null
        );

        yield return new FloatMenuOption(
            "MEXY_EssencePod_FloatMenuHaulCorpse".Translate(LabelShort),
            () => OpenLoadTargetMenu(selPawn, EssenceCultivationPendingLoadMode.ResurrectionCorpse)
        );

        yield return new FloatMenuOption(
            "MEXY_EssencePod_FloatMenuHaulDownedPawn".Translate(LabelShort),
            () => OpenLoadTargetMenu(selPawn, EssenceCultivationPendingLoadMode.HealingPawn)
        );
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        EjectContents(MapHeld);
        base.Destroy(mode);
    }

    public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
    {
        Map map = Map;
        EjectContents(map);
        base.DeSpawn(mode);
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        Graphic.Draw(drawLoc, Rotation, this);
        DrawHeldPawn(drawLoc);
        DrawTank(drawLoc);
        Comps_DrawAt(drawLoc, flip);
        Comps_PostDraw();
    }

    public override void DrawGUIOverlay()
    {
        base.DrawGUIOverlay();
        if (!Find.ScreenshotModeHandler.Active && HeldPawn != null)
        {
            GenMapUI.DrawThingLabel(this, HeldPawn.LabelShort, GenMapUI.DefaultThingLabelColor);
        }
    }

    public ThingOwner GetDirectlyHeldThings()
    {
        return innerContainer;
    }

    public void GetChildHolders(List<IThingHolder> outChildren)
    {
        ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
    }

    internal bool TryAcceptPawn(Pawn pawn)
    {
        if (pawn == null || !CanStartCycle(HealFuelCost) || !CanHealPawn(pawn))
        {
            return false;
        }
        if (HasPendingLoad && pendingLoadTarget != pawn)
        {
            return false;
        }

        if (!TryConsumeFuel(HealFuelCost))
        {
            return false;
        }

        currentMode = EssenceCultivationMode.Healing;
        ticksTotal = CycleTicks;
        ticksRemaining = CycleTicks;
        corpseDamageRatio = 0f;
        soulAscensionSynchronizedResurrection = false;
        bool selected = pawn.Spawned && Find.Selector.IsSelected(pawn);
        pawn.DeSpawnOrDeselect();
        if (pawn.holdingOwner != null)
        {
            pawn.holdingOwner.TryTransferToContainer(pawn, innerContainer);
        }
        else
        {
            innerContainer.TryAdd(pawn);
        }
        if (selected)
        {
            Find.Selector.Select(pawn, playSound: false, forceDesignatorDeselect: false);
        }
        Messages.Message("MEXY_EssencePod_HealingStarted".Translate(pawn.LabelShort), this, MessageTypeDefOf.PositiveEvent, false);
        ClearPendingLoad();
        return true;
    }

    internal bool TryAcceptCorpse(Corpse corpse)
    {
        if (corpse == null || !CanStartCycle(ResurrectFuelCost) || !IsValidResurrectionTarget(corpse))
        {
            return false;
        }
        if (HasPendingLoad && pendingLoadTarget != corpse)
        {
            return false;
        }

        float damageRatio = CalculateCorpseDamageRatio(corpse);
        bool hasSoulAscensionSynchronizer = corpse.InnerPawn?.health?.hediffSet?.GetFirstHediffOfDef(Defof_MEXY.MEXY_SoulAscensionSynchronizer) != null;
        bool selected = corpse.Spawned && Find.Selector.IsSelected(corpse);
        string label = corpse.InnerPawn.LabelShort;
        if (!TryStoreInInnerContainer(corpse))
        {
            Messages.Message("MEXY_EssencePod_InvalidTarget".Translate(), this, MessageTypeDefOf.RejectInput, false);
            return false;
        }
        SyncHeldCorpseDrawAnchor(corpse);

        if (!TryConsumeFuel(ResurrectFuelCost))
        {
            EjectContents(Map);
            return false;
        }

        currentMode = EssenceCultivationMode.Resurrection;
        ticksTotal = hasSoulAscensionSynchronizer ? Mathf.Max(1, CycleTicks / 2) : CycleTicks;
        ticksRemaining = ticksTotal;
        corpseDamageRatio = damageRatio;
        soulAscensionSynchronizedResurrection = hasSoulAscensionSynchronizer;
        if (selected)
        {
            Find.Selector.Select(corpse, playSound: false, forceDesignatorDeselect: false);
        }
        Messages.Message("MEXY_EssencePod_ResurrectionStarted".Translate(label), this, MessageTypeDefOf.PositiveEvent, false);
        ClearPendingLoad();
        return true;
    }

    private void OpenHealingPawnMenu()
    {
        List<FloatMenuOption> options = new List<FloatMenuOption>();
        foreach (Pawn pawn in Map.mapPawns.FreeColonistsSpawned)
        {
            string reason = CannotUsePawnForHealingMenu(pawn);
            options.Add(
                new FloatMenuOption(
                    pawn.LabelShortCap + (reason == null ? "" : ": " + reason),
                    reason == null ? () => OrderHealingPawn(pawn) : null
                )
            );
        }

        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption("MEXY_EssencePod_NoEligiblePawns".Translate(), null));
        }
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private void OrderHealingPawn(Pawn pawn)
    {
        if (pawn?.Downed == true)
        {
            SetPendingLoad(pawn, EssenceCultivationPendingLoadMode.HealingPawn);
            return;
        }

        OrderDirectHealingPawn(pawn);
    }

    private void OrderDirectHealingPawn(Pawn pawn)
    {
        Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_EnterEssenceCultivationPod, this);
        job.playerForced = true;
        pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }

    private void OrderLoadTarget(Pawn hauler, Thing target, EssenceCultivationPendingLoadMode mode)
    {
        Job job = MakeLoadJob(target, mode);
        if (job == null)
        {
            return;
        }
        job.playerForced = true;
        hauler.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }

    private void OpenLoadTargetMenu(Pawn hauler, EssenceCultivationPendingLoadMode mode)
    {
        List<FloatMenuOption> options = new List<FloatMenuOption>();
        IEnumerable<Thing> targets = mode == EssenceCultivationPendingLoadMode.ResurrectionCorpse
            ? Map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).OfType<Corpse>().Cast<Thing>()
            : Map.mapPawns.FreeColonistsSpawned.Where(p => p.Downed).Cast<Thing>();

        foreach (Thing target in targets)
        {
            string reason = CannotUsePawnForLoad(hauler, target, mode, checkPodStart: true, forced: true);
            Thing capturedTarget = target;
            options.Add(
                new FloatMenuOption(
                    target.LabelShortCap + (reason == null ? "" : ": " + reason),
                    reason == null ? () => OrderLoadTarget(hauler, capturedTarget, mode) : null
                )
            );
        }

        if (options.Count == 0)
        {
            options.Add(
                new FloatMenuOption(
                    (mode == EssenceCultivationPendingLoadMode.ResurrectionCorpse
                        ? "MEXY_EssencePod_NoEligibleCorpses"
                        : "MEXY_EssencePod_NoEligibleDownedPawns").Translate(),
                    null
                )
            );
        }
        Find.WindowStack.Add(new FloatMenu(options));
    }

    internal Job PendingLoadJobFor(Pawn hauler, bool forced = false)
    {
        if (!HasPendingLoad || CannotUsePawnForLoad(hauler, pendingLoadTarget, pendingLoadMode, checkPodStart: true, forced) != null)
        {
            return null;
        }
        return MakeLoadJob(pendingLoadTarget, pendingLoadMode);
    }

    private Job MakeLoadJob(Thing target, EssenceCultivationPendingLoadMode mode)
    {
        JobDef jobDef = mode == EssenceCultivationPendingLoadMode.ResurrectionCorpse
            ? Defof_MEXY.MEXY_LoadCorpseToEssenceCultivationPod
            : Defof_MEXY.MEXY_LoadPawnToEssenceCultivationPod;
        Job job = JobMaker.MakeJob(jobDef, target, this);
        job.count = 1;
        return job;
    }

    private void SetPendingLoad(Thing target, EssenceCultivationPendingLoadMode mode)
    {
        string reason = CannotUseTargetForPendingLoad(target, mode, checkPodStart: true, requireSpawned: true);
        if (reason != null)
        {
            Messages.Message(reason, this, MessageTypeDefOf.RejectInput, false);
            return;
        }

        pendingLoadTarget = target;
        pendingLoadMode = mode;
        Messages.Message("MEXY_EssencePod_PendingQueued".Translate(target.LabelShort, LabelShort), this, MessageTypeDefOf.TaskCompletion, false);
    }

    private void ClearPendingLoad()
    {
        pendingLoadTarget = null;
        pendingLoadMode = EssenceCultivationPendingLoadMode.None;
    }

    private string CannotStartCycleReason(float fuelCost)
    {
        if (CycleActive)
        {
            return "MEXY_EssencePod_AlreadyWorking".Translate();
        }
        if (!PoweredOn)
        {
            return "NoPower".Translate().CapitalizeFirst();
        }
        CompRefuelable refuelable = this.GetComp<CompRefuelable>();
        if (refuelable == null || refuelable.Fuel + 0.0001f < fuelCost)
        {
            return "MEXY_EssencePod_NotEnoughLifeEssence".Translate(fuelCost.ToString("F0"));
        }
        return null;
    }

    private bool CanStartCycle(float fuelCost)
    {
        return CannotStartCycleReason(fuelCost) == null;
    }

    private string CannotUsePawnForHealingMenu(Pawn pawn)
    {
        if (pawn == null || pawn.Dead || !pawn.Spawned)
        {
            return "MEXY_EssencePod_InvalidTarget".Translate();
        }
        if (!CanHealPawn(pawn))
        {
            return "MEXY_EssencePod_NoHealableCondition".Translate();
        }
        if (pawn.Downed)
        {
            return CannotUseTargetForPendingLoad(pawn, EssenceCultivationPendingLoadMode.HealingPawn, checkPodStart: true, requireSpawned: true);
        }
        return CannotUsePawnForDirectHealing(pawn);
    }

    private string CannotUsePawnForDirectHealing(Pawn pawn)
    {
        if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned)
        {
            return "MEXY_EssencePod_InvalidTarget".Translate();
        }
        if (HasPendingLoad)
        {
            return "MEXY_EssencePod_PendingAlreadyQueued".Translate();
        }
        string startReason = CannotStartCycleReason(HealFuelCost);
        if (startReason != null)
        {
            return startReason;
        }
        if (!pawn.CanReach(this, PathEndMode.InteractionCell, Danger.Deadly))
        {
            return "NoPath".Translate().CapitalizeFirst();
        }
        if (!CanHealPawn(pawn))
        {
            return "MEXY_EssencePod_NoHealableCondition".Translate();
        }
        return null;
    }

    private string CannotUsePawnForLoad(Pawn hauler, Thing target, EssenceCultivationPendingLoadMode mode, bool checkPodStart, bool forced)
    {
        if (hauler == null || hauler.Dead || hauler.Downed || !hauler.Spawned)
        {
            return "MEXY_EssencePod_InvalidTarget".Translate();
        }
        string targetReason = CannotUseTargetForPendingLoad(target, mode, checkPodStart, requireSpawned: true);
        if (targetReason != null)
        {
            return targetReason;
        }
        if (target == hauler)
        {
            return "MEXY_EssencePod_InvalidTarget".Translate();
        }
        if (!hauler.CanReserve(target, 1, -1, null, forced) || !hauler.CanReserve(this, 1, -1, null, forced))
        {
            return "Reserved".Translate();
        }
        if (!hauler.CanReach(target, PathEndMode.ClosestTouch, Danger.Deadly) || !hauler.CanReach(this, PathEndMode.InteractionCell, Danger.Deadly))
        {
            return "NoPath".Translate().CapitalizeFirst();
        }
        return null;
    }

    private string CannotUseTargetForPendingLoad(Thing target, EssenceCultivationPendingLoadMode mode, bool checkPodStart, bool requireSpawned)
    {
        if (target == null || target.Destroyed || mode == EssenceCultivationPendingLoadMode.None)
        {
            return "MEXY_EssencePod_InvalidTarget".Translate();
        }
        if (checkPodStart)
        {
            string startReason = CannotStartCycleReason(mode == EssenceCultivationPendingLoadMode.ResurrectionCorpse ? ResurrectFuelCost : HealFuelCost);
            if (startReason != null)
            {
                return startReason;
            }
        }
        if (requireSpawned && !target.Spawned)
        {
            return "MEXY_EssencePod_InvalidTarget".Translate();
        }
        if (mode == EssenceCultivationPendingLoadMode.ResurrectionCorpse)
        {
            return target is Corpse corpse && IsValidResurrectionTarget(corpse)
                ? null
                : "MEXY_Resurrection_InvalidTarget".Translate();
        }
        if (target is not Pawn pawn || pawn.Dead || !pawn.Downed)
        {
            return "MEXY_EssencePod_InvalidTarget".Translate();
        }
        return CanHealPawn(pawn) ? null : "MEXY_EssencePod_NoHealableCondition".Translate();
    }

    private bool IsPendingLoadTargetStillValid()
    {
        return !HasPendingLoad || CannotUseTargetForPendingLoad(pendingLoadTarget, pendingLoadMode, checkPodStart: false, requireSpawned: false) == null;
    }

    private bool TryConsumeFuel(float amount)
    {
        CompRefuelable refuelable = this.GetComp<CompRefuelable>();
        if (refuelable == null || refuelable.Fuel + 0.0001f < amount)
        {
            Messages.Message("MEXY_EssencePod_NotEnoughLifeEssence".Translate(amount.ToString("F0")), this, MessageTypeDefOf.RejectInput, false);
            return false;
        }
        refuelable.ConsumeFuel(amount);
        return true;
    }

    private bool TryStoreInInnerContainer(Thing thing)
    {
        if (thing == null || innerContainer == null || innerContainer.Contains(thing))
        {
            return thing != null && innerContainer != null && innerContainer.Contains(thing);
        }
        if (!innerContainer.CanAcceptAnyOf(thing, false))
        {
            return false;
        }
        if (thing.holdingOwner != null)
        {
            return thing.holdingOwner.TryTransferToContainer(thing, innerContainer, false);
        }
        if (thing.Spawned)
        {
            thing.DeSpawnOrDeselect();
        }
        return innerContainer.TryAdd(thing, false);
    }

    private void SyncHeldCorpseDrawAnchor(Corpse corpse)
    {
        if (corpse == null || corpse.ParentHolder is not EssenceCultivationPod_Building)
        {
            return;
        }
        corpse.Position = Position;
        if (corpse.InnerPawn != null)
        {
            corpse.InnerPawn.Position = Position;
        }
    }

    private void FinishCycle()
    {
        if (currentMode == EssenceCultivationMode.Healing && HeldThing is Pawn pawn)
        {
            FinishHealing(pawn);
        }
        else if (currentMode == EssenceCultivationMode.Resurrection && HeldThing is Corpse corpse)
        {
            FinishResurrection(corpse);
        }
        else
        {
            EjectContents(Map);
        }

        currentMode = EssenceCultivationMode.None;
        ticksRemaining = 0;
        ticksTotal = 0;
        corpseDamageRatio = 0f;
        soulAscensionSynchronizedResurrection = false;
        ClearPendingLoad();
    }

    private void FinishHealing(Pawn pawn)
    {
        innerContainer.TryDrop(pawn, InteractionCell, Map, ThingPlaceMode.Near, out Thing dropped);
        if (dropped is Pawn healedPawn)
        {
            TaggedString message = HealthUtility.FixWorstHealthCondition(healedPawn);
            SoundDefOf.MechSerumUsed.PlayOneShot(SoundInfo.InMap(healedPawn));
            if (!message.NullOrEmpty())
            {
                Messages.Message(message, healedPawn, MessageTypeDefOf.PositiveEvent);
            }
            Messages.Message("MEXY_EssencePod_HealingCompleted".Translate(healedPawn.LabelShort), healedPawn, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    private void FinishResurrection(Corpse corpse)
    {
        Pawn innerPawn = corpse.InnerPawn;
        if (innerPawn == null)
        {
            EjectContents(Map);
            return;
        }

        if (ResurrectionUtility.TryResurrect(innerPawn, new ResurrectionParams { dontSpawn = true }))
        {
            innerContainer.Remove(corpse);
            GenSpawn.Spawn(innerPawn, InteractionCell, Map, WipeMode.Vanish);
            if (!soulAscensionSynchronizedResurrection)
            {
                ApplyResurrectionCosts(innerPawn, corpseDamageRatio);
            }
            SoundDefOf.MechSerumUsed.PlayOneShot(SoundInfo.InMap(innerPawn));
            Messages.Message("MessagePawnResurrected".Translate(innerPawn), innerPawn, MessageTypeDefOf.PositiveEvent);
            if (Defof_MEXY.Mote_ResurrectFlashOracle != null)
            {
                MoteMaker.MakeStaticMote(innerPawn.Position, innerPawn.Map, Defof_MEXY.Mote_ResurrectFlashOracle);
            }
        }
        else
        {
            EjectContents(Map);
        }
    }

    private void ApplyResurrectionCosts(Pawn pawn, float damageRatio)
    {
        if (pawn.skills != null && damageRatio > 0f)
        {
            foreach (SkillRecord skill in pawn.skills.skills)
            {
                if (skill.TotallyDisabled)
                {
                    continue;
                }

                float xpToLose = Mathf.Max(0f, skill.XpTotalEarned + skill.xpSinceLastLevel) * damageRatio;
                if (xpToLose > 0f)
                {
                    skill.Learn(-xpToLose, direct: true, ignoreLearnRate: true);
                }
            }
        }

        int comaTicks = Mathf.RoundToInt(Mathf.Lerp(GenDate.TicksPerDay / 2f, GenDate.TicksPerDay, Mathf.Clamp01(damageRatio / 0.5f)));
        Hediff coma = pawn.health.hediffSet.GetFirstHediffOfDef(Defof_MEXY.MEXY_EssencePodResurrectionComa);
        if (coma == null)
        {
            coma = HediffMaker.MakeHediff(Defof_MEXY.MEXY_EssencePodResurrectionComa, pawn);
            pawn.health.AddHediff(coma);
        }
        if (coma.TryGetComp<HediffComp_Disappears>() is { } comp)
        {
            comp.ticksToDisappear = Mathf.Max(comp.ticksToDisappear, comaTicks);
        }

        Find.LetterStack.ReceiveLetter(
            "MEXY_EssencePod_ResurrectionLetterTitle".Translate(),
            "MEXY_EssencePod_ResurrectionLetterText".Translate(pawn.LabelShort, damageRatio.ToStringPercent(), comaTicks.ToStringTicksToPeriod()),
            LetterDefOf.NeutralEvent,
            pawn
        );
    }

    private void EjectContents(Map map)
    {
        if (map != null && innerContainer != null && innerContainer.Count > 0)
        {
            innerContainer.TryDropAll(InteractionCell, map, ThingPlaceMode.Near);
        }
        currentMode = EssenceCultivationMode.None;
        ticksRemaining = 0;
        ticksTotal = 0;
        corpseDamageRatio = 0f;
        soulAscensionSynchronizedResurrection = false;
        ClearPendingLoad();
    }

    private void DrawTank(Vector3 drawLoc)
    {
        EssenceCultivationPodGraphicExtension graphicExtension = GraphicExtension;
        if (graphicExtension?.tankGraphicData != null)
        {
            DrawGraphicLayer(
                graphicExtension.tankGraphicData,
                drawLoc,
                AltitudeLayer.Pawn.AltitudeFor() + graphicExtension.tankAltitudeOffset,
                TankPixelOffset(graphicExtension)
            );
        }
    }

    private void DrawGraphicLayer(GraphicData graphicData, Vector3 drawLoc, float altitude, Vector3 extraOffset)
    {
        if (graphicData?.Graphic == null)
        {
            return;
        }

        Vector3 pos = drawLoc + extraOffset;
        pos.y = altitude;
        graphicData.Graphic.Draw(pos, Rotation, this);
    }

    private Vector3 TankPixelOffset(EssenceCultivationPodGraphicExtension graphicExtension)
    {
        float pixels = Rotation == Rot4.East || Rotation == Rot4.West
            ? graphicExtension.tankEastWestPixelYOffset
            : graphicExtension.tankNorthSouthPixelYOffset;
        float worldOffset = graphicExtension.tankGraphicData.drawSize.y * pixels / TexturePixels;
        return new Vector3(0f, 0f, worldOffset);
    }

    private void DrawHeldPawn(Vector3 drawLoc)
    {
        Pawn pawn = HeldPawn;
        if (pawn == null)
        {
            return;
        }
        EssenceCultivationPodGraphicExtension graphicExtension = GraphicExtension;
        drawLoc += FloatingOffset();
        Rot4 visualRotation = Rotation.Opposite;
        if (graphicExtension != null)
        {
            drawLoc += visualRotation == Rot4.North ? graphicExtension.heldPawnNorthDrawOffset
                : visualRotation == Rot4.East ? graphicExtension.heldPawnEastDrawOffset
                : visualRotation == Rot4.West ? graphicExtension.heldPawnWestDrawOffset
                : graphicExtension.heldPawnSouthDrawOffset;
        }
        drawLoc.y = HeldPawnDrawPos_Y;
        Rot4 bodyFacing = visualRotation;
        pawn.Drawer.renderer.DynamicDrawPhaseAt(DrawPhase.Draw, drawLoc, bodyFacing, neverAimWeapon: true);
    }

    private Vector3 FloatingOffset()
    {
        float num = Find.TickManager.TicksGame % 500f / 500f;
        float z = Mathf.Sin(Mathf.PI * num);
        return new Vector3(0f, 0f, z * z * 0.04f);
    }

    internal static bool CanHealPawn(Pawn pawn)
    {
        return pawn?.health != null && HealthUtility.TryGetWorstHealthCondition(pawn, out _, out _);
    }

    internal static bool IsValidResurrectionTarget(Corpse corpse)
    {
        if (corpse?.InnerPawn?.RaceProps == null)
        {
            return false;
        }
        if (!corpse.InnerPawn.RaceProps.IsFlesh)
        {
            return false;
        }
        if (corpse.InnerPawn.Faction != null && corpse.InnerPawn.Faction.HostileTo(Faction.OfPlayer))
        {
            return false;
        }
        return true;
    }

    private static float CalculateCorpseDamageRatio(Corpse corpse)
    {
        Pawn pawn = corpse?.InnerPawn;
        if (pawn?.health?.hediffSet == null || pawn.RaceProps?.body?.AllParts == null)
        {
            return 0f;
        }

        float max = 0f;
        float current = 0f;
        foreach (BodyPartRecord part in pawn.RaceProps.body.AllParts)
        {
            if (part.def.conceptual)
            {
                continue;
            }
            float partMax = part.def.GetMaxHealth(pawn);
            max += partMax;
            current += Mathf.Clamp(pawn.health.hediffSet.GetPartHealth(part), 0f, partMax);
        }
        return max <= 0f ? 0f : Mathf.Clamp01(1f - current / max);
    }

    [StaticConstructorOnStartup]
    private sealed class Gizmo_EssenceCultivationPodPanel : Gizmo
    {
        private const float Width = 560f;
        private const float PanelHeight = Gizmo.Height;
        private const float Padding = 6f;
        private const float EdgeGap = 4f;
        private const float ButtonWidth = 86f;
        private const float ButtonHeight = 20f;
        private const float ButtonGap = (67f - ButtonHeight * 3f) / 2f;
        private const float BarHeight = ButtonHeight;
        private static readonly Color ColorPanelBorder = new(51f / 255f, 65f / 255f, 85f / 255f, 0.55f);
        private static readonly Color ColorPanelFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.72f);
        private static readonly Color ColorToolbarFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.55f);
        private static readonly Color ColorBorderHover = new(31f / 255f, 190f / 255f, 214f / 255f, 0.5f);
        private static readonly Color ColorCornerTrim = new(31f / 255f, 190f / 255f, 214f / 255f, 0.6f);
        private static readonly Color ColorHeaderAccent = new(34f / 255f, 211f / 255f, 238f / 255f, 1f);
        private static readonly Color ColorHeaderSubtitle = new(144f / 255f, 161f / 255f, 185f / 255f, 1f);
        private static readonly Color ColorSelectedFill = new(34f / 255f, 211f / 255f, 238f / 255f, 0.2f);
        private static readonly Color ColorDisabledText = new(148f / 255f, 163f / 255f, 184f / 255f, 0.55f);
        private static readonly Texture2D HealingFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.62f));
        private static readonly Texture2D ResurrectionFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(31f / 255f, 190f / 255f, 214f / 255f, 0.55f));
        private static readonly Texture2D EmptyBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.9f));
        private readonly EssenceCultivationPod_Building module;

        public Gizmo_EssenceCultivationPodPanel(EssenceCultivationPod_Building module)
        {
            this.module = module;
            Order = -9999f;
        }

        public override float GetWidth(float maxWidth) => Width;

        public override GizmoResult GizmoOnGUI(Vector2 top, float maxWidth, GizmoRenderParms parms)
        {
            Rect panel = new(top.x, top.y, GetWidth(maxWidth), PanelHeight);
            DrawCodexFrame(panel, ColorPanelFill, ColorPanelBorder, ColorCornerTrim, 14f, 2f);

            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            Color oldColor = GUI.color;

            float leftX = panel.x + EdgeGap;
            float infoY = panel.y + EdgeGap;
            Rect headerRect = new(leftX, infoY, 190f, ButtonHeight);
            Rect detailRect = new(headerRect.xMax + Padding, infoY, panel.xMax - headerRect.xMax - Padding - EdgeGap, ButtonHeight);

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = Color.white;
            Widgets.Label(headerRect, HeaderText);
            GUI.color = ColorHeaderSubtitle;
            Widgets.Label(detailRect, DetailText);
            GUI.color = Color.white;

            Rect healingButton = new(leftX, infoY + ButtonHeight + ButtonGap, ButtonWidth, ButtonHeight);
            Rect resurrectionButton = new(leftX, healingButton.yMax + ButtonGap, ButtonWidth, ButtonHeight);
            string healingDisabled = module.CannotStartCycleReason(HealFuelCost);
            string resurrectionDisabled = module.CannotStartCycleReason(ResurrectFuelCost);
            if (DrawCodexButton(healingButton, "MEXY_EssencePod_GizmoHealButton".Translate(), module.currentMode == EssenceCultivationMode.Healing, healingDisabled))
            {
                module.OpenHealingPawnMenu();
            }
            TooltipHandler.TipRegion(healingButton, ButtonTooltip("MEXY_EssencePod_StartHealingDesc".Translate(HealFuelCost, CycleTicks.ToStringTicksToPeriod()), healingDisabled));
            if (DrawCodexButton(resurrectionButton, "MEXY_EssencePod_GizmoResurrectButton".Translate(), module.currentMode == EssenceCultivationMode.Resurrection, resurrectionDisabled))
            {
                BeginResurrectionTargeting();
            }
            TooltipHandler.TipRegion(resurrectionButton, ButtonTooltip("MEXY_EssencePod_StartResurrectionDesc".Translate(ResurrectFuelCost, CycleTicks.ToStringTicksToPeriod()), resurrectionDisabled));

            float barX = healingButton.xMax + Padding;
            float barWidth = panel.xMax - barX - Padding;
            Rect healingBarRect = new(barX, healingButton.center.y - BarHeight * 0.5f, barWidth, BarHeight);
            Rect resurrectionBarRect = new(barX, resurrectionButton.center.y - BarHeight * 0.5f, barWidth, BarHeight);
            DrawProgressBar(healingBarRect, HealingProgressFill, HealingProgressLabel, HealingFillTex);
            DrawProgressBar(resurrectionBarRect, ResurrectionProgressFill, ResurrectionProgressLabel, ResurrectionFillTex);

            TooltipHandler.TipRegion(headerRect, TooltipText);
            TooltipHandler.TipRegion(detailRect, TooltipText);
            TooltipHandler.TipRegion(healingBarRect, TooltipText);
            TooltipHandler.TipRegion(resurrectionBarRect, TooltipText);
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            GUI.color = oldColor;
            return new GizmoResult(GizmoState.Clear);
        }

        private string HeaderText
        {
            get
            {
                if (module.CycleActive)
                {
                    return "MEXY_EssencePod_GizmoActive".Translate(
                        ("MEXY_EssencePod_Mode_" + module.currentMode).Translate(),
                        module.HeldPawn?.LabelShort ?? module.HeldThing.LabelShort
                    );
                }
                if (module.HasPendingLoad)
                {
                    return "MEXY_EssencePod_GizmoPending".Translate(
                        ("MEXY_EssencePod_Mode_" + module.pendingLoadMode).Translate(),
                        module.pendingLoadTarget.LabelShort
                    );
                }
                return "MEXY_EssencePod_GizmoIdle".Translate();
            }
        }

        private string DetailText
        {
            get
            {
                List<string> lines = new();
                if (module.CycleActive)
                {
                    lines.Add("MEXY_EssencePod_GizmoRemaining".Translate(module.ticksRemaining.ToStringTicksToPeriod()));
                    if (module.currentMode == EssenceCultivationMode.Resurrection)
                    {
                        lines.Add(MemoryLossText(module.corpseDamageRatio, module.soulAscensionSynchronizedResurrection));
                    }
                }
                else if (module.HasPendingLoad)
                {
                    lines.Add("MEXY_EssencePod_GizmoQueued".Translate());
                    if (module.pendingLoadMode == EssenceCultivationPendingLoadMode.ResurrectionCorpse && module.pendingLoadTarget is Corpse corpse)
                    {
                        bool synchronized = corpse.InnerPawn?.health?.hediffSet?.GetFirstHediffOfDef(Defof_MEXY.MEXY_SoulAscensionSynchronizer) != null;
                        lines.Add(MemoryLossText(CalculateCorpseDamageRatio(corpse), synchronized));
                    }
                }
                else
                {
                    lines.Add("MEXY_EssencePod_GizmoReady".Translate(CycleTicks.ToStringTicksToPeriod()));
                }
                if (!module.PoweredOn && (module.CycleActive || module.HasPendingLoad))
                {
                    lines.Add("MEXY_EssencePod_PausedNoPower".Translate());
                }
                return string.Join("  /  ", lines);
            }
        }

        private float HealingProgressFill => module.CycleActive && module.currentMode == EssenceCultivationMode.Healing && module.ticksTotal > 0
            ? Mathf.Clamp01(1f - module.ticksRemaining / (float)module.ticksTotal)
            : 0f;

        private float ResurrectionProgressFill => module.CycleActive && module.currentMode == EssenceCultivationMode.Resurrection && module.ticksTotal > 0
            ? Mathf.Clamp01(1f - module.ticksRemaining / (float)module.ticksTotal)
            : 0f;

        private string HealingProgressLabel
        {
            get
            {
                if (module.CycleActive && module.currentMode == EssenceCultivationMode.Healing)
                {
                    return "MEXY_EssencePod_GizmoHealProgress".Translate(HealingProgressFill.ToStringPercent());
                }
                if (module.pendingLoadMode == EssenceCultivationPendingLoadMode.HealingPawn)
                {
                    return "MEXY_EssencePod_GizmoHealQueued".Translate();
                }
                return "MEXY_EssencePod_GizmoHealReady".Translate(HealFuelCost.ToString("F0"), CycleTicks.ToStringTicksToPeriod());
            }
        }

        private string ResurrectionProgressLabel
        {
            get
            {
                if (module.CycleActive && module.currentMode == EssenceCultivationMode.Resurrection)
                {
                    return "MEXY_EssencePod_GizmoResurrectionProgress".Translate(ResurrectionProgressFill.ToStringPercent());
                }
                if (module.pendingLoadMode == EssenceCultivationPendingLoadMode.ResurrectionCorpse)
                {
                    return "MEXY_EssencePod_GizmoResurrectionQueued".Translate();
                }
                return "MEXY_EssencePod_GizmoResurrectionReady".Translate(ResurrectFuelCost.ToString("F0"), CycleTicks.ToStringTicksToPeriod());
            }
        }

        private string TooltipText
        {
            get
            {
                List<string> lines = new()
                {
                    HeaderText,
                    DetailText,
                    HealingProgressLabel,
                    ResurrectionProgressLabel,
                };
                return string.Join("\n", lines);
            }
        }

        private void BeginResurrectionTargeting()
        {
            TargetingParameters targetingParams = new()
            {
                canTargetPawns = false,
                canTargetCorpses = true,
                canTargetBuildings = false,
                canTargetLocations = false,
                mapObjectTargetsMustBeAutoAttackable = false,
                validator = t => t.Thing is Corpse corpse && IsValidResurrectionTarget(corpse),
            };
            Find.Targeter.BeginTargeting(targetingParams, target =>
            {
                if (target.Thing is Corpse corpse)
                {
                    module.SetPendingLoad(corpse, EssenceCultivationPendingLoadMode.ResurrectionCorpse);
                }
            });
        }

        private string MemoryLossText(float damageRatio, bool synchronized)
        {
            return synchronized
                ? "MEXY_EssencePod_GizmoMemoryLossPrevented".Translate()
                : "MEXY_EssencePod_GizmoMemoryLoss".Translate(Mathf.Clamp01(damageRatio).ToStringPercent());
        }

        private string ButtonTooltip(string description, string disabledReason)
        {
            return disabledReason.NullOrEmpty() ? description : description + "\n\n" + disabledReason;
        }

        private bool DrawCodexButton(Rect rect, string label, bool selected, string disabledReason)
        {
            bool disabled = !disabledReason.NullOrEmpty();
            DrawCodexFrame(
                rect,
                selected ? ColorSelectedFill : ColorToolbarFill,
                !disabled && Mouse.IsOver(rect) ? ColorBorderHover : ColorPanelBorder,
                selected ? ColorHeaderAccent : ColorCornerTrim,
                8f,
                2f
            );
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Tiny;
            GUI.color = disabled ? ColorDisabledText : selected ? ColorHeaderAccent : Color.white;
            Widgets.Label(rect, label);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            return !disabled && Widgets.ButtonInvisible(rect);
        }

        private void DrawProgressBar(Rect rect, float fill, string label, Texture2D fillTex)
        {
            CodexUIUtility.DrawFlatProgressBar(rect, fill, label, fillTex, EmptyBarTex);
        }

        private static void DrawCodexFrame(Rect rect, Color fill, Color border, Color corner, float cornerLength, float cornerThickness)
        {
            CodexUIUtility.DrawCodexFrame(rect, fill, border, corner, cornerLength, cornerThickness);
        }

    }
}

internal enum EssenceCultivationMode
{
    None,
    Healing,
    Resurrection,
}

internal enum EssenceCultivationPendingLoadMode
{
    None,
    HealingPawn,
    ResurrectionCorpse,
}

public class EssenceCultivationPodGraphicExtension : DefModExtension
{
    public GraphicData tankGraphicData;
    public Vector3 heldPawnNorthDrawOffset = Vector3.zero;
    public Vector3 heldPawnEastDrawOffset = Vector3.zero;
    public Vector3 heldPawnSouthDrawOffset = Vector3.zero;
    public Vector3 heldPawnWestDrawOffset = Vector3.zero;
    public float pawnAltitudeOffset = -0.035f;
    public float tankAltitudeOffset = 0.035f;
    public float tankNorthSouthPixelYOffset = 75f;
    public float tankEastWestPixelYOffset = 54f;
}

public class JobDriver_EnterEssenceCultivationPod : JobDriver
{
    private EssenceCultivationPod_Building Pod => job.targetA.Thing as EssenceCultivationPod_Building;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedOrNull(TargetIndex.A);
        this.FailOn(() => Pod == null || Pod.CycleActive);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
        Toil prepare = Toils_General.Wait(70);
        prepare.FailOnCannotTouch(TargetIndex.A, PathEndMode.InteractionCell);
        prepare.WithProgressBarToilDelay(TargetIndex.A);
        yield return prepare;
        yield return Toils_General.Do(() => Pod.TryAcceptPawn(pawn));
    }
}

public class JobDriver_LoadThingToEssenceCultivationPod : JobDriver
{
    private Thing LoadTarget => job.targetA.Thing;
    private EssenceCultivationPod_Building Pod => job.targetB.Thing as EssenceCultivationPod_Building;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed)
            && pawn.Reserve(job.targetB, job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        if (job.count < 1)
        {
            job.count = 1;
        }

        this.FailOnDestroyedOrNull(TargetIndex.A);
        this.FailOnDespawnedOrNull(TargetIndex.B);
        this.FailOn(() => Pod == null || Pod.CycleActive);
        this.FailOn(() => LoadTarget is Pawn targetPawn && (!targetPawn.Downed || targetPawn.Dead || !EssenceCultivationPod_Building.CanHealPawn(targetPawn)));
        this.FailOn(() => LoadTarget is Corpse corpse && !EssenceCultivationPod_Building.IsValidResurrectionTarget(corpse));
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch).FailOnSomeonePhysicallyInteracting(TargetIndex.A);
        yield return Toils_Haul.StartCarryThing(TargetIndex.A);
        yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.InteractionCell);
        Toil prepare = Toils_General.Wait(70);
        prepare.FailOnCannotTouch(TargetIndex.B, PathEndMode.InteractionCell);
        prepare.WithProgressBarToilDelay(TargetIndex.B);
        yield return prepare;
        yield return Toils_General.Do(() =>
        {
            Thing carried = pawn.carryTracker.CarriedThing ?? LoadTarget;
            bool accepted = carried switch
            {
                Corpse corpse => Pod.TryAcceptCorpse(corpse),
                Pawn carriedPawn => Pod.TryAcceptPawn(carriedPawn),
                _ => false
            };
            if (!accepted && pawn.carryTracker.CarriedThing == carried)
            {
                pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _, null);
            }
        });
    }
}

public class JobDriver_LoadCorpseToEssenceCultivationPod : JobDriver_LoadThingToEssenceCultivationPod
{
}

public class JobDriver_LoadPawnToEssenceCultivationPod : JobDriver_LoadThingToEssenceCultivationPod
{
}

public class WorkGiver_LoadEssenceCultivationPod : WorkGiver_Scanner
{
    public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(Defof_MEXY.MEXY_EssenceCultivationPod);
    public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

    public override Danger MaxPathDanger(Pawn pawn)
    {
        return Danger.Deadly;
    }

    public override bool ShouldSkip(Pawn pawn, bool forced = false)
    {
        List<Thing> pods = pawn.Map?.listerThings?.ThingsOfDef(Defof_MEXY.MEXY_EssenceCultivationPod);
        if (pods == null)
        {
            return true;
        }
        for (int i = 0; i < pods.Count; i++)
        {
            if (pods[i] is EssenceCultivationPod_Building pod && pod.HasPendingLoad)
            {
                return false;
            }
        }
        return true;
    }

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        return JobOnThing(pawn, t, forced) != null;
    }

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        return t is EssenceCultivationPod_Building pod ? pod.PendingLoadJobFor(pawn, forced) : null;
    }
}
