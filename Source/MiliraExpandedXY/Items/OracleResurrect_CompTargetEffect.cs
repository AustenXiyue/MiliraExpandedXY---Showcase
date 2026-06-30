using Verse;
using Verse.AI;
using RimWorld;
namespace MiliraExpandedXY;

public class OracleResurrect_CompTargetEffect : CompTargetEffect
{

	public override void DoEffectOn(Pawn user, Thing target)
	{
		if (user.IsColonistPlayerControlled)
		{
			Job job = JobMaker.MakeJob(Defof_MEXY.MEXY_OracleResurrect, target, parent);
			job.count = 1;
			job.playerForced = true;
			user.jobs.TryTakeOrderedJob(job, JobTag.Misc);
		}
	}
}