using BepInEx;
using Newtonsoft.Json;

namespace AutogenRundown.DataBlocks.Custom.ExtraObjectiveSetup;

public class LayoutDefinitions
{
    [JsonIgnore]
    public ExtraObjectiveSetupType Type { get; set; }

    [JsonIgnore]
    public string Name { get; set; } = "";

    /// <summary>
    /// Note that this is _always_ the main level layout. Never the extreme/overload layouts.
    /// Presumably this is because these definitions can be applied across multiple level
    /// layouts.
    /// </summary>
    public uint MainLevelLayout { get; set; } = 0u;

    public List<Definition> Definitions { get; set; } = new();

    /// <summary>
    /// Primarily cleans the directories
    /// </summary>
    public static void Setup()
    {
        try
        {
            Directory.Delete(
                Path.Combine(Plugin.CustomPath, "ExtraObjectiveSetup"),
                recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
            Plugin.Logger.LogWarning("LayoutDefinitions.Setup(): Could not delete ExtraObjectiveSetup dir.");
        }
    }

    public void Save()
    {
        var serializer = new JsonSerializer { Formatting = Formatting.Indented };

        var folder = Type switch
        {
            ExtraObjectiveSetupType.ActivateSmallHSU => "ActivateSmallHSU",
            ExtraObjectiveSetupType.EventsOnBossDeath => "EventsOnBossDeath",
            ExtraObjectiveSetupType.EventsOnScoutScream => "EventsOnScoutScream",
            ExtraObjectiveSetupType.ExtraExpeditionSettings => "ExtraExpeditionSettings",
            ExtraObjectiveSetupType.GeneratorCluster => "GeneratorCluster",
            ExtraObjectiveSetupType.IndividualGenerator => "IndividualGenerator",
            ExtraObjectiveSetupType.ObjectiveCounter => "ObjectiveCounter",
            ExtraObjectiveSetupType.ReactorShutdown => "ReactorShutdown",
            ExtraObjectiveSetupType.ReactorStartup => "ReactorStartup",
            ExtraObjectiveSetupType.SecuritySensor => "SecuritySensor",
            ExtraObjectiveSetupType.TerminalPosition => "TerminalPosition",
            ExtraObjectiveSetupType.TerminalUplink => "TerminalUplink"
        };

        var dir = Path.Combine(Plugin.CustomPath, "ExtraObjectiveSetup", folder);
        var path = Path.Combine(dir, $"{MainLevelLayout}_{Name}.json");

        // Ensure the directory exists
        Directory.CreateDirectory(dir);

        using var stream = new StreamWriter(path);
        using var writer = new JsonTextWriter(stream);

        serializer.Serialize(writer, this);
        stream.Flush();
    }
}
