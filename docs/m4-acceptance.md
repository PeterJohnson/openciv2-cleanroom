# M4 desktop acceptance audit

M4 is **not yet closed**. This audit follows the complete desktop objective in
[the implementation plan](implementation-plan.md#m4--complete-single-player-mechanics-and-ai).
Browser delivery and cross-platform qualification remain deferred. The
[work record](m4-desktop.md) retains individual implementation increments and
historical receipts; an old paragraph saying a later-implemented join is missing
is not a current task by itself.

The initial source inventory was inspected at `78a1417`; the G05–G07 review below
uses `6225eef` and its 2,079-group foundation report. A passing case proves its stated
boundary, not every condition of its owning specification. Native runs are
listed separately from shared service/session cases. None of these results is
an independent original-game observation.

## Required implementation groups

| Plan requirement | Actual composition inspected | Evidence and remaining qualification |
| --- | --- | --- |
| 1. F05 setup, W02 generation, V01 placement/compensation | `SinglePlayerGame.StartGenerated`/`StartNew`, `GeneratedInitialization`, `WorldEntry`, `StartingSiteSearch`; desktop `GeneratedGameOptions` and `GeneratedGameSetup` | Presets, size/retry boundaries, custom parameters, both topologies, retained maps, acceleration and fresh-world isolation have shared cases and native setup runs. The fresh research-target reset is still an unresolved contract question; see below. W02's original-target evidence gap remains explicit. |
| 2. City/civilization/global economy and F04 | `SinglePlayerSession` constructs `SinglePlayerGameplay`, `SinglePlayerCityTurns`, `SinglePlayerCivilizationTurns` and `GlobalTurn`; `SinglePlayerRoundHost` schedules them | Actual city passes include both recalculations, food/support, production, research, mood, upkeep and pollution. Shared cases cover private decisions, removed cities, scan order and failures. Complete native retirement runs exercise the joined human/AI scheduler. Full-turn observation closure still needs the explicit review below. |
| 3. Movement, combat, capture, lifecycle, diplomacy, missions and world mechanics | `SinglePlayerGameplay` constructs shared research/diplomacy/lifecycle/combat/mission/movement services; `SinglePlayerUnitExecution` adds actual orders, work, huts, barbarians and tactical callers | The G05–G10 rows identify real integration cases. Recent full-owner/native cases add conquest, AI defeat and both nuclear delivery routes. Do not interpret those encounters as complete from-start war games or qualification of all event/failure combinations. |
| 4. Classic A01–A08 policies and advice | Actual `UnitTactics`, `AutomatedOrders`, `AiUnitPasses`, city production and government/research/diplomacy policies are constructed on the shared graph | Controlled policy cases retain scan/tie/random laws and state changes; generated rounds and full games use those policies. `C06.session-advice-automation` covers actual production advice and human automation admission. The broad policy/retained-state closure audit remains open; successful long runs alone cannot close it. |
| 5. Spaceship, score, victory, retirement, history and Hall | `SinglePlayerSession`, `SinglePlayerTurnEntryOperation`, player movement outcome tails, `PendingOutcomeOperation` and actual report/Hall services | Generated retirement, human/rival spaceship arrival, Continue/End, conquest and unconditional AI defeat have concrete full-owner cases and native receipts. Custom flight timing and Hall failure have shared owner cases. The recorded distinction between complete new games and loaded near-outcome encounters remains. |

## Required G01/G04–G12 cases

The identifiers in this table need not begin with `G`: the foundation registry
also names cases by the owning specification. Absence of a `G08.*` test name does
not establish absence of an economy integration case.

| Family and required joins | Concrete inspected cases | Review disposition and scope |
| --- | --- | --- |
| G01: setup → generation/path/regions → starts; second game | [WorldSetupCases](../tests/OpenCiv2.FoundationCases/WorldSetupCases.cs), [WorldEntryCases](../tests/OpenCiv2.FoundationCases/WorldEntryCases.cs), [GeneratedInitializationCases](../tests/OpenCiv2.FoundationCases/GeneratedInitializationCases.cs), [PremadeOwnerCases](../tests/OpenCiv2.FoundationCases/PremadeOwnerCases.cs); native random/custom/premade setup/replay | The reviewed setup matrix is detailed below. Remaining contract/evidence items are the F05 reset resolution and W02 independent evidence gap. |
| G04: entire human/AI turn, city passes, diplomacy/census and movement | [SinglePlayerRoundCases](../tests/OpenCiv2.FoundationCases/SinglePlayerRoundCases.cs), [SinglePlayerCityTurnCases](../tests/OpenCiv2.FoundationCases/SinglePlayerCityTurnCases.cs), [SinglePlayerCivilizationTurnCases](../tests/OpenCiv2.FoundationCases/SinglePlayerCivilizationTurnCases.cs), [GeneratedPlayCases](../tests/OpenCiv2.FoundationCases/GeneratedPlayCases.cs) | Complete-game saves and input/RNG audits are supplemented by per-command path/production, phase, token and RNG comparisons on both topologies. Reconcile the remaining retained workspaces with their consumers; they are not advertised as a restorable full-engine checkpoint. |
| G05: movement/goto/orders/transport/air with visibility/contact | [SinglePlayerUnitExecutionCases](../tests/OpenCiv2.FoundationCases/SinglePlayerUnitExecutionCases.cs), [SinglePlayerMovementCases](../tests/OpenCiv2.FoundationCases/SinglePlayerMovementCases.cs), [SessionAirTransportCases](../tests/OpenCiv2.FoundationCases/SessionAirTransportCases.cs) | Desktop integration-case requirement satisfied by the G05 review below: real movement/order/transport/air joins plus controlled cost, visibility, cancellation and failure cases. Native land movement is supplementary evidence. |
| G06: combat → capture → elimination/civil war, events and treaties | [SinglePlayerCombatCases](../tests/OpenCiv2.FoundationCases/SinglePlayerCombatCases.cs), [CivilWarCases](../tests/OpenCiv2.FoundationCases/CivilWarCases.cs), [SinglePlayerConquestCases](../tests/OpenCiv2.FoundationCases/SinglePlayerConquestCases.cs), [SinglePlayerDefeatCases](../tests/OpenCiv2.FoundationCases/SinglePlayerDefeatCases.cs) | Desktop integration-case requirement satisfied by the G06 review below, including Palace/partisan/civil-war/custom/failure cases. Full-owner/native conquest and defeat add outcome integration. Remote execution remains a later network requirement. |
| G07: delivery or meltdown → blast → deletion/population/pollution | [NuclearCases](../tests/OpenCiv2.FoundationCases/NuclearCases.cs), [SinglePlayerCombatCases](../tests/OpenCiv2.FoundationCases/SinglePlayerCombatCases.cs), [SinglePlayerNuclearCases](../tests/OpenCiv2.FoundationCases/SinglePlayerNuclearCases.cs) | Desktop integration-case requirement satisfied by the G07 review below: actual weapon and meltdown callers, controlled damage/ordering and failure cases, plus the native SDI/blast delivery matrix. |
| G08: city economy/production/trade/research with government and city commands | [SinglePlayerCityTurnCases](../tests/OpenCiv2.FoundationCases/SinglePlayerCityTurnCases.cs), [SessionProductionCases](../tests/OpenCiv2.FoundationCases/SessionProductionCases.cs), [SessionCityManagementCases](../tests/OpenCiv2.FoundationCases/SessionCityManagementCases.cs), [CaravanTradeCases](../tests/OpenCiv2.FoundationCases/CaravanTradeCases.cs) | Actual food/support, production, research, advice, purchase/sale and caravan route/payment children are exercised. Review the full mood/rounding/overflow/expiry/partial-completion matrix against the owning cases; scenario wonder-option mapping remains unresolved. |
| G09: diplomacy/missions with appraisal, grants, visibility, capture and events | [SinglePlayerDiplomacyCases](../tests/OpenCiv2.FoundationCases/SinglePlayerDiplomacyCases.cs), [SinglePlayerMissionCases](../tests/OpenCiv2.FoundationCases/SinglePlayerMissionCases.cs), [SinglePlayerMovementCases](../tests/OpenCiv2.FoundationCases/SinglePlayerMovementCases.cs) | Actual private exchanges, audience permission, recursive grants, bribery/incitement and required failure prefixes have shared joins. Native combat encounters include retained diplomacy, but do not establish every negotiation/mission/UI combination. |
| G10: work/warming/huts/raids with orders, AI and turn sequencing | [SinglePlayerSessionOrderCases](../tests/OpenCiv2.FoundationCases/SinglePlayerSessionOrderCases.cs), [SinglePlayerUnitExecutionCases](../tests/OpenCiv2.FoundationCases/SinglePlayerUnitExecutionCases.cs), [GlobalTurnCases](../tests/OpenCiv2.FoundationCases/GlobalTurnCases.cs), [BarbarianSpawningCases](../tests/OpenCiv2.FoundationCases/BarbarianSpawningCases.cs) | Actual terrain work, hut append, ransom/lifecycle and global spawning/failure cases exist. The passive complete native game disables barbarians and cannot qualify raids by itself. |
| G11: assessment/orchestration through actual policies and children | [UnitTacticsCases](../tests/OpenCiv2.FoundationCases/UnitTacticsCases.cs), [AiUnitPassCases](../tests/OpenCiv2.FoundationCases/AiUnitPassCases.cs), [GeneratedPlayCases](../tests/OpenCiv2.FoundationCases/GeneratedPlayCases.cs) | Ground/naval/air/special-unit branches, changed targets and failures have controlled integrations; full games use actual AI. Enumerate coverage of required government/difficulty/role, tie and scratch-retention variants before closing this family. |
| G12: spaceship/outcomes → reports/Hall/save/later state | [SinglePlayerSpaceshipCases](../tests/OpenCiv2.FoundationCases/SinglePlayerSpaceshipCases.cs), [SinglePlayerConquestCases](../tests/OpenCiv2.FoundationCases/SinglePlayerConquestCases.cs), [SinglePlayerDefeatCases](../tests/OpenCiv2.FoundationCases/SinglePlayerDefeatCases.cs), complete retirement runs | Loaded cases cover both continuation choices and failure handling; complete from-start retirement is separately qualified. Keep supported outcomes and full-game scope explicit. |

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

These cases establish concrete G01 integration coverage. They do not resolve
F05's research-reset ambiguity or supply independent original-game W02 evidence.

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
`build/test-results/m4-retained-native.json`; its 1,032 compiled inputs still match
the reviewed sources. The audit receipt `build/test-results/m4-integration-audit.json`
records the method → registered-case → file mapping and the foundation report hash.
The audit receipt's SHA-256 is
`c89a0b359697d3a3e4ece594bae6e9fac50abe0ab4ed0357b01d8f87cfcd03df`.
This receipt is an index into inspected passing tests, not an additional test run.
Original-peer/network branches remain M6 work; browser and cross-platform
qualification remain deferred. No new unresolved gameplay contract was found in
these three family reviews.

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
| Script-free gameplay replay and identities | `LocalReplay`, full-owner replay cases and desktop generated/loaded/setup capsules, actual isolated native replay | Implemented for the declared profiles. Scenario-resource capture and successful replacement-owner recording remain unsupported in the desktop capsule. They are not hidden by owner-only replay tests. |
| Explicit task version/script identity; no VM state in classic files; optional private RNG | [automation contract](automation.md) and [replay format](replay-format.md); API/script identities are bound, Lua randomness is unavailable | Durable task restoration is explicitly M5. No script-private RNG is currently provided. |

Browser delivery/WASM qualification stays deferred by the user. Existing shared
browser maintenance results are retained without treating them as desktop or
full-platform qualification. Scenario-authority Lua and durable continuation stay
in the plan's M5 scope.

## Remaining decisions and evidence

1. **Fresh research target:** `NewGameInitialization.Reset` writes `Researching=0`.
   F05 §5 says “clear current research”; F02 identifies −1 as absent, and V03 can
   complete an existing nonnegative target. The repo still lacks an explicit
   resolution, so starting compensation can grant advance 0. A clarification
   request is pending; do not silently change either interpretation.
2. **Other recorded contracts:** P07's unnamed multiplayer Foreign Minister
   setting is explicitly deferred by the user. Scenario `NoNewWonders` and
   `AllowManhattan` still lack a declared S01/F06 mapping. W02 independent
   original-target reconciliation remains an evidence gap, not proof of a bad
   cleanroom implementation.
3. **Full-turn closure:** classic saves plus replay audits cover external saved
   state, input results, phases and RNG positions. The replay contract explicitly
   excludes some hidden workspaces/report bodies. Identify relevant retained
   fields and their later consumers before claiming the complete observation
   scope required by G04/G11; add only missing meaningful observations.
   The generated command replay now compares `GenerationPathWorkspace`'s
   goal/cost cache and selection inputs, `ProductionWorkspace`'s saved
   category/stock and wonder notices, cached unit totals, outcome/phase state,
   token counters and both RNG states at every command boundary, alongside
   classic bytes. It runs both topologies and real production choices with
   accumulated stock; a stopped failure-prefix check uses the same projection.
   This closes the identified path/production observation omission. The remaining
   retained-state review must reconcile other workspaces with their real consumers
   and existing owner cases. The observer-filtered `SinglePlayerSnapshot` and this
   deliberately selected test projection are not full-engine checkpoints.
4. **Matrix closeout:** G01 and the desktop G05–G07 case reviews are recorded
   above. Complete the remaining G04/G08–G12 dispositions in the table.
   Existing custom-rule/failure cases must be assessed for the required join;
   aggregate test counts or a successful ordinary run are not substitutes.
5. **Desktop coverage:** reconcile remaining setup/presentation controls and
   scenario/replacement replay limitations with the owning milestone requirements.
   New-scenario setup, broader UI and scenario authority are named M5 work, but
   any missing information/decision required by an M4 caller still belongs here.
   Do not silently remove such a dependency from M4.

## Current native acceptance receipts

All runs below used the unchanged compiled inputs at `78a1417`. Their identities
were checked against current sources, invoked artifacts and reporting tools.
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
or original-game equivalence. M4 remains active with the specific work above.
