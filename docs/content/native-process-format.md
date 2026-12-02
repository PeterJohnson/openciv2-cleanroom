# Native process component

`OC2PRC01` restores process-owned F02/F03 values into a fresh `ProcessContext`.
It does not install an owner, execute setup, adapt multiplayer mode, renew entity
tokens, run a rule hook or reconstruct a coroutine. The enclosing save must bind
this to world/event/RNG/command/task state and install its complete candidate.
Create the restored world with the decoded process so map fallback binding is
correct. No live process is mutated by decoding.

All integers are little-endian, with explicit semantic fields rather than CLR or
classic record layouts. Maximum component size is 64 MiB. The stream has an
eight-byte magic and a trailing SHA-256 over all preceding bytes. Boolean and
presence tags are canonical u8 0/1. Optional byte values use a tag and present u8.
Text uses i32 UTF-16 code-unit length (-1 null, 0 empty), then u16 units; at most
65,536 units, with NUL and isolated surrogates retained. Lists use i32 count (-1
null), then entries, at most 65,536. Fixed arrays have no count. Class record
values have a presence tag; struct values do not. Raw scalar values and distinct
logical flags remain exact; domain validation belongs to the complete owner.

After magic, two optional executable fingerprints appear (hooks, calculations),
each a presence tag and 32-byte SHA-256. A fingerprint hashes the UTF-16 provider
identity encoding followed by System.Text.Json's UTF-8 ordered definition array
using the source-generated GameRuleIdentityJson metadata. Signatures, API/profile,
path/source hash and bound inputs are covered; no executable object is serialized.
Decode requires matching freshly supplied bindings, including presence/absence,
before exposing state. Provider correctness and archived source identity remain
the enclosing owner's responsibility. No binding Invoke method is called.
Alternatively, the trusted owner supplies a binding factory. Decode validates
the component and reads every rule definition before calling that factory with
an owned immutable snapshot, then checks the returned executable fingerprints.
It cannot return a process with missing or changed bindings. Native scenario
restoration uses this path to bind archived source declarations against the
saved live definitions without loading or transforming classic rules again.

Next: NextUnit and NextCity u32; OrdinaryPreferences; MultiplayerPreferences;
six text-number i32 values, eleven text strings, text line; fallback Tile;
IsLoaded and DoubleMovementApplied booleans; label StatusLanguage/DeclaredCount
i32, actual list of nullable label texts, three popup texts; 21 live leaders; rules.
The label list itself must be present.

A live leader has Attack/Expand/Civilize i8, TimesUsed/CityNameIndex u8, Female
bool, Color/CityStyle i16, LeaderName/Plural/Adjective LeaderText values, two name
LeaderText values, then seven title rows each of two LeaderText values. Leader
entries and rows must have this complete backing; invalid rows reject encoding.

Rule order: CosmicRules, EnabledAdvanceCount u16, 100 AdvanceRule values,
67 ImprovementRule values, 28 AdvanceReference values, 62 UnitRule values,
33 TerrainRule values, seven GovernmentRule values, 21 TribeRule values,
16 commodity RuleName values, 12 OrderRule values, six difficulty RuleName
values, nine diplomatic-attitude RuleName values, then BoundRuleBehaviors.

BoundRuleBehaviors has a presence tag, then nullable counted lists for requirements,
buildings and modifiers. Every entry has a presence tag. A condition stores Fact
i32, Reference i32, Identity text and a nullable counted list of child conditions.
A building stores Location, Dependencies and Plant conditions. A modifier stores
When condition, Then i32 and Otherwise i32. Conditions share a budget of 65,536
nodes and maximum depth 64; cycles/excess depth reject without unbounded recursion.

Record tables below give exact field order. Primitive names indicate their widths;
int is i32, short is i16, and byte is u8. Difficulty/Gender/WorldSize/RuleSelection/
NetworkProtocol are raw i32. AdvanceReference/TerrainResult are raw i16;
AdvanceEpoch/AdvanceCategory/RuleDomain/RuleRole/Terrain/MapFeatures are raw u8.
CivilizationSet is u8 membership. Nullable Work uses the class presence tag.

## OrdinaryPreferences

| Field | Encoding |
| --- | --- |
| `Rules` | `GameRules` |
| `DefaultLevel` | `short` |
| `Tribe` | `short` |
| `Difficulty` | `Difficulty` |
| `Gender` | `Gender` |
| `Science` | `short` |
| `Tax` | `short` |
| `GameOptions` | `GameOptions` |
| `DisabledMessages` | `MessageSuppression` |
| `Opponents` | `short` |
| `Barbarians` | `short` |
| `MapSize` | `WorldSize` |
| `WorldParameters` | `short × 5` |
| `Text` | `string` |
| `AcceleratedStart` | `short` |
| `RulesChoice` | `RuleSelection` |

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

## MultiplayerPreferences

| Field | Encoding |
| --- | --- |
| `KillOnRetirement` | `bool` |
| `ShowHumanStarts` | `bool` |
| `ChatFromStart` | `bool` |
| `Simultaneous` | `bool` |
| `MainMenu` | `short` |
| `Type` | `short` |
| `HotseatMenu` | `short` |
| `LanMenu` | `short` |
| `EmailMenu` | `short` |
| `Protocol` | `NetworkProtocol` |
| `OpenGame` | `bool` |
| `GameName` | `string` |
| `PlayerName` | `string` |
| `EmailAddress` | `string` |
| `IpAddress` | `string` |
| `Timer` | `short` |
| `CustomTimer` | `string` |
| `HotseatPlayers` | `short` |
| `Parley` | `Rectangle` |
| `Chat` | `Rectangle` |
| `ClearChatNewGame` | `bool` |
| `ClearChatBoot` | `bool` |
| `DoubleProduction` | `bool` |
| `DoubleMovement` | `bool` |

## Rectangle

| Field | Encoding |
| --- | --- |
| `Left` | `int` |
| `Top` | `int` |
| `Right` | `int` |
| `Bottom` | `int` |

## Tile

| Field | Encoding |
| --- | --- |
| `Terrain` | `Terrain` |
| `River` | `bool` |
| `ResourceSuppressed` | `bool` |
| `Features` | `MapFeatures` |
| `Claimant` | `byte` |
| `Region` | `byte` |
| `RevealedTo` | `CivilizationSet` |
| `Fertility` | `byte` |
| `Owner` | `byte?` |

## CosmicRules

| Field | Encoding |
| --- | --- |
| `RoadMovementMultiplier` | `byte` |
| `TriremeLossDenominator` | `byte` |
| `FoodPerCitizen` | `byte` |
| `FoodBoxRows` | `byte` |
| `ShieldBoxRows` | `byte` |
| `SettlerFoodLowGovernment` | `byte` |
| `SettlerFoodHighGovernment` | `byte` |
| `UnhappinessCitySize` | `byte` |
| `UnhappinessEmpireSize` | `byte` |
| `AqueductSize` | `byte` |
| `SewerSize` | `byte` |
| `TechnologyCostParadigm` | `byte` |
| `TransformationWork` | `byte` |
| `MonarchyFreeSupport` | `byte` |
| `CommunismFreeSupport` | `byte` |
| `FundamentalismFreeSupport` | `byte` |
| `CommunismPalaceDistance` | `byte` |
| `FundamentalismScienceLossPercent` | `byte` |
| `ProductionSwitchLossPercent` | `byte` |
| `ParadropRange` | `byte` |
| `SpaceshipMassThrustParadigm` | `byte` |
| `FundamentalismScienceCapTenths` | `byte` |

## AdvanceRule

| Field | Encoding |
| --- | --- |
| `Identity` | `RuleName` |
| `AiValue` | `sbyte` |
| `CivilizedAiModifier` | `sbyte` |
| `Prerequisites` | `OwnedList<AdvanceReference>` |
| `Epoch` | `AdvanceEpoch` |
| `Category` | `AdvanceCategory` |
| `Enabled` | `bool` |

## RuleName

| Field | Encoding |
| --- | --- |
| `Id` | `string` |
| `Name` | `string` |

## ImprovementRule

| Field | Encoding |
| --- | --- |
| `Identity` | `RuleName` |
| `CostRows` | `byte` |
| `Upkeep` | `byte` |
| `Prerequisite` | `AdvanceReference` |

## UnitRule

| Field | Encoding |
| --- | --- |
| `Identity` | `RuleName` |
| `ObsoleteBy` | `AdvanceReference` |
| `Prerequisite` | `AdvanceReference` |
| `Domain` | `RuleDomain` |
| `Role` | `RuleRole` |
| `Movement` | `byte` |
| `Range` | `byte` |
| `Attack` | `byte` |
| `Defense` | `byte` |
| `HitPoints` | `byte` |
| `Firepower` | `byte` |
| `CostRows` | `byte` |
| `Capacity` | `byte` |
| `Abilities` | `UnitAbilities` |

## UnitAbilities

| Field | Encoding |
| --- | --- |
| `SeeTwo` | `bool` |
| `IgnoreZonesOfControl` | `bool` |
| `Amphibious` | `bool` |
| `Submarine` | `bool` |
| `AttackAir` | `bool` |
| `CoastBound` | `bool` |
| `IgnoreWalls` | `bool` |
| `CarryAircraft` | `bool` |
| `Paradrop` | `bool` |
| `Alpine` | `bool` |
| `AntiHorseDefense` | `bool` |
| `FundamentalismFreeSupport` | `bool` |
| `DestroyedAfterAttack` | `bool` |
| `AntiAirDefense` | `bool` |
| `DetectSubmarines` | `bool` |

## TerrainRule

| Field | Encoding |
| --- | --- |
| `Identity` | `RuleName` |
| `MovementCost` | `byte` |
| `DefenseFactor` | `byte` |
| `Food` | `byte` |
| `Shields` | `byte` |
| `Trade` | `byte` |
| `Work` | `BaseTerrainWork?` |

## BaseTerrainWork

| Field | Encoding |
| --- | --- |
| `Irrigation` | `TerrainWork` |
| `Mining` | `TerrainWork` |
| `Transformation` | `TerrainResult` |

## TerrainWork

| Field | Encoding |
| --- | --- |
| `Result` | `TerrainResult` |
| `YieldBonus` | `byte` |
| `WorkTurns` | `byte` |
| `AiGovernmentThreshold` | `byte` |

## GovernmentRule

| Field | Encoding |
| --- | --- |
| `Identity` | `RuleName` |
| `Titles` | `TitlePair` |

## TitlePair

| Field | Encoding |
| --- | --- |
| `Male` | `string` |
| `Female` | `string` |

## TribeRule

| Field | Encoding |
| --- | --- |
| `Id` | `string` |
| `Plural` | `string` |
| `Adjective` | `string` |
| `Leaders` | `OwnedList<string>` |
| `PreferredGender` | `Gender` |
| `PreferredColor` | `byte` |
| `CityStyle` | `byte` |
| `Personality` | `OwnedList<sbyte>` |
| `Titles` | `OwnedList<TitlePair>` |

## OrderRule

| Field | Encoding |
| --- | --- |
| `Identity` | `RuleName` |
| `Shortcut` | `string` |

## LeaderText

| Field | Encoding |
| --- | --- |
| `Text` | `string` |
| `Custom` | `bool` |

Decoding checks size, integrity, tags, bounded counts, complete input and trailing
bytes before returning a fresh process. Every mutable label/leader/table/text/fallback
container is newly allocated; repeated decodes share only the explicitly supplied
pure executable bindings. Saved IsLoaded, double-movement marker and already-scaled
unit values remain independent, avoiding duplicate rule transformations. Process
and preference object identities are new; identity counter values are retained.
This format is a native continuation design, not an original-game file format or
independent compatibility observation.

## Declared scenario schemas (version 2)

[OC2PRC02](scenario-variables.md#oc2var01-component) appends immutable declarations
and encodes the compared scalars of scenario condition nodes. Binding factories
receive the restored schema before hooks/calculations are bound. Processes without
declarations or unit metadata continue to use unchanged OC2PRC01 encoding.


## Unit compatibility metadata (versions 3 and 4)

`OC2PRC03` extends version 1 and `OC2PRC04` extends version 2. After all rule
values and any version-2 scenario declaration block, append exactly 62 little-endian
u32 words, before the component SHA-256. Each word carries only unassigned unit
ability positions15–31; any lower bit rejects decoding. No count or presence byte
is added. The magic distinguishes this fixed metadata block from older components.

Metadata belongs to Formats and follows the installed RuleTables lifetime, not the
Core gameplay definition records. Its presence is meaningful even when every word
is zero: that explicit override records cleared imported bits and must not be
replaced by nearby rule content. Processes without metadata retain byte-identical
version1/2 output. Decode produces a fresh owned metadata record before exposing
the process. Full native world/owner snapshots and their replay hashes include it.

Canonical rule-definition carriers may use these versions too. Use
`DecodeDefinitionState` to retain both definitions and metadata; the older
`DecodeDefinitions` API rejects a carrier containing metadata rather than silently
dropping it. The carrier still rejects unrelated process state by re-encoding.
