# Desktop M5 acceptance audit

**Desktop M5 complete with explicit deferrals, reviewed 2026-12-12.** Linux desktop
qualification covers G13–G15, G19–G22 and M5-R01–R04. The user deferred
[password-protected classic HOT interchange](#protected-interchange-handoff)
with the original game. Native hotseat authentication and save/resume passed,
as did two-way password-free HOT interchange. Browser delivery and
additional-platform qualification remain deferred.

## Completion matrix

The [plan](implementation-plan.md#m5--complete-scenarios-editors-ui-and-hotseat)
and [X02 cases and variants](algorithms/X02-whole-game-conformance.md#required-interoperability-variants)
define acceptance. The [inventory](m5-desktop.md#acceptance-inventory) records implementation
history. Complete refers to the stated desktop contract and the listed variants. The [initial index](validation/m5-desktop-review-2026-12-11.json) and
[corrective index](validation/m5-desktop-corrections-2026-12-12.json) pin successive runs. Only the named
original observations below are independent of this implementation.

| Criterion | Status | Evidence | Disposition and limits |
| --- | --- | --- | --- |
| Save and package review findings | Complete | [Shared storage, fault injection and editor recovery](m5-desktop.md#desktop-save-and-package-recovery) | [Shared bundled storage](m5-desktop.md#desktop-corrective-review) joins generated and stored scenario checks. |
| G13 scenario setup and execution | Complete | [Package entry](m5-desktop.md#desktop-package-startup-without-classic-files), [original event exchange](m5-desktop.md#original-event-execution-and-consumption-interchange), NativeScenarioBinding and S02 callers | [All nine triggers, missing briefing, interruption and reexport](m5-desktop.md#trigger-and-map-dispatch-review). R04 covers extension scheduling separately. |
| G14 editor operations | Complete | [Restored authoring, rules, events, media and variables](m5-desktop.md#reauthoring-standalone-packages-and-restored-games), [autosave export](m5-desktop.md#desktop-corrective-review), [pixel acceptance](m5-desktop.md#desktop-pixel-acceptance) and [world controls](m5-desktop.md#classic-world-editor-menu-routes) | [Live variable export](m5-desktop.md#scenario-values-and-console-privacy) uses the scenario port. [Mode, marker bounds and retained effects](m5-desktop.md#editor-cancellation-seat-subscriptions-and-media) passed for single player. [Local menus and joining](m5-desktop.md#local-game-menus-and-joining-a-running-game) covers the conditional toggle. [No positive original grant](m5-desktop.md#original-menu-observation) has been identified. |
| G14 original interchange | Complete | Original [map](m5-desktop.md#original-map-editor-interchange), [scenario](m5-desktop.md#original-scenario-and-returned-save-interchange), [assets](m5-desktop.md#original-asset-interchange-and-capture-key) and [rules](m5-desktop.md#original-rule-editor-interchange) | [Legacy import with stale adjacent files and flat map](m5-desktop.md#legacy-save-and-flat-map-exchanges) passed semantic checks. Retain the original metadata differences. [Scenario options and event consumption](m5-desktop.md#original-event-execution-and-consumption-interchange) survived the measured exchanges. The original numeric control discrepancy is excluded from the passing rule profile. Two-way password-free HOT passed. Preserve recorded installation qualifications. |
| Protected classic HOT interchange | Explicitly deferred | [Original restart controls](m5-desktop.md#protected-hot-restart-controls) | The original rejected its own saves. [Requalification steps](#protected-interchange-handoff) remain documented. |
| G15 N04 hotseat | Complete | [Two handoffs and cancellation](m5-desktop.md#private-handoffs-and-city-invalidation), [shutdown](m5-desktop.md#desktop-regression-audit), [joint tasks](m5-desktop.md#joint-hotseat-playerscenario-graphical-qualification), [timer](m5-desktop.md#desktop-enabled-timer-hotseat-replay) | [Local menus and joining](m5-desktop.md#local-game-menus-and-joining-a-running-game) covers §6, host timer changes, roster retention and authenticated return. Original HOT exchange is assessed separately. |
| G19 input, map and both menu paths | Complete | [Native actions](m5-desktop.md#native-desktop-menu-actions), [classic routes](m5-desktop.md#classic-menu-resource-integration), [connected terrain](m5-desktop.md#connected-terrain-desktop-integration) | [Selection, cancellation and movement](m5-desktop.md#trigger-and-map-dispatch-review), queued callbacks and busy gates passed. [Find City](m5-desktop.md#global-rules-and-city-navigation) passed for ordinary map cities. [Local menus and joining](m5-desktop.md#local-game-menus-and-joining-a-running-game) covers special inspection, objective values and P05 option drafts. [Focus, view and arrange](m5-desktop.md#desktop-forms-contextual-help-and-map-focus) and [restored directional input](m5-desktop.md#desktop-corrective-review) passed. |
| G20 cities and reports | Complete | [Post-replay audit](m5-desktop.md#post-replay-desktop-integration-audit), DesktopAdvisorChecks, [spaceship](m5-desktop.md#native-spaceship-report-to-launch-flow) | [Open-city transfer, deletion and worker changes](m5-desktop.md#private-handoffs-and-city-invalidation) passed. [Local contact, ranks and layout checks](m5-desktop.md#desktop-regression-audit) passed. [Enter closes city](m5-desktop.md#desktop-corrective-review) passed in both modes. P07 network packets belong to M6. |
| G21 encyclopedia, council and throne | Complete | [Category navigation](m5-desktop.md#classic-report-and-civilopedia-menu-routes), [council](m5-desktop.md#council-command-and-native-authored-interaction), [throne](m5-desktop.md#private-desktop-throne-viewing), [integrated checks](m5-desktop.md#desktop-regression-audit) | Semantic desktop coverage. Movie outcomes are assessed under G22. |
| G22 media | Complete | [Music](m5-desktop.md#automatic-desktop-gameplay-music), [wonder](m5-desktop.md#automatic-desktop-wonder-completion), [herald](m5-desktop.md#automatic-desktop-diplomatic-heralds), [launch](m5-desktop.md#automatic-desktop-spaceship-launch-media) | [Video-enabled responses, fallback, late frames and expiry](m5-desktop.md#editor-cancellation-seat-subscriptions-and-media) passed. Physical A/V remains unqualified. |
| Standalone content and classic equivalents | Complete | [Bundled English](m5-desktop.md#bundled-standalone-english-desktop), [stock provenance](m5-desktop.md#approved-stock-rules-and-city-names) | [Global help](m5-desktop.md#global-rules-and-city-navigation) passed. [Forms and help](m5-desktop.md#desktop-forms-contextual-help-and-map-focus), [locale, naming and conversion tests](m5-desktop.md#desktop-scheduling-and-content-audit) and the [consumer review](m5-desktop.md#desktop-regression-audit) cover the registered runtime families. Unclassified loose files remain explicit. |
| Scenario authority and private branch | Complete | [Edited task](m5-desktop.md#edited-package-task-continuation-and-replay), [combined rules](m5-desktop.md#combined-hotseat-rules-through-desktop-cold-loads) | [Scheduling audit](m5-desktop.md#desktop-scheduling-and-content-audit) covers denial, forged and stale IDs, operation failure and separate editor authority. |
| Player scripts, console and durable tasks | Complete | [Joint replay](m5-desktop.md#joint-player-and-scenario-operation-replay), [timed continuation](m5-desktop.md#timed-lua-producer-and-countdown-report-retention) | [Console history and completion](m5-desktop.md#scenario-values-and-console-privacy) passed. [Global turn wait](m5-desktop.md#private-choice-and-next-turn-continuation) passed. [Player subscription isolation](m5-desktop.md#editor-cancellation-seat-subscriptions-and-media) passed. [Scheduling audit](m5-desktop.md#desktop-scheduling-and-content-audit) covers altered scripts, missing metadata, recovery and cursors. Replay is qualified at the documented roots. |
| M5-R01 binding | Complete | [Offline authoring](m5-desktop.md#desktop-package-authoring-and-archive-startup), [world overlay](m5-desktop.md#reauthoring-standalone-packages-and-restored-games), [edited task](m5-desktop.md#edited-package-task-continuation-and-replay) and [live defaults](m5-desktop.md#scenario-values-and-console-privacy) | Reopening requires new consent. Source-free restoration uses the saved archive. Event callbacks are tracked under R04. |
| M5-R02 requirements | Complete | [Inventory](m5-desktop.md#acceptance-inventory) covers worker replacement, AI, capture, direct and queued checks | [Paid revolt and trusted editor copy](m5-desktop.md#scenario-requirement-and-modifier-review) preserve the distinction between new-owner production gates and direct edits. |
| M5-R03 modifiers | Complete | [Nine operands](m5-desktop.md#scenario-technology-modifier-site-qualification), [mood](m5-desktop.md#scenario-mood-stage-integration) | [Radio grant, signed wrap and failure prefixes](m5-desktop.md#scenario-requirement-and-modifier-review). Phase withdrawal revokes the effect without removing knowledge. |
| M5-R04 effects and combined rule gate | Complete | [Combined cold loads](m5-desktop.md#combined-hotseat-rules-through-desktop-cold-loads) and [operation replay](m5-desktop.md#native-hotseat-operation-replay) | [Next-turn resume](m5-desktop.md#private-choice-and-next-turn-continuation) passed. [Scheduling audit](m5-desktop.md#desktop-scheduling-and-content-audit) covers V03, interruption, failure after effects and shared Lua checks. API 1 exposes settled Turn, with nested dispatch owned by S02. |
| Qualitative desktop review | Complete | [Bundled desktop play review](m5-desktop.md#bundled-desktop-play-review) | Control-driven Linux review at 1100 × 900. Physical playback is a separate qualification. |
| Browser delivery and additional platforms | Explicitly deferred | [Plan](implementation-plan.md) | Shared interpreter maintenance remains applicable. M6 peer qualification is outside desktop M5. |

## Regression evidence

Linux desktop runs used the pinned .NET 11 SDK and isolated Xwayland displays.
The [corrective index](validation/m5-desktop-corrections-2026-12-12.json) records
raw local report hashes and build identities. See the [four corrections](m5-desktop.md#desktop-corrective-review)
for the exercised controls, option semantics and package contents. The following are cleanroom regressions. Their
selected classic text inputs do not turn them into independent observations.

| Desktop baseline | Fresh verification | Limit |
| --- | --- | --- |
| M4 | `m5-revised-recheck/m4.json` passed 11 checks on a flat world. Founded a city, prepared city information, completed four human/AI rounds, saved, closed and replayed to identical classic bytes. | The previous 470-round retirement run retains its historical build identity. |
| M4a | `m5-revised-recheck/m4a.json` passed 12 checks on a cylindrical world. Lua requirement denial, accepted work, four rounds and queued fortress completion led to a rule save with byte-identical replay. | The earlier workload budget measurements remain scoped to their host. |
| M4a with N04 | `m5-revised-recheck/hookseat.json` passed nine checks. Rule autosave required content and seed, then recovered captured rules. A mismatched bundle preserved the current owner. Full native resume and handoff needed neither content nor seed. | Two local players. |
| Local presentation | `m5-verified` passed 4,747 editor and 1,451 advisor checks with the council video fixture. | Selected desktop workflows on Linux, including source removal and stale inputs. |

The 11 December `m5-post-forms` run shared storage only for generated
and stored scenario profiles. Its bundled 126/67 results used separate
directories. The 12 December `m5-verified` run shared one directory per
profile across both modes. Generated and stored entry/resume passed 34/40
and 46/52 checks, including legacy names and failed publication. Bundled
entry/resume/autosave passed 153/106/44, including real rotation, opposite-mode
byte comparisons, cold loads and subsequent saves. Six separate world-package
processes passed 97 checks across authoring, manual and automatic restoration,
reexport and continued play.

Release builds passed for the root, App, Automation and Desktop.Automation
solutions. With Linux video enabled, 3,475 native tests passed and two skipped.
The isolated audio run passed both checks. Windows delete-sharing behavior
remains outside this qualification. After the replay documentation changed
a build input, all four solutions were rebuilt. The archive and storage
rerun passed 68 checks with the Windows case skipped. The indexed desktop
runs use the rebuilt identities. All 119 Python tests passed. The graph
check covered 44 projects, the coverage inventory 451 families and 3,323
shared groups, and schema validation 27 schemas, nine complete examples and
two expected rejections. Conformance metadata, asset and gameplay data
checks passed. These checks establish data and boundary consistency only.

Formatting verification passed on the intended C# changes across all four
solutions, excluding pre-existing unrelated edits. The final shared automation
run passed 82 native tests, 82 browser cases, stack and effect comparison and
the desktop worker checks. These runs maintain the shared interpreter. They
do not qualify browser product delivery.

## Protected interchange handoff

The user deferred this comparison on 2026-12-11. The original program
rejected its own unchanged protected saves under Wine in [two fresh
controls](m5-desktop.md#protected-hot-restart-controls), including a world
generated entirely in the original program. Visible input matched in both runs.
The desktop authenticated both files and reopened its own resave. The outstanding evidence is a successful
original restart and subsequent comparison in a working environment.

To revisit the deferral, use an original installation that can set a synthetic
password, write a HOT and accept it after restarting the original program.
First demonstrate that unchanged-file control. Then open the same file in the
desktop, authenticate, save and reopen the result in a fresh original process.
Compare turn, actor, roster, F06 transformations, authentication and subsequent
play. The [exchange record](validation/m5-hotseat-interchange-2026-12-11.json)
preserves the failed control and successful unprotected transitions. Matching
encoded fields alone cannot establish an accepted restart. No user password,
program binary or original installation files need to be added to the repository.

The separate S03 host allowance is an external input in the specification.
Both conditional outcomes have desktop coverage. The disabled original menu
does not establish an enabling gesture. If a positive original path is found,
record its preconditions before exposing it to players.

## Qualification limits

The matrix uses integrated cases for the required outcomes. It does not
multiply every mission, media asset or turn notice by every player count.
For example, incitement and barbarian ransom have graphical single-player
tests. Separate hotseat checks exercise recipient routing, deadlines and
concealment. They are not observations of those two specific hotseat prompts.
No universal pending-operation save, arbitrary producer replay, original
artwork or physical playback claim follows from this audit. The historical
[M4](m4-acceptance.md) and [M4a](m4a-acceptance.md) scope limits still apply.
