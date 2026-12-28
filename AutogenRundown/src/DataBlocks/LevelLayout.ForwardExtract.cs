using AutogenRundown.DataBlocks.Alarms;
using AutogenRundown.DataBlocks.Objectives;
using AutogenRundown.DataBlocks.ZoneData;
using AutogenRundown.DataBlocks.Zones;
using AutogenRundown.Extensions;
using AutogenRundown.Utils;

namespace AutogenRundown.DataBlocks;

using WardenObjective = Objectives.WardenObjective;

public partial record LevelLayout
{
    /// <summary>
    /// Builds a forward extract zone
    /// </summary>
    public void BuildLayout_ForwardExtract(WardenObjective objective, double chance = 0.5)
    {
        // Skip objectives that already include forward extracts
        if (director.Objective is
            WardenObjectiveType.ClearPath or
            WardenObjectiveType.Survival or
            WardenObjectiveType.ReachKdsDeep or
            WardenObjectiveType.Cryptomnesia)
            return;

        // Random chance for us to skip doing this all together
        if (Generator.Flip(1.0 - chance))
            return;

        if (!level.ForwardExtractStartCandidates.Any())
            Plugin.Logger.LogWarning($"No forward extract candidate zones were present for WardenObjective = {objective.Type}");

        var startFrom = new ZoneNode();

        if (level.ForwardExtractStartCandidates.Any())
            startFrom = level.ForwardExtractStartCandidates.SelectRandom();
        else if (planner.GetLeafZones(Bulkhead.Main, dimension: Dimension).Any())
            startFrom = planner.GetLeafZones(Bulkhead.Main, dimension: Dimension).Last();
        else if (planner.GetOpenZones(Bulkhead.Main, dimension: Dimension).Any())
            startFrom = planner.GetOpenZones(Bulkhead.Main, dimension: Dimension).PickRandom();
        else
            startFrom = planner.GetLastNode(Bulkhead.Main, null, dimension: Dimension);

        // The forward extract is optional; don't take a slot a pending bulkhead entrance
        // still needs. SingleChain and Default_NoMainBulkhead only attach the Extreme /
        // Overload entrance when that layout is built, after Main. Taking the last open Main
        // slot here leaves them nowhere to attach and level generation throws.
        if (planner.GetOpenZones(Bulkhead.Main, null, Dimension).Contains(startFrom) &&
            !level.CanConsumeOpenSlots(Bulkhead.Main, Dimension))
        {
            Plugin.Logger.LogWarning(
                $"Skipping forward extract: {startFrom} has the last open slot a pending bulkhead entrance needs");

            // The slot left is on the elevator zone, so the bulkhead entrance goes there. The
            // elevator zone's own small tiles have little room for a whole layer to grow out
            // of (daily 2026_12_25 B2's Extreme boxed in there on every rebuild), so give it a
            // hub as CentralHub_x2 does for its two entrances. Keep it at 2 connections: Main
            // and the bulkhead.
            if (startFrom.Bulkhead.HasFlag(Bulkhead.StartingArea) && startFrom.ZoneNumber == 0)
                level.GenHubGeomorph(startFrom, maxConnections: startFrom.MaxConnections);

            return;
        }

        var first = new ZoneNode();
        var exit = new ZoneNode();
        var firstZone = new Zone(level, Bulkhead.Main);
        var exitZone = new Zone(level, Bulkhead.Main);

        switch (level.Tier, level.Settings.Bulkheads)
        {
            case ("A", Bulkhead.Main):
            {
                Generator.SelectRun(new List<(double, Action)>
                {
                    // Direct path
                    (0.40, () =>
                    {
                        var nodes = AddBranch(startFrom, 2, "forward_extraction");

                        first = nodes.First();
                        firstZone = planner.GetZone(first)!;

                        exit = nodes.Last();
                        exitZone = planner.GetZone(exit)!;
                    }),

                    // Forward extract
                    (0.20, () =>
                    {
                        exit = AddForwardExtract(startFrom);
                        exitZone = planner.GetZone(exit)!;
                        first = exit;
                        firstZone = exitZone;
                    }),

                    // Terminal door unlock
                    (0.40, () =>
                    {
                        (first, firstZone) = AddZone(startFrom, new ZoneNode { Branch = "forward_extract" });

                        // Increase size a bit and ensure we have 3 terminals total after adding challenge
                        firstZone.Coverage = CoverageMinMax.Medium_56;
                        firstZone.TerminalPlacements.Add(new TerminalPlacement());

                        (exit, exitZone) = BuildChallenge_LockedTerminalDoor(first, sideZones: 0);
                    }),
                });

                break;
            }

            case ("B", Bulkhead.Main):
            case ("C", Bulkhead.Main):
            {
                Generator.SelectRun(new List<(double, Action)>
                {
                    // Direct path
                    (0.20, () =>
                    {
                        var nodes = AddBranch(startFrom, 2, "forward_extraction");

                        first = nodes.First();
                        firstZone = planner.GetZone(first)!;

                        exit = nodes.Last();
                        exitZone = planner.GetZone(exit)!;
                    }),

                    // Terminal door unlock
                    (0.40, () =>
                    {
                        (first, firstZone) = AddZone(startFrom, new ZoneNode { Branch = "forward_extract" });

                        // Increase size a bit and ensure we have 3 terminals total after adding challenge
                        firstZone.Coverage = CoverageMinMax.Medium_56;
                        firstZone.TerminalPlacements.Add(new TerminalPlacement());

                        (exit, exitZone) = BuildChallenge_LockedTerminalDoor(first, sideZones: 0);
                    }),

                    // Forward extract path
                    (0.15, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });
                        exit = AddForwardExtract(first);
                        exitZone = planner.GetZone(exit)!;
                    }),

                    // Key door unlock
                    (0.40, () =>
                    {
                        (first, firstZone) = AddZone(startFrom, new ZoneNode { Branch = "forward_extract" });

                        // Increase size a bit and ensure we have 3 terminals total after adding challenge
                        firstZone.Coverage = CoverageMinMax.Medium_56;

                        (exit, exitZone) = BuildChallenge_KeycardInZone(first);
                    }),
                });

                break;
            }

            case ("D", Bulkhead.Main):
            {
                Generator.SelectRun(new List<(double, Action)>
                {
                    // Direct path
                    (0.15, () =>
                    {
                        var nodes = AddBranch_Forward(startFrom, 2, "forward_extraction");

                        first = nodes.First();
                        firstZone = planner.GetZone(first)!;

                        exit = nodes.Last();
                        exitZone = planner.GetZone(exit)!;
                    }),

                    // Terminal door unlock
                    (0.30, () =>
                    {
                        (first, firstZone) = AddZone(startFrom, new ZoneNode { Branch = "forward_extract" });

                        // Increase size a bit and ensure we have 3 terminals total after adding challenge
                        firstZone.Coverage = CoverageMinMax.Medium_56;
                        firstZone.TerminalPlacements.Add(new TerminalPlacement());

                        (exit, exitZone) = BuildChallenge_LockedTerminalDoor(first, sideZones: 0);
                    }),

                    // Key door unlock
                    (0.25, () =>
                    {
                        (first, firstZone) = AddZone(startFrom, new ZoneNode { Branch = "forward_extract" });

                        // Increase size a bit and ensure we have 3 terminals total after adding challenge
                        firstZone.Coverage = CoverageMinMax.Medium_56;

                        (exit, exitZone) = BuildChallenge_KeycardInZone(first);
                    }),

                    // Forward extract path
                    (0.15, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });
                        exit = AddForwardExtract(first, preludeZones: Generator.Between(0, 1));
                        exitZone = planner.GetZone(exit)!;
                    }),

                    // Error alarm, no turn off
                    // Note: this will be on top of the regular extract alarm!
                    (0.30, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });

                        AddErrorAlarm(first, null, WaveSettings.Error_Hard, WavePopulation.Baseline);

                        // Error zone is large to be nasty
                        firstZone.Coverage = CoverageMinMax.Large_80;

                        (exit, exitZone) = AddZone_Forward(first, new ZoneNode { Branch = "forward_extract" });
                    }),
                });
                break;
            }

            case ("D", Bulkhead.Main | Bulkhead.Extreme):
            case ("D", Bulkhead.Main | Bulkhead.Overload):
            {
                Generator.SelectRun(new List<(double, Action)>
                {
                    // Single zone
                    (0.15, () =>
                    {
                        (exit, exitZone) = (first, firstZone) = AddZone_Forward(
                            startFrom,
                            new ZoneNode { Branch = "forward_extract" });
                    }),

                    // Terminal door unlock
                    (0.30, () =>
                    {
                        (first, firstZone) = AddZone(startFrom, new ZoneNode { Branch = "forward_extract" });

                        // Increase size a bit and ensure we have 3 terminals total after adding challenge
                        firstZone.Coverage = CoverageMinMax.Medium_56;
                        firstZone.TerminalPlacements.Add(new TerminalPlacement());

                        (exit, exitZone) = BuildChallenge_LockedTerminalDoor(first, sideZones: 0);
                    }),

                    // Forward extract
                    (0.15, () =>
                    {
                        exit = AddForwardExtract(startFrom);
                        exitZone = planner.GetZone(exit)!;
                        first = exit;
                        firstZone = exitZone;
                    }),

                    // Key door unlock
                    (0.25, () =>
                    {
                        (first, firstZone) = AddZone(startFrom, new ZoneNode { Branch = "forward_extract" });

                        // Increase size a bit and ensure we have 3 terminals total after adding challenge
                        firstZone.Coverage = CoverageMinMax.Medium_56;

                        (exit, exitZone) = BuildChallenge_KeycardInZone(first);
                    })
                });

                break;
            }

            case ("E", Bulkhead.Main):
            {
                Generator.SelectRun(new List<(double, Action)>
                {
                    // Terminal door with password in side zone
                    (0.20, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });

                        // Increase size a bit and ensure we have 3 terminals total after adding challenge
                        firstZone.Coverage = CoverageMinMax.Medium_56;
                        firstZone.TerminalPlacements.Add(new TerminalPlacement());

                        (exit, exitZone) = BuildChallenge_LockedTerminalPasswordInSide(first);
                    }),

                    // Key door unlock with key in zone
                    (0.10, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });

                        // Increase size a bit and ensure we have 3 terminals total after adding challenge
                        firstZone.Coverage = CoverageMinMax.Medium_56;

                        (exit, exitZone) = BuildChallenge_KeycardInZone(first);
                    }),

                    // Key in side
                    (0.15, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });

                        // Increase size a bit and ensure we have 3 terminals total after adding challenge
                        firstZone.Coverage = CoverageMinMax.Medium_56;

                        (exit, exitZone) = BuildChallenge_KeycardInSide(first, sideKeycardZones: 1);
                    }),

                    // Cell in side
                    (0.15, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });

                        // Increase size a bit and ensure we have 3 terminals total after adding challenge
                        firstZone.Coverage = CoverageMinMax.Medium_56;

                        (exit, exitZone) = BuildChallenge_GeneratorCellInSide(first, sideCellZones: 1);
                    }),

                    // Forward extract path
                    (0.10, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });
                        exit = AddForwardExtract(first, preludeZones: Generator.Between(0, 1));
                        exitZone = planner.GetZone(exit)!;
                    }),

                    // Error alarm, no turn off
                    // Note: this will be on top of the regular extract alarm!
                    (0.25, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });

                        AddErrorAlarm(first, null, WaveSettings.Error_Hard, WavePopulation.Baseline);

                        // Error zone is large to be nasty
                        firstZone.Coverage = CoverageMinMax.Large_80;

                        (exit, exitZone) = AddZone_Forward(first, new ZoneNode { Branch = "forward_extract" });
                    }),

                    // Impossible Boss error alarm, sprint to extract!
                    // No enemies spawn except in extract zone, no blood doors along the way, only team scans
                    // Note: this will be on top of the regular extract alarm!
                    (0.15, () =>
                    {
                        (first, firstZone) = AddZone_Forward(
                            startFrom,
                            new ZoneNode
                            {
                                Branch = "forward_extract",
                                Tags = new Tags("no_blood_door", "no_enemies")
                            });

                        var population = Generator.Select(new List<(double, WavePopulation)>
                        {
                            (0.6, WavePopulation.SingleEnemy_Tank),
                            (0.4, WavePopulation.SingleEnemy_Mother),
                        });

                        AddApexErrorAlarm(
                            first,
                            null,
                            WaveSettings.Error_Boss_Impossible,
                            population,
                            spawnDelay: Generator.Between(30, 45));

                        firstZone.Coverage = CoverageMinMax.Large_80;

                        var (middle, middleZone) = AddZone_Forward(
                            first,
                            new ZoneNode
                            {
                                Branch = "forward_extract",
                                Tags = new Tags("no_blood_door", "no_enemies")
                            });

                        middleZone.Coverage = CoverageMinMax.Large_80;
                        middleZone.Alarm = ChainedPuzzle.TeamScan;

                        (exit, exitZone) = AddZone_Forward(
                            first,
                            new ZoneNode
                            {
                                Branch = "forward_extract",
                                Tags = new Tags("no_blood_door")
                            });

                        exitZone.Alarm = ChainedPuzzle.TeamScan;
                    }),
                });
                break;
            }

            case ("E", Bulkhead.Main | Bulkhead.Extreme):
            case ("E", Bulkhead.Main | Bulkhead.Overload):
            {
                Generator.SelectRun(new List<(double, Action)>
                {
                    // Terminal door with password in side zone
                    (0.30, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });

                        // Giga zone size
                        firstZone.Coverage = CoverageMinMax.Large_120;

                        (exit, exitZone) = BuildChallenge_LockedTerminalDoor(first);
                    }),

                    // Key door unlock with key in zone
                    (0.25, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });

                        (exit, exitZone) = BuildChallenge_KeycardInZone(first);
                    }),

                    // Cell in zone
                    (0.25, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });

                        (exit, exitZone) = BuildChallenge_GeneratorCellInZone(first);
                    }),

                    // Forward extract path
                    (0.10, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });
                        exit = AddForwardExtract(first);
                        exitZone = planner.GetZone(exit)!;
                    }),

                    // Error alarm, no turn off
                    // Note: this will be on top of the regular extract alarm!
                    (0.12, () =>
                    {
                        (first, firstZone) = AddZone_Forward(startFrom, new ZoneNode { Branch = "forward_extract" });

                        AddErrorAlarm(first, null, WaveSettings.Error_Hard, WavePopulation.Baseline);

                        // Error zone is large to be nasty
                        firstZone.Coverage = CoverageMinMax.Large_80;

                        (exit, exitZone) = AddZone_Forward(first, new ZoneNode { Branch = "forward_extract" });
                    }),

                    // Impossible Boss error alarm, sprint to extract! Lite version of the Main version
                    // No enemies, no blood doors along the way, only team scans
                    // Note: this will be on top of the regular extract alarm!
                    (0.08, () =>
                    {
                        (first, firstZone) = AddZone_Forward(
                            startFrom,
                            new ZoneNode
                            {
                                Branch = "forward_extract",
                                Tags = new Tags("no_blood_door", "no_enemies")
                            });

                        var population = Generator.Select(new List<(double, WavePopulation)>
                        {
                            (0.6, WavePopulation.SingleEnemy_Tank),
                            (0.4, WavePopulation.SingleEnemy_Mother),
                        });

                        AddApexErrorAlarm(
                            first,
                            null,
                            WaveSettings.Error_Boss_Impossible,
                            population,
                            spawnDelay: Generator.Between(30, 45));

                        firstZone.Coverage = CoverageMinMax.Large_80;

                        (exit, exitZone) = AddZone_Forward(
                            first,
                            new ZoneNode
                            {
                                Branch = "forward_extract",
                                Tags = new Tags("no_blood_door", "no_enemies")
                            });

                        exitZone.Alarm = ChainedPuzzle.TeamScan;
                    }),
                });
                break;
            }

            // For A/B tier with side objectives, keep it simple
            case ("A", _):
            case ("B", _):
            case ("C", _):
            // For PE missions we always want to just add a single zone with the extract
            case (_, Bulkhead.PrisonerEfficiency):
            case (_, _):
            {
                (exit, exitZone) = (first, firstZone) = AddZone(startFrom, new ZoneNode { Branch = "forward_extract" });

                break;
            }
        }

        // Locking the way to forward extract on main completion
        var lockedExtractionPath = level.Tier switch
        {
            "A" => false,
            "B" => Generator.Flip(0.2),
            "C" => Generator.Flip(0.6),
            // "D" => true,
            // "E" => true
            _ => true
        };

        if (lockedExtractionPath)
        {
            firstZone.ProgressionPuzzleToEnter = ProgressionPuzzle.Locked;
            objective.EventsOnGotoWin.AddUnlockDoor(first.Bulkhead, first.ZoneNumber);

            Plugin.Logger.LogDebug($"Locking path to forward extract. Locked zone = {first}");
        }
        else
        {
            Plugin.Logger.LogDebug($"Forward extract unlocked from start. First zone = {first}");
        }

        level.ExtractionZone = exit;

        exit = level.GenExitGeomorph(exit);
    }
}
