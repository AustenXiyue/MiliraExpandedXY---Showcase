using MiliraExpandedXY.Apparels;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Drone.Decision.Tactics;

public class MEXY_JointShieldNodeThing : ThingWithComps
{
    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        Comp_JointShieldNode node = GetComp<Comp_JointShieldNode>();
        if (node == null || Map == null || node.MaxStrength <= 0f)
        {
            base.DrawAt(drawLoc, flip);
            return;
        }

        float size = Mathf.Max(1f, node.Radius * 2.05f);
        float fillPercent = Mathf.Clamp01(node.CurrentStrength / Mathf.Max(1f, node.MaxStrength));
        Color bubbleColor = Color.Lerp(
            new Color(0.25f, 0.4f, 0.55f, 0.18f),
            new Color(0.35f, 0.85f, 1f, 0.45f),
            fillPercent
        );

        if (!node.DrawHexShieldAt(drawLoc, fillPercent))
        {
            base.DrawAt(drawLoc, flip);
            Vector3 bubblePos = drawLoc;
            bubblePos.y = AltitudeLayer.MetaOverlays.AltitudeFor() + Comp_JointShieldNode.ShieldNodeAltitudeOffset;
            PawnShieldBubbleDrawer.DrawBubbleAt(bubblePos, size, bubbleColor);
        }
    }

    public override void DrawExtraSelectionOverlays()
    {
        base.DrawExtraSelectionOverlays();
        Comp_JointShieldNode node = GetComp<Comp_JointShieldNode>();
        if (node == null || Map == null)
        {
            return;
        }

        float fillPercent = node.MaxStrength <= 0f ? 0f : Mathf.Clamp01(node.CurrentStrength / Mathf.Max(1f, node.MaxStrength));
        Color ringColor = Color.Lerp(Color.red, new Color(0.2f, 0.85f, 1f), fillPercent);
        GenDraw.DrawRadiusRing(Position, node.Radius, ringColor);
    }

    public override string GetInspectString()
    {
        string baseString = base.GetInspectString();
        Comp_JointShieldNode node = GetComp<Comp_JointShieldNode>();
        if (node == null)
        {
            return baseString;
        }

        string extra =
            $"Joint shield node\nStrength: {node.CurrentStrength:0}/{node.MaxStrength:0}\nMembers: {node.MemberCount}/{node.MaxMembers + 1}\nSupporters: {Mathf.Max(0, node.MemberCount - 1)}/{node.MaxMembers}";
        if (string.IsNullOrWhiteSpace(baseString))
        {
            return extra;
        }

        return baseString + "\n" + extra;
    }
}
