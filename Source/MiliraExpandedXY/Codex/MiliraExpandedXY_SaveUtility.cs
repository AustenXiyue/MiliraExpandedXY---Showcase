using System;
using Verse;

namespace MiliraExpandedXY;

public static class MiliraExpandedXY_SaveUtility
{
    private static string FallbackUnknownSaveName => "MEXY_Codex_UnknownSave".Translate();

    public static string GetCurrentSaveGuid()
    {
        Game game = Current.Game;
        if (game == null)
        {
            return null;
        }

        MEXY_SaveMetadataComponent metadata = game.GetComponent<MEXY_SaveMetadataComponent>();
        if (metadata == null)
        {
            return null;
        }

        if (metadata.saveGuid.NullOrEmpty())
        {
            metadata.saveGuid = Guid.NewGuid().ToString("N");
        }

        return metadata.saveGuid;
    }

    public static string GetCurrentSaveName()
    {
        Game game = Current.Game;
        if (game == null)
        {
            return FallbackUnknownSaveName;
        }

        MEXY_SaveMetadataComponent metadata = game.GetComponent<MEXY_SaveMetadataComponent>();
        if (metadata == null)
        {
            return TryGetRawCurrentSaveName() ?? FallbackUnknownSaveName;
        }

        string rawName = TryGetRawCurrentSaveName();
        if (!rawName.NullOrEmpty())
        {
            metadata.cachedSaveName = rawName;
            return rawName;
        }

        if (!metadata.cachedSaveName.NullOrEmpty())
        {
            return metadata.cachedSaveName;
        }

        metadata.cachedSaveName = FallbackUnknownSaveName;
        return metadata.cachedSaveName;
    }

    public static string GetCurrentSectorCode()
    {
        Game game = Current.Game;
        if (game == null)
            return null;
        MEXY_SaveMetadataComponent metadata = game.GetComponent<MEXY_SaveMetadataComponent>();
        if (metadata == null)
            return null;
        if (metadata.sectorCode.NullOrEmpty())
            metadata.sectorCode = MEXY_SaveMetadataComponent.GenerateSectorOrStellarCode();
        return metadata.sectorCode;
    }

    public static string GetCurrentStellarSystemCode()
    {
        Game game = Current.Game;
        if (game == null)
            return null;
        MEXY_SaveMetadataComponent metadata = game.GetComponent<MEXY_SaveMetadataComponent>();
        if (metadata == null)
            return null;
        if (metadata.stellarSystemCode.NullOrEmpty())
            metadata.stellarSystemCode = MEXY_SaveMetadataComponent.GenerateSectorOrStellarCode();
        return metadata.stellarSystemCode;
    }

    public static void EnsureCurrentSaveMetadata()
    {
        Game game = Current.Game;
        if (game == null)
        {
            return;
        }

        MEXY_SaveMetadataComponent metadata = game.GetComponent<MEXY_SaveMetadataComponent>();
        if (metadata == null)
        {
            return;
        }

        if (metadata.saveGuid.NullOrEmpty())
        {
            metadata.saveGuid = Guid.NewGuid().ToString("N");
        }

        if (metadata.sectorCode.NullOrEmpty())
        {
            metadata.sectorCode = MEXY_SaveMetadataComponent.GenerateSectorOrStellarCode();
        }

        if (metadata.stellarSystemCode.NullOrEmpty())
        {
            metadata.stellarSystemCode = MEXY_SaveMetadataComponent.GenerateSectorOrStellarCode();
        }

        string rawName = TryGetRawCurrentSaveName();
        if (!rawName.NullOrEmpty())
        {
            metadata.cachedSaveName = rawName;
        }
        else if (metadata.cachedSaveName.NullOrEmpty())
        {
            metadata.cachedSaveName = FallbackUnknownSaveName;
        }
    }

    /// <summary>
    /// 尝试获取 RimWorld 当前原始存档名。
    /// 这里尽量只做轻量读取，不保证任何时刻都一定非空。
    /// </summary>
    public static string TryGetRawCurrentSaveName()
    {
        try
        {
            if (Current.Game != null && !Current.Game.Info.permadeathMode)
            {
                string name = Current.Game.World?.info?.name;
                if (!name.NullOrEmpty())
                {
                    return name;
                }
            }

            string fallback = Current.Game?.World?.info?.name;
            if (!fallback.NullOrEmpty())
            {
                return fallback;
            }
        }
        catch
        {
        }

        return null;
    }
}