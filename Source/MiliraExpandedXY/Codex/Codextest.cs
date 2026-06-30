using System.IO;
using System.Linq;
using LudeonTK;
using MiliraExpandedXY.Buildings;
using RimWorld;
using Verse;

namespace MiliraExpandedXY;

public class Codextest
{
    [DebugAction("MEXY", "Open Codex", allowedGameStates = AllowedGameStates.Playing)]
    private static void DebugOpenCodex()
    {
        Find.WindowStack.Add(new Dialog_CodexBrowser());
    }

    [DebugAction("MEXY", "Global codex: 显示保存路径并检查文件", allowedGameStates = AllowedGameStates.Playing)]
    private static void DebugGlobalCodexShowPath()
    {
        string path = GlobalCodexStorage.GetFilePath();
        bool exists = !string.IsNullOrEmpty(path) && File.Exists(path);
        long size = 0;
        if (exists)
        {
            try { size = new FileInfo(path).Length; }
            catch { }
        }

        string baseFolder = GenFilePaths.SaveDataFolderPath ?? "(null)";
    }

    [DebugAction("MEXY", "Global codex: 强制保存", allowedGameStates = AllowedGameStates.Entry)]
    private static void DebugGlobalCodexForceSave()
    {
        GlobalCodexStorage.Save();
    }

    [DebugAction("MEXY", "Global codex: 清除内存缓存（下次打开图鉴会从文件重载）", allowedGameStates = AllowedGameStates.Playing)]
    private static void DebugGlobalCodexResetCache()
    {
        GlobalCodexStorage.ResetCache();
    }

    [DebugAction("MEXY", "Gene filter: dump included/excluded GeneDefs", allowedGameStates = AllowedGameStates.Playing)]
    private static void DebugDumpGeneFilterLists()
    {
        var genes = DefDatabase<GeneDef>
            .AllDefsListForReading.OrderBy(gene => gene?.defName ?? string.Empty)
            .ToList();
        var included = genes.Where(GeneCultivationRecipeGenerator.ShouldIncludeGene).ToList();
        var excluded = genes.Where(gene => !GeneCultivationRecipeGenerator.ShouldIncludeGene(gene)).ToList();

        for (int i = 0; i < included.Count; i++)
        {
            GeneDef gene = included[i];
        }

        for (int i = 0; i < excluded.Count; i++)
        {
            GeneDef gene = excluded[i];
        }
    }

    [DebugAction("MEXY", "Unlock selected animal in codex", allowedGameStates = AllowedGameStates.Playing)]
    private static void DebugUnlockSelectedAnimal()
    {
        Dialog_CodexBrowser dialog = Find.WindowStack.Windows.OfType<Dialog_CodexBrowser>().FirstOrDefault();
        if (dialog == null)
        {
            return;
        }

        CodexEntryRuntime entry = dialog.GetSelectedEntry();
        if (entry == null)
        {
            return;
        }

        if (CodexManager.Instance == null)
        {
            return;
        }

        string biomeDefName = Find.CurrentMap?.Biome?.defName ?? "Unknown";
        bool ok = CodexManager.Instance.NotifyEntryDiscovered(entry.entryId, biomeDefName, entry.sourceDefName);
    }
}
