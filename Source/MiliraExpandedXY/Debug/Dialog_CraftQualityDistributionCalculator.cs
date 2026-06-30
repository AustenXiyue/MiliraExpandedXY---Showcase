using System;
using System.Globalization;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class Dialog_CraftQualityDistributionCalculator : Window
{
    private const int DefaultIterations = 10000;
    private const int MaxIterationsLimit = 100000;
    private const float RowHeight = 28f;

    private string skillLevelBuffer = "10";
    private string assistRatioBuffer = "50";
    private string bonusCoefficientBuffer = "0.65";
    private string iterationsBuffer = DefaultIterations.ToString(CultureInfo.InvariantCulture);
    private string resultText = "Press Run to sample quality distribution.";

    private int skillLevel = 10;
    private float assistRatioPercent = 50f;
    private float bonusCoefficient = 0.65f;
    private int iterations = DefaultIterations;

    public Dialog_CraftQualityDistributionCalculator()
    {
        draggable = true;
        doCloseButton = false;
        doCloseX = true;
        absorbInputAroundWindow = false;
        closeOnClickedOutside = false;
        resizeable = true;
    }

    public override Vector2 InitialSize => new(640f, 520f);
    protected override float Margin => 12f;

    public override void DoWindowContents(Rect inRect)
    {
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 32f), "MEXY Craft Quality Distribution");
        Text.Font = GameFont.Small;

        float y = inRect.y + 38f;
        Rect controlsRect = new(inRect.x, y, 260f, 202f);
        Rect resultRect = new(controlsRect.xMax + 14f, y, inRect.width - controlsRect.width - 14f, 202f);
        DrawControls(controlsRect);
        DrawSummary(resultRect);

        y += 216f;
        DrawResultTable(new Rect(inRect.x, y, inRect.width, inRect.yMax - y));
    }

    private void DrawControls(Rect rect)
    {
        Widgets.DrawMenuSection(rect);
        Rect inner = rect.ContractedBy(8f);
        float y = inner.y;

        DrawIntInputRow(new Rect(inner.x, y, inner.width, RowHeight), "Crafting skill", ref skillLevelBuffer, ref skillLevel, 0, 20);
        y += RowHeight + 6f;
        DrawFloatInputRow(new Rect(inner.x, y, inner.width, RowHeight), "Drone assist %", ref assistRatioBuffer, ref assistRatioPercent, 0f, 100f);
        y += RowHeight + 6f;
        DrawFloatInputRow(new Rect(inner.x, y, inner.width, RowHeight), "Bonus coefficient", ref bonusCoefficientBuffer, ref bonusCoefficient, 0f, 10f);
        y += RowHeight + 6f;
        DrawIntInputRow(new Rect(inner.x, y, inner.width, RowHeight), "Iterations", ref iterationsBuffer, ref iterations, 1, MaxIterationsLimit);
        y += RowHeight + 12f;

        if (Widgets.ButtonText(new Rect(inner.x, y, inner.width, 32f), "Run"))
        {
            RunSimulation();
        }
    }

    private void DrawSummary(Rect rect)
    {
        Widgets.DrawMenuSection(rect);
        Rect inner = rect.ContractedBy(8f);
        float assistRatio = Mathf.Clamp01(assistRatioPercent / 100f);
        float vanillaCenter = VanillaCenterForSkill(skillLevel);
        float centerBonus = assistRatio * Mathf.Max(0f, bonusCoefficient);
        float finalCenter = vanillaCenter + centerBonus;

        string text =
            $"Vanilla center: {vanillaCenter:0.###}\n" +
            $"Assist ratio: {assistRatio:P0}\n" +
            $"Center bonus: {centerBonus:0.###}\n" +
            $"Final center: {finalCenter:0.###}\n\n" +
            "Formula:\ncenterBonus = assistRatio * coefficient\n\n" +
            "Roll:\nGaussianAsymmetric(center, 0.6, 0.8)";
        Widgets.Label(inner, text);
    }

    private void DrawResultTable(Rect rect)
    {
        Widgets.DrawMenuSection(rect);
        Rect inner = rect.ContractedBy(8f);
        Widgets.Label(inner, resultText);
    }

    private static void DrawFloatInputRow(
        Rect rect,
        string label,
        ref string buffer,
        ref float value,
        float min,
        float max
    )
    {
        float labelWidth = rect.width * 0.52f;
        Widgets.Label(new Rect(rect.x, rect.y, labelWidth, rect.height), label);
        Rect fieldRect = new(rect.x + labelWidth + 8f, rect.y, rect.width - labelWidth - 8f, rect.height);
        string next = Widgets.TextField(fieldRect, buffer);
        if (next == buffer)
        {
            return;
        }

        buffer = next;
        if (float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
        {
            value = Mathf.Clamp(parsed, min, max);
        }
    }

    private static void DrawIntInputRow(
        Rect rect,
        string label,
        ref string buffer,
        ref int value,
        int min,
        int max
    )
    {
        float labelWidth = rect.width * 0.52f;
        Widgets.Label(new Rect(rect.x, rect.y, labelWidth, rect.height), label);
        Rect fieldRect = new(rect.x + labelWidth + 8f, rect.y, rect.width - labelWidth - 8f, rect.height);
        string next = Widgets.TextField(fieldRect, buffer);
        if (next == buffer)
        {
            return;
        }

        buffer = next;
        if (int.TryParse(next, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            value = Mathf.Clamp(parsed, min, max);
        }
    }

    private void RunSimulation()
    {
        skillLevel = Mathf.Clamp(skillLevel, 0, 20);
        assistRatioPercent = Mathf.Clamp(assistRatioPercent, 0f, 100f);
        bonusCoefficient = Mathf.Clamp(bonusCoefficient, 0f, 10f);
        iterations = Mathf.Clamp(iterations, 1, MaxIterationsLimit);

        float assistRatio = assistRatioPercent / 100f;
        float vanillaCenter = VanillaCenterForSkill(skillLevel);
        float centerBonus = assistRatio * bonusCoefficient;
        float finalCenter = vanillaCenter + centerBonus;
        int[] counts = new int[6];
        int seed = GenTicks.TicksAbs
            ^ (skillLevel << 4)
            ^ Mathf.RoundToInt(assistRatioPercent * 100f)
            ^ Mathf.RoundToInt(bonusCoefficient * 1000f)
            ^ iterations;

        try
        {
            Rand.PushState(seed);
            for (int i = 0; i < iterations; i++)
            {
                int quality = (int)Rand.GaussianAsymmetric(finalCenter, 0.6f, 0.8f);
                quality = Mathf.Clamp(quality, 0, 5);
                if (quality == 5 && Rand.Value < 0.5f)
                {
                    quality = (int)Rand.GaussianAsymmetric(finalCenter, 0.6f, 0.95f);
                    quality = Mathf.Clamp(quality, 0, 5);
                }

                counts[quality]++;
            }
        }
        finally
        {
            Rand.PopState();
        }

        string rows =
            $"Skill: {skillLevel}, iterations: {iterations}\n" +
            $"Vanilla center: {vanillaCenter:0.###}, bonus: {centerBonus:0.###}, final center: {finalCenter:0.###}\n\n";
        float expected = 0f;
        for (int i = 0; i < counts.Length; i++)
        {
            float chance = (float)counts[i] / iterations;
            expected += i * chance;
            QualityCategory quality = (QualityCategory)i;
            rows += $"{quality.GetLabel().CapitalizeFirst().ToString().PadRight(14)} {counts[i],7}  {chance:P2}\n";
        }

        rows += $"\nExpected quality value: {expected:0.###}";
        resultText = rows;
    }

    private static float VanillaCenterForSkill(int level)
    {
        return Mathf.Clamp(level, 0, 20) switch
        {
            0 => 0.7f,
            1 => 1.1f,
            2 => 1.5f,
            3 => 1.8f,
            4 => 2f,
            5 => 2.2f,
            6 => 2.4f,
            7 => 2.6f,
            8 => 2.8f,
            9 => 2.95f,
            10 => 3.1f,
            11 => 3.25f,
            12 => 3.4f,
            13 => 3.5f,
            14 => 3.6f,
            15 => 3.7f,
            16 => 3.8f,
            17 => 3.9f,
            18 => 4f,
            19 => 4.1f,
            _ => 4.2f
        };
    }
}
