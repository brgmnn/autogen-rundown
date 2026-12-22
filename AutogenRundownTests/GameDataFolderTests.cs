using AutogenRundown;

namespace AutogenRundownTests;

[TestClass]
public class GameDataFolder_Tests
{
    private string root = "";

    [TestInitialize]
    public void Setup()
    {
        root = Path.Combine(Path.GetTempPath(), $"AutogenRundownTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    private string CreateFile(params string[] parts)
    {
        var path = Path.Combine(new[] { root }.Concat(parts).ToArray());

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{}");

        return path;
    }

    #region RemoveLegacyFolders

    [TestMethod]
    public void Test_RemoveLegacyFolders_OnlyRemovesNumericFoldersWithMetadata()
    {
        CreateFile("34873", GameDataFolder.MetadataFile);
        CreateFile("34873", "Custom", "LocalProgressionConfig", "Config.json");
        CreateFile("35000", GameDataFolder.MetadataFile);

        // Another rundown mod's revision folder
        CreateFile("34000", "GameData_RundownDataBlock_bin.json");

        // Non-numeric folders, including our own, are never touched
        CreateFile("the_tavern-AutogenRundown", GameDataFolder.MetadataFile);
        CreateFile("Favorites", "Gear.json");

        var results = GameDataFolder.RemoveLegacyFolders(root);

        CollectionAssert.AreEquivalent(
            new[] { Path.Combine(root, "34873"), Path.Combine(root, "35000") },
            results.Select(result => result.Path).ToList());
        Assert.IsTrue(results.All(result => result.Error is null));

        Assert.IsFalse(Directory.Exists(Path.Combine(root, "34873")));
        Assert.IsFalse(Directory.Exists(Path.Combine(root, "35000")));
        Assert.IsTrue(File.Exists(Path.Combine(root, "34000", "GameData_RundownDataBlock_bin.json")));
        Assert.IsTrue(File.Exists(Path.Combine(root, "the_tavern-AutogenRundown", GameDataFolder.MetadataFile)));
        Assert.IsTrue(File.Exists(Path.Combine(root, "Favorites", "Gear.json")));
    }

    /// <summary>
    /// MTFO may have picked a legacy folder for this launch, and plugins loading after us recreate
    /// its Custom/ folder. It must stay marked so the next launch can delete it.
    /// </summary>
    [TestMethod]
    public void Test_RemoveLegacyFolders_EmptiesFolderMtfoMayUseThenDeletesNextLaunch()
    {
        var legacy = Path.Combine(root, "34873");

        CreateFile("34873", GameDataFolder.MetadataFile);
        CreateFile("34873", "GameData_RundownDataBlock_bin.json");
        CreateFile("34873", "Custom", "ExtraObjectiveSetup", "ReactorStartup", "100_Level.json");

        var first = GameDataFolder.RemoveLegacyFolders(root);

        Assert.AreEqual((legacy, false), (first.Single().Path, first.Single().Deleted));
        CollectionAssert.AreEquivalent(
            new[] { Path.Combine(legacy, GameDataFolder.MetadataFile) },
            Directory.GetFiles(legacy, "*", SearchOption.AllDirectories));
        Assert.AreEqual(0, Directory.GetDirectories(legacy).Length);

        // Another plugin writes its config through MTFO's custom path later in the same launch
        CreateFile("34873", "Custom", "LocalProgressionConfig", "Config.json");

        var second = GameDataFolder.RemoveLegacyFolders(root);

        Assert.AreEqual((legacy, true), (second.Single().Path, second.Single().Deleted));
        Assert.IsFalse(Directory.Exists(legacy));
    }

    [TestMethod]
    public void Test_RemoveLegacyFolders_MissingGameDataFolder()
    {
        var results = GameDataFolder.RemoveLegacyFolders(Path.Combine(root, "missing"));

        Assert.AreEqual(0, results.Count);
    }

    #endregion

    #region Clean

    [TestMethod]
    public void Test_Clean_KeepsShippedFilesAndRemovesGenerated()
    {
        CreateFile(GameDataFolder.MarkerFile);
        CreateFile("Custom", "README.txt");
        CreateFile("GameData_RundownDataBlock_bin.json");
        CreateFile(GameDataFolder.MetadataFile);
        CreateFile("Custom", "ExtraObjectiveSetup", "ReactorStartup", "100_Level.json");

        GameDataFolder.Clean(root);

        CollectionAssert.AreEquivalent(
            new[]
            {
                Path.Combine(root, GameDataFolder.MarkerFile),
                Path.Combine(root, "Custom", "README.txt")
            },
            Directory.GetFiles(root, "*", SearchOption.AllDirectories));
        CollectionAssert.AreEquivalent(
            new[] { Path.Combine(root, "Custom") },
            Directory.GetDirectories(root, "*", SearchOption.AllDirectories));
    }

    [TestMethod]
    public void Test_EnsureMarkers_DoesNotOverwriteShippedFiles()
    {
        var marker = CreateFile(GameDataFolder.MarkerFile);

        GameDataFolder.EnsureMarkers(root);

        Assert.AreEqual("{}", File.ReadAllText(marker));
        Assert.IsTrue(File.Exists(Path.Combine(root, "Custom", "README.txt")));
    }

    #endregion
}
