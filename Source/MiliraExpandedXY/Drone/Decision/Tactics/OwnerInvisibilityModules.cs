using MiliraExpandedXY.Drone.Core;
using MiliraExpandedXY.Drone.Decision.ExecuteModules.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Framework;
using MiliraExpandedXY.Drone.Decision.Tactics.Sessions;
using MiliraExpandedXY.Drone.Enums;
using MiliraExpandedXY.Drone.Path;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.ExecuteModules
{
    internal sealed class OwnerInvisibilityExecuteModule : ExecuteModuleBase, ITimedTreatmentExecuteModule
    {
        public const int DefaultRefreshIntervalTicks = 30;
        public const int DefaultInvisibilityLifetimeTicks = 120;
        public const string PsychicInvisibilityDefName = "PsychicInvisibility";

        private HediffDef psychicInvisibilityDef;

        internal OwnerInvisibilityExecuteModule()
            : base("OwnerInvisibility") { }

        public int RequiredTreatmentTicks => DefaultRefreshIntervalTicks;

        public override void Bind(ExecuteModuleInstance instance)
        {
            base.Bind(instance);
            psychicInvisibilityDef = DefDatabase<HediffDef>.GetNamedSilentFail(PsychicInvisibilityDefName);
        }

        public override bool CanExecute(DroneRuntimeContext context, Pawn target, DecisionUnitSpec spec = null)
        {
            return base.CanExecute(context, target, spec)
                && psychicInvisibilityDef != null
                && target != null
                && target == context.OwnerPawn
                && target.health?.hediffSet != null;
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

            int lifetimeTicks = Mathf.Max(
                1,
                spec?.GetInt("tactic.ownerInvisibility.hediffLifetimeTicks", DefaultInvisibilityLifetimeTicks)
                ?? DefaultInvisibilityLifetimeTicks
            );
            Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(psychicInvisibilityDef);
            if (existing == null)
            {
                existing = HediffMaker.MakeHediff(psychicInvisibilityDef, target);
                target.health.AddHediff(existing);
            }

            existing.TryGetComp<HediffComp_Disappears>()?.SetDuration(lifetimeTicks);
            ArmCooldown();
            return true;
        }
    }
}

namespace MiliraExpandedXY.Drone.Decision.Tactics
{
    internal sealed class MaintainOwnerInvisibilityTacticModule : IDroneTacticModule
    {
        public string Id => "MaintainOwnerInvisibility";

        public int EvaluatePriority(DroneRuntimeContext context, DecisionUnitSpec spec)
        {
            Pawn owner = context?.OwnerPawn;
            return owner != null
                && context.IsPawnAttackable(owner)
                ? spec.Tier
                : 0;
        }

        public IDroneTacticSession TryStartSession(DroneRuntimeContext context, DecisionUnitSpec spec)
        {
            Pawn owner = context?.OwnerPawn;
            return owner != null
                && context.IsPawnAttackable(owner)
                ? new MaintainOwnerInvisibilityTacticSession(spec, owner)
                : null;
        }
    }
}

namespace MiliraExpandedXY.Drone.Decision.Tactics.Sessions
{
    internal sealed class MaintainOwnerInvisibilityTacticSession : IDroneExecuteModuleDrivenTacticSession
    {
        private readonly DecisionUnitSpec spec;
        private readonly Pawn owner;
        private HediffDef psychicInvisibilityDef;
        private IntVec3 hoverAnchorCell;
        private Vector3 hoverAnchorOffset;
        private Vector3 hoverHeadingTargetPos;
        private bool hasFormationSlot;
        private float formationYawDeg;
        private int refreshProgressTicks;

        public MaintainOwnerInvisibilityTacticSession(DecisionUnitSpec spec, Pawn owner)
        {
            this.spec = spec;
            this.owner = owner;
        }

        public void OnEnter(DroneRuntimeContext context)
        {
            if (context == null || owner == null)
            {
                return;
            }

            psychicInvisibilityDef = DefDatabase<HediffDef>.GetNamedSilentFail(
                global::MiliraExpandedXY.Drone.Decision.ExecuteModules.OwnerInvisibilityExecuteModule.PsychicInvisibilityDefName
            );
            context.TempTarget = owner;
            context.Movement.SetFlightProfile(ProfileTestSettingStorage.LiveDefault);
            context.Movement.SetFlightStrategy(DroneFlightStrategy.Default);
            context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
            Vector3 anchorPos = ResolveFollowAnchorPos(context);
            hoverAnchorCell = anchorPos.ToIntVec3();
            context.Movement.AttenuateHorizontalVelocity(0.42f);
            context.Movement.ResetFollowMovement(hoverAnchorCell);
            refreshProgressTicks = ResolveRefreshTicks(context);
            ApplyHoverFollow(context, anchorPos);
        }

        public void TickActing(DroneRuntimeContext context)
        {
            if (context == null || owner == null || !context.IsPawnAttackable(owner))
            {
                return;
            }

            Vector3 anchorPos = ResolveFollowAnchorPos(context);
            hoverAnchorCell = anchorPos.ToIntVec3();
            if (!hoverAnchorCell.IsValid)
            {
                context.Movement.ClearFlightCommand();
                return;
            }

            ApplyHoverFollow(context, anchorPos);
            if (CanRefreshNow(context))
            {
                refreshProgressTicks++;
            }
        }

        public bool ShouldExit(DroneRuntimeContext context)
        {
            return context == null || owner == null || !context.IsPawnAttackable(owner);
        }

        public void OnExit(DroneRuntimeContext context, bool interrupted)
        {
            if (context != null && context.TempTarget == owner)
            {
                context.TempTarget = null;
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
            if (context == null || owner == null)
            {
                return true;
            }

            int refreshTicks = ResolveRefreshTicks(context);
            if (refreshProgressTicks < refreshTicks || !CanRefreshNow(context))
            {
                return true;
            }

            if (executeModule?.Module?.TryExecute(context, drone, caster, owner, this.spec) == true)
            {
                refreshProgressTicks = 0;
                Vector3 anchorPos = ResolveFollowAnchorPos(context);
                hoverAnchorCell = anchorPos.ToIntVec3();
                ApplyHoverFollow(context, anchorPos);
            }

            return true;
        }

        private int ResolveRefreshTicks(DroneRuntimeContext context)
        {
            ExecuteModuleInstance executeModule =
                context?.DroneThing?.TryGetComp<global::MiliraExpandedXY.Drone.Demo.Comp_DemoDroneRuntime>()?.ResolveExecuteModule(spec);
            int fallback = (executeModule?.Module as ITimedTreatmentExecuteModule)?.RequiredTreatmentTicks
                ?? global::MiliraExpandedXY.Drone.Decision.ExecuteModules.OwnerInvisibilityExecuteModule.DefaultRefreshIntervalTicks;
            return Mathf.Max(1, spec.GetInt("tactic.ownerInvisibility.refreshIntervalTicks", fallback));
        }

        private bool CanRefreshNow(DroneRuntimeContext context)
        {
            if (context == null || owner == null || context.Map == null)
            {
                return false;
            }

            float maxDistance = Mathf.Max(0.1f, spec.GetFloat("tactic.ownerInvisibility.maxRefreshDistanceCells", 2.2f));
            return context.HorizontalDistanceToDrawPos(owner) <= maxDistance + 0.1f;
        }

        private Vector3 ResolveFollowAnchorPos(DroneRuntimeContext context)
        {
            if (OwnerFormationUtility.TryResolveSlot(context, out OwnerFormationSlot slot))
            {
                hasFormationSlot = true;
                hoverAnchorOffset = slot.Offset;
                hoverHeadingTargetPos = slot.HeadingTargetPos;
                formationYawDeg = slot.YawDeg;
                context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FollowPath);
                return slot.AnchorPos;
            }

            hasFormationSlot = false;
            formationYawDeg = 0f;
            if (!hoverAnchorCell.IsValid)
            {
                hoverAnchorOffset = DroneAnchorUtility.PickRandomOffsetInRing();
            }

            context.Movement.SetYawBasisPolicy(DroneYawBasisPolicy.FixedUp);
            if (owner != null && owner.Spawned)
            {
                return DroneAnchorUtility.ResolveAnchorPos(owner.DrawPos, hoverAnchorOffset);
            }

            return context?.DroneThing != null
                ? context.GetDroneLogicWorldPos()
                : Vector3.zero;
        }

        private void ApplyHoverFollow(DroneRuntimeContext context, Vector3 anchorPos)
        {
            if (context == null || !hoverAnchorCell.IsValid)
            {
                return;
            }

            context.Movement.ApplySinglePathNode(
                new DronePathNode(
                    anchorPos,
                    "OwnerInvisibilityHover",
                    null,
                    DronePathApproachStyle.Default,
                    ProfileTestSettingStorage.LiveDefault,
                    headingTargetPosition: hasFormationSlot ? hoverHeadingTargetPos : null,
                    minHoldTicksAfterReach: hasFormationSlot ? 1 : null,
                    fixedYawDeg: hasFormationSlot ? formationYawDeg : null
                ),
                "OwnerInvisibilityHover"
            );
        }
    }
}
