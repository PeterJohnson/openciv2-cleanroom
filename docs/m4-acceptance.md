# M4 desktop acceptance audit

M4 is **complete for the desktop scope as of 2026-11-26**. This audit follows the objective in
[the implementation plan](implementation-plan.md#m4--complete-single-player-mechanics-and-ai).
Browser delivery and cross-platform qualification remain deferred. The
[work record](m4-desktop.md) retains individual implementation increments and
historical receipts; an old paragraph saying a later-implemented join is missing
is not a current task by itself.

The initial source inventory was inspected at `78a1417`; the G05–G07 review below
uses `6225eef`; the G08–G10/G12 review uses `3e30e41` and the same
2,079-group foundation report. A passing case proves its stated
boundary, not every condition of its owning specification. Native runs are
listed separately from shared service/session cases. None of these results is
an independent original-game observation.

## Required implementation groups

| Plan requirement | Actual composition inspected | Evidence and remaining qualification |
| --- | --- | --- |
| 1. F05 setup, W02 generation, V01 placement/compensation | `SinglePlayerGame.StartGenerated`/`StartNew`, `GeneratedInitialization`, `WorldEntry`, `StartingSiteSearch`; desktop `GeneratedGameOptions` and `GeneratedGameSetup` | Presets, size/retry boundaries, custom parameters, both topologies, retained maps, acceleration and fresh-world isolation have shared cases and native setup runs. F05 now initializes an absent research target (`−1`) before creation/compensation; all-slot reset and actual first-grant regression cases cover the clarified contract. W02's original-target evidence gap remains explicit. |
| 2. City/civilization/global economy and F04 | `SinglePlayerSession` constructs `SinglePlayerGameplay`, `SinglePlayerCityTurns`, `SinglePlayerCivilizationTurns` and `GlobalTurn`; `SinglePlayerRoundHost` schedules them | Actual city passes include both recalculations, food/support, production, research, mood, upkeep and pollution. Shared cases cover private decisions, removed cities, scan order and failures. Complete native retirement runs exercise the joined human/AI scheduler. The G04 review below records turn ordering, retained-state observations and failure coverage. |
| 3. Movement, combat, capture, lifecycle, diplomacy, missions and world mechanics | `SinglePlayerGameplay` constructs shared research/diplomacy/lifecycle/combat/mission/movement services; `SinglePlayerUnitExecution` adds actual orders, work, huts, barbarians and tactical callers | The G05–G10 rows identify real integration cases. Recent full-owner/native cases add conquest, AI defeat and both nuclear delivery routes. Do not interpret those encounters as complete from-start war games or qualification of all event/failure combinations. |
| 4. Classic A01–A08 policies and advice | Actual `UnitTactics`, `AutomatedOrders`, `AiUnitPasses`, city production and government/research/diplomacy policies are constructed on the shared graph | Controlled policy cases retain scan/tie/random laws and state changes; generated rounds and full games use those policies. `C06.session-advice-automation` covers actual production advice and human automation admission. The G11 policy/variant case review is recorded below. The G04 observation review and desktop closeout evidence are recorded below. |
| 5. Spaceship, score, victory, retirement, history and Hall | `SinglePlayerSession`, `SinglePlayerTurnEntryOperation`, player movement outcome tails, `PendingOutcomeOperation` and actual report/Hall services | Generated retirement, human/rival spaceship arrival, Continue/End, conquest and unconditional AI defeat have concrete full-owner cases and native receipts. Custom flight timing and Hall failure have shared owner cases. The recorded distinction between complete new games and loaded near-outcome encounters remains. |

## Required G01/G04–G12 cases

The identifiers in this table need not begin with `G`: the foundation registry
also names cases by the owning specification. Absence of a `G08.*` test name does
not establish absence of an economy integration case.

| Family and required joins | Concrete inspected cases | Review disposition and scope |
| --- | --- | --- |
| G01: setup → generation/path/regions → starts; second game | [WorldSetupCases](../tests/OpenCiv2.FoundationCases/WorldSetupCases.cs), [WorldEntryCases](../tests/OpenCiv2.FoundationCases/WorldEntryCases.cs), [GeneratedInitializationCases](../tests/OpenCiv2.FoundationCases/GeneratedInitializationCases.cs), [PremadeOwnerCases](../tests/OpenCiv2.FoundationCases/PremadeOwnerCases.cs); native random/custom/premade setup/replay | The reviewed setup matrix is detailed below. The clarified F05 reset and first compensation selection have concrete regression cases; W02 independent evidence remains an explicit gap. |
| G04: entire human/AI turn, city passes, diplomacy/census and movement | [SinglePlayerRoundCases](../tests/OpenCiv2.FoundationCases/SinglePlayerRoundCases.cs), [SinglePlayerCityTurnCases](../tests/OpenCiv2.FoundationCases/SinglePlayerCityTurnCases.cs), [SinglePlayerCivilizationTurnCases](../tests/OpenCiv2.FoundationCases/SinglePlayerCivilizationTurnCases.cs), [GeneratedPlayCases](../tests/OpenCiv2.FoundationCases/GeneratedPlayCases.cs) | Desktop concrete-case gate satisfied by the G04 review below: full human/AI rounds, custom rules, failures and per-command classic/retained-workspace/RNG comparisons on both topologies. This observation projection is not a restorable full-engine checkpoint. |
| G05: movement/goto/orders/transport/air with visibility/contact | [SinglePlayerUnitExecutionCases](../tests/OpenCiv2.FoundationCases/SinglePlayerUnitExecutionCases.cs), [SinglePlayerMovementCases](../tests/OpenCiv2.FoundationCases/SinglePlayerMovementCases.cs), [SessionAirTransportCases](../tests/OpenCiv2.FoundationCases/SessionAirTransportCases.cs) | Desktop integration-case requirement satisfied by the G05 review below: real movement/order/transport/air joins plus controlled cost, visibility, cancellation and failure cases. Native land movement is supplementary evidence. |
| G06: combat → capture → elimination/civil war, events and treaties | [SinglePlayerCombatCases](../tests/OpenCiv2.FoundationCases/SinglePlayerCombatCases.cs), [CivilWarCases](../tests/OpenCiv2.FoundationCases/CivilWarCases.cs), [SinglePlayerConquestCases](../tests/OpenCiv2.FoundationCases/SinglePlayerConquestCases.cs), [SinglePlayerDefeatCases](../tests/OpenCiv2.FoundationCases/SinglePlayerDefeatCases.cs) | Desktop integration-case requirement satisfied by the G06 review below, including Palace/partisan/civil-war/custom/failure cases. Full-owner/native conquest and defeat add outcome integration. Remote execution remains a later network requirement. |
| G07: delivery or meltdown → blast → deletion/population/pollution | [NuclearCases](../tests/OpenCiv2.FoundationCases/NuclearCases.cs), [SinglePlayerCombatCases](../tests/OpenCiv2.FoundationCases/SinglePlayerCombatCases.cs), [SinglePlayerNuclearCases](../tests/OpenCiv2.FoundationCases/SinglePlayerNuclearCases.cs) | Desktop integration-case requirement satisfied by the G07 review below: actual weapon and meltdown callers, controlled damage/ordering and failure cases, plus the native SDI/blast delivery matrix. |
| G08: city economy/production/trade/research with government and city commands | [SinglePlayerCityTurnCases](../tests/OpenCiv2.FoundationCases/SinglePlayerCityTurnCases.cs), [SessionProductionCases](../tests/OpenCiv2.FoundationCases/SessionProductionCases.cs), [SessionCityManagementCases](../tests/OpenCiv2.FoundationCases/SessionCityManagementCases.cs), [CaravanTradeCases](../tests/OpenCiv2.FoundationCases/CaravanTradeCases.cs) | The G08 review below satisfies the concrete integration-case gate for the implemented contract, including custom rules and failures. The C06 scenario wonder-option mapping is resolved by the contract clarification and integration below. |
| G09: diplomacy/missions with appraisal, grants, visibility, capture and events | [SinglePlayerDiplomacyCases](../tests/OpenCiv2.FoundationCases/SinglePlayerDiplomacyCases.cs), [SinglePlayerMissionCases](../tests/OpenCiv2.FoundationCases/SinglePlayerMissionCases.cs), [SinglePlayerMovementCases](../tests/OpenCiv2.FoundationCases/SinglePlayerMovementCases.cs) | Desktop integration-case gate satisfied by the G09 review below: actual negotiation/grant/mission/capture joins, private recipients and retained failure prefixes. The previously deferred P07 option is now specified as ShowHumanStarts; admission implementation/qualification remains separate, and remote peer branches remain M6. |
| G10: work/warming/huts/raids with orders, AI and turn sequencing | [SinglePlayerSessionOrderCases](../tests/OpenCiv2.FoundationCases/SinglePlayerSessionOrderCases.cs), [SinglePlayerUnitExecutionCases](../tests/OpenCiv2.FoundationCases/SinglePlayerUnitExecutionCases.cs), [GlobalTurnCases](../tests/OpenCiv2.FoundationCases/GlobalTurnCases.cs), [BarbarianSpawningCases](../tests/OpenCiv2.FoundationCases/BarbarianSpawningCases.cs) | Desktop integration-case gate satisfied by the G10 review below: actual work/order, hut creation, spawning, ransom and warming joins with controlled custom/failure cases. The passive native retirement game does not supply the raid evidence. |
| G11: assessment/orchestration through actual policies and children | [UnitTacticsCases](../tests/OpenCiv2.FoundationCases/UnitTacticsCases.cs), [AiUnitPassCases](../tests/OpenCiv2.FoundationCases/AiUnitPassCases.cs), [GeneratedPlayCases](../tests/OpenCiv2.FoundationCases/GeneratedPlayCases.cs) | Desktop concrete-case gate satisfied by the G11 review below: actual assessment/production/order/diplomacy children, controlled scan/tie/retention laws, government/difficulty/role variants and failures. Generated games exercise the same production graph; they do not establish original-game equivalence. |
| G12: spaceship/outcomes → reports/Hall/save/later state | [SinglePlayerSpaceshipCases](../tests/OpenCiv2.FoundationCases/SinglePlayerSpaceshipCases.cs), [SinglePlayerConquestCases](../tests/OpenCiv2.FoundationCases/SinglePlayerConquestCases.cs), [SinglePlayerDefeatCases](../tests/OpenCiv2.FoundationCases/SinglePlayerDefeatCases.cs), complete retirement runs | Desktop integration-case gate satisfied by the G12 review below: full-owner outcomes and exact-save replay, custom timing, Hall failure and later-session behavior. Complete from-start retirement remains separately qualified; this profile uses explicit text fallback for unavailable ending media. |

## G01 setup matrix review

The current suite already exercises the required setup matrix:

- `GenerationSizeAndParameterMatrix` runs all three presets, odd height and
  minimum/maximum dimension cases on both topologies, then the land-form/age
  combinations and climate/temperature extremes through the actual generator.
- `GenerationControlledReplay` replays controlled logical draws and compares
  all generated tiles, region summaries and both coarse path grids.
  `GenerationRetainedFinalization` checks odd-height retained maps, original
  starts/seed/visibility/memory, resource markers and final polar edits. These
  are implementation regressions and specification-derived assertions.
- `GenerationFertilityRules` covers signed custom yields; the owning generation
  cases separately assert alternating rainfall, river rollback, region labels
  and connectivity costs. This supplies the meaningful generation-stage
  observations without requiring original helper traces.
- `GeneratedCivilizationIntegration` joins actual generation and initialization
  for the three presets, odd height, maximum width, both topologies and several
  difficulties. It repeats each game with different cooperative poll budgets
  and compares starts, civilization advances and RNG draws. `GeneratedWorldEntryCreation`
  removes supplied generation/creation/balancing children from F05 entry.
- `WorldEntryIsolationAndClassicScratch` covers completed, cancelled and failed
  previous games, distinguishes token generations, and checks replaced simulation,
  rules, naming and classic-file scratch. `GenerationWorldEntryIntegration`
  additionally compares actual generated maps after reuse.
- `PremadeOwnerStartsAndPlay` uses actual raw-map loading, retained starts and
  production gameplay through founding and a complete round on both topologies.
  Its companion case covers cancelled/malformed maps, replacement failure and
  explicit pattern-clock choices. Authored custom-rule generated games also
  exercise actual setup through multiple human/AI rounds.

These cases establish concrete G01 integration coverage. They predate the F05
research-target clarification and do not validate its `−1` correction or supply
independent original-game W02 evidence.

## G04 full-turn and retained-state review

`GeneratedPlayRounds` and `GeneratedPlayRecordedCommands` use actual F05/W02
setup and the complete local session graph with authored custom rules on both
topologies. The replay runs the recorded commands/replies without running the
human policy again, inserts extra pure observations, and compares every command
boundary through founding, production choices, four human/AI rounds and retirement.
The complete native retirement runs below provide separate long-session evidence.

| Required comparison | Inspected evidence |
| --- | --- |
| Old/new turn and year | `GlobalTurnOldTurnAndThrone` retains the old turn/year while actual warming, history and throne work run; only the completed choice permits advancement/reset. `GlobalTurnCalendarAndPeaceWrap` checks the new year under custom scenario timing and signed wrap. `GlobalTurnRequiredFailurePrefixes` distinguishes failures before and after advancement. |
| Civilization order and live admission | `SinglePlayerRoundGlobalAndRepeat` checks repeated global advancement, barbarian-first then ascending civilization order, human wonder refresh and one autosave per processed civilization. `SinglePlayerRoundResume` skips the first ordinary resumed upkeep while still admitting input. `SinglePlayerRoundLiveEligibility` checks a changed live set and dead resume target at real input boundaries. |
| City passes and deleted exits | `SinglePlayerCityPassActualEconomy` processes descending cities through real food, production and the second support calculation, then publishes remembered size and shield surplus. `SinglePlayerCityPassAiAndPresentationFailure` covers both controllers and completed tails after presentation failure. `SinglePlayerCityPassFamineAndDisposal` checks a removed city skips its tail while retaining the declared calculation state, and disposal prevents later city work. |
| Diplomacy, census and autosave | `SinglePlayerCivilizationUpkeepOrder` runs real recovery/city/research/diplomacy/assessment, asserting their ordering and delayed autosave for both controllers. `SinglePlayerCivilizationUpkeepSpaceship` and `SinglePlayerCivilizationUpkeepPrivateFinance` retain private decisions before autosave without duplicate processing. `SinglePlayerCivilizationUpkeepFailureAndDisposal` distinguishes cosmetic failure, disposal and required storage failure. |
| Events, notices and player commands | `SinglePlayerRoundReprocessEvents` executes the actual S02 turn text/one-shot event before resumed upkeep. `SinglePlayerRoundSessionCommands` routes a private tutorial, then executes a real player order between scheduler segments. `SinglePlayerRoundFailuresAndDisposal` preserves completed rounds and autosaves after cursor/history failure, owns the casualty snapshot, and releases the session pin on disposal. |
| Saved and retained observations | `GeneratedPlayRecordedCommands` compares exact classic bytes, U03 path cache/selection inputs, C06 production/notices, C02–C04 calculation/mood/jobs, human wonder summaries, V04/A08 diplomacy, V06 last mission, V07 performance, V08 scoring, local lifecycle guards, unit totals, phase/outcome/token state and both RNG checkpoints. It requires populated path costs, production stock, city yields and score citizens. `GeneratedPlayFailurePrefix` compares the same projection after stopped-session command rejection. |

The retained-state selection follows actual consumers, not original private
memory layout:

- C03's cached path reads the retained mood; A03 `CityTerrainGoals.Publish`
  reads the job; A02 wonder choice and C06 purchase budgets read the F04 human
  wonder summary. `CityFullCalculationAndCachedState`,
  `CityTerrainCalculationAndBoundary` and `HumanWonderSummaryRetention` exercise
  these dependencies with controlled values. Arrays in the replay projection are
  copied so later passes cannot alter an earlier observation.
- V04/A08 later evaluation and relation review consume selected attitude,
  opening/meeting state, recent peace and intrusion results. G09/G11's retained
  cases and `DiplomaticReportRetainedEffects` exercise non-default values and
  their actual effects. `IncidentLeniencyLiveWorkspaceAndAlliance` distinguishes
  the V06 last-mission consumer and its real treaty/attitude result.
- V07 retains projected arrival across launched calculations and ship loss;
  `SpaceshipPreviewRetentionAndCalendar` distinguishes those fields from stored
  short years. V08's report/rating stages consume the score workspace;
  `ScoreComponentsAndRawWonders` checks deliberately retained objective/rating
  values, while `ScoreReportPreparation` checks real recalculation and an owned
  report snapshot. G12 supplies populated ship/outcome continuations separately.
- Local stack suppression and lifecycle activity affect later admission and
  validation, so the projection includes them. Remote reply fields have no local
  consumer. U03 queue/head/tail are reset before the next flood; its cached costs
  are included because cache hits read them. Operation-local continuation state
  is exercised at retained decisions in the owning cases; the settled snapshots
  do not pretend to serialize a running continuation.

The 27 named review cases are registered and passed in
`build/test-results/m4-workspace-snapshot-native.json` (all 2,079 groups pass;
SHA-256 `b6e748ec89cce19f8dbbb1731acbf5bc9da068cfe44cdef2554cbbbf7aeaec3e`).
All 1,032 compiled inputs were verified. Root build and formatting verification
pass; the native suite passes 2,114 tests with its two existing platform/device
skips. The case index `build/test-results/m4-turn-audit.json` has SHA-256
`dbd4e2261014b82d5d5780f3d2783192ea28f681aeaf67f4da795ea9fe651799`.
Earlier receipts keep their original source bindings.

This satisfies G04's desktop concrete-case and full-turn observation requirement.
It does not turn classic saves, replay journals or player-filtered observations
into full-engine checkpoints. Typed report values have the owning report tests;
the replay journal's documented omissions remain explicit. These are
specification-derived and own-engine reproducibility results, not independent
original-game observations. The remaining contract and desktop delivery items
below still prevent M4 closure.

## G05–G07 integration-case review

The following review satisfies these families' desktop **concrete-case** gate in
X02 §9. It does not claim exhaustive original-game equivalence or completion of
other M4 requirements. Controlled service cases establish exact branch laws;
joined session/owner cases establish real gameplay composition and continuation.
The tests supply rules, logical random choices, human answers and external effects,
not replacement gameplay results in the cited parent integrations.

| Required comparison | Inspected evidence |
| --- | --- |
| G05 costs versus estimates and failed movement | `MovementStepCostRules` and `MovementChargeLotteryAndPreview` check custom terrain/road costs, execution/preview differences and partial failure. `SinglePlayerMovementOrdinaryAndTransport` joins actual charging, relocation and boarding. `LandEntryZoneOrdering` checks zone-control stopping, disclosure and the custom ignore-zone ability. |
| G05 goto, visibility, active-unit changes and retained decisions | `SinglePlayerExecutionGotoContact` uses actual orders, W03 contact and a retained S02 text decision, including disposal after the committed move. `HumanPhaseBoundChangeReselects` checks a newly created unit changes active selection. `SinglePlayerMovementFailureAndDisposal` retains movement/technology effects and releases movement activity after failed or disposed continuations. |
| G05 cargo, air and fuel | `SessionTransportUnload`, `TransportExplorationWakeup` and the composed movement case check carrier links, passenger selection and exploration wakeup. `MovementFinishAircraftCoastAndBoarding` joins actual fuel/sinking losses and cargo deletion, including display failure. `SessionAirliftChoicesAndTransfer`/`SessionAirliftThreatAndLoss` cover private choices, cancellation, transfer and interception. `SessionParadropEntryAndTarget`, `SessionParadropLanding` and `SessionParadropCapture` cover custom range, landing state, permission, capture and window cleanup. |
| G06 strength, rounds and ordered loss | `CombatStrengthAndCache`, `CombatRoundTiesAndRerolls`, `CombatRoundContinuation` and `CombatRoundInitializationAndFailures` check strength/captured inputs, tie/reroll laws, cooperative completion and custom/failure branches. `CombatLoserGroupingAndProtection`, `CombatStackCapturedNext` and `CombatResolutionRoundsAndProduction` cover stack protection/cargo, deletion traversal and actual post-combat production. `SinglePlayerCombatExecutionAndPermission` joins the real combat chain for victory, loss and declined attack. |
| G06 capture, treaties and events | `SinglePlayerCombatPrivateCasualtyEvent` and `SinglePlayerCombatCaptureEvent` retain actual S02/technology decisions at the correct publication boundaries. `CityCaptureConquestOrdering` checks plunder, ownership, building changes, treaty flags and event/notice order. `CityCaptureIncitedTransfersAndFailures` checks transferred units, retained commits, failure and disposal. |
| G06 Palace, partisans and civil war | `CityCapturePalaceAndSchism` checks Palace offers/payment, replacement production and spaceship loss; `CityCaptureDeletionTechnologyAndPartisans` joins deletion/grants/partisans. `CapturePartisanCreationAndPlacement` uses actual creation with custom terrain and placement ties. `CivilWarRegionsKnowledgeAndUnits` checks split census, treasury, knowledge, ownership and rehoming; `CivilWarFailuresAndAlias` checks partial progress and cleanup. Full-owner/native conquest and AI defeat separately cover last-city outcomes and replay. |
| G07 weapon, SDI and blast order | `NuclearInterceptionAndNotices` checks first qualifying SDI, owner/range/check gates and no blast on interception. `NuclearStacksAndDiplomacy` checks all stack losses precede population damage and treaty effects use the specified owner. `NuclearBlastFeaturesAndPopulation` and `PollutionPlacementMemoryAndWrap` check terrain features, population and pollution/memory accounting. Actual empty/defended weapon delivery and isolated replay have the shared-owner/native cases already recorded above. |
| G07 meltdown and failure distinction | `CityMeltdownActualBlast` joins W05 to the actual U07 damage-only operation: SDI does not prevent meltdown, units survive, population/pollution change and nuclear-war diplomacy is absent. `CityMeltdownGates`, `CityMeltdownSampling`, `CityMeltdownScenarioAutoplay` and `CityMeltdownRestoredMood` check eligibility, difficulty laws and prior mood effects. `CityPollutionCosmeticFailures`/`CityPollutionRequiredFailures` and `NuclearNestedLifecycleAndFailures` distinguish harmless presentation failures from committed prefixes and retained nested elimination. `NuclearSessionIncidentPrivacy` checks the correct human recipient. |

All 45 enumerated review cases are registered and passed in
`build/test-results/m4-retained-native.json`; its 1,032 compiled inputs matched
the reviewed sources. The audit receipt `build/test-results/m4-integration-audit.json`
records the method → registered-case → file mapping and the foundation report hash.
The audit receipt's SHA-256 is
`c89a0b359697d3a3e4ece594bae6e9fac50abe0ab4ed0357b01d8f87cfcd03df`.
This receipt is an index into inspected passing tests, not an additional test run.
Original-peer/network branches remain M6 work; browser and cross-platform
qualification remain deferred. No new unresolved gameplay contract was found in
these three family reviews.

## G08–G10 and G12 integration-case review

These dispositions use the same concrete-case standard as G05–G07: inspect the
assertions and actual child composition, then verify registration, passing results
and compiled-source identity. They do not infer coverage from test names alone or
require every controlled branch to be repeated through native mouse input.

| Required comparison | Inspected evidence |
| --- | --- |
| G08 mood, distribution, growth and support | `CityMoodNormalizationExamples` asserts 256/−256 inputs before narrowing; `CityMoodStagesAndMilitary` covers government/difficulty/military effects. `CityDistributionRatesAndSpecialists` checks tax/science/luxury rounding and custom Fundamentalism rules. `CityCapitalizationAndScalarPublication` distinguishes full-width values from stored overflow. `FoodGrowthAndBlockedRefill`, `FoodAiFactorsAndProductionBoundary` and `CitySupportChargeAndDomains` cover facility gates, one-step growth, custom box/support values and charged unit roles. `CityFullCalculationAndCachedState` joins the real calculation children and checks retained fields across cities. |
| G08 real city passes and partial completion | `SinglePlayerCityPassActualEconomy` runs descending cities through actual production, second-pass support and remembered-size publication. `SinglePlayerCityPassAiAndPresentationFailure` and `SinglePlayerCityPassFamineAndDisposal` cover both controller kinds, committed production/economy after display failure, deleted-city exits and disposal. `CityProductionDarwinSequentialResearch` retains two real research choices before the production tail; `CityProductionWonderRaceAndLoss` covers human priority and unavailable wonders. |
| G08 expiry, upgrades and trade | `ResearchGrantPhilosophyAndWonderExpiry` exercises acquisition-triggered expiry; `LeonardoSelectionAndRetention` checks actual upgrade selection and preserved fields. `CommodityGatesAndRanking` checks refresh gates and tie direction. `CaravanPaymentFormula` joins payment to treasury, research, consumption and route creation, including cap and scalar overflow. `CaravanReciprocalSelectionAndMissingNames` and `CaravanNestedLossAndFailurePrefixes` cover reciprocal cargo selection, retained route/payment effects, required failure and harmless presentation failure. C06 now maps the scenario restrictions to the live S01 flags; see the clarification below. |
| G09 negotiations, grants and recipients | `SinglePlayerDiplomacyConversation` joins actual gifts, technology acquisition, map sharing and treaties, including refresh failure. `SinglePlayerDiplomacyScenarioCreation` retains nested creation/contact/grants and disposal; `SinglePlayerDiplomacyAudiencePermission` covers denied audiences, grant failure, Cancel and Timeout. `SinglePlayerDiplomacyPrivateExchange` checks actor/recipient separation and grant/treaty ordering around a retained Great Library decision. |
| G09 prices, escape and capture | `UnitBribePriceAndCapitalDistance` and `UnitBribeCachedPriceAndTransfer` check custom costs, governments, quoted-price retention and live transfer effects. `UnitSabotageDispatchAndActualEscape` checks cancellation, successful escape and loss. `IncitementPriceAndDiscounts`, `IncitementPaymentEscapeAndTransfer` and `IncitementSessionPrivacyAndClosure` join payment, escape/incident, actual capture and private windows. `SinglePlayerMissionCaptureDiagnostics` retains completed capture/grants after a presentation failure; `SinglePlayerMissionDamageAndBribe` exercises the composed mission services. P07's option mapping and admission are implemented; signed-word and disclosure cases are recorded below. |
| G10 work, conversion and warming | `SinglePlayerSessionTerrainWork` joins the real human command to work completion across rounds; `SinglePlayerExecutionAiWork` uses the actual reverse AI order pass with custom rules and cursor failure. `TerrainWorkDonorAndStackCompletion`, `TerrainWorkFeaturesAndKnowledge` and `TerrainWorkConversionCleanupAndFailure` cover donors, feature conversion, remembered information and partial effects. `WarmingEventSeverityAndCounters`, `WarmingCoastalMemoryAndFeatures`, `WarmingTerrainAndDryPattern` and `WarmingFailuresAndLocalAdmission` check live transformations, selective memory changes, severity patterns and failure cleanup. |
| G10 huts, raids and sampling laws | `SinglePlayerMovementHutCreation` joins real movement to hut removal and unit creation. `HutMetalsAndAdmission` and `HutBarbarianPlacementAndTypes` use controlled primary draws with difficulty/custom-terrain variants. `BarbarianSeaSearchAndExhaustion`, `BarbarianSeaFailureActualDeletion` and `BarbarianUprisingSearchLimitAndControl` check retry bounds, capacity failure, actual deletion and placement gates. `BarbarianOrderTiesAndMovement` and `BarbarianLeaderOrders` consume the declared secondary [0,5]/[0,3] neighbor draws; the former joins its chosen destination to actual movement. `SinglePlayerExecutionRansom` exercises actual tactics and pay/refuse branches. `GlobalTurnRealSpawningAndCosmeticFailures` and `GlobalTurnRequiredFailurePrefixes` join spawning/warming to F04 and preserve the correct turn boundary on failure. |
| G12 construction, arrival and outcomes | `CityProductionSpaceshipAndAutomation` connects production to actual parts; `LoadedOwnerSpaceshipOutcomes` covers human/rival arrival, launch decline/retry, custom timing and both Continue choices. `LoadedOwnerConquestOutcomes` and `LoadedOwnerAiDefeat` use actual movement/combat or AI turns to last-city outcomes. Their owner replay checks compare exact saved bytes; Continue cases require another completed round without repeating the outcome. Native counterparts and the separately verified 470-round retirement game remain recorded above. |
| G12 reports, failure and later state | `PendingOutcomeContinuations` re-reads live reason/year/mode after report children and covers Hall failure. `PendingOutcomePresentations`, `EndGameReportOrder`, `ExplicitRetirementFailureAndFlags` and `ObjectiveScoringAndPerspective` check meaningful outcome text, report order, objectives, scoring/quit flags and failure behavior. `LoadedOwnerSpaceshipHallFailure` verifies the failed Hall tail through the full owner and replay. `OutcomePresentationOperation` explicitly reports unavailable ending artwork/narrative while preserving required information and completion; these tests qualify that fallback profile, not authored media playback. Broader authored media remains M5 in the implementation plan. |

The audit receipt `build/test-results/m4-economy-world-audit.json` binds 61 reviewed
registered cases to that passing foundation report and 1,032 compiled inputs.
Its SHA-256 is `c4591205f393a035246bb0d23fb55143a1c0efdcc81bfdb0eacd3a1a8a6cd437`.
This is a review index, not a new test run or original-game evidence.
No new unresolved contract was found in that review. The later C06 and P07
contract/implementation closures are recorded below.

## G11 AI integration-case review

The production composition in `SinglePlayerCivilizationTurns` constructs actual
A01 assessment and A08 government/diplomacy children around the shared city pass.
`SinglePlayerUnitExecution` constructs A03–A07 tactics, U03/U04 execution and the
AI unit passes. Generated rounds use these services. The controlled cases below
qualify the required policy distinctions separately from those long runs.
Supplied rules, logical draws, human decisions and external effects are test
inputs; a selected child's replacement result is not evidence of its integration.

| Required comparison | Inspected evidence |
| --- | --- |
| Assessment, census and production | `AssessmentOrderedCensusAndAging` checks counts, flags and goal aging. `AssessmentRegionalPoliciesAndProduction` joins changed regional policy to real C06/A02 reselection and production counts. `AssessmentGoalsAndReverseAllocation` checks reverse unit assignment and equal-priority destinations. `AssessmentRetirementAndUpgrade`/`AssessmentEliminationAndGovernment` join actual loss, upgrade, recreation and government services. |
| Retained assessment and failures | `AssessmentRetainedElimination` and `AssessmentRetainedRetirementAndDisposal` preserve committed loss around a nested human incident, distinguish disposal and require terminal idempotence. `AssessmentRetainedSearchAndFailure` resumes actual start-site search and rejects retry after required failure. `AssessmentAirGoalsAndFailurePrefix` checks custom air goals and census/task changes retained before invalid arithmetic. |
| Production ties, scratch and human advice | `AiProductionEarlyAndBarbarianChoices`, `AiProductionImprovementTiesAndUnrest` and `AiProductionPreferencesAndCutoff` distinguish reverse shortcuts, first improvement ties, advice, automation and preference thresholds. `AiProductionDonorTerminationAndStaleNeed` uses actual airlift and retains the opening defensive need. `AiProductionWonderRawChoiceRetainsWeightedMinimum` checks that a later raw winner retains the earlier weighted minimum. `AiProductionRetainedCityAndFailure` retains a completed sale before a required read failure. `SessionProductionAdviceAndAutomation` exercises actual commands and all three automation modes without changing human ownership. |
| Settlement/work and actual execution | `ColonistThresholdsAndTaskRetention` covers signed custom work thresholds, Anarchy and earlier task retention. `WorkerActualOrderExecution` joins the chosen cleanup order to real work completion, counter reset and movement consumption. `WorkerMissingRulesRetainGoals` preserves goal mutations before a required missing-rule failure and verifies that an earlier travel branch does not read unused work definitions. |
| Ground scans, ties and changed targets | `GroundPlannerTiesOrdersAndRoles` checks ties, hold/orders, invalid prior direction and role adaptation. `GroundPlannerBaseAndAir` checks custom costs and draw consumption before air replacement. `GroundPlannerHostilityScans` distinguishes repeated any/all-human scans. `GroundPlannerFallbackAndFailure` retains actual bribery payment/ownership after failed publication. `UnitTacticsPrivateBribe` resumes planning after the real private pay/cancel decision, checking the next destination and recipient rejection. `UnitTacticsActualOrderExecution` follows the chosen destination through real movement. |
| Naval candidates, fallback and retries | `NavalLandingCandidatesAndTies` checks center ties, occupancy and an empty candidate set; `NavalNearShoreTopologyAndFallback` covers both topologies. `NavalNearShoreActualMovement` executes the chosen shore order. `UnitTacticsTransportRetry` retains/replaces orders around the real naval retry and wakes cargo. `AiPassesExtraTransport` covers custom sea workers, visibility/enemy gates and the distinct barbarian transport branch. |
| Air and special roles | `AirSuperiorityAdjustedTies`, `AirCityRaidGatesAndScenario` and `AirCapturedTypeAndFailures` cover adjusted ties, role/range/treaty/historical branches, captured type and failures. `AirRecoveryActualOrderExecution` performs the chosen return move. `UnitTacticsSpecialDestinations` covers no-city diplomat/caravan loss and retained goto. `UnitTacticsNuclearReload` checks the live coordinate/context reload; `UnitTacticsActualParadrop` performs real paradrop and city capture. |
| Unit pass ordering and lifetime | `AiPassesReverseAndAdmission`, `AiPassesHistoricalAirFirst` and `AiPassesNoMovesAndSleep` distinguish reverse scans, historical air ordering and no admitted work. `AiPassesActionLimits` consumes the specified controlled draws through actual busy movement rejection. `AiPassesFoundingBoundChange`/`AiPassesHutAppend` exercise shrinking/growing live unit bounds. `AiPassesFailures` and `UnitTacticsFailureAndDisposal` retain committed prefixes, tolerate declared cosmetic failure and prohibit retries after required failure/disposal. |
| Research, government and difficulty | `ResearchRecommendationAndStartingGrant` checks controlled human/AI sampling, nonpositive recommendations and actual acquisition. `GovernmentChoiceTransitionsAndDraws` checks government ties, lock and restricted-choice draws through V02. `StanceRegionalPressureAndRetention` checks full-width regional pressure, Chieftain scaling and retained opening fields; `StanceGovernmentAndPatience` performs actual government change and Republic/scenario restrictions. `AiExchangeOneSidedGates`/`AiExchangeLeadingHumanOverride` cover directional alliance/tribute, Emperor/Chieftain and leader thresholds. |
| Diplomacy and retained grants | `AiExchangeSelectionAndActualGrants` checks first tied acquisition, both transfer directions and research reset. `AiExchangeRetainedGovernmentAndDisposal` commits the first grant, waits for the real government choice, and conditionally completes the second. `ReviewFightSenateAndFailures` joins border review to actual treaty/government changes for Democracy, Republic and Despotism with scenario, draw and failure variants. The full session diplomacy joins are separately recorded under G09. |

All 54 enumerated cases are registered and passed in
`build/test-results/m4-city-snapshot-native.json`. Its 1,032 compiled inputs match
the reviewed `97e6229` sources. The method/registry/file index is
`build/test-results/m4-ai-audit.json`, SHA-256
`e79ce3f2424b2f3735c220e8dd905997257fbe1ffe99ecd9a044610fa297752d`.
This closes G11's desktop concrete-case review, including the required variant
categories; it does not claim an exhaustive cross-product or independent original
AI equivalence. No new unresolved contract was identified. Remaining M4 contract
and desktop replay requirements are listed below.

## Initial player Lua requirements

The current native [22-group suite](../tests/OpenCiv2.AutomationCases/AutomationSuite.cs)
passes with 741 compiled inputs/20 artifacts, recorded in
`build/test-results/m4-audit-lua-native.json`. The unchanged native worker also
passes reply, instruction, heap, framing and heap-admission checks in
`m4-audit-worker.log`.

| Explicit requirement | Current evidence | Qualification |
| --- | --- | --- |
| Pinned optional interpreter; headless/basic builds independent | Central package locks, optional Automation solutions, project-graph check | Implemented; no interpreter dependency is added to Core/Contracts. |
| Production example on a human binding; manual equivalence | `CityProductionPolicyReplay` consumes the real completion event, verifies the exact normal request, and compares saved bytes with manual commands; native full-session policy driver | Shared evidence and the 12-check native policy refresh below pass. This does not replace classic AI production. |
| Own-unit/city/map/status/notices/advisors, bounded pages and pure reads | [ObservationCases](../tests/OpenCiv2.AutomationCases/ObservationCases.cs), scoped provider cases, `inspect-player.lua` | 32-row pages, revisions, withheld fields, report preparation separation, payload limits and stale/revoked access are covered; the five-check native observation refresh below passes. |
| Message/choice dialogs, stable IDs/text, deadlines/defaults and yielding | [DialogCases](../tests/OpenCiv2.AutomationCases/DialogCases.cs), `choose-plan.lua`, native loaded dialog driver | Wrong recipient, forbidden script replies, stale/duplicate inputs, cancellation/revocation, timeout/default, bounded text and human wait past worker deadline are covered. |
| Pause/cancel/lifetime, budgets and committed effects | Shared instruction/host budget, error, cancellation, ownership and lifetime cases; actual isolated worker checks | Native worker imposes the desktop heap cap. The in-process adapter does not claim a per-task heap cap. |
| Restricted capabilities and explicit activation | `SandboxAndLimits`, observer/descriptor/revocation cases; explicit `--script` launcher and Start control | No default file/process/network/native-module access. Human ownership and classic-AI admission remain separate. |
| Script-free gameplay replay and identities | `LocalReplay`, full-owner replay cases and desktop generated/loaded/setup capsules, actual isolated native replay | Implemented for the declared profiles. Accepted replacement owners now have native sequence recording/replay evidence below. Scenario-resource capture remains unsupported in the desktop capsule; owner-only scenario replay tests do not close it. |
| Explicit task version/script identity; no VM state in classic files; optional private RNG | [automation contract](automation.md) and [replay format](replay-format.md); API/script identities are bound, Lua randomness is unavailable | Durable task restoration is explicitly M5. No script-private RNG is currently provided. |

Browser delivery/WASM qualification stays deferred by the user. Existing shared
browser maintenance results are retained without treating them as desktop or
full-platform qualification. Scenario-authority Lua and durable continuation stay
in the plan's M5 scope.

## Accepted replacement replay

The desktop recorder now retains each successfully installed game in order.
Returning from setup and failed/cancelled candidates preserve the current owner;
successful replacement stops its task, captures its settled journal and installs
a fresh binding. One accepted owner keeps the existing capsule format; multiple
owners use the bounded `OC2MULT1` sequence in [the replay contract](replay-format.md).
Replay reconstructs every owner from its captured inputs without Lua and publishes
only the final owner's save after all segments succeed. This does not preserve VM
state or replay arbitrary external filesystem changes.

The new native receipts bind 824 compiled inputs, verified against the working
sources. They supersede the replacement-recording restriction in older work-record
entries, without changing those entries' historical claims.

| Receipt under `build/test-results/` | Observed result | SHA-256 |
| --- | --- | --- |
| `m4-replacement-desktop.json` | 15 native policy/lifetime checks, exactly two accepted owners, isolated script-free replay | `751495aca11436c2fa0af73cb6a7ccf55fa70e96105be89237c101f99cc2dfba` |
| `m4-replacement-single-desktop.json` | 8 single-owner interaction/replay checks | `2bb470f4b34bb8f47244f90dfac46603f1181bf989eddb385dbbf8ac747bd889` |
| `m4-replacement-pending-desktop.json` | 8 pending-close checks; incomplete gameplay rejects export | `f6d294d5d4c400c3d8e8125ea00272d832e9eed05012a47fdb76d4e837ba8a53` |
| `m4-replacement-sequence-checks.log` | 15 actual-launcher checks, including invalid counts/lengths, nesting, integrity and failure in either owner without output publication | `604f43191adc8f7774a173797d9aab4c2a945fff6c1ba81a5df484aa5c172e4b` |
| `m4-replacement-lua-native.json` | 22 shared Lua groups | `f4b2a0c82f886714c8eef3a6355e4c4b3f2ae4672be06e3efcc10218952cb477` |
| `m4-replacement-lua-browser.json` | Same 22 groups and matching production effects; required maintenance only | `8ca0e3f91318aa0d9bf05d1dd7cebef2ab0aa05edc330487007dedb384e9aecb` |

The sequence capsule has SHA-256
`5678a2d655812e5c2a8aa08ec63f98fadab8c62ce3c0dfd8d99cf2286e4245ed`;
its final classic save has SHA-256
`4f394245270781d9b091ba1e0ce4ace623c05269e9f6f383d76ab7dd1520bbe1`.
The optional desktop automation Release build has no warnings or errors; root and
optional solution formatting and verification pass. Native UI runs used isolated
Xvfb. These are own-engine acceptance results, not original-game observations.
Full scenario resource capture remains outside this capsule's supported profiles.

## Desktop caller and milestone boundary review

The review at `b608f11` distinguishes missing M4 gameplay information/decisions
from the full presentation and scenario work explicitly assigned to M5:

| Surface | Inspected path and disposition |
| --- | --- |
| Ordinary setup and replacement | `GeneratedGameSetup` supplies size/custom parameters, difficulty, opponents, barbarian activity, advanced rules, acceleration, names/titles, tribe and style choices to actual F05 setup. `SeamApp.SinglePlayer` installs only ready candidates and retains the old game on cancellation/failure. G01 and native setup/replacement receipts cover these paths. Portrait and style previews, plus new-scenario setup, remain M5 presentation/scenario work. |
| Commands and retained decisions | `SinglePlayerView` binds movement/orders, city management, rates, revolution, research goals and outcome/report controls to `SessionPanel`. Its descriptor console exposes additional admitted commands. `InteractionDialogView` displays the operation's choices/text/city information and submits scoped replies; the UI does not supply replacement mechanics. Native gameplay, city, outcome and dialog receipts cover these bindings. |
| Turn and city information | `SinglePlayerTurnPresentation` publishes war, border, barbarian, warming and casualty notices before optional view/history callbacks. `SinglePlayerCityPresentation` publishes production, support, mood and pollution notices. The empty desktop drawing/sound/movie callbacks do not discard those notices. Broader media presentation remains M5. |
| Spaceships and endings | A null graphical ship factory selects `SpaceshipPresentationOperation`'s actual `SpaceshipStatusOperation` text fallback, including retained launch decisions. It does not skip spaceship reporting. Native ship/outcome receipts separately cover reports, continuation, Hall and cleanup. |
| Advisor information | `advisor.prepare` performs explicit preparation and publishes observer-filtered reports; Lua and capability reads expose the retained values. The general desktop view does **not** yet display all nine prepared advisor models: the descriptor command alone is not a graphical report. Full advisor/report presentation is explicitly M5; existing city, diplomacy, science-goal, score/history/Hall and spaceship callers retain their current semantic interactions. No full P07 UI qualification is claimed. |
| Scenario loading and replay | `LoadedGame` has F06/S02 loading hooks and scenario text/media selection, but this does not establish complete scenario support. The desktop capsule explicitly rejects scenario status/events and alternative selection because those resources are not captured. Ordinary generated/loaded/setup/replacement player replay satisfies the current M4 profiles. Complete scenario resource loading/capture, scenario authority and durable script continuation follow the explicit M5 scope. C06 wonder eligibility now reads the mapped S01 flags; that repair does not qualify the full scenario profile. |

This closes the remaining **scope reconciliation**, not M5 implementation or
original-game conformance. No additional M4 caller dependency was identified in
these paths. The final contract implementations and desktop closeout evidence are recorded below.

## Resolved contracts and retained limits

1. **Fresh research target — implemented:**
   [F05 §5](algorithms/F05-game-setup-and-starting-positions.md#5-new-game-reset-and-initialization-order)
   now requires Absent (`−1`) for all slots 0…7 before any V01 creation and
   starting compensation. `NewGameInitialization.Reset` implements this value.
   Cases check all slots before child creation and actual V03/A08 compensation
   with an ordinary nonzero advance, advance zero, and no eligible advance.
2. **Foreign Minister admission — implemented:** the previously deferred P07
   mapping is [live ShowHumanStarts](algorithms/P07-advisors-reports-and-history.md#foreign-minister-human-contact-admission).
   `DiplomaticReports` applies both Human bits, the nonzero/Chieftain alternative,
   directed Contact and captured all-contacts gates before any appraisal. Tests
   import/export full signed F06 words (0, 1, −1, 256), reject remembered-preference
   and ChatFromStart substitutions, and check local/hotseat/network admission
   without executing network appraisal. Local preparation tests disclosure,
   dead-slot exclusion and immutable prepared facts. The C06 mapping is also
   implemented below. W02 independent original-target reconciliation remains
   an evidence gap, not proof of a bad cleanroom implementation.
3. **Later milestone limits:** the caller review above records the full advisor
   UI and scenario-resource/replay work under the plan's existing M5 scope.
   These features remain unimplemented or unqualified; they are not newly
   discovered contract questions or hidden M4 acceptance claims.

## Earlier native acceptance receipts

All runs below used the unchanged compiled inputs at `78a1417`. Their identities
were checked against the sources, invoked artifacts and reporting tools at that revision.
The three automation input receipts each bind 823 compiled inputs.

| Receipt under `build/test-results/` | Observed result | SHA-256 |
| --- | --- | --- |
| `m4-audit-policy-desktop.json` | 12 production-policy, pause and replacement checks | `36bd39238aed59e11bcf43ee7f1a110a4214652b9e5c92962e59284a51d0c72b` |
| `m4-audit-observations-desktop.json` | 5 player-observation checks | `5b29ca65d0d05ccf38bd982c62f1c83419e96ef13bab47c93e8123734dd43baa` |
| `m4-audit-dialogs-desktop.json` | 8 dialog/wait/text/default/cancellation checks | `9d5907f0eea1f93ae734b0f0bab020d25af8c792a4af56c8f180e353cc8ab2f2` |
| `m4-audit-complete-flat.json` | 478 native checks; 470 complete human/AI rounds to AD 2020 retirement; isolated replay | `12ab27f1d677a4efb74ade798bc313b54fdbe02f9d7921d8e93c5e2e57c0f3c4` |
| `m4-audit-complete-flat-check.json` | Ending/report order, Hall, clean exit, replay and all 471 settled saves verified | `9785a0df2e2d940495db086ba0b59776ef4d2227ae68f182cdeaceaeb5a0a048` |

The completed run records the power history, score, rating, Hall and Keep-playing
choice, and exits cleanly. Its isolated script-free replay produces the same final
classic save (`fe61951c7a88a6aaa43ccc123b0309fc385aecf1651c3ae826382fffe2496ec7`).
The CLI verifies every settled save with its declared available structural checks.
This refresh covers the current ending-cleanup implementation; it remains a
passive-human, no-barbarian retirement game and does not prove other AI strategies
or original-game equivalence. The final refresh below supersedes this run for the current implementation.

## C06 scenario wonder contract resolution

The user's 2026-11-26 behavioral clarification resolves the missing mapping:
`NoNewWonders` means S01 `WonderObjectives` (`0x0004`), and `AllowManhattan`
means `HistoricalAi` (`0x8000`). These are existing F06 scenario flags, not
additional settings. The clarification is now in C06's wonder-availability
contract. No reconstruction source was opened or used as an implementation or
test input; these tests assert the supplied contract, not independent observations.

`BuildingAvailability` reads the live settings when active Scenario status is set
and the separate RevealMap value is zero. ObjectiveVictory is not required;
WholeMapReveal does not bypass the restriction. HistoricalAi exempts only
Manhattan, which still needs an Unbuilt location and a known prerequisite.
The separate restriction record and its Core/Session/content plumbing have been
removed. Player choices, AI production and transferred-city repair all use the
same live state, including imported flags and changes after graph construction.

The expanded building-eligibility case decodes and round-trips eight actual
100-byte F06 parameter blocks, then checks reveal values, ScenarioExport alone,
prerequisites and built/destroyed Manhattan. The session production case checks
both observer choices and the actual dialog after changing live flags. The full
gameplay capture case repairs a prohibited wonder using the actual scenario flag.
This closes the C06 mapping gap. F05 and P07 have since received the contract
clarifications and implementations recorded above. Full scenario resources/replay remain M5.

Validation: all 2,079 foundation groups pass in
`build/test-results/m4-wonder-flags-native-final.json` (SHA-256
`554aecf30f59f042190b1793ac8634fa6f6113683cb02dd034027d4234e7b8e8`),
with all 1,032 compiled inputs verified against current sources. The native suite
passes 2,114 tests with its two existing platform/audio skips. Root and optional
desktop automation Release builds have no warnings or errors; both solutions'
formatting verification passes. This increment changes gameplay eligibility and
its regression cases, not Lua bindings, desktop UI or browser qualification.


## F05/P07 implementation and regression validation

The clarified contracts are implemented as described above. Correcting F05 changes
starting advances and downstream random choices. This exposed two assumptions in
authored outcome inputs: custom Armor lacked the technology prerequisite read by
W06 hut rewards, and the AI defeat encounter declared war without an explicit
hostile attitude toward its human target. The fixtures now supply those valid
rule/state inputs; the defeat input policy declines emissaries. No AI orders,
combat result or pending outcome is supplied, and no gameplay policy was changed
to satisfy these cases.

Validation: root and optional desktop builds pass with zero warnings/errors;
format and verify-no-changes pass for both solutions. All 2,082 foundation groups
pass in `build/test-results/m4-final-contracts-native.json` (1,033 verified compiled
inputs; SHA-256 `433b057b9660db6f0475ac3ed2aa580141c44deacfa99e6658b5748f0c116deb`).
Native xUnit passes 2,117 tests with two existing platform/audio skips. Coverage
validation accounts for all 2,082 groups in 244 families; its three validator
tests pass. These are specification/regression checks, not original-game evidence.


The revised defended AI encounter also passes all six native input checks and
isolated exact-save replay in `m4-final-defeat-desktop.json` (824 compiled inputs;
SHA-256 `aad45eba1b8c55c9787154778e8b9da150e79cb231f13ffbdfe9850f84a931ac`).
The receipt's compiled identity, selected inputs, invoked artifacts and reporting
sources were verified. The ordinary AI completes the last-city defeat in one
round; ending reports retain their required order and the desktop closes cleanly.


## Desktop M4 closeout — 2026-11-26

The five implementation groups, G01/G04–G12 concrete-case requirements and initial
Lua desktop slice meet the plan's desktop exit gates. F04, F05, P07 and C06's
recorded contract questions are resolved. The final F05/P07 implementation is
`7c8223a`, following the specification review commit `a37c0f8` and C06's `2f72aa8`.
The foundation receipt above re-runs all registered cases against that final code.

The fresh flat generated game uses actual F05/W02 setup and the complete local
human/AI scheduler. It completes 470 rounds through AD 2020 scheduled retirement,
shows Power history, score, rating and Hall in order, declines Keep playing and
closes cleanly. Its isolated script-free replay reproduces the final save exactly.
The checker verifies every one of the 471 settled saves with the CLI's available
structural checks, plus compiled identity, inputs/artifacts, ending order and replay.

| Final receipt under `build/test-results/` | Result | SHA-256 |
| --- | --- | --- |
| `m4-final-complete-flat.json` | 478 native checks; 470 complete rounds; 824 compiled inputs; exact replay | `604f5335a84bb622c863f8373163ce76682fbfa58c1075d9202210466d343724` |
| `m4-final-complete-flat-check.json` | All 471 saves, ending, Hall, clean exit and replay verified | `191d8f111795b4e67f4a89778f366f3929929b3b322d38176852e3ad95d7cd92` |

Final and replayed save SHA-256:
`2810ad571f18480bf31b2319cb4b57e57b68e9c761fab66feca3dbeb41830f2e`.

This closes **desktop M4**, not whole-game original equivalence or every strategy.
The full run uses a passive human policy with barbarians disabled; controlled
mechanic/AI cases and loaded outcomes supply the separately stated variants.
W02's independent original-target reconciliation remains an explicit evidence
gap under the exit gate's reporting rule. Browser/WASM and cross-platform
qualification remain user-deferred. Full advisor/media UI, scenario resources
and replay, scenario-authority Lua, durable task restoration and hotseat remain
M5; original-peer desktop networking remains M6. Existing M2 deferrals are unchanged.
