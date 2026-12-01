using AutogenRundown.Config;
using AutogenRundown.DataBlocks;
using AutogenRundown.DataBlocks.Custom.ExtraEnemyCustomization;
using AutogenRundown.DataBlocks.Custom.ExtraObjectiveSetup;
using AutogenRundown.DataBlocks.Custom.ItemSpawnFix;
using AutogenRundown.DataBlocks.Custom.ZoneScan;
using AutogenRundown.DataBlocks.Enums;
using AutogenRundown.DataBlocks.Levels;
using AutogenRundown.DataBlocks.Objectives;
using AutogenRundown.GeneratorData;
using BepInEx;

namespace AutogenRundown;

public static class RundownFactory
{
    private static string seasonalPrefix = "<color=#ff3311>S</color><space=0.3em>";
    private static string monthlyPrefix = "<color=#58fcee>M</color><space=0.3em>";
    private static string weeklyPrefix = "<color=green>W</color><space=0.3em>";
    private static string dailyPrefix = "<color=orange>D</color><space=0.3em>";

    private static string soloPrefix = "<color=#0080ff>O</color><space=0.3em>";
    private static string duoPrefix = "<color=#ff007f>T</color><space=0.3em>";

    private static string DescriptionHeader(WardenObjectiveType objectiveType)
    {
        const string prefix = "<color=#444444>Objective Dispatch:</color> ";

        return objectiveType switch
        {
            WardenObjectiveType.HsuFindSample => prefix + "<color=orange>HSU Extraction</color>\n",
            WardenObjectiveType.ReactorStartup => prefix + "<color=orange>Reactor Startup</color>\n",
            WardenObjectiveType.ReactorShutdown => prefix + "<color=orange>Reactor Shutdown</color>\n",
            WardenObjectiveType.GatherSmallItems => prefix + "<color=orange>Gather Items</color>\n",
            WardenObjectiveType.ClearPath => prefix + "<color=orange>Sector Survey</color>\n",
            WardenObjectiveType.SpecialTerminalCommand => prefix + "<color=orange>Manual Terminal Override</color>\n",
            WardenObjectiveType.RetrieveBigItems => prefix + "<color=orange>Package Extraction</color>\n",
            WardenObjectiveType.PowerCellDistribution => prefix + "<color=orange>Power Cell Distribution</color>\n",
            WardenObjectiveType.TerminalUplink => prefix + "<color=orange>Network Uplink</color>\n",
            WardenObjectiveType.CentralGeneratorCluster => prefix + "<color=orange>Generator Cluster</color>\n",
            WardenObjectiveType.HsuActivateSmall => prefix + "<color=orange>Activate Item</color>\n",
            WardenObjectiveType.Survival => prefix + "<color=orange>Diversion Protocol</color>\n",
            WardenObjectiveType.GatherTerminal => prefix + "<color=orange>Extract Terminal Keys</color>\n",
            WardenObjectiveType.CorruptedTerminalUplink => prefix + "<color=orange>Dual Network Uplink</color>\n",
            WardenObjectiveType.TimedTerminalSequence => prefix + "<color=orange>Timed Sequence</color>\n",

            WardenObjectiveType.ReachKdsDeep => prefix + "<color=orange>Enter KDS Deep</color>\n",

            _ => ""
        };
    }

    /// <summary>
    /// Ensures we get a clean GameData folder on every launch
    /// </summary>
    /// <exception cref="DirectoryNotFoundException"></exception>
    private static void CleanFolders()
    {
        var gameData = Path.Combine(Paths.BepInExRootPath, "GameData");

        try
        {
            if (!Directory.Exists(gameData))
                throw new DirectoryNotFoundException($"Game data folder not found: {gameData}");

            var directories = Directory.GetDirectories(gameData);

            foreach (var dirPath in directories)
            {
                var folderName = Path.GetFileName(dirPath);

                if (!int.TryParse(folderName, out var folderNumber))
                    continue;

                Plugin.Logger.LogInfo($"Cleaning GameData: {folderNumber}");
                Directory.Delete(dirPath, recursive: true);
            }

            Plugin.Logger.LogInfo("Deletion complete.");
        }
        catch (UnauthorizedAccessException ex)
        {
            Plugin.Logger.LogInfo($"Access denied: {ex.Message}");
        }
        catch (DirectoryNotFoundException ex)
        {
            Plugin.Logger.LogInfo($"Directory not found: {ex.Message}");
        }
        catch (IOException ex)
        {
            Plugin.Logger.LogInfo($"IO error: {ex.Message}");
        }
        catch (Exception ex)
        {
            Plugin.Logger.LogInfo($"Error: {ex.Message}");
        }
    }

    /// <summary>
    /// Generates a rundown
    /// </summary>
    /// <param name="newRundown"></param>
    /// <param name="withFixed"></param>
    /// <param name="withUnlocks"></param>
    /// <param name="withLogs"></param>
    /// <param name="prefix"></param>
    /// <param name="overrides"></param>
    /// <returns></returns>
    public static Rundown BuildRundown(
        Rundown newRundown,
        bool withFixed = true,
        bool withUnlocks = true,
        bool withLogs = true,
        string? prefix = null,
        RundownGenerationOverrides? overrides = null)
    {
        var rundown = Rundown.Build(newRundown);
        var levelNames = Words.NewLevelNamesPack();

        prefix ??= "";

        #region Cross-level settings

        // Define a rundown global pool of objectives for the main objective.
        // This is to help us high rolling one particular objective over
        // another. So we avoid having a rundown with only ReactorStartup
        //
        // For Daily/Weekly there's really only max 14 levels that can be rolled
        var mainObjectivesPool = new List<(double, int, WardenObjectiveType)>
        {
            (1.0, 2, WardenObjectiveType.HsuFindSample),
            (1.0, 2, WardenObjectiveType.ReactorStartup),
            (1.0, 1, WardenObjectiveType.ReactorShutdown),
            (1.0, 1, WardenObjectiveType.GatherSmallItems),
            (1.0, 1, WardenObjectiveType.ClearPath),
            (1.0, 1, WardenObjectiveType.SpecialTerminalCommand),
            (1.0, 2, WardenObjectiveType.RetrieveBigItems),
            (1.0, 1, WardenObjectiveType.PowerCellDistribution),
            (1.0, 2, WardenObjectiveType.TerminalUplink),
            (1.0, 1, WardenObjectiveType.CentralGeneratorCluster),
            (1.0, 2, WardenObjectiveType.HsuActivateSmall),
            (1.0, 2, WardenObjectiveType.Survival),
            (1.0, 1, WardenObjectiveType.GatherTerminal),
            (0.8, 1, WardenObjectiveType.CorruptedTerminalUplink),
            (0.6, 1, WardenObjectiveType.TimedTerminalSequence),
        };
        var complexPool = new List<(double, int, Complex)>
        {
            (1.0, 6, Complex.Mining),
            (1.0, 6, Complex.Tech),
            (1.0, 6, Complex.Service)
        };

        var forceComplex = overrides?.ForceComplexValue;
        var preferredSubComplex = overrides is { PreferGardens: true }
            ? (SubComplex?)SubComplex.Gardens
            : null;

        #endregion

        #region A-Tier Levels
        for (int i = 0; i < rundown.TierA_Count; i++)
        {
            var buildSeed = 1;

            if (rundown.BuildSeedPool.Count > 0)
            {
                buildSeed = rundown.BuildSeedPool[0];
                rundown.BuildSeedPool.RemoveAt(0);

                Generator.AdvanceSequence(buildSeed);
            }

            var complex = forceComplex ?? Generator.DrawSelect(complexPool);
            var objective = Generator.DrawSelect(mainObjectivesPool);
            var director = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "A",
                Objective = objective,
            };

            var level = Level.Build(
                new Level("A")
                {
                    Prefix = $"{prefix}A",
                    Name = Generator.Draw(levelNames)!,
                    Index = i + 1,
                    Complex = complex,
                    MainDirector = director,
                    BuildSeed = buildSeed,
                    PreferredSubComplex = preferredSubComplex
                });

            rundown.AddLevel(level);
        }

        #region Geomorph Debugging test level
        #if DEBUG
        #if true
        if (withFixed)
        {
            var settings = new LevelSettings("A");

            var testLevel = Level.Debug_BuildGeoTest(
                "Assets/Custom Geo's/Floodways_HUB/Floodways_hub.prefab",
                new Level("A")
                {
                    Tier = "A",
                    Name = "Debug Test",
                    Complex = Complex.Service,
                    Settings = settings,
                    Index = rundown.TierA_Count + 1,
                    // Accessibility = Accessibility.BlockedAndScrambled,
                    IsTest = true
                }, 4);

            rundown.AddLevel(testLevel);
        }
        #endif
        #endif
        #endregion
        #endregion

        // AlphaTerminalCommand's PreBuild swaps Service levels to Mining/Tech (no Service
        // portal geo), which would break a forced-Service rundown.
        if (forceComplex is not Complex.Service)
            mainObjectivesPool.Add((2.0, 1, WardenObjectiveType.AlphaTerminalCommand));

        #region B-Tier Levels
        for (int i = 0; i < rundown.TierB_Count; i++)
        {
            var buildSeed = 1;

            if (rundown.BuildSeedPool.Count > 0)
            {
                buildSeed = rundown.BuildSeedPool[0];
                rundown.BuildSeedPool.RemoveAt(0);

                Generator.AdvanceSequence(buildSeed);
            }

            var complex = forceComplex ?? Generator.DrawSelect(complexPool);
            var objective = Generator.DrawSelect(mainObjectivesPool);
            var director = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "B",
                Objective = objective,
            };

            var level = Level.Build(
                new Level("B")
                {
                    Prefix = $"{prefix}B",
                    Name = Generator.Draw(levelNames)!,
                    Index = i + 1,
                    Complex = complex,
                    MainDirector = director,
                    BuildSeed = buildSeed,
                    PreferredSubComplex = preferredSubComplex
                });

            rundown.AddLevel(level);
        }
        #endregion

        if (forceComplex is not Complex.Service)
            mainObjectivesPool.Add((1.0, 1, WardenObjectiveType.AlphaTerminalCommand));
        mainObjectivesPool.Add((2.0, 1, WardenObjectiveType.Cryptomnesia));

        #region C-Tier Levels
        for (int i = 0; i < rundown.TierC_Count; i++)
        {
            var buildSeed = 1;

            if (rundown.BuildSeedPool.Count > 0)
            {
                buildSeed = rundown.BuildSeedPool[0];
                rundown.BuildSeedPool.RemoveAt(0);

                Generator.AdvanceSequence(buildSeed);
            }

            var complex = forceComplex ?? Generator.DrawSelect(complexPool);
            var objective = Generator.DrawSelect(mainObjectivesPool);
            var director = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "C",
                Objective = objective,
            };

            var level = Level.Build(
                new Level("C")
                {
                    Prefix = $"{prefix}C",
                    Name = Generator.Draw(levelNames)!,
                    Index = i + 1,
                    Complex = complex,
                    MainDirector = director,
                    BuildSeed = buildSeed,
                    PreferredSubComplex = preferredSubComplex
                });

            rundown.AddLevel(level);
        }

        #region Test C Levels
        #if false
        if (withFixed || true)
        {
            const string tier = "C";
            const string title = "Valiant";
            const Complex complex = Complex.Mining;

            var mainDirector = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Complexity = Complexity.Low,
                Tier = tier,
                Objective = WardenObjectiveType.ReachKdsDeep
            };
            mainDirector.GenPoints();

            var secondDirector = new BuildDirector
            {
                Bulkhead = Bulkhead.Extreme,
                Complex = complex,
                Complexity = Complexity.Low,
                Tier = tier,
                Objective = WardenObjectiveType.GatherTerminal,
            };
            secondDirector.GenPoints();

            var thirdDirector = new BuildDirector
            {
                Bulkhead = Bulkhead.Overload,
                Complex = complex,
                Complexity = Complexity.Low,
                Tier = tier,
                Objective = WardenObjectiveType.SpecialTerminalCommand
            };
            thirdDirector.GenPoints();

            var testLevel = Level.Build(
                new Level(tier)
                {
                    Tier = tier,
                    Name = title,
                    Prefix = "<color=orange>K</color><color=#444444>:</color>C",
                    Complex = complex,
                    MainDirector = mainDirector,
                    SecondaryDirector = secondDirector,
                    // OverloadDirector = thirdDirector,
                    Settings = new LevelSettings(tier)
                    {
                        // Bulkheads = Bulkhead.Main
                        // Bulkheads = Bulkhead.Main | Bulkhead.Extreme
                        Bulkheads = Bulkhead.Main | Bulkhead.Overload
                        // Bulkheads = Bulkhead.Main | Bulkhead.Extreme | Bulkhead.Overload
                    },
                    Index = rundown.TierC_Count + 1,
                    IsTest = true
                });
            rundown.AddLevel(testLevel);
        }
        #endif
        #endregion
        #endregion

        // ReachKdsDeep hard-forces Mining geomorphs, so keep it out of any non-Mining
        // forced-complex rundown.
        if (forceComplex is null or Complex.Mining)
            mainObjectivesPool.Add((1.2, 1, WardenObjectiveType.ReachKdsDeep));

        #region D-Tier Levels
        // D levels
        for (int i = 1; i < rundown.TierD_Count + 1; i++)
        {
            var buildSeed = 1;

            if (rundown.BuildSeedPool.Count > 0)
            {
                buildSeed = rundown.BuildSeedPool[0];
                rundown.BuildSeedPool.RemoveAt(0);

                Generator.AdvanceSequence(buildSeed);
            }

            var complex = forceComplex ?? Generator.DrawSelect(complexPool);
            var objective = Generator.DrawSelect(mainObjectivesPool);
            var director = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "D",
                Objective = objective,
            };

            var level = Level.Build(
                new Level("D")
                {
                    Prefix = $"{prefix}D",
                    Name = Generator.Draw(levelNames)!,
                    Index = i + 1,
                    Complex = complex,
                    MainDirector = director,
                    BuildSeed = buildSeed,
                    PreferredSubComplex = preferredSubComplex
                });

            rundown.AddLevel(level);
        }
        #endregion

        #region E-Tier Levels
        // E levels
        for (int i = 0; i < rundown.TierE_Count; i++)
        {
            var buildSeed = 1;

            if (rundown.BuildSeedPool.Count > 0)
            {
                buildSeed = rundown.BuildSeedPool[0];
                rundown.BuildSeedPool.RemoveAt(0);

                Generator.AdvanceSequence(buildSeed);
            }

            var complex = forceComplex ?? Generator.DrawSelect(complexPool);

            // The level is constructed before the objective draw so the rolled signature
            // can filter the objective pool.
            var level = new Level("E")
            {
                Prefix = $"{prefix}E",
                Name = Generator.Draw(levelNames)!,
                Index = i + 1,
                Complex = complex,
                BuildSeed = buildSeed,
                PreferredSubComplex = preferredSubComplex
            };

            // CyclingFog owns whole-level fog; CentralGeneratorCluster's generator fog
            // steps would fight it, so keep it out of the draw for cycling fog levels.
            var objective = Generator.DrawSelect(
                mainObjectivesPool,
                o => level.Settings.Signature == LevelSignature.CyclingFog
                     && o == WardenObjectiveType.CentralGeneratorCluster);

            level.MainDirector = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "E",
                Objective = objective,
            };

            rundown.AddLevel(Level.Build(level));
        }
        #endregion

        if (withLogs)
            rundown.DistributeDLockLogs();

        // Return without unlocks if we don't want them
        if (!withUnlocks)
            return rundown;

        // Add progression requirements if unlocks are needed
        rundown.UseTierUnlockRequirements = true;

        rundown.ReqToReachTierB.MainSectors = Math.Max(1, rundown.TierA.Count - 1);
        rundown.ReqToReachTierC.MainSectors = Math.Max(0, rundown.ReqToReachTierB.MainSectors + rundown.TierB.Count - 1);
        rundown.ReqToReachTierD.MainSectors = Math.Max(0, rundown.ReqToReachTierC.MainSectors + rundown.TierC.Count - 1);
        rundown.ReqToReachTierE.MainSectors = Math.Max(0, rundown.ReqToReachTierD.MainSectors + rundown.TierD.Count - 1);

        return rundown;
    }

    /// <summary>
    /// Dedicated method for building the monthly rundown
    /// </summary>
    /// <param name="rundown"></param>
    /// <returns></returns>
    public static Rundown BuildSeasonalRundown(Rundown newRundown, bool withUnlocks)
    {
        var rundown = Rundown.Build(newRundown);
        var levelNames = Words.NewLevelNamesPack();
        var prefix = seasonalPrefix;

        //
        // Use the seed pool to re-roll levels. Start by setting these at 1 and incrementing each time
        // there's a level lockup
        //
        // TODO: how would we cover this on longer time scales
        //
        var buildPools = new Dictionary<string, List<List<int>>>
        {
            {
                "FALL_2025", new List<List<int>>
                {
                    new() { 1, 1, 1, 1, 1 },
                    new() { 1, 1, 1, 1, 1, 1 },
                    new() { 2, 1, 1, 1, 1, 1 },
                    new() { 1, 1, 1, 1, 1, 1 },
                    new() { 2, 3, 2, 1 }
                }
            },
            {
                "WINTER_2025", new List<List<int>>
                {
                    new() { 1, 1, 1, 1 },
                    new() { 1, 1, 1, 2, 1, 1 },
                    new() { 1, 2, 1, 2, 1, 1, 1 },
                    new() { 2, 3, 2, 1, 2, 1 },
                    new() { 1, 3, 2, 1, 4 }
                }
            },
            {
                "SPRING_2026", new List<List<int>>
                {
                    new() { 1,  1, 1, 2, 1 },
                    new() { 4,  1, 1, 3, 1, 3 },
                    new() { 4,  5, 3, 1, 5, 4 },
                    new() { 2,  1, 7, 3, 3, 4 },
                    new() { 4, 10, 3, 1, 5 }
                }
            },
            {
                "SUMMER_2026", new List<List<int>>
                {
                    new() { 1, 2, 1, 1 },       // done
                    new() { 1, 1, 1, 2, 1, 1 }, // done
                    new() { 1, 2, 1, 1, 2, 2 }, // done
                    new() { 3, 1, 1, 1, 3, 1 }, // done
                    new() { 3, 2, 1, 1, 5 }     // done
                }
            },
            {
                "FALL_2026", new List<List<int>>
                {
                    new() { 1, 1, 1, 1, 1 },
                    new() { 1, 1, 1, 1, 1 },
                    new() { 1, 1, 1, 1, 1, 1 },
                    new() { 2, 1, 1, 1, 2, 4, 3 },
                    new() { 1, 1, 2, 2, 1 }
                }
            },
            {
                "WINTER_2026", new List<List<int>>
                {
                    new() { 1, 1, 1, 1 },           // done
                    new() { 1, 1, 1, 1, 1, 1 },     // done
                    new() { 2, 1, 1, 1, 1, 1 },     // done
                    new() { 1, 1, 2, 1, 1, 1 },     // done
                    new() { 2, 1, 1, 2, 1 }         // done
                }
            },
        };

        #region Cross-level specific setup

        buildPools.TryGetValue(Generator.Seed, out var buildSeeds);

        // Set a default list of build seeds for months we don't roll
        if (buildSeeds is null)
            buildSeeds = new List<List<int>>
            {
                /* Tier A */ new() { 1, 1, 1, 1, 1 },
                /* Tier B */ new() { 1, 1, 1, 1, 1, 1 },
                /* Tier C */ new() { 1, 1, 1, 1, 1, 1 },
                /* Tier D */ new() { 1, 1, 1, 1, 1, 1 },
                /* Tier E */ new() { 1, 1, 1, 1, 1 }
            };

        // Define a rundown global pool of objectives for the main objective.
        // This is to help us high rolling one particular objective over
        // another. So we avoid having a rundown with only ReactorStartup
        var mainObjectivesPool = new List<(double, int, WardenObjectiveType)>
        {
            (1.0, 3, WardenObjectiveType.HsuFindSample),
            (1.0, 3, WardenObjectiveType.ReactorStartup),
            (1.0, 3, WardenObjectiveType.ReactorShutdown),
            (1.0, 2, WardenObjectiveType.GatherSmallItems),
            (1.0, 2, WardenObjectiveType.ClearPath),
            (1.0, 1, WardenObjectiveType.SpecialTerminalCommand),
            (1.0, 2, WardenObjectiveType.RetrieveBigItems),
            (1.0, 2, WardenObjectiveType.PowerCellDistribution),
            (1.0, 3, WardenObjectiveType.TerminalUplink),
            (1.0, 3, WardenObjectiveType.CentralGeneratorCluster),
            (1.0, 3, WardenObjectiveType.HsuActivateSmall),
            (1.0, 3, WardenObjectiveType.Survival),
            (1.0, 2, WardenObjectiveType.GatherTerminal),
            (1.0, 2, WardenObjectiveType.CorruptedTerminalUplink),
            (1.0, 2, WardenObjectiveType.TimedTerminalSequence),
        };
        var complexPool = new List<(double, int, Complex)>
        {
            (1.0, 14, Complex.Mining),
            (1.0, 14, Complex.Tech),
            (1.0, 12, Complex.Service)
        };
        var bulkheadChances = new List<(double, Bulkhead)>
        {
            (0.20, Bulkhead.Main),
            (0.30, Bulkhead.Main | Bulkhead.Extreme),
            (0.25, Bulkhead.Main | Bulkhead.Overload),
            (0.25, Bulkhead.Main | Bulkhead.Extreme | Bulkhead.Overload)
        };

        rundown.TierA_Count = buildSeeds[0].Count;
        rundown.TierB_Count = buildSeeds[1].Count;
        rundown.TierC_Count = buildSeeds[2].Count;
        rundown.TierD_Count = buildSeeds[3].Count;
        rundown.TierE_Count = buildSeeds[4].Count;

        #endregion

        // --- A-Tier Levels ---
        for (var i = 0; i < rundown.TierA_Count; i++)
        {
            var buildSeed = buildSeeds[0][i];
            Generator.AdvanceSequence(buildSeed);

            var complex = Generator.DrawSelect(complexPool);
            var objective = Generator.DrawSelect(mainObjectivesPool);
            var director = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "A",
                Objective = objective,
            };

            var level = Level.Build(
                new Level("A")
                {
                    Prefix = $"{prefix}A",
                    Name = Generator.Draw(levelNames)!,
                    Index = i + 1,
                    Complex = complex,
                    MainDirector = director,
                    BuildSeed = buildSeed,
                    BulkheadChanceTable = bulkheadChances
                });

            rundown.AddLevel(level);
        }

        mainObjectivesPool.Add((4.0, 1, WardenObjectiveType.AlphaTerminalCommand));

        // --- B-Tier Levels ---
        for (var i = 0; i < rundown.TierB_Count; i++)
        {
            var buildSeed = buildSeeds[1][i];
            Generator.AdvanceSequence(buildSeed);

            var complex = Generator.DrawSelect(complexPool);
            var objective = Generator.DrawSelect(mainObjectivesPool);
            var director = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "B",
                Objective = objective,
            };

            var level = Level.Build(
                new Level("B")
                {
                    Prefix = $"{prefix}B",
                    Name = Generator.Draw(levelNames)!,
                    Index = i + 1,
                    Complex = complex,
                    MainDirector = director,
                    BuildSeed = buildSeed,
                    BulkheadChanceTable = bulkheadChances
                });

            rundown.AddLevel(level);
        }

        mainObjectivesPool.Add((4.0, 1, WardenObjectiveType.Cryptomnesia));
        mainObjectivesPool.Add((4.0, 1, WardenObjectiveType.AlphaTerminalCommand));

        // --- C-Tier Levels ---
        for (var i = 0; i < rundown.TierC_Count; i++)
        {
            var buildSeed = buildSeeds[2][i];
            Generator.AdvanceSequence(buildSeed);

            var complex = Generator.DrawSelect(complexPool);
            var objective = Generator.DrawSelect(mainObjectivesPool);
            var director = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "C",
                Objective = objective,
            };

            var level = Level.Build(
                new Level("C")
                {
                    Prefix = $"{prefix}C",
                    Name = Generator.Draw(levelNames)!,
                    Index = i + 1,
                    Complex = complex,
                    MainDirector = director,
                    BuildSeed = buildSeed,
                    BulkheadChanceTable = bulkheadChances
                });

            rundown.AddLevel(level);
        }

        mainObjectivesPool.Add((4.0, 1, WardenObjectiveType.AlphaTerminalCommand));
        mainObjectivesPool.Add((4.0, 1, WardenObjectiveType.Cryptomnesia));
        mainObjectivesPool.Add((1.2, 1, WardenObjectiveType.ReachKdsDeep));

        // --- D-Tier Levels ---
        for (var i = 0; i < rundown.TierD_Count; i++)
        {
            var buildSeed = buildSeeds[3][i];
            Generator.AdvanceSequence(buildSeed);

            var complex = Generator.DrawSelect(complexPool);
            var objective = Generator.DrawSelect(mainObjectivesPool);

            // TODO: we want a better solution than this
            if (objective == WardenObjectiveType.ReachKdsDeep)
                complex = Complex.Mining;

            var director = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "D",
                Objective = objective,
            };

            var level = Level.Build(
                new Level("D")
                {
                    Prefix = $"{prefix}D",
                    Name = Generator.Draw(levelNames)!,
                    Index = i + 1,
                    Complex = complex,
                    MainDirector = director,
                    BuildSeed = buildSeed,
                    BulkheadChanceTable = bulkheadChances
                });

            rundown.AddLevel(level);
        }

        // --- E-Tier Levels ---
        for (var i = 0; i < rundown.TierE_Count; i++)
        {
            var buildSeed = buildSeeds[4][i];
            Generator.AdvanceSequence(buildSeed);

            var complex = Generator.DrawSelect(complexPool);

            // The level is constructed before the objective draw so the rolled signature
            // can filter the objective pool.
            var level = new Level("E")
            {
                Prefix = $"{prefix}E",
                Name = Generator.Draw(levelNames)!,
                Index = i + 1,
                Complex = complex,
                BuildSeed = buildSeed,
                BulkheadChanceTable = bulkheadChances
            };

            // CyclingFog owns whole-level fog; CentralGeneratorCluster's generator fog
            // steps would fight it, so keep it out of the draw for cycling fog levels.
            var objective = Generator.DrawSelect(
                mainObjectivesPool,
                o => level.Settings.Signature == LevelSignature.CyclingFog
                     && o == WardenObjectiveType.CentralGeneratorCluster);

            if (objective == WardenObjectiveType.ReachKdsDeep)
            {
                complex = Complex.Mining;
                level.Complex = complex;
            }

            level.MainDirector = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "E",
                Objective = objective,
            };

            rundown.AddLevel(Level.Build(level));
        }

        if (withUnlocks)
        {
            // Add progression requirements if unlocks are needed
            rundown.UseTierUnlockRequirements = true;

            rundown.ReqToReachTierB.MainSectors = Math.Max(1, rundown.TierA.Count - 3);
            rundown.ReqToReachTierC.MainSectors = Math.Max(0, rundown.ReqToReachTierB.MainSectors + rundown.TierB.Count - 3);
            rundown.ReqToReachTierD.MainSectors = Math.Max(0, rundown.ReqToReachTierC.MainSectors + rundown.TierC.Count - 3);
            rundown.ReqToReachTierE.MainSectors = Math.Max(0, rundown.ReqToReachTierD.MainSectors + rundown.TierD.Count - 3);
        }

        rundown.VisualsETier = Color.MenuVisuals_SeasonalE;

        rundown.DistributeDLockLogs();

        return rundown;
    }


    /// <summary>
    /// Dedicated method for building the monthly rundown
    /// </summary>
    /// <param name="rundown"></param>
    /// <returns></returns>
    public static Rundown BuildMonthlyRundown(Rundown newRundown, bool withUnlocks)
    {
        var rundown = Rundown.Build(newRundown);
        var levelNames = Words.NewLevelNamesPack();
        var prefix = monthlyPrefix;

        //
        // Use the seed pool to re-roll levels. Start by setting these at 1 and incrementing each time
        // there's a level lockup
        //
        // TODO: how would we cover this on longer time scales
        //
        var buildPools = new Dictionary<string, List<List<int>>>
        {
            {
                "2025_08", new List<List<int>>
                {
                    new() { 2, 1 },
                    new() { 1, 1 },
                    new() { 1, 1, 1, 1 },
                    new() { 1, 1, 1, 1 },
                    new() { 1, 2, 1 }
                }
            },
            {
                "2025_09", new List<List<int>>
                {
                    new() { 1, 1, 1 },
                    new() { 1, 1 },
                    new() { 1, 1, 1, 1 },
                    new() { 3, 1, 1, 1 },
                    new() { 1, 1 }
                }
            },
            {
                "2025_10", new List<List<int>>
                {
                    new() { 1, 1 },
                    new() { 1, 1, 2, 2 },
                    new() { 2, 1, 1, 1 },
                    new() { 3, 4, 1 },
                    new() { 1 }
                }
            },
            {
                "2025_11", new List<List<int>>
                {
                    new() { 1, 1, 1 },
                    new() { 2, 1, 1 },
                    new() { 1, 2, 2, 1 },
                    new() { 1, 1, 1 },
                    new() { 1, 1 }
                }
            },
            {
                "2025_12", new List<List<int>>
                {
                    new() { 1, 1, 1 },
                    new() { 2, 1, 1, 1 },
                    new() { 3, 1, 1, 1 },
                    new() { 2, 1, 2 },
                    new() { 1, 1 }
                }
            },
            {
                "2026_01", new List<List<int>>
                {
                    new() { 1, 2, 1 },
                    new() { 1, 1, 2, 1 },
                    new() { 2, 1, 3, 1 },
                    new() { 2, 1 },
                    new() { 5, 1, 1 }
                }
            },
            {
                "2026_02", new List<List<int>>
                {
                    new() { 1, 1 },
                    new() { 1, 2, 1 },
                    new() { 1, 1, 4, 1 },
                    new() { 1, 3, 1 },
                    new() { 1, 1 }
                }
            },
            {
                "2026_03", new List<List<int>>
                {
                    new() { 1, 1 },
                    new() { 1, 1, 1 },
                    new() { 3, 3, 1, 1 },
                    new() { 3, 5, 5, 1 },
                    new() { 3, 1 }
                }
            },
            {
                "2026_04", new List<List<int>>
                {
                    new() { 1, 1, 2 },
                    new() { 2, 1 },
                    new() { 1, 1, 1, 1 },
                    new() { 4, 1, 2, 1 },
                    new() { 1, 3, 1 }
                }
            },
            {
                "2026_05", new List<List<int>>
                {
                    new() { 1 },
                    new() { 1, 1, 2, 2 },
                    new() { 4, 1, 1 },
                    new() { 1, 2, 6, 2 },
                    new() { 1, 3, 3 }
                }
            },
            {
                "2026_06", new List<List<int>>
                {
                    new() { 1, 1 },
                    new() { 1, 1, 1, 1 },
                    new() { 1, 1, 1, 1 },
                    new() { 1, 5, 1 },
                    new() { 1, 6, 1 }
                }
            },
            {
                "2026_07", new List<List<int>>
                {
                    new() { 2, 1 },
                    new() { 1, 1, 1 },
                    new() { 1, 2, 1, 1 },
                    new() { 1, 1, 1, 1 },
                    new() { 1, 1, 1 }
                }
            },
            {
                "2026_08", new List<List<int>>
                {
                    new() { 1, 1 },
                    new() { 1, 1 },
                    new() { 1, 1, 1, 3 },
                    new() { 1, 3, 1, 1 },
                    new() { 1, 1, 3 }
                }
            },
            {
                "2026_09", new List<List<int>>
                {
                    new() { 1, 1, 1 },
                    new() { 1, 1 },
                    new() { 1, 2, 1, 2 },
                    new() { 1, 1, 1, 1 },
                    new() { 1, 1 }
                }
            },
            {
                "2026_10", new List<List<int>>
                {
                    new() { 1, 1 },
                    new() { 1, 2, 1 },
                    new() { 3, 1, 1, 1 },
                    new() { 1, 1, 1 },
                    new() { 2, 5 }
                }
            },
            {
                "2026_11", new List<List<int>> // First one with no re-rolls
                {
                    new() { 1, 1, 1 },
                    new() { 1, 1 },
                    new() { 1, 1, 1, 1 },
                    new() { 1, 1, 1 },
                    new() { 1, 1, 1 }
                }
            },
            {
                "2026_12", new List<List<int>>
                {
                    new() { 1, 1, 1 },    // done
                    new() { 1, 1, 1, 1 }, // done
                    new() { 1, 1, 2, 1 }, // done
                    new() { 1, 2, 1 },    // done
                    new() { 1, 3 }        // done
                }
            },
        };

        #region Cross-level specific setup

        buildPools.TryGetValue(Generator.Seed, out var buildSeeds);

        // Set a default list of build seeds for months we don't roll
        if (buildSeeds is null)
            buildSeeds = new List<List<int>>
            {
                /* Tier A */ new() { 2, 1 },
                /* Tier B */ new() { 1, 1, 1 },
                /* Tier C */ new() { 1, 1, 1, 1 },
                /* Tier D */ new() { 2, 1, 1, 1 },
                /* Tier E */ new() { 1, 1 }
            };

        // Define a rundown global pool of objectives for the main objective.
        // This is to help us high rolling one particular objective over
        // another. So we avoid having a rundown with only ReactorStartup
        var mainObjectivesPool = new List<(double, int, WardenObjectiveType)>
        {
            (1.0, 3, WardenObjectiveType.HsuFindSample),
            (1.0, 3, WardenObjectiveType.ReactorStartup),
            (1.0, 3, WardenObjectiveType.ReactorShutdown),
            (1.0, 2, WardenObjectiveType.GatherSmallItems),
            (1.0, 2, WardenObjectiveType.ClearPath),
            (1.0, 1, WardenObjectiveType.SpecialTerminalCommand),
            (1.0, 2, WardenObjectiveType.RetrieveBigItems),
            (1.0, 2, WardenObjectiveType.PowerCellDistribution),
            (1.0, 3, WardenObjectiveType.TerminalUplink),
            (1.0, 3, WardenObjectiveType.CentralGeneratorCluster),
            (1.0, 3, WardenObjectiveType.HsuActivateSmall),
            (1.0, 3, WardenObjectiveType.Survival),
            (1.0, 2, WardenObjectiveType.GatherTerminal),
            (1.0, 2, WardenObjectiveType.CorruptedTerminalUplink),
            (1.0, 2, WardenObjectiveType.TimedTerminalSequence),
        };
        var complexPool = new List<(double, int, Complex)>
        {
            (1.0, 10, Complex.Mining),
            (1.0, 10, Complex.Tech),
            (0.8, 10, Complex.Service)
        };

        rundown.TierA_Count = buildSeeds[0].Count;
        rundown.TierB_Count = buildSeeds[1].Count;
        rundown.TierC_Count = buildSeeds[2].Count;
        rundown.TierD_Count = buildSeeds[3].Count;
        rundown.TierE_Count = buildSeeds[4].Count;

        #endregion

        // --- A-Tier Levels ---
        for (var i = 0; i < rundown.TierA_Count; i++)
        {
            var buildSeed = buildSeeds[0][i];
            Generator.AdvanceSequence(buildSeed);

            var complex = Generator.DrawSelect(complexPool);
            var objective = Generator.DrawSelect(mainObjectivesPool);
            var director = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "A",
                Objective = objective,
            };

            var level = Level.Build(
                new Level("A")
                {
                    Prefix = $"{prefix}A",
                    Name = Generator.Draw(levelNames)!,
                    Index = i + 1,
                    Complex = complex,
                    MainDirector = director,
                    BuildSeed = buildSeed
                });

            rundown.AddLevel(level);
        }

        mainObjectivesPool.Add((1.0, 1, WardenObjectiveType.AlphaTerminalCommand));

        // --- B-Tier Levels ---
        for (var i = 0; i < rundown.TierB_Count; i++)
        {
            var buildSeed = buildSeeds[1][i];
            Generator.AdvanceSequence(buildSeed);

            var complex = Generator.DrawSelect(complexPool);
            var objective = Generator.DrawSelect(mainObjectivesPool);
            var director = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "B",
                Objective = objective,
            };

            var level = Level.Build(
                new Level("B")
                {
                    Prefix = $"{prefix}B",
                    Name = Generator.Draw(levelNames)!,
                    Index = i + 1,
                    Complex = complex,
                    MainDirector = director,
                    BuildSeed = buildSeed
                });

            rundown.AddLevel(level);
        }

        mainObjectivesPool.Add((2.0, 1, WardenObjectiveType.Cryptomnesia));
        mainObjectivesPool.Add((2.0, 1, WardenObjectiveType.AlphaTerminalCommand));
        mainObjectivesPool.Add((1.0, 1, WardenObjectiveType.ReachKdsDeep));

        // --- C-Tier Levels ---
        for (var i = 0; i < rundown.TierC_Count; i++)
        {
            var buildSeed = buildSeeds[2][i];
            Generator.AdvanceSequence(buildSeed);

            var complex = Generator.DrawSelect(complexPool);
            var objective = Generator.DrawSelect(mainObjectivesPool);

            if (objective == WardenObjectiveType.ReachKdsDeep)
                complex = Complex.Mining;

            var director = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "C",
                Objective = objective,
            };

            var level = Level.Build(
                new Level("C")
                {
                    Prefix = $"{prefix}C",
                    Name = Generator.Draw(levelNames)!,
                    Index = i + 1,
                    Complex = complex,
                    MainDirector = director,
                    BuildSeed = buildSeed
                });

            rundown.AddLevel(level);
        }

        // --- D-Tier Levels ---
        for (var i = 0; i < rundown.TierD_Count; i++)
        {
            var buildSeed = buildSeeds[3][i];
            Generator.AdvanceSequence(buildSeed);

            var complex = Generator.DrawSelect(complexPool);
            var objective = Generator.DrawSelect(mainObjectivesPool);

            if (objective == WardenObjectiveType.ReachKdsDeep)
                complex = Complex.Mining;

            var director = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "D",
                Objective = objective,
            };

            var level = Level.Build(
                new Level("D")
                {
                    Prefix = $"{prefix}D",
                    Name = Generator.Draw(levelNames)!,
                    Index = i + 1,
                    Complex = complex,
                    MainDirector = director,
                    BuildSeed = buildSeed
                });

            rundown.AddLevel(level);
        }

        // --- E-Tier Levels ---
        for (var i = 0; i < rundown.TierE_Count; i++)
        {
            var buildSeed = buildSeeds[4][i];
            Generator.AdvanceSequence(buildSeed);

            var complex = Generator.DrawSelect(complexPool);

            // The level is constructed before the objective draw so the rolled signature
            // can filter the objective pool.
            var level = new Level("E")
            {
                Prefix = $"{prefix}E",
                Name = Generator.Draw(levelNames)!,
                Index = i + 1,
                Complex = complex,
                BuildSeed = buildSeed
            };

            // CyclingFog owns whole-level fog; CentralGeneratorCluster's generator fog
            // steps would fight it, so keep it out of the draw for cycling fog levels.
            var objective = Generator.DrawSelect(
                mainObjectivesPool,
                o => level.Settings.Signature == LevelSignature.CyclingFog
                     && o == WardenObjectiveType.CentralGeneratorCluster);

            if (objective == WardenObjectiveType.ReachKdsDeep)
            {
                complex = Complex.Mining;
                level.Complex = complex;
            }

            level.MainDirector = new BuildDirector
            {
                Bulkhead = Bulkhead.Main,
                Complex = complex,
                Tier = "E",
                Objective = objective,
            };

            rundown.AddLevel(Level.Build(level));
        }

        if (withUnlocks)
        {
            // Add progression requirements if unlocks are needed
            rundown.UseTierUnlockRequirements = true;

            rundown.ReqToReachTierB.MainSectors = Math.Max(1, rundown.TierA.Count - 3);
            rundown.ReqToReachTierC.MainSectors = Math.Max(0, rundown.ReqToReachTierB.MainSectors + rundown.TierB.Count - 3);
            rundown.ReqToReachTierD.MainSectors = Math.Max(0, rundown.ReqToReachTierC.MainSectors + rundown.TierC.Count - 3);
            rundown.ReqToReachTierE.MainSectors = Math.Max(0, rundown.ReqToReachTierD.MainSectors + rundown.TierD.Count - 3);
        }

        rundown.VisualsETier = Color.MenuVisuals_MonthlyE;

        rundown.DistributeDLockLogs();

        return rundown;
    }

    /// <summary>
    /// Entrypoint to build a new rundown
    /// </summary>
    public static void Build(string dailySeed, string weeklySeed, string monthlySeed, string seasonalSeed, bool unlockAll)
    {
        CleanFolders();

        Bins.Setup();
        LayoutDefinitions.Setup();

        var gameSetup = new GameSetup()
        {
            PersistentId = 1,
            Name = "Default"
        };

        //
        // Seasonal Rundown -- Rundown 8 replacement
        //
        #region Seasonal Rundown
        {
            // Reads or generates the seed
            Generator.SetSeasonSeed(seasonalSeed);
            Generator.Reload();

            var name = $"{Generator.Pick(Words.Adjectives)} {Generator.Pick(Words.NounsRundown)}";
            var seasonal = BuildSeasonalRundown(new Rundown
                {
                    PersistentId = Rundown.R_Seasonal,
                    Title = $"{Generator.SeasonalSeason.ToUpper()} '{Generator.SeasonalYear % 100}",
                    StoryTitle = $"SEASON {Generator.DisplaySeed}\r\nTITLE: {name.ToUpper()}"
                },
                !unlockAll);

            Bins.Rundowns.AddBlock(seasonal);
        }
        #endregion

        //
        // Monthly Rundown -- Rundown 4 replacement
        //
        #region Monthly Rundown
        {
            ///
            /// The monthly rundown will get a bit more hand crafted work to ensure it loads. Specifically each month
            /// before the new month go through and verify that every level will at least load. Use the BuildSeed to
            /// re-roll any levels that do not load.
            ///
            /// It's not ideal as there needs to be a monthly release to ensure these levels work, but it should always
            /// mean they will load.
            ///

            // Set the monthly seed
            Generator.SetMonthSeed(monthlySeed);
            Generator.Reload();

            var name = Words.RundownNameMonthly();
            var monthly = BuildMonthlyRundown(new Rundown
                {
                    PersistentId = Rundown.R_Monthly,
                    Title = $"{name.ToUpper()}",
                    StoryTitle = $"MONTHLY {Generator.DisplaySeed}\r\nTITLE: {name.ToUpper()}",
                },
                !unlockAll);

            Bins.Rundowns.AddBlock(monthly);
        }
        #endregion

        //
        // Solo Rundown -- Rundown 2 replacement
        //
        #region Solo Rundown
        #if ENABLE_SOLO_RUNDOWN
        {
            // Set the weekly seed
            Generator.SetWeeklySeed(weeklySeed);
            Generator.Reload();

            var name = $"{Generator.Pick(Words.Adjectives)} {Generator.Pick(Words.NounsRundown)}";

            var solo = BuildRundown(
                new Rundown
                {
                    PersistentId = Rundown.R_Solo,
                    Title = $"{name.ToUpper()}",
                    StoryTitle = $"SOLO {Generator.DisplaySeed}\r\nTITLE: {name.ToUpper()}",
                },
                withFixed: false,
                withUnlocks: !unlockAll,
                withLogs: true,
                prefix: soloPrefix);

            solo.VisualsETier = Color.MenuVisuals_SoloE;

            Bins.Rundowns.AddBlock(solo);
        }
        #endif
        #endregion

        //
        // Duo Rundown -- Rundown 2 replacement
        //
        #region Duo Rundown
        #if ENABLE_DUO_RUNDOWN
        {
            // Set the weekly seed
            Generator.SetWeeklySeed(weeklySeed);
            Generator.Reload();

            var name = $"{Generator.Pick(Words.Adjectives)} {Generator.Pick(Words.NounsRundown)}";

            var duo = BuildRundown(
                new Rundown
                {
                    PersistentId = Rundown.R_Duo,
                    Title = $"{name.ToUpper()}",
                    StoryTitle = $"DUO {Generator.DisplaySeed}\r\nTITLE: {name.ToUpper()}",
                },
                withFixed: false,
                withUnlocks: !unlockAll,
                withLogs: true,
                prefix: duoPrefix);

            duo.VisualsETier = Color.MenuVisuals_DuoE;

            Bins.Rundowns.AddBlock(duo);
        }
        #endif
        #endregion

        //
        // Weekly Rundown -- Rundown 5 replacement
        //
        #region Weekly Rundown
        {
            // Set the weekly seed
            Generator.SetWeeklySeed(weeklySeed);
            Generator.Reload();

            var name = $"{Generator.Pick(Words.Adjectives)} {Generator.Pick(Words.NounsRundown)}";

            var weekly = BuildRundown(
                new Rundown
                {
                    PersistentId = Rundown.R_Weekly,
                    Title = $"{name.ToUpper()}",
                    StoryTitle = $"WEEKLY {Generator.DisplaySeed}\r\nTITLE: {name.ToUpper()}",
                },
                withFixed: false,
                withUnlocks: !unlockAll,
                withLogs: true,
                prefix: weeklyPrefix);

            weekly.VisualsETier = Color.MenuVisuals_WeeklyE;

            Bins.Rundowns.AddBlock(weekly);
        }
        #endregion

        //
        // Daily Rundown -- Rundown 7 replacement
        //
        #region Daily Rundown
        {
            // Reads or generates the seed
            Generator.ReadOrSetSeed(dailySeed);
            Generator.Reload();

            var name = $"{Generator.Pick(Words.Adjectives)} {Generator.Pick(Words.NounsRundown)}";
            var daily = BuildRundown(
                new Rundown
                {
                    PersistentId = Rundown.R_Daily,
                    Title = $"{name.ToUpper()}",
                    StoryTitle = $"DAILY {Generator.DisplaySeed}\r\nTITLE: {name.ToUpper()}",

                    TierD_Count = Generator.Between(2, 3),
                    TierE_Count = 1
                },
                withFixed: true,
                withUnlocks: false,
                withLogs: false,
                prefix: dailyPrefix,
                overrides: GenerationOverrides.Current.Daily);

            daily.VisualsETier = Color.MenuVisuals_DailyE;

            Bins.Rundowns.AddBlock(daily);
        }
        #endregion

        // Only load the rundowns we want
        gameSetup.RundownIdsToLoad = new List<uint>
        {
            Rundown.R_Daily,   // Rundown.R7,
            Rundown.R_Monthly, // Rundown.R6?,
            Rundown.R_Weekly,  // Rundown.R5,

            #if ENABLE_SOLO_RUNDOWN
            Rundown.R_Solo,    // Rundown.R3
            #else
            Rundown.R_Daily,
            #endif

            #if ENABLE_DUO_RUNDOWN
            Rundown.R_Duo,     // Rundown.R4
            #else
            Rundown.R_Daily,
            #endif

            // These are no-ops and will be disabled
            Rundown.R_Daily,
            Rundown.R_Daily,

            Rundown.R_Seasonal, // Rundown.R8,
        };
        Bins.GameSetups.AddBlock(gameSetup);

        // Configure any peer mods
        Peers.Configure();

        Bins.Save();

        // Save rundown display metadata for RegenerateOnStartup=false restarts
        new RundownMetadata
        {
            WeekNumber = Generator.WeekNumber,
            InputDailySeed = Generator.InputDailySeed,
            InputWeeklySeed = Generator.InputWeeklySeed,
            InputMonthlySeed = Generator.InputMonthlySeed,
            SeasonalSeason = Generator.SeasonalSeason,
            SeasonalYear = Generator.SeasonalYear,
            Rundowns = Bins.Rundowns.Blocks.Select(r => new RundownMetadataEntry
            {
                PersistentId = r.PersistentId,
                Title = r.Title
            }).ToList()
        }.Save();

        EnemyCustomization.Ability.Save();
        EnemyCustomization.EnemyAbility.Save();
        EnemyCustomization.Model.Save();
        EnemyCustomization.Projectile.Save();
        EnemyCustomization.Property.Save();
        GlobalConfig.Save();
        ItemSpawns.Save();
        ZoneScans.Save();

        // Apply any user custom GameData overrides (loaded last, after everything else)
        CustomGameData.Apply();
    }
}

