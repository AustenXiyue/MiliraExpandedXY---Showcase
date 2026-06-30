using Verse;
using System.Collections.Generic;
using UnityEngine;

namespace MiliraExpandedXY;

public class CustomPawnFlyer_ModExtension : DefModExtension
{
    public float flightSpeed = 10f;
    public float flightDurationMin = 0.1f;
    public int FlyerDurationTicks = 60;
    public bool useSpeed = false;
    public FlyStrikeTiming flyStrikeTiming;

    public float directDamage = 1f;
    public float explosionDamage = 1f;
    public float armorPenetration = 1f;
    public float explosionPenetration = 1f;

}

public class FlyStrikeTiming
{
    public float lowAltitudeTicks;
    public float preLaunchTicks;
    public float launchBlendTicks;
    public float ascentTicks;
    public float vertexHoldTicks;
    public float landingApproachTicks;
    public float landingFinishTicks;
}
