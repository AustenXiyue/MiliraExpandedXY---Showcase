using System;
using System.Collections.Generic;
using System.Globalization;
using AncotLibrary;
using MiliraExpandedXY.Drone.Carrier;
using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Combat;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using MiliraExpandedXY.Drone.Demo;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Effects;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules
{

public sealed class LongSwordControlSettings
{
    private const string ParamPrefix = "module.longSword.";

    public string HediffDefName = "MEXY_LongSwordMeleeDodgeSuppression";
    public HediffDef HediffDef;
    public float TerrorRadiusCells = 2.5f;
    public int SummonIntervalTicks = 60;
    public int TerrorIntervalTicks = 300;
    public int HediffLifetimeTicks = 45;
    public float HediffSeverity = 1f;
    public int BeckonJobDurationTicks = 600;
    public int MechStunTicks = 180;
    public float PushDistanceMin = 3f;
    public float PushDistanceMax = 4f;
    public bool EnableTerrorPulse = false;

    public static LongSwordControlSettings FromConfig(ExecuteModuleConfig config)
    {
        LongSwordControlSettings settings = new();
        if (config?.parameters != null)
        {
            for (int i = 0; i < config.parameters.Count; i++)
            {
                DecisionParamEntry entry = config.parameters[i];
                string key = entry?.key?.Trim();
                string value = entry?.value?.Trim();
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value)
                    || !key.StartsWith(ParamPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                settings.ApplyParam(key.Substring(ParamPrefix.Length), value);
            }
        }

        settings.TerrorRadiusCells = Mathf.Max(0.1f, settings.TerrorRadiusCells);
        settings.SummonIntervalTicks = Mathf.Max(1, settings.SummonIntervalTicks);
        settings.TerrorIntervalTicks = Mathf.Max(1, settings.TerrorIntervalTicks);
        settings.HediffLifetimeTicks = Mathf.Max(1, settings.HediffLifetimeTicks);
        settings.HediffSeverity = Mathf.Max(0.01f, settings.HediffSeverity);
        settings.BeckonJobDurationTicks = Mathf.Max(1, settings.BeckonJobDurationTicks);
        settings.MechStunTicks = Mathf.Max(0, settings.MechStunTicks);
        float pushMin = Mathf.Max(0f, Mathf.Min(settings.PushDistanceMin, settings.PushDistanceMax));
        float pushMax = Mathf.Max(pushMin, Mathf.Max(settings.PushDistanceMin, settings.PushDistanceMax));
        settings.PushDistanceMin = pushMin;
        settings.PushDistanceMax = pushMax;
        settings.HediffDef = DefDatabase<HediffDef>.GetNamedSilentFail(settings.HediffDefName);
        return settings;
    }

    private void ApplyParam(string name, string value)
    {
        switch (name.ToLowerInvariant())
        {
            case "hediffdef":
                HediffDefName = value;
                break;
            case "terrorradiuscells":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedRadius))
                {
                    TerrorRadiusCells = parsedRadius;
                }
                break;
            case "summonintervalticks":
                if (int.TryParse(value, out int parsedSummonInterval))
                {
                    SummonIntervalTicks = parsedSummonInterval;
                }
                break;
            case "terrorintervalticks":
                if (int.TryParse(value, out int parsedTerrorInterval))
                {
                    TerrorIntervalTicks = parsedTerrorInterval;
                }
                break;
            case "hedifflifetimeticks":
                if (int.TryParse(value, out int parsedHediffLifetime))
                {
                    HediffLifetimeTicks = parsedHediffLifetime;
                }
                break;
            case "hediffseverity":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedSeverity))
                {
                    HediffSeverity = parsedSeverity;
                }
                break;
            case "beckonjobdurationticks":
                if (int.TryParse(value, out int parsedDuration))
                {
                    BeckonJobDurationTicks = parsedDuration;
                }
                break;
            case "mechstunticks":
                if (int.TryParse(value, out int parsedMechStunTicks))
                {
                    MechStunTicks = parsedMechStunTicks;
                }
                break;
            case "pushdistancemin":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedPushDistanceMin))
                {
                    PushDistanceMin = parsedPushDistanceMin;
                }
                break;
            case "pushdistancemax":
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedPushDistanceMax))
                {
                    PushDistanceMax = parsedPushDistanceMax;
                }
                break;
            case "enableterrorpulse":
                if (bool.TryParse(value, out bool parsedEnableTerrorPulse))
                {
                    EnableTerrorPulse = parsedEnableTerrorPulse;
                }
                break;
        }
    }
}

internal sealed class LongSwordControlExecuteModule : ExecuteModuleBase
{
    private const string GotoMindControlledJobDefName = "GotoMindControlled";
    private const string TerrorMentalStateDefName = "Terror";
    private const string TerrorPulseMoteDefName = "MEXY_Mote_LongSwordTerrorRedLine";

    private static JobDef gotoMindControlledJobDef;
    private static MentalStateDef terrorStateDef;
    private static ThingDef terrorPulseMoteDef;

    private LongSwordControlSettings settings = new();

    internal LongSwordControlExecuteModule()
        : base("LongSwordControl") { }

    public LongSwordControlSettings Settings => settings;

    private static JobDef GotoMindControlledJobDef =>
        gotoMindControlledJobDef ??= DefDatabase<JobDef>.GetNamedSilentFail(GotoMindControlledJobDefName);

    private static MentalStateDef TerrorStateDef =>
        terrorStateDef ??= DefDatabase<MentalStateDef>.GetNamedSilentFail(TerrorMentalStateDefName) ?? MentalStateDefOf.PanicFlee;

    public override void Bind(ExecuteModuleInstance instance)
    {
        base.Bind(instance);
        settings = LongSwordControlSettings.FromConfig(instance?.Config);
    }

    public override bool CanExecute(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec = null)
    {
        return base.CanExecute(context, target, spec)
            && target != null
            && !target.Downed
            && context?.OwnerThing != null;
    }

    public override bool TryExecute(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        Pawn target,
        DecisionUnitSpec spec = null
    )
    {
        if (!CanExecute(context, target, spec))
        {
            return false;
        }

        // Previous direct front-pull behavior is intentionally disabled.
        // TryPullTargetToOwnerFront(target, context.OwnerPawn);

        JobDef jobDef = GotoMindControlledJobDef;
        if (jobDef == null)
        {
            return false;
        }

        if (target.CurJob?.def == jobDef)
        {
            ArmCooldown();
            return true;
        }

        Job job = JobMaker.MakeJob(jobDef, context.OwnerThing);
        job.expiryInterval = settings.BeckonJobDurationTicks;
        bool jobStarted = target.jobs != null && target.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        if (jobStarted)
        {
            ArmCooldown();
            return true;
        }

        return false;
    }

    public override void AppendEditorInfoRows(ExecuteModuleEditorInfoContext context, List<ExecuteModuleEditorInfoRow> rows)
    {
        if (rows == null)
        {
            return;
        }

        string rawPushMax = context?.ResolveParamValue?.Invoke("module.longSword.pushDistanceMax", "3") ?? "3";
        float basePushRadius = float.TryParse(rawPushMax, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedPushMax)
            ? parsedPushMax
            : 3f;
        float nonDamageEfficiency = Mathf.Max(0f, context?.NonDamageEfficiency ?? 1f);
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_KnockbackRadius_Label".Translate().ToString(),
            description = "MEXY_DroneEditorParameter_KnockbackRadius_Description",
            value = (basePushRadius * nonDamageEfficiency).ToString("0.##", CultureInfo.InvariantCulture)
                + " ("
                + basePushRadius.ToString("0.##", CultureInfo.InvariantCulture)
                + ")"
        });

        string rawEnableTerrorPulse = context?.ResolveParamValue?.Invoke("module.longSword.enableTerrorPulse", bool.FalseString) ?? bool.FalseString;
        if (!bool.TryParse(rawEnableTerrorPulse, out bool enableTerrorPulse) || !enableTerrorPulse)
        {
            return;
        }

        string rawTerrorRadius = context?.ResolveParamValue?.Invoke("module.longSword.terrorRadiusCells", "2.5") ?? "2.5";
        float terrorRadius = float.TryParse(rawTerrorRadius, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedTerrorRadius)
            ? parsedTerrorRadius
            : 2.5f;
        string rawTerrorInterval = context?.ResolveParamValue?.Invoke("module.longSword.terrorIntervalTicks", "300") ?? "300";
        int terrorIntervalTicks = int.TryParse(rawTerrorInterval, out int parsedTerrorInterval)
            ? Mathf.Max(1, parsedTerrorInterval)
            : 300;
        string rawMechStunTicks = context?.ResolveParamValue?.Invoke("module.longSword.mechStunTicks", "120") ?? "120";
        int mechStunTicks = int.TryParse(rawMechStunTicks, out int parsedMechStunTicks)
            ? Mathf.Max(0, parsedMechStunTicks)
            : 120;

        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_TerrorPulse_Label".Translate().ToString(),
            description = "MEXY_DroneEditorParameter_TerrorPulse_Description",
            value = "MEXY_DroneEditor_Info_SwitchOn".Translate().ToString()
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_TerrorPulseRadius_Label".Translate().ToString(),
            description = "MEXY_DroneEditorParameter_TerrorPulseRadius_Description",
            value = terrorRadius.ToString("0.##", CultureInfo.InvariantCulture)
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_TerrorPulseInterval_Label".Translate().ToString(),
            description = "MEXY_DroneEditorParameter_TerrorPulseInterval_Description",
            value = context?.FormatTicks?.Invoke(terrorIntervalTicks) ?? terrorIntervalTicks.ToString(CultureInfo.InvariantCulture) + "t"
        });
        rows.Add(new ExecuteModuleEditorInfoRow
        {
            label = "MEXY_DroneEditorParameter_MechStunDuration_Label".Translate().ToString(),
            description = "MEXY_DroneEditorParameter_MechStunDuration_Description",
            value = context?.FormatTicks?.Invoke(mechStunTicks) ?? mechStunTicks.ToString(CultureInfo.InvariantCulture) + "t"
        });
    }

    public bool TryApplyTerrorPulse(DroneRuntimeContext context, Pawn pushExcludedTarget = null, DecisionUnitSpec spec = null)
    {
        Map map = context?.Map;
        Pawn owner = context?.OwnerPawn;
        Faction refFaction = context?.GetReferenceFaction();
        if (map == null || owner == null || !owner.Spawned || refFaction == null)
        {
            return false;
        }

        MentalStateDef stateDef = settings.EnableTerrorPulse ? TerrorStateDef : null;
        float nonDamageEfficiency = Mathf.Max(0f, context.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.NonDamageEfficiency ?? 1f);

        int affectedCount = 0;
        int pushedCount = 0;
        IntVec3 ownerCell = owner.Position;
        if (!LongSwordControlTargetUtility.HasNearbyNonLockedEnemyInRange(context, pushExcludedTarget, settings.TerrorRadiusCells))
        {
            return false;
        }

        ThingDef terrorMoteDef = terrorPulseMoteDef ??= DefDatabase<ThingDef>.GetNamedSilentFail(TerrorPulseMoteDefName);
        if (terrorMoteDef != null && owner.DrawPos.InBounds(map))
        {
            ForceDecayWave_Mote mote = (ForceDecayWave_Mote)ThingMaker.MakeThing(terrorMoteDef);
            mote.exactPosition = owner.DrawPos;
            mote.Initialize(0.1f, settings.TerrorRadiusCells * 2f);
            GenSpawn.Spawn(mote, owner.Position, map);
        }

        foreach (IntVec3 cell in GenRadial.RadialCellsAround(ownerCell, settings.TerrorRadiusCells, true))
        {
            if (!cell.InBounds(map))
            {
                continue;
            }

            List<Thing> things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is not Pawn pawn
                    || pawn.Dead
                    || pawn.Downed
                    || pawn.Map != map
                    || !context.IsPawnAttackable(pawn)
                    || !pawn.HostileTo(refFaction))
                {
                    continue;
                }

                bool affectedPawn = false;
                if (settings.PushDistanceMax > 0f && pawn != pushExcludedTarget)
                {
                    IntVec3 oldPosition = pawn.Position;
                    float rawPushDistance = settings.PushDistanceMin >= settings.PushDistanceMax
                        ? settings.PushDistanceMin
                        : Rand.Range(settings.PushDistanceMin, settings.PushDistanceMax);
                    float pushDistance = rawPushDistance * nonDamageEfficiency;
                    ForceMovementUtility.ApplyRepulsiveForce(ownerCell, pawn, pushDistance, null, ignoreResistance: true);
                    if (pawn.Position != oldPosition)
                    {
                        pushedCount++;
                        affectedPawn = true;
                    }
                }

                if (!settings.EnableTerrorPulse)
                {
                    if (affectedPawn)
                    {
                        affectedCount++;
                    }

                    continue;
                }

                if (!affectedPawn)
                {
                    continue;
                }

                if (pawn.RaceProps?.IsMechanoid == true)
                {
                    if (settings.MechStunTicks > 0 && pawn.stances?.stunner != null)
                    {
                        pawn.stances.stunner.StunFor(settings.MechStunTicks, context.DroneThing ?? owner, addBattleLog: false, showMote: true);
                        affectedPawn = true;
                    }

                    if (affectedPawn)
                    {
                        affectedCount++;
                    }

                    continue;
                }

                if (!(pawn.RaceProps?.Humanlike == true || pawn.RaceProps?.Animal == true))
                {
                    if (affectedPawn)
                    {
                        affectedCount++;
                    }

                    continue;
                }

                if (pawn.InMentalState)
                {
                    if (pawn.MentalStateDef == stateDef || pawn.MentalStateDef == MentalStateDefOf.PanicFlee)
                    {
                        InterruptCurrentJob(pawn);
                        affectedPawn = true;
                    }
                }
                else if (pawn.mindState?.mentalStateHandler?.TryStartMentalState(stateDef, forceWake: true) == true)
                {
                    InterruptCurrentJob(pawn);
                    affectedPawn = true;
                }

                if (affectedPawn)
                {
                    affectedCount++;
                }
            }
        }

        if (pushedCount > 0)
        {
            DroneCarrierUtility.ConsumeExecuteModuleEnergy(
                context,
                context.DroneThing,
                new ExecuteModuleConfig { energyCost = pushedCount },
                spec
            );
        }

        return affectedCount > 0;
    }

    private static void InterruptCurrentJob(Pawn pawn)
    {
        if (pawn?.jobs?.curJob != null)
        {
            pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
        }
    }

    private bool ApplyMeleeDodgeSuppression(Pawn target)
    {
        if (target?.health?.hediffSet == null || settings.HediffDef == null)
        {
            return false;
        }

        Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(settings.HediffDef);
        if (existing == null)
        {
            existing = HediffMaker.MakeHediff(settings.HediffDef, target);
            target.health.AddHediff(existing);
        }

        existing.Severity = Mathf.Min(
            settings.HediffDef.maxSeverity > 0f ? settings.HediffDef.maxSeverity : settings.HediffSeverity,
            settings.HediffSeverity
        );
        existing.TryGetComp<HediffComp_Disappears>()?.SetDuration(settings.HediffLifetimeTicks);
        return true;
    }

    private static bool TryPullTargetToOwnerFront(Pawn target, Pawn owner)
    {
        if (target == null
            || owner == null
            || !target.Spawned
            || !owner.Spawned
            || target.Dead
            || target.Map != owner.Map)
        {
            return false;
        }

        Map map = owner.Map;
        IntVec3 frontCell = owner.Position + owner.Rotation.FacingCell;
        IntVec3 destination = IntVec3.Invalid;
        Building edifice = frontCell.IsValid && frontCell.InBounds(map) ? frontCell.GetEdifice(map) : null;
        Pawn frontPawn = frontCell.IsValid && frontCell.InBounds(map) ? frontCell.GetFirstPawn(map) : null;
        if (frontCell.IsValid
            && frontCell.InBounds(map)
            && frontCell.Walkable(map)
            && !frontCell.Fogged(map)
            && (edifice == null || edifice is not Building_Door { Open: false })
            && (frontPawn == null || frontPawn == target))
        {
            destination = frontCell;
        }
        else
        {
            float bestScore = float.MaxValue;
            foreach (IntVec3 cell in GenAdj.CellsAdjacent8Way(owner))
            {
                Building adjacentEdifice = cell.IsValid && cell.InBounds(map) ? cell.GetEdifice(map) : null;
                Pawn cellPawn = cell.IsValid && cell.InBounds(map) ? cell.GetFirstPawn(map) : null;
                if (!cell.IsValid
                    || !cell.InBounds(map)
                    || !cell.Walkable(map)
                    || cell.Fogged(map)
                    || adjacentEdifice is Building_Door { Open: false }
                    || cellPawn != null && cellPawn != target)
                {
                    continue;
                }

                int dx = cell.x - frontCell.x;
                int dz = cell.z - frontCell.z;
                float score = dx * dx + dz * dz;
                if (score < bestScore)
                {
                    bestScore = score;
                    destination = cell;
                }
            }
        }

        if (!destination.IsValid || destination == target.Position)
        {
            return false;
        }

        ForceMovementUtility.ApplyGravitationalForce(
            destination,
            target,
            target.Position.DistanceTo(destination),
            null,
            ignoreResistance: true
        );
        target.pather?.StopDead();
        target.jobs?.StopAll();
        return true;
    }

    private static float DistanceSquared(IntVec3 left, IntVec3 right)
    {
        int dx = left.x - right.x;
        int dz = left.z - right.z;
        return dx * dx + dz * dz;
    }
}

internal static class LongSwordControlTargetUtility
{
    public static bool OwnerHasMeleeWeapon(DroneRuntimeContext context)
    {
        return context?.OwnerPawn?.equipment?.Primary?.def?.IsMeleeWeapon == true;
    }

    public static Pawn ResolveOwnerTarget(DroneRuntimeContext context)
    {
        Faction refFaction = context?.GetReferenceFaction();
        if (refFaction == null)
        {
            return null;
        }

        return OwnerFollowCombatTargets.ResolveOwnerFollowAttackTarget(
            context,
            -1f,
            pawn => pawn != null && !pawn.Downed && pawn.HostileTo(refFaction)
        );
    }

    public static bool HasNearbyNonLockedEnemyInRange(DroneRuntimeContext context, Pawn excludedTarget, float radiusCells)
    {
        Map map = context?.Map;
        Pawn owner = context?.OwnerPawn;
        Faction refFaction = context?.GetReferenceFaction();
        if (map == null || owner == null || !owner.Spawned || refFaction == null)
        {
            return false;
        }

        IntVec3 ownerCell = owner.Position;
        foreach (IntVec3 cell in GenRadial.RadialCellsAround(ownerCell, radiusCells, true))
        {
            if (!cell.InBounds(map))
            {
                continue;
            }

            List<Thing> things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is Pawn pawn
                    && pawn != excludedTarget
                    && !pawn.Dead
                    && !pawn.Downed
                    && pawn.Map == map
                    && context.IsPawnAttackable(pawn)
                    && pawn.HostileTo(refFaction))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static LongSwordControlSettings ResolveSettings(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        ExecuteModuleInstance executeModule =
            context?.DroneThing?.TryGetComp<Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec);
        return executeModule?.Module is LongSwordControlExecuteModule module
            ? module.Settings
            : LongSwordControlSettings.FromConfig(executeModule?.Config);
    }

}

}

namespace MiliraExpandedXY.Drone.Decision.Tactics
{

internal sealed class LongSwordControlTacticModule : IDroneTacticModule
{
    public string Id => "LongSwordControl";

    public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        if (context?.OwnerPawn == null || context.GetScannerThing() == null || spec == null)
        {
            return 0;
        }

        LongSwordControlSettings settings = LongSwordControlTargetUtility.ResolveSettings(context, spec);
        Pawn ownerTarget = LongSwordControlTargetUtility.ResolveOwnerTarget(context);
        return (LongSwordControlTargetUtility.OwnerHasMeleeWeapon(context) && ownerTarget != null)
            || LongSwordControlTargetUtility.HasNearbyNonLockedEnemyInRange(context, ownerTarget, settings.TerrorRadiusCells)
            ? spec.Tier
            : 0;
    }

    public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
    {
        return context?.OwnerPawn != null && context.GetScannerThing() != null
            ? new LongSwordControlTacticSession(spec)
            : null;
    }
}

}

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions
{

internal sealed class LongSwordControlTacticSession : IDroneExecuteModuleDrivenTacticSession
{
    private const string TargetAimMoteDefName = "MEXY_Mote_TargetAimDeepRed";
    private const string TargetPulseEffecterDefName = "MEXY_TargetExpandingDeepRedPulse";
    private const int ExitCheckIntervalTicks = 30;
    private const int NoNearbyEnemyExitDelayTicks = 180;

    private readonly DecisionUnitSpec spec;
    private readonly IdleWanderTacticSession idleWander = new();
    private Mote targetAimMote;
    private Effecter targetPulseEffecter;
    private Pawn visualTarget;
    private Pawn facingTarget;
    private ThingDef targetAimMoteDef;
    private EffecterDef targetPulseEffecterDef;
    private int nextSummonTick;
    private int nextTerrorTick;
    private int nextExitCheckTick;
    private int noNearbyNonLockedEnemyTicks;
    private bool shouldExitAfterNoNearbyEnemy;

    public LongSwordControlTacticSession(DecisionUnitSpec spec)
    {
        this.spec = spec;
    }

    public void OnEnter(DroneRuntimeContext context)
    {
        idleWander.OnEnter(context);
        LongSwordControlSettings settings = ResolveSettings(context);
        int now = context?.CurrentTick() ?? 0;
        nextSummonTick = now;
        nextTerrorTick = now + settings.TerrorIntervalTicks;
        nextExitCheckTick = now;
        noNearbyNonLockedEnemyTicks = 0;
        shouldExitAfterNoNearbyEnemy = false;
    }

    public void TickActing(DroneRuntimeContext context)
    {
        idleWander.TickActing(context);
        Pawn ownerTarget = LongSwordControlTargetUtility.ResolveOwnerTarget(context);
        Pawn activeFacingTarget = LongSwordControlTargetUtility.OwnerHasMeleeWeapon(context) ? ownerTarget : null;
        MaintainTargetAimVisual(activeFacingTarget);
        if (context != null)
        {
            if (activeFacingTarget != null && context.IsPawnAttackable(activeFacingTarget))
            {
                facingTarget = activeFacingTarget;
                context.TempTarget = activeFacingTarget;
                context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FaceTarget);
            }
            else
            {
                if (facingTarget != null && context.TempTarget == facingTarget)
                {
                    context.TempTarget = null;
                }

                facingTarget = null;
            }
        }
    }

    public bool ShouldExit(DroneRuntimeContext context)
    {
        if (context?.OwnerPawn == null || context.GetScannerThing() == null)
        {
            return true;
        }

        int now = context.CurrentTick();
        if (now >= nextExitCheckTick)
        {
            LongSwordControlSettings settings = ResolveSettings(context);
            Pawn ownerTarget = LongSwordControlTargetUtility.ResolveOwnerTarget(context);
            if (LongSwordControlTargetUtility.HasNearbyNonLockedEnemyInRange(context, ownerTarget, settings.TerrorRadiusCells))
            {
                noNearbyNonLockedEnemyTicks = 0;
                shouldExitAfterNoNearbyEnemy = false;
            }
            else
            {
                noNearbyNonLockedEnemyTicks += ExitCheckIntervalTicks;
                shouldExitAfterNoNearbyEnemy =
                    noNearbyNonLockedEnemyTicks >= NoNearbyEnemyExitDelayTicks
                    && (!LongSwordControlTargetUtility.OwnerHasMeleeWeapon(context) || ownerTarget == null);
            }

            nextExitCheckTick = now + ExitCheckIntervalTicks;
        }

        return shouldExitAfterNoNearbyEnemy;
    }

    public void OnExit(DroneRuntimeContext context, bool interrupted)
    {
        idleWander.OnExit(context, interrupted);
        CleanupTargetAimVisual();
        if (context != null)
        {
            if (facingTarget != null && context.TempTarget == facingTarget)
            {
                context.TempTarget = null;
            }

            facingTarget = null;
        }
    }

    public Pawn GetWeaponTarget(DroneRuntimeContext context) => null;

    public bool TryTickExecuteModule(
        DroneRuntimeContext context,
        ThingWithComps drone,
        Thing caster,
        ExecuteModuleInstance executeModule,
        DecisionUnitSpec spec
    )
    {
        if (context == null || executeModule?.Module is not LongSwordControlExecuteModule module)
        {
            return true;
        }

        LongSwordControlSettings settings = module.Settings ?? LongSwordControlSettings.FromConfig(executeModule.Config);
        int now = context.CurrentTick();
        Pawn ownerTarget = null;
        if (now >= nextSummonTick)
        {
            ownerTarget = LongSwordControlTargetUtility.ResolveOwnerTarget(context);
            bool ownerHasMeleeWeapon = LongSwordControlTargetUtility.OwnerHasMeleeWeapon(context);
            MaintainTargetAimVisual(ownerHasMeleeWeapon ? ownerTarget : null);
            if (ownerHasMeleeWeapon && ownerTarget != null)
            {
                module.TryExecute(context, drone, caster, ownerTarget, this.spec);
            }

            nextSummonTick = now + settings.SummonIntervalTicks;
        }

        if (now >= nextTerrorTick)
        {
            module.TryApplyTerrorPulse(context, ownerTarget ?? LongSwordControlTargetUtility.ResolveOwnerTarget(context), this.spec);
            nextTerrorTick = now + settings.TerrorIntervalTicks;
        }

        return true;
    }

    private void MaintainTargetAimVisual(Pawn target)
    {
        if (target == null || !target.Spawned || target.Dead || target.Map == null)
        {
            CleanupTargetAimVisual();
            return;
        }

        if (visualTarget != target)
        {
            CleanupTargetAimVisual();
            visualTarget = target;
        }

        targetAimMoteDef ??= DefDatabase<ThingDef>.GetNamedSilentFail(TargetAimMoteDefName);
        if (targetAimMoteDef != null)
        {
            if (targetAimMote == null || targetAimMote.Destroyed)
            {
                targetAimMote = MoteMaker.MakeAttachedOverlay(target, targetAimMoteDef, Vector3.zero);
            }
            else
            {
                targetAimMote.Maintain();
            }
        }

        if (targetPulseEffecter == null)
        {
            targetPulseEffecterDef ??= DefDatabase<EffecterDef>.GetNamedSilentFail(TargetPulseEffecterDefName);
            targetPulseEffecter = targetPulseEffecterDef?.SpawnAttached(target, target.Map, 1f);
            if (targetPulseEffecter != null)
            {
                targetPulseEffecter.offset = Vector3.zero;
            }
        }

        targetPulseEffecter?.EffectTick(target, target);
    }

    private void CleanupTargetAimVisual()
    {
        targetPulseEffecter?.Cleanup();
        targetPulseEffecter = null;
        targetAimMote = null;
        visualTarget = null;
    }

    private LongSwordControlSettings ResolveSettings(DroneRuntimeContext context)
    {
        return LongSwordControlTargetUtility.ResolveSettings(context, spec);
    }
}
}
