using BepInEx;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AutogenRundown.DataBlocks.Custom.ItemSpawnFix;

public class ItemSpawns
{
    public static void Save()
    {
        var dir = Path.Combine(Plugin.CustomPath, "ItemSpawnFix");

        var serializer = new JsonSerializer { Formatting = Formatting.Indented };

        var path = Path.Combine(dir, "ItemSpawnFix.json");

        // Ensure the directory exists
        Directory.CreateDirectory(dir);

        using var stream = new StreamWriter(path);
        using var writer = new JsonTextWriter(stream);

        serializer.Serialize(writer, new JArray
        {
            new JObject
            {
                ["RundownID"] = 0,
                ["Levels"] = new JArray { "A", "B", "C", "D", "E" },
                ["RaiseObjectSpawnPriority"] = true,
                ["AllowRedistributeObjects"] = false
            }
        });
        stream.Flush();
    }
}
