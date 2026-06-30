using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace MiliraExpandedXYCE;

public class MiliraExpandedXYCE : Mod
{
    public static Harmony harmony;
    public MiliraExpandedXYCE(ModContentPack pack)
        : base(pack)
    {
        harmony = new("XiyueYM.MiliraExpandedXYCE_Harmony_Patch");
        harmony.PatchAll(Assembly.GetExecutingAssembly());
    }

}
