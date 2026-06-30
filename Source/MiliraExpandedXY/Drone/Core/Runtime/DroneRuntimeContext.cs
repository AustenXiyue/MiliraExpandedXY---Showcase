using System;
using MiliraExpandedXY.Abilities;
using MiliraExpandedXY.Drone.Movement;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Drone.Core;

/// <summary>
/// 无人机运行时「世界视图」：宿主/机体引用、战斗目标与临时目标、期望接战距离，并内聚 <see cref="DroneMovementRuntime"/> 与面向查询接口。
/// </summary>
/// <remarks>
/// 由 <see cref="Demo.Comp_DemoDroneRuntime"/> 等宿主 Comp 创建；<see cref="DroneRuntimeController"/> 与各类决策单元 / 战术会话每 tick 读写。
/// </remarks>
public class DroneRuntimeContext : IDroneMovementTickHost, ICombatFacingQuery
{
    /// <summary>与 <see cref="DroneMovementRuntime.DefaultFollowDelayTicks"/> 一致的跟随延迟默认常量。</summary>
    public const int DefaultFollowDelayTicks = DroneMovementRuntime.DefaultFollowDelayTicks;

    private static readonly TargetIndex[] JobTargetsForOwnerCombatFocus =
    {
        TargetIndex.A,
        TargetIndex.B,
        TargetIndex.C,
    };
    private bool behaviorPollNowRequested;
    private bool hasCombatFacingIntentWorldPos;
    private Vector3 combatFacingIntentWorldPos;
    private int combatFacingIntentActiveUntilTick = -1;
    private bool combatFacingIntentHoldLastYawAfterExpire;
    private bool hasCachedCombatFacingIntentYaw;
    private float cachedCombatFacingIntentYaw;

    /// <summary>无人机实体（带 Comp 的 <see cref="ThingWithComps"/>）。</summary>
    public ThingWithComps DroneThing { get; }

    /// <summary>宿主（通常为殖民者）；可为 null。</summary>
    public Thing OwnerThing { get; set; }

    /// <summary>宿主为 Pawn 时的强类型视图。</summary>
    public Pawn OwnerPawn => OwnerThing as Pawn;

    public bool HasTrackableOwnerAnchor =>
        OwnerPawn?.Spawned == true
        || OwnerPawn?.holdingOwner?.Owner is MEXYSkill_PawnFlyer
        || OwnerThing?.Spawned == true;

    /// <summary>优先机体地图，否则宿主地图。</summary>
    public Map Map => DroneThing?.Map ?? OwnerThing?.Map;

    /// <summary>
    /// 由 <see cref="MiliraExpandedXY.Events.OwnerManualTargetChangedEvent"/> 等显式写入；不再由每 tick 同步主人 Job/Verb 填充。
    /// </summary>
    public Pawn CurrentAttackTarget { get; set; }
    /// <summary>
    /// 桶扫/卫戍等自主交战 BuildAction 写入，供演示开火与 Idle 退出判断；轮询 Evaluate 不再修改。
    /// </summary>
    public Pawn TempTarget { get; set; }
    public Thing TempThingTarget { get; set; }
    /// <summary>
    /// 跟打等行为在 OnEnter 置为 true：飞控在 TempTarget 用尽后才解析主人焦点，避免桶扫残留抢朝向。
    /// </summary>
    public bool QueryOwnerCombatFocusForFacing { get; set; }
    /// <summary>战术层期望的接战/风筝距离（cells 语义由调用方约定）。</summary>
    public float DesiredCombatDistance { get; set; }

    /// <summary>视觉飞行与路径执行运行时。</summary>
    public DroneMovementRuntime Movement { get; }

    /// <summary>构造上下文并创建与自身绑定的 <see cref="Movement"/>。</summary>
    public DroneRuntimeContext(ThingWithComps droneThing, Thing ownerThing = null)
    {
        DroneThing = droneThing;
        OwnerThing = ownerThing;
        Movement = new DroneMovementRuntime(this, this);
    }

    public void RequestBehaviorPollNow()
    {
        behaviorPollNowRequested = true;
    }

    public bool ConsumeBehaviorPollNowRequest()
    {
        bool requested = behaviorPollNowRequested;
        behaviorPollNowRequested = false;
        return requested;
    }

    public void SetCombatFacingIntentWorldPos(Vector3 worldPos, int activeUntilTick, bool holdLastYawAfterExpire)
    {
        worldPos.y = 0f;
        hasCombatFacingIntentWorldPos = true;
        combatFacingIntentWorldPos = worldPos;
        combatFacingIntentActiveUntilTick = activeUntilTick;
        combatFacingIntentHoldLastYawAfterExpire = holdLastYawAfterExpire;
    }

    public void ClearCombatFacingIntent()
    {
        hasCombatFacingIntentWorldPos = false;
        combatFacingIntentActiveUntilTick = -1;
        combatFacingIntentHoldLastYawAfterExpire = false;
        hasCachedCombatFacingIntentYaw = false;
        cachedCombatFacingIntentYaw = 0f;
    }

    /// <inheritdoc />
    ThingWithComps IDroneMovementTickHost.DroneThing => DroneThing;

    /// <inheritdoc />
    Thing IDroneMovementTickHost.OwnerThing => OwnerThing;

    /// <inheritdoc />
    Thing IDroneMovementTickHost.GetScannerThing() => GetScannerThing();

    /// <inheritdoc />
    int IDroneMovementTickHost.CurrentTick() => CurrentTick();

    /// <summary>用于派系/敌对判断的参考实体：优先机体，否则宿主。</summary>
    public Thing GetScannerThing()
    {
        return DroneThing ?? OwnerThing;
    }

    /// <summary><see cref="GetScannerThing"/> 的派系，用于 <see cref="IsPawnAttackable"/> 等。</summary>
    public Faction GetReferenceFaction()
    {
        return GetScannerThing()?.Faction ?? OwnerThing?.Faction;
    }

    /// <summary>当前地图 tick（Verse <c>Find.TickManager.TicksGame</c>）。</summary>
    public int CurrentTick()
    {
        return Find.TickManager?.TicksGame ?? 0;
    }

    /// <summary>
    /// 无人机游戏逻辑用的水平世界坐标（飞控 <see cref="Movement.VisualPos"/>），与 <see cref="Thing.Position"/> 解耦。
    /// </summary>
    public Vector3 GetDroneLogicWorldPos()
    {
        if (DroneThing == null)
        {
            return Vector3.zero;
        }

        Movement?.EnsureVisualInitialized();
        if (Movement == null)
        {
            Vector3 p = DroneThing.Position.ToVector3Shifted();
            p.y = 0f;
            return p;
        }

        Vector3 v = Movement.VisualPos;
        v.y = 0f;
        return v;
    }

    /// <summary><see cref="GetDroneLogicWorldPos"/> 的格坐标。</summary>
    public IntVec3 GetDroneLogicCell()
    {
        return GetDroneLogicWorldPos().ToIntVec3();
    }

    /// <summary>
    /// 需在地图内占格生成（弹体等）时使用：优先逻辑格，越界则退回 <see cref="Thing.Position"/>。
    /// </summary>
    public IntVec3 GetDroneMapSpawnCell()
    {
        Thing t = DroneThing;
        Map map = t?.Map;
        if (map == null)
        {
            return IntVec3.Invalid;
        }

        Movement?.EnsureVisualInitialized();
        IntVec3 cell = GetDroneLogicCell();
        if (cell.IsValid && cell.InBounds(map))
        {
            return cell;
        }

        return t.Position;
    }

    /// <summary>逻辑水平面（XZ）上到另一 Thing 的 <see cref="Thing.DrawPos"/> 的距离。</summary>
    public float HorizontalDistanceToDrawPos(Thing thing)
    {
        if (thing == null)
        {
            return float.MaxValue;
        }

        Vector3 a = GetDroneLogicWorldPos();
        Vector3 b = thing.DrawPos;
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>宿主脚底格；无宿主时退回扫描体格。</summary>
    public IntVec3 GetOwnerAnchorCell()
    {
        Thing scannerThing = GetScannerThing();
        if (OwnerThing != null)
        {
            if (OwnerPawn?.holdingOwner?.Owner is MEXYSkill_PawnFlyer flyer)
            {
                return flyer.dropOfPos;
            }

            return OwnerThing.Position;
        }

        return scannerThing != null ? scannerThing.Position : IntVec3.Invalid;
    }

    /// <summary>宿主水平锚点世界坐标（优先 <see cref="Pawn.DrawPos"/>）。</summary>
    public Vector3 GetOwnerAnchorPos()
    {
        Thing scannerThing = GetScannerThing();
        if (OwnerThing == null)
        {
            Vector3 fallback = scannerThing != null ? scannerThing.Position.ToVector3Shifted() : Vector3.zero;
            fallback.y = 0f;
            return fallback;
        }

        if (OwnerPawn != null && OwnerPawn.Spawned)
        {
            Vector3 pos = OwnerPawn.DrawPos;
            pos.y = 0f;
            return pos;
        }

        if (OwnerPawn?.holdingOwner?.Owner is MEXYSkill_PawnFlyer flyer)
        {
            Vector3 dropPos = flyer.dropOfPos.ToVector3Shifted();
            dropPos.y = 0f;
            return dropPos;
        }

        Vector3 ownerPos = OwnerThing.Position.ToVector3Shifted();
        ownerPos.y = 0f;
        return ownerPos;
    }

    /// <summary>演示/简化用宿主武器最大射程上界。</summary>
    public float GetOwnerAttackUnitMaxRange()
    {
        Verb verb = OwnerPawn?.CurrentEffectiveVerb;
        if (verb?.verbProps != null && verb.verbProps.range > 0f)
        {
            return verb.verbProps.range;
        }

        return 120f;
    }

    /// <summary>目标是否仍在同一地图且可被视为有效战斗对象。</summary>
    public bool IsPawnAttackable(Pawn pawn)
    {
        Thing scannerThing = GetScannerThing();
        if (scannerThing == null || pawn == null)
        {
            return false;
        }

        if (pawn.Destroyed || pawn.Dead || !pawn.Spawned || pawn.Map != scannerThing.Map)
        {
            return false;
        }

        return true;
    }

    public bool IsThingAttackable(Thing target)
    {
        if (target is Pawn pawn)
        {
            return IsPawnAttackable(pawn);
        }

        Thing scannerThing = GetScannerThing();
        if (scannerThing == null || target == null)
        {
            return false;
        }

        return !target.Destroyed && target.Spawned && target.Map == scannerThing.Map;
    }

    public bool IsPawnHostileTarget(Pawn pawn)
    {
        Faction refFaction = GetReferenceFaction();
        return refFaction != null && IsPawnAttackable(pawn) && pawn.HostileTo(refFaction);
    }

    public bool IsThingHostileTarget(Thing target)
    {
        if (target is Pawn pawn)
        {
            return IsPawnHostileTarget(pawn);
        }

        Faction refFaction = GetReferenceFaction();
        return refFaction != null
            && IsThingAttackable(target)
            && target.Faction != null
            && target.Faction.HostileTo(refFaction);
    }

    /// <summary>
    /// 按需解析主人当前战斗焦点（Job A/B/C、mindState、Verb）；不在每 tick 自动写入 <see cref="CurrentAttackTarget"/>。
    /// </summary>
    public Pawn GetOwnerCombatFocusPawn()
    {
        Pawn ownerPawn = OwnerPawn;
        if (ownerPawn == null)
        {
            return null;
        }

        Job job = ownerPawn.CurJob;
        if (job != null)
        {
            Pawn hostileInJob = TryFirstHostilePawnInJobTargets(job);
            if (hostileInJob != null)
            {
                return hostileInJob;
            }

        }

        if (ownerPawn.mindState?.enemyTarget is Pawn mindEnemy && IsPawnHostileTarget(mindEnemy))
        {
            return mindEnemy;
        }

        Verb verb = ownerPawn.CurrentEffectiveVerb;
        if (
            verb != null
            && verb.CurrentTarget.IsValid
            && verb.CurrentTarget.Thing is Pawn verbPawn
            && IsPawnHostileTarget(verbPawn)
        )
        {
            return verbPawn;
        }

        return null;
    }

    /// <summary>从宿主 Job 的 A/B/C 目标中取第一个对参考派系敌对的 Pawn。</summary>
    private Pawn TryFirstHostilePawnInJobTargets(Job job)
    {
        Faction refFaction = GetReferenceFaction();
        if (refFaction == null)
        {
            return null;
        }

        for (int i = 0; i < JobTargetsForOwnerCombatFocus.Length; i++)
        {
            TargetIndex idx = JobTargetsForOwnerCombatFocus[i];
            LocalTargetInfo lt = job.GetTarget(idx);
            if (!lt.IsValid || lt.Thing is not Pawn p || !IsPawnHostileTarget(p))
            {
                continue;
            }

            return p;
        }

        return null;
    }

    /// <inheritdoc />
    bool ICombatFacingQuery.TryGetCombatTargetFacingYaw(Vector3 visualPos, out float yaw)
    {
        return TryResolveCombatFacingYaw(visualPos, out yaw);
    }

    private bool TryResolveCombatFacingYaw(Vector3 visualPos, out float yaw)
    {
        Vector3 visual = visualPos;
        visual.y = 0f;

        if (hasCombatFacingIntentWorldPos && CurrentTick() <= combatFacingIntentActiveUntilTick)
        {
            Vector3 toIntent = combatFacingIntentWorldPos - visual;
            toIntent.y = 0f;
            if (toIntent.sqrMagnitude >= 0.0001f)
            {
                yaw = Quaternion.LookRotation(toIntent, Vector3.up).eulerAngles.y;
                cachedCombatFacingIntentYaw = yaw;
                hasCachedCombatFacingIntentYaw = true;
                return true;
            }
        }

        if (hasCachedCombatFacingIntentYaw && combatFacingIntentHoldLastYawAfterExpire)
        {
            yaw = cachedCombatFacingIntentYaw;
            return true;
        }

        Thing target = null;
        if (IsPawnAttackable(CurrentAttackTarget))
        {
            target = CurrentAttackTarget;
        }

        if (target == null && IsPawnAttackable(TempTarget))
        {
            target = TempTarget;
        }

        if (target == null && IsThingAttackable(TempThingTarget))
        {
            target = TempThingTarget;
        }

        if (target == null && QueryOwnerCombatFocusForFacing)
        {
            Pawn ownerFocus = GetOwnerCombatFocusPawn();
            if (IsPawnAttackable(ownerFocus))
            {
                target = ownerFocus;
            }
        }

        if (!IsThingAttackable(target))
        {
            yaw = 0f;
            return false;
        }

        Vector3 toTarget = target.DrawPos - visual;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.0001f)
        {
            yaw = 0f;
            return false;
        }

        yaw = Quaternion.LookRotation(toTarget, Vector3.up).eulerAngles.y;
        return true;
    }

}
