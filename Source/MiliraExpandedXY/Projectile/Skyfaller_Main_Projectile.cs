using System.Collections.Generic;
using UnityEngine;
using Verse;
using MiliraExpandedXY.Library;
using System.Linq;

namespace MiliraExpandedXY;

public class Skyfaller_Main_Projectile : CustomTrajectory_Projectile
{
	private SmoothTrailEmitter trailEmitter;

	public Skyfaller_Main_Projectile()
	{
		trailEmitter = new SmoothTrailEmitter();
	}

	protected override void Tick()
	{
		base.Tick();
		if (flightProgress > 0.995f) return;
		trailEmitter.EmitTrailConnected(Map, effectivePos, new List<(Vector3, FleckDef)> { (new Vector3(0f, 0f, 3f), Defof_MEXY.FeatherBrightFlashTrail) });
	}
}
