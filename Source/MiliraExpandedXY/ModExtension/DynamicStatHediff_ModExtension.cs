using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MiliraExpandedXY;

public class DynamicStatHediff_ModExtension : DefModExtension
{
    public int maxDurationTicks = 15000; // 最大持续时间，单位为 Tick
    public int durationIncreasePerSkill = 1250; // 每次击杀增加的持续时间，单位为 Tick
    public int coolDownShieldDecreasePerSkill = 1250; // 每次击杀增加的持续时间，单位为 Tick
    public int maxKillCount = 10; // 最大的伤害值
    public List<StatPerKillEntry> statOffsets = new List<StatPerKillEntry>();
    public List<StatPerKillEntry> statFactors = new List<StatPerKillEntry>();
}

public class StatPerKillEntry
{
    public StatDef stat;
    public float initial;
    public float extraPerKill;
}
