using AutogenRundown.Components;
using AutogenRundown.Config;
using AutogenRundown.Managers;
using AutogenRundown.Patches;
using AutogenRundown.Patches.TravelScan;
using AutogenRundown.Patches.CustomTerminals;
using AutogenRundown.Patches.ZoneSensors;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using GTFO.API;
using HarmonyLib;

namespace AutogenRundown;

/// <summary>
/// Main plugin class
///
/// Note that we must use a GUID for the plugin that places this plugin before any of the other
/// plugins that depend on the generated JSON files from Autogen. This includes:
///     * com.dak.MTFO
///     * Inas07.ExtraObjectiveSetup
///     * Inas07.EOSExt.Reactor
///
/// For now we just solve this by padding 0's to the front of the guid name. It's not ideal but
/// it works.
///
/// Hard dependencies are loaded before us, along with their own dependencies, so they must not
/// read our generated files in their Load. AmorLib already pulls in MTFO this way (MTFO reads
/// datablocks lazily, which is fine). ZoneScan declares no dependencies and only reads its
/// config on managers setup, after we've generated it.
/// </summary>
[BepInPlugin("000-the_tavern-AutogenRundown", "AutogenRundown", Version)]
[BepInProcess("GTFO.exe")]
[BepInDependency("dev.gtfomodding.gtfo-api")]
[BepInDependency("Amor.AmorLib")]
[BepInDependency("randomguy0753.ZoneScan")]
public class Plugin : BasePlugin
{
    public const string Version = "1.2.1";

    public const string Name = "the_tavern-AutogenRundown";

    public static string GameRevision => CellBuildData.GetRevision().ToString();

    /// <summary>
    /// Folder all generated GameData is written to. Mod managers install the package's GameData/
    /// folder here and delete it on uninstall, see <see cref="GameDataFolder"/>.
    /// </summary>
    public static string GameDataPath => Path.Combine(Paths.BepInExRootPath, "GameData", Name);

    /// <summary>
    /// The Custom/ folder MTFO and other plugins read their custom configs from
    /// </summary>
    public static string CustomPath => Path.Combine(GameDataPath, "Custom");

    public static ManualLogSource Logger { get; private set; } = new("AutogenRundown");

    public override void Load()
    {
        Logger = Log;

        PluginConfig.Setup(Config);

        RemoveLegacyGameData();

        // Generated GameData is no longer stored per revision, so it's only reusable when it was
        // generated for the current revision
        var metadata = PluginConfig.RegenerateOnStartup ? null : DataBlocks.RundownMetadata.Load();
        var regenerate = metadata is null || metadata.GameRevision != GameRevision;

        if (!PluginConfig.RegenerateOnStartup && regenerate)
            Logger.LogInfo(
                $"Regenerating rundowns: no generated GameData found for game revision {GameRevision}");

        if (regenerate)
        {
            Peers.Init();
            RundownFactory.Build(
                dailySeed: PluginConfig.DailySeed,
                weeklySeed: PluginConfig.WeeklySeed,
                monthlySeed: PluginConfig.MonthlySeed,
                seasonalSeed: PluginConfig.SeasonalSeed,
                unlockAll: PluginConfig.UnlockAllLevels);
        }
        else
        {
            foreach (var entry in metadata!.Rundowns)
            {
                DataBlocks.Bins.Rundowns.AddBlock(new DataBlocks.Rundown
                {
                    PersistentId = entry.PersistentId,
                    Title = entry.Title
                });
            }
            Generator.WeekNumber = metadata.WeekNumber;
            Generator.InputDailySeed = metadata.InputDailySeed;
            Generator.InputWeeklySeed = metadata.InputWeeklySeed;
            Generator.InputMonthlySeed = metadata.InputMonthlySeed;
            Generator.SeasonalSeason = metadata.SeasonalSeason;
            Generator.SeasonalYear = metadata.SeasonalYear;
        }

        PlayFabManager.add_OnTitleDataUpdated((Action)RundownNames.OnTitleDataUpdated);

        EventManager.Setup();
        PatchManager.Setup();

        GameDataAPI.OnGameDataInitialized += Patch_CentralGeneratorCluster.Setup;
        GameDataAPI.OnGameDataInitialized += LogArchivistManager.Setup;
        GameDataAPI.OnGameDataInitialized += BuildFailureManager.Setup;
        GameDataAPI.OnGameDataInitialized += ZoneSensorManager.Setup;
        GameDataAPI.OnGameDataInitialized += TravelScanRegistry.Setup;
        GameDataAPI.OnGameDataInitialized += CustomTerminalSpawnManager.Setup;
        GameDataAPI.OnGameDataInitialized += Patch_ForceMinAreaCount.Setup;

        // LevelAPI.OnLevelCleanup += SignBorderManager.Clear;
        // LevelAPI.OnEnterLevel += () =>
        // {
        //     SignBorderManager.SetBorderColor(0, new Color { r = 1.0f, b = 0.0f, g = 0.0f });
        // };

        AssetAPI.OnAssetBundlesLoaded += ExpeditionSuccessPage_ArchivistIcon.OnAssetBundlesLoaded;
        AssetAPI.OnAssetBundlesLoaded += RundownTierMarkerArchivist.OnAssetBundlesLoaded;
        AssetAPI.OnAssetBundlesLoaded += ZoneSensorAssets.Init;

        // Apply patches
        var harmony = new Harmony("the_tavern-AutogenRundown");
        harmony.PatchAll();

        // Native detour for methods that crash HarmonyX's DMD codegen
        Patch_LG_NodeTools.Setup();
    }

    /// <summary>
    /// Earlier versions wrote GameData to BepInEx/GameData/{revision}/. MTFO picks that folder
    /// over ours as it sorts first, and it would outlive the mod being uninstalled, so remove it.
    ///
    /// MTFO has already chosen its GameData folder by the time we load, so if a legacy folder was
    /// removed MTFO falls back to vanilla data for this launch.
    /// </summary>
    private static void RemoveLegacyGameData()
    {
        foreach (var (path, deleted, error) in GameDataFolder.RemoveLegacyFolders(
                     Path.Combine(Paths.BepInExRootPath, "GameData")))
        {
            if (error is not null)
                Logger.LogError($"Failed to remove legacy GameData folder {path}: {error.Message}");
            else if (deleted)
                Logger.LogInfo($"Removed legacy GameData folder: {path}");
            else
                Logger.LogWarning(
                    $"Emptied legacy GameData folder: {path}, it will be removed on the next launch. " +
                    "Restart the game if the rundowns are missing.");
        }
    }
}
