# Native world records v1 through v5

`OC2REC01` through `OC2REC05` preserve F02 logical globals, civilizations, names, setup, multiplayer,
scenario parameters, views and histories without F06 load transformations. It is
one native continuation component, not a saved owner. Entity/map/workspace and
event components, process/rules/RNG, command/task authority and atomic candidate
installation must be bound by the enclosing owner before play.

For option words of 0 or 1, the following version selection applies.
Version 2 retains the signed introduction/center-initialized words from F06.
N04 restores a saved center only for exactly 1; 2 and other values take the
introduction path. With the departure latch clear, the encoder emits version 1
when all eight words are 0 or 1, preserving its existing byte representation,
and version 2 otherwise. Version 2
replaces only the eight one-byte introduction flags with eight signed i16 words;
all other field order and encodings are identical. Decoding version 1 yields
its stored 0/1 values and does not infer previously discarded classic values.

Version 3 uses the version 2 body and appends one canonical boolean for
`Multiplayer.PlayerHasQuit`, after all civilization casualty logs and before the
SHA-256 trailer. The encoder emits it when this N04/V08 departure latch is set.
Versions 1 and 2 decode the latch as false; their byte representations remain
unchanged. The enclosing world container accepts these component versions
independently. This runtime latch adds no field to classic F06 files.

With open game set to 0 or 1, version 4 is emitted if any of the simultaneous, double production or double
movement settings has a signed value outside 0 and 1. It uses the version 3
body including the departure latch, then appends those three signed i16 words
in that order before the digest. Their boolean fields must match the low byte
being nonzero for simultaneous play and the entire word being nonzero for each
doubling option. The classic F06 block and N02 messages retain their own layouts.

Version 5 preserves the F06 open-game word when it differs from 0 and 1.
It uses the version 4 body, including all three option words, and adds the
signed i16 open-game word before the digest. Its nonzero test must match
the stored boolean. Earlier versions decode that boolean as 0 or 1.

The stream begins with eight ASCII magic bytes and ends with SHA-256 of all
preceding bytes. Integers are little-endian; no CLR storage layout is used.
Maximum component size is 64 MiB. Booleans are canonical bytes 0/1. Enums use
raw signed i32 values, with no clamping. Unit slots use a boolean presence tag
and present u16 value; absent and 65535 differ. Civilization sets use u8 membership.
Advance sets contain 100 boolean memberships. Semantic flag records store each
field independently, including full retained flag bytes; no overlapping classic
flag masks collapse distinct logical state.

Text is an i32 UTF-16 code-unit length and little-endian u16 units, preserving
NUL and isolated surrogates. -1 is null; 0 is empty. Each text permits at most
65,536 units. Text lists use an i32 count (-1 null), then texts; at most 65,536
items. Lists retain their actual lengths, including default/empty payloads.
The complete owner validates semantic domains for its admitted continuation;
this codec does not repair arbitrary counters, enum values, references or names.

Top-level order: Globals, WorldSetup, Multiplayer, Eliminations, Scenario, Layout.
Then for each civilization index 0..7: Civilization, CivilizationNames, pending
leader override i8, MapView, 150 power-history u8 samples, and its casualty log.
A log stores First, Next, Count, Reported as i32 followed by all 300 CasualtyRecord
slots, including uncounted entries. No census, ring normalization, goal refresh,
mode adaptation, calendar update or password refresh occurs during installation.

Records below list fields in encoding order. Array elements are ascending indices,
with no count prefix; nested records use their own tables. Fixed arrays retain
every slot, independently of counters. Primitive C# names specify their exact
signed/unsigned width; `int` is i32. `string` and `OwnedList<string>` use the text
encodings above. MapPoint/Rectangle coordinates are i32, without classic narrowing.

## GlobalValues

| Field | Encoding |
| --- | --- |
| `Rules` | `GameRules` |
| `GameOptions` | `GameOptions` |
| `TransientFlags` | `TurnStatus` |
| `MessageOptions` | `MessageSuppression` |
| `ShownEventFlags` | `TutorialProgress` |
| `Status` | `GameStatus` |
| `Turn` | `short` |
| `Year` | `short` |
| `FirstLaunchTurn` | `short` |
| `ActiveUnit` | `UnitSlot?` |
| `MovingUnit` | `UnitSlot?` |
| `Multiplayer` | `GameMode` |
| `PlayerCiv` | `sbyte` |
| `SavedCurrentCiv` | `sbyte` |
| `TurnCiv` | `sbyte` |
| `ViewCiv` | `sbyte` |
| `RevealMap` | `byte` |
| `BarbarianActivity` | `byte` |
| `Difficulty` | `Difficulty` |
| `CivsAlive` | `CivilizationSet` |
| `HumanPlayers` | `CivilizationSet` |
| `CivsAtStart` | `CivilizationSet` |
| `NumEnemies` | `byte` |
| `WarmingCounter` | `sbyte` |
| `GlobalWarmings` | `sbyte` |
| `WarmingPollution` | `short` |
| `PollutedTiles` | `short` |
| `PeaceTurns` | `short` |
| `UnitEnd` | `short` |
| `CityEnd` | `short` |
| `NumAdvances` | `short` |
| `FirstDiscoverer` | `byte × 100` |
| `AdvanceKnownBy` | `CivilizationSet × 100` |
| `WonderCity` | `short × 28` |
| `NextHistoryTurn` | `short` |
| `BestHumanRank` | `byte` |
| `WorstHumanRank` | `byte` |
| `PowerRank` | `byte × 8` |
| `CivByRank` | `byte × 8` |

## GameRules

| Field | Encoding |
| --- | --- |
| `ExpandedBarbarianTypes` | `bool` |
| `NormalCombat` | `bool` |
| `Bloodlust` | `bool` |
| `NoRestart` | `bool` |
| `FlatWorld` | `bool` |

## GameOptions

| Field | Encoding |
| --- | --- |
| `Music` | `bool` |
| `Sound` | `bool` |
| `Grid` | `bool` |
| `EnterClosesCity` | `bool` |
| `MouseGoTo` | `bool` |
| `Tutorial` | `bool` |
| `Advice` | `bool` |
| `FastSlide` | `bool` |
| `SkipEnemyPauses` | `bool` |
| `EnemyMoves` | `bool` |
| `Autosave` | `bool` |
| `Wait` | `bool` |
| `CheatMode` | `bool` |
| `WonderMovies` | `bool` |
| `Throne` | `bool` |
| `Diplomacy` | `bool` |
| `AdvanceCivilopedia` | `bool` |
| `Council` | `bool` |
| `Heralds` | `bool` |

## TurnStatus

| Field | Encoding |
| --- | --- |
| `EndOfTurn` | `bool` |
| `CityWindowOpened` | `bool` |
| `AttitudeDirty` | `bool` |

## MessageSuppression

| Field | Encoding |
| --- | --- |
| `GrowthHalted` | `bool` |
| `ImprovementBuilt` | `bool` |
| `UnitBuilt` | `bool` |
| `InvalidBuild` | `bool` |
| `Disorder` | `bool` |
| `OrderRestored` | `bool` |
| `Celebration` | `bool` |
| `FoodLow` | `bool` |
| `Pollution` | `bool` |
| `ProductionPenalty` | `bool` |
| `ZoomToCity` | `bool` |

## TutorialProgress

| Field | Encoding |
| --- | --- |
| `Aircraft` | `bool` |
| `Ships` | `bool` |
| `Caravan` | `bool` |
| `Government` | `bool` |
| `Damage` | `bool` |
| `SecondaryDamage` | `bool` |

## GameStatus

| Field | Encoding |
| --- | --- |
| `AiCoordination` | `bool` |
| `Won` | `bool` |
| `LargeMap` | `bool` |
| `SmallMap` | `bool` |
| `Cheated` | `bool` |
| `Scored` | `bool` |
| `ScenarioExport` | `bool` |
| `Scenario` | `bool` |

## WorldSetup

| Field | Encoding |
| --- | --- |
| `Width` | `short` |
| `Height` | `short` |
| `Parameters` | `int × 5` |

## Civilization

| Field | Encoding |
| --- | --- |
| `Flags` | `CivilizationStatus` |
| `Gold` | `int` |
| `Tribe` | `short` |
| `ResearchProgress` | `short` |
| `Researching` | `short` |
| `CapitalX` | `short` |
| `LastCityTurn` | `short` |
| `NumAdvances` | `byte` |
| `FutureTechs` | `byte` |
| `ResearchCostAdvances` | `byte` |
| `ScienceRate` | `byte` |
| `TaxRate` | `byte` |
| `DiploRandom` | `byte` |
| `Government` | `Government` |
| `WondersByGroup` | `byte × 4` |
| `SubversionCount` | `short` |
| `Reputation` | `byte` |
| `DiploRequestCount` | `sbyte` |
| `Treaties` | `Relationship × 8` |
| `Attitude` | `byte × 8` |
| `AggressionCounter` | `byte × 8` |
| `ReputationCredit` | `sbyte × 8` |
| `Advances` | `AdvanceSet` |
| `MilitaryCount` | `short` |
| `CityCount` | `short` |
| `ShipCount` | `short` |
| `TotalCitySize` | `short` |
| `MilitaryStrength` | `ushort` |
| `TotalAttack` | `short` |
| `PopulationMilestone` | `short` |
| `AdvanceSource` | `byte × 100` |
| `UnitsActive` | `byte × 62` |
| `UnitsLost` | `byte × 62` |
| `UnitsInProduction` | `byte × 62` |
| `ContinentMilitary` | `ushort × 64` |
| `ContinentAttack` | `ushort × 64` |
| `ContinentCities` | `byte × 64` |
| `ContinentCitySize` | `byte × 64` |
| `ContinentTradeUnits` | `byte × 64` |
| `ContinentPolicy` | `byte × 64` |
| `ContinentFlags` | `RegionalPresence × 64` |
| `BestShieldSurplus` | `short` |
| `GovernmentScore` | `short × 7` |
| `LastContactTurn` | `short × 8` |
| `LeaderPortrait` | `byte` |
| `ThroneRoom` | `byte × 10` |
| `ThroneRoomUpgrades` | `short` |
| `SpaceshipFlags` | `SpaceshipStatus` |
| `SpaceshipArrivalYear` | `short` |
| `SpaceshipLaunchYear` | `short` |
| `SpaceshipPopulation` | `short` |
| `SpaceshipParts` | `short × 6` |
| `Goals` | `CivilizationGoal × 48` |
| `StandingGoals` | `CivilizationGoal × 16` |

## CivilizationStatus

| Field | Encoding |
| --- | --- |
| `Revolution` | `bool` |
| `AtWar` | `bool` |
| `SenateActive` | `bool` |
| `GovernmentChanged` | `bool` |
| `EiffelApplied` | `bool` |
| `PendingFreeAdvance` | `bool` |
| `TradedTechnology` | `bool` |
| `HasAllied` | `bool` |
| `FemaleLeader` | `bool` |

## Relationship

| Field | Encoding |
| --- | --- |
| `Contact` | `bool` |
| `Ceasefire` | `bool` |
| `Peace` | `bool` |
| `Alliance` | `bool` |
| `Vendetta` | `bool` |
| `HostileIntent` | `bool` |
| `BrokenTreaty` | `bool` |
| `Embassy` | `bool` |
| `NuclearThreat` | `bool` |
| `Fighting` | `bool` |
| `RecentContact` | `bool` |
| `Aggressor` | `bool` |
| `SneakAttack` | `bool` |
| `War` | `bool` |
| `ChangedThisTurn` | `bool` |
| `Incident` | `bool` |
| `Nuked` | `bool` |
| `Tribute` | `bool` |
| `ExtendedAggressor` | `bool` |
| `Mercenary` | `bool` |
| `WarThisTurn` | `bool` |
| `CityCaptured` | `bool` |
| `MetThisTurn` | `bool` |
| `SpyChat` | `bool` |
| `RetainedHighFlags` | `byte` |

## RegionalPresence

| Field | Encoding |
| --- | --- |
| `CitiesWithoutPeace` | `bool` |
| `CitiesWithPeace` | `bool` |
| `MilitaryWithoutPeace` | `bool` |
| `MilitaryWithPeace` | `bool` |
| `StrongerEnemy` | `bool` |
| `SettlementRestrictions` | `byte` |
| `TransportRequested` | `bool` |

## SpaceshipStatus

| Field | Encoding |
| --- | --- |
| `Exists` | `bool` |
| `Launched` | `bool` |
| `Arrived` | `bool` |
| `FusionAtLaunch` | `bool` |
| `FirstArrivalVictory` | `bool` |

## CivilizationGoal

| Field | Encoding |
| --- | --- |
| `Position` | `MapPoint` |
| `Role` | `sbyte` |
| `Priority` | `sbyte` |

## MapPoint

| Field | Encoding |
| --- | --- |
| `X` | `int` |
| `Y` | `int` |

## CivilizationNames

| Field | Encoding |
| --- | --- |
| `CityStyle` | `short` |
| `Leader` | `string` |
| `Tribe` | `string` |
| `Adjective` | `string` |
| `Titles` | `OwnedList<string>` |

## MultiplayerState

| Field | Encoding |
| --- | --- |
| `Saved` | `MultiplayerValues` |
| `Passwords` | `PasswordFlags` |
| `LocalHuman` | `int` |
| `ResumeCiv` | `int` |
| `ResumeEvent` | `int` |
| `HotseatParticipants` | `CivilizationSet` |
| `NetworkTurnCiv` | `int` |
| `NetworkHost` | `bool` |
| `PlayerCount` | `int` |
| `Handoff` | `bool` |
| `Vote` | `OptionVoteState` |

`PlayerHasQuit` is the v3 through v5 top-level boolean described above;
it is not inserted into this embedded record.

## MultiplayerValues

| Field | Encoding |
| --- | --- |
| `Centers` | `MapPoint × 8` |
| `Introduced` | v1: `bool × 8`; v2 through v5: signed `i16 × 8` |
| `TurnTimeLimit` | `int` |
| `Passwords` | `OwnedList<string>` |
| `OpenGame` | `bool` |
| `KillOnRetirement` | `bool` |
| `ChatFromStart` | `bool` |
| `Simultaneous` | `bool` |
| `ShowHumanStarts` | `short` |
| `CheatTurnTime` | `int` |
| `Emails` | `OwnedList<string>` |
| `ResumeCiv` | `byte` |
| `ResumeEvent` | `short` |
| `AutoplayTurns` | `short` |
| `AutoplayActive` | `bool` |
| `ClaimedHumans` | `short` |
| `DoubleProduction` | `bool` |
| `DoubleMovement` | `bool` |

## PasswordFlags

| Field | Encoding |
| --- | --- |
| `Pending` | `bool × 8` |
| `Present` | `bool × 8` |

## OptionVoteState

| Field | Encoding |
| --- | --- |
| `Pending` | `int` |
| `Status` | `int` |
| `PopupTick` | `uint` |

## EliminationHistory

| Field | Encoding |
| --- | --- |
| `Count` | `short` |
| `Turns` | `short × 12` |
| `Killers` | `byte × 12` |
| `Portraits` | `byte × 12` |
| `Names` | `OwnedList<string>` |

## ScenarioParameters

| Field | Encoding |
| --- | --- |
| `Flags` | `ScenarioOptions` |
| `Name` | `string` |
| `TechnologyParadigm` | `short` |
| `YearIncrement` | `short` |
| `StartYear` | `short` |
| `MaximumTurns` | `short` |
| `ObjectiveCiv` | `short` |
| `VictoryThresholds` | `short × 4` |

## ScenarioOptions

| Field | Encoding |
| --- | --- |
| `RevolutionRestriction` | `bool` |
| `ObjectiveVictory` | `bool` |
| `WonderObjectives` | `bool` |
| `WholeMapReveal` | `bool` |
| `GovernmentLock` | `bool` |
| `NoConquestTechnology` | `bool` |
| `NoPollution` | `bool` |
| `HistoricalAi` | `bool` |

## Layout

| Field | Encoding |
| --- | --- |
| `Valid` | `bool` |
| `Rectangles` | `Rectangle × 13` |

## Rectangle

| Field | Encoding |
| --- | --- |
| `Left` | `int` |
| `Top` | `int` |
| `Right` | `int` |
| `Bottom` | `int` |

## MapView

| Field | Encoding |
| --- | --- |
| `Open` | `bool` |
| `TrackMoves` | `bool` |
| `Center` | `MapPoint` |
| `Zoom` | `short` |

## CasualtyRecord

| Field | Encoding |
| --- | --- |
| `Type` | `short` |
| `Year` | `short` |
| `OpponentColor` | `short` |
| `Position` | `MapPoint` |
| `OpponentName` | `string` |

Decode checks integrity, bounded text/list allocation, canonical tags, truncation
and trailing input before exposing an owned result. Apply uses fixed value copies
and immutable text/list values only; repeated installations share no mutable
backing. Fields outside this component remain unchanged, including world lifetime,
entity tokens, map fallback binding, events and retained workspaces. This native
layout and its self-tests are not independent original-game compatibility evidence.
