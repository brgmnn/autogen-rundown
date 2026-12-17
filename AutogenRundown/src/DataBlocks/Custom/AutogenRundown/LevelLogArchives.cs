using AutogenRundown.DataBlocks.Custom.AutogenRundown.LogArchives;
using BepInEx;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AutogenRundown.DataBlocks.Custom.AutogenRundown;

public record LevelLogArchives
{
    private static string Folder => Path.Combine(Plugin.CustomPath, "AutogenRundown", "LogArchives");

    #region Properties
    public string Name { get; set; } = "";

    public uint MainLevelLayout { get; set; } = 0;

    public List<Log> Logs { get; set; } = new();
    #endregion

    /// <summary>
    /// Loads all the level log archives
    /// </summary>
    /// <returns></returns>
    public static List<LevelLogArchives> LoadAll()
    {
        var results = new List<LevelLogArchives>();

        try
        {
            var files = Directory.GetFiles(
                Folder,
                "*.json",
                SearchOption.AllDirectories).ToList();

            files.ForEach(path =>
            {
                var filename = Path.GetFileName(path);
                var data = JObject.Parse(File.ReadAllText(path));
                var levelLogArchives = data.ToObject<LevelLogArchives>();

                Plugin.Logger.LogDebug($"Copied datablock -> {filename}");

                if (levelLogArchives is not null)
                    results.Add(levelLogArchives);
            });
        }
        catch (Exception error)
        {
            Plugin.Logger.LogError($"Unable to load LevelLogArchives files: {error.Message}");
        }

        return results;
    }

    /// <summary>
    /// We always want to save this even if there are zero logs
    /// </summary>
    public void Save()
    {
        var serializer = new JsonSerializer { Formatting = Formatting.Indented };

        var dir = Folder;
        var path = Path.Combine(dir, $"{MainLevelLayout}_{Name.Replace(" ", "_")}.json");

        // Ensure the directory exists
        Directory.CreateDirectory(dir);

        using var stream = new StreamWriter(path);
        using var writer = new JsonTextWriter(stream);

        serializer.Serialize(writer, this);
        stream.Flush();
    }
}
