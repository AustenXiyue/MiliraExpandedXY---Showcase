using System;
using RimWorld;

namespace MiliraExpandedXY.Buildings;

public class CompRefuelable_NoTime : CompRefuelable
{
    public override string CompInspectStringExtra()
    {
        string text = base.CompInspectStringExtra();
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        int newLineIndex = text.IndexOf('\n');
        string firstLine = newLineIndex >= 0 ? text.Substring(0, newLineIndex) : text;
        int bracketIndex = firstLine.IndexOf(" (", StringComparison.Ordinal);
        if (bracketIndex > 0)
        {
            firstLine = firstLine.Substring(0, bracketIndex);
        }

        if (newLineIndex < 0)
        {
            return firstLine;
        }

        string rest = text.Substring(newLineIndex + 1);
        return string.IsNullOrEmpty(rest) ? firstLine : firstLine + "\n" + rest;
    }
}
