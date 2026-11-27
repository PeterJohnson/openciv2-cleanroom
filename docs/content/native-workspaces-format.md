# Native retained-world component v1

`OC2WRK01` is a native component for the world workspaces that classic F06 saves
do not fully retain. It is not a complete saved game. The enclosing format must
bind it to exact world/content, process/RNG, events, commands and continuation
state. Applying it performs no mechanics, selection, event processing or RNG
calls. Active flags are retained as data, not evidence of a serialized stack.
The owner admits only supported between-step boundaries.

The byte sequence is the 8-byte ASCII magic, the fields below in order, then the
path block, then SHA-256 of every preceding byte. Maximum size is 65,536 bytes.
All integers are little-endian. Booleans and optional-presence tags must be 0 or
1. A present optional value follows its tag. Native enum values retain their
signed 32-bit representation; availability bits retain their unsigned byte.
No numeric values are clamped or recomputed, and dead/stale city slots are not
resolved during decoding. Points use two signed 32-bit coordinates; city slots
use unsigned 16-bit values. Optional pairs contain two signed 32-bit values.
The intrusion summary contains optional selected city, then Cities, Units,
Weight and RepeatOffenses as signed 32-bit values.

Fixed arrays have no length prefix. Bracketed dimensions below are traversed in
ascending index order, leftmost index first. Fields listed separately remain
separate contiguous blocks. The decoder stages all fields, verifies tags,
integrity, truncation and trailing bytes before exposing an owned result. Apply
copies into matching fixed storage and does not lend the decoded storage to the
target. The same result may be applied independently to multiple worlds.

| Field | Encoding | Repetitions |
| --- | --- | --- |
| `CityDeletionActive` | bool | 1 |
| `TurnLoopActive` | bool | 1 |
| `PlayerPhaseActive` | bool | 1 |
| `UnitMovementActive` | bool | 1 |
| `PendingEndReason` | i32 enum | 1 |
| `SpaceshipWinner` | i32 | 1 |
| `MovementMode` | i32 enum | 1 |
| `UnitTotals[c]` | i32 | c=0..7 |
| `UnitStacks.Suppression` | i32 | 1 |
| `UnitStacks.DetachReply` | i32 | 1 |
| `UnitStacks.AttachReply` | i32 | 1 |
| `UnitStacks.RelocateReply` | i32 | 1 |
| `UnitStacks.BottomReply` | i32 | 1 |
| `UnitStacks.AnimationActive` | bool | 1 |
| `UnitStacks.DetachActive` | bool | 1 |
| `UnitStacks.AttachActive` | bool | 1 |
| `UnitStacks.RelocateActive` | bool | 1 |
| `UnitStacks.BottomActive` | bool | 1 |
| `UnitStacks.CargoActive` | bool | 1 |
| `UnitStacks.LiftActive` | bool | 1 |
| `UnitDeletion.Active` | bool | 1 |
| `UnitDeletion.CargoActive` | bool | 1 |
| `UnitDeletion.DestroyActive` | bool | 1 |
| `UnitDeletion.Reply` | i32 | 1 |
| `Mood.City` | optional city | 1 |
| `Mood.Happy` | i32 | 1 |
| `Mood.Unhappy` | i32 | 1 |
| `Calculation.Availability[i]` | u8 | i=0..24 |
| `Calculation.TileYield[i]` | i32 | i=0..2 |
| `Calculation.Totals[i]` | i32 | i=0..2 |
| `Calculation.RouteTrade[i]` | i32 | i=0..2 |
| `Calculation.HistoryHappy[i]` | u8 | i=0..4 |
| `Calculation.HistoryUnhappy[i]` | u8 | i=0..4 |
| `Calculation.HistoryExcess[i]` | u8 | i=0..4 |
| `Calculation.Unassigned` | i32 | 1 |
| `Calculation.SpecialistCount` | i32 | 1 |
| `Calculation.SupportedSettlers` | i32 | 1 |
| `Calculation.SettlerFood` | i32 | 1 |
| `Calculation.ShieldSupport` | i32 | 1 |
| `Calculation.JobPriority` | i32 | 1 |
| `Calculation.FoodRows` | i32 | 1 |
| `Calculation.ShieldRows` | i32 | 1 |
| `Calculation.SupportedUnits` | i32 | 1 |
| `Calculation.AggressiveUnits` | i32 | 1 |
| `Calculation.HomeAttackUnits` | i32 | 1 |
| `Calculation.CapitalDistance` | i32 | 1 |
| `Calculation.CapitalLink` | i32 | 1 |
| `Calculation.FoodOut` | i32 | 1 |
| `Calculation.FoodIn` | i32 | 1 |
| `Calculation.PollutionDivisor` | i32 | 1 |
| `Calculation.PopulationFactor` | i32 | 1 |
| `Calculation.Pollution` | i32 | 1 |
| `Calculation.ShieldWaste` | i32 | 1 |
| `Calculation.TradeCorruption` | i32 | 1 |
| `Calculation.Luxury` | i32 | 1 |
| `Calculation.Science` | i32 | 1 |
| `Calculation.Tax` | i32 | 1 |
| `Calculation.BuildingContent` | i32 | 1 |
| `Calculation.ExcessUnhappy` | i32 | 1 |
| `Calculation.MartialLaw` | i32 | 1 |
| `Calculation.WorkersOverflow` | bool | 1 |
| `Calculation.Processing` | bool | 1 |
| `Calculation.Reallocating` | bool | 1 |
| `Calculation.ApplyYield` | bool | 1 |
| `Calculation.JobFound` | bool | 1 |
| `Calculation.JobPosition` | point | 1 |
| `Calculation.CapitalCity` | optional city | 1 |
| `Calculation.FoodPartner` | optional city | 1 |
| `HumanWonders.Minimum[i]` | i32 | i=0..3 |
| `HumanWonders.Maximum[i]` | i32 | i=0..3 |
| `Spaceship.Mass` | i32 | 1 |
| `Spaceship.Support` | i32 | 1 |
| `Spaceship.Energy` | i32 | 1 |
| `Spaceship.Fuel` | i32 | 1 |
| `Spaceship.FlightTime` | i32 | 1 |
| `Spaceship.Success` | i32 | 1 |
| `Spaceship.ProjectedArrival` | i32 | 1 |
| `Score.Citizens` | i32 | 1 |
| `Score.Wonders` | i32 | 1 |
| `Score.SpaceshipInFlight` | i32 | 1 |
| `Score.SpaceshipArrived` | i32 | 1 |
| `Score.Pollution` | i32 | 1 |
| `Score.Peace` | i32 | 1 |
| `Score.FutureTechs` | i32 | 1 |
| `Score.BarbarianBonus` | i32 | 1 |
| `Score.Total` | i32 | 1 |
| `Score.ConquestBonus` | i32 | 1 |
| `Score.ScenarioPoints` | i32 | 1 |
| `Score.TotalObjectives` | i32 | 1 |
| `Score.ObjectiveCivValue` | i32 | 1 |
| `Score.CivObjectives` | i32 | 1 |
| `Score.TitleIndex` | i32 | 1 |
| `Score.Rating` | i32 | 1 |
| `Score.ObjectiveOutcome` | i32 enum | 1 |
| `Diplomacy.SelectedPair` | optional pair | 1 |
| `Diplomacy.Attitude` | i32 | 1 |
| `Diplomacy.EmissaryResponse` | i32 | 1 |
| `Diplomacy.Fear` | i32 | 1 |
| `Diplomacy.Demand` | i32 | 1 |
| `Diplomacy.RequestMode` | i32 | 1 |
| `Diplomacy.PeaceInclination` | i32 | 1 |
| `Diplomacy.LastContact` | i32 | 1 |
| `Diplomacy.NearbyUnits` | i32 | 1 |
| `Diplomacy.CapturedCities` | i32 | 1 |
| `Diplomacy.GiftsThisMeeting` | i32 | 1 |
| `Diplomacy.RecentPeace[c]` | bool | c=0..7 |
| `Diplomacy.Intrusions` | intrusion summary | 1 |
| `Diplomacy.OpeningEvaluationActive` | bool | 1 |
| `Diplomacy.InitialEvaluationDone` | bool | 1 |
| `Diplomacy.MeetingActive` | bool | 1 |
| `Diplomacy.AskedEmissary` | bool | 1 |
| `Diplomacy.AiMeetingActive` | bool | 1 |
| `Diplomacy.RaceThreat` | bool | 1 |
| `Diplomacy.OutranksTarget` | bool | 1 |
| `Diplomacy.TargetIsLeader` | bool | 1 |
| `Diplomacy.Aggressive` | bool | 1 |
| `Diplomacy.InitiallyAggressive` | bool | 1 |
| `Diplomacy.SuppressedAggression` | bool | 1 |
| `Diplomacy.DeclareWar` | bool | 1 |
| `Diplomacy.HadCeasefire` | bool | 1 |
| `Diplomacy.WarTarget` | optional i32 | 1 |
| `Diplomacy.StrongestEnemy` | optional i32 | 1 |
| `Diplomacy.WeakestEnemy` | optional i32 | 1 |
| `Diplomacy.BestTechnology` | optional i32 | 1 |
| `Diplomacy.SecondTechnology` | optional i32 | 1 |
| `Diplomacy.WantedTechnology` | optional i32 | 1 |
| `Espionage.LastMission` | optional i32 enum | 1 |
| `Production.SavedCategory` | i32 enum | 1 |
| `Production.SavedStock` | i32 | 1 |
| `Production.CompletedImprovement` | optional i32 | 1 |
| `Production.CivilizationTurnInProgress` | bool | 1 |
| `Production.WonderNotices[c][w].Started` | bool | c=0..7, w=0..27 |
| `Production.WonderNotices[c][w].Abandoned` | bool | c=0..7, w=0..27 |

The final path block stores 2,304 signed 32-bit Costs, then 2,304 Queue points;
Head and Tail as i32; optional CachedGoal point; Goal, CoarseStart and GridCenter
points; SelectedUnitType, ResultCost and Owner as i32; UniformCost and RoadsOnly
as booleans. Queue storage and indices are preserved even when the last search
has completed. Unchanged-goal searches may reuse Costs instead of reflooding.

This component deliberately does not contain entity/map records, globals and
scenario parameters, names, setup/views, multiplayer authority/runtime state,
event collections, rule definitions, process preferences/text/tokens, RNG,
command records, Lua data or turn-loop locals. Those need separate components
and one atomic owner installation. Existing scripted-save guards remain active.

Contract inputs: F02 retained world ownership, U01 operation flags, U03 search
caching, C02/C03 calculation work, C04 mood, C06 production snapshots, F04 human
wonder ranges, V04 diplomacy, V06 last mission, V07 spaceship work and V08 score.
The layout is a new native format, not an original-game layout or observation.
