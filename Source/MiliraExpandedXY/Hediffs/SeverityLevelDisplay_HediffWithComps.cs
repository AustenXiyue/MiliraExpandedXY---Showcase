using System.Text;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Hediffs;

public class SeverityLevelDisplay_HediffWithComps : HediffWithComps
{
	public override string LabelBase
	{
		get
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append(base.LabelBase);
			stringBuilder.Append(": ");
            stringBuilder.Append(base.Severity + " / " + def.maxSeverity);
			return stringBuilder.ToString();
		}
	}
}
