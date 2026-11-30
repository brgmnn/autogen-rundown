using AutogenRundown.DataBlocks.Alarms;
using AutogenRundown.DataBlocks.Custom.ExtraObjectiveSetup;
using AutogenRundown.DataBlocks.Enemies;
using AutogenRundown.DataBlocks.Enums;
using AutogenRundown.DataBlocks.Levels;
using AutogenRundown.DataBlocks.Light;
using AutogenRundown.DataBlocks.Objectives;
using AutogenRundown.DataBlocks.Terminals;
using AutogenRundown.DataBlocks.ZoneData;
using AutogenRundown.DataBlocks.Zones;
using AutogenRundown.Extensions;
using AutogenRundown.Utils;

namespace AutogenRundown.DataBlocks;

public partial record LevelLayout
{
    #region Private: Zone Mood

    /// <summary>
    ///
    /// </summary>
    /// <param name="zone"></param>
    /// <param name="eggSacks"></param>
    private static void SetMotherVibe(Zone zone, int eggSacks = 200)
    {
        // Pick some mother like lights
        zone.LightSettings = Generator.Pick(new List<Lights.Light>
        {
            Lights.Light.Monochrome_Red,
            Lights.Light.RedToYellow_1,
            Lights.Light.OrangeToBrown_1,
            Lights.Light.OrangeToYellow_1,
            Lights.Light.YellowToOrange_1,
            Lights.Light.Monochrome_Orange_Flickering,
            Lights.Light.WashedOutRed_1
        });

        // Add mother egg sacks to the zone
        zone.StaticSpawnDataContainers.Add(
            new StaticSpawnDataContainer
            {
                Count = eggSacks,
                DistributionWeightType = 0,
                DistributionWeight = 0.5,
                DistributionRandomBlend = 1.0,
                DistributionResultPow = 0.0,
                Unit = StaticSpawnUnit.EggSack,
                FixedSeed = 121
            });
    }

    private static void SetInfectionVibe(Zone zone, int spitters = 100, bool setLights = true)
    {
        // Pick some infection lights
        if (setLights)
            zone.LightSettings = Generator.Pick(new List<Lights.Light>
            {
                Lights.Light.Monochrome_Green,
                Lights.Light.Monochrome_YellowToGreen,
                Lights.Light.DarkGreenToRed_1,
                Lights.Light.camo_green_R4E1,
                Lights.Light.BlueToGreen_1
            });

        var fixedSeed = Generator.Between(10, 150);

        // TODO: randomize the distribution blends etc.
        if (spitters > 0)
            zone.StaticSpawnDataContainers.Add(
                new StaticSpawnDataContainer
                {
                    Count = spitters,
                    DistributionWeightType = 0,
                    DistributionWeight = 0.5,
                    DistributionRandomBlend = 1.0,
                    DistributionResultPow = 0.0,
                    Unit = StaticSpawnUnit.Spitter,
                    FixedSeed = fixedSeed
                });
    }

    private static void SetInfestedVibe(Zone zone)
    {
        zone.LightSettings = Generator.Pick(new List<Lights.Light>
        {
            Lights.Light.OrangeToBrown_1,
            Lights.Light.OrangeToYellow_1,
            Lights.Light.YellowToOrange_1,
            Lights.Light.Monochrome_Orange_Flickering,
        });
    }

    private static void SetRespawnVibe(Zone zone, int respawnSacks = 50)
    {
        // Dark, ominous lighting for respawn zones
        zone.LightSettings = Generator.Pick(new List<Lights.Light>
        {
            Lights.Light.Pitch_black_1,
            Lights.Light.DarkGrey_1,
            Lights.Light.DarkBlue_1,
            Lights.Light.DarkBlueToPurple_1
        });

        // Add respawn sacks
        zone.StaticSpawnDataContainers.Add(
            new StaticSpawnDataContainer
            {
                Count = respawnSacks,
                DistributionWeightType = 0,
                DistributionWeight = 1.0,
                DistributionRandomBlend = 0.5,
                DistributionResultPow = 2.0,
                Unit = StaticSpawnUnit.Respawner,
                FixedSeed = Generator.Between(10, 150)
            });
    }

    #endregion

    #region Hard Alarm

    /// <summary>
    ///
    /// </summary>
    /// <param name="start">Node to start in. Note this may convert the node to a hub</param>
    /// <param name="population">
    ///     Wave population to use, if null will be determined automatically
    /// </param>
    /// <param name="settings">
    ///     Wave settings to use, if null will be determined automatically
    /// </param>
    /// <returns></returns>
    public (ZoneNode, Zone) AddHardAlarmZone(
        ZoneNode start,
        WavePopulation? population = null,
        WaveSettings? settings = null)
    {
        start = planner.UpdateNode(start with { MaxConnections = 3 });
        var startZone = planner.GetZone(start)!;
        start = level.GenHubGeomorph(start);

        var (end, endZone) = AddZone(start, new ZoneNode());

        startZone.AmmoPacks += 2.0;
        startZone.ToolPacks += 1.0;
        if (startZone.InFog)
            startZone.ConsumableDistributionInZone = ConsumableDistribution.Alarms_FogRepellers.PersistentId;

        var puzzle = director.Tier switch
        {
            "A" => ChainedPuzzle.AlarmClass3_Mixed,
            "B" => ChainedPuzzle.AlarmClass4_Mixed,
            "C" => ChainedPuzzle.AlarmClass5_Mixed,
            "D" => ChainedPuzzle.AlarmClass6_Mixed,
            "E" => ChainedPuzzle.AlarmClass7_Mixed,
            _   => ChainedPuzzle.AlarmClass5_Mixed,
        };

        population ??= WavePopulation.Baseline;
        if (level.Settings.HasShadows())
            population = Generator.Flip(0.6) ? WavePopulation.OnlyShadows : WavePopulation.Baseline_Shadows;
        if (level.Settings.HasChargers())
            population = WavePopulation.Baseline_Chargers;
        else if (level.Settings.HasFlyers())
            population = WavePopulation.Baseline_Flyers;

        endZone.SecurityGateToEnter = SecurityGate.Security;
        endZone.Alarm = ChainedPuzzle.FindOrPersist(puzzle with
        {
            Population = population ?? puzzle.Population,
            Settings = settings ?? puzzle.Settings
        });

        var clearTime = puzzle.ClearTime();

        // ~35% through: warning sound + message
        var surprise1 = clearTime * 0.35;
        endZone.EventsOnDoorScanStart
            .AddSound(Sound.SheetMetalLand, surprise1)
            .AddMessage(":://WARNING - Biosign spike detected", surprise1 + 2.0);

        // ~40% through: surprise wave spawn
        var surpriseWaveSettings = director.Tier switch
        {
            "A" => WaveSettings.SingleWave_12pts,
            "B" => WaveSettings.SingleWave_16pts,
            "C" => WaveSettings.SingleWave_20pts,
            "D" => WaveSettings.SingleWave_20pts,
            "E" => WaveSettings.SingleWave_28pts,
            _   => WaveSettings.SingleWave_16pts,
        };
        endZone.EventsOnDoorScanStart.AddSpawnWave(
            new GenericWave { Settings = surpriseWaveSettings, Population = population },
            surprise1 + 5.0);

        // ~70% through: lights off + another wave
        var surprise2 = clearTime * 0.70;
        endZone.EventsOnDoorScanStart
            .AddLightsOff(surprise2)
            .AddSpawnWave(
                new GenericWave { Settings = surpriseWaveSettings, Population = population },
                surprise2 + 3.0);
        endZone.EventsOnDoorScanDone
            .AddLightsOn(1.0);

        return (end, endZone);
    }

    #endregion

    #region Tiny Area Alarm

    /// <summary>
    /// Adds a small zone with as many areas (rooms) as <paramref name="alarm"/> has scans, then
    /// a zone behind it locked with the alarm. Each area scan goes in a different area of
    /// the small zone (Patch_LG_NodeTools.TryPlaceAreaScans), so the team has to fight through
    /// every room of it, one by one.
    ///
    ///   start -> arena (N areas, the scans) -> end (locked with the alarm)
    ///
    /// The area count is a minimum: a tile with several areas can take the zone past it, the
    /// extra rooms then just have no scan.
    /// </summary>
    /// <param name="start">Node to build the arena from. Must have a free connection.</param>
    /// <param name="alarm">Area alarm (from <see cref="ZoneScanAlarms"/>), one area per scan</param>
    /// <param name="population">Wave population, defaults to the alarm's</param>
    /// <param name="settings">Wave settings, defaults to the alarm's</param>
    /// <returns>The locked zone</returns>
    public (ZoneNode, Zone) AddTinyAreaAlarm(
        ZoneNode start,
        ChainedPuzzle alarm,
        WavePopulation? population = null,
        WaveSettings? settings = null)
    {
        var (arena, arenaZone) = AddZone(start, new ZoneNode());
        arena = level.GenMultiRoomSpawnGeomorph(arena, alarm.Puzzle.Count, maxConnections: 1);

        arenaZone.AmmoPacks += 2.0;
        arenaZone.ToolPacks += 1.0;
        if (arenaZone.InFog)
            arenaZone.ConsumableDistributionInZone = ConsumableDistribution.Alarms_FogRepellers.PersistentId;

        var (end, endZone) = AddZone(arena, new ZoneNode());

        endZone.Alarm = ChainedPuzzle.FindOrPersist(alarm with
        {
            Population = population ?? alarm.Population,
            Settings = settings ?? alarm.Settings
        });

        Plugin.Logger.LogDebug(
            $"{Name} -- AddTinyAreaAlarm(): alarm=\"{alarm.PublicAlarmName}\", " +
            $"arena=Zone_{arena.ZoneNumber} ({alarm.Puzzle.Count} areas), locked=Zone_{end.ZoneNumber}");

        return (end, endZone);
    }

    /// <summary>
    /// <see cref="AddTinyAreaAlarm"/> with the area alarm picked by tier. The surge alarms keep
    /// their own population and settings.
    /// </summary>
    /// <param name="start">Node to build the arena from. Must have a free connection.</param>
    /// <param name="population">
    ///     Wave population to use, if null will be determined automatically
    /// </param>
    /// <param name="settings">Wave settings to use, if null the alarm's</param>
    /// <returns>The locked zone</returns>
    public (ZoneNode, Zone) AddTinyAreaAlarmZone(
        ZoneNode start,
        WavePopulation? population = null,
        WaveSettings? settings = null)
    {
        var alarm = level.Tier switch
        {
            "A" or "B" => ZoneScanAlarms.AlarmClass2_AreaScan,
            "C" => ZoneScanAlarms.AlarmClass3_AreaScan,
            "D" => Generator.Flip(0.75) ? ZoneScanAlarms.AlarmClass4_AreaScan : ZoneScanAlarms.AlarmClass2_AreaScan_Surge,
            "E" => Generator.Flip(0.75) ? ZoneScanAlarms.AlarmClass5_AreaScan : ZoneScanAlarms.AlarmClass3_AreaScan_Surge,
            _ => ZoneScanAlarms.AlarmClass3_AreaScan
        };

        if (alarm.FixedAlarm)
            return AddTinyAreaAlarm(start, alarm);

        if (population is null)
        {
            population = WavePopulation.Baseline;
            if (level.Settings.HasShadows())
                population = WavePopulation.Baseline_Shadows;
            else if (level.Settings.HasChargers())
                population = WavePopulation.Baseline_Chargers;
            else if (level.Settings.HasFlyers())
                population = WavePopulation.Baseline_Flyers;
        }

        return AddTinyAreaAlarm(start, alarm, population, settings);
    }

    #endregion

    #region Travel Scan Alarms

    /// <summary>
    /// Adds a travel scan from <paramref name="start"/> into a new forward zone.
    ///
    /// The caller owns <paramref name="start"/>'s geomorph and MaxConnections — this method does
    /// not modify them. The caller must ensure <paramref name="start"/> has a free outbound
    /// connection slot so the new forward zone can be attached. Hub-shaped helpers
    /// (<see cref="Level.GenHubGeomorph"/>, <see cref="Level.GenGeneratorClusterGeomorph"/>,
    /// <see cref="Level.GenReactorGeomorph"/>, etc.) already set MaxConnections to 3.
    /// </summary>
    /// <param name="start">Node to start the scan from. Not modified.</param>
    /// <param name="population">
    ///     Wave population to use, if null will be determined automatically
    /// </param>
    /// <param name="settings">
    ///     Wave settings to use, if null will be determined automatically
    /// </param>
    public (ZoneNode, Zone) AddTravelScanAlarm(
        ZoneNode start,
        WavePopulation? population = null,
        WaveSettings? settings = null)
    {
        var startZone = planner.GetZone(start)!;

        var (end, endZone) = AddZone(start, new ZoneNode());

        startZone.AmmoPacks += 2.0;
        startZone.ToolPacks += 1.0;

        var scanOptions = (level.Tier, director.Bulkhead) switch
        {
            ("A", Bulkhead.Main) => new List<(double, PuzzleComponent)>
            {
                (0.66, PuzzleComponent.TravelTeam_Short),
                (0.33, PuzzleComponent.TravelTeam_MediumGreen)
            },
            ("A", Bulkhead.Extreme) => new List<(double, PuzzleComponent)>
            {
                (0.66, PuzzleComponent.TravelTeam_MediumGreen),
                (0.33, PuzzleComponent.TravelTeam_Short)
            },
            ("A", Bulkhead.Overload) => new List<(double, PuzzleComponent)>
            {
                (0.60, PuzzleComponent.TravelTeam_MediumGreen),
                (0.40, PuzzleComponent.TravelTeam_LongGreen)
            },

            ("B", Bulkhead.Main) => new List<(double, PuzzleComponent)>
            {
                (0.33, PuzzleComponent.TravelTeam_Short),
                (0.66, PuzzleComponent.TravelTeam_MediumGreen)
            },
            ("B", Bulkhead.Extreme) => new List<(double, PuzzleComponent)>
            {
                (0.50, PuzzleComponent.TravelTeam_MediumGreen),
                (0.50, PuzzleComponent.TravelTeam_LongGreen)
            },
            ("B", Bulkhead.Overload) => new List<(double, PuzzleComponent)>
            {
                (0.60, PuzzleComponent.TravelTeam_LongGreen),
                (0.40, PuzzleComponent.SustainedTravel)
            },

            ("C", Bulkhead.Main) => new List<(double, PuzzleComponent)>
            {
                (0.50, PuzzleComponent.TravelTeam_MediumGreen),
                (0.50, PuzzleComponent.TravelTeam_LongGreen)
            },
            ("C", Bulkhead.Extreme) => new List<(double, PuzzleComponent)>
            {
                (0.60, PuzzleComponent.TravelTeam_LongGreen),
                (0.40, PuzzleComponent.SustainedTravel)
            },
            ("C", Bulkhead.Overload) => new List<(double, PuzzleComponent)>
            {
                (0.40, PuzzleComponent.TravelTeam_LongGreen),
                (0.60, PuzzleComponent.SustainedTravel)
            },

            ("D", Bulkhead.Main) => new List<(double, PuzzleComponent)>
            {
                (0.50, PuzzleComponent.TravelTeam_LongGreen),
                (0.50, PuzzleComponent.SustainedTravel)
            },
            ("D", Bulkhead.Extreme) => new List<(double, PuzzleComponent)>
            {
                (0.60, PuzzleComponent.SustainedTravel),
                (0.40, PuzzleComponent.TravelTeam_LongGreen)
            },
            ("D", Bulkhead.Overload) => new List<(double, PuzzleComponent)>
            {
                (1.0, PuzzleComponent.SustainedTravel)
            },

            ("E", Bulkhead.Main) => new List<(double, PuzzleComponent)>
            {
                (0.40, PuzzleComponent.TravelTeam_LongGreen),
                (0.60, PuzzleComponent.SustainedTravel)
            },
            ("E", Bulkhead.Extreme) => new List<(double, PuzzleComponent)>
            {
                (0.70, PuzzleComponent.SustainedTravel),
                (0.30, PuzzleComponent.TravelTeam_LongGreen)
            },
            ("E", Bulkhead.Overload) => new List<(double, PuzzleComponent)>
            {
                (1.0, PuzzleComponent.SustainedTravel)
            },

            _ => new List<(double, PuzzleComponent)> { (1.0, PuzzleComponent.TravelTeam_MediumGreen) }
        };

        var scan = Generator.Select(scanOptions);

        var puzzle = ChainedPuzzle.TravelAlarm_Team with
        {
            PublicAlarmName = scan == PuzzleComponent.SustainedTravel ? "Class S T Alarm" : "Class T Alarm",
            Puzzle = new List<PuzzleComponent> { scan }
        };

        // Wave settings — pushed one notch above normal BuildPack alarms
        settings ??= Generator.Select((level.Tier, director.Bulkhead) switch
        {
            ("A", Bulkhead.Main) => new List<(double, WaveSettings)>
            {
                (0.70, WaveSettings.Baseline_Normal),
                (0.30, WaveSettings.Baseline_Hard)
            },
            ("A", Bulkhead.Extreme) => new List<(double, WaveSettings)>
            {
                (0.60, WaveSettings.Baseline_Hard),
                (0.40, WaveSettings.Baseline_Normal)
            },
            ("A", Bulkhead.Overload) => new List<(double, WaveSettings)>
            {
                (0.50, WaveSettings.Baseline_Hard),
                (0.50, WaveSettings.Baseline_VeryHard)
            },

            ("B", Bulkhead.Main) => new List<(double, WaveSettings)>
            {
                (0.60, WaveSettings.Baseline_Hard),
                (0.40, WaveSettings.Baseline_Normal)
            },
            ("B", Bulkhead.Extreme) => new List<(double, WaveSettings)>
            {
                (0.40, WaveSettings.Baseline_Hard),
                (0.60, WaveSettings.Baseline_VeryHard)
            },
            ("B", Bulkhead.Overload) => new List<(double, WaveSettings)>
            {
                (0.60, WaveSettings.Baseline_VeryHard),
                (0.40, WaveSettings.Baseline_Hard)
            },

            ("C", Bulkhead.Main) => new List<(double, WaveSettings)>
            {
                (0.50, WaveSettings.Baseline_Hard),
                (0.50, WaveSettings.Baseline_VeryHard)
            },
            ("C", Bulkhead.Extreme) => new List<(double, WaveSettings)>
            {
                (0.60, WaveSettings.Baseline_VeryHard),
                (0.40, WaveSettings.Baseline_Hard)
            },
            ("C", Bulkhead.Overload) => new List<(double, WaveSettings)>
            {
                (1.00, WaveSettings.Baseline_VeryHard)
            },

            ("D", Bulkhead.Main) => new List<(double, WaveSettings)>
            {
                (0.60, WaveSettings.Baseline_VeryHard),
                (0.40, WaveSettings.Baseline_Hard)
            },
            ("D", Bulkhead.Extreme) => new List<(double, WaveSettings)>
            {
                (0.50, WaveSettings.Baseline_VeryHard),
                (0.50, WaveSettings.Surge_Easy)
            },
            ("D", Bulkhead.Overload) => new List<(double, WaveSettings)>
            {
                (0.40, WaveSettings.Baseline_VeryHard),
                (0.60, WaveSettings.Surge_Easy)
            },

            ("E", Bulkhead.Main) => new List<(double, WaveSettings)>
            {
                (0.50, WaveSettings.Baseline_VeryHard),
                (0.50, WaveSettings.Surge_Easy)
            },
            ("E", Bulkhead.Extreme) => new List<(double, WaveSettings)>
            {
                (0.40, WaveSettings.Baseline_VeryHard),
                (0.60, WaveSettings.Surge_Easy)
            },
            ("E", Bulkhead.Overload) => new List<(double, WaveSettings)>
            {
                (0.70, WaveSettings.Surge_Easy),
                (0.30, WaveSettings.Baseline_VeryHard)
            },

            _ => new List<(double, WaveSettings)> { (1.0, WaveSettings.Baseline_Normal) }
        });

        // Wave population — modifier precedence: Nightmares > InfectionHybrids > Chargers > Shadows > default
        if (population == null)
        {
            if (level.Settings.HasNightmares())
            {
                population = Generator.Select((level.Tier, director.Bulkhead) switch
                {
                    ("A" or "B", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (1.0, WavePopulation.Baseline_Nightmare)
                    },
                    ("A" or "B", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.Baseline_Nightmare),
                        (0.40, WavePopulation.Baseline_Nightmare_Hard)
                    },
                    ("A" or "B", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (1.0, WavePopulation.Baseline_Nightmare_Hard)
                    },

                    ("C", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.50, WavePopulation.Baseline_Nightmare),
                        (0.50, WavePopulation.Baseline_Nightmare_Hard)
                    },
                    ("C", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.Baseline_Nightmare_Hard),
                        (0.40, WavePopulation.OnlyNightmares)
                    },
                    ("C", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.OnlyNightmares),
                        (0.40, WavePopulation.Baseline_Nightmare_Hard)
                    },

                    ("D" or "E", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.50, WavePopulation.Baseline_Nightmare_Hard),
                        (0.50, WavePopulation.OnlyNightmares)
                    },
                    ("D" or "E", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.OnlyNightmares),
                        (0.40, WavePopulation.Baseline_Nightmare_Hard)
                    },
                    ("D" or "E", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (1.0, WavePopulation.OnlyNightmares)
                    },

                    _ => new List<(double, WavePopulation)> { (1.0, WavePopulation.Baseline_Nightmare) }
                });
            }
            else if (level.Settings.Modifiers.Contains(LevelModifiers.InfectionHybrids))
            {
                population = Generator.Select((level.Tier, director.Bulkhead) switch
                {
                    ("A" or "B", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.Baseline_InfectedHybrids),
                        (0.40, WavePopulation.Baseline_Infested)
                    },
                    ("A" or "B", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.50, WavePopulation.Baseline_InfectedHybrids),
                        (0.50, WavePopulation.OnlyInfectedHybrids)
                    },
                    ("A" or "B", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.OnlyInfectedHybrids),
                        (0.40, WavePopulation.Baseline_InfectedHybrids)
                    },

                    ("C", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.40, WavePopulation.Baseline_InfectedHybrids),
                        (0.40, WavePopulation.OnlyInfectedHybrids),
                        (0.20, WavePopulation.Baseline_Infested)
                    },
                    ("C", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.OnlyInfectedHybrids),
                        (0.40, WavePopulation.Baseline_InfectedHybrids)
                    },
                    ("C", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (0.70, WavePopulation.OnlyInfectedHybrids),
                        (0.30, WavePopulation.Baseline_Infested)
                    },

                    ("D" or "E", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.50, WavePopulation.OnlyInfectedHybrids),
                        (0.30, WavePopulation.Baseline_InfectedHybrids),
                        (0.20, WavePopulation.Baseline_Infested)
                    },
                    ("D" or "E", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.70, WavePopulation.OnlyInfectedHybrids),
                        (0.30, WavePopulation.Baseline_Infested)
                    },
                    ("D" or "E", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (1.0, WavePopulation.OnlyInfectedHybrids)
                    },

                    _ => new List<(double, WavePopulation)> { (1.0, WavePopulation.Baseline_InfectedHybrids) }
                });
            }
            else if (level.Settings.HasChargers())
            {
                population = Generator.Select((level.Tier, director.Bulkhead) switch
                {
                    ("A" or "B", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (1.0, WavePopulation.Baseline_Chargers)
                    },
                    ("A" or "B", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.Baseline_Chargers),
                        (0.40, WavePopulation.Baseline_Chargers_Hard)
                    },
                    ("A" or "B", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (0.50, WavePopulation.Baseline_Chargers_Hard),
                        (0.50, WavePopulation.OnlyChargers)
                    },

                    ("C", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.50, WavePopulation.Baseline_Chargers),
                        (0.50, WavePopulation.Baseline_Chargers_Hard)
                    },
                    ("C", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.Baseline_Chargers_Hard),
                        (0.40, WavePopulation.OnlyChargers)
                    },
                    ("C", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (0.50, WavePopulation.OnlyChargers),
                        (0.50, WavePopulation.Baseline_Chargers_Hard)
                    },

                    ("D" or "E", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.Baseline_Chargers_Hard),
                        (0.40, WavePopulation.OnlyChargers)
                    },
                    ("D" or "E", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.OnlyChargers),
                        (0.40, WavePopulation.Baseline_Chargers_Hard)
                    },
                    ("D" or "E", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (1.0, WavePopulation.OnlyChargers)
                    },

                    _ => new List<(double, WavePopulation)> { (1.0, WavePopulation.Baseline_Chargers) }
                });
            }
            else if (level.Settings.HasShadows())
            {
                population = Generator.Select((level.Tier, director.Bulkhead) switch
                {
                    ("A" or "B", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.Baseline_Shadows),
                        (0.40, WavePopulation.OnlyShadows)
                    },
                    ("A" or "B", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.40, WavePopulation.Baseline_Shadows),
                        (0.60, WavePopulation.OnlyShadows)
                    },
                    ("A" or "B", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.OnlyShadows),
                        (0.40, WavePopulation.Shadows_WithHybrids)
                    },

                    ("C", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.40, WavePopulation.Baseline_Shadows),
                        (0.40, WavePopulation.OnlyShadows),
                        (0.20, WavePopulation.Shadows_WithHybrids)
                    },
                    ("C", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.50, WavePopulation.OnlyShadows),
                        (0.50, WavePopulation.Shadows_WithHybrids)
                    },
                    ("C", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.Shadows_WithHybrids),
                        (0.40, WavePopulation.OnlyShadows)
                    },

                    ("D" or "E", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.40, WavePopulation.OnlyShadows),
                        (0.60, WavePopulation.Shadows_WithHybrids)
                    },
                    ("D" or "E", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.60, WavePopulation.Shadows_WithHybrids),
                        (0.40, WavePopulation.OnlyShadows)
                    },
                    ("D" or "E", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (1.0, WavePopulation.Shadows_WithHybrids)
                    },

                    _ => new List<(double, WavePopulation)> { (1.0, WavePopulation.Baseline_Shadows) }
                });
            }
            else
            {
                population = Generator.Select((level.Tier, director.Bulkhead) switch
                {
                    ("A", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.70, WavePopulation.Baseline),
                        (0.30, WavePopulation.Baseline_Infested)
                    },
                    ("A", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.50, WavePopulation.Baseline),
                        (0.50, WavePopulation.Baseline_Infested)
                    },
                    ("A", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (0.50, WavePopulation.Baseline_Infested),
                        (0.50, WavePopulation.Baseline_Chargers)
                    },

                    ("B", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.40, WavePopulation.Baseline),
                        (0.30, WavePopulation.Baseline_Infested),
                        (0.30, WavePopulation.Baseline_Chargers)
                    },
                    ("B", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.40, WavePopulation.Baseline_Infested),
                        (0.40, WavePopulation.Baseline_Chargers),
                        (0.20, WavePopulation.Baseline)
                    },
                    ("B", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (0.40, WavePopulation.Baseline_Infested),
                        (0.30, WavePopulation.Baseline_Chargers),
                        (0.30, WavePopulation.Baseline_Hybrids)
                    },

                    ("C", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.30, WavePopulation.Baseline_Infested),
                        (0.30, WavePopulation.Baseline_Chargers),
                        (0.30, WavePopulation.Baseline_Hybrids),
                        (0.10, WavePopulation.Baseline)
                    },
                    ("C", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.30, WavePopulation.Baseline_Infested),
                        (0.30, WavePopulation.Baseline_Chargers),
                        (0.40, WavePopulation.Baseline_Hybrids)
                    },
                    ("C", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (0.40, WavePopulation.Baseline_Hybrids),
                        (0.30, WavePopulation.Baseline_Chargers_Hard),
                        (0.30, WavePopulation.Baseline_Infested)
                    },

                    ("D", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.30, WavePopulation.Baseline_Infested),
                        (0.30, WavePopulation.Baseline_Chargers_Hard),
                        (0.30, WavePopulation.Baseline_Hybrids),
                        (0.10, WavePopulation.Baseline_Nightmare)
                    },
                    ("D", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.30, WavePopulation.Baseline_Chargers_Hard),
                        (0.30, WavePopulation.Baseline_Hybrids),
                        (0.25, WavePopulation.Baseline_Infested),
                        (0.15, WavePopulation.Baseline_Nightmare)
                    },
                    ("D", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (0.30, WavePopulation.Baseline_Chargers_Hard),
                        (0.30, WavePopulation.Baseline_Hybrids),
                        (0.25, WavePopulation.Baseline_Nightmare),
                        (0.15, WavePopulation.Baseline_Infested)
                    },

                    ("E", Bulkhead.Main) => new List<(double, WavePopulation)>
                    {
                        (0.25, WavePopulation.Baseline_Chargers_Hard),
                        (0.25, WavePopulation.Baseline_Hybrids),
                        (0.30, WavePopulation.Baseline_Nightmare),
                        (0.20, WavePopulation.Baseline_Infested)
                    },
                    ("E", Bulkhead.Extreme) => new List<(double, WavePopulation)>
                    {
                        (0.35, WavePopulation.Baseline_Nightmare),
                        (0.25, WavePopulation.Baseline_Chargers_Hard),
                        (0.25, WavePopulation.Baseline_Hybrids),
                        (0.15, WavePopulation.Baseline_Infested)
                    },
                    ("E", Bulkhead.Overload) => new List<(double, WavePopulation)>
                    {
                        (0.35, WavePopulation.Baseline_Nightmare_Hard),
                        (0.25, WavePopulation.Baseline_Chargers_Hard),
                        (0.25, WavePopulation.Baseline_Hybrids),
                        (0.15, WavePopulation.Baseline_Infested)
                    },

                    _ => new List<(double, WavePopulation)> { (1.0, WavePopulation.Baseline) }
                });
            }
        }

        endZone.Alarm = ChainedPuzzle.FindOrPersist(puzzle with
        {
            Population = population,
            Settings = settings
        });

        endZone.RollTravelAlarmModifiers(endZone.Alarm);

        Plugin.Logger.LogDebug($"Added Travel Scan challenge: zone = {end}, " +
                               $"scan = {endZone.Alarm.Puzzle.First().PuzzleType}, " +
                               $"settings = {endZone.Alarm.Settings} ");

        return (end, endZone);
    }

    #endregion

    #region Apex Alarms
    /// <summary>
    /// Add a BIG alarm in a big room that will be challenging to beat.
    ///
    /// It may be desirable to increase the resources that go into the zone for higher tier
    /// alarms. Especially for harder enemies such as Nightmare enemies that require a lot
    /// of ammo and tool to clear. Resourcing is left entirely up to the calling site.
    /// </summary>
    /// <param name="lockedNode"></param>
    /// <param name="population"></param>
    /// <param name="settings"></param>
    public void AddApexAlarm(
        ZoneNode lockedNode,
        WavePopulation? population = null,
        WaveSettings? settings = null)
    {
        var lockedZone = planner.GetZone(lockedNode);
        var setupish = planner.GetBuildFrom(lockedNode);

        if (setupish == null)
        {
            Plugin.Logger.LogWarning($"AddGeneratorPuzzle() returned early due to missing zones: locked={lockedNode}");
            return;
        }

        var setupNode = (ZoneNode)setupish;
        var setupZone = planner.GetZone(setupNode);

        if (lockedZone == null || setupZone == null)
        {
            Plugin.Logger.LogWarning($"AddGeneratorPuzzle() returned early due to missing zones: locked={lockedZone}");
            return;
        }

        setupNode = planner.UpdateNode(setupNode with { MaxConnections = 3 });
        setupZone.GenKingOfTheHillGeomorph();

        // We want a side spawn room to make it basically impossible to C-foam hold this alarm
        // NOTE: the side spawn room CAN have blood doors roll on it!
        var (sideSpawn, sideSpawnZone) = AddZone(
            setupNode,
            new ZoneNode
            {
                Branch = "apex_spawn",
                MaxConnections = 0,
                Tags = new Tags("no_enemies")
            });

        sideSpawn = level.GenMultiRoomSpawnGeomorph(sideSpawn);
        sideSpawnZone.ProgressionPuzzleToEnter = ProgressionPuzzle.Locked;

        Plugin.Logger.LogDebug($"Created multiroom spawn: {sideSpawn}");

        ConfigureApexAlarm(setupZone, lockedZone, population, settings);

        // Force open the side room
        lockedZone.EventsOnDoorScanStart.AddOpenDoor(director.Bulkhead, sideSpawn.ZoneNumber);
    }

    /// <summary>
    /// Adds an Apex Alarm to a door, this does not modify the source zone at all. Good for
    /// certain objectives where we already have the start zone setup for something else.
    /// </summary>
    /// <param name="start"></param>
    /// <param name="population"></param>
    /// <param name="settings"></param>
    /// <returns></returns>
    public (ZoneNode, Zone) AddApexAlarmZone(
        ZoneNode start,
        WavePopulation? population = null,
        WaveSettings? settings = null)
    {
        var startZone = planner.GetZone(start);

        if (startZone == null)
        {
            Plugin.Logger.LogWarning($"AddApexAlarmZone() returned early due to missing zones: startZone={startZone}");
            throw new ArgumentException("Missing zone for ZoneNode");
        }

        var (end, endZone) = AddZone(start, new ZoneNode());

        ConfigureApexAlarm(startZone, endZone, population, settings);

        return (end, endZone);
    }

    private void ConfigureApexAlarm(Zone source, Zone target, WavePopulation? population, WaveSettings? settings)
    {
        source.AmmoPacks += 3.0;
        source.ToolPacks += 2.0;

        var puzzle = director.Tier switch
        {
            "A" => ChainedPuzzle.AlarmClass8,
            "B" => ChainedPuzzle.AlarmClass9,
            "C" => ChainedPuzzle.AlarmClass10,
            "D" => ChainedPuzzle.AlarmClass11,
            "E" => ChainedPuzzle.AlarmClass12,

            _ => ChainedPuzzle.AlarmClass10,
        };

        target.SecurityGateToEnter = SecurityGate.Apex;
        target.Alarm = ChainedPuzzle.FindOrPersist(puzzle with
        {
            Population = population ?? puzzle.Population,
            Settings = settings ?? puzzle.Settings
        });
    }

    /// <summary>
    /// Works somewhat like adding an Apex alarm except here we look to add a pretty difficult
    /// alarm from the scan list
    /// </summary>
    public void AddHardAlarm(
        ZoneNode lockedNode,
        WavePopulation? population = null,
        WaveSettings? settings = null)
    {
        var lockedZone = planner.GetZone(lockedNode);
        var setupish = planner.GetBuildFrom(lockedNode);

        if (setupish == null)
        {
            Plugin.Logger.LogWarning($"AddHardAlarm() returned early: missing setup zone for locked={lockedNode}");
            return;
        }

        var setupNode = (ZoneNode)setupish;
        var setupZone = planner.GetZone(setupNode);

        if (lockedZone == null || setupZone == null)
        {
            Plugin.Logger.LogWarning($"AddHardAlarm() returned early: missing zones locked={lockedZone}");
            return;
        }

        setupNode = level.GenHubGeomorph(setupNode);

        var puzzle = director.Tier switch
        {
            "A" => ChainedPuzzle.AlarmClass3_Mixed,
            "B" => ChainedPuzzle.AlarmClass4_Mixed,
            "C" => ChainedPuzzle.AlarmClass5_Mixed,
            "D" => ChainedPuzzle.AlarmClass6_Mixed,
            "E" => ChainedPuzzle.AlarmClass7_Mixed,
            _   => ChainedPuzzle.AlarmClass5_Mixed,
        };

        if (population == null)
        {
            population = WavePopulation.Baseline;
            if (level.Settings.HasShadows())
                population = Generator.Flip(0.6) ? WavePopulation.OnlyShadows : WavePopulation.Baseline_Shadows;
            if (level.Settings.HasChargers())
                population = WavePopulation.Baseline_Chargers;
            else if (level.Settings.HasFlyers())
                population = WavePopulation.Baseline_Flyers;
        }

        lockedZone.SecurityGateToEnter = SecurityGate.Security;
        lockedZone.Alarm = ChainedPuzzle.FindOrPersist(puzzle with
        {
            Population = population ?? puzzle.Population,
            Settings = settings ?? puzzle.Settings
        });

        var clearTime = puzzle.ClearTime();

        var surprise1 = clearTime * 0.35;
        lockedZone.EventsOnDoorScanStart
            .AddSound(Sound.SheetMetalLand, surprise1)
            .AddMessage(":://WARNING - Biosign spike detected", surprise1 + 2.0);

        var surpriseWaveSettings = director.Tier switch
        {
            "A" => WaveSettings.SingleWave_12pts,
            "B" => WaveSettings.SingleWave_16pts,
            "C" => WaveSettings.SingleWave_20pts,
            "D" => WaveSettings.SingleWave_20pts,
            "E" => WaveSettings.SingleWave_28pts,
            _   => WaveSettings.SingleWave_16pts,
        };
        lockedZone.EventsOnDoorScanStart.AddSpawnWave(
            new GenericWave { Settings = surpriseWaveSettings, Population = population },
            surprise1 + 5.0);

        var surprise2 = clearTime * 0.70;
        lockedZone.EventsOnDoorScanStart
            .AddLightsOff(surprise2)
            .AddSpawnWave(
                new GenericWave { Settings = surpriseWaveSettings, Population = population },
                surprise2 + 3.0);
        lockedZone.EventsOnDoorScanDone
            .AddLightsOn(1.0);
    }
    #endregion

    #region Extract forward

    /// <summary>
    /// Adds a branch going forward with the last zone being a forward extract
    /// </summary>
    /// <param name="start"></param>
    /// <returns></returns>
    public ZoneNode AddForwardExtract(ZoneNode start, int preludeZones = 0)
    {
        var nodes = AddBranch_Forward(start, 1 + preludeZones);

        var exit = nodes.Last();
        exit = level.GenExitGeomorph(exit);

        return exit;
    }

    #endregion

    #region Boss Zone
    /// <summary>
    /// Adds a progressively harder boss fight to a room
    ///
    /// Note: This excludes the MegaMom boss fight. There's a separate method if you want mega mom
    /// </summary>
    /// <param name="bossNode"></param>
    public ZoneNode AddAlignedBoss(ZoneNode bossNode)
    {
        var zone = planner.GetZone(bossNode);

        if (zone == null)
        {
            Plugin.Logger.LogDebug($"Skipping adding boss zone as zone is null: {bossNode}");
            return bossNode;
        }

        bossNode = level.GenBossGeomorph(bossNode);

        // Disable any scouts on anything except E-tier
        if (level.Tier != "E")
            bossNode = planner.UpdateNode(bossNode with { Tags = bossNode.Tags.Extend("no_scouts") });

        // Disable blood doors
        if (level.Tier != "D" && level.Tier != "E")
            bossNode = planner.UpdateNode(bossNode with { Tags = bossNode.Tags.Extend("no_blood_door") });

        Plugin.Logger.LogInfo($"Added aligned boss fight, Zone = {bossNode}");

        switch (level.Tier)
        {
            case "A":
            {
                // TODO: still need to add more or just balance more
                bossNode = planner.UpdateNode(bossNode with { Tags = bossNode.Tags.Extend("no_enemies") });

                Generator.SelectRun(new List<(double, Action)>
                {
                    // Single mother
                    (0.4, () =>
                    {
                        zone.EnemySpawningInZone.Add(EnemySpawningData.Mother_AlignedSpawn with { Points = 10 });

                        SetMotherVibe(zone, 150);
                    }),

                    // Double pouncer
                    (0.6, () =>
                    {
                        zone.EnemySpawningInZone.Add(EnemySpawningData.Pouncer_AlignedSpawn with { Points = 4 });
                        zone.EnemySpawningInZone.Add(EnemySpawningData.Pouncer_AlignedSpawn1 with { Points = 4 });
                    }),
                });
                break;
            }

            case "B":
            {
                // TODO: still need to add more
                Generator.SelectRun(new List<(double, Action)>
                {
                    // Single mother
                    (0.6, () =>
                    {
                        zone.EnemySpawningInZone.Add(EnemySpawningData.Mother_AlignedSpawn with { Points = 10 });

                        SetMotherVibe(zone);
                    }),

                    // Triple pouncer
                    (0.4, () =>
                    {
                        // Only two align markers to go around, the third roams
                        zone.EnemySpawningInZone.Add(EnemySpawningData.Pouncer_AlignedSpawn with { Points = 4 });
                        zone.EnemySpawningInZone.Add(EnemySpawningData.Pouncer_AlignedSpawn1 with { Points = 4 });
                        zone.EnemySpawningInZone.Add(EnemySpawningData.Pouncer with { Points = 4 });
                    }),
                });
                break;
            }

            case "C":
            {
                // TODO: still need to add more
                Generator.SelectRun(new List<(double, Action)>
                {
                    // Single mother
                    (0.4, () =>
                    {
                        zone.EnemySpawningInZone.Add(EnemySpawningData.Mother with { Points = 10 });

                        SetMotherVibe(zone);
                    }),

                    // // Mother and Pouncer
                    // (0.2, () =>
                    // {
                    //     zone.EnemySpawningInZone.Add(EnemySpawningData.Pouncer with { Points = 4 });
                    //     zone.EnemySpawningInZone.Add(EnemySpawningData.Mother_AlignedSpawn with { Points = 10 });
                    //
                    //     SetMotherVibe(zone);
                    // }),

                    // // Tank + pouncer with lots of spitters
                    // (0.4, () =>
                    // {
                    //     zone.EnemySpawningInZone.Add(EnemySpawningData.Tank_AlignedSpawn with { Points = 10 });
                    //     zone.EnemySpawningInZone.Add(EnemySpawningData.Pouncer with { Points = 4 });
                    //
                    //     SetInfectionVibe(zone, 200);
                    // }),
                });
                break;
            }

            case "D":
            {
                // TODO: still need to add more
                Generator.SelectRun(new List<(double, Action)>
                {
                    // PMother
                    (0.4, () =>
                    {
                        zone.EnemySpawningInZone.Add(EnemySpawningData.PMother_AlignedSpawn with { Points = 10 });

                        SetMotherVibe(zone);
                    }),
                });
                break;
            }

            case "E":
            {
                // Done for now
                Generator.SelectRun(new List<(double, Action)>
                {
                    // Tank + pouncer with lots of spitters
                    (0.35, () =>
                    {
                        zone.EnemySpawningInZone.Add(EnemySpawningData.Tank_AlignedSpawn with { Points = 10 });
                        zone.EnemySpawningInZone.Add(EnemySpawningData.Pouncer_AlignedSpawn1 with { Points = 4 });

                        SetInfectionVibe(zone, 200);
                    }),

                    // Triple Potato + Tank
                    // Also probably very hard
                    (0.25, () =>
                    {
                        zone.EnemySpawningInZone.Add(EnemySpawningData.Tank_AlignedSpawn with { Points = 10 });
                        // Deliberately not aligned. 30 points of potato is three separate
                        // groups of one, so aligning would stack all three on one marker --
                        // and placements cap spawn count, so two would silently never spawn.
                        zone.EnemySpawningInZone.Add(EnemySpawningData.TankPotato with { Points = 30 });

                        zone.LightSettings = Lights.Light.Pitch_black_1;

                        zone.AmmoPacks += 4;

                        zone.StaticSpawnDataContainers.Add(
                            new StaticSpawnDataContainer { Count = 50, Unit = StaticSpawnUnit.Corpses });
                    }),

                    // Tank & PMother
                    (0.25, () =>
                    {
                        // Mother on the first align marker, tank on the second
                        zone.EnemySpawningInZone.Add(EnemySpawningData.PMother_AlignedSpawn with { Points = 10 });
                        zone.EnemySpawningInZone.Add(EnemySpawningData.Tank_AlignedSpawn1 with { Points = 10 });

                        SetMotherVibe(zone, 250);

                        zone.AmmoPacks += 6;
                        zone.ToolPacks += 2;
                    })
                });
                break;
            }
        }

        return bossNode;
    }

    /// <summary>
    /// Higher level method for AddAlignedBoss(). This sets up the fight for being hibernation
    /// </summary>
    /// <param name="bossNode"></param>
    /// <returns></returns>
    public ZoneNode AddAlignedBoss_Hibernate(ZoneNode bossNode)
    {
        bossNode = AddAlignedBoss(bossNode);

        var zone = planner.GetZone(bossNode)!;

        zone.EventsOnOpenDoor.AddSound(Sound.TenseRevelation, 2.0);

        return bossNode;
    }

    /// <summary>
    /// This wakes up the room on opening the door
    /// </summary>
    /// <param name="bossNode"></param>
    /// <returns></returns>
    public ZoneNode AddAlignedBoss_WakeOnOpen(ZoneNode bossNode)
    {
        bossNode = AddAlignedBoss(bossNode);

        var zone = planner.GetZone(bossNode)!;

        zone.EventsOnOpenDoor
            .AddAlertEnemies(bossNode.Bulkhead, bossNode.ZoneNumber, 0.2)
            .AddSound(Sound.BossRoar);

        return bossNode;
    }

    /// <summary>
    /// Adds a MegaMom sleeping boss fight to the target bossNode.
    ///
    /// The MegaMom boss fight is probably the hardest boss fight in the game. The number of
    /// enemies MegaMom can spawn can be _a lot_ and she also has a huge health pool.
    /// </summary>
    /// <param name="bossNode"></param>
    public void AddAlignedBossFight_MegaMom(
        ZoneNode bossNode,
        ICollection<WardenObjectiveEvent>? onDeathEvents = null)
    {
        var zone = planner.GetZone(bossNode);

        if (zone == null)
        {
            Plugin.Logger.LogDebug($"Skipping adding boss zone as zone is null: {bossNode}");
            return;
        }

        // We pick the specific tiles we want ourselves
        (zone.SubComplex, zone.CustomGeomorph, zone.Coverage) = Complex switch
        {
            Complex.Mining => (SubComplex.Refinery, "Assets/AssetPrefabs/Complex/Mining/Geomorphs/Refinery/geo_64x64_mining_refinery_X_HA_06.prefab", new CoverageMinMax { Min = 30, Max = 70 }),
            Complex.Tech => (SubComplex.Lab, "Assets/AssetPrefabs/Complex/Tech/Geomorphs/geo_64x64_tech_lab_hub_HA_01_R3D1.prefab", new CoverageMinMax { Min = 30, Max = 40 }),
            Complex.Service => Generator.Pick(new List<(SubComplex, string, CoverageMinMax)>
            {
                (SubComplex.Floodways, "Assets/AssetPrefabs/Complex/Service/Geomorphs/Maintenance/geo_64x64_service_floodways_hub_HA_03_V2.prefab", new CoverageMinMax { Min = 50, Max = 75 }),

                // --- MOD Geomorphs ---
                // donan3967
                (SubComplex.Floodways, "Assets/geo_64x64_service_floodways_boss_hub_DS_01.prefab", new CoverageMinMax { Min = 30, Max = 40 }),
            }),
        };

        // Only allow connecting forwards
        bossNode = planner.UpdateNode(bossNode with { MaxConnections = 1 });

        zone.EventsOnOpenDoor
            .AddSound(Sound.TenseRevelation, 2.0)
            .AddAlertEnemies(bossNode.Bulkhead, bossNode.ZoneNumber, Generator.Between(10, 12));

        // Disable any scouts on anything except E-tier
        if (level.Tier != "E")
            bossNode = planner.UpdateNode(bossNode with { Tags = bossNode.Tags.Extend("no_scouts") });

        // Disable blood doors and don't roll enemies
        // We still add some enemies later
        bossNode = planner.UpdateNode(bossNode with
        {
            Tags = bossNode.Tags.Extend("no_blood_door", "no_enemies", "boss_megamom")
        });

        zone.EnemySpawningInZone.Add(EnemySpawningData.MegaMother_AlignedSpawn with { Points = 40 });

        // Some small enemies
        zone.EnemySpawningInZone.Add(EnemySpawningData.Baby with { Points = 10 });
        zone.EnemySpawningInZone.Add(EnemySpawningData.Striker with { Points = 5 });
        zone.EnemySpawningInZone.Add(EnemySpawningData.Shooter with { Points = 5 });

        SetMotherVibe(zone, 300);

        // We need more resources
        zone.AmmoPacks += 12;
        zone.ToolPacks += 4;

        // if (onDeathEvents is not null)
        if (onDeathEvents is not null && onDeathEvents.Any())
            level.EOS_EventsOnBossDeath.Definitions.Add(
                new EventsOnBossDeath
                {
                    ZoneNumber = bossNode.ZoneNumber,
                    Bulkhead = bossNode.Bulkhead,
                    PersistentIds = new()
                    {
                        Enemy_New.MegaMother.PersistentId
                    },
                    Events = onDeathEvents.ToList()
                });

        Plugin.Logger.LogInfo($"Added megamom fight, Zone = {bossNode}");

        #region Warden Intel Messages
        level.ElevatorDropWardenIntel.Add((Generator.Between(1, 5), Generator.Draw(new List<string>
        {
            ">... A nest?\r\n>... We have no choice. <color=red><size=200%>She's waiting.</size></color>\n>... Why... why?",
            ">... [wet breathing]\r\n>... That's not the fog. That's her.\r\n>... <size=200%><color=red>She's right through that wall!</color></size>",
            ">... <size=200%><color=red>Do you hear that dripping?</color></size>\r\n>... The whole floor is soft. It's all sacs.\r\n>... Don't step on them. Please don't step on them.",
            ">... The walls are moving.\r\n>... <size=200%><color=red>No. The walls are her.</color></size>\r\n>... Oh god, how big is she...",
            ">... [shrieking]\r\n>... <size=200%><color=red>She's birthing again!</color></size>\r\n>... They're crawling out of her, they just keep coming!",
            ">... How many is that now?\r\n>... I stopped counting after twenty.\r\n>... <size=200%><color=red>She doesn't stop. She never stops.</color></size>",
            ">... <size=200%><color=red>Get out of the nest!</color></size>\r\n>... I can't, they're between me and the door!\r\n>... [screaming]",
            ">... The last squad came through here.\r\n>... <size=200%><color=red>Their gear is in the eggs.</color></size>\r\n>... So are they.",
            ">... [low moaning]\r\n>... She knows we're here. She's been listening this whole time.\r\n>... <size=200%><color=red>Kill the lights. KILL THEM.</color></size>",
            ">... Focus her, forget the little ones!\r\n>... There are too many little ones!\r\n>... <size=200%><color=red>Then we die in here!</color></size>",
            ">... <size=200%><color=red>She's screaming again!</color></size>\r\n>... My ears, I can't, I can't think-\r\n>... [ringing]",
            ">... Something crunched under my boot.\r\n>... <size=200%><color=red>Don't look down.</color></size>\r\n>... I looked down.",
            ">... The room is warm. Why is it warm?\r\n>... Everything in here is breathing.\r\n>... <size=200%><color=red>We're standing inside her.</color></size>",
            ">... These ones are smaller than the last.\r\n>... <size=200%><color=red>That means fresh. That means she just made them.</color></size>\r\n>... [scrabbling]",
            ">... <size=200%><color=red>Cut the sacs off the walls first!</color></size>\r\n>... There are hundreds of them.\r\n>... Then we better start now.",
            ">... I've got her in the light.\r\n>... She fills the whole pit. All of it.\r\n>... <size=200%><color=red>Turn it off. Turn it off!</color></size>",
            ">... [dragging]\r\n>... She has him. She's pulling him in-\r\n>... <size=200%><color=red>Shoot the arms! SHOOT THE ARMS!</color></size>",
            ">... Ammo check.\r\n>... <size=200%><color=red>Between all of us? Not enough for her.</color></size>\r\n>... Not even close.",
            ">... She stopped screaming.\r\n>... That's worse. That is so much worse.\r\n>... <size=200%><color=red>Where did she go?!</color></size>",
            ">... <size=200%><color=red>Everything in this room came out of her.</color></size>\r\n>... The floor, the mounds, all of it.\r\n>... [retching]",
        }))!);
        #endregion
    }
    #endregion

    #region Sleeping Enemy Zone

    /// <summary>
    /// Adds a tough infested sleeper hub zone
    /// </summary>
    /// <param name="node"></param>
    public ZoneNode AddStealth_Infested(ZoneNode node)
    {
        var zone = planner.GetZone(node);

        if (zone == null)
        {
            Plugin.Logger.LogDebug($"Skipping adding infested sleeper zone as zone is null: {node}");
            return node;
        }

        node = planner.UpdateNode(node with { Tags = node.Tags.Extend("no_enemies")});

        SetInfestedVibe(zone);

        zone.EnemySpawningInZone.Add(EnemySpawningData.StrikerInfested with
        {
            Points = level.Tier switch
            {
                "A" => 15,
                "B" => 20,
                "C" => 25,
                "D" => 30,
                "E" => 35,

                _ => 15
            }
        });

        return node;
    }

    /// <summary>
    /// Adds a respawn zone where enemies will continuously respawn from sacks.
    /// Players must clear the zone and move on, as enemies will keep coming back.
    /// </summary>
    /// <param name="node">The zone node to configure</param>
    /// <param name="enemyData">Optional custom enemy spawning data. Defaults to tier-appropriate enemies.</param>
    /// <param name="respawnSacks">Optional override for respawn sack count. Defaults to tier-appropriate value.</param>
    /// <returns>The updated zone node</returns>
    public ZoneNode AddStealth_RespawnZone(
        ZoneNode node,
        EnemySpawningData? enemyData = null,
        int? respawnSacks = null)
    {
        var zone = planner.GetZone(node);

        if (zone == null)
        {
            Plugin.Logger.LogDebug($"Skipping adding respawn zone as zone is null: {node}");
            return node;
        }

        // Prevent normal enemy rolling
        node = planner.AddTags(node, "no_enemies");

        // Get tier-appropriate defaults
        var (defaultPoints, defaultSacks, timeInterval) = level.Tier switch
        {
            "A" => (15, 20, 12.0),
            "B" => (20, 30, 11.0),
            "C" => (25, 40, 10.0),
            "D" => (30, 50, 9.0),
            "E" => (35, 60, 8.0),
            _ => (15, 20, 12.0)
        };

        // Enable respawning
        zone.EnemyRespawning = true;
        zone.EnemyRespawnTimeInterval = timeInterval;

        // Set respawn vibe (lighting + sacks)
        SetRespawnVibe(zone, respawnSacks ?? defaultSacks);

        // Add hibernating enemies
        var spawningData = enemyData ?? (level.Tier switch
        {
            "A" => EnemySpawningData.TierA,
            "B" => EnemySpawningData.TierB,
            "C" => EnemySpawningData.TierC,
            "D" => EnemySpawningData.TierD,
            "E" => EnemySpawningData.TierE,
            _ => EnemySpawningData.TierA
        });

        zone.EnemySpawningInZone.Add(spawningData with { Points = defaultPoints });

        return node;
    }

    #endregion

    #region Scout Zones

    /// <summary>
    /// Sets up a zone to spawn a bunch of scouts that must be cleared
    /// </summary>
    /// <param name="zone"></param>
    public ZoneNode AddScoutRoom(ZoneNode node)
    {
        var zone = planner.GetZone(node);

        if (zone == null)
        {
            Plugin.Logger.LogDebug($"Skipping adding boss zone as zone is null: {node}");
            return node;
        }

        // Prevent normal enemy spawning
        node = planner.UpdateNode(node with { Tags = node.Tags.Extend("no_enemies", "no_scouts") });

        // Set a big open geomorph
        node = level.GenHubGeomorph(node);

        zone.EnemySpawningInZone.Add(EnemySpawningData.Scout with
        {
            Points = level.Tier switch
            {
                "A" => 15,
                "B" => 20,
                "C" => 25,
                "D" => 30,
                "E" => 40
            }
        });

        return node;
    }

    #endregion

    #region Error alarms
    /// <summary>
    /// Adds an error alarm (or desired otherwise alarm) to the locked node and also sets up
    /// the turn-off alarms terminal if it's passed in
    ///
    /// This is now a manually set up process
    ///
    /// Error alarm door text should read:
    /// ```
    /// START SECURITY SCAN SEQUENCE <color=red>[WARNING:CLASS ://ERROR! ALARM DETECTED] DEACTIVATE ALARM ON <color=orange>TERMINAL_123</color></color>
    /// ```
    ///
    /// Command to turn off alarms:
    /// ```
    /// DEACTIVATE_ALARMS    Terminates any active alarms linked to this terminal.
    /// ```
    /// </summary>
    /// <param name="lockedNode"></param>
    /// <param name="terminalNode"></param>
    /// /// <param name="puzzle"></param>
    public void AddErrorAlarm(
        ZoneNode lockedNode,
        ZoneNode? terminalish,
        WaveSettings? settings,
        WavePopulation? population)
    {
        var lockedZone = planner.GetZone(lockedNode);
        var setupish = planner.GetBuildFrom(lockedNode);

        if (setupish == null)
        {
            Plugin.Logger.LogWarning($"AddGeneratorPuzzle() returned early due to missing zones: locked={lockedNode} terminal={terminalish}");
            return;
        }

        var setupNode = (ZoneNode)setupish;
        var setupZone = planner.GetZone(setupNode);

        if (lockedZone == null || setupZone == null)
        {
            Plugin.Logger.LogWarning($"AddGeneratorPuzzle() returned early due to missing zones: locked={lockedZone} terminal={terminalish}");
            return;
        }

        // Signatures that add their own wave or environment pressure step the top-end
        // error wave down one notch so the two pressure sources don't stack.
        // StartWithInfection is a static handicap and keeps the full-strength error.
        // See docs/dev/e-tier-difficulty.md, B1 guardrail.
        if (level.Settings.Signature is LevelSignature.Stalker or LevelSignature.BossAlarm
                or LevelSignature.CyclingFog or LevelSignature.UpkeepProtocol
            && settings == WaveSettings.Error_VeryHard)
            settings = WaveSettings.Error_Hard;

        // We use a template error alarm to provide the correct scan, but it doesn't trigger any waves
        lockedZone.Alarm = ChainedPuzzle.AlarmError_Template;
        lockedZone.SecurityGateToEnter = SecurityGate.Security;
        level.Settings.ErrorAlarmZones.Add(lockedNode);

        lockedZone.EventsOnDoorScanStart
            .AddSound(Sound.Alarms_Error_AmbientLoop, 1.0)
            .AddSpawnWave(new GenericWave
            {
                Settings = settings ?? WaveSettings.Error_Easy,
                Population = population ?? WavePopulation.Baseline,
                TriggerAlarm = true
            }, 1.0, "error_alarms");

        // Custom door message
        var customDoor = new Custom.AutogenRundown.SecurityDoors.SecurityDoor()
        {
            Bulkhead = director.Bulkhead,
            Dimension = lockedNode.Dimension,
            ZoneNumber = lockedNode.ZoneNumber,
            InteractionMessage = "START SECURITY SCAN SEQUENCE <color=red>[WARNING:CLASS ://ERROR! ALARM DETECTED]</color>"
        };

        // Set the turnoff code (if we have it)
        if (terminalish == null)
        {
            level.SecurityDoors.Doors.Add(customDoor);

            Plugin.Logger.LogDebug($"Custom Error Alarm: director bulkhead = {director.Bulkhead}, " +
                                   $"lockedNode = {lockedNode},\n" +
                                   $"Wave settings = {settings},\n" +
                                   $"Wave population = {population}");

            return;
        }

        var terminalNode = (ZoneNode)terminalish;
        var terminalZone = planner.GetZone(terminalNode)!;
        var terminalPlacement = new TerminalPlacement { PlacementWeights = ZonePlacementWeights.NotAtStart };

        Plugin.Logger.LogDebug($"Custom Error Alarm: director bulkhead = {director.Bulkhead},\n" +
                               $"lockedNode = {lockedNode},\n" +
                               $"terminalNode = {terminalNode},\n" +
                               $"Wave settings = {settings},\n" +
                               $"Wave population = {population}");

        if (terminalZone.TerminalPlacements.Any())
            terminalPlacement = terminalZone.TerminalPlacements.First();

        var commandEvents = new List<WardenObjectiveEvent>()
            .AddTurnOffAlarms(9.5, "error_alarms")
            .AddSound(Sound.Alarms_Error_AmbientStop, 10)
            .ToList();

        // UpkeepProtocol owns the CustomHudText widget's slot: showing (or hiding) the
        // banner would silently kill the upkeep countdown, so those levels get a one-shot
        // fly-in message instead of a persistent banner and skip the removal.
        // TODO: check this, I'm not sure it's right
        if (level.Settings.Signature != LevelSignature.UpkeepProtocol)
            commandEvents.RemoveCustomHudText(10);

        terminalPlacement.UniqueCommands.Add(
            new CustomTerminalCommand
            {
                Command = "DEACTIVATE_ALARMS",
                CommandDesc = new Text("Terminates any active error alarms linked to this terminal"),
                CommandEvents = commandEvents,
                PostCommandOutputs = new List<TerminalOutput>
                {
                    new()
                    {
                        Output = "Executing alarm-shutdown protocol...",
                        Type = LineType.SpinningWaitNoDone,
                        Time = 2.5
                    },
                    new()
                    {
                        Output = "Connecting to active error alarm systems",
                        Type = LineType.Normal,
                        Time = 2.0
                    },
                    new()
                    {
                        Output = "Confirming valid terminal ID",
                        Type = LineType.Normal,
                        Time = 1.5
                    },
                    new()
                    {
                        Output = "Shutting down alarms",
                        Type = LineType.SpinningWaitDone,
                        Time = 3.0
                    },
                    new()
                    {
                        Output = "Alarms shut down.",
                        Type = LineType.Normal,
                        Time = 1.0
                    },
                },
            });

        // TODO: support other dimensions
        var terminalSerial = Lore.TerminalSerial(DimensionIndex.Reality, terminalNode.Bulkhead, terminalNode.ZoneNumber);

        customDoor.InteractionMessage += $"<color=red> DEACTIVATE ALARM ON {terminalSerial}</color>";

        if (level.Settings.Signature == LevelSignature.UpkeepProtocol)
            lockedZone.EventsOnDoorScanStart.AddMessage($"<color=red>Deactivate alarm on {terminalSerial}</color>");
        else
            lockedZone.EventsOnDoorScanStart.AddCustomHudText($"<color=red>Deactivate alarm on {terminalSerial}</color>");

        level.SecurityDoors.Doors.Add(customDoor);

        // Unlock the turn-off zone door when the alarm door has opened.
        lockedZone.EventsOnDoorScanDone.AddUnlockDoor(director.Bulkhead, terminalNode.ZoneNumber);
    }


    /// <summary>
    ///
    /// </summary>
    /// <param name="lockedNode"></param>
    /// <param name="terminalish"></param>
    /// <param name="settings"></param>
    /// <param name="population"></param>
    public void AddApexErrorAlarm(ZoneNode lockedNode,
        ZoneNode? terminalish,
        WaveSettings? settings,
        WavePopulation? population,
        double spawnDelay = 1.0)
    {
        var lockedZone = planner.GetZone(lockedNode);
        var setupish = planner.GetBuildFrom(lockedNode);

        if (setupish == null)
        {
            Plugin.Logger.LogWarning($"AddGeneratorPuzzle() returned early due to missing zones: locked={lockedNode} terminal={terminalish}");
            return;
        }

        var setupNode = (ZoneNode)setupish;
        var setupZone = planner.GetZone(setupNode);

        if (lockedZone == null || setupZone == null)
        {
            Plugin.Logger.LogWarning($"AddGeneratorPuzzle() returned early due to missing zones: locked={lockedZone} terminal={terminalish}");
            return;
        }

        // We use a template error alarm to provide the correct scan, but it doesn't trigger any waves
        lockedZone.Alarm = ChainedPuzzle.AlarmError_Template;
        lockedZone.SecurityGateToEnter = SecurityGate.Apex;
        level.Settings.ErrorAlarmZones.Add(lockedNode);

        // The BossAlarm signature already streams a level-wide boss error; don't default the
        // apex alarm to a second boss stream.
        if (level.Settings.Signature == LevelSignature.BossAlarm)
        {
            settings ??= WaveSettings.Error_Hard;
            population ??= WavePopulation.Baseline;
        }

        lockedZone.EventsOnDoorScanStart
            .AddSound(Sound.Alarms_Error_AmbientLoop, 1.0)
            .AddSpawnWave(new GenericWave
            {
                Settings = settings ?? WaveSettings.Error_Boss_Hard,
                Population = population ?? WavePopulation.SingleEnemy_Tank,
                TriggerAlarm = true
            }, spawnDelay, "apex_error_alarms");

        // Custom door message
        var customDoor = new Custom.AutogenRundown.SecurityDoors.SecurityDoor
        {
            Bulkhead = director.Bulkhead,
            Dimension = lockedNode.Dimension,
            ZoneNumber = lockedNode.ZoneNumber,
            // <color=purple>[</color><color=#ff00ffff>APEX</color><color=purple>]</color>
            InteractionMessage = "START SECURITY SCAN SEQUENCE <color=red>[WARNING:<color=#ff00ffff>[APEX]</color> ://ERROR! ALARM DETECTED]</color>"
        };

        level.MarkAsBossErrorAlarm();

        Plugin.Logger.LogDebug($"Adding Apex Error alarm for: {lockedNode} (terminal = {terminalish})");

        // Set the turnoff code (if we have it)
        if (terminalish == null)
        {
            level.SecurityDoors.Doors.Add(customDoor);
            return;
        }

        var terminalNode = (ZoneNode)terminalish;
        var terminalZone = planner.GetZone(terminalNode);
        var terminalPlacement = new TerminalPlacement { PlacementWeights = ZonePlacementWeights.NotAtStart };

        if (terminalZone.TerminalPlacements.Any())
            terminalPlacement = terminalZone.TerminalPlacements.First();

        var commandEvents = new List<WardenObjectiveEvent>()
            .AddTurnOffAlarms(9.5, "apex_error_alarms")
            .AddTurnOffAlarms(9.5, "error_alarms")
            .AddSound(Sound.Alarms_Error_AmbientStop, 10)
            .ToList();

        // UpkeepProtocol owns the CustomHudText widget's slot: showing (or hiding) the
        // banner would silently kill the upkeep countdown, so those levels get a one-shot
        // fly-in message instead of a persistent banner and skip the removal.
        if (level.Settings.Signature != LevelSignature.UpkeepProtocol)
            commandEvents.RemoveCustomHudText(10);

        terminalPlacement.UniqueCommands.Add(
            new CustomTerminalCommand
            {
                Command = "FORCE_DEACTIVATE_ALARMS",
                CommandDesc = new Text("Admin override for deactivating all error/apex alarms"),
                CommandEvents = commandEvents,
                PostCommandOutputs = new List<TerminalOutput>
                {
                    new()
                    {
                        Output = "Executing alarm-shutdown protocol...",
                        Type = LineType.SpinningWaitNoDone,
                        Time = 2.5
                    },
                    new()
                    {
                        Output = "Connecting to active error alarm systems",
                        Type = LineType.Normal,
                        Time = 2.0
                    },
                    new()
                    {
                        Output = "Confirming valid terminal ID",
                        Type = LineType.Normal,
                        Time = 1.5
                    },
                    new()
                    {
                        Output = "Shutting down alarms",
                        Type = LineType.SpinningWaitDone,
                        Time = 3.0
                    },
                    new()
                    {
                        Output = "Alarms shut down.",
                        Type = LineType.Normal,
                        Time = 1.0
                    },
                },
            });

        // TODO: support other dimensions
        var terminalSerial = Lore.TerminalSerial(DimensionIndex.Reality, terminalNode.Bulkhead, terminalNode.ZoneNumber);

        customDoor.InteractionMessage += $"<color=red> DEACTIVATE ALARM ON {terminalSerial}</color>";

        if (level.Settings.Signature == LevelSignature.UpkeepProtocol)
            lockedZone.EventsOnDoorScanStart.AddMessage($"<color=red>Deactivate alarm on {terminalSerial}</color>");
        else
            lockedZone.EventsOnDoorScanStart.AddCustomHudText($"<color=red>Deactivate alarm on {terminalSerial}</color>");

        level.SecurityDoors.Doors.Add(customDoor);

        // Unlock the turn-off zone door when the alarm door has opened.
        lockedZone.EventsOnDoorScanDone.AddUnlockDoor(director.Bulkhead, terminalNode.ZoneNumber);
    }

    #endregion

    #region Generator Powered Door
    /// <summary>
    ///
    /// </summary>
    /// <param name="lockedNode">
    ///     The ZoneNode who's entrance is to be locked behind the power generator
    /// </param>
    /// <param name="cellNode">The ZoneNode to place the power cell</param>
    public void AddGeneratorPuzzle(ZoneNode lockedNode, ZoneNode cellNode)
    {
        var lockedZone = planner.GetZone(lockedNode);
        var cellZone = planner.GetZone(cellNode);
        var powerOffish = planner.GetBuildFrom(lockedNode);

        if (powerOffish == null)
        {
            Plugin.Logger.LogWarning($"AddGeneratorPuzzle() returned early due to no parent node: locked={lockedZone} cell={cellZone}");
            return;
        }

        var powerOff = (ZoneNode)powerOffish;
        var powerOffZone = planner.GetZone(powerOff);

        if (lockedZone == null || cellZone == null || powerOffZone == null)
        {
            Plugin.Logger.LogWarning($"AddGeneratorPuzzle() returned early due to missing zones: locked={lockedZone} cell={cellZone}");
            return;
        }

        // Place the key for the locked zone
        lockedZone.ProgressionPuzzleToEnter = new ProgressionPuzzle
        {
            PuzzleType = ProgressionPuzzleType.Generator,
            PlacementCount = 0,
        };

        cellZone.ForceBigPickupsAllocation = true;
        // TODO: Change this so we can dynamically set distributions
        // For instance adding additional cells without needing to know what they are
        cellZone.BigPickupDistributionInZone = BigPickupDistribution.PowerCell_1.PersistentId;

        // Turn off the lights in the zone that the locked zone builds from. We will turn on
        // the emergency lights when the cell is plugged in.
        powerOffZone.LightSettings = Lights.Light.Pitch_black_1;

        // Turn on the Auxiliary power lights when inserting the cell
        var powerGenerator = new IndividualPowerGenerator()
        {
            Bulkhead = powerOff.Bulkhead,
            ZoneNumber = powerOff.ZoneNumber,
            EventsOnInsertCell = new()
            {
                new WardenObjectiveEvent()
                {
                    Type = WardenObjectiveEventType.SetLightDataInZone,
                    Trigger = WardenObjectiveEventTrigger.OnStart,
                    LocalIndex = powerOff.ZoneNumber,
                    Layer = 0,
                    Delay = 2.5,
                    Duration = 0.1,
                    SetZoneLight = new()
                    {
                        LightSettings = LightSettings.AuxiliaryPower,
                        Duration = 0.1,
                        Seed = 1,
                    }
                }
            }
        };
        powerGenerator.EventsOnInsertCell.AddSound(Sound.LightsOn_Vol1, 2.0);

        level.EOS_IndividualGenerator.Definitions.Add(powerGenerator);
    }
    #endregion

    #region Keyed Puzzles
    /// <summary>
    /// Adds a keycard lock on the locked zone and places the keycard in keycardNode.
    /// </summary>
    /// <param name="lockedNode"></param>
    /// <param name="keycardNode"></param>
    public void AddKeycardPuzzle(ZoneNode lockedNode, ZoneNode keycardNode)
    {
        var lockedZone = level.Planner.GetZone(lockedNode);
        var keycardZone = level.Planner.GetZone(keycardNode);

        if (lockedZone == null || keycardZone == null)
        {
            Plugin.Logger.LogWarning($"AddKeycardPuzzle() returned early due to missing zones: locked={lockedZone} keycard={keycardZone}");
            return;
        }

        Plugin.Logger.LogDebug($"What are the nodes? ZoneNode = {keycardNode}, Zone = {keycardZone.LocalIndex}");

        // Place the key for the locked zone
        lockedZone.ProgressionPuzzleToEnter = new ProgressionPuzzle
        {
            PuzzleType = ProgressionPuzzleType.Keycard,
            ZonePlacementData = new List<ZonePlacementData>
            {
                new() { Dimension = Dimension, LocalIndex = keycardZone.LocalIndex }
            }
        };
    }

    /// <summary>
    /// Adds a key puzzle to enter the zone we have selected
    ///
    /// Generally this should be added manually depending on the objective.
    /// </summary>
    public void AddKeyedPuzzle(
        ZoneNode lockedNode,
        string? searchBranch = null,
        int keyBranchLength = -1)
    {
        var lockedZone = level.Planner.GetZone(lockedNode);

        if (lockedZone == null)
            return;

        searchBranch ??= lockedNode.Branch;

        var openZones = level.Planner
            .GetOpenZones(director.Bulkhead, searchBranch)
            .Where(node => node.ZoneNumber < lockedNode.ZoneNumber).ToList();
        var keyZoneNumber = 0;

        if (openZones.Any())
        {
            // We are able to construct a branch to store the key

            // Determin the key branch length
            var branchLength = keyBranchLength > 0 ? keyBranchLength : director.Tier switch
            {
                "A" => 1,
                "B" => 1,
                "C" => 1,
                "D" => Generator.Select(new List<(double, int)>
                {
                    (0.75, 1),
                    (0.25, 2)
                }),
                "E" => Generator.Select(new List<(double, int)>
                {
                    (0.60, 1),
                    (0.35, 2),
                    (0.05, 3)
                }),

                _ => 1
            };

            var branchBase = Generator.Pick(openZones);
            var branchIndex = 1;

            // Find a valid branch name
            while (level.Planner.GetZones(Bulkhead.All, $"key_{branchIndex}", dimension: Dimension).Any())
                branchIndex++;

            var branch = $"key_{branchIndex}";
            var last = BuildBranch(branchBase, branchLength, branch);

            var branchFirstNode = level.Planner.GetZones(director.Bulkhead, branch, dimension: Dimension).First();
            var firstZone = level.Planner.GetZone(branchFirstNode)!;
            var branchBaseZone = level.Planner.GetZone(branchBase)!;

            // Try and set the first zone branch to actually pick a direction that can work
            firstZone.SetExpansionAsBranchOfZone(branchBaseZone,
                Generator.Pick(new List<Direction>
                    { Direction.Left, Direction.Right }));

            keyZoneNumber = last.ZoneNumber;
        }
        else
        {
            // Bad luck, this key is a freebie and we just place in one of the preceeding zones
            // Pick one of the zones before the door
            keyZoneNumber = Generator.Pick(
                level.Planner
                    .GetZones(director.Bulkhead, lockedNode.Branch)
                    .Where(node => node.ZoneNumber < lockedNode.ZoneNumber)
            ).ZoneNumber;
        }

        // Place the key for the locked zone
        lockedZone.ProgressionPuzzleToEnter = new ProgressionPuzzle
        {
            PuzzleType = ProgressionPuzzleType.Keycard,
            ZonePlacementData = new List<ZonePlacementData>
            {
                new() { Dimension = Dimension, LocalIndex = keyZoneNumber }
            }
        };
    }
    #endregion

    #region Resourcing
    /// <summary>
    /// TODO: use
    /// </summary>
    /// <param name="start"></param>
    public void AddResourceZone(ZoneNode start)
    {
        var (node, zone) = AddZone(start, new ZoneNode { MaxConnections = 0 });

        switch (Complex)
        {
            case Complex.Mining:
                break;

            case Complex.Tech:
                break;

            case Complex.Service:
                break;
        }

        zone.AliasPrefix = "Armory, ZONE";

        zone.AmmoPacks += 10;
        zone.HealthPacks += 10;
        zone.ToolPacks += 6;
    }

    /// <summary>
    /// Add a small side zone which contains a disinfection station in it
    /// </summary>
    /// <param name="start">ZoneNode to build the side disinfection station from</param>
    public void AddDisinfectionZone(ZoneNode start)
    {
        var (_, zone) = AddZone(start, new ZoneNode
        {
            Branch = "disinfection",
            MaxConnections = 0,
            Tags = new Tags("no_scouts")
        });

        switch (Complex)
        {
            case Complex.Mining:
                zone.SubComplex = SubComplex.Storage;
                zone.CustomGeomorph = "Assets/Prefabs/Geomorph/Mining/geo_storage_FA_dead_end_01.prefab";
                zone.Coverage = new CoverageMinMax { Min = 5, Max = 10 };
                break;

            case Complex.Tech:
                zone.SubComplex = SubComplex.Lab;
                zone.CustomGeomorph = "Assets/Prefabs/Geomorph/Tech/geo_lab_FA_dead_end_01.prefab";
                zone.Coverage = new CoverageMinMax { Min = 5, Max = 10 };
                break;

            case Complex.Service:
                zone.SubComplex = SubComplex.Floodways;
                zone.CustomGeomorph = "Assets/geo_64x64_service_floodways_armory_DS_01.prefab";
                zone.Coverage = new CoverageMinMax { Min = 5, Max = 10 };
                break;
        }

        // Also add some disinfection packs
        zone.DisinfectPacks += 6;

        zone.DisinfectionStationPlacements.Add(new FunctionPlacementData
        {
            PlacementWeights = ZonePlacementWeights.NotAtStart
        });
    }
    #endregion

    #region Terminal Puzzles

    /// <summary>
    /// Works similar to a keycard or generator puzzle. Except here the players must activate the
    /// door from a terminal command on a terminal.
    /// </summary>
    /// <param name="lockedNode"></param>
    /// <param name="terminalNode"></param>
    /// <param name="startingState"></param>
    public void AddTerminalUnlockPuzzle(
        ZoneNode lockedNode,
        ZoneNode terminalNode,
        TerminalStartingState? startingState = null)
    {
        var lockedZone = level.Planner.GetZone(lockedNode);
        var terminalZone = level.Planner.GetZone(terminalNode);

        if (lockedZone == null || terminalZone == null)
        {
            Plugin.Logger.LogWarning($"AddKeycardPuzzle() returned early due to missing zones: locked={lockedZone} terminal={terminalZone}");
            return;
        }

        terminalZone.TerminalPlacements.Add(new TerminalPlacement()
        {
            StartingStateData = startingState ?? new TerminalStartingState(),
            UniqueCommands = new List<CustomTerminalCommand>
            {
                new()
                {
                    Command = "ACTIVATE_DOOR",
                    CommandDesc = new Text("Activates and unlocks the security door controlled by this terminal."),
                    CommandEvents = new List<WardenObjectiveEvent>()
                        .AddUnlockDoor(
                            lockedNode.Bulkhead,
                            lockedNode.ZoneNumber,
                            null,
                            WardenObjectiveEventTrigger.OnStart,
                            10,
                            lockedNode.Dimension)
                        .ToList(),
                    PostCommandOutputs = new List<TerminalOutput>
                    {
                        // 3 for starting command
                        new()
                        {
                            Output = "Connecting to door control plane...",
                            Type = LineType.SpinningWaitNoDone,
                            Time = 2.5
                        },
                        new()
                        {
                            Output = "Confirming valid terminal ID",
                            Type = LineType.Normal,
                            Time = 1.5
                        },
                        new()
                        {
                            Output = "Activating door servo motor systems...",
                            Type = LineType.SpinningWaitDone,
                            Time = 3.0
                        },
                        new()
                        {
                            Output = "Door unlocked.",
                            Type = LineType.Normal,
                            Time = 1.0
                        },
                    },
                }
            }
        });

        var terminalSerial = Lore.TerminalSerial(
            terminalNode.Dimension,
            terminalNode.Bulkhead,
            terminalNode.ZoneNumber,
            terminalZone.TerminalPlacements.Count - 1);

        // Lock the locked node
        lockedZone.ProgressionPuzzleToEnter = new ProgressionPuzzle
        {
            PuzzleType = ProgressionPuzzleType.Locked,
            CustomText = $"<color=grey>DOOR LOCKED, ACTIVATE DOOR SYSTEMS ON {terminalSerial}</color>"
        };
    }

    #endregion
}
