using System.Reflection;
using System.Runtime.CompilerServices;
using AutogenRundown;
using AutogenRundown.DataBlocks;
using AutogenRundown.DataBlocks.Enums;
using AutogenRundown.DataBlocks.Levels;
using AutogenRundown.DataBlocks.Objectives;
using AutogenRundown.DataBlocks.ZoneData;
using AutogenRundown.DataBlocks.Zones;

namespace AutogenRundownTests.DataBlocks;

[TestClass]
public class LevelLayout_ForwardExtract_Tests
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    /// <summary>
    /// WardenObjective has fields of game types, so loading it needs the interop assemblies,
    /// which the test project doesn't copy. Resolve them from the repository.
    /// </summary>
    [ClassInitialize]
    public static void ResolveInterop(TestContext _)
    {
        var dir = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "AutogenRundown", "interop"));

        AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
        {
            var path = Path.Combine(dir, $"{new AssemblyName(args.Name).Name}.dll");

            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
    }

    private static Level BuildLevel(string tier, Bulkhead bulkheads, BukheadStrategy strategy)
    {
        // Level's constructor touches game interop assemblies that don't exist under
        // `dotnet test`, so only set what the layout code below reads.
        var level = (Level)RuntimeHelpers.GetUninitializedObject(typeof(Level));

        level.Tier = tier;
        level.Complex = Complex.Tech;
        level.Settings = new LevelSettings
        {
            Bulkheads = bulkheads,
            BulkheadStrategy = strategy,
        };
        level.Planner = new LayoutPlanner();
        level.ForwardExtractStartCandidates = new List<(double, ZoneNode)>();

        typeof(Level).GetField("<ObjectiveLayer>k__BackingField", Instance)!.SetValue(
            level,
            new Dictionary<Bulkhead, ObjectiveLayerData>
            {
                { Bulkhead.Main, new ObjectiveLayerData() },
                { Bulkhead.Extreme, new ObjectiveLayerData() },
                { Bulkhead.Overload, new ObjectiveLayerData() },
            });
        typeof(Level).GetField("<Layouts>k__BackingField", Instance)!.SetValue(
            level,
            new Dictionary<Bulkhead, LevelLayout>());

        return level;
    }

    private static LevelLayout BuildLayout(Level level, Bulkhead bulkhead)
    {
        var objective = (WardenObjective)RuntimeHelpers.GetUninitializedObject(typeof(WardenObjective));
        objective.EventsOnGotoWin = new List<WardenObjectiveEvent>();

        var director = new BuildDirector
        {
            Bulkhead = bulkhead,
            Complex = level.Complex,
            Tier = level.Tier,
            Settings = level.Settings,
        };

        return new LevelLayout(level, director, objective, level.Settings, level.Planner);
    }

    private static void Add(Level level, LevelLayout layout, ZoneNode node, ZoneNode? from = null)
    {
        if (from is not null)
            level.Planner.Connect((ZoneNode)from, node);
        else
            level.Planner.Connect(node);

        level.Planner.AddZone(node, new Zone(level, layout));
    }

    /// <summary>
    /// Daily 2026_12_25, B2 "Fallen Dominion": Main | Extreme with Default_NoMainBulkhead and
    /// a GatherSmallItems main. The Main layout leaves exactly one open slot (on the elevator
    /// zone) for the deferred Extreme entrance. The forward extract fell back to that zone,
    /// took the slot, and building Extreme then threw "No valid entrance zone to attach
    /// bulkhead Extreme to".
    /// </summary>
    [TestMethod]
    public void Test_ForwardExtract_DoesNotStarvePendingExtremeEntrance()
    {
        Generator.Seed = "2026_12_25";
        Generator.Reload();

        var level = BuildLevel("B", Bulkhead.Main | Bulkhead.Extreme, BukheadStrategy.Default_NoMainBulkhead);
        var main = BuildLayout(level, Bulkhead.Main);

        var elevator = new ZoneNode(Bulkhead.Main | Bulkhead.StartingArea, 0, "primary", 2);
        var zone1 = new ZoneNode(Bulkhead.Main, 1, "primary", 1);
        var hub = new ZoneNode(Bulkhead.Main, 2, "primary", 3);

        Add(level, main, elevator);
        Add(level, main, zone1, elevator);
        Add(level, main, hub, zone1);

        // Gather item dead ends fill the hub
        for (var i = 3; i <= 5; i++)
            Add(level, main, new ZoneNode(Bulkhead.Main, i, "primary", 0), hub);

        Assert.AreEqual(1, level.Planner.CountOpenSlots(level.Planner.GetOpenZones(Bulkhead.Main, null)));

        // Every forward extract roll must leave the slot alone
        main.BuildLayout_ForwardExtract(main.Objective(), chance: 1.0);

        Assert.AreEqual(1, level.Planner.CountOpenSlots(level.Planner.GetOpenZones(Bulkhead.Main, null)));
        Assert.IsTrue(level.Planner.GetZones(Bulkhead.Main, "forward_extract").Count == 0);

        // The elevator zone keeping the slot is made a hub, as CentralHub_x2 does, so the
        // Extreme layer has room to grow out of it in game
        var elevatorZone = level.Planner.GetZone(elevator)!;
        StringAssert.Contains(elevatorZone.CustomGeomorph, "/");
        Assert.AreEqual(2, level.Planner.GetZoneNode(0).MaxConnections);

        // Building the Extreme layout's first zone now succeeds and attaches to the elevator
        var extreme = BuildLayout(level, Bulkhead.Extreme);
        var getBuildStart = typeof(LevelLayout).GetMethod("StartingArea_GetBuildStart", Instance)!;

        getBuildStart.Invoke(extreme, new object[] { Bulkhead.Extreme });

        var entrance = level.Planner.GetBulkheadFirstZone(Bulkhead.Extreme);

        Assert.IsNotNull(entrance);
        Assert.AreEqual(elevator, level.Planner.GetParent((ZoneNode)entrance));
    }

    /// <summary>
    /// With a spare slot beyond the one the Extreme entrance needs, the forward extract is
    /// still built.
    /// </summary>
    [TestMethod]
    public void Test_ForwardExtract_BuiltWhenSlotsAreSpare()
    {
        Generator.Seed = "2026_12_25";
        Generator.Reload();

        var level = BuildLevel("B", Bulkhead.Main | Bulkhead.Extreme, BukheadStrategy.Default_NoMainBulkhead);
        var main = BuildLayout(level, Bulkhead.Main);

        var elevator = new ZoneNode(Bulkhead.Main | Bulkhead.StartingArea, 0, "primary", 2);
        var zone1 = new ZoneNode(Bulkhead.Main, 1, "primary", 2);

        Add(level, main, elevator);
        Add(level, main, zone1, elevator);

        main.BuildLayout_ForwardExtract(main.Objective(), chance: 1.0);

        Assert.AreEqual(1, level.Planner.GetZones(Bulkhead.Main, "forward_extract").Count);
        Assert.IsTrue(level.Planner.CountOpenSlots(level.Planner.GetOpenZones(Bulkhead.Main, null)) >= 1);
    }
}

internal static class LevelLayoutTestExtensions
{
    public static WardenObjective Objective(this LevelLayout layout)
        => (WardenObjective)typeof(LevelLayout)
            .GetField("objective", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(layout)!;
}
