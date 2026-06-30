using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Buildings;

public enum TargetTypeEnum
{
    All,
    SameFaction,
    EnemyFaction,
    Disabled,
}

public class Solringen_ApplyAoeHediff_ThingComp : ThingComp
{
    public bool CombatMode = false;
    public CompProperties_Solringen_ApplyAoeHediff Props =>
        (CompProperties_Solringen_ApplyAoeHediff)props;

    public List<Pawn> benefitPawns =>
        MEXY_Utilities.GetMapPawns(parent.Map, parent.Faction, true, false, false, false);
    public List<Pawn> enemyPawns =>
        MEXY_Utilities.GetMapPawns(parent.Map, parent.Faction, false, false, true, false);
    private CompPowerTrader PowerComp => parent.GetComp<CompPowerTrader>();
    private Graphic overlayGraphic;

    Effecter hediffEffecter;

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        overlayGraphic = GraphicDatabase.Get<Graphic_Single>(
            "MiliraExpandedXY/Building/Solringen_Dark",
            ShaderDatabase.CutoutComplex,
            parent.def.graphicData.drawSize,
            Color.white
        );
    }
    
    public override void PostDraw()
    {
        if (CombatMode && overlayGraphic != null)
        {
            Vector3 drawPos = parent.DrawPos;
            drawPos.y = AltitudeLayer.BuildingOnTop.AltitudeFor();
            overlayGraphic.Draw(drawPos, parent.Rotation, parent);
        }
        base.PostDraw();
    }

    public override void CompTick()
    {
        if (hediffEffecter == null)
        {
            hediffEffecter = Defof_MEXY.MEXY_SolringenRingEffecter.SpawnAttached(
                parent,
                parent.Map,
                1f
            );
            hediffEffecter.offset = Vector3.zero;
        }
        if (PowerComp == null || !PowerComp.PowerOn)
        {
            return;
        }
        if (!parent.IsHashIntervalTick(Props.checkInterval))
        {
            return;
        }
        if (!CombatMode)
        {
            foreach (Pawn pawn in benefitPawns)
                if (Props.nonCombatBuff != null)
                    ApplyHediff(pawn, Props.nonCombatBuff);
        }
        else
        {
            foreach (Pawn pawn in benefitPawns)
                if (Props.combatBuff != null)
                    ApplyHediff(pawn, Props.combatBuff);
            foreach (Pawn pawn in enemyPawns)
            {
                if (Props.combatDebuff != null)
                {
                    ApplyHediff(pawn, Props.combatDebuff);
                }
            }
        }
        //If current selected things is not parent, return
        //if (Find.Selector.SingleSelectedThing != parent)
        //    return;
        //hediffEffecter.EffectTick(parent, parent);
    }

    private void ApplyHediff(Pawn pawn, HediffDef hediffDef)
    {
        Hediff existingHediff = pawn.health.hediffSet.GetFirstHediffOfDef(hediffDef);
        if (existingHediff == null)
        {
            BodyPartRecord part = pawn.RaceProps.body.AllParts[0];
            existingHediff = pawn.health.AddHediff(hediffDef, part);
        }

        existingHediff.Severity = 1f;

        HediffComp_Disappears hediffComp = existingHediff.TryGetComp<HediffComp_Disappears>();
        hediffComp?.SetDuration(Props.checkInterval + 5);
    }

public override IEnumerable<Gizmo> CompGetGizmosExtra()
{
    foreach (Gizmo gizmo in base.CompGetGizmosExtra())
        yield return gizmo;

    // 创建一个 Command_Action，并根据 CombatMode 一开始就设置好图标
    var command = new Command_Action
    {
        defaultLabel = "MEXY_Solringen_Mode".Translate(),
        defaultDesc = "MEXY_Solringen_ModeDesc".Translate(),
        icon = ContentFinder<Texture2D>.Get(
            CombatMode
                ? "MiliraExpandedXY/UI/Widgets/Solringen_UI_Icon_Dark"
                : "MiliraExpandedXY/UI/Widgets/Solringen_UI_Icon",
            true)
    };

    command.action = () =>
    {
        // 切换状态
        CombatMode = !CombatMode;

        // 更新 effecter 颜色
        var newColor = CombatMode ? Color.red : Color.yellow;
        if (hediffEffecter != null)
        {
            foreach (SubEffecter sub in hediffEffecter.children)
                sub.colorOverride = newColor;
        }

        // 动态更新图标
        command.icon = ContentFinder<Texture2D>.Get(
            CombatMode
                ? "MiliraExpandedXY/UI/Widgets/Solringen_UI_Icon_Dark"
                : "MiliraExpandedXY/UI/Widgets/Solringen_UI_Icon",
            true);
    };

    yield return command;
}

public override void PostExposeData()
{
    base.PostExposeData();
    Scribe_Values.Look(ref CombatMode, "combatMode", false);
}

}

public class CompProperties_Solringen_ApplyAoeHediff : CompProperties
{
    public HediffDef nonCombatBuff;
    public HediffDef combatBuff;
    public HediffDef combatDebuff;

    public int checkInterval = 60;

    public CompProperties_Solringen_ApplyAoeHediff()
    {
        compClass = typeof(Solringen_ApplyAoeHediff_ThingComp);
    }
}
