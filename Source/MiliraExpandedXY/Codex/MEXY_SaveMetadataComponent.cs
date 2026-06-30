using System;
using System.Text;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class MEXY_SaveMetadataComponent : GameComponent
{
    private const string Alphanumeric = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public string saveGuid;
    public string cachedSaveName;

    /// <summary>星区编号，7-9 位字母数字混合（如 X2C-5N3-5）。</summary>
    public string sectorCode;

    /// <summary>恒星系编号，7-9 位字母数字混合，在该星区内。</summary>
    public string stellarSystemCode;

    public MEXY_SaveMetadataComponent(Game game)
    {
    }

    public override void FinalizeInit()
    {
        base.FinalizeInit();

        if (saveGuid.NullOrEmpty())
        {
            saveGuid = Guid.NewGuid().ToString("N");
        }

        if (sectorCode.NullOrEmpty())
        {
            sectorCode = GenerateSectorOrStellarCode();
        }

        if (stellarSystemCode.NullOrEmpty())
        {
            stellarSystemCode = GenerateSectorOrStellarCode();
        }

        if (cachedSaveName.NullOrEmpty())
        {
            cachedSaveName = MiliraExpandedXY_SaveUtility.TryGetRawCurrentSaveName();
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref saveGuid, "saveGuid");
        Scribe_Values.Look(ref cachedSaveName, "cachedSaveName");
        Scribe_Values.Look(ref sectorCode, "sectorCode");
        Scribe_Values.Look(ref stellarSystemCode, "stellarSystemCode");

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            if (saveGuid.NullOrEmpty())
            {
                saveGuid = Guid.NewGuid().ToString("N");
            }

            if (sectorCode.NullOrEmpty())
            {
                sectorCode = GenerateSectorOrStellarCode();
            }

            if (stellarSystemCode.NullOrEmpty())
            {
                stellarSystemCode = GenerateSectorOrStellarCode();
            }

            if (cachedSaveName.NullOrEmpty())
            {
                cachedSaveName = MiliraExpandedXY_SaveUtility.TryGetRawCurrentSaveName();
            }
        }
    }

    /// <summary>生成 7-9 位字母数字混合编号，用短横线分隔（如 X2C-5N3-5、PF2-BDN-2K1）。</summary>
    public static string GenerateSectorOrStellarCode()
    {
        int totalLen = UnityEngine.Random.Range(7, 10);
        int lastSegment = totalLen - 6;
        var sb = new StringBuilder();
        AppendSegment(sb, 3);
        sb.Append('-');
        AppendSegment(sb, 3);
        sb.Append('-');
        AppendSegment(sb, lastSegment);
        return sb.ToString();
    }

    private static void AppendSegment(StringBuilder sb, int length)
    {
        for (int i = 0; i < length; i++)
        {
            sb.Append(Alphanumeric[UnityEngine.Random.Range(0, Alphanumeric.Length)]);
        }
    }
}