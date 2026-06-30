using System;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Linq;
using AncotLibrary;
using Milira;
using MiliraExpandedXY.Effects;
using MiliraExpandedXY.Library;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MiliraExpandedXY.Abilities;

[StaticConstructorOnStartup]
public class Luxplume_PawnFlyer : MEXYSkill_PawnFlyer
{
    protected virtual float transparencyMax => 0.1f;

    internal override void DrawEffectSymbol()
    {
        Vector3 meshScale = new Vector3(effectSymbolSize, 0f, effectSymbolSize);
        float transparency = Mathf.Clamp(flightProgress / transparencyMax, 0f, 0.75f);

        effectMPB.SetColor("_Color", new Color(1f, 1f, 1f, transparency));

        var circleMatrix = Matrix4x4.TRS(effectSymbolLoc, Quaternion.identity, meshScale);
        Graphics.DrawMesh(
            MeshPool.plane10,
            circleMatrix,
            MaterialLib.effectInnerRuneMaterial,
            0,
            null,
            0,
            effectMPB
        );
        var cradleMatrix = Matrix4x4.TRS(effectSymbolLoc, Quaternion.identity, meshScale * 2f);
        Graphics.DrawMesh(
            MeshPool.plane10,
            cradleMatrix,
            MaterialLib.effectCradkleMaterial,
            0,
            null,
            0,
            effectMPB
        );
    }
}
