using System;
using System.Collections.Generic;
using MiliraExpandedXY.Drone.Decision;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Events;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Drone.Core;

public enum DroneDirectedStartMode
{
    ForcedLocked,
    ForcedUntilExit,
    ArbitrateOnce
}

/// <summary>
/// 閺冪姳姹夐張鐑樼槨 tick 閻ㄥ嫯顢戞稉楦跨殶鎼达箑娅掗敍姘垛攳閸斻劌缍嬮崜?<see cref="DroneActionBase"/>閿涘苯鑻熼幐澶婄秼閸撳秴鍠呯粵鏍у礋閸忓啴鍘ょ純顕€妫块梾鏃囩枂鐠囥垹鍨忛幑銏ｎ攽娑撶尨绱辩拋銏ゆ鐎瑰じ瀵岄惄绋垮彠娴滃娆㈡禒銉﹀笓闂冪喐澧﹂弬顓溾偓?/// </summary>
/// <remarks>
/// 閻?<see cref="Demo.Comp_DemoDroneRuntime"/> 閸?<c>CompTick</c> 娑擃厽鐎柅鐘茶嫙鐠嬪啰鏁?<see cref="Tick"/>閿涙盯鏀㈠В浣规鎼?<see cref="Dispose"/> 娴犮儱褰囧☉鍫滅皑娴犳儼顓归梼鍛偓?/// </remarks>
public class DroneRuntimeController : IDisposable
{
    private readonly Action<OwnerManualTargetChangedEvent> onOwnerManualTargetChanged;
    private readonly Action<PawnDownedEvent> onPawnDowned;
    private IReadOnlyList<DecisionUnitSpec> decisionUnits = Array.Empty<DecisionUnitSpec>();
    private int behaviorPollIntervalTicks;
    private int nextBehaviorPollTick;
    private int decisionLockUntilTick = -1;
    private bool decisionLockedUntilExit;
    private bool currentActionStartedLocked;
    private bool subscribed;

    /// <summary>缂佹垵鐣鹃惃鍕箥鐞涘本妞傛稉濠佺瑓閺傚洢鈧?/summary>
    public DroneRuntimeContext Context { get; }

    /// <summary>瑜版挸澧犵悰灞艰礋闁板秶鐤?Id閿涘奔瀵岀憰浣烘暏娴滃氦鐨熺拠鏇樷偓?/summary>
    public string CurrentBehaviorConfigId { get; private set; }

    /// <summary>瑜版挸澧犲锝呮躬閹笛嗩攽閸忚泛濮╂担婊呮畱閸愬磭鐡ラ崡鏇炲帗閵?/summary>
    public DecisionUnitSpec CurrentDecisionUnit { get; private set; }

    /// <summary>瑜版挸澧犻崝銊ょ稊鐎圭偘绶ラ妴?/summary>
    public DroneActionBase CurrentAction { get; private set; }

    public bool IsCurrentDecisionForcedUntilExitLocked => decisionLockedUntilExit;

    /// <summary>閺堚偓鏉╂垳绔村▎鈥崇暚閹存劘鐤嗙拠銏も偓鏄忕帆閺冨墎娈戝〒鍛婂灆 tick閵?/summary>
    public int LastPollTick { get; private set; }

    /// <summary>娑撳﹨鐤嗘潪顔款嚄鐎圭偤妾拫鍐暏閹存ɑ婀?<c>EvaluatePriority</c> 閻ㄥ嫭顐奸弫鑸偓?/summary>
    public int LastPollEvaluatedCount { get; private set; }

    public int LastPollCurrentEffectiveTier { get; private set; }

    public int LastPollWinnerEffectiveTier { get; private set; }

    /// <summary>瑜版挸澧犻崝銊ょ稊閻㈢喐鏅ユ稉瀣畱鏉烆喛顕楀锝勭秴閿涘瞼鏁ゆ禍搴″閺嬫縿鈧?/summary>
    public int LastPollCurrentTier { get; private set; }

    /// <summary>鐠嬪啳鐦敍姘瑐鏉烆喖缍嬮崜宥堫攽娑?Id閵?/summary>
    public string LastPollCurrentBehaviorId { get; private set; } = "none";

    /// <summary>鐠嬪啳鐦敍姘瑐鏉烆喛鍎ㄩ崙楦款攽娑?Id閵?/summary>
    public string LastPollWinnerBehaviorId { get; private set; } = "none";

    /// <summary>鐠嬪啳鐦敍姘瑐鏉烆喗妲搁崥锕€鍘戠拋绋挎礈鏉烆喛顕楅崚鍥ㄥ床閸掔増鏌婇崝銊ょ稊閵?/summary>
    public bool LastPollSwitchAllowed { get; private set; }

    /// <summary>鐠嬪啳鐦敍姘瑐鏉烆喛鐤嗙拠銏㈢波閺嬫粎鐣濋惌顓炵摟缁楋缚瑕嗛妴?/summary>
    public string LastPollResult { get; private set; } = "none";

    /// <summary>閺嬪嫰鈧姵甯堕崚璺烘珤楠炴儼顓归梼?<see cref="MiliraExpandedXY.Events.MEXY_EventSystem"/> 娑擃厺绗岀€瑰じ瀵岄惄绋垮彠閻ㄥ嫪绨ㄦ禒韬测偓?/summary>
    public DroneRuntimeController(DroneRuntimeContext context)
    {
        Context = context;
        onOwnerManualTargetChanged = OnOwnerManualTargetChanged;
        onPawnDowned = OnPawnDowned;
        SubscribeEvents();
    }

    /// <summary>閸欐牗绉锋禍瀣╂鐠併垽妲勯敍宀勪缉閸忓秴顔栨稉璇插祻鏉炶棄鎮楀▔鍕础閵?/summary>
    public void Dispose()
    {
        UnsubscribeEvents();
    }

    /// <summary>鐎瑰顥婅ぐ鎾冲閸愬磭鐡ラ崡鏇炲帗闁板秶鐤嗛獮鍫曞櫢缂冾喖缍嬮崜宥呭З娴ｆ粈绗屾潪顔款嚄閺冨爼鎸撻妴?/summary>
    public void ConfigureDecisionUnits(
        string behaviorConfigId,
        int behaviorPollIntervalTicks,
        IReadOnlyList<DecisionUnitSpec> decisionUnits
    )
    {
        CurrentBehaviorConfigId = behaviorConfigId;
        this.behaviorPollIntervalTicks = behaviorPollIntervalTicks;
        this.decisionUnits = decisionUnits ?? Array.Empty<DecisionUnitSpec>();
        CurrentDecisionUnit = null;
        CurrentAction = null;
        decisionLockUntilTick = -1;
        decisionLockedUntilExit = false;
        currentActionStartedLocked = false;
        nextBehaviorPollTick = Context?.CurrentTick() ?? 0;
    }

    /// <summary>濮?tick閿涙艾鍘涢幒銊ㄧ箻瑜版挸澧犻崝銊ょ稊閿涘苯鍟€閹稿妫块梾鏃€澧界悰宀冾攽娑撻缚鐤嗙拠顫瑢閸欘垵鍏橀惃鍕瀼閹诡潿鈧?/summary>
    public void Tick()
    {
        if (!IsRuntimeThingValid() || decisionUnits == null || decisionUnits.Count == 0)
        {
            return;
        }

        if (Context.CurrentAttackTarget != null && !Context.IsPawnHostileTarget(Context.CurrentAttackTarget))
        {
            Context.CurrentAttackTarget = null;
            RequestImmediatePoll();
        }

        if (!IsDecisionArbitrationLocked()
            && CurrentDecisionUnit != null
            && CurrentAction != null
            && !MatchesOwnerDraftRequirement(CurrentDecisionUnit))
        {
            StopCurrentAction(interrupted: true);
            nextBehaviorPollTick = Context.CurrentTick();
        }

        TickCurrentAction();
        if (IsDecisionArbitrationLocked())
        {
            return;
        }

        int ticksGame = Context.CurrentTick();
        if (currentActionStartedLocked && CurrentAction != null && !IsCurrentDecisionUnitConfigured())
        {
            StopCurrentAction(interrupted: false);
            nextBehaviorPollTick = ticksGame;
        }

        if (Context.ConsumeBehaviorPollNowRequest())
        {
            nextBehaviorPollTick = Math.Min(nextBehaviorPollTick, ticksGame);
        }

        if (ticksGame < nextBehaviorPollTick)
        {
            return;
        }

        nextBehaviorPollTick = ticksGame + behaviorPollIntervalTicks;
        PollAndTrySwitchBehavior();
    }

    /// <summary>婢跺嫮鎮婇幒鎺楁Е閹垫挻鏌囬妴浣诡劀鐢悂鈧偓閸戣桨绗?<see cref="DroneActionBase.TickActing"/>閵?/summary>
    private void TickCurrentAction()
    {
        if (CurrentAction == null)
        {
            return;
        }

        if (IsTimedDecisionLocked())
        {
            CurrentAction.TickActing(Context);
            return;
        }

        if (CurrentAction.ShouldExit(Context))
        {
            StopCurrentAction(interrupted: false);
            return;
        }

        CurrentAction.TickActing(Context);
    }

    /// <summary>鐠囧嫪鍙婇幍鈧張澶婂枀缁涙牕宕熼崗鍐╂綀闁插稄绱濊箛鍛邦洣閺冭埖鐎鐑樻煀閸斻劋缍旈獮璺烘躬閹垫挻鏌囩憴鍕灟閸忎浇顔忛弮璺哄瀼閹诡潿鈧?/summary>
    private void PollAndTrySwitchBehavior()
    {
        if (decisionUnits == null || decisionUnits.Count == 0)
        {
            LastPollResult = "NoBehaviors";
            return;
        }

        DecisionUnitSpec currentDecisionUnit = CurrentDecisionUnit;
        DroneActionBase currentAction = CurrentAction;
        int currentTier = currentDecisionUnit?.Tier ?? 0;
        int currentEffectiveTier = int.MinValue;
        int minCandidateTier = 0;
        int evaluatedCount = 0;

        DecisionUnitSpec winnerDecisionUnit = null;
        int winnerEffectiveTier = int.MinValue;

        if (currentDecisionUnit != null && currentAction != null)
        {
            if (MatchesOwnerDraftRequirement(currentDecisionUnit))
            {
                IDroneTacticModule currentMod = DroneTacticRegistry.TryResolve(currentDecisionUnit.TacticId);
                currentEffectiveTier = ClampEffectiveTier(currentMod?.EvaluatePriority(Context, currentDecisionUnit) ?? 0);
                evaluatedCount++;
                if (IsUsableWinner(currentDecisionUnit, currentEffectiveTier))
                {
                    minCandidateTier = currentDecisionUnit.Tier;
                    winnerDecisionUnit = currentDecisionUnit;
                    winnerEffectiveTier = currentEffectiveTier;
                }
                else
                {
                    currentEffectiveTier = 0;
                }
            }
            else
            {
                currentEffectiveTier = 0;
            }
        }

        for (int i = 0; i < decisionUnits.Count; i++)
        {
            DecisionUnitSpec decisionUnit = decisionUnits[i];
            if (decisionUnit == null)
            {
                continue;
            }

            if (decisionUnit == currentDecisionUnit
                || currentAction != null && decisionUnit.Tier < minCandidateTier)
            {
                continue;
            }

            if (!MatchesOwnerDraftRequirement(decisionUnit))
            {
                continue;
            }

            IDroneTacticModule mod = DroneTacticRegistry.TryResolve(decisionUnit.TacticId);
            int effectiveTier = ClampEffectiveTier(mod?.EvaluatePriority(Context, decisionUnit) ?? 0);
            evaluatedCount++;

            if (!IsUsableWinner(decisionUnit, effectiveTier))
            {
                continue;
            }

            if (winnerDecisionUnit == null || CompareDecisionPriority(decisionUnit, effectiveTier, winnerDecisionUnit, winnerEffectiveTier) > 0)
            {
                winnerEffectiveTier = effectiveTier;
                winnerDecisionUnit = decisionUnit;
            }
        }

        LastPollTick = Context.CurrentTick();
        LastPollEvaluatedCount = evaluatedCount;
        LastPollCurrentEffectiveTier = currentEffectiveTier == int.MinValue ? 0 : currentEffectiveTier;
        LastPollWinnerEffectiveTier = winnerEffectiveTier == int.MinValue ? 0 : winnerEffectiveTier;
        LastPollCurrentTier = currentTier;
        LastPollCurrentBehaviorId = currentDecisionUnit?.BehaviorId ?? "none";
        LastPollWinnerBehaviorId = winnerDecisionUnit?.BehaviorId ?? "none";
        LastPollSwitchAllowed = false;

        if (winnerDecisionUnit == null || !IsUsableWinner(winnerDecisionUnit, winnerEffectiveTier))
        {
            LastPollResult = "NoPositiveWinner";
            return;
        }

        if (currentAction == null)
        {
            LastPollResult = StartBehaviorAction(winnerDecisionUnit) ? "StartWinnerNoCurrentAction" : "WinnerActionBuildFailed";
            return;
        }

        if (winnerDecisionUnit == currentDecisionUnit
            || CompareDecisionPriority(winnerDecisionUnit, winnerEffectiveTier, currentDecisionUnit, currentEffectiveTier) <= 0)
        {
            LastPollResult = "KeepCurrentAction";
            return;
        }

        IDroneTacticModule candidateMod = DroneTacticRegistry.TryResolve(winnerDecisionUnit.TacticId);
        if (candidateMod == null)
        {
            LastPollResult = "WinnerActionBuildFailed";
            return;
        }

        IDroneTacticSession candidateSession = candidateMod.TryStartSession(Context, winnerDecisionUnit);
        DroneActionBase candidateAction = candidateSession == null ? null : new DroneCompositeAction(winnerDecisionUnit, candidateSession);
        if (candidateAction == null)
        {
            LastPollResult = "WinnerActionBuildFailed";
            return;
        }

        LastPollSwitchAllowed = true;

        StopCurrentAction(interrupted: true);
        CurrentDecisionUnit = winnerDecisionUnit;
        CurrentAction = candidateAction;
        decisionLockUntilTick = -1;
        decisionLockedUntilExit = false;
        currentActionStartedLocked = false;
        CurrentAction.OnEnter(Context);
        LastPollResult = "SwitchedByPoll";
    }

    /// <summary>瑜版挸澧犻崝銊ょ稊鐟曞棗鍟撻幋鏍х秼閸撳秴鍠呯粵鏍у礋閸忓啩绗傞惃鍕帛鐠併倛鐤嗙拠銏°€傛担宥冣偓?/summary>
    /// <summary>閺冪姴缍嬮崜宥呭З娴ｆ粍妞傞悽杈枂鐠囥垼鍎ㄩ崙鍝勫枀缁涙牕宕熼崗鍐╃€鍝勮嫙鏉╂稑鍙嗛崝銊ょ稊閵?/summary>
    private bool StartBehaviorAction(DecisionUnitSpec decisionUnit)
    {
        if (decisionUnit == null)
        {
            return false;
        }

        if (!MatchesOwnerDraftRequirement(decisionUnit))
        {
            return false;
        }

        IDroneTacticModule mod = DroneTacticRegistry.TryResolve(decisionUnit.TacticId);
        if (mod == null)
        {
            return false;
        }

        IDroneTacticSession session = mod.TryStartSession(Context, decisionUnit);
        DroneActionBase action = session == null ? null : new DroneCompositeAction(decisionUnit, session);
        if (action == null)
        {
            return false;
        }

        CurrentDecisionUnit = decisionUnit;
        CurrentAction = action;
        decisionLockUntilTick = -1;
        decisionLockedUntilExit = false;
        currentActionStartedLocked = false;
        CurrentAction.OnEnter(Context);
        return true;
    }

    /// <summary>缂佹挻娼ぐ鎾冲閸斻劋缍旈獮鑸电缁屽搫鍠呯粵鏍у礋閸忓啫绱╅悽銊ｂ偓?/summary>
    private void StopCurrentAction(bool interrupted)
    {
        CurrentAction?.OnExit(Context, interrupted);
        CurrentAction = null;
        CurrentDecisionUnit = null;
        decisionLockedUntilExit = false;
        currentActionStartedLocked = false;
    }

    public void ForceStopCurrentAction(bool interrupted = true)
    {
        StopCurrentAction(interrupted);
        decisionLockUntilTick = -1;
        decisionLockedUntilExit = false;
    }

    internal void ForceStartLockedAction(DecisionUnitSpec decisionUnit, IDroneTacticSession session, int lockUntilTick)
    {
        if (decisionUnit == null || session == null)
        {
            return;
        }

        StopCurrentAction(interrupted: true);
        CurrentDecisionUnit = decisionUnit;
        CurrentAction = new DroneCompositeAction(decisionUnit, session);
        decisionLockUntilTick = Math.Max(Context?.CurrentTick() ?? 0, lockUntilTick);
        decisionLockedUntilExit = false;
        currentActionStartedLocked = true;
        nextBehaviorPollTick = decisionLockUntilTick;
        CurrentAction.OnEnter(Context);
    }

    public bool TryStartDirectedDecision(
        DecisionUnitSpec decisionUnit,
        DroneDirectedStartMode mode,
        int lockUntilTick = -1,
        bool ignoreOwnerDraftRequirement = false
    )
    {
        if (decisionUnit == null)
        {
            return false;
        }

        if (!ignoreOwnerDraftRequirement && !MatchesOwnerDraftRequirement(decisionUnit))
        {
            return false;
        }

        IDroneTacticModule mod = DroneTacticRegistry.TryResolve(decisionUnit.TacticId);
        if (mod == null)
        {
            return false;
        }

        IDroneTacticSession session = mod.TryStartSession(Context, decisionUnit);
        DroneActionBase action = session == null ? null : new DroneCompositeAction(decisionUnit, session);
        if (action == null)
        {
            return false;
        }

        int candidateEffectiveTier = mode == DroneDirectedStartMode.ArbitrateOnce
            ? mod.EvaluatePriority(Context, decisionUnit)
            : 0;
        candidateEffectiveTier = ClampEffectiveTier(candidateEffectiveTier);
        if (mode == DroneDirectedStartMode.ArbitrateOnce && !IsUsableWinner(decisionUnit, candidateEffectiveTier))
        {
            return false;
        }

        if (mode == DroneDirectedStartMode.ArbitrateOnce && CurrentAction != null)
        {
            int currentEffectiveTier = ResolveCurrentEffectiveTier();
            if (CompareDecisionPriority(decisionUnit, candidateEffectiveTier, CurrentDecisionUnit, currentEffectiveTier) <= 0)
            {
                return false;
            }
        }

        StopCurrentAction(interrupted: CurrentAction != null);
        CurrentDecisionUnit = decisionUnit;
        CurrentAction = action;
        if (mode == DroneDirectedStartMode.ForcedLocked)
        {
            decisionLockUntilTick = Math.Max(Context?.CurrentTick() ?? 0, lockUntilTick);
            decisionLockedUntilExit = false;
            currentActionStartedLocked = true;
            nextBehaviorPollTick = decisionLockUntilTick;
        }
        else if (mode == DroneDirectedStartMode.ForcedUntilExit)
        {
            decisionLockUntilTick = -1;
            decisionLockedUntilExit = true;
            currentActionStartedLocked = true;
            nextBehaviorPollTick = Context?.CurrentTick() ?? 0;
        }
        else
        {
            decisionLockUntilTick = -1;
            decisionLockedUntilExit = false;
            currentActionStartedLocked = false;
        }

        CurrentAction.OnEnter(Context);
        return true;
    }

    /// <summary>閸氬本顒?<see cref="DroneRuntimeContext.CurrentAttackTarget"/> 楠炶埖甯撻梼鐔奉嚠鎼存梹澧﹂弬顓濈喘閸忓牏楠囬妴?/summary>
    private void OnOwnerManualTargetChanged(OwnerManualTargetChangedEvent evt)
    {
        if (Context?.OwnerThing == null || evt.Owner != Context.OwnerThing)
        {
            return;
        }

        if (evt.NewTarget is Pawn pawnTarget && Context.IsPawnHostileTarget(pawnTarget))
        {
            Context.CurrentAttackTarget = pawnTarget;
        }
        else
        {
            Context.CurrentAttackTarget = null;
        }

        RequestImmediatePoll();
    }

    /// <summary>鐎瑰じ瀵岄妴浣哥秼閸撳秵鏁鹃崙鑽ゆ窗閺嶅洦鍨ㄦ稉瀛樻閻╊喗鐖ｉ崐鎺戞勾閺冭埖甯撻梼鐔稿ⅵ閺傤厹鈧?/summary>
    private void OnPawnDowned(PawnDownedEvent evt)
    {
        if (Context == null || evt.Pawn == null)
        {
            return;
        }

        Pawn ownerPawn = Context.OwnerPawn;
        if (
            evt.Pawn != ownerPawn
            && evt.Pawn != Context.CurrentAttackTarget
            && evt.Pawn != Context.TempTarget
        )
        {
            return;
        }

        RequestImmediatePoll();
    }

    private int ResolveCurrentEffectiveTier()
    {
        if (CurrentDecisionUnit == null)
        {
            return 0;
        }

        if (!MatchesOwnerDraftRequirement(CurrentDecisionUnit))
        {
            return 0;
        }

        IDroneTacticModule currentMod = DroneTacticRegistry.TryResolve(CurrentDecisionUnit.TacticId);
        return ClampEffectiveTier(currentMod?.EvaluatePriority(Context, CurrentDecisionUnit) ?? 0);
    }

    private void RequestImmediatePoll()
    {
        Context?.RequestBehaviorPollNow();
        int ticksGame = Context?.CurrentTick() ?? 0;
        nextBehaviorPollTick = Math.Min(nextBehaviorPollTick, ticksGame);
    }

    private static int ClampEffectiveTier(int value)
    {
        if (value < 0)
        {
            return 0;
        }

        return value > 99 ? 99 : value;
    }

    private static bool IsUsableWinner(DecisionUnitSpec decisionUnit, int effectiveTier) =>
        decisionUnit != null && (effectiveTier > 0 || decisionUnit.Tier == 0);

    private bool MatchesOwnerDraftRequirement(DecisionUnitSpec decisionUnit)
    {
        if (decisionUnit == null)
        {
            return false;
        }

        // Temporarily disable per-module drafted/undrafted owner restrictions.
        return true;

        /*
        if (decisionUnit.OwnerDraftRequirement == DroneOwnerDraftRequirement.Any)
        {
            return true;
        }

        Pawn ownerPawn = Context?.OwnerPawn;
        if (ownerPawn == null)
        {
            return false;
        }

        bool ownerInCombatWork = ownerPawn.Drafted || ownerPawn.CurJob?.def == JobDefOf.Hunt;
        return decisionUnit.OwnerDraftRequirement == DroneOwnerDraftRequirement.DraftedOnly
            ? ownerInCombatWork
            : !ownerInCombatWork;
        */
    }

    private static int CompareDecisionPriority(
        DecisionUnitSpec left,
        int leftEffectiveTier,
        DecisionUnitSpec right,
        int rightEffectiveTier
    )
    {
        if (left == null)
        {
            return right == null ? 0 : -1;
        }

        if (right == null)
        {
            return 1;
        }

        if (leftEffectiveTier != rightEffectiveTier)
        {
            return leftEffectiveTier.CompareTo(rightEffectiveTier);
        }

        return right.EditorOrder.CompareTo(left.EditorOrder);
    }

    /// <summary>閺堣桨缍嬪鑼晸閹存劒绗栭張顏堟敘濮ｄ降鈧礁婀撮崶鐐箒閺佸牄鈧?/summary>
    private bool IsRuntimeThingValid()
    {
        ThingWithComps droneThing = Context?.DroneThing;
        if (droneThing == null || droneThing.Destroyed || !droneThing.Spawned)
        {
            return false;
        }

        return droneThing.Map != null;
    }

    private bool IsTimedDecisionLocked() => Context != null && Context.CurrentTick() < decisionLockUntilTick;

    private bool IsDecisionArbitrationLocked() => decisionLockedUntilExit || IsTimedDecisionLocked();

    private bool IsCurrentDecisionUnitConfigured()
    {
        if (CurrentDecisionUnit == null || decisionUnits == null)
        {
            return false;
        }

        for (int i = 0; i < decisionUnits.Count; i++)
        {
            DecisionUnitSpec decisionUnit = decisionUnits[i];
            if (decisionUnit == CurrentDecisionUnit
                || string.Equals(decisionUnit?.BehaviorId, CurrentDecisionUnit.BehaviorId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>閸氭垶膩閸фぞ绨ㄦ禒鑸碘偓鑽ゅ殠濞夈劌鍞界€瑰じ瀵岄惄顔界垼閸欐ɑ娲挎稉搴♀偓鎺戞勾娴滃娆㈤妴?/summary>
    private void SubscribeEvents()
    {
        if (subscribed)
        {
            return;
        }

        MEXY_EventSystem.Subscribe(onOwnerManualTargetChanged);
        MEXY_EventSystem.Subscribe(onPawnDowned);
        subscribed = true;
    }

    /// <summary>閸欐牗绉?<see cref="SubscribeEvents"/> 閻ㄥ嫯顓归梼鍛偓?/summary>
    private void UnsubscribeEvents()
    {
        if (!subscribed)
        {
            return;
        }

        MEXY_EventSystem.Unsubscribe(onOwnerManualTargetChanged);
        MEXY_EventSystem.Unsubscribe(onPawnDowned);
        subscribed = false;
    }
}
