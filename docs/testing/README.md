# Tests and evidence

Run from the repository root after the [build prerequisites](../BUILDING.md).
Shared behavior lives in `tests/OpenCiv2.FoundationCases`, executed by native xUnit
and the browser host. Native I/O/API boundary tests are in `OpenCiv2.Base.Tests`.
Optional Lua/SQLite and the X02 adapter have separate test hosts. See
[implementation coverage](coverage.md) for admitted APIs and exclusions.

For desktop artwork changes run the [M5b scenario and rendering checks](m5b-artwork.md).
For effects and Civilopedia run the [M5c desktop matrix](m5c-content.md) and [corrective cases](m5c-content.md#corrective-cases).
Keep generated scenario folders, settings and captures in separate destinations.

For desktop UI changes, follow the [M5a acceptance checks](../m5a-desktop.md#acceptance-checks)
alongside the M5 regressions below. Record visual review and hands-on play
separately from automated action and replay results. For M5a-05, use the
[dialog inventory](../m5a-dialogs.md) and [resource index](m5a-dialog-index.md).
Run `python3 -B tools/check_m5a_dialogs.py` to check case references, menu IDs,
message prefixes and the header inventory. Collect [desktop evidence](../m5a-dialogs.md#evidence-and-closure)
for the actual interactions separately. For M5a-06, use the
[command checklist](../m5a-commands.md) as the independent inventory for
[per-route tests](../m5a-commands.md#implementation-and-evidence). Include
every menu path and key binding even if the current UI lacks a handler.
Run those tests without the old toolbar and sidebar buttons. For M5a-07,
follow the [desktop play review](m5a-playability.md) for the six playthroughs,
focused interaction checks and comparisons with classic play.

`BundledContentCases` admits the shipped English catalogs through every registered
native reader, checks incomplete-content rejection, and generates/restores/replays
real stock-rule owners without original text access. `test_bundled_content.py`
checks staged schemas, hashes, provenance and direction/job labels.
`DesktopBundledContentChecks` exercises the actual empty-folder new-game wizard,
menus, founding, Civilopedia, council, credits and pending tax Save in single-player
and hotseat. A separate process reopens those files, rejects an incorrect hotseat
password, restores the exact choice/ownership, and compares completion and the
next turn with uninterrupted execution. `DesktopSinglePlayerFileChecks.NativeContent`
covers envelope corruption, output failures, no-op resaving, cancellation and
rejection of script-bearing owners before output. See the
[bundled profile](../content/bundled-classic.md) and [M5 evidence](../m5-desktop.md#bundled-standalone-english-desktop).

`MenuContentCases` verifies selected-locale native action trees, literal labels,
identity/action validation, bounded parsing and source-free owner restoration
without world/RNG mutation. `DesktopAdvisorChecks.Menus` opens actual nested menu
controls to found Rome and save/restore an owner; it also saves during a nested
rate choice and compares restored completion with uninterrupted execution. Checks
cover stale targets, duplicate clicks, live labels, disabled Save, invalid selected
content, detached controls and hotseat authentication/deadline/handoff barriers.
Use the [desktop M5 matrix](../m5-acceptance.md) for scope. To check native
forms and handoffs, run MapProbe with the same assets and output directory
for `--bundled-startup-checks`, `--bundled-resume-checks` and
`--bundled-autosave-checks` in separate processes, in order. Both modes use
the same storage directory. The last stage reloads each rotating autosave
and replaces its own loaded save while preserving the other mode's files.
Check the initial and restored roster, cancellation, stale callbacks, private
return and option persistence. The advisor probe exercises classic graphics
and map commands. The editor probe checks captured HELP topics inside a draft.
Use `python3 tools/inventory_classic_text.py DIRECTORY` to classify candidate
resource filenames separately from execution.
`ClassicMenuCases` separately covers P05's fixed MENU section/row/separator/ID
contract, F03 language and stream reuse, partial section failure and truncated
rows. `ClassicMenuResourceTests` verifies source deletion, absence and legacy
uncaptured-input behavior. `DesktopAdvisorChecks.ClassicMenus` exercises disabled
unsupported IDs, exact classic Tax/Save routing, the production desktop save codec
and loader, source-free menu restoration/resaving and identical nested rate
completion. This is a fresh owner in the same process, not a new cold-process claim.
The [local menu evidence](../m5-desktop.md#local-game-menus-and-joining-a-running-game)
and [map focus review](../m5-desktop.md#desktop-forms-contextual-help-and-map-focus)
cover the additional GAME and VIEW handlers. Chat remains disabled in local modes.

`DesktopClassicEditorMenuChecks` in `--editor-checks` connects captured classic
EDITOR IDs 802–809 to the actual technology, city graphics, cosmic, improvement,
terrain, tribe, unit and event panels. It prepares a scenario through the real
controls, checks each exact destination, and authors/exports an event from the
menu. Navigation preserves complete world and random state; duplicate/stale
clicks, active content holds and pending player replies cannot replace a dialog.
The supplemental general editor remains reachable for scenario preparation.
These are authored desktop integration regressions, not original-game evidence
or a new cold-restart claim.
`DesktopClassicWorldMenuChecks` additionally exercises all 17 classic CHEAT
commands and Scenario toggle through their actual menu controls. It checks exact
draft destinations, local-civilization defaults, distinct unit/city targets,
confirmation/password/busy gates, duplicate and stale clicks, and unchanged
world/RNG state during navigation. Accepted treasury, turn and reveal edits use
the existing host ports; menu Save Scenario cancels or writes a decodable SCN
through the asynchronous chooser. Scenario folder cancellation and disable retain
earlier accepted effects. This extends single-player menu access, without a new
checkpoint, original-game comparison or cold-process claim.

`DesktopWorldPackageChecks` uses `--world-package-export-checks` to start the
bundled game through actual desktop setup, edit its treasury, reject cancelled,
duplicate and stale export requests, and publish `CurrentWorld.oc2pack` through
the scenario-panel control. A separate invocation with `--world-package-open-checks`
uses the same output directory and starts that archive without an original
installation. Follow with `--world-package-restore-checks` and
`--world-package-revised-checks` in that directory. These reload the native save,
publish the second revision and start it, checking accepted graphics, audio,
technology, treasury and once-only event effects. Repeat the restore and start
pair with `--world-package-autosave-checks` and
`--world-package-autosave-revised-checks` for the F04 autosave from the open
stage. Keep the same output root. The offline sequence is
`--package-editor-checks`, `--package-editor-open-checks`, then
`--package-editor-live-open-checks` in a fresh shared directory. The middle
process uses a restricted scenario client to update the integer and publishes
the result. For hotseat run `--package-editor-hotseat-checks` and
`--package-editor-hotseat-open-checks`. Use a new output directory for each
sequence. The optional `--hotseat-interchange-checks PATH` uses a classic
installation directory to generate a game or a HOT within that directory to
load one. Keep both the installation and output outside the repository. Supply
only fixture passwords via `OC2_HOTSEAT_TEST_PASSWORD` and optionally
`OC2_HOTSEAT_NEW_PASSWORD`. See the [protected HOT deferral and requalification steps](../m5-acceptance.md#protected-interchange-handoff).

`Pack.current-world-export` covers exact captured resources/script
declarations, archive nesting, accepted rule/event edits, rejected pending input and
unchanged RNG during export. `Pack.current-world-export-replay` compares world,
both RNG streams and the exported SCN bytes after producer-free replay through
isolated storage. This is new-scenario authoring/startup evidence, not an extension
of native pending-operation coverage or an original-game observation.

`DesktopRuleInterchangeChecks` supplies a separate optional full-file observation
fixture. It starts the bundled stock rules, uses external RULES/DEBUG only as
S04 rewrite context, and applies all six rule editors through actual controls.
Use a fresh output directory; the selected installation is read-only:

```sh
python3 tools/dotnet/run_xwayland_virtual.py --compositor-log /tmp/rule-desktop.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts /tmp/rule-desktop \
  --rule-interchange-checks /external/original-content
```

`tools/dotnet/run_original_rule_interchange.py` accepts explicit `--installation`,
`--wine`, `--scenario`, `--rules` and fresh external `--workspace` paths. Run it
through the same virtual-display helper with `--screen 1280x900`. It loads the
exported scenario/rules, accepts the original editors and changes the first unit's
cost to six shield rows. All 356 required rows across nine rewritten sections
are compared with the input plus that edit. The original runtime and returned
files stay outside the repository. An optional `--advance-input 19` diagnoses a
separate original numeric-control discrepancy; it is not the passing interchange
profile and its failed comparisons must not be reported as passes.

The production F03 reader separately verifies the complete returned rule input:

```sh
dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  --rule-return-checks /tmp/rule-desktop/home/SCENARIO/RULETEST/RULES.TXT \
  /external/observation/returned-RULES.TXT /tmp/rule-return.json
```

The [M5 work record](../m5-desktop.md#original-rule-editor-interchange) distinguishes
this original observation from cleanroom self-round trips and records its limits.

`PixelAssetHostCases` covers current parent/revision/source validation, reserved
palette admission, logical9→7 conversion, marker publication, callback exclusion,
retained acceptance on output failure and tamper-rejecting replay v38.
`PixelAssetLegacyCases` replays an unchanged pre-fix v36 fixture, checks a derived
v37 header, appends a sampled-key edit and replays the mixed history. The fixture
is authored cleanroom regression data; its [provenance](../../tests/OpenCiv2.FoundationCases/Fixtures/README.md)
is separate from original-game observations.
`DesktopPixelAssetChecks` in `--editor-checks` exercises actual ordinary/native
unit pixel controls, marker placement, undo, single/nested bulk import, cancellation, late
chooser completion, stale acceptance and scoped non-unit ICONS output. It deletes
source files, retains original draft extents/keys across bulk publication, replays
captured acceptance and complete v37 sheet fallback reads without disk output, restores fresh
owners and resaves exact graphics. These are authored same-process regressions;
they do not add independent original-game or cold-process evidence.

`DesktopAssetTargetChecks` exercises the actual image-target selector, including
nonfirst city variants, dark flags, explosion frames, Forest overlays, river mouths,
coast quarters and terrain details. Cursor editing permits single import and rejects
bulk; unresolved Hills/Mountains choices remain absent. Accepted pixels are checked
against the selected live sprite and exported sheet while other sprites stay intact.
Ordinary/native owner restoration and native replay retain the exact archive after
source deletion. These are same-process authored checks, not original-game loading
of exported sheets or a new cold-process claim.

`StockNativeRulesCases` admits the approved stock rule/name components, verifies
fresh installation isolation and raw movement scaling, then generates real F05
single-player and hotseat games without original content access. Founding Rome,
settled native restoration and producer-free replay compare complete world/RNG
state and the naming cursor; hotseat restoration checks double movement is applied
once. `DesktopAdvisorChecks.StockRules` exercises actual Found, suggested-name,
city-report and Save controls, then restores a fresh owner in the same process.
Pending founding remains unsavable. The stock data receipt retains its original
provenance; test presentation is authored and no Civilopedia payload is included.

`NativeCityNoticeCases` covers all 27 selected native city-notice IDs, literal
parameters and annual/monthly dates, private recipients, autoplay suppression and
the retained name of a removed producing city. Actual upkeep verifies that missing
text leaves the building sale/credit applied. A whole native owner produces an
improvement after restoration and replay with matching world/RNG state and one
authored notice. `DesktopAdvisorChecks.NativeCityNotices` exercises restored
End turn and Messages controls. These are authored integration regressions, not
independent original-game observations.

`NativeTurnNoticeCases` covers all 18 selected native turn-notice IDs, literal
values, private casualty delivery and actual warming, uprising, border withdrawal
and stale-war callers. Missing text retains warming/withdrawal effects; autoplay
and unrevealed uprisings suppress lookup. Whole-owner restore/replay compares
world/RNG state after warming, and `DesktopAdvisorChecks.NativeTurnNotices`
exercises restored End turn and Messages controls.

`NativeGovernmentTextCases` covers the three native government prompt fragments,
confirmation labels, unchanged reply identities, private grant/result visibility,
prepared text without later catalog access, and waiting/accepted owner restores
with replay. Missing grant text leaves acquired advances intact. The desktop
government probe saves a real Library revolution choice through Save, reopens
that file into a fresh owner in the same process and compares both replies with
uninterrupted completion. It does not add pending player-revolution admission or
claim a separate-process cold restart for this text binding.

`NativeRateTextCases` covers authored rate report/adjustment/hold/percentage
text, strict selected-content admission and all waiting/accepted menu boundaries
through actual rate commands and government children. Native restore and replay
compare world/random state and effect counts; a prepared decision works without
later catalog access, and missing rate text preserves an already applied
Monarchy change and preview. The desktop native-rate probe starts from the
civilization editor, sets a science hold, saves during tax adjustment and checks
Apply/Cancel after same-process file restoration against uninterrupted completion.

`NativeResearchTextCases` covers selected research navigation fragments, literal
operands and malformed content, plus waiting/accepted restoration at every
forced-research/goal/Help/path boundary. Owner restore/replay preserves the retained
recommendation, progress and private editor recipient for a foreign civilization.
Missing forced-choice text releases editor authority without selecting research.
The desktop probe saves the captured unit/prerequisite Help choice, restores a
fresh same-process owner and navigates to both research selection and explicit
None through actual controls. The probe now saves on the unit's native fact page.

`NativeResearchInformationCases` covers 30 selected notice/fact fragments, literal
operands, strict admission, private recipients and unchanged rule facts. A real
completion retains its already granted advance, advice and next choice across
waiting/accepted native saves and replay. Missing completion text preserves the
grant and cleared progress while releasing editor authority. The desktop
completion probe exercises editor completion, Messages, Save and restored choice
controls, comparing uninterrupted completion without duplicate notices. These
are authored integration regressions, not independent original-game observations;
restoration here creates a fresh owner in the same process.

`NativeForeignTextCases` covers 57 native report fragments, literal operands,
strict admission, prepared embassy facts, disclosure gates and bounded pages.
Native owner saves retain every report/advance/attitude boundary and a package-
declared one-shot Negotiation veto in both waiting and accepted states. Missing
heading text preserves completed A08 appraisal. The desktop probe opens the
Foreign Minister, saves intelligence or the veto, restores a fresh same-process
owner and completes navigation/Close without duplicate attitude or event effects.
V05 audience/conversation prose and full locale catalogs remain separate work.

`HutMoveNativeCases` covers the ordinary frontend land-move → hut scroll →
government choice through native owner encoding, private command restoration and
accepted replies. `tools/dotnet/run_hut_move_desktop.py` drives actual Move/Save/
choice controls, terminates the process and loads the saved dialog in a fresh
process, comparing full world and RNG state to uninterrupted execution. See the
[exact supported path and evidence](../m5-desktop.md#desktop-hut-government-save-path).
`CaptureMoveNativeCases` extends this integration to an ordinary surviving-city
capture at its required P06 report (OC2ONE16), with waiting/accepted close and
cancellation, private replies, malformed/versioned input and stale city generation
rejection. The same desktop driver with `--flow capture` exercises that report.
`ScenarioCaptureMoveCases` joins the same report to OC2OWN19 native scenario
owners, completed one-shot treasury/text events, declared building permission,
terminal scenario command history and producer-free replay. The driver uses
`--flow scenario-capture` with the desktop automation launcher to exercise normal
resume approval and save/cold-load at this report. Other pending movement and
espionage branches still reject.
`NativeMovementTextCases` and `--flow native-capture-text` qualify the same
capture-report boundary with selected native movement/combat text and retained
private notices. Use the desktop automation launcher for its existing resume
approval. Native scenario hut-government choices still reject Save; this binding
adds no pending-operation admission. See the [text integration record](../m5-desktop.md#native-movement-and-combat-text).

`NativeUnitActionTextCases` covers strict native catalogs, founding ownership and
committed failure prefixes, unit action outcomes, private lifecycle recipients,
rule-query purity, owner restoration and producer-free replay. The advisor desktop
suite exercises native naming, required city-report close, Save and a fresh desktop
owner. Pending naming remains rejected. This is a settled-owner check, not an
additional cold-process pending checkpoint. See the [unit-action record](../m5-desktop.md#native-city-founding-and-unit-action-text).

`TheftCheckpointCases` compares native-cloned entry/fallback, treaty/specific/hard
prompts, retained candidate and live city/type inputs, targeted research-help and
ordinary/targeted government decisions, actual capture/escape incidents and
recreation Library choices. Restore preserves acquisition and distinct theft-flag
ordering without repeating draws, presentation or loss. Invalid states/children,
faults, disposal and callback capture/reentry are rejected. City-mission parents,
movement, native codecs and desktop pending-save admission remain open.

`CityVisitCheckpointCases` compares native-cloned embassy/investigation entry,
terminal fallback, retained windows across changed type/control/city state,
plain deletion and escape through last-settler incidents, AI cargo destruction
and actual recreation Library government choices on all three loss routes.
Restore retains the captured human/Spy branch while later investigation and
victim notices read live state. Invalid window/child relationships, fault/disposal
and callback capture/reentry are rejected. Enclosing city missions, land-entry,
native codecs and desktop pending-save admission remain open.

`UnitEspionageCheckpointCases` compares native-cloned entry/terminal states,
displayed menus across later unit/control/rule changes, cached unaffordable bribes
with forced replies and changed live types/owners, and sabotage through actual
last-settler incidents and recreation Library government choices. Restoration
preserves price/old owner, prior damage and child decisions without repeating
effects or escape samples. Invalid child/offer relationships, faults, disposal
and callback capture/reentry are rejected. Land-entry, native codecs and desktop
pending-save admission remain open.

`CaravanCheckpointCases` compares native-cloned initial/terminal entry and direct
delivery, retained menus through later autoplay/owner/production changes, donation
and paid delivery through actual last-settler incidents, and recreation Library
government choices. Food, diagnostic messages, captured unit type and live route
supplies/demands survive restoration without duplicate payment, shields or loss.
Malformed state/child relationships, faults, disposal and callback capture/reentry
are rejected. These are core continuation checks; enclosing land-entry, native
codecs and desktop pending-save admission remain open.

`ForeignUnitCheckpointCases` compares native-cloned ordered admission, expulsion
choices and attitude sampling, captured fatigue offers, replacement combat actors,
live execute-option return routing, nested losses and recreation grants. Restore
preserves actual child decisions without repeating admission, garrison clearing,
combat draws or casualty history. Retained-service scenario tests preserve Library
and prepared-text choices, then complete despite later admission-rule changes.
Malformed result/child relationships, unequal movement/workspace, diagnostics,
fault/disposal and callback capture/reentry are covered. Land-entry, the outer
movement dispatcher, native codecs and desktop pending-save admission remain open.

`ExecutionCheckpointCases` compares native-cloned initial/terminal combat,
charged attack warnings, bounded rounds, zero-firepower loss, nested incidents,
ally-help choices, nuclear/intercepted recreation and AI paradrop capture.
Restoration keeps the admitted combat and active child without repeating opening,
loss history, fuel, random choices or publication. Real scenario Library and
prepared-text decisions are restored over retained services and compared with
uninterrupted final worlds. Invalid children, changed workspaces, diagnostics,
fault/disposal and callback capture/reentry are covered. Enclosing movement,
native codecs and desktop pending-save admission remain open.

`ContinuationCheckpointCases` compares native-cloned survivor and nuclear entry,
completion, nested incidents, recreation government decisions and AI paradrop
capture choices. Restoring preserves the admitted actor, fuel increment and
AI-city predicate without repeating accepted loss or blast work. Actual child
restoration forwards recreation services and retains child diagnostics. Later
moving-unit/cache edits, invalid child identities, unequal workspaces, faults,
disposal and callback capture/reentry are covered. Execution/movement parents,
native codecs and desktop pending-save admission remain open.

`AttackResponseCheckpointCases` compares native-cloned ground retasking, successful
and rejected first drops, changed selection eligibility, pending attack replies
and capture research/government/window decisions. Restoration retains the chosen
paratrooper even when capture changes the continuing actor; completed snapshots
do not reissue later-edited orders. Retained-service scenario-contact cases
compare uninterrupted final world images. Invalid children, partial states,
fault/disposal and callback capture/reentry are covered. Enclosing combat/movement,
native codecs and desktop pending-save admission remain open.

`ParadropCheckpointCases` compares native-cloned direct/player admission,
attack-confirmation replies, capture research/government decisions and continuing
actor replacement. Range, origin and target ownership captured before a warning
survive later changes; reply senate checks remain live. Retained-service scenario
contact tests restore actual Library and prepared-text choices, comparing final
world/effect images with uninterrupted execution. Restore repeats no admission,
approach draws, landing or completed capture work. Invalid child identities,
impossible actor replacement, failures, disposal and callback capture/reentry are
covered. A04 response and enclosing combat/movement, native codecs and desktop
pending-save admission remain open.

`AftermathCheckpointCases` compares native-cloned initial/completed states and
actual ally-help emissary, intelligence retry, demand, bonus and refusal paths.
Restore preserves prior publication/reward/ally activation, admitted recipient,
retained offer and cosmetic diagnostics. Changed observer, names, treasury and
notice flags cannot replay the prefix; later payment inputs remain live until
an offer is prepared. Invalid children, unequal workspace, required failures,
disposal and callback capture/reentry are covered. Survivor/execution parents,
A04/U05 response dependencies, native codecs and desktop pending-save admission
remain open.

`ResolutionCheckpointCases` compares native-cloned entry/completion, casualty
boundaries, late city-cache selection, nested incidents and actual recreation
grants during city removal and the subsequent elimination check. Retained-service
event tests restore Library and prepared-text choices and compare uninterrupted
final images. Restore preserves the captured city despite later cache changes,
without repeating presentation, promotion, population loss or cleanup. Malformed
children, unequal workspace, fault/disposal and callback capture are covered.
Remaining combat parents, native codecs and desktop pending-save admission remain
open.

`CasualtyCheckpointCases` compares native-cloned entry, between-loss and terminal
states, retained/replaced raw stack links, actual last-settler incidents and
recreation grants. Retained-service UnitKilled tests restore Library and prepared
text choices, then delete replaced current/next slots and compare uninterrupted
final images; the final tail also runs in a decoded world. Malformed child
identities, unequal workspace, deferred invalid links, fault/disposal and callback
capture are covered. Remaining combat parents, native continuation codecs and
desktop pending-save admission remain open.

`CombatCheckpointCases` restores entry and finite damage rounds over independently
decoded worlds with owned combat-workspace snapshots. It checks retained charges,
actual V04 warning replies, AI government changes, primary/reroll ordinals, edited
live rules/HP/mode, zero/negative firepower and terminal results. Malformed child
states, changed shared workspace, overflow, fault/disposal and callback capture
are covered. The other combat children, execution/movement parents, native
continuation codecs and desktop pending-save admission remain open.

`NuclearCheckpointCases` compares native-cloned entry/completion, first/middle/
center-last stack loss and actual recreation research grants. It checks one-time
notice/SDI/animation/diplomacy, live later neighbors and deferred blast damage.
`ForeignCityCheckpointCases` compares retained-service continuations with
uninterrupted execution at attack, detonation and intercepted cargo-loss choices,
preserving the original victim despite changed city ownership. Entry/completion,
malformed state, fault/disposal and callback capture are covered. Enclosing
movement/combat, native codecs and desktop pending-save admission remain open.

`AttackCheckpointCases`, `LandfallCheckpointCases` and `ExpulsionCheckpointCases`
restore accepted movement-admission decisions over independently decoded worlds.
They preserve warning/offer text, the selected passenger and shared bound/answer,
then compare live senate, role/city/autoplay and reply effects without repeating
admission or random draws. Entry/completion, malformed states, fault/disposal and
callback capture are covered. Enclosing movement/combat, native continuation
codecs and desktop pending-save admission remain separate gates.

`MovementCompletionCheckpointCases` compares restored parents against uninterrupted
execution using actual retained services. It checks entry/completion, capture's
selected finishing unit, pending S02 revelation, aircraft/coast loss, repeated hut
redirects, unit rewards, grants, city visits and long-move replies. Earlier effects
and random state remain unchanged on restore; malformed child identities, changed
shared movement, callback capture, faults and disposal are rejected. These checks
do not establish cold owner/file or desktop save admission.

`HutCheckpointCases` compares native-cloned entry/completion, repeating redirects
and actual research grants, plus retained unit/city contacts and the accepted city
visit. It checks captured actor/point, shared movement, one-time rewards and draws,
live year/home tails, cosmetic failures, malformed states and callback exclusion.
These are core checkpoints; enclosing movement, native codecs and desktop pending
save admission remain open.

`CityCreationCheckpointCases` restores C01 entry/completion over native-cloned
worlds and the actual first-AI-defender contact over retained services. It checks
reused holes and wrapped tokens, one-time allocation/naming/catch-up work, live
completion data, city-limit completion, malformed state, failures and callback
capture exclusion. Enclosing movement and native file admission remain open.

`SpecialMovementCheckpointCases` restores U05 basing/survival and basic/cargo-aware
losses in native-cloned worlds, including actual espionage and recreation/grant
children. It checks shared movement operands, accepted random choices/deletions,
captured type versus live notice data, failures and callback capture exclusion.
`LongMoveCheckpointCases` preserves the accepted U04 warning across live owner,
order and timer changes without incrementing again. These core checkpoints do
not yet admit pending movement to native files or desktop saving.

`CityCaptureCheckpointCases` restores the actual C09 parent at Palace, population,
CityTaken, technology/grant, production/window, elimination, civil-war and partisan
boundaries. It verifies inert entry/completion, mode and incitement behavior,
cached names versus live window text, retained plunder versus later gold, one-time
effects and the final founder/capture-turn stores. Invalid child identities,
callback capture, required failure and disposal are rejected. Movement and native
file/desktop save admission remain separate.

`CivilWarCheckpointCases` checks V01 entry, multiple retained NoSchism events,
actual Library catch-up decisions, regional partition and fallback transfers.
It restores a transfer into a native-cloned world, preserves pre-creation region
sums and capital selection despite later live changes, and rejects invalid
children, mismatched restore factories, callback capture, faults and disposal.
These are core checkpoints; native continuation files and enclosing movement
save admission remain open.

`CapturePopulationCheckpointCases` checks C09 entry, conditional population draws,
pending C01 deletion and the route/wonder cleanup tail against native-cloned
world/RNG state. `PartisanCheckpointCases` restores actual U01/W03/S02 children
at first and later contacts, preserving computed parameters, accepted units,
veteran draws, cosmetic failures and the most recent allocation result. Both
validate malformed state and reject checkpoints during callbacks or after faults
and disposal. These are core state checks, not native operation file admission.

`CaptureProductionCheckpointCases` checks inert C09 production-child restoration
at entry, nested support-loss questions, the required city visit and completion.
Cloned world/RNG comparisons detect repeated losses, repair, exploration or close
effects. Malformed retained children/visits, reentry, failure and disposal are
covered. These are core state checks; native operation codecs, enclosing movement
continuations and desktop suspended-capture saving remain open.

`ScenarioRuleCaptureCases` drives native scenario movement into an enemy city,
checks C09 production repair and the retained P06 city report, then verifies settled
native restore/replay. Authored scenario facts and new-owner knowledge independently
gate Bank production; conquest technology is explicitly disabled for this fixture.
It does not cover saving a suspended capture or other transfer modes.

`ScenarioRuleBoundaryCases` joins declared scenario permissions to actual editor
unit destruction/recreation and terrain features, stale/foreign worker rejection,
and A03 terrain recommendations. It checks native owner restoration and replay;
A03 calls here are scoped recommendation checks, not full AI-turn qualification.

`ScenarioRuleAiTurnCases` drives a complete F04 round through AI city completion,
A02 production selection and the return to human input with an authored council
catalog. It changes declared permission through the scenario client, checks the
allowed and revoked cases, and compares full world and both RNG states after
native restoration and producer-free replay. Rival production remains unavailable
to the human observer. The fixture has two AI cities and no AI units; it qualifies
the building chooser's round caller, not A03 worker execution.

`ScenarioRuleAiWorkerCases` qualifies the A03 → U04/W04 caller in an actual native
scenario round: a rival Settler completes farmland only while the declared
permission remains enabled. Native restoration and producer-free replay match
full world/process and both RNG states; the completed worker retains its identity,
owner and task, spends movement and clears its order/counter. Human observations
cannot inspect its work choices. This covers the farmland gate, not every AI job.

`RuleAssetExportCases` checks S04 output under every admitted editor parent,
scoped ICONS preservation, failure cleanup, immutable accepted resources, strict
EDITORPT backdrop input and replay v32 after source removal. Desktop editor probes
exercise real BMP replacement through ordinary/native owners, source-free replay,
confirmation/cancel/failure controls and exclusion of unsubmitted previews.
These are specification-derived exports and self-readbacks, not independent
original-game interoperability evidence.

`CityAssetImportCases` checks standalone S04 city authority, all city/miscellaneous
selection mappings, exact revision gates, independent bulk groups, callback
exclusion and failure cleanup, unchanged world/RNG and replay v31. The existing
`--editor-checks` probe now imports CITIES through real ordinary/native desktop
owners and checks cold source-free save/resave/replay. `DesktopCityAssetChecks`
exercises the actual world-editor section, source previews, confirmation, retained
accepted groups and cancellation of late file-picker results. Pixel acceptance
and independent original-game exports remain separate.

`ScenarioRuleIntegrationCases` joins declared scenario writes and real technology
grants to native-owner city content, upkeep charges, naval movement allowances,
production admission and terrain work. It checks pending-command serialization,
stale selection after permission withdrawal, already accepted fortress work,
source-free checkpoint restoration and deterministic replay. Repeated reports
leave world bytes and both RNGs unchanged. These are specification-derived
integration tests; editor, AI, hotseat and browser qualification remain separate.

`CreditsCases` checks P10/native documents literal blocks, duplicate/malformed
admission, all four classic mappings, mode-1 trimming/windows, headings, blanks,
EOF/@ termination and read failures, selected locale archives and source-free
native owner restoration. It compares exact world/RNG state and checks hotseat
handoff/password gates. `ClassicCreditsResourceTests` covers captured absences,
resource envelope round trips and legacy uncaptured diagnostics after source
removal. `DesktopAdvisorChecks.Credits` opens the actual About view for classic
and native owners, switches every selection, checks Close/Escape and failure
recovery, renders both sources, checks ordinary cold save/resave binding, and
verifies that the native hotseat deadline closes the view without a game pump.
These are specification-derived tests, not original-game observations. They run
with the existing `--advisor-ui-checks` probe documented below.

`NativeEncyclopediaCases` checks P08/native §7 topic/subject identity, complete
eligible coverage, unavailable descriptions, literal Unicode, distinct same-title
concepts, ordered cyclic/repeated links, rule eligibility changes, scenario policy
validation/defaults, reordered inputs, locale overlay receipts and captured
source-free loading. `tests/rules_cli.py` exercises `content validate-encyclopedia`
through real files, JSON and human reports, unchanged inputs and rejection paths.
This is content-admission evidence; it does not exercise classic DESCRIBE/PEDIA,
computed facts, observer knowledge or desktop browsing.

`ClassicEncyclopediaCases` exercises P08's distinct DESCRIBE/PEDIA grammars through
the real F03 reader: index domains and predicates, unavailable descriptions,
same-name concepts, section/language fallback, fresh missing categories, raw
description whitespace/comments/markers, long provider windows and cutoff, malformed
content/read failure, ordered unit facts and all advance fact-selection identities.
It checks suppressed standard facts still require the complete table and retain
the expiration prefix. Terrain abbreviations are explicit fixture inputs; the
stock `Gls` mapping remains a contract question. Native capture and presence gates
and graphical browsing are covered separately below.

`EncyclopediaContextCases` tests the owner preparation boundary: immutable current
rules/labels, own-only technology membership, source-free native catalog restoration,
custom-name refresh and malformed replacement isolation, plus real hotseat handoff
and password gates. The N04 private-decision case verifies that authenticating an
interjection does not grant a Civilopedia context. The desktop hotseat owner probe
checks the actual password gate, restored binding, next seat and disposal.

`EncyclopediaPageCases` checks all seven page categories, current custom names and
labels, literal authored fragments, signed/scaled statistics, terrain/resource
rows, stable links through reordered and duplicate-name topics, unavailable targets,
repeated/cyclic technology edges and own-only knowledge. Failed content/format
preparation preserves earlier pages. Repeated preparation against a real generated
owner leaves world bytes and both RNGs unchanged. These tests use an explicit text
provider; native source-policy and graphical browsing coverage follow below.

`NativeEncyclopediaTextCases` checks complete P08 caption/fact admission, semantic
selection, typed resource arguments, literal/empty text, compatibility aliases,
missing/duplicate/wrong-kind targets and malformed runs. It covers all scenario
policy combinations, disabled authored links, selected native rules binding for
unnamed classic subjects, and archive loading after source removal. The native
owner case additionally prepares pages before and after actual owner restoration.
These are specification-derived content and composition checks, not rendered UI
or independent original-game evidence.

`DesktopEncyclopediaChecks` joins the captured classic source to pages for all seven
categories after original-file removal and a resource codec round trip. It checks
all scenario presence/mode combinations, ordered fact selection and expiration,
duplicate names, current rules and source replacement/failure isolation. It also
uses real classic and native single-player desktop owners; the native route forbids
classic-text access and checks unchanged world/RNG. The hotseat owner probe verifies
that the page provider is never invoked behind authentication gates or after disposal and
receives the incoming player binding. Run the content-only check after building
`solutions/OpenCiv2.Desktop.Automation.slnx`:

```sh
dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll --encyclopedia-content-checks build/test-results/desktop-encyclopedia
```

`DesktopEncyclopediaViewChecks` exercises the actual game-view Civilopedia for
classic and native owners: all seven categories, search, duplicate names, history,
cyclic/repeated prerequisite links, explicit refresh, malformed catalog/detail
recovery, revision invalidation, editor exclusion and detached cleanup. It renders
1100×850 technology pages and 800×600 concept pages, and compares world/RNG before
and after browsing. The hotseat owner probe opens the actual control during a live
native deadline and checks that expiry clears its book/history without a game pump.
Run after building the desktop automation probe:

```sh
python3 tools/dotnet/run_xwayland_virtual.py --compositor-log build/test-results/encyclopedia-ui-compositor.log dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll build/m2-browser-content/runtime build/local/_deps/dejavu-src build/test-results/encyclopedia-ui --encyclopedia-ui-checks
```

`CouncilOpinionCases` and `CouncilOpinionCityCases` check P09's five authored
opinion selectors: era mapping, priority boundaries, inactive/equal rivals,
capability counts, signed city fields, local-human intelligence, real C03/C08
calculations, custom city-aware upkeep, retained effects and consumed refresh
requests on failure. These specification-derived checks cover Core preparation;
desktop council composition remains open.

`NativeCouncilCases` and `NativeCouncilChoiceCases` cover complete selected-locale
admission, named opinion identities, malformed/reachable/acyclic graphs, deep
iterative traversal, repeated speakers, skipped responses, suppressed captions,
the three-chapter limit and every ten-outcome chance boundary, including zero/one
probabilities. Reordered graphs retain choice identities and checkpoint replay;
locale overlays and captured archives survive source removal with video references
and reversed frame ranges intact. `tests/rules_cli.py` also exercises council
validation reports, unchanged files and rejection through the real CLI. These
specification-derived checks do not establish classic conversion or video playback.

`ClassicCouncilCases` runs actual F03 sections through P09-to-native conversion
and the admitted native selector. It checks accepted-state retention across R/#,
conditional paths, nested/constant random gates, decimal suffixes and wrapped
frame integers, heard responders, source windows, suppressed versus empty/literal
captions, three-chapter stops, failed/missing streams and scenario/language
fallback. Complete three-file conversion covers all 102 opinions and source/media
receipts. The CLI suite checks native re-admission, unchanged sources, rejection
before publication, and preservation of existing destinations. These are authored
specification vectors, not independent original-game observations or UI evidence.

`ClassicCouncilResourceTests` exercises native capture and restore of all three
council files, all 102 opinions, section fallback, selected-language and native
case resolution, relative paths, explicit absences and deleted source directories.
It distinguishes legacy/partial capture from absent files, preserves text through
wave/folder/graphics replacement, and rejects oversized capture or malformed
preparation without changing retained resources. These authored tests also check
complete session catalog admission, stable compiled identity, preserved era/frame
operands and source-free preparation. Video
admission/playback remains separate.

`CouncilOperationCases` covers the private P09 session interaction: one-time
opinion preparation, category selection retention, no draws on polling/revisiting,
anarchy, cancellation/timeout, changed actor and retained effects after selection
failure. It exercises actual local/hotseat command admission, private/stale replies,
F04 invitation acceptance and native owner restoration before a new council opens.
`CouncilCheckpointCases` and `CouncilHotseatCheckpointCases` separately exercise
pending command save/resume: constant/chance graph paths, opinion/heard gates,
category cache, malformed snapshots, source/prompt mismatch, stock/anarchy,
queued/cancelled commands, accepted/unanswered replies and approved automation.
Ordinary, native scenario and hotseat owners round-trip through their actual
codecs; password concealment and native scenario authority remain enforced.
`TurnNoticeCheckpointCases` and `TurnNoticeHotseatCheckpointCases` cover the enclosing
F04 path: invitation/stock/authored council boundaries, every tutorial phase,
centering failures, deferred live-turn updates, accepted replies, cancellation,
ordinary/native/hotseat codecs, authentication and delayed hotseat timer startup.
The existing notice/replay cases continue to test uninterrupted scheduling.

`DesktopAdvisorChecks.Council` uses the actual High Council button and private
dialog on ordinary and native owners. It checks authored Unicode/literal captions,
all five categories, stale reply controls, one command per opening and unchanged
world/RNG during navigation/repainting, and renders stock/native council views.
It also opens a cold-restored pending council and replies through the actual UI.
It runs with the advisor UI command below.
`DesktopAdvisorChecks.InvitedCouncil` restores invitation and selected-council
boundaries into the actual view and follows them through acceptance/category
navigation to human input. `DesktopAdvisorChecks.ClassicCouncil` loads actual
ordinary/hotseat desktop save files containing captured classic text, opens the
council, navigates all categories, saves through the real transaction and restores
the selected category with every original source directory removed. It checks
scenario/home fallback, selected-language literal captions, retained world/RNG,
private authentication and cached navigation. `CouncilTimerCases` covers expired
phase cancellation, accepted-reply ordering, source-free cancellation restoration
and scenario authority. `DesktopAdvisorChecks.CouncilTimer` exercises actual
Avalonia timer expiry with stock/authored councils, no gameplay pump during the
wait, stale controls, retained world/RNG and effects, a valid pending checkpoint
and the next human handoff. Video playback remains a separate gate.

`DesktopAdvisorChecks` drives all nine report categories through actual classic and
native desktop owners. It verifies one command per opening/refresh, unchanged
world/RNG/submission cursors during search/sort/layout, current and stale city links,
cancelled preparations, closing pending commands, editor exclusion and detach.
Authored presentation vectors cover same-name identities, signed values, unavailable
disorder income, technology classification, demographic scaling and absent leader
details. The real restored hotseat probe checks authentication, the input-tail hold,
native timer expiry without a game pump, next-seat preparation and disposal. It
renders 1100×850 reports and an 800×600 demographic panel. These are implementation
regression checks; wider P07 acceptance and original-game comparisons remain open.
`DesktopAdvisorChecks.Actions` exercises the P07 Science and Trade actions through
ordinary, native and authenticated hotseat owners. Same-name sorted advance links
resolve the original ID through P08. Detached and changed-revision callbacks
cannot open Help or submit a command. Research Goals cancellation preserves the
selected research, progress and knowledge. Supply Search uses the actual C07
chooser/report and missing-Trade exit. Hotseat Help retains unchanged world/RNG
while idle, permits an accepted End Turn to reach handoff, and clears on native
timer expiry without pumping gameplay. These checks join existing operations;
they do not establish new gameplay formula or original-game comparison evidence.
The probe also renders prepared annual/monthly dates and custom civilization/wonder
names. `CalendarDateText` covers signed monthly boundaries, zero, minimum integers,
absent versus empty labels and pure formatting. `AdvisorTextNativeCodec` exercises
real ordinary/scenario owners, complete retained text, unknown record versions,
missing strings, mismatched name counts, independently composed legacy records and
exact legacy re-encoding without restoring text from rules.
The probe also opens the Foreign Minister toolbar command on ordinary, native and
restored hotseat owners, renders contact/embassy text, checks pure layout and back
navigation, and closes/disposes private decisions. `ForeignReportSessionCases`
checks actual session admission, other-recipient rejection, captured facts,
explicit refresh, revoked embassy access, vanished targets, empty lists and
cancellation before/after appraisal. `ForeignReportActionCases` covers all nine
directed attitude values, draft cancellation, vanished targets, same-title advance
identity and unchanged simulation/RNG during help navigation. Desktop checks
follow the actual Civilopedia link and commit attitude changes on ordinary,
native-scenario and authenticated hotseat owners. `ForeignContactCases` exercises
the actual command's initial S02 veto, stored-selector classification, captured
permission, consumed JustOnce veto, preserved report/action effects, independent
audience entry check, unloaded-event bypass, vanished participants and a real
gold gift. The desktop probe follows scenario text through denial, completes a
conversation and gift, and checks that two-human hotseat Contact never reverses
Negotiation selectors.
`ForeignMinisterCheckpointCases` round-trips the inert OC2FOR01 component at every
report view, unavailable/empty contacts, event text, veto, audience entry, gift
menu and accepted transfer. It checks unchanged world/RNG on restoration, retained
text and identities, consumed/captured permission, separate entry checks,
presentation-failure retention and malformed component rejection. These component
tests establish component behavior. `ForeignMinisterOwnerCases` additionally
joins ordinary and native-scenario owner saves at report views, queued submissions,
accepted replies, cancellation, event text/denial, actual audience and gift choices.
It compares full world/RNG, command/effect state and controller deliveries, rejects
mismatched actor/recipient/presentation envelopes, and replays from a pending veto.
The desktop advisor probe attaches a restored attitude decision, saves through the
ordinary native-save port, accepts its reply and closes through actual controls.
`HotseatForeignOwnerCases` joins generated/native hotseat owners, retained scenario
authority and frontend/automation commands. It compares world/RNG and deliveries
at navigation, accepted choices, queued cancellation, veto and actual gift
boundaries, checks malformed envelopes and verifies later handoffs. Restore stays
inert behind the original seat's password gate. Desktop checks authenticate,
follow unanswered/accepted attitude input, resave the retained command and close
it through the actual controls. Temporary other-seat interjections and hotseat
replay are not part of this profile.
Run after building the desktop automation probe:

```sh
python3 tools/dotnet/run_xwayland_virtual.py --compositor-log build/test-results/advisor-ui-compositor.log dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll build/m2-browser-content/runtime build/local/_deps/dejavu-src build/test-results/advisor-ui --advisor-ui-checks
```

`DesktopEncyclopediaArtChecks`, included in the Civilopedia UI probe, verifies every
stock unit/terrain/government binding, exact advance classification, accepted ICONS
and UNITS precedence/transparency, layered resources/forest/shield grassland, native
government art and source-free archive restoration. Art-only refresh preserves the
prepared page, selection, text-provider count and technology-tree history. World and
both RNGs stay unchanged. Research editor checks also render artwork before/after
actual native owner restoration. Shared rule-icon cases verify every government
sheet coordinate and admit 1×/2× native portraits while rejecting wrong extents.

`ResearchIllustrationCases` checks artwork domains, exact advance classification,
unit/building and Help operands, control choices without pictures, classification
changes after preparation and legacy prompts that retain absent metadata. Local
checkpoint tests round trip optional illustration objects and reject invalid
fields. The native research corruption matrix checks option record versions and
invalid kinds/indices, then constructs legacy option records, restores them and
answers the original decision. The desktop editor probe renders selected artwork,
refreshes it while preserving buttons/decision/world/RNG, and restores exact option
metadata through ordinary/scenario owners. Replay audits continue to exclude this
cosmetic metadata; the native owner integrity hash covers it.

`ResearchReferenceCases` checks canonical target domains, all Help categories,
captured prerequisites, mismatched saved targets, legacy prompts and improvement
zero's unavailable entry. The native research owner matrix preserves exact targets
through ordinary/scenario codecs. Nested creation/contact Help also validates its
retained subject. The Civilopedia UI probe tests same-name research targets and
external replies with native/classic sources. The editor probe opens actual Help
pages before/after native owner restoration, returns to the unchanged question,
rejects stale callbacks and refreshes an unavailable target without redirecting.

`EncyclopediaRuleFactsCases` covers P08 signed/unsigned numeric boundaries,
truncation, terrain work/road/resource semantics, all comparison branches and
ordered format arguments, repeated prerequisite slots, unfiltered dependents,
expiration direction, custom-name refresh, bounded cyclic graphs and invalid
references. Existing V03 private Help tests now assert actual scaled unit stats,
costs, unchanged RNG, and continued privacy/timeout behavior. The desktop editor
probe additionally opens the unit page in ordinary/scenario owners and their native
restores, checks the same facts and RNG, and captures both rendered pages.

`ClassicEncyclopediaResourceTests` adds native capture/codec checks for P08 presence
gates, empty-file overrides and home-section fallback, unvisited source-free text,
legacy uncaptured inputs, scenario-directory preflight, first-byte/absence retention,
relative paths after working-directory removal and aggregate replay limits.
`DesktopEventMediaChecks` exercises these text inputs through the real native owner,
accepted folder changes, save/resave and isolated replay. `DesktopOrdinaryReplayChecks`
adds authored DESCRIBE/PEDIA fixtures to every startup mode and checks immutable
capture and text unions. Its original-installation allowlist remains the same five
text files; the encyclopedia fixtures are independently authored here.

`DesktopReplayWaveChecks` runs with the desktop editor probe. It verifies that
captured media publications retain the first bytes and absences for replay,
add new paths without rereading source files, isolate exported arrays, and
enforce cumulative count/byte limits across individually bounded publications.
`DesktopEventMediaChecks` also publishes changed resources during an actual
native recording and checks that its exported initial environment preserves
earlier inputs and still replays after source removal. Ordered sound replacement
inside desktop native replay is now covered by `DesktopUnitSoundChecks`.

`DesktopUnitSoundChecks` drives the real child ports on ordinary and native owners:
stale inputs, parent cancellation, repeated replacement, missing directories,
failure after resource preflight, exact saved alias bytes, cold resaves and native
replay after source removal. It checks ordered decoded samples and rejects
invalid/missing publication metadata. `ClassicGameplayResourcesTests` adds native
case/directory/leaf-link resolution, target-versus-link replacement and aggregate
resource limits before output. `DesktopUnitSoundControlChecks` drives the actual
child controls on ordinary/native owners, with authored file-picker and media
responses. It covers staged availability, scenario/home and captured previews,
invalid WAVs, explicit output, missing folders, stale selections, parent Cancel,
late async completions, Stop/close/detach cancellation and small-window access.
`DesktopUnitRuleEditorChecks` also verifies the complete game view wires the child.
These checks make no physical audio or original-game evidence claim.

`DesktopOrdinaryReplayChecks` drives generated, home/child/outside-loaded and
random/custom/premade wizard owners with built-in and custom rules. Each records
an event-media declaration and interleaved sound replacements and unit imports,
checks first-input retention, then deletes source folders before exact saved-output
and final-graphics replay. Additional
checks cover frozen startup ownership, path aliases and malformed publications.
It reads only five allowlisted text filenames from the supplied classic content
folder and records their hashes; WAVs and maps are authored fixtures. Run with the
virtual compositor and `OpenCiv2.MapProbe ASSET_ROOT FONT_ROOT OUTPUT
--ordinary-replay-checks CLASSIC_CONTENT [RETURNED_FLAT_MAP]`. For the optional
input, first run without it, open `setup-premade-True/flat.MP` in the external
original map editor and save to a new file. Pass that file on a second run with
fresh output. The check compares both polar rows, interior, pattern, flat topology
and all 21 starts after export from the desktop world editor. `tests/desktop_replay.py` checks these
capsules through the launcher, including missing/malformed media and startup paths.
These are implementation regressions, not independent original-game observations.

`DesktopUnitAssetChecks` drives the trusted bulk-import port on ordinary and
native owners, starting both from accepted archives and from missing UNITS.
It checks bounded native source reads, failures, repeated identical publication,
malformed imports, all63 sprites, retained markers/backdrops/reserved colors and
other families, parent cancellation, cold saves and source-free native replay.
The journal checks reject missing, extra, unannounced, restored and forged
publications. `DesktopUnitAssetControlChecks` adds the ordinary/native image
controls: staged-name entry, all 63 cell choices, exact rendered palette/key
pixels, confirmation/decline, stale revisions, cancellation, late chooser
completion, detachment and small-window access. Bounded seekable/nonseekable
chooser capture preserves full paths and owns returned bytes. The full game
view also checks that the child is wired through the world editor. Pixel editing
and single-image acceptance remain separate.

`RuleAssetImportHostCases` checks ordinary/native admission for all four rule
parents, staged technology routing, supported bulk kinds, shared-sheet preservation,
Cancel retention, unavailable cursor and connected Hills/Mountains selection,
callback exclusion, read/publication failures, isolated ordinary/native replay,
tampered targets/results/hashes, v30 codec/version bounds and cumulative budgets.
These shared checks do not qualify generic desktop controls or original-game
interchange. `DesktopRuleAssetChecks` covers ordinary/native ports, every admitted
bulk kind, missing/oversized first sources, inert/stale previews, shared-sheet
retention, mixed v29/v30 journals, parent cancellation and source-free cold saves,
resaves and native replay. `DesktopOrdinaryReplayChecks` also imports technology,
improvement, unit and both terrain sheets across all startup modes and compares
final graphics after source deletion. `DesktopRuleAssetControlChecks` drives
all seven non-unit image groups in actual ordinary/native controls: staged
entry, preview ranges and omitted cells, confirmation/decline, wrong-family and
malformed files, stale parents, discarded drafts, late callbacks, parent Cancel,
detachment and 680×600 access. The technology/improvement/terrain panel suites
also verify the full game view supplies the child port. Pixel acceptance and
city controls remain separate.

`ClassicAssetCases` covers S04 source-sheet cell boundaries, family selection,
bulk omissions/order, authored BMP/GIF import, palette range/ownership, color-key
normalization, live sprite extents, keyed backdrop clipping, shield markers and
exact P03 BMP headers/palette/pixel bytes. These are shared specification-derived
codec tests; they do not establish desktop editor or original-game acceptance.

`AcceptedUnitArtCases` checks accepted UNITS conversion to owned RGBA, exact keys,
full extents, unit/leader markers and baseline preservation. `DesktopAssetArchiveChecks`
restores ordinary/scenario archives without source files, draws their unit pixels
through the playable view, and checks resource publication, removal and return
from a canceled candidate against the renderer cache. `DesktopHotseatFileChecks`
also verifies source-free accepted-graphics restoration and resaving through the
hotseat owner. Terrain and interface-sheet presentation and interactive pixel
acceptance remain open.
`AcceptedCityArtCases` adds all 48 city variant mappings, flags and miscellaneous
sprites, retained city anchors/civilization colors, occupied-airbase placeholders,
exact keys, full extents, baseline restoration and combined unit/city archives.
`DesktopCityArchiveChecks` founds an actual city and checks accepted city pixels,
live refresh, removal, canceled-candidate recovery and cold native save restoration
and resaving without source files. It does not qualify a city editing port.
The Linux `m5-unit-graphics-*` run passed 2,936 native tests (two platform/sink
skips), 653 desktop editor checks, 15 ordinary replay checks and the hotseat file
probe. Root/App formatting verification and root/App/Desktop.Automation Release
builds passed. Compiled source receipts matched the checkout; these are
implementation regressions, not independent original-game observations.

`AcceptedTerrainArtCases` checks every accepted ground/resource/detail and
unambiguous overlay/coast mapping, exact keys and dimensions, immutable pixels,
mixed archives and retained baseline blends/fog/Hills/Mountains.
`DesktopTerrainArchiveChecks` imports through the staged terrain parent and checks
actual drawing, parent Cancel, resource removal, candidate recovery and cold
native save/resave after source removal. These are specification-derived and
implementation regression checks; they do not resolve the P03/S04 bank question.

`MapIconArtCases` checks all twelve P03 map-facing ICONS rectangles, keyed
pixels, malformed-source fallback and accepted cursor/explosion mapping, including
retained grids/disorder/nuclear art, exact keys/extents and snapshot isolation.
`DesktopIconArchiveChecks` draws all eight explosion frames through the owner/view,
imports through the staged improvement parent, checks cache refresh/cancellation
and cold native save/resave after source deletion. These cosmetic frames are
authored test inputs; they do not qualify combat scheduling or original-game art.

`RuleIconArtCases` covers all technology/building/wonder bindings, invalid IDs,
classic and native image registration/precedence and accepted sprite ownership.
`DesktopRuleIconChecks` verifies pinned stock bindings, live staged editor icons,
confirmed imports, source-free native restore/resave, same-report art refresh,
city name preservation and authorized sell callbacks. It captures technology,
wonder and city views; these are implementation regressions, not original-game
observations or qualification of the wider research/encyclopedia UI.

`DesktopSceneChecks` runs with `--editor-checks` against the pinned atlas. It
renders the [desktop scene layouts](../content/asset-format.md#desktop-scene-placement)
at double density under `rule-icons/`. Inspect `hall-*.png` for paired upgrades,
mixed levels and ornaments, `ship-*.png` for partial, ready and launched ships,
and `city-*.png` for each landscape and the crowded panorama. The probe checks
layer bounds, upgrade preview isolation, ship parts and highlights, building
proportions and visible paint after occlusion. These are replacement-art checks.

`ClassicAssetFamilyCases` adds all-family bulk publication, snapshot isolation,
marker retention, unnormalized editor backdrops, scoped ICONS output, real
pixel-overlap traversal assertions, palette/source-region preservation, file
fallback and retained accepted edits after failed output. `ClassicAssetFileTests`
uses native storage to replace a case-alias BMP without backup or cwd changes,
and verifies missing destinations preserve accepted sprites and archived inputs.
These qualify the portable asset/file layer; live desktop integration is separate.

`ClassicPixelEditorCases` verifies source-pixel line paths and endpoint omission,
dots/reentry, captured stroke colors, clipped brush shapes, raw replace and
three-pass swap, keyed undo/redo, shared swatch order, marker/backdrop separation,
fixed-size single/bulk import and cancellation of an independent draft. It uses
explicit expected pixels, not screenshots of the implementation. Buttonless
strokes are rejected; OK conversion and desktop controls are still separate.

`ClassicAssetArchiveCases` covers exact all-family native round trips, oversized
live sprites, marker63, palette/backdrop retention, immutable ownership,
canonical shape/order, malformed payloads and cumulative pixel budgets.
`ClassicGameplayResourcesTests` adds graphics-aware resource restoration and
preservation across wave/folder updates without source files. The desktop editor
probe's `DesktopAssetArchiveChecks` exercises ordinary/native cold resaves,
ordinary media, initial native replay capture/playback and legacy environment
selection. Its unit renderer checks are described above; graphics-edit replay
remains separate.

`ClassicAssetImportCases` exercises filename prefix/parity and whole-path format
precedence, owned preview/palette inputs, unused single-pick cells, fixed-extent
single imports, retained undo, explicit bulk confirmation, current-target refresh,
marker retention and cancellation. Native `ClassicAssetImportFileTests` joins
actual bounded path reads to bulk import and graphics-resource restoration after
source deletion, with no implicit sheet output. Invalid and closed drafts reject
before live changes. These checks do not qualify trusted host ports or UI controls.

`UnitAssetImportHostCases` exercises the actual trusted import command on
ordinary and native scenario owners: current-parent/revision admission, explicit
confirmation, malformed inputs, source failures, callback reentry, all63 sprite
replacement, retained markers/backdrops/other families, cancellation and archive
limits. Ordinary/native replay checks source-free ordered publication and
tampered results/inputs/identities; codec and recorder budgets preserve accepted
effects while refusing an incomplete recording. This qualifies the command and
shared replay path; desktop resource journals and controls remain separate.
The Linux `m5-unit-asset-host-*` run passed 11 focused groups, 2,942 native
tests (two platform/sink skips), and 653 existing desktop editor regression
checks. Root/App formatting verification and root/App/Desktop.Automation Release
builds passed; compiled source receipts matched all 1,774 portable entries and
the desktop probe's 1,701 distinct paths. This is implementation evidence,
not original-game interoperability or a completed desktop import control.

`RuleAssetSourceCases` checks the S04 routing tables and the actual trusted
selection query against ordinary and native scenario rule-editor parents.
Selections retain staged technology category/epoch and names, captured paths,
source cells and the separate current marker row. Tests cover resolved routing
choices, explicit Hills/Mountains deferral, omitted/noneditable rows, disabled improvement zero, stale revisions,
closed/replaced sessions, disposal, parent holds and callback rejection. Repeated
queries preserve world/RNG and perform no file calls. These are selection and
admission checks; they do not establish an asset mutation port or desktop controls.

`AdvanceRuleEditorCases` checks S04 technology-rule drafts, Apply/Cancel, signed
AI-value correction, nominal reference domains, retained Enabled flags, disabled
prerequisite relinking and live dependency usage. Exact CIVILIZE records reimport
through F03; section replacement preserves unrelated bytes and rejects missing
separators or unrepresentable names. This is rule-definition editing, separate
from S03 civilization technology grants. `AdvanceRuleHostCases` adds trusted
ordinary/native-scenario admission, shared editor/gameplay/save holds, correction
acknowledgment and repairable cycles. It verifies accepted read/write/encoding
failures, exact native restoration of live tables and v22 replay without external
files, including tamper rejection. `LiveRuleContinuationCases` qualifies exact
live tables in F06 capsules, repeated saves/autosaves, hotseat movement and source
provider admission. `DesktopAdvanceRuleEditorChecks` drives actual technology-rule
controls on ordinary and native scenario owners, stages all fields/names, tests
stale drafts, whole-session cancellation/close and disabled-cycle repair, and
checks correction notices and small-window access. Real native output preserves
home RULES and writes BAK; encoding failure retains accepted rules and both
failure/backup notices. Nested asset editing remains open.

`UnitRuleOutputCases` checks S04's ordered event unit-name references, exact case,
shared aliases and cascading renames without numeric-selector or action changes.
Real S03 output reads the changed stored names. Exact UNITS rows cover signed-byte
values, truncating movement/HP division and descending ability positions; all 62
nominal rows reimport through F03. Prepared RULES/BAK tests cover all destination
modes and output failure. `UnitRuleEditorCases` adds signed draft loading, numeric
correction, captured/live multiplier behavior, hidden-field retention, abilities
acceptance/cancellation, full flag metadata and all-row publication. Event export
sees changed names before live rules; failure retains edits, with no Loaded gate
or unit damage/movement rescaling. `UnitRuleMetadataCases` covers input rebinding,
fresh table lifetimes, native process versions3/4, canonical definition carriers,
explicit zero overrides, ordinary/scenario/hotseat continuation, native owners,
builtin autosaves and existing save/gameplay replay. `UnitRuleHostCases` adds
trusted ordinary/native admission, exclusive holds, raw choices, clamp notices,
full flag replies, disposal, language capture and zero-multiplier rejection.
It checks ordered event/rule publication with independent failures, aliases,
native media reconciliation, actual native/F06 restoration and mixed v24 replay.
Replay uses captured files and rejects altered output/world/draft/media audits;
retained-memory checks cover both unit outputs and improvement payloads.
`DesktopUnitRuleEditorChecks` exercises ordinary/native controls, independent
field/name drafts, hidden values, full flag replies, correction notices, stale
reload, cancellation/close, small-window access and actual native rule output.
It also captures a renamed aliased wave, rejects oversized media before Apply,
reports independent event/rule failures and resaves captured bytes after source
removal. Nested assets and independent original-game acceptance remain open.

`ImprovementRuleEditorCases` checks all 67 improvement/wonder rows, cost/upkeep
correction, name limits, unchanged first-wonder expiry and live C08 queries with
no immediate world effects. Exact IMPROVE and ENDWONDER output reimports through
F03; ordered replacement preserves surrounding bytes and fails safely on
missing/out-of-order sections. Prepared RULES/BAK outputs retain accepted edits
on failure. `ImprovementRuleHostCases` adds ordinary/native admission, mutual
editor/gameplay/save holds, raw reference rejection, correction acknowledgment,
retained first-wonder expiry and exact native/F06 restoration after output failure.
Mixed technology/improvement replay uses captured file outcomes and rejects
tampered audits; v22 technology-only encoding remains supported.
`DesktopImprovementRuleEditorChecks` drives actual ordinary/native controls,
including hidden/read-only/editable expiry, stale drafts, cancellation, numerical
correction, session holds, small-window access, two-section backup output and
retained edits on encoding failure. Nested assets and independent original-game
acceptance remain open.

`TerrainRuleEditorCases` checks S04's omitted-row mapping, all 256 signed-byte
loads, preserved untouched imported values, all-row Apply, inert resource work
fields, nine numeric bounds and nominal choices. Existing W04 work admission
reads accepted rules without immediate world effects. Exact TERRAIN rows cover
base/resource differences, sentinel abbreviations, signed values, invariant text,
all-row F03 re-import, section boundaries and prepared file destinations/failures.
`TerrainRuleHostCases` adds ordinary/native trusted admission, omitted-row and
raw-choice validation, exclusive holds, stale/cancel/disposal handling, correction
acknowledgment and retained read/write/encoding failures. Untouched imported bytes
and transformation=ImproveInPlace survive, while invalid base work rejects before
acquiring a hold. Exact native and repeated F06 restoration, captured language,
mixed v25 replay, audit tampering and retained-file budgets are covered.
`DesktopTerrainRuleEditorChecks` drives actual ordinary/native controls through
all nine numeric fields, five selectors, both omitted row boundaries, resource and
work-result visibility, retained hidden values, rebuilt names and imported signed
values. It verifies stale/reload/cancel/close behavior, correction notices, shared
holds, small-window access, real native output and retained encoding failure.
Nested asset editing and independent original-game acceptance remain open.

`TribeRuleOutputCases` verifies exact GOVERNMENTS, LEADERS and CARAVAN text,
installed leader values versus source-owned gender and custom-title tails,
minimum padding, signed values and invariant formatting. Empty/repeated/commented
suffixes and raw suffix bytes survive. Cases exercise F03's 254-character reader
window, ordered section search, preserved outer bytes, surplus-row consumption,
short-source rejection, classic encoding failures, full re-import and prepared
home/new/existing scenario output. Host/desktop integration is covered below;
these are authored contract cases, not independent original-game interchange
observations.
Shared token admission also covers blank names, semicolons, @ and surrounding
spaces, with F03 read-back and rejection of structural delimiters/control bytes.

`TribeRuleEditorCases` covers dead/duplicate first-owner lookup, displayed versus
raw-local names, relookup at Apply, owned drafts, name limits, all-row publication,
untouched signed imports and nominal choices. Accepted installed leader state
survives native process round trips and reaches RULES output. CITY cases cover
ordered prefix matching, STOP and empty-name behavior, chunk boundaries, preserved
outer bytes, case-sensitive home selection, absence and failed publication. A
composed CITY/Apply/RULES failure check retains accepted edits; session/replay is
covered below alongside desktop controls. X01 uses bounded title text and atomic CITY
publication instead of unterminated scratch and destructive temporary-file cleanup.

`TribeRuleContinuationCases` qualifies all signed personality bytes, extreme
city styles, scalar-only drift, ordinary/custom/scenario capsules, hotseat
movement and native scenario hotseat autosaves. Real F06 loading and repeated
native/capsule saves retain installed parameters, unit metadata and tribe titles
after generic-title renames. Corrupt digests, wrong block lengths, version
downgrades and metadata without definitions reject before content installation.
Earlier capsule versions retain their layouts. These are contract/regression
checks; tribe command/replay and desktop joins are covered below, while
independent original-game evidence remains.

`TribeRuleHostCases` checks trusted ordinary/native admission, mutual editor and
gameplay/save holds, raw choices, stale drafts, cancellation and disposal. It
checks ordered CITY/Apply/RULES effects, separate output failures, home/absent
outcomes, Unicode export failure and captured language. Accepted signed imports
survive native and F06 continuation. Mixed ordinary and native replay uses
captured file outcomes and rejects altered CITY/RULES hashes, reads, receipts,
world/draft hashes and oversized retained payloads. Native CITY checks resume
from a distinct scenario directory; the fresh native entry's home-directory skip
remains a separate case. Nested assets remain open.

`DesktopTribeRuleEditorChecks` drives actual Linux Avalonia controls on ordinary
and native scenario owners. It checks all row/value selectors, independent staged
names and fields, hidden pending inputs, name limits, retained signed imports,
row discard, cancellation/close, stale reload, mutual holds and small-window
Apply access. Actual native RULES output preserves home files and source leader
tails. Scenario-folder changes exercise home-skipped, absent, written and failed
CITY results alongside successful/failed RULES output. Encoding failures retain
accepted edits and prior files. These are authored contract/regression cases;
independent original-game interchange and browser delivery remain separate.

`UnitSoundEditorCases` covers S04's distinct staged sound routing: fixed identities,
attack-zero gating, capability/domain priority, signed imports, threshold/range
boundaries and the six roles. It checks exact P10 names, source ownership, folder
admission, output failure and sound publication surviving rule cancellation.
`NativeUnitSoundFileTests` exercises actual case aliases, exact WAV bytes, open
readers, same-source replacement and missing/colliding destinations. Host/replay is covered below;
media capture/preview and desktop controls remain separate work.

`UnitSoundHostCases` checks the trusted child under an active unit-rule hold,
revision/session admission, staged sound availability, bounded WAV validation,
parent/child callback reentry and disposal. File successes/failures leave the
parent open, while cancellation leaves accepted sound bytes intact. Ordinary and
native tapes replay actual ports with ordered media callbacks and no external
files. Altered payloads, outcomes and hashes reject; codec and recorder budgets
count selected bytes, including failed/rejected attempts. Desktop media/UI
integration remains open.

`CosmicRuleOutputCases` checks exact staged COSMIC values and right-padding,
first-semicolon suffixes, missing-comment `(null)` without a newline, raw comment
bytes, text-mode newlines and 127-character chunk boundaries. EOF repeats the
last successful chunk; first-read EOF and unsupported NUL/control-Z stop. Shared
replacement observes the consumed source cursor and requires a later separator.
F03 re-import applies normalization independently, including odd food-box rows;
export itself leaves live rules and the draft unchanged. Prepared home/new/existing
scenario outputs retain source/backup policy and prior files on failure. Cosmic
loading, drafts, trusted host/replay behavior and desktop controls are covered below.

`CosmicRuleDraftCases` tests separately retained live/default values, all named
parameter bounds, immutable snapshots, odd food-box drafts, finish/cancel and
closed-draft admission. Real F03 loading covers language/search/home fallback,
normalization, shared reader workspace and closure. DEBUG descriptions exercise
trimming, short-line/EOF/read-failure stops, twenty-two-row limits and long-line
splits. Missing resources and early numeric EOF reject; the final missing row
uses the existing backed cursor boundary. Composed export succeeds/fails without
publishing any cosmic values to the running game's tables.

`CosmicRuleHostCases` checks ordinary/native admission, revision/session/language
validation and shared holds acquired before resource reads. Failed or unexpected
preparation releases holds; aliases cannot reenter Apply. Described rows alone
admit clamped edits. Cancellation/disposal and successful/failed export preserve
the complete world/process image. Reopening reloads resources. Tests cover source
size limits, actual language inheritance, imported live values, mixed ordinary
and native scenario replay, altered read/output/hash rejection, version gating
and resource-byte budgets. Replay consumes captured RULES/DEBUG bytes and file
outcomes without external files.

`DesktopCosmicRuleEditorChecks` exercises actual ordinary/native scenario controls
and RULES/DEBUG resources. It checks saved/default separation, all offered rows,
normalization, validation/clamping, navigation, stale reload, mutual holds,
cancellation, small-window access, native BAK output and output failure without
live world/rule/RNG effects. Missing, short and empty descriptions retain their
resource-defined behavior. `GeneratedContentHomeCases` verifies separate content
and autosave destinations, early path validation, native restore and replay;
the desktop case reads native content from a directory distinct from saves.

`ClassicRuleFileCases` and `NativeRuleFileTests` qualify S04 RULES/BAK source and
destination selection, owned preparation, home-only backup output, new-scenario
fallback and existing-scenario rotation. They cover retained accepted rule edits
on failures, missing/invalid sources, language extensions, exact old bytes, open
readers, filename aliases, missing parents, directory collisions, and unchanged
working directories. Native prepared replacement keeps the previous complete
file on failure. Session/editor warning and error controls remain separate.

`ClassicEventWriterCases` checks S03 §12 exact authored output for every trigger
and action, invariant signed values, wide coordinates, name sources, null/empty
strings, text holes and action ordering. Real S02 re-import demonstrates loss of
Consumed, wildcard re-resolution and negotiation permission changes. Prior file
preamble/trailer bytes survive, including undecodable outer bytes and 255-byte
marker chunks; missing markers, invalid backing and unrepresentable text reject.
These cases qualify the content encoder, not filesystem replacement, desktop
event editing or independent original-game interchange.

`ClassicEventFileCases` checks language-file selection, preparation before
publication, propagated failures and preservation of event payload/Loaded.
`NativeEventFileTests` exercises actual native files: first export, stale backup
removal, exact backup rotation, retained outer content, ASCII case aliases, old
readers, unchanged working directories, malformed input and file/directory
collisions. X01 permits the implemented atomic target replacement; a backup
change is not a multi-file transaction. Editor/UI integration and independent
original-game interchange are not established by these tests.

`ScenarioEventEditorCases` checks S03 accepted drafts for all nine triggers and
recognized actions, stored/live names, unknown-name confirmation, picker domains,
coordinates, ten-location count, sparse Text, deletion and imported actions.
It checks explicit storage limits, pure rejected drafts, retained event handles,
S02 copy aliases on Cancel, retired IDs, sticky clamp acknowledgement and export
failure without rollback. An edited one-shot event runs through the real S02
turn dispatcher. These qualify Core editing under an exclusive owner; trusted
session/replay admission, native media rebinding, desktop UI and original-game
interchange remain separate work.

`NativeEventEditorBindingCases` covers accepted/cancelled graph edits, deterministic
identity collisions, explicit declared audio versus classic fallback, native music,
rejected/stale media selections, empty graphs, edited snapshot round trips and
real S02 one-shot execution. Exact rebind preserves event IDs and sparse aliases.
Authored OC2OWN14/OC2HOT09 envelopes exercise real cold owner restoration and
resaving, with no original content reads. Those wire fixtures do not qualify a
trusted host editor command, replay or desktop interaction.

`WorldControlEditorCases` checks S03 §§2–3's alive human choices, stale selection
rejection, No Human, all eight civilization views, All/Normal view defaults and
the separate reveal shortcut. Full native world/process comparisons protect
turn work, active selections and explored/remembered map layers. Native world
round trips preserve the accepted values; this does not qualify session client
rebinding, native game-owner admission, replay or desktop control integration.

`WorldControlEditorHostCases` covers ordinary/scenario trusted admission, stale
or malformed drafts, old-client revocation, retained movement state and RNG,
No Human and barbarian views, native continuation and private government dialogs
for the new human. Real commands after a civilization-view change preserve the
round owner, while multiple-human contact and hotseat retain turn-owner admission. Replay v20 checks accepted/rejected inputs and altered audits.
OC2OWN13/OC2ONE10 retain former-civilization command and notice history; stripping
the new envelope or damaging the embedded layout rejects. Authorized full-map
observations show actual terrain and entities while ordinary frontend/automation
queries keep their knowledge limits. These tests do not qualify desktop controls.
Completed-round cases return from No Human with editing disabled, re-enable it,
reject ordinary object edits at that boundary, switch humans and resume to native
saveable input. Ordinary and scenario replay cover the same round-boundary edits.

`DesktopEditorControlChecks` exercises actual ordinary/scenario controls: no
implicit human selection, all eight view choices, defaults, Apply/Cancel/close,
stale rejection, small-window access, revealed rendering with filtered player
observations, frontend/task rebinding, retained cursor/round and No Human pumping.
They also cancel and complete control-pause requests, re-enable editing between
rounds, hold world/RNG and script ticks while the editor is open, return to human
play, save/restore both owner formats and preserve unanswered private questions.
Both native owner formats reattach barbarian control and full-map rendering
without executing gameplay. Native desktop files load/resave changed humans,
barbarian views and No Human, then resume its accepted inactive input.
Shared native/browser Lua `player-control-change`
checks release of running/paused interpreters, save metadata with no stale player
authority, preserved scenario grants across native restore and explicit fresh Start.
Original civilization-scoped private recipients do not follow the new human. Browser product
delivery and independent original-game interchange remain outside this evidence.

`WorldDestructionEditorCases` adds S03 §3 groups for cursor whole-stack deletion,
Absent handling, human-membership clearing, descending city removal and actual
elimination/recreation. Real supported-unit loss can suspend the city scan for
Library/government choices; newly published cities outside the retained bound
are left to the final destruction check, with no independent unit purge. Private
reply routing, cancel/timeout behavior, pure pre-execution cancellation, required
failure prefixes and once-only completion use actual lifecycle children. These
are authored composition tests; trusted host and replay coverage is described
below, alongside native pending ownership and desktop controls.

`WorldDestructionEditorHostCases` covers trusted ordinary/scenario admission,
malformed/stale drafts, blocked player/developer/scenario authority, queued
cancellation and execution revalidation. Actual U01 stacks and C01/V01 city and
civilization destruction restore terminal native owners; a real last-settler
check pauses for an espionage pretext and retains prior deletion on cancellation.
Replay v19 checks accepted/rejected inputs, private replies, altered receipts
and targets, and old-version rejection. Native pending capture is covered by the
owner integration cases below.

`LossCheckpointCases` restores U01 basic deletion, whole-stack/cargo/redraw loss
and C01/C09 supported-unit removal against independently decoded native worlds.
The actual V01 check handles surviving cities and last-human defeat. Cases retain
the removed prefix and remaining tails, cover land/ocean/lifted/off-map positions,
compare full world/process/RNG outcomes and remaining effects, and reject malformed
parent/child state. Faulted or disposed operations cannot produce checkpoints.
Existing callers use these explicit operations through their iterator adapters;
destruction lifecycle and native owner-file joins are covered separately below.

`SpyCheckpointCases` restores V06 escape/loss and incident decisions against
independently decoded world/process and RNG images. It checks pending last-settler
loss, delayed captured-type notices, successful relocation/promotion, sentinel
and positive victim counters, private allied/nonallied pretexts, declined/accepted
responses, automatic war/leniency/senate paths, terminal idempotence and malformed
state rejection. Faulted operations preserve their accepted effects and cannot be
captured. Native destruction ownership is qualified separately below.

`RecreationCheckpointCases` restores F05 candidate searches and V01 recreation.
Separately decoded native world/process and RNG images cover candidate slicing,
captured regional counts, signed attempt/choice-epoch wrap, hints, catch-up grants
and their nested Library/government decisions. Retained-world contact cases compare
independent executions through private audiences and technology-help pages, without
repeating allocation or the reset prefix. Initial/completed boundaries, malformed
child bindings and fault/disposal guards are covered. These are typed Core
checkpoints; native destruction ownership is covered separately below.

`EliminationCheckpointCases` covers all V01 lifecycle entry kinds, terminal
idempotence, captured descending bounds, nested foreign-spy incidents and the
separate replies they require. Independent world/process/RNG restoration joins
actual deletion, stack/cargo and city-removal parents to catch-up Library grants,
government decisions and bounded recreation searches. Retained-world contact
restoration compares separate executions. Restore does not invoke the original
restart-entry callback; missing services, mismatched frame/child state and faulty
recreation binding reject. Failed/disposed operations cannot be captured. The
native destruction owner-file join is covered separately below.

`DestructionCheckpointCases` restores the editor's stack, city-scan and final
civilization phases against independent world/process/RNG images. A newly
published city does not expand the captured scan; recreated units survive the
retained stack tail. Session tests retain government, incident, contact and
prepared intelligence prompts, reject changed recipients/choices, preserve
queued cancellation and complete accepted effects once. OC2CON01 roots 4–5 have
independent byte-layout expectations, checksum/truncation/shape corruption and
collection/text/depth limit checks. Elimination checkpoint cases also pass their
saved frames through the codec before restoring.

`DestructionEditorNativeCases` round-trips queued, private waiting/accepted and
bounded-search destruction commands through both native owner formats. Tests
retain scenario authority, player automation, rate holds, delivery queues and
submission cursors; restoration runs actual removal/incident/recreation services.
Corrupted children, mismatched request bindings and older-version reinterpretation
reject. Replay starts at queued, waiting and accepted boundaries. Desktop file
checks additionally load and resave four pending destruction boundaries and use
the restored private interaction controls.

`DesktopDestructionChecks` exercises both editor actions on ordinary and native
scenario owners: explicit selection/confirmation, discarded drafts, stale revision
rejection, small-window reachability, pure queued cancellation, complete stack
removal and civilization cleanup with a refreshed picker. Actual private incidents
restore into the same desktop dialog; closing the editor preserves accepted work,
and replies/cancellation compare exact world and RNG against the restored owner.

`UnitCreationEditorCases` adds five S03 §4 groups for the 62-type selection domain,
obsolete/prerequisite overrides, the owner-picker/retained-owner distinction,
unrestricted U01 placement, nearest-home retention and capacity failure. Actual
contact children delay Veteran, survive state restoration and retain earlier
creation on cancellation, timeout or presentation failure. Tests also cover stale
tokens, malformed parent/child bindings, prepared prompt validation, wrong-seat
replies and once-only terminal effects. Child state uses the existing bounded
native contact codec; these checks restore the operation against its retained
world and compare separate test executions. They do not establish a durable
unit-editor owner file, production trusted command, desktop workflow or replay.

`UnitCreationEditorHostCases` adds production ordinary/scenario admission, queued
cancellation, stale drafts, unavailable client authority and execution revalidation.
It exercises actual U01 creation with retained inactive owners and unrestricted
placement, truthful capacity failure, contact decisions and post-contact Veteran.
Terminal native owners restore exact world/process/RNG and command results;
replay v18 covers accepted/rejected inputs, private replies and tampered receipts
and requests, with earlier-version rejection. The host checks now admit pending native capture; the independent restore checks
are described below. No desktop unit-creation control is claimed by these tests.

`UnitCreationEditorNativeCases` covers OC2ONE08/OC2OWN11 queued, cancelled,
waiting and accepted-reply boundaries against independently restored owners.
It compares world/process, both random streams, notices, command results and
frontend/automation deliveries. Actual intelligence, audience and gift submenus
restore before and after each reply without allocating another unit or applying
Veteran early. Shared rate holds survive creation; malformed parent/child/prompt
bindings and older-version reinterpretation reject. Native-scenario replay starts
from queued creation, a waiting prompt and an accepted choice/cancel.

`DesktopUnitCreationChecks` exercises the actual Create units controls in ordinary
and scenario views: prerequisite/obsolete filters, owner/type/Veteran preferences,
pure cancellation, stale drafts, small-window access, capacity feedback and actual
contact choices/cancellation. Independent native-owner restoration attaches a new
desktop view and compares the exact prompt, resulting world and both RNG streams.
MapProbe's `--single-player-file-checks` additionally writes and loads ordinary
`.oc2save` files at queued, waiting and accepted choice/cancel boundaries, resaves
before execution, then completes through the real desktop controls. Scenario
coverage here is native engine-envelope restoration and desktop attachment, not
the optional scenario desktop file wrapper. Screenshots and identity receipts are
authored regression evidence, not independent original-game observations.

`TerrainEditorCases` covers S03 §4 with all 128 feature combinations, pollution
counter wrapping, visible-only memory updates, irrigation chains and retained
preparation, all 121 original/target terrain pairs, edge-neighbor landmass minima
and the 63 fallback. It also checks malformed chains, city/airbase admission,
stale/disabled/busy owner access, unchanged RNG, native ordinary/scenario restore
and replay v17 tampering. Imported opaque terrain markers clear on replacement
and remain part of the native/replay file-state audit. `DesktopTerrainEditorChecks`
exercises ordinary and scenario views, read-only drafts, Cancel, stale rejection,
repeat across close/reopen and full ocean/land conversion. These authored checks
are separate from independent original-game interchange evidence.

`ScenarioModeCases` adds four S03 §7 groups for confirmation and retained cheat
preparation, case-sensitive home comparison, folder admission and output failure,
native restoration, isolated replay and v16 mixed-input codecs. It checks mkdir,
open/write/close failures without rolling back the published directory or writer
preparation. Replay rejects altered world/file hashes, results and output digests.
`DesktopScenarioModeChecks` drives actual confirmation, cancellation, invalid and
existing names, stale drafts, native folder/SCN output, absent parents and mode
reactivation after disabling editing. Recorded folder paths never authorize I/O.
These authored checks do not establish independent original-game interchange.

`ScenarioExportCases` covers trusted enabled/idle admission, F06 knowledge and
flag preparation, retained effects on open/write/close failure, omission of saved
events, unchanged RNG, native owner restoration and classic codec round trips.
A custom-rule ordinary game can export and then save/load its rule continuation;
the temporary export marker clears, while active scenario rules remain excluded.
Replay v15 verifies actual output and independently restored world/process/RNG,
requires isolated storage, preserves mixed save/editor inputs and rejects
conflicting export/continuation flags and older-version reinterpretation.
`DesktopScenarioExportChecks` drives the real export button with controlled
picker replies and native `.SCN` writes. It checks duplicate selection, paused
pumping, cancellation, stale revision rejection and disposal during selection.
Desktop replay exercises successful and failed exports with no filesystem provider
and verifies that the recorded external path is never recreated.
These are authored integration checks; native OS picker qualification and
independent original-game interchange retain their separate acceptance gates.

`ScenarioEditorCases` adds six S03 §7 groups for signed numeric conversion,
calendar refresh, names/flags, exact owner/reveal/cover mutations, actual wonder
availability consumers, trusted admission, owned inspections and native owner
restoration. Classic export checks compare the live scenario parameters and
byte-stable decoding; they are self-round-trip evidence, not original-game
interchange. Replay v14 preserves mixed older inputs and rejected/stale requests,
and detects tampered receipts/world results and earlier-version reinterpretation.
`DesktopEditorScenarioChecks` uses the real parameter scope in ordinary and
native-scenario owners: draft/repaint immutability, Apply/Cancel, stale reload,
signed storage, special rules, all objective slots, reveal/cover and unchanged
RNG. It runs under MapProbe's existing `--editor-checks` mode and writes screenshots
and the shared desktop editor identity receipt. Event and rule/asset editors
remain separate work.

`GovernmentSelectionCheckpointCases` covers V02's retained selector and actual
rate child for S03 force-government editing. Restricted/all choices, normalization,
prepared names/reports, hold submenus, city previews, preference-write failures,
cancellation and tutorial ordering restore against independent world/process/RNG.
Direct rate decisions also retain legacy player-phase and explicit parent routing.
Draft round trips include imported multiple holds and negative prepared luxury.
Malformed snapshots, changed live rates, reentry, fault and disposal are checked.
Trusted editor admission, pending native owners, replay and desktop force-government
controls remain separate work; these are authored regression fixtures.

`GovernmentEditorHostCases` adds actual ordinary/scenario trusted admission,
execution revalidation, all seven human government choices, AI no-op, queued and
chooser cancellation, Fanatics conversion, actual rate/hold choices, tutorial and
preference-output failure. Shared editor/player holds survive within the owner;
terminal native saves preserve command results and world/process/RNG. Replay v13
covers accepted/rejected inputs and retained failure prefixes with matching output
services, rejects tampered admission receipts and earlier-version reinterpretation,
and preserves earlier civilization name-field encoding in mixed tapes. Pending
native government state, durable holds and desktop controls have separate
coverage below.

`GovernmentEditorNativeCases` covers OC2ONE06/OC2OWN09 queued commands,
pre-execution cancellation, waiting and accepted government/rate/hold choices,
private automation replies and delivery queues, retained prepared names, exact
cursors after rejected submissions, cancellation and preference-output failure.
It compares independently restored world/process and both RNG streams, starts
replay inside each submenu, and rejects malformed selector/rate state and older
version reinterpretation. Shared holds persist after cancelled ordinary rate
editing, both at settled input and alongside pending technology/research commands.
These are authored fixtures; desktop controls and hotseat hold persistence have
separate coverage.

`NativeHotseatRateHoldCases` covers OC2HOT07 shared holds chosen through actual
rate dialogs and retained after cancellation. Generated and native scenario owners
restore with optional player automation, cross two handoffs and apply rate edits
under the same holds. Enabled scenario authority and waiting/accepted host events
retain holds, private access and world/process/RNG. Malformed flags, empty holds,
older-version reinterpretation and truncated/trailing tails reject; imported
full-width signed multiple holds round-trip without normalization. Pending
ordinary rate commands have separate coverage below.

`NativeHotseatRateDialogCases` covers OC2HOT08 queued startup, all waiting and
accepted hold/tax/science/luxury choices, cancellation before and after capture,
frontend and player-automation ownership, generated/native/authority games,
retained prompts, changed live-rate rejection and subsequent handoff. Codec round trips are byte-stable; native
restoration waits for private authentication. Malformed prompts,
competing event flags, earlier-version reinterpretation and truncated/trailing
tails reject. Desktop hotseat file checks exercise every submenu; shared native
and browser automation tests join frontend rate decisions with paused scenario
steps. These are authored regression tests, not original-game comparisons.

`SinglePlayerRateDialogNativeCases` covers OC2ONE07/OC2OWN10 queued, waiting
and accepted ordinary rate commands, including all hold/tax/science/luxury menus,
frontend/automation ownership, cancellation, retained private queues and exact
cursors. Independent world/process/RNG comparisons check subsequent actions,
changed-live-rate rejection and native-scenario replay starting within each menu.
The restored action still handles a pending outcome once; saving inside that
separate outcome tail remains excluded. Malformed prompts, version downgrades
and truncated/trailing images reject. Desktop single-player file checks restore
ten waiting/accepted submenu cases without source directories, resave unchanged
engine state and cancel through actual controls. Shared native/browser Lua tests
restore an automation-owned rate command and complete its step exactly once.
These are authored regression tests, not original-game evidence.

`ResearchCompletionCheckpointCases` covers V03 §9's ordinary completion before
and after research selection, nested goal/Help/reference/path choices, actual
Great Library/government and emissary children, progress-preservation mode,
Future Technology rollover and terminal idempotence. Restored fixtures decode the
world/process and both RNG streams independently; they preserve changed live
rules and retained child operands, committed effects and failure messages.
Malformed child/call/phase state, recursive callbacks, faults and disposal reject.
These core continuation checks do not qualify a desktop completion command or
pending native owner envelope.

`ResearchCompletionSessionCases` adds private prepared completion prompts: initial
and next research choices, nested goal/Help/reference/path pages, Great Library
and emissary children and final government decisions. Independently restored
world/process/RNG retain offered choices and text despite changed definitions.
The session rejects foreign/stale replies and explicit None; nested cancellation
returns to its owning dialog and government cancellation declines. Queued
cancellation has no effects, committed grants survive presentation failures,
terminal results are idempotent and malformed prompt state rejects. Intelligence
restoration uses a direct-core branch fixture, not ordinary session admission of
an unoffered option. Trusted host and terminal replay coverage follow below;
pending native owner and desktop coverage follow below.

`ResearchCompletionHostCases` exercises the trusted editor port against real
ordinary/scenario gameplay owners: disabled/busy/stale admission, absent client
capabilities, execution-time revalidation of completion/choice/technology commands,
queued cancellation, ordinary initial and next research, Help/goal navigation,
accepted/declined final government,
actual Great Library/emissary grants and Future Technology rollover. Terminal
owners restore exact results and world/process/RNG. Replay v12 round trips,
older-version rejection and tampered admission receipts/inputs are checked.
Pending native completion and desktop coverage follow below.

`ResearchCompletionNativeCases` covers OC2ONE05/OC2OWN08 queued/cancelled commands,
initial/next research and every nested goal/Help/reference/path boundary, final
government and actual Great Library/emissary grants. Waiting and accepted replies,
automation deliveries, exact cursors and existing scenario authority restore
against independent world/process/RNG objects. Changed rules and lost wonders do
not rebuild already prepared pages or repeat grant effects. Corrupted identities,
source, phase/child state and older-version reinterpretation reject. A higher-
difficulty ordinary fixture preserves its filtered choices and an accepted offered
identity despite later rule changes. Full native
scenario replay can begin from pending completion, including grants and accepted
cancellation. Desktop completion controls have separate coverage below; these are
authored regression fixtures, not independent original-game qualification.

`ResearchSelectionCheckpointCases` covers V03 §§5–6 and S03 §6 forced selection:
initial/pending/terminal restore, every nested goal/Help/path boundary, unchanged
recommendation/RNG, accepted stale offered choices, malformed snapshots, callback
reentrancy and retained failure effects. Session cases route AI-civilization
choices to the editor participant, reject foreign/stale replies and retain
prepared reference text across changed rules. Independent world/process decoding
supports continuation comparisons; these are authored regression fixtures.
`ResearchEditorHostCases` adds actual single-player admission, disabled/busy/stale
rejection, absence from player/developer registries, pre-execution cancellation,
forced human/AI choices, Help/goal navigation, explicit None, unchanged
beakers/knowledge and retained recommendation RNG. Completed ordinary/scenario
native owners and full native-scenario replay are checked, including version 11
codec round trips and older-version rejection.
`ResearchEditorNativeCases` covers queued/cancelled commands, all chooser and
nested goal/Help/reference/path boundaries, accepted choices/cancellations,
retained prompts across changed rules, automation deliveries, exact frontend
cursors and existing scenario authority. OC2ONE04/OC2OWN07 round trips continue
with identical world/process/RNG and command results. Malformed records and
older-version reinterpretation reject; native-scenario replay can start while the
edit is pending.

`TechnologyEditorCases` covers S03 §3 with actual V03 children: enabled options,
individual add/remove, all 100 grants, FutureTech switching and retained count
semantics, Barracks effects, bulk checkpoints before/after Future Technology,
Great Library government decisions, malformed checkpoint rejection, presentation
failures and private session routing. Native world/process/RNG codecs provide
independent continuation objects; this is authored regression evidence, not
original-game capture evidence.

`TechnologyEditorHostCases` adds trusted admission and owned inspection, exclusion
from player/developer command registries, queued cancellation, actual Library and
emissary replies, cooperative bulk add/remove, terminal native owner restoration,
replay v10 and version gating.

`TechnologyEditorNativeCases` covers queued/cancelled edits, waiting and accepted
Library/emissary replies, automation delivery queues, existing scenario authority,
bulk saves before/after Future Technology and real foreign Barracks effects.
Ordinary and native-scenario owners round-trip through OC2ONE03/OC2OWN06 and
continue with exact world/process/RNG, notices and command results. It also checks
malformed native state, prepared intelligence reuse and replay starting from each
pending boundary.

`DesktopEditorChecks` and `DesktopEditorTechnologyChecks` exercise the technology
scope under `--editor-checks`: enabled/known/prerequisite labels, pure drafts and
small-window repaint, stale rejection, actual Gunpowder/Barracks effects, single
removal, bulk add/remove and refreshed Future Tech labels. Real Great Library
and emissary prompts run through the desktop dialog; native scenario saves restore
the same decision without reapplying effects, and desktop replies produce the
same world as uninterrupted execution. These authored fixtures are graphical
integration evidence, not original-game comparison evidence.
`DesktopEditorResearchChecks` adds the explicit research action, pure civilization
selection, stale drafts, forced human/AI private choices, goal/Help/reference/path
navigation, cancellation and explicit None. It restores ordinary and scenario
owners at the chooser or nested Help through normal desktop attachment, then
compares actual replies, world/process/RNG, knowledge and beakers. Closing clears
the editor draft without cancelling its live choice; terminal receipts refresh
the displayed research after command retirement.
`DesktopEditorCompletionChecks` adds normal completion for current or absent
research, small-window access, pure selection and stale rejection, ordinary initial
and next choices without None, nested Help and final government. Actual desktop
attachment restores ordinary/scenario saves at each of those boundaries; replies
produce identical world/process and both RNG streams. Terminal receipts refresh
knowledge, research and cleared beakers. `DesktopEditorTechnologyChecks` also runs
actual Library/government and emissary completion children through save/restore
and the desktop reply controls.

`DesktopEditorGovernmentChecks` exercises the civilization-scope action, owned
government/human labels, pure drafts and small-window access, stale rejection,
all seven choices, actual Fanatics conversion, rate/hold submenus and tutorial.
Ordinary/scenario saves at the government chooser and each submenu reattach to
the same private dialog and finish with identical world/process and both RNG
streams. Closing the editor preserves its live decision. Chooser/rate cancellation,
Anarchy/Democracy, AI no-op and preference-output failure use actual controls;
terminal receipts refresh the label and distinguish retained effects. These
are graphical integration fixtures, not independent original-game evidence.

`CivilizationEditorCases` covers S03 §§3,6's direct civilization and turn stores:
all 128 treaty checkbox combinations with both initial-history variants,
bilateral cascades versus unilateral Vendetta/Embassy, numeric narrowing and
treasury clamping, all 64 contact clocks, local knowledge copying without grants,
tribe-rule gender propagation and turn/date conversion. These mutation-owner
tests do not qualify desktop civilization drafts, host/replay admission or
original-game interchange.

`CivilizationNameEditorCases` covers S03 §6's explicit materialization/title-reset
prefix, all inherited/custom combinations, shared-tribe flags, repeated preparation,
23-character Unicode and rejection domains, native preparation/accepted-name
continuation and replay v9. The graphical probe verifies that selecting the
operation is pure, beginning it commits preparation, Cancel retains that prefix,
and accepted text and small-window scroll access work through actual controls.

`CivilizationEditorHostCases` adds disabled/busy/invalid/stale admission, owned
inspection purity, actual accepted operations, native world/process restoration
and replay v8 receipt/world/process divergence. The editor probe also drives
civilization treasury Apply/Cancel/Close, treaty flags and cascades, gender rule
propagation, stale revisions, world turn input and a smaller treaty-draft layout.

`WorldObjectEditorCases` covers S03 §5's direct unit/city edits: byte/short
conversions without implicit gameplay recalculation, live home-city and rule
eligibility (including home slot 200 and rejection of sentinel slot 255),
Palace-preserving building copies, wonder-location removal, and
rejection of changed owners, deleted/reused slots and replaced worlds. These
mutation-owner tests do not qualify editor command authority, desktop draft
Apply/Cancel, the other S03/S04 operations or original-game export compatibility.

`WorldEditorHostCases` adds single-player editor authority, confirmation/password
admission, busy/stale rejection, report invalidation, native owner round trips and
version-7 replay audits. The desktop probe drives actual Avalonia drafts against
the game owner and writes rendered screenshots plus a compiled-source identity:

```sh
python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/desktop-editor-compositor.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts \
  build/test-results/desktop-editor --editor-checks
```

`HotseatHandoffCases` checks N04's retained password and view handoff independently
of a desktop owner. Classic/native round trips preserve signed introduction
words, including the distinction between 1 and 2. Password mismatch/cancellation,
first-city selection after ownership/deletion changes, cityless players, outgoing
cursor failures and restoration at each phase retain their prescribed effects.
These checks do not qualify frontend concealment, participant reassignment, the
hotseat round loop or complete HOT save/resume.

`HotseatTurnEntryCases` joins actual global resets, retirement and V08 reports to
the N04 opening and all four S02 passes. It checks captured human counts against
roster/actor changes during reports, unchanged participant storage, Hall failures,
warning/end ordering and the selected all-humans-dead exit after a roster change.
Real Session routing keeps a nested technology decision private to its recipient.
These are turn-entry integrations; they do not establish desktop handoff privacy
or a restorable native hotseat owner.

`HotseatRoundCases` drives real N04 round segments, retained handoffs, city and
post-city upkeep, AI passes and human input. It covers two human seats, separate
participant storage, signed/unsigned actor and resume behavior, timer cleanup
after a limit change, password cancellation and fail-closed concealment. A real
Session command finishes at the handoff boundary; its queued successor is cancelled
by the outgoing-seat barrier before its factory runs. Further cases preserve
started effects, reject queued reply handoff, revoke all outgoing controllers and
restore waiting private scenario choices under a later binding. These are headless
owner/authority integrations, not graphical cache concealment, Lua task resumption
or native hotseat save/replay evidence.

The same fixture now queues human/AI round segments through the host-owned runtime
lane with no frontend at all. It checks private retirement notices, hidden round
effects/results, recipient revocation/rebinding, queued reply barriers, and seat
reassignment before or after a prompt. A player cannot submit the private host
descriptor or interrupt a round through an unrelated command. A real S02 turn
event keeps its explicit recipient and commits its treasury effect once. These cases do not
yet qualify the complete hotseat player-command graph or desktop presentation.

`HotseatSessionCases` now joins the shared gameplay graph to that lane. Two
authenticated seats execute movement, fortification, city rename/preparation and
rates; outgoing frontend/automation capabilities are revoked before the second
seat is bound. Private revolution choices and accepted replies exclude round
advancement. N04 handles pending outcomes after movement and preserves another
human's game. AI upkeep runs without a frontend under the real presentation scope;
password cancellation never binds an incoming controller. Single-player owner
checkpoint/replay regressions remain in the shared suite. `HotseatDepartureCases`
joins actual V08 reports and V01 removal to Quit/Retire, covering cancellation,
both kill policies, the final-human close branch, live report-time actor/mode
changes, Hall/redraw failures and continued input by the next seat. A foreign-spy
loss inside removal executes its nested restart and Library technology grant;
the nonlocal recipient does not receive a government prompt. Native world-record
v3 preserves the departure latch while v1/v2 remain compatible. Graphical
concealment, setup, native hotseat owner persistence
and HOT interchange remain open.

`HotseatOptionsCases` covers N01's local option wizard and its actual N03 setup
timer child. It checks distinct Back transitions, cancelled advanced choices,
accepted-rule and acceleration retention, premade topology defaults, random
sampling laws, multiplayer preference/live-state differences, fixed/custom
timers, autoplay toggles and retained/missing custom text. These candidate-level
checks do not qualify N04 participant selection or desktop hotseat startup.

`HotseatRosterCases` joins N04's count/tribe retry loop with real N01 local
selection and password checks. It covers preceding-player cleanup, count retries,
claimed colors, ordinary/custom names and titles, style cancellation and safety
limits, password mismatch/cancellation, retained prefixes on resource/session
failure, and successful roster return after opponent cancellation. Opponent
tests distinguish captured human count from membership and tribe-row cleanup
from civilization ownership. Existing handoff cases exercise the shared password
comparison. World generation, desktop launch and saved-game roster entry remain
separate integrations.

`HotseatScenarioCases` exercises selected custom rules through private F06 load
messages, S01 preparation and final N04 selection. Native restore retains exact
world/RNG, rules and consumed events across two handoffs; rule-bound autosave
loading retains its separate F06 semantics. Missing rule references/archives,
unsupported scenario-variable schemas and cancelled decisions preserve the
previous owner. `run_hotseat_desktop.py --native-save --custom-scenario data`
exercises graphical entry and continuation without source files;
`--custom-scenario hooks` uses the automation-capable launcher for pure Lua rules. These are
specification-derived regressions, not original-game interoperability evidence.

`HotseatWorldEntryCases` joins actual options, roster, W02 generation, F05/V01
creation, balancing/research and acceleration. It covers generated/custom and
classic premade worlds with multiple human starts, unique controlled-choice
identities across retries, retained setup effects, chooser cancellation, sound
failure and cancellation before generation. Reusing a contaminated runtime with
the same inputs reproduces accelerated gameplay and RNG consumption. Successful
creation releases its world pin and leaves controllers unbound. These are
specification-derived checks, not original-game observations or desktop launch,
scenario/save-entry, timer scheduling or hotseat persistence evidence.

`HotseatSessionStartCases` checks N01's startup through the actual session
constructor: signed ShowHumanStarts settings, Chieftain, current versus saved
resume state, later turns, all human contact pairs, unchanged knowledge channels
and unrelated treaties. Double movement uses the live option, handles previously
transformed tables and leaves existing movement counters and sea/air definitions
alone. Actual handoffs do not repeat startup. A generated world passes through
real N04 setup, N01 beginning and the first two authenticated human input phases,
with outgoing controller revocation. Desktop cache concealment and saved-game
owner restoration still require their own evidence.

`HotseatGameCases` drives generated worlds through the trusted owner, actual
commands, N04 handoffs and HOT file writers. Coverage includes founding and
automatic continuation after handled input, full-roster saves/autosaves, stale
controllers, private host events and foreign-recipient commands, password and
reply retries, pending-command rejection, timeout withdrawal, return access,
failed candidates and failed concealment/view preparation. Candidate failure
leaves a separate active game untouched. Stop works at input, handoff and private
access boundaries. These specification-derived headless checks do not qualify
desktop cache concealment, scheduled timers, scenario/load entry, joining,
automation task resumption or native hotseat persistence/replay.

`SinglePlayerSpaceshipCases` loads authored ordinary saves through the full owner:
launch decline/retry, standard and scaled custom flight timing, human/rival arrival,
ordered ending reports, Continue/End, Hall output failure and exact saved-byte
replay. `FoundationProbe --desktop-spaceship INPUT OUTPUT human|rival` prepares
the corresponding native fixture from a generated save, retaining its world and
opponents. The human ship is ready to launch in 1970; the rival ship is already
in flight and due in 1971. These are near-outcome integration inputs, not original
captures or complete from-start spaceship games.
`run_single_player_automation.py --spaceship human|rival --record-replay` exercises
the actual desktop controls and isolated loaded replay; add
`--continue-after-outcome` to play another round after the ending. The selected Lua
task remains idle in these manual-input cases. Use the existing Xvfb wrapper,
content/save/probe/output and optional desktop automation adapter arguments.
The driver verifies that Hall output and eligible autosaves use the selected
storage root. An immediate rival ending precedes resumed human upkeep and has no
autosave; continuing that game reaches the ordinary autosave boundary.

`SinglePlayerConquestCases` authors a two-city encounter on generated terrain and
loads it through F06. Normal movement joins combat, capture, last-rival elimination
and conquest reports. Defended and undefended cases exercise End and Continue,
casualty/elimination records and isolated owner replay. The native driver accepts
`--conquest defended|undefended --record-replay`, with optional
`--continue-after-outcome`; the probe's fixture command is
`--desktop-conquest INPUT OUTPUT defended|undefended`. The defended path first
defeats the garrison, then enters its city. After End game, the public observation
must release its input-required signal so the desktop can pump final round cleanup.
These authored encounters are not complete from-start conquest games.

`SinglePlayerDefeatCases` reverses that encounter: the AI owns the Armor and the
human owns its target city, with either a Warrior garrison or no defender. The
authored encounter sets war, vendetta and hostile attitudes; war alone does not
satisfy A04's human-target attack predicate. The human declines emissaries,
ends turns and answers retained decisions; ordinary AI assessment and
movement must choose the attack and capture or destruction. The full owner checks last-city
loss, elimination history, casualties, ordered defeat reports, unconditional quit
without Keep playing, settled save and isolated exact-byte replay. C09 leaves
stored census totals for later refresh, so the assertion uses actual owned cities.
The native driver accepts `--defeat defended|undefended --record-replay`; its
probe command is `--desktop-defeat INPUT OUTPUT defended|undefended`.
These inputs are authored AI/capture/outcome integration cases, not original
observations or games played from initial settlement.

`SinglePlayerNuclearCases` exercises G07 through a loaded full owner and normal
`unit.move`: empty-city U02 delivery and defended-city U06 delivery each run with
and without SDI. Shared checks cover missile/garrison deletion, unchanged city
ownership, population halving, pollution accounting, nuclear treaty effects and
exact saved-byte replay. Interception preserves terrain and population while
still removing the missile. The native driver accepts
`--nuclear defended|undefended|defended-sdi|undefended-sdi --record-replay`;
the probe uses `--desktop-nuclear INPUT OUTPUT MODE`. Shared fixtures declare
custom missile rules; native fixtures use selected classic text data. These are
authored delivery encounters, not independent original-game observations.

`G04.generated-play-recorded-commands` replays four generated human/AI rounds on
flat and cylindrical maps, including founding, production choices and retirement.
At each command it compares classic save bytes and a retained-state projection:
U03 path goal/cost cache and inputs, C06 opening stock/category and wonder notices,
cached unit totals, outcome/phase flags, token counters and both RNG states. The
replay adds pure player observations between steps. Nonempty path costs and positive
opening stock are required so those checks exercise actual retained values.
`G04.generated-play-failure-prefix` also verifies this projection stays unchanged
after a stopped session rejects another command. The projection supplements classic
saves; it is neither a restorable full-engine checkpoint nor original-game evidence.

`S02.dispatch-*-restoration`, `S02.trigger-*-restoration` and their checkpoint
boundary/validation/diagnostic groups exercise local event continuation over a
matching retained world. They compare uninterrupted/restored world bytes, retain
prepared text after source edits, avoid repeating money/media/random draws, continue
wildcard technology scans and live city-name lookup, and preserve failures across
completed dispatches. Unsupported nested creation/terrain/destruction children and callback-backed city names
reject capture. These checks do not establish desktop save/load of pending classic
events. The Session adapter checks distinguish completed core execution from an
already published completion effect, retain private text routing and exercise
choice/cancel/timeout continuation. `TurnEntryCases` restores all four admitted
passes without repeating global advancement, human-wonder snapshots or the event
admission gate; prior diagnostics and terminal quit state survive. The round case
restores the active event segment and reaches human input without repeating round
entry, money or completion effects. The native-owner groups below join these
local APIs with OC2OWN02 command/interaction identities and accepted-input queues;
other parent continuations remain outside that profile.

`V03.government-checkpoint`, `V03.grant-*-checkpoint`, the grant checkpoint
guard/validation groups and `V05.emissary-checkpoint-diagnostics` restore actual
V03/V05 choices over separately decoded world/process and RNG images. They
preserve advance/count prefixes, first-discovery state, Library recursion,
prepared government/speaker data, intelligence retries and failure messages.
Acceptance continues against live post-choice state. Capture is refused inside
callbacks and after failure/disposal; malformed state is rejected before mutation.
These local regressions are now joined by `ScenarioGrantCheckpointCases` through
S02 dispatch/trigger and the OC2OWN03 native owner codec. Pending and accepted
choices, cancellation/stop, recursive Library grants, later event text, exact
world/RNG state, prepared intelligence, malformed metadata and producer-free
replay are covered. The native scenario driver's `--scenario-grants` mode joins
the nested Library government choice to desktop save/load and fresh-process
replay. It requires a generated source save containing an owned city, a separate
city-owning civilization that retains the second copy of the advance, and
`--scenario-scripts --record-replay`. The probe authors the V03/S02 input with
`--desktop-grant-scenario`; it is not an original-game observation. The driver
checks the version 3 pending image, identical restored prompt and checkpoint
(except the completed scenario tasks' rebased captured monotonic clock),
version 2 later text, version 1 settled owner and equal final gameplay observations.
Queued grant replies remain owner-level coverage: ordinary desktop event replies
advance immediately. Graphical emissary/intelligence and other nested mechanics
remain open.

The unified local gameplay factory is exercised through actual movement contact,
recursive scenario creation/contact/Library grants, capture and automatic AI
production. Its content and presentation fixtures do not replace gameplay
children. These native cases qualify construction and continuation ownership;
desktop content/presentation binding and complete generated games remain open.

Player-notice cases verify observer privacy independently of command ownership,
same-seat snapshots, delivery before command failure, retained snapshots, bounded
history, revocation/reassignment and new-session isolation. Actual V03 acquisition
and government continuation use the desktop research presentation adapter. Native
input checks inspect its rendered completion notice and clear history on reload.

Emissary presentation cases run real V05 reception through Session with a
different command initiator and receiving player. They cover acceptance,
refusal, cancellation, retained prompts, per-observer focus, installed attitude
text, nuclear/vendetta disclosures, reset and notice failure after publication.
The default desktop research graph binds this adapter, but its authored world
has no foreign civilization; generated-game diplomacy UI acceptance remains open.

Shared city-pass cases compose actual food, full recalculation, production,
retirement, mood, research, pollution/upkeep, terrain goals and A08 postprocessing.
They cover descending multi-city processing, support charged to newly created
units, removed-city cleanup bypass, human/AI admission, private research with a
different initiator, presentation failure and disposal. Production creation waits
for actual W03 contact and S02 text before veteran initialization and the city
tail; disposal retains its spent shields and created unit. These cases do not
qualify generated desktop games or full civilization-round scheduling.

Shared civilization-upkeep cases add actual recovery, diplomacy, assessment,
finance and spaceship tails around that city pass. They verify human/AI execution,
normalization before recovery, census after diplomacy, delayed autosave, private
population acknowledgment, report fallback, presentation/save failures and disposal.
Upkeep admission remains the round scheduler’s responsibility; these checks do
not establish full generated rounds or desktop game acceptance.

Shared round cases now join that upkeep with actual global/outcome/scenario entry
and human/AI movement. They cover ascending live eligibility, barbarian-first
order, repeated rounds, ordinary and scenario-style resume, dead resume targets,
local view/timer preparation, private tutorial decisions and real player commands
between input segments. Casualty snapshots, required tails after presentation
failure, inactive fallback, stop gates and disposal retain their distinct prefixes.
These are specification-derived composition checks; complete generated games and
general desktop command/presentation acceptance remain open.

`HumanInputStateCases` compares uninterrupted and restored F04/U04 input yields
using actual orders, selection and round children. It covers changed live selection
and pool bounds, the cumulative automation limit, idle/active waits, city-window
reset, stop cleanup, normal/fallback round scans and retained failure diagnostics.
Restore construction and unanswered polling must not repeat focus, upkeep or
orders. Capture rejects an active segment or a nested mechanic decision. These
are local continuation checks over a matching in-memory world, not full save/load
or original-game comparison evidence.

`SinglePlayerInputStateCases` extends that boundary through the full session graph.
An authored matching first-input world is installed in a fresh fixture, preserving
the accepted-command latch; the next advance is compared with uninterrupted play.
Checks cover unhandled input, accepted fortification, declined player choices,
queued replies, rejected commands, reentrant capture, invalid metadata and the
actual native scenario owner's pending/answered private choice. The fixture copies
only the known fields changed by its first-input prefix; it is not a world decoder.

The general native launch now has a separate input driver,
`tools/dotnet/run_generated_desktop.py`. On selected classic text data it starts
actual generated flat/cylindrical games, names and founds a city through retained
dialogs, prepares city information, completes four human/AI rounds, saves and
closes the native window. It binds compiled sources, artifacts, reporting tools
and selected content in its receipt, and captures the starting map/city dialog.
With `--until-end`, the same driver requires a normal handled outcome, records
all prompt specifications/replies, and retains the initial save plus every settled
round under `<output>.saves/`. `--rounds` sets the guard (default 1000 with this
mode, otherwise four). It preserves a progress receipt and, on failure, the last
observation, decisions and screenshot. The human policy founds one city and then
ends turns, choosing each prompt's declared default or first offered choice;
this exercises the ordinary engine without supplying gameplay children or
shortening the calendar. A reached round limit is a failure, not a completed game.
Classic saves are settled file snapshots, not serialized RNG or continuation state.
`--resume SAVE` loads a chosen checkpoint through the graphical launcher with an
explicit fresh seed. Its receipt labels it a resumed segment; passing that segment
does not establish a complete new game or replay of the original RNG stream.
After a complete new-game run, verify the source/artifact bindings, continuous
round snapshots, ending reports, Hall file, screenshot/save hashes and all settled
saves through the real CLI:

```sh
python3 tools/dotnet/check_generated_game.py build/test-results/full-game.json \
  --output build/test-results/full-game-check.json \
  --adapter dotnet src/OpenCiv2.Cli/bin/Release/net11.0/oc2.dll
```

The checker retains the CLI's unavailable rule-dependent/gameplay checks; structural
success is not an original-game compatibility claim.

Combine `run_generated_desktop.py --until-end --record-replay` with the optional
Desktop.Automation launcher to capture an entire generated game. The driver moves
both copied content and storage away before replay, rejects recreation of either
original path, and retains `<output>.oc2replay` and `<output>.replayed.SAV`. The final
replayed save must equal the native final save. Each intermediate manual save is
also checked by the engine's recorded save status/digest during replay; execution
boundaries retain command audits and both RNG positions. These checks do not turn
classic saves into durable RNG checkpoints or establish original-game agreement.

Use `check_generated_game.py --require-replay` to require the optional-host identity,
exactly one successful replay result, the capsule hash and a replayed save matching
the last settled snapshot in addition to the normal complete-game checks. Receipt
admission regressions run separately:

```sh
python3 tests/complete_game_evidence.py build/test-results/full-game.json \
  --output build/test-results/full-game-rejections.json
```

The mutation tests stub the structural-validation subprocess to avoid repeatedly
validating hundreds of unchanged files; they do not replace the actual CLI run.
Desktop recordings use version 4 with effective rule identity and compact advance runs. Each run retains an ordered
digest of every original advance receipt and boundary; changed views or other inputs
end it. The capsule rejection driver accepts `--require-runs` to require this format
and check invalid/changed run counts and audit hashes through the actual launcher.

The generated save also admits the CLI's available structural validation; this
does not establish gameplay compatibility. The default bounded checks do not
establish complete outcomes. The desktop work record separately records the completed generated retirement run; other outcome
paths, full controls and automation remain open.

`run_title_desktop.py` uses X11 input in four fresh processes with one new
storage directory. It captures first-run graphics setup, failed content admission,
the bundled wizard and first turn at both review sizes, and a moved graphics
folder. Use a new output path for each run. Inspect the PNGs and keep the build
identities with the results. The capture hashes alone do not establish usability.

```sh
python3 tools/dotnet/run_xwayland_virtual.py --screen 1600x1050 \
  --compositor-log build/title.log python3 tools/dotnet/run_title_desktop.py \
  --output build/title-review --assets build/desktop/content/assets \
  --fonts build/desktop/content/fonts dotnet \
  src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
```

`run_setup_desktop.py` drives **Tools → Advanced launch** through selected-content
failure/retry, invalid custom size and Back, player Back, retained custom names and
accepted/cancelled title edits, advanced rules and selected opponents. It also
cancels a candidate while another game is paused and compares the original save,
then starts another game with the same inputs and compares exact classic save bytes.
The acceleration switch drives the actual F05 acceleration children. This is native
implementation evidence; premade/scenario/load and complete-game qualification remain open.

`run_city_management_desktop.py` loads an authored larger-city variant of a real
implementation-generated save through the full desktop owner. X11 input selects
the owned city and exercises rename/draft cancellation, worker assignment,
specialist cycling, three automation modes, manual production, sale accept/decline
and the one-sale-per-turn limit. Buy cancellation preserves stock/funds and confirmation purchases actual shields. Idle
report rendering leaves the observation revision unchanged. The command console
is unused. Its receipt binds the original save, fixture command/hash, selected
classic text, compiled inputs, invoked artifacts and reporting sources. Run with
`--content`, `--save`, `--probe`, `--output` and `--adapter` arguments matching the
load driver below, under isolated X11. Set `--width 800` or `--width 1200`
for logical 800×600 or 1200×850 and pass `--assets` and `--fonts` together for
normal graphics. For the fractional review use `--scale 1.5` on a virtual
display large enough for the scaled client and window chrome. These options
precede `--adapter`. Inspect the overview, specialist and illustrated city
captures alongside the report. Check that the center and each worked yield
target align and the food, shields, production and citizen changes agree.
Inspect Happiness, support map, units and production choices on each run.
The fractional run also captures title and world map.
These are implementation integration
checks, not original-game observations or complete-game acceptance.

Civilization-name cases distinguish installed text from explicit custom markers,
including empty custom fields, gender titles and replacement rule content. Actual
advisor/intelligence reports and retained emissary offers preserve captured names;
later preparation/greetings use current text. Session checks retain report privacy
and verify that repeated observation does not consume gameplay randomness. These
cases are supplemented by the gameplay/lifecycle groups below; they do not establish full-game qualification.

Gameplay-name cases additionally exercise actual attack permission, research grants
and completion, human espionage pretexts, treaty appraisal and negotiated map sharing.
They distinguish captured warning/completion text from later live notices, ordinary
local completion from foreign acquisition, and negative Library sources from
civilization identities. Existing custom-name, private-session, failure and replay
cases run alongside these installed-name cases. Lifecycle-name groups cover
elimination history with autoplay and absent-killer gates, actual creation-to-schism
identities, spaceship launch/loss/reset, and a Palace reply followed by ship loss
and captured-city notices. Captured text survives subsequent installed-name changes.
Additional groups exercise actual mission menu/visit and bribery, combat opening,
stack wake/cancel, intercepted airlift, nuclear interception, production and
reciprocal trade. Commodity search retains old reports and resolves later live names;
an undisclosed city with invalid name backing is excluded before any name lookup.

City-window cases now exercise actual generated founding through its retained
P06 report, with civilization-four routing, same-seat automation, immutable
repeated reads and disposal. Authorized foreign investigation checks private
report delivery, recipient-relative unit fields, custom commodity names, support
markers, unchanged map knowledge and owned-city caches, and stale city/owner
rejection before calculation. These checks do not qualify the still-unbound
general desktop launcher or complete generated games.

City-turn presentation cases run actual shared food, construction and maintenance
with scoped notices and custom rule names. They separate the city owner, local
viewer and command initiator, including public foreign-wonder information and
private unit production. They retain famine/removal and maintenance loss/credit
prefixes on notice failure, real spaceship part replies, and completion facts
after final-settler city removal and later slot reuse. Native graphical binding
and generated-game acceptance remain open.

Turn-presentation cases use actual warming, barbarian spawning, border withdrawal,
AI diplomacy and round scheduling. They distinguish recipients from viewers and
command initiators, preserve custom civilization/city names, and exercise Core
disclosure gates. Notice failures preserve terrain transformation, spawned units
and completed withdrawal; history failure still allows AI upkeep and the round
tail after the local casualty count advances. General desktop binding and full
generated-game acceptance remain open.

Shared session-host cases construct all gameplay services from content and concrete
presentation, then run normal selection, movement and turn commands across retained
input boundaries. They cover AI upkeep, a second full round, private tutorial
replies, stale unit/seat rejection and autosave failure with a committed upkeep
prefix. The world pin and borrowed context have explicit lifetimes. These cases
do not qualify generated maps or general desktop view/command acceptance.

Shared unit-command cases add Wait/Fortify/Sleep, off-city Home, automation,
terrain work across a real round reset, accepted-coordinate Goto and Skip. Actual
founding retains private naming and city-window replies, pillage retains its
improvement choice, and disband retains confirmation, shield credit and last-settler
defeat through the real report tail. Adapter failure cases preserve applied
movement/pillage while returning a failed command. Remaining commands and
desktop/generated-game acceptance remain open.

Custom report-content cases run the shared session's selected score service and
calendar through movement, Skip, ordinary orders, last-settler defeat, round tails
and scheduled retirement. They verify custom scores/ratings, history and conquest
dates, retained reads without recalculation, selected retirement equality gates
and the final continuation choice. Explicit retirement retains its prepared values
and closes play after a Hall storage failure. General report menu/command binding,
generated desktop games and replay integration remain open.

Shared transport/air command cases use the actual session graph for unloading,
airlift and accepted-coordinate paradrop. They cover exhausted actors, stack
traversal and preserved carrier links, used-airport choices, private cancellation,
fighter warnings and controlled interception, entry/target refusals, human landing
without movement exhaustion, and actual treaty/capture windows. The player entry
path avoids cursor callbacks; AI/direct target semantics remain separate. Desktop
targeting/menu binding and generated-game transport/air acceptance remain open.

Shared city-production cases cover full eligibility lists, retained switch stock
and counters, private confirmation/cancellation, purchases followed by actual
human upkeep, sale refusals, explicit A02 advice and all automation modes. They
also exercise ownership/token admission, queued ownership changes, insufficient
funds and a presentation failure after committed payment. Desktop city windows
and generated-game acceptance remain open.

Shared city-management cases now cover C02 worker removal/restoration and default
allocation, hostile/allied availability, actual specialist cycling and the size
and implicit-slot limits. P06 cases verify explicit C03/yield preparation,
immutable private reports, invalidation on published gameplay, hidden tile yields,
identity/owner admission, Unicode names, retained rename on calculation failure
and revoked-session reads. Desktop city-view binding and generated games remain
open. Reads and painting must never rerun preparation.

Shared civilization-command cases cover actual rate normalization/holds and
startup preference failures, Anarchy and retained government/rate selection,
informational research goals and Help/path navigation, private commodity search,
selected-content score/history/retirement, and spaceship viewing/launch through
the actual city-turn service. Quit and Retire close play only after confirmation
and required reports. These checks include command admission, private replies,
queued phase changes and retained effects without substituting gameplay children.
Remaining advisor views, desktop binding and complete generated games stay open.

P07 advisor preparation cases cover stored signed city yields/custom production
costs, one-time mood requests and all-owned-city C03, stable global Top Cities
ranking, disorder-specific Trade/Science sums and research estimates, actual C08
upkeep, stored military census/custom abilities, directed embassy and active-wonder
loss disclosure, and destroyed/unknown wonder locations. Private immutable reads
preserve revisions and RNG; preparation, failure and session end enforce report
lifetimes. These shared command cases do not claim desktop panels or complete
P07 coverage; remaining report interactions are still open.

Demographic cases run actual C03 and verify all thirteen hand-derived metrics,
health/knowledge/wonder effects, pollution's later life-expectancy adjustment,
both annual-income truncation orders and family-size ranking ties. They cover
dead/foreign city preparation, alive-only ranking, directed embassy disclosure,
trusted reveal mode, private immutable reads and a later-city failure retaining
the completed city prefix. They do not establish graphical report acceptance.

General single-player observation cases follow actual input, queued-command,
private-decision, round, stop and failed-upkeep boundaries. They check own-only
unit/active identity, token changes, configured civilization/research values,
actual sea/air/land movement, and nonmutating HP display with normal combat off.
Repeated complete captures preserve city scratch, raw damage and both RNG states.
View-model rebinding/revocation and host disposal/replacement remove old access;
the authored profile does not acquire a general-session observation. These checks
do not claim generated desktop composition or general gameplay replay.

Generated-play cases join real F05 player setup, W02 generation, V01 placement
and compensation to the complete shared session graph under authored custom
rules. Flat and cylindrical worlds run twelve human/AI rounds, with actual human
founding, AI city creation and retirement. A four-round recorded-command/reply
replay compares ordinary classic save bytes at every command boundary and both
RNG states, including extra complete observation reads between replay steps.
An AI-upkeep storage failure preserves completed effects and prevents later
advancement; disposal permits fresh-world replacement and revokes old clients.
These bounded runs do not establish stock-rules complete games, independent
original-game equivalence, general desktop binding or production replay.

Generated-owner cases use the production `SinglePlayerGame` path with the human
in civilization slot four, private automation founding, actual autosave/manual
F06 bytes and complete rounds. They check controller revocation, update-drain
requirements for command retirement, stop/teardown, a pending naming decision,
save rejection while busy and stale-client access. Cancelled or failed setup
candidates leave an existing game unchanged. Actual autosave provider failure
stops the host while retaining exportable state and restoring its directory.
The graphical setup driver separately checks the native wizard and replacement.

`PremadeOwnerCases` uses real generated terrain as authored F06 raw-map input.
Both topologies pass through F05 preparation, W02 finalization, hint-based starting
placement, founding and a complete human/AI round. It checks size-dialog bypass,
topology defaults, retained/replaced pattern seeds, discarded hints, radius-metadata
clearing and cancellation/bad-input retry with an unchanged active game. The native
setup driver accepts `--map PATH` to exercise the same wizard with retained seed and
start hints, including exact saves after repeated setup. Build an authored input
from an implementation-generated save with:

```sh
dotnet tests/OpenCiv2.FoundationProbe/bin/Release/net11.0/OpenCiv2.FoundationProbe.dll \
  --desktop-premade-map generated.SAV authored.MP
```

These fixtures are implementation integration inputs, not independent original-game
captures. The broader W02 original-target evidence gap remains open.

`SinglePlayerLoadCases` imports actual generated saves into the general owner and
checks F06 completion before F04 resumption. The initial command retains a private
scenario-loaded message before invalid-unit cleanup; premature save/gameplay and
concurrent advance are rejected. Cancellation, presentation failure, malformed
input and retry preserve the previous game. The subsequent advance reaches human
input without repeating upkeep or changing the saved turn/gold. The native load
driver uses selected classic text, an implementation-generated save and an authored
scenario fixture with an actual parsed EVENTS message. It exercises candidate
failure/cancellation, replacement, cleanup, consumed-event persistence and resumed
human/AI play. Supply a generated save with ordinary stock ruler titles: the
driver compares the title before and after its authored scenario conversion,
where F06 restores titles differently from ordinary custom-name saves. These are
integration checks. When the explicit input is an independently observed original
save, join its recorded hash to that separate provenance; the derived scenario
and event checks remain authored regressions. The driver retains the first
load/save as `OUTPUT.initial.SAV`, its screenshot as `OUTPUT.initial.png`, and its
hash in the final report so an original program can reopen the unchanged result.
Run on an
isolated native display:

```sh
python3 tools/dotnet/run_load_desktop.py --content /path/to/classic-text \
  --save build/test-results/generated.json.SAV \
  --probe tests/OpenCiv2.FoundationProbe/bin/Release/net11.0/OpenCiv2.FoundationProbe.dll \
  --output build/test-results/load-desktop.json \
  --adapter dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
```

`run_scenario_desktop.py` uses the same arguments as the load driver above. It
authors a classic scenario and associated briefing/events from the supplied save,
then exercises **Start scenario**, failed/cancelled candidate preservation, briefing
substitutions and fallback, civilization selection, difficulty/name retries,
selected-seat save/resume and a human/AI round. Its receipt and screenshots are
implementation integration evidence, not independent original-game observations.
The shared `P04.dialog-resource-*` groups separately cover section state changes,
directive recognition, captured substitutions, edit defaults and append behavior.

`Pack.archive-*` groups capture inherited/localized content and reload it after
removing the original mounts. They cover nested custom gameplay, native event
bindings and media bytes, declared Lua source without execution, canonical binary
round-trips and rejection of malformed or inconsistent archives. They establish
the exact-source persistence layer; complete scenario world/task resume still
requires its owning integration evidence.

`S02.native-snapshot-*` adds runtime event state to these source checks. A real
dispatcher consumes a load event and binds a capture wildcard; after snapshot
and source round-trips, the new candidate skips consumed effects, keeps the
bound selectors and changed operands, and plays the archived media without a
classic filename lookup. Codec cases preserve Unicode and empty/absent strings,
and reject damaged or noncanonical state. Pending operation/full-world resume is
not established by this event-state integration.

`S01.native-owner-*` and `F06.native-continuation-*` join sources, runtime events
and current world through the actual owner. They check setup retry/cancel,
Unicode/literal text, consumed load effects, custom rule identity, source-independent
save/resume, autosave rotation, failed writes and pending-decision rejection.
Malformed envelopes, changed installed rules and wrong event identities reject
without replacing the active owner. This quiescent profile uses host-supplied
rules/text; desktop package UI and durable pending-task resume remain separate.

P07 embassy cases execute actual A08 appraisal, preserving directed stored
attitudes, nuclear/incident/mercenary effects, aggression-counter boundaries,
retained declarations and reached government changes. Immutable report facts
include custom names, treasury, difficulty-gated military counts, capital,
relationships, cities and possessed advances. Repeated rendering does not rerun
appraisal; explicit refresh does. The real V05 Session interaction retains its
private window with a distinct initiator, actor and counterpart, including
cancel/close and retained appraisal effects. The real V06 embassy mission also
retains the report, rejects another participant’s reply and charges the spy’s
movement after cancellation. Foreign Minister admission awaits
the deferred option-word mapping; these cases do not establish full advisor UI
or generated-game acceptance.

Diplomacy presentation tests traverse real retained gold gifts, map exchange and
treaty negotiation with distinct initiating/receiving participants. Actual attack
confirmation tests check permission without war mutation, installed government
and wonder names, and Core's observer gates for alliance cancellation. Separate
payload cases retain signed payments, custom technology/wonder names and third
party/city context without exposing private notices through command effects.

Lifecycle presentation tests use actual recursive scenario creation/contact,
spy escape and civilization destruction. Creation guides wait for retained
permission-event replies; spy relocation precedes notice and promotion follows
it. Destruction announcements precede history and spaceship reset. Required
notice failures retain those exact prefixes and delivered private histories.

Combat presentation cases run actual combat, capture and nuclear delivery through
Session. They verify promotion before retained casualty events, content-supplied
history colors/names, capture announcements after scenario decisions, local-viewer
focus and nuclear notices to distinct participants. Required promotion-notice
failure preserves its prefix; a failed nuclear notice is reported after the
actual interception or blast completes. General native combat UI acceptance and
the generated host's color/targeting bindings remain open.

Mission presentation cases run actual embassy/investigation, ordinary technology
theft and unit bribery through Session. They check victim versus actor notices,
custom rule names, retained visit/grant replies, observer focus and notice failures
before or after the appropriate committed effects. Incorruptible notices carry an
explicit actor; desertion uses the old owner's view after ownership has changed.
The visit prompts qualify continuation boundaries, not complete P06/P07 windows.
General native mission UI acceptance remains open.

Movement presentation cases run arrival/hut rewards, retained caravan donation
and contact-capable unit selection through Session. They check committed arrival
and donation prefixes on required notice failure, viewer-specific focus, retained
scenario contact and queued-command preservation after cosmetic focus failure.
These qualify the shared presentation binding; general native movement/selection
UI acceptance and unresolved movement-input contracts remain open.

Gameplay-presentation composition cases run the full service graph's movement
and scenario contact with the concrete presentation bundle. They retain the
scenario suppression callback until after its text decision. Government,
Leonardo and wonder-production cases check recipient privacy, installed names
and committed prefixes on notice failure. Actual AI airlift transfer/deletion
uses the same bundle and real graph deletion. These do not qualify the generated
desktop scheduler, native targeting or P06/P07 report windows.

Classic gameplay-content cases bind authored scenario/home resources to the
actual unified mission graph. They check name-layer fallback, retained preference
payload, selected filenames/languages, lazy option reads, held menu text and
later revolt text. Missing sections and malformed resources retain their distinct
outcomes; malformed mission text leaves bilateral Contact committed and closes
the reader. These are specification-derived cases, not original-game captures.

Single-player unit-execution composition cases run actual Goto through retained
contact, both AI work passes, the human input/fortification tail and barbarian
ransom through shared lifecycle deletion. Disposal and cosmetic cursor/focus
failures preserve the executed prefixes. The graph uses real tactics, terrain,
combat, mission and movement children; tests supply authored state and presentation.
General phase scheduling and native acceptance remain
open; these cases do not claim a complete generated turn or game.

Unit-execution presentation cases run real work admission, city founding and human
movement through Session. They check installed names, recipient privacy, viewer
focus, retained naming/visits, notice failure after founding and cosmetic errors
after completion. Actual fortification completes a human phase and closes a
foreign city through the host callback, including callback failure. These are
contract tests, not original-game observations or native UI acceptance.

Retained research-goal cases cover category rebuilding, captured Help operands,
reference/path acknowledgment, stable recommendations, cancellation/timeout,
privacy and disposal. Existing theft and creation/contact cases now traverse the
actual goal decisions. The native desktop driver also opens goal and reference
pages during upkeep and returns to research selection before continuing the turn.

U04 activation cases now join the next-unit search to real contact-capable W03
revelation. They check the combat-loss origin, order-sensitive timer clearing,
retained contact, live simultaneous-mode tail and private reply routing. Failures
and disposal preserve the published selection/revelation prefix. These cases do
not yet qualify general native focus/stack selection. The F04 human-phase family
now composes actual selection and active execution, with wait/city-window gates,
bound-change reselection, distinct session/phase exits and private Session
segments. General native human-phase admission remains open.

U04 Disband cases join actual cargo loss, city removal, production snapshots
and retained lifecycle decisions. They cover signed credit, live confirmation
inputs, private/stale replies, cancellation, failures and desktop save/replay.
Native input checks exercise both city shield credit and last-settler defeat.

U04 player-order cases cover Fortify versus applied fortification, air and coast
Sleep gates, explicit Home versus recovery orders, real Wait contact and simple
local-unit exhaustion. The desktop suite exercises Wait/Sleep, waking selection,
Home/Fortify and saved continuation through direct, console and native inputs.
Off-city Home execution and the general movement service graph remain open.

V03 retained-grant cases now use the production `SinglePlayerResearch` bundle.
Joined science/capture cases verify actual government decisions, stable RNG
across unanswered prompts and AI production reset after acquisition. Session
failure cases retain the acquired technology and first-discovery tail while
reporting failed cosmetic presentation, with no duplicate completion on polling.
Desktop science uses this composition; full foreign-actor presentation remains
outside the authored profile.

The single-player diplomacy composition cases join actual gold/technology gifts,
map exchange, treaty signing and AI advance exchange with private recursive
Library replies. The scenario cycle uses the same contact graph from unit
creation/revelation and waits through permission-event grants before later
money/text effects. Denial, failure, disposal, repeated polls and stale/private
replies preserve their prefixes. This qualifies the shared composition;
desktop movement admission and generated-game UI acceptance remain open.

Retained partisan tests use that diplomacy graph to pause U01 creation inside a
scenario contact. They check delayed fortification/veteran draws, retained count
and threshold, live later placement, allocation failure and presentation failure
handling. A complete C09 capture routes the contact to a separate participant
and delays its final city fields until that participant replies. These joins
remove the synchronous-creation blocker in the movement/capture dependency graph.

Retained C01 creation tests pause a first AI city's free defender in actual
scenario contact. They verify the initialized city and defender remain stable
while route clearing, environmental flags and commodities wait; later terrain
changes are read on completion. Disposal, required child failure and failed
unit allocation retain their specified effects. A private founding/session case
waits through contact before deleting its settler.

W06 retained-creation cases join mercenary, nomad, barbarian and tribe rewards
to actual U01/C01 and production diplomacy. They verify home clearing and
late-city choices wait for contact, unchanged identities/choice traces across
polls, live year/local-human decisions, private replies, cancellation/defaults,
disposal and required/cosmetic failures. U02 completion forwards the same contact
before its direction and cleanup tail. General native movement admission remains
open.

U05 paradrop retains W03 contact after landing, including scenario text and
recursive research decisions, before city notification and garrison cleanup.
Player, reactive combat and proactive unit-tactics cases use actual retained
revelation; private replies, cancellation/defaults, disposal and required failures
preserve the landing prefix. Child presentation failures reach the owning result.
General native paradrop and combat admission remain open.

The single-player lifecycle composition family uses the production research,
diplomacy and lifecycle bundles together. It covers scenario creation entering
contact and recursive grants, contextual recreation through elimination,
retirement, schism and terrain changes, private last-settler catch-up, accepted
espionage pretexts, required failure/disposal and actual settler placement. These
shared joins do not establish full desktop admission or complete-game acceptance.

The single-player combat composition family joins retained lifecycle, diplomacy
and research to capture, casualties, nuclear delivery and paradrop response.
Actual UnitKilled/CityTaken events can suspend through recursive Library grants;
private replies preserve the losing unit and delayed capture fields. Required
failures/disposal retain their prefixes, and casualty presentation errors reach
the final combat result. Full desktop combat/movement admission remains open.

The single-player mission composition joins authored city options to actual
research grants, capture events, nuclear delivery and lifecycle services.
Private visits, cooperative fallbacks, required failure/disposal and retained
presentation errors are checked alongside poison and unit bribery. These shared
cases do not yet qualify general desktop movement or mission admission.

The shared single-player movement composition exercises those services through
the actual dispatcher: private mission fallback scheduling, combat casualty
events followed by contact, capture grants/diagnostics, transport restarts and
boarding, hut creation, caravan donation and expulsion. Required failures and
disposal release movement ownership while preserving committed effects. General
native command admission and generated human/AI scheduling remain open.

Player movement command cases add actual scoped admission and execution-time
identity checks around this graph. They route private mission/focus contact,
retain cooperative fallback scheduling, preserve movement results through game
outcomes, and verify cancellation, disposal and required/cosmetic failures.
The default desktop content/presentation binding and native command UI acceptance
remain open.

F04 human-notice cases cover council scoring/schedules, tutorial/expansion gates,
retained last-city updates, private report choices and failure/disposal. The
stock council snapshot reads owned facts without city/AI recalculation. Desktop
turns execute notices after upkeep/autosave; direct/console replay and the native
turn-51 council scenario compare saved and resumed games. Original council
chapter files and generated-game scheduling remain separate work.

P04 substitution cases check token case/advancement, decimal wrap, safe HEX widths,
selector boundaries, culture-independent numbers and captured parameter ownership.
Actual parsed scenario text uses the adapter through private retained interactions;
preparation errors preserve earlier money changes without consuming the event.
Autoplay still prepares text. Process replacement is observed at the next action,
while already pending content remains unchanged.

Classic EVENTS grammar cases cover S02 triggers/actions through the F03 byte
reader, live name resolution, shared recognition flags, numeric gates, repeated
text/coordinates and partial failure. Parsed actions also run through the retained
turn trigger and accepted scenario-load workflow, including delayed one-shot
consumption and cleanup. These are authored specification cases; they do not
establish native scenario UI acceptance or original-game compatibility.

The [F04 original-game observation procedure](f04-original-observations.md)
prepares Windows save captures for the two undefined city-analysis expressions.
Its independent packaging tool uses stored F06 inspection; it neither runs our
gameplay formulas nor establishes compatibility from existing historical saves.
The handoff also records the reusable Windows process-reader audit, the clarified
tooling reuse boundary, and optional stage-level observations when final saves
cannot distinguish the missing expressions.

## Alder Valley local play

The [Linux M3 record](../validation/m3-linux-playable.md) gives the native
graphical scenario and headless reference commands. The suite compares direct
and console requests, and the X11 driver compares the saved and resumed state
with the reference and loaded CLI. Browser and other desktop acceptance remain
pending for this profile.

The [M4 desktop work record](../m4-desktop.md) tracks the next mechanics and AI
dependencies. Start search, generated-map joins, start scoring, research
recommendation/valuation and building/wonder queries run in the native foundation
suite. Shared city creation, spatial queries and full commodity refresh are also
covered; the local founding caller composes the real constructor. Native tests
join generated maps, all starting civilizations, real accelerated packages and
the retained uniform road path, including fresh replay and cancellation. Browser
execution and cross-platform qualification are deferred for this
workstream; leaf tests do not close complete human/AI-game desktop acceptance.
C05 support retirement now retains actual cargo destruction or bare deletion
through nested civilization elimination and private incident/research decisions.
Tests distinguish committed loss from the delayed redraw/removal/restart tail,
captured owner/government from live human membership, private reply routing,
cancel/timeout, disposal and terminal failure. Desktop upkeep awaits this child
before recalculation, mood and research. C05 famine likewise retains cargo loss,
city cleanup and captured-owner elimination/recreation before returning removal
or resetting the surviving city's food stock. Private routing, cancel/timeout,
bounded search and disposal/failure prefixes run through real lifecycle children.
The desktop caller awaits food processing before its first recalculation and
production; general city-turn composition remains open.
C06's retained unit branch now asks before abandoning a size-one city, then
waits through actual deletion, city removal and elimination before its second
creation and completion notices. Full production/session cases route the city
owner's choice and a nested foreign victim's decision independently; cancel,
timeout, disposal, failure and Darwin's research sequence retain their ordering.
Desktop production uses this adapter. Its retained trade branch now uses actual
C07 cargo selection: AI sampling, human confirmation/report loops and private
commodity lists are covered through the production/session parent. Dismissal of
confirmation/report returns to selection; dismissal of the selection itself
stops at the undefined negative-slot read, preserving the paid/created prefix.
The authored desktop profile still excludes settler and trade production.
C07 commodity search has direct/console and replay coverage through
`trade.commodities`, using an admitted save with Trade known. Shared cases cover
entry gating, live report rebuilding, private recipients and negative close.
The native advisor scenario scrolls the commodity list, visits populated and
empty reports, returns to search and compares complete saves before/after and
after reload. Foreign supply filtering remains covered by shared multi-civ cases.
V07 assembly now runs through the retained C06 production parent. Shared cases
cover full-part retries, live human membership, trusted signed replies, actual
AI launch, private choices and accepted failure/disposal prefixes. The player
prompt rejects cancellation and custom subtype values rather than treating a
negative reply as a universal cancel code. The authored desktop profile still
excludes spaceship production; these cases do not claim native part admission.
V06 incident cases compose actual war, stance and Anarchy transitions. They cover
directed treaty gates, live mission retention, human pretext without expulsion,
leniency and senate draw order, scenario/autoplay gates and retained failures.
The escape continuation destroys the unit before awaiting the victim and resumes
without repeating loss; cancel and timeout decline the response. Full mission
admission, desktop commands and saved pending incidents remain open.
V06 unit-mission cases cover Palace/Communism/signed-cost pricing, cached offers,
counter wrap, nearest-city home assignment, visibility and transfer effects.
Sabotage uses the actual HP query and resumable escape, including nested
last-settler elimination and victim decisions. Command-runtime cases verify
private menus/offers and affordable payment choices. Movement and general
desktop presentation callers remain open.
City sabotage/poison groups exercise real building and city-memory changes,
captured target names, cyclic selection, ordered capture chains, custom targets,
AI-versus-AI damage suppression, direct poison size/food rules and retained
failure effects. Session cases follow actor confirmation through committed
poison/unit loss to the human victim's decision. These are mission-child tests;
they do not claim full movement or desktop city-mission integration.
Captured-technology and theft groups cover live A08 valuation, retained best ties,
actual goal help, V03 grants and C06 AI production reset, V07 race selection and
U01 defender scans. They distinguish targeted versus ordinary flag timing through
pending incidents, preserve failure prefixes and exercise real session privacy.
Returned AI fallbacks remain requests for the unfinished city controller.
Retained grant groups exercise government acceptance after stored knowledge,
actual emissary reception/reset, recursive Great Library acquisition, private
recipient routing, cancel/timeout and terminal failure/disposal prefixes. Captured
technology, both theft paths and hut scrolls now suspend inside actual grants.
Integration cases preserve the distinct theft-flag/escape order, captured-city
presentation after grant completion, and U02 movement charge/relocation before a
private hut government choice, with final direction/cleanup afterward. The real
Anarchy setter recalculates owned cities. Research completion and accumulation now
retain grant/emissary and final government choices, including the two independently
ordered government proposals and the free-advance flag check. Darwin cases wait
through the first government question before the second completion and later
production reset. Private recipient, cancel/timeout and disposal/failure cases
exercise actual children. Civilization catch-up cases now pause inside recursive
Library grants before subsequent advances, counter clearing, alive restoration
and placement. Actual last-settler elimination, civil war and combat casualties
retain that decision; tests cover private command routing, decline/cancel/timeout,
terminal failures/disposal and synchronous-call rejection. Complete desktop
production composition is pending.
Embassy/investigation groups distinguish plain deletion, cargo destruction and
escape, captured Spy/type state, live investigation flags and one-point movement.
They exercise actual nested elimination before final notices. Session cases verify
private window routing, single adapter invocation, closure and failure handling;
the supplied window fixture is a P07/P06 boundary, not desktop report acceptance.
U07 groups cover third-party SDI, actual mixed-owner stack deletion and nested V01
incidents before the blast, direct-blast unit retention, signed city population,
wrapped aliases, primary feature draws, W05 pollution memory and hotseat attitude
gates. They verify terminal failure prefixes and private session routing; these
service cases do not claim movement/combat delivery or desktop nuclear UI acceptance.
V06 device groups join real capture checks to U07 and V04 identification. They
verify all capture-loss positions, relocation without a final escape, post-blast
government/veteran reads (including a destroyed actor), nested elimination from
either child, actor/victim privacy and terminal failure prefixes.
V01 civil-war groups use actual civilization creation, elementary city transfer,
map knowledge and stack reassignment. They cover region and farthest-city splits,
retained population targets, candidate aliases, multiple Palaces, failure prefixes
and bounded session continuation. NoSchism cases verify predicate/action routing
without claiming the still-required authored-action dispatcher. C09 query cases
exercise treasury rounding/faults and central-city ties.
S02 negotiation groups cover exact denial-value conversion and live event output,
first-match permission capture, stored-selector control classes, persistent
wildcards, local orientation and caller-owned loaded/alive gates. Action-dispatch
groups cover required child order, live enable flags, ignored ordinary results,
late one-shot consumption, reentry and committed failure prefixes. Actual money
actions verify single indirection, signed overflow/saturation and repeated denial
by consumed records. These synchronous service tests do not close the retained
authored-action dispatcher, parser or desktop audience integration.
C09 loss groups cover exceptional size-one admission, signed size/zero deletion,
captured-center regional input, filtered supported-unit loss and cargo/restart
behavior. Actual nested C01/U01/V01 incidents delay city route/wonder/spatial
cleanup; session privacy and failure/disposal checks retain the accepted prefix.
The existing C01 synchronous deletion groups remain regressions for the shared path.
C09 continuation groups join actual supported loss, C06 eligibility and A02
production. They cover first-defender termination, signed ratios, count wrap,
separate captured/live centers and required city-window closure/failure/privacy.
Partisan cases run actual U01 allocation and W03 revelation, including a real
meeting that changes the inputs after count/threshold capture. They verify
ordered terrain/feature scoring, exact owner queries, topology, military-limit
failure, last-result sentinels, veteran draws/flag preservation and single-unit
visibility. Required window-adapter fixtures do not claim P06 desktop rendering.
C09 parent groups compose the real war, civil-war, research, population,
production, elimination, partisan and wonder children. They cover ordering around
CityTaken, retained name/center/plunder, restoration/parity, Palace scoring and
fresh-gold payment, slot-zero/replacement quirks, observer-number retention,
incited units, theft after deletion, actual foreign last-settler incidents and
separate private Palace/technology/window decisions. CityTaken fixtures exercise
the required dispatcher boundary; they do not supply S02 matching/actions.
V06 revolt cases use actual classic text reading, escape/lifecycle, incidents,
government changes and C09 transfer. They cover signed price/discount order,
capital-coordinate and government distinctions, all option lines and closure,
resource failure, AI double-cost admission, custom payments, no-refund unit loss,
restoration versus ordinary transfer, real nested foreign incidents, senate
change before capture, private routing and a runtime-valid unaffordable dialog.
A02 groups now cover the complete ordered chooser with actual A03 tile
recommendation and U05 AI airlift children: survey captures, free irrigation,
redundant sales, donor termination, secondary interception, directed spatial
control, facility/wonder/unit selection, human preferences, cutoff and repaired
invalid reads. A direct/console desktop case imports automatic production flags,
completes real unit production and compares continued saves after reload. A01 outer movement, general advice/auto UI and generated-game turns remain open.
A01 assessment groups now run actual production reset, government transition,
unit support/loss and elimination/recreation children. They cover old census use,
ordered region policies, assignment/goal aging, paratrooper staging, power/history
and directed coordination, custom signed inputs and retained failure effects.
A08 government tests cover rate narrowing, strategic score inputs, availability,
lock/draw order and actual changes. Native direct/console turns verify old power
publication before refreshed human census and identical save/resume continuation.
The outer AI movement passes, complete U04 executor, remaining tactical policies
and full generated-game turn acceptance remain open.

W04 groups execute all seven jobs with actual stack progress, exhaustion, map
mutations, memory and near-city C03 calculation. U01/U04 fortification cases cover
signed home gates, on-tile foreign cities, fortress/airbase distinctions and refresh
order. Direct/console and native desktop cases start irrigation, save unfinished
progress, reload, finish through activation and compare complete classic saves.
Pillage diplomacy, general AI worker choice and full U04 execution remain open.

A03 city terrain goal cases join C02 suggestions, uniform road paths and A01
goal insertion. They cover pollution, directed treaties, bridge and rail
requirements, rejection of a route's first job, and retained job priority.
The desktop fixture imports a polluted city, advances through two city turns
with a reload between them, and compares civilization records with the direct
client, including terrain goals and government scores.

The authored game's automation binding can drain completed unit and improvement
events. The native cases check independent drains, command and city correlation,
and invalidation on load. An automation controller queries a valid next build
and submits the ordinary production command. Its resulting save matches the
manual command byte for byte.

The Linux native play runner's optional `--automation-desktop` argument adds
two checks for the separate Lua launcher. It drives the real task controls,
compares the production policy's save with the manual command, verifies that
reload stops the running script, and uses the normal turn dialog to cancel a
script-submitted command.

The desktop automation driver also records those sessions, removes the temporary
script files, and runs headless replay against the journals. It compares the
resulting classic saves byte for byte. Shared cases check invalid choices,
cancelled commands, incomplete traces, divergent receipts, damaged envelopes,
and journal capacity.

Player purchase/sale groups cover raw-row pricing, signed unit/unsigned building
costs, zero-stock doubling, caps/narrowing, affordability/disorder, cancellation,
terminal failures, Palace/scenario exceptions and once-per-turn sales. The direct
and console scenario confirms purchases and sales through real pending decisions,
compares complete saves and verifies later turn completion and sale-flag reset.
The native driver exercises the same controls, cancellation, quoted prices and
save/reload before completion.
Shared C02 worker/yield tests cover real stacks, facilities, knowledge, water
sources and pollution visits, including signed rules, retained assignments,
AI cadence, specialist wrap and fresh-world isolation. The local desktop
founding/turn/load caller now runs the full C03 calculation with C05 support,
C04 mood stages, C07 commodity refresh and U03 road/rail links. Tests include
all-city recalculation after actual generated/accelerated setup and fresh replay.
U01 cargo/loss groups exercise actual stacking, grouping and deletion, including
priority, off-map staging, repeated capacity queries and complete physical-stack
loss. C07 route groups exercise ordered mutation, valuation, refresh gates and
retained failure effects. C05 retirement now calls actual support and U01 loss,
including a forced-shortage desktop-profile save/resume test. C01 local removal
calls actual garrison queries, cargo loss, route removal and radius repair.
C05 food-turn tests cover starvation, growth/refill and accumulation using real
C01/U01/C07 children, plus direct/console desktop-profile save/resume. A further
case joins actual city/unit removal and V01 elimination to the pending defeat
reason. Local lifecycle cases exercise recursive settler checks, actual AI
restarts, interrupted spy escape, spaceship reset/loss, history and retained
human/alive/knowledge state. Controlled V06 choices verify escape odds, promotion,
nearest-city ties and actual relocation/exhaustion. General diplomacy/mission
callers and full generated-game outcomes remain open. Resumable elimination cases
join actual nested last-settler checks and interrupted spy incidents. They verify
loss before a pending pretext, separate nested replies, retained scan/password
prefixes, bounded creation search, disposal and terminal failures. A real command
session routes the decision to the victim and rejects other seats' replies;
cancellation declines the pretext before the lifecycle completes.
V02/C04 groups cover local government queries/transitions, actual all-city C03
recalculation, fixed production substitution, observer-dependent AI tax/notices,
disorder duration/restoration and real Democracy collapse, tax wrap and celebration
growth/facility limits. Direct/console tests exercise the desktop mood phase and
save/resume. Player government/rate choices, C06 production, remaining city-turn
consequences and generated-game turn acceptance remain open.
Shared C06 unit-production tests cover actual creation and capacity failure,
signed stock/cost behavior, disorder/barbarian accumulation, upgrade selection,
veteran facilities/wonders, transport counters, settler refusal/cancellation and
city-disband recreation through real C01/V01 services. AI diplomat and nuclear
contact cases preserve branch/draw behavior. Cargo and AI choice fixtures test
required continuation boundaries and retained failure effects; they are not full policy implementations. Actual AI purchasing
now follows unit completion, using retained human wonder ranges and real V07
race predicates. Separate cases cover spaceship capacities and raw group counts. Shared cases cover unsigned costs, ordered spending
overrides, negative remaining cost, refund failure prefixes, fixed nuclear identity
and repeated almost-wonder notices without a second completion pass. Direct/console
desktop tests cover overflow, excess stock, capacity failure and save/resume through this shared path.

V07 construction groups now join actual calendar, performance, group selection,
assembly, launch and bilateral treaty mutations. Cases cover loaded custom part
maxima/mass, the missing-kind supplement and separate estimates, Fusion and shared
scratch retention, year wrap, human retries, first-ship contacts, AI launch
thresholds/slot0 comparison, directed diplomacy and callback failure prefixes.
Player presentation and A02 reselection remain boundary fixtures; complete C06
nonunit turns and spaceship desktop reports/outcomes remain pending.

C08 maintenance and wonder-effect groups cover unsigned upkeep, disabled
first-prerequisite walks, ordered forced losses and captured-owner payments,
signed scalar wrap, Eiffel's real V04 attitude path and Leonardo's live upgrade
scan. V04 tests cover hotseat guards, independent attitude scratch, hostility,
reputation intervals, active-wonder suppression and human-only credit changes.
W03 Apollo cases cover all-seat exploration/city size memory, feature publication,
unchanged unit visibility and local failure boundaries. Direct/console turn tests
join real tax overflow to Palace loss, save/resume and global reputation decay.
Complete production/research wonder callers and general F04 turns remain open.

C06 order-setting groups exercise retained switch snapshots, full request
classification, unsigned-low16 penalties, signed/unsigned cost forecasts,
counter wrap, automatic chooser replies and failures, AI wonder start/switch/
abandon effects and live civilization reset scans. An integration case joins
actual C06 order setting to actual AI purchase spending with a controlled A02
reply. Desktop direct/console cases repeatedly change production while preserving
stock and per-type counts, then complete/save/resume. Chooser fixtures are not
complete A02 policy or V03 research-reset integration.

V01 restart cases now execute the real V03 grant service, including nested Great
Library acquisition, Leonardo upgrades and government/city changes. They check
the temporary inactive seat, post-grant counter resets, retained knowledge after
placement or restart denial and terminal failures after committed grant effects.
The actual elimination-to-recreation chain uses the same service. Full generated
desktop turns and general city/combat/mission caller integration remain open.

V03 cost/options/grant cases cover retained counters, human/AI/scenario scaling,
selection exemptions, duplicate and future grants, first-discoverer OR, source
narrowing, emissary draws and resets, Barracks credit/failure order, Philosophy,
raw-location wonder expiry, real Leonardo and recursive Great Library effects.
Government prompt cases use the actual V02 direct setter. Direct/console desktop
tests verify counter wrap and first-discoverer retention across completion,
save/reload and another turn. Research-flow groups cover selection resume and
single recommendation sampling, advice ordering, informational goal paths,
completion mode2, future labels, ability order, Philosophy/free-advance chaining,
progress overflow, actual production/government children and terminal failures.
The desktop regression suspends before forced building liquidation and verifies
that accepting research resumes maintenance before `turn.advanced`. General
presentation and generated-game caller integration remain open.

C06 production-parent cases join nonunit completion to real building storage,
research grants/selection, spaceship group choice/assembly and Eiffel/Leonardo/
Apollo operations. They cover human wonder priority using raw shield rows,
retained stock/item, duplicate and lost builds, notice/failure order, AI Palace
reselection, two sequential Darwin completions, AI part retargeting and common
automation tails. Desktop direct/console cases build Temple and Library, retain
manual orders, save/reload and reject duplicate completion without spending.
The native driver additionally builds a Temple through city controls and reloads
its save. General A02 policy, eligibility and generated-game integration are open.

## Complete M2 map renderer

M2 development is [closed with tracked deferrals](../m2-closeout.md). Continue
the renderer regressions below during M3 integration; failed/pending performance
and platform acceptance stays in M2-F01–F08 rather than being relabeled as passed.

Follow the [map-rendering acceptance matrix](map-rendering.md) for all P02
MV01–MV30 rows, [interactive workloads/budgets](../performance/map-rendering.md)
for performance, and the [visual ledger](../validation/map-visual-coverage.md)
for separate native, browser and live-provider status. The optional Linux
application CI step verifies the pinned archives, runs the full software raster
matrix, exercises the desktop gallery and scoped Riverbend controls, and checks
the first draw after texture recovery against a fresh frame. The 1× gallery run
captures every board. The 2× run repeats input and lifecycle checks. Full
performance trials and physical presentation measurements use the separate
performance protocol.

The optional `OpenCiv2.MapBrowser` host executes the same exhaustive matrix in
WASM and the production Avalonia gallery in WebGL2. Its driver captures every
board with stock, native and classic art at 1× and 2×, exercises actual input and
content/resource failures, and compares presented pixels with fresh WebGL frames.
The overview footprint is independently checked in each screenshot. See the
[browser commands](../BUILDING.md#browser) and [execution record](../validation/m2-browser-map.md).
This test host retains reflection metadata for evidence serialization; the
separate production browser publication remains trimmed. The
[browser performance diagnostics](../validation/m2-browser-performance.md) compare
Software2D/CPU, WebGL/CPU and WebGL/GPU with real input and the shared scoped
large-world fixture. They preserve correctness and timing failures separately
from the completed CPU-composition functional matrix.

`python3 tools/check_map_assets.py` validates binding metadata; supplying
`--pack /path/to/runtime/data/atlas-hd.pack` also checks the pinned bytes. Neither
command executes the renderer. Keep root headless tests independent of graphics
packages/displays; optional renderer jobs use explicitly pinned content and the
production host. Retain per-feature visible evidence as well as semantic tests.

## Independent CLI/helper drivers

After the root Release build, run the following. Append `.exe` to executable
paths on Windows; use `python` in place of `python3`. Set `DOTNET_ROOT` if apphosts
need a nonstandard SDK installation. SQLite commands require its optional build.

```sh
python3 tests/inspection_cli.py src/OpenCiv2.Cli/bin/Release/net11.0/oc2 tests/OpenCiv2.SaveRoundTrip/bin/Release/net11.0/OpenCiv2.SaveRoundTrip
python3 tests/content_cli.py src/OpenCiv2.Cli/bin/Release/net11.0/oc2
python3 tests/content_pack_cli.py src/OpenCiv2.Cli/bin/Release/net11.0/oc2
python3 tests/rules_cli.py src/OpenCiv2.Cli/bin/Release/net11.0/oc2
python3 tests/preference_cli.py tests/OpenCiv2.PreferenceRoundTrip/bin/Release/net11.0/OpenCiv2.PreferenceRoundTrip
python3 tests/roundtrip_helpers_cli.py tests/OpenCiv2.MapRoundTrip/bin/Release/net11.0/OpenCiv2.MapRoundTrip tests/OpenCiv2.WireRoundTrip/bin/Release/net11.0/OpenCiv2.WireRoundTrip
python3 tests/live_save_cli.py tests/OpenCiv2.LiveSave/bin/Release/net11.0/OpenCiv2.LiveSave
python3 tests/sqlite_cli.py src/OpenCiv2.Cli.Sqlite/bin/Release/net11.0/oc2-sqlite
```

These independently exercise complete JSON/status results, exact byte round trips,
publication, paths, malformed input and preserved sources. The bounded live-save
helper does not implement a full game load/play flow. See [helper contracts](helpers.md)
and [configuration coverage](configuration.md).

## X02 execution

```sh
python3 tools/dotnet/pcg_fixtures.py
python3 tools/dotnet/run_conformance.py --report build/test-results/conformance-native.json --adapter dotnet tests/OpenCiv2.ConformanceAdapter/bin/Release/net11.0/OpenCiv2.ConformanceAdapter.dll
python3 tools/dotnet/test_conformance.py --adapter dotnet tests/OpenCiv2.ConformanceAdapter/bin/Release/net11.0/OpenCiv2.ConformanceAdapter.dll
python3 tests/conformance_script_adapter.py dotnet tests/OpenCiv2.ConformanceAdapter/bin/Release/net11.0/OpenCiv2.ConformanceAdapter.dll
python3 tests/conformance_session_adapter.py dotnet tests/OpenCiv2.ConformanceAdapter/bin/Release/net11.0/OpenCiv2.ConformanceAdapter.dll
```

After installing the WASM workload and Node/Playwright as documented in BUILDING:

```sh
dotnet restore tests/OpenCiv2.ConformanceBrowser --locked-mode
dotnet publish tests/OpenCiv2.ConformanceBrowser -c Release --no-restore
python3 tools/dotnet/run_conformance.py --report build/test-results/conformance-browser.json --browser-bundle tests/OpenCiv2.ConformanceBrowser/bin/Release/net11.0-browser/publish/wwwroot
python3 tools/dotnet/test_conformance.py --browser-bundle tests/OpenCiv2.ConformanceBrowser/bin/Release/net11.0-browser/publish/wwwroot
python3 tools/dotnet/compare_conformance.py build/test-results/conformance-native.json build/test-results/conformance-browser.json
```

The selected 57 cases cover fifteen operations. The runner verifies compiled
source identities, fixture policy, invocation artifacts, result/trace comparisons
and consumed prefixes. Expected observations never enter the adapter. Follow
[conformance registration](../conformance/README.md) to extend the surface.

## Foundation reports and infrastructure

```sh
dotnet tests/OpenCiv2.FoundationProbe/bin/Release/net11.0/OpenCiv2.FoundationProbe.dll > build/test-results/native.json
python3 tools/dotnet/write_identity.py build/test-results/build-identity.json --report build/test-results/native.json --report build/test-results/browser.json
python3 tools/dotnet/test_identity.py
python3 tools/dotnet/test_coverage.py
python3 tools/dotnet/test_publish_notices.py
```

Create `build/test-results` before redirecting output. Generate the browser report
with the build guide's browser test command. Source changes invalidate prior
reports; rebuild/rerun rather than updating their hashes. Native dependency and
publication inventories also reject missing or modified inputs.

The [CI matrix](../../.github/workflows/ci.yml) runs the integrated commands.
[Platform acceptance](platforms.md), [packaging](../packaging.md) and
[performance](../performance/README.md) supply their own procedures. Keep authored
contract tests separate from external original-game observations and claims.


The optional renderer integration checks (`MapProbe --renderer-options`) exercise
MV29/MV30 fallback, retry, context replacement and bounded caches for 100 warmed
observer replacements. They require Linux hardware EGL. The CPU and experimental
GPU choices retain the existing native interaction and raster matrix suites;
[the integration report](../validation/m2-renderer-options.md) declares the GPU
pixel tolerance and distinguishes local evidence from deferred platform gates.

`MapProbe --gpu-optimization-checks ART_FIXTURES` adds navigation-history,
shared-mask alpha/opacity, sparse-delta and separated-damage regressions.
Experimental matrices record rejected history differences; require zero
`historyFailures` before treating a candidate as pixel-correct. Set
`OPENCIV2_REPLAY_ALL=1` for strict fresh-GPU comparison of every saved native
frame and warmup in `--replay-gpu-experiment`. The staged native, profiling,
pipeline and latency drivers and their evidence are described in the
[optimization report](../validation/m2-gpu-optimization.md).

The browser terrain-offload candidate remains experimental.
`MapProbe --gpu-sampling-checks ART_FIXTURES` and the browser driver's
`--renderer=gpu --gpu-sampling-only` enforce fractional nearest-sampling,
adjacent-chunk coverage and focused art/zoom CPU bounds. See the
[sampling investigation](../validation/m2-gpu-sampling.md).
`run_map_browser.cjs --renderer=gpu --gpu-history-only` runs the same 204
navigation cases through the host's live WebGL context, requiring exact retained
versus fresh GPU pixels and the existing CPU/GPU bounds, plus 100 warmed scene,
density and resource replacements. Add
`--gpu-features=Atlas,Direct,Textures,Terrain,Encoded,Commands` to exercise that
candidate in the test host. Replacement failures save actual/fresh PNGs, draw
errors and the comparison receipt before the driver rejects the run. Stable-layout
mask experiments retain their separate strict diagnostic results and are not
promoted with this profile.
The [browser default report](../validation/m2-browser-gpu-default.md) identifies
executed configurations. `run_application_browser.cjs` checks default CPU (or
`--renderer=gpu`), explicit CPU, software CPU and rejection of software/GPU in
the trimmed host.

The same application input drivers now exercise the M2 shell menus and custom
confirmation dialog: every admitted action, menu/shortcut/button dispatch,
checked-state synchronization, focus cycling, Escape, repeat suppression,
text-entry isolation and resized hit regions. The browser runs at 1× and 2×.
`ShellInteractionCases` separately checks stale targets and interaction identities,
observer handoff, cancellation, deadlines and peer requests without graphics
dependencies. See the [execution record](../validation/m2-menus-dialogs.md);
macOS native menu tracking and real assistive technology are separate gates.

The [storage/service drivers](../BUILDING.md#application-storage-and-service-checks)
exercise the actual native and WASM file library, selection cancellation,
unchanged import/export, persisted preferences, removal and restart. Browser
fault injection aborts a write after request success and rejects quota writes;
only transaction completion can publish success. `PlatformServiceCases` runs
portable envelope/workflow/clock/silent-media contracts in both foundation hosts.
`PlatformStorageTests` adds actual native atomic writes and delayed selection/
commit lifetime cases. See the [execution record](../validation/m2-storage-services.md)
for remaining platform and playable-session joins.

M2 audio checks and native dependency setup are documented in the
[authored audio profile](../content/media-profile.md). The root suite reports an
explicit skip for device playback unless `OC2_TEST_NATIVE_AUDIO=1`; use the
private audio helper for repeatable Linux execution without speaker output.


C06 eligibility/choice groups cover prerequisite chains, coastal/ocean access,
active/expired wonder effects, plant replacement, spaceship gates and explicit
scenario restrictions. Ordered option lists retain the opening stock and mark
expired but available wonders. Manual-change cases cover rejected penalties with
automation cleared, accepted counter changes, switching back to the opening
category, suppression/Chieftain gates and direct AI editing without wonder notices.
The desktop stock/save scenarios now import automation flags and verify that
manual selection clears them before the next city turn.


V02 rate cases exercise cap normalization and negative luxury, cyclic balancing
and retained preferences/holds, captured-cap decision order, real C03/C08 preview
effects/failure prefixes, explicit report preparation and accepted rate changes.
Direct/console cases verify invalid-choice rejection, preference bytes, output
failure with retained effects, save/reload and another turn. The Linux native
play driver checks `civilization.rates`, sidebar observations and persisted
`CIV2.DAT` bytes against the direct reference.

The rate-editor decision group covers staged previews, retained holds, cancellation,
invalid/stale replies, rejection of overlapping commands, failed preference output,
direct-command save equivalence, reload/turn continuation and journal replay.
The native driver repeats draft cancellation and acceptance through the Tax rates
button and named choices. Checkpoint cases round-trip named interaction options
and reject duplicate or unoffered option identities.

Government/diplomacy maintenance cases cover the four-turn Anarchy calendar,
Statue and live Revolution/Human gates, child acknowledgment, imported turn-bit
clearing, mandatory human diplomacy draws, signed request wrap, hostile-intent
draw domains, directed flags, aggression aging, stale contact and ordered policy
children. The AI child cases are declared-boundary tests, not complete A08 games.
Desktop/direct/console cases cover revolution refusal/cancellation, Anarchy
reload, government and rate decisions during upkeep, output failure after an
accepted change, continued play and journal replay. The native driver compares
complete saved bytes before and after a further turn/reload.

V02 financial turn cases cover treasury normalization before city upkeep and
population/funds notices after assessment. Native desktop population decisions
compare complete saved and resumed bytes with the direct client. The single-city
profile does not reach the funds warning; composed session tests join its actual
rate preview/acceptance and preference-output failures. These checks do not
complete generated human/AI-game acceptance.

V08 score groups exercise signed mood components, backed raw wonder locations,
actual spaceship preview/arrival points, conquest map scaling, objective threshold
precedence and perspective, wrapped ratings and one-time semantic report
preparation. The desktop Advisors score report joins the session command; native
checks compare complete saved and resumed state against the direct client.
Localized fame titles and pending end-game dispatch remain open.

Hall of Fame tests exercise all failed-read record/prefix positions, exact padding
retention, stopped writes, stable tied ratings, hidden wrapped scores, retained
clear/retry records and display reload after failed save. Native storage checks
actual replacement/case aliases and short files. Desktop viewing compares Hall
and game bytes before/after viewing and after reload; end-game dispatch and
localized fame-title resources remain open.

Explicit retirement cases join actual history, city score preparation, separate
rating and Hall persistence. They verify confirmation, live report gates, flags,
failure continuation, direct/console closure and reload. Native acceptance plots
a retained history, compares complete Hall bytes with a direct reference and
checks that Quit skips reports. Scheduled retirement and victory/defeat handling
remain open; numeric reports do not yet consume authored fame-title resources.

F04 arrival and V08 pending-outcome cases join real history/score/rating/Hall
children, live continuation gates, partial output failure and actual last-city
famine defeat. The authored desktop turn checks scheduled retirement before
treasury normalization and city upkeep. Its Linux acceptance driver imports
independent authored dates, compares warning/continued saves and Hall bytes with
the direct reference, then checks both Keep playing and End game. These are
implementation integration checks, not original-game compatibility evidence.

V04 war/alliance groups compose real city destinations, cargo lift and whole-stack
relocation, treaty cascades and active wonder queries. They distinguish alliance
cancellation from war, exercise asymmetric obligations, signed credits and repeated
penalties, and verify forced/joined-war gates and retained failure effects.
Border cases retain the first-occupied-tile exit, mixed-stack membership, warning
flags, topology and current summaries. These local-engine groups supply pending
V06/A08 dependencies; desktop diplomacy controls and complete generated games
remain open.

A08 stance/willingness tests use actual race, wonder, spatial, treaty and restricted
government children. They verify retained evaluation fields, ordered arithmetic,
third-party ties, actual captured cities, historical overrides and the V05 patience
helper. Alliance reasons survive later rejection, and neither evaluation nor
willingness silently changes a treaty. Full audience/incident/review callers and
generated desktop-game acceptance remain open.

V06 city-controller groups exercise actual mission/fallback chains, retained
context across yields, complete authored option reading, UN/Manhattan and
technology gates, ordered AI selection and session actor/victim/capture routing.
Custom hidden replies reach the real bodies; custom network Chat stops explicitly.
These are service/content/session checks, not generated desktop-game acceptance.

U02 movement-charge groups cover city-mediated control across land/sea, captured
versus live cost inputs, road/rail/river precedence, conditional lotteries and
ordered AI approach/reversal/crowding stops using actual stacks. The desktop
land-step caller uses the shared charge service; relocation, exhaustion and
choice failures are checked together. Full directional movement and complete
generated-game acceptance remain separate from this ordinary-step integration.

U05 transport and special-finish groups run actual gather/selection/stack/loss
services. They cover landfall bounds and answers, cargo retention and exhausted
ship eligibility, unload/port/exploration distinctions, carrier/submarine basing,
signed fuel rollover, Coast-bound odds and topology, and nested last-Settler
incidents for both aircraft and cargo-aware sinking. Session decisions and
failure/disposal prefixes are checked separately from the unfinished directional
and desktop UI integration. No complete-game acceptance follows from these groups.

Player airlift cases cover ordered domain/airport admission, used destinations,
captured actor/origin/owner across selection, directed fighter reach and veteran
risk, actual single-unit placement, bounded interception rolls and nested
last-Settler incidents. Direct transfer, live observer notices, cancel/timeout,
disposal and failures retain the specified prefixes. Desktop airlift controls
and generated complete-game acceptance remain pending.

V04 attack-permission cases check retained senate thresholds, directed sneak
attack, active UN ownership/obsolescence, protected treaty sets, warning priority,
reply-one semantics, live state after the warning, recipient routing and failure.
U05 paradrop cases join real confirmation, cargo lift/stack placement, capture
and revelation. They cover direct versus command admission, topology/draw order,
viewers and documented presentation repairs, mixed-domain cargo, human versus AI
capture exhaustion, captured tile ownership, P06 suspension, replacement moving
actors and committed failures. These are service/session integration cases;
desktop controls and complete-game acceptance remain open.

U06 preparation cases cover signed strength bonuses, retained defense cache,
fortress/walls/fighter precedence, health-weighted defender selection and later
ties, city-slot-zero defense exceptions, ordinary/special/barbarian preparation,
preview normalization and actual submarine standing-goal replacement. Division
and authority failures retain their preceding cache/notice effects. These cases
do not execute damage rounds, casualties or desktop combat.

U06 round/promotion cases exercise two separate primary rolls, asymmetric ties,
protected-defender rerolls, captured values, bounded yields and choice continuity,
byte wrapping, HP-query side effects, missile prelude and hit presentation order.
They cover signed sampling boundaries, retained failure prefixes, aggression
wrap, inclusive promotion chance, live Sun Tzu ownership/obsolescence and
veteran/missile/autoplay behavior. Actual preparation is joined to ordinary
rounds; casualty/event chains and the full combat/session/desktop caller remain
open. No browser execution or full-game acceptance is claimed.

U06 casualty groups join loss counters, world-owned history and real U01/V01/V06
deletion continuations. They cover saturation versus wrapping, the 300-slot ring's
299-entry count, live field reloads, event replacement of retained slots, captured
raw next links, nested last-settler decisions and session privacy. Required S02
and presentation/content callbacks are boundary fixtures; these cases do not
claim the complete event executor or full combat/city/desktop integration.

U06 resolution cases now compose actual rounds, result presentation, promotion,
cargo/stack casualties, city population loss, removal/elimination, knowledge and
AI production reset. They cover sound/fallback/viewer rules, origin-medium and
protection exceptions, byte population wrap, retained notices, deleted-city
retasking, suspended last-settler loss and presentation failure prefixes. A05
retasking cases include signed capacity, directed Peace, strict weighted distance,
damage-adjusted full movement, retained tasks/spent moves and flat/wrapped maps.
These close the post-round stage, not the full player/AI attack command.

U06 entry groups cover charge-before-confirmation, cancellation/alliance refusal
without refund, primary sneak/government sampling, actual A08/V02 transitions,
V04 directional war and ally effects, signed difficulty adjustment and retained
failure prefixes. Integration proceeds from entry through actual rounds,
promotion and casualty resolution. The execution parent joins viewer/start,
nuclear delivery and final attack continuation. Scenario visibility uses
Scenario status and WholeMapReveal; ScenarioExport alone does not reveal combat.

U06 opening cases cover eligible local viewers, captured/live ownership and
seen-by knowledge, Scenario/ScenarioExport and WholeMapReveal combinations,
actual single-unit disclosure and cargo restoration, nearest-city notices,
customized substitutions, autoplay and fixed sound-slot/domain precedence. Real
rounds and resolution produce the same casualty outcome when opening rendering
is skipped or fails. Actual combat also preserves its casualty and movement
effects with third-party scenario visibility enabled or disabled. P10's semantic
contract permits batched rendering and omitted cosmetic delays; no original view
count or callback trace is asserted. These are service joins, not desktop UI or
complete-game acceptance.

U03 local-path cases now exercise ordinary reverse costs, terrain and feature
precedence, actual stack/adjacency/treaty penalties, foreign occupancy, strict
limits, retained cache reuse, directional ties, sea gates and seam-window order.
Generation, acceleration and road queries regress through the same FIFO engine.
A04 response cases use actual local paths and paradrop rather than supplied
directions or success callbacks. They cover raw target ownership, allied AI
admission, direction-zero rejection, inherited path modes, first-drop precedence,
real pending decisions and failure/disposal. Coarse snapping/waypoint and Goto
cases cover actual local children, authored graphs, exact ties, failed snaps,
bounded search failure, cylindrical adjacency,
airbase refusal and conditional cancellation/exhaustion. General active-order
scheduling, desktop integration and complete-game acceptance remain open.


U06 continuation groups join actual U01/V01 deletion, U07 SDI/blast action and
A04 response with its U03/U05/C09 children. They cover current versus original
moving actors, air exhaustion, signed wrapped fuel counters, consumed-unit loss,
interception versus detonation bookkeeping and nested incidents before blast
population changes. Session cases verify victim privacy and a real palace-escape
prompt reached through AI response/paradrop. Entry through opening, damage rounds,
resolution and survivor handling shares one world and controlled random stream.
Cosmetic redraw failures retain gameplay effects and diagnostic exceptions.
Final rewards/notices, V05 help and full combat/desktop acceptance remain open;
browser and cross-platform execution stay deferred.


V05 emissary/ally-help groups use real stance, wonder queries, treaty changes,
war declarations and unit expulsion. They cover autoplay/prior responses,
forced nuclear reception, report repetition, semantic greeting variants, narrow
meeting reset, directed admission, regions 1 through 62, retained payment and
live treasury wrapping, refusal attitude and captured recipients. Session cases
verify private reception/report/payment decisions and cancel/timeout behavior.
Cosmetic failures do not prevent accepted gameplay; required notice failures
retain their committed prefix. These service/session cases do not claim full
audience controllers, U06 final notices or desktop acceptance.


U06 execution groups now run from actual preparation through the final returned
movement result. They cover charge/no-charge execution, bounded round yields,
ordinary win/loss, zero-firepower loss, cancellation/no-target returns, nuclear
early return, barbarian stack casualties and ransom. Aftermath cases cover local
notice priority, autoplay/viewers, unsigned reward/treasury wrapping, actual ally
activation/help and cosmetic versus required-publication failures. Runtime cases
route real last-settler incidents and ally-help/payment/war decisions privately
without repeating casualty history, movement charge or rewards. These tests use
the explicit S02 dispatcher/presentation boundaries; they do not claim desktop
combat input or complete-game acceptance.

U02 foreign-unit groups cover ordered amphibious/submarine/diplomat/zero-attack
and aircraft gates, signed-range aggregates, full civilization bits and private
fatigue decisions. Expulsion cases use actual nearest-city/Palace selection,
cargo lift/return, visibility clearing, attitude sampling and directed race treaty
changes. They cover strict ties, negative sizes, default autoplay expulsion,
retained city text, role changes across a decision, cosmetic failures and terminal
semantic/random failures. Combat joins verify actual losses and promotion,
charge-before-permission, no-execute result inversion and common-finish routing
to the origin. Runtime cases retain private expulsion/fatigue/attack decisions.
The joined dispatcher repair case also covers earlier landfall replies 0, 1 and 2
without reusing them as expulsion choices, preserving normal cleanup and movement.
These tests cover the foreign-unit phase; full movement dispatch, common finish,
cleanup and desktop input acceptance remain open.

U02 foreign-city groups verify captured domain/live range, signed attack bounds,
execute-clear nuclear preview, live city owner and directed treaty admission.
Actual V04 permission retains senate refusal and does not declare war. Actual
U07 joins cover SDI, blast population and losses, aggression reset, cargo-aware
interception destruction and private last-settler incidents. Failure cases retain
required-notice prefixes while cosmetic origin redraw failures remain diagnostic.
The phase returns its continuation route; these cases do not complete outer
movement or desktop nuclear delivery acceptance.

C07 caravan groups join actual road connections, research cost, cached city
calculation, lifecycle/incident handling and route/commodity updates. Authored
vectors cover repeated demand premiums, map-size/region/facility/freight changes,
successive technology reductions, payment caps and treasury/science wrapping.
Food preserves incoming food rows; home decoding distinguishes signed entry
comparisons from unsigned city selection. Entry cases retain a donation choice
across changed production/cost/rules. Reciprocal cases verify three draws, last
ties, suppressed supplies, exact demand bonuses and missing-name failure after
payment, deletion and route effects. Runtime cases route entry menus and actual
last-settler incidents privately. These cases do not claim cargo selection,
general U02/C06 integration or desktop trade acceptance.

U02 land-entry groups compose actual ZOC/revelation, caravan donation/delivery,
embassy/investigation, unit bribery/sabotage and allied repair. They cover captured
domain and ZOC exceptions, selected lift/return topology despite animation failure,
owner-only reload after bribery, signed HP/Barracks repair before exhaustion,
original-unit restoration, private session cancellation and terminal failure prefixes.
Entry uses captured foreign ownership and live human membership;
these cases do not claim complete movement or desktop/full-game acceptance.

U04 long-move and U02 cleanup groups cover signed timer boundaries, reversal and
negative direction, full-order versus Automated admission, private stop/cancel,
retained replies, changed unit bound versus dead occupied slots, captured AI owner,
live transport counter and conditional exhaustion. These do not claim the full
movement-finish caller or network synchronization.

W06 hut-entry groups exercise actual city/unit creation and advance grants, all
six outcomes, override and redirect gates, global technology versus owned knowledge,
signed gold/turns and year boundaries, barbarian direction/stride/type selection,
rank-index use and capacity failure. Cases include regional restriction-bit
round trips, explicit prerequisite backing, late-city failure before invalid
writes, a bounded repeating redirect cycle, and private city visits. Full movement
and desktop joins and periodic barbarian behavior remain pending.

U02 arrival/finish groups compose actual C09 capture and actor reload, W03
revelation, U05 port/exploration/boarding and aircraft/cargo loss, W06 hut outcomes,
U04 long move and local cleanup. They cover landing-count wrap, captured-barbarian
stack visibility, direction-write timing, bound changes after creation/deletion,
private capture-to-long-move and nested last-Settler incidents, and cosmetic versus
required-notice failure behavior. These establish the local finish composition,
not the outer movement dispatcher or desktop/full-game acceptance.

U02 relocation groups cover single-unit barbarian/city knowledge, directed
embassies, alive/human/autoplay viewer selection, destination-neighbor disclosure,
Shift/Goto/captured-Air animation decisions and saved autoplay membership.
Supported-repair cases give absent/zero observers no viewer flags, keep huts
independent and complete unpublished finish paths without a cosmetic pause.
Actual U01 cargo grouping, whole-stack visibility changes, hut capture before
placement and an actual completion join verify relocation effects. Landing tests
cover slot-zero suppression, real/absent-owner treaty gates, retained failures
and the early plus ordinary-arrival double count. An actual dispatcher landing
joins these effects without supplying original backing values. Desktop integration
remains pending.

U02 dispatcher groups join actual child services across ordinary/preview moves,
negative finish, signed capacity/boarding, passenger restarts, city missions,
conquest and full combat. They cover source-owner publication, movement guard
lifetime, AI cleanup and committed failure prefixes. Session cases verify private
capture-to-long-move, passenger and fatigue decisions. Existing fixtures can share
one already-built dependency graph without recreating its unit records. Desktop
command wiring remains pending. Entry cases now derive their selector from live
human membership and captured foreign ownership, including autoplay without
prompt/execute/local-viewer gates and retained stack order on cancellation.

Cooperative command groups verify one-step advancement, FIFO fairness, private
interaction pauses, cancellation ordering, duplicate suppression, external waits,
failure prefixes and disposal. The actual movement session test now advances its
landfall restart through the automatically queued Proceed, using the same
AdvanceOne path as the desktop timer; it does not manually wake the command.

U04 order-execution cases compose actual fortification, all seven terrain jobs,
Goto selection and movement. They check handled results despite incomplete work
or refused movement, ordinary/AI arrival, path-owner reset asymmetry, live target
changes, AI exhaustion gates and transport counters. Pending LongMove, disposal
and required-publication failures retain prefixes. Private runtime cases cover
reply/cancel and a passenger restart through automatic cooperative continuation.
Outer AI scheduling and desktop/full-game acceptance remain open; browser and cross-platform execution remain deferred.

U04 recovery-search cases distinguish ordinary from weighted city selection,
first ties, raw Land regions on Ocean, unrestricted carrier candidates, submarine
missiles, foreign airbases, signed fuel/range and zero-multiplier failure. A04
cases cover context/colonist retention, signed HP damage classes, no-moves cargo,
city and peace priorities, remote air versus sea visibility, severe recovery and
transport companions. An actual Sea recovery Goto executes through U04/U03/U02.
These phases return their specified routes to the complete chooser below;
the desktop game loop remains incomplete.

A04 guard groups use actual defender selection and shared goals to check scenario
and ferry admission, foreign-fortress rules, Palace/neighbor quotas, temporary
fortification, stack-order ties and reserve counts, periodic order release,
retained settler state and live walls/garrison strength. Recovery into CityGuard
with absent captured home retains its prefix and stops at the required read.
Specialized/partisan dispatch, the full chooser and desktop acceptance remain open.

A04 retained-order groups cover military versus naval Goto, the one transport
retry, empty foreign-city Trade exception, defender reasons and standing-goal
clears. Direction/finish cases verify actual order production, captured/live
profile distinctions, air byte wrapping, early work without domain capture and
naval arrival with/without transport. Partisan fortress cases preserve counter
wrap, map features, raw-region filtering and owned city ties. Guard-to-Fortifying
and AI-Goto results execute through actual U04 children. Full planner/chooser and
desktop complete-game acceptance remain open.

W04 core pillage groups cover automatic/explicit removal, partisan priorities,
distant city slot-zero confirmation, live unit/city changes across a prompt,
absent-city memory behavior, self-war flags, actual goals, cosmetic versus
mechanical failures and private session cancellation. A04 cases join real pillage
to common Finish and partisan target choices to AI-Goto orders, preserving first
unit, visibility/region/treaty gates and last direction/city-break semantics.
The complete AI chooser and desktop command registration remain open.

W04 player pillage groups cover eligibility, automatic single-choice Farmland,
explicit multi-choice removal, airbase/railroad menu order, city-zero versus
positive-city declaration, AI wrapper confirmation, retained menu/coordinates,
second core confirmation and cancellation after an actual prior declaration.
Private session menu/warnings and invalid-choice/disposal/cosmetic failures are
covered. The restricted desktop profile does not yet register this command.

A04 movement-planner groups cover strict directional ties, retained orders/Hold,
role promotion, invisible and Air base scoring, captured IgnoreZOC, stack admission,
signed/cutoff aggregates, self-indexed claimant credit, empty-city replacement,
exploration and doubled settler food. Actual U06 preview is exercised through
attack/guard and zero-cost failure; distinct scaled/unscaled scores can force
Hold after a valid low-movement partisan attack. Peaceful diplomat scoring skips
the ordinary tail. Actual fallback/opportunistic V06 bribery, private session
choices, disposal and publication-failure prefixes preserve changes while rejecting
the candidate. Full tactical dispatch and complete-game acceptance remain open.

A04 ordinary-entry cases cover work orders before context reads, off-map Sleep,
directed trespass gates and draws, and adjacent empty-city forcing with signed
roles and treaty protections. They join real recovery to shared Hold/Finish,
including air movement, exhausted transports and a return-home Goto completed
through actual U04/U03/U02 execution. Civilization zero is explicitly excluded
from this entry API until W06 dispatch is composed.

A05 naval-target groups cover zero-score ocean candidates, occupied center versus
noncenter admission, later ties, exact claimant/fertility mapping, human treaty
gates, hostile city bonuses and occupied land rejection. Coastal Goto cases
distinguish raw regions and first matches, admit occupied/protected targets,
exclude city neighbors, retain unreachable fallback and wrap only on cylindrical
maps. One case executes the selected sea order through actual U04/U03/U02 and
checks arrival/exhaustion; the full naval/transport policy remains open.

A05 cargo cases use the actual A04 guard quota, including Palace floors and
CapacityPressure versus first-release behavior. They cover full-stack traversal,
foreign owners, exhausted members, carrier preservation, non-Land exclusion,
actual Settle versus effective colonist role, signed/custom role slots, away
defender reservation, fortified bypass and per-scan reset. Missing reached quota
reads retain earlier order changes; unconsumed quota is not invented. U04 role
wakeup checks validated order, first-match stopping and preservation of carrier,
destination and movement. The complete transport controller remains open.

A05 port groups join actual cargo scan, city connectivity, regional quotas and
goal publication. Cases cover strict ties, ferry counter matching, congestion,
shortage/trade admission, attack discounts, selected versus last-candidate state,
signed capacity, fallback draws, shared-distance replacement and retained policy
reads. They complete fallback Hold through A04 and execute a selected port Goto
through actual U04/U03/U02 movement. Port/unload/controller composition and full
game acceptance remain open.

A05 unloading/controller cases run actual entry, cargo scan, port selection,
landing scoring, exhaustion, goals and wakeup. They cover NoMoves before port
selection, first matching sleeper, reposition orders, trade-only peace gates,
last absent home and signed route counts, retained Goto-region matches, damage
overrides, absent-unit-owner hostility, raw midpoint goals, first actual settler
relocation, port Hold and reinforcement/retry/turn gates. F06 conversions preserve
the consumed upper relationship bits and TransportRequested; W06 low-seven
settlement checks remain unchanged. Missing relevant Goto-region state retains
prior transport marking. Full naval destination policy and game acceptance remain
open.

A05 destination/sea-prefix cases cover reinforcement thresholds and ties,
directed allied raids, stride scans, last-human ally selection and ordered
score reductions. Trade cases retain the last present passenger home, reached
civilization cursor and specified live city-memory read, with signed scoring
and committed failure prefixes. Exploration verifies y/x draw order, reused
targets, regional boundaries and all 22 rays with later destination replacement.
The shared sea prefix uses actual cargo/transport/goal children, distinguishes
NoMoves from immediate unloading, and executes a chosen order through actual
U04/U03/U02. Full A04/retry orchestration and desktop full-game acceptance remain
open; browser and cross-platform execution stay deferred.

A07 caravan/diplomat cases verify existing-order gates, captured-region landing
scores, strict ties, signed route counts, ordered attitude/nearest-city discounts
and actual-home fallback. Diplomat cases cover raw absent-home partition, Road
thresholds, unprotected foreign orders, fixed Spy identity, treaty/rank/government
gates, actual spaceship-race state and retained owned-target orders. Real
no-target destruction reaches nested elimination, spy incidents and recreation;
session replies and cancellation remain private and preserve prior removals.
These cases do not claim the paratrooper policy, full tactical parent or later
travel/trade/espionage joins. Desktop complete-game acceptance remains open.

A07 paratrooper groups cover captured return-home state, solitary fortresses,
movement/Goto/War/range gates, late owned-unit cancellation, retained scores
versus signed city sizes, descending landing ties, fortress bonuses and wrapped
range. Actual U05 refusal and capture preserve the direct-zero return, including
healed AI movement left after capture. Private capture replies/cancellation,
disposal, missing draws and late failures preserve earlier relocation and city
ownership. A03 city-selector production is an explicit phase input pending the
full tactical join; these groups do not claim complete-game desktop acceptance.

A06 nuclear-target cases cover strict unsigned military-pressure gates, fixed
enemy versus live actor type counts, signed city size/counts, per-tile penalties
and full hostile stack traversal. Reach comes from actual owned cities and full
damage-adjusted allowance, preserving first ties and earlier reachable targets.
Staging tests cover occupied neighbors, ocean/airbase admission, preserved orders
and movement, directed and bilateral diplomatic effects and signed contact wrap.
The selected direction runs through actual A04/U04/U03/U02/U07 for detonation and
nearby-SDI interception. Full tactical orchestration and desktop full-game
acceptance remain open.

A06 air groups cover signed fuel recovery, actual carrier return, expended
attack thresholds/modifiers, first staging and redistribution, blocked best
targets and live versus captured types. Superiority cases preserve visibility,
treaties, equality/veterancy, damage-independent rule strength, transport/ship
counts and adjusted ties. Strike/basing tests cover occupied return candidates,
reach, first bases, sequential Airlifted objectives, Vendetta and absent-home
zero/Hold. Raids retain raw regions, all friendly-neighbor bonuses, later ties,
HasOrders and historical-scenario bypass. Actual recovery Goto executes through
A04/U04/U03/U02. Full tactical/turn/desktop acceptance remains open.

C01 founding groups cover actual creation/deletion, surviving stack companions,
feature memory without exploration, supplied foreign/inactive city slots and
separate player eligibility. Joining preserves signed-size wrapping, unsigned
Aqueduct thresholds and existing economy values. Naming acceptance, empty/Unicode
names, cancellation resets, supported-unit destruction, final city visits and
real nested lifecycle incidents preserve committed effects. Cosmetic failures
remain diagnostic; required failures and disposal do not roll back creation.
Six additional groups cover private text replies, revoked controllers, invalid
choices/lengths, Unicode/empty values, deadlines, stale dialog identities, replay
versioning and bounded recording. Actual C01 session cases exercise accepted and
cancelled names, final city visits and private nested lifecycle decisions. The
shared Lua suite covers text metadata and replies with Unicode and colons. General
desktop founding registration and full-game acceptance remain open.

A03 site/fortress groups cover first-city and refused founding, nearest versus
owned-nearest regions, effective versus live actual roles, strict radius ties,
real W01 huts, signed timers, regional counts and the independent advanced-human
tail. Real C01 creation/deletion, A01 goals and A04 direction application are
composed. Fortress cases distinguish ordinary live-home distance, negative goal
priorities, adjacent exclusions, four-line markers, coordinate parity and wrap.
A real A03/A07 join preserves the selected city after a newer nearest city is
added. Worker/population phases and complete-game acceptance remain open.

A03 worker/population groups cover retained GotoCity and admission, actual stack
and adjacent-owner goals, pollution and human destinations, fortress ordering,
signed irrigation times, resources, road/rail authorization, capacity retention
and rotated movement. Role-21 cases retain home identities above 127, compare
signed thresholds independently of government/result/source, preserve tasks and
allow the specified ocean/occupied radius destinations. Actual selected cleanup
runs through A04/U04/W04. Population cases use real cargo-aware destruction,
retain the supported-home distinction, signed counts/size, cosmetic diagnostics
and failure prefixes. Missing custom work definitions retain earlier goals. Full
tactical/turn/desktop-game acceptance remains open.

W06 periodic spawning groups cover turn/activity/cadence and city admission,
actual raid creation/sleep/relocation and ship-failure stack deletion. Sea search
tests include exhaustion, the last permitted candidate and short maps. Uprisings
use real treasury and control queries, moving nearest-city centers, signed sizes,
surges, fixed type identities, direct rank-index government and groups of four.
Capacity cases distinguish final failure from last success; visibility, local
notice/autoplay and cosmetic failures preserve committed creation. The rules bit
round-trips through save/preferences and retains setup defaults. Full F04 and
generated desktop-game acceptance remain open; browser execution is deferred.

W06 ransom groups exercise actual classic CITY content, language/install fallback,
decimal counts, variant selection and explicit malformed-message failure. Demand
uses the retained nearest city's size before replacing the city. Payment uses
live treasury, keeps the retained amount and removes actual stacks in radius
order without the center. Imported mixed-owner links exercise the complete
stack child and nested last-settler/spy incidents. Session cases cover private
victim routing, refusal/cancel/timeout, stale replies and changing nested
recipients; cosmetic and required failures retain their committed prefixes.
The owning chooser is covered by the W06 order groups below; full-game desktop
integration remains open.

W06 order groups cover transport lifetime wrap, capacity-first dispatch, polar
cargo deletion, ordered adjacent attack/landing, cargo wake/visibility without
relocation, treasury ties and actual A05 coastal routing. Nontransport cases
cover garrison and leader holds, periodic removal, escort goto, actual U03
pursuit with the southward bias, Partisans, later neighbor ties and random draws
before rejection. Actual U04 executes a selected move. Actual W04 pillage covers
successful removal and refusal followed by exhaustion. Real ransom payment,
private prompts, cancel/disposal, required failures and cosmetic diagnostics
preserve committed state. The shared A04 chooser now invokes this service;
full A01/F04 scheduling and generated desktop acceptance remain open; browser/cross-platform execution is deferred.

A04 complete-chooser groups use the actual W06, recovery, guard, A03, A05, A06,
A07 and ordinary planner operations. They cover early work/off-map/barbarian
priority, real recovery, scenario/ferry gates, city guarding, site founding,
worker orders, population absorption, pillage, special-unit destruction/Goto,
air return, nuclear staging/reload, actual paradrop capture and U04 execution.
Transport cases exercise exhausted ships with Defend cargo, actual retained-Goto
retry, reached quota replacement and the documented A05 initialization repair.
Port fallback and landing-match retention also use real owning helpers. Private
session cases drive ransom and planner bribery through payment/cancellation,
recipient privacy and stale replies. Required failures and disposal retain
committed prefixes; cosmetic founding/population failures remain diagnostics.
Full A01/F04 scheduling, generated desktop composition and complete-game
acceptance remain open; browser/cross-platform execution is deferred.

A01 local unit-pass cases compose actual A04 and U04 operations. They cover
captured actor/Goto bypass, the naval-superiority gate, real work/movement and
direct founding, reverse admission, historical Air-only first pass, exhausted
and sleeping units, 11/21 action limits through actual U02 busy rejection,
founding removal and a real hut-created unit visited on pass two. Extra transport
activation covers adjacency, visibility retained after custom sea-worker cleanup
and barbarian exclusion. Private ransom refusal continues into actual conquest
and plunder; payment and LongMove replies retain recipients and stale-reply
protection. Required failures/disposal retain prefixes and cursor failures are
diagnostic. U04 cases cover live type/rule changes and zero versus nonzero unsigned
capacity (including 128 and 255); complete F04/generated
desktop and end-condition acceptance remain open. Browser/cross-platform and
network execution remain deferred.

U04 reset/recovery groups cover all/exhaust/owner selectors, presence/fallback
setters, old-movement retention, border cadence, zero-timer wrapping, safe mission
bookkeeping, actual spy survival/return/loss and private victim decisions. They
join reset to moved-air attrition and cover C01 origin-region semantics, ordinary
distance healing, facilities, retained unsupported-domain selectors, signed HP,
airbase owners, wake-up, observer visibility and failure prefixes. Direct and
console desktop turns use the shared normal reset/recovery path and reject
mission flags outside the authored profile. Full generated-game F04 composition
and acceptance remain open; browser/cross-platform execution remains deferred.

W05 warming groups cover signed AI-tally/human-count arithmetic, Solar Plant
admission, repeated warning equality, counter wrap and retained event severity.
Terrain cases cover repeated coastal visits, narrow-map aliases, flat borders,
all terrain identities, dry coordinate selection, feature/owner preservation,
selective whole-feature memory refresh and distinct redraw gates. Autoplay
suppresses notices without suppressing warming; cosmetic failures preserve
updates and required map failures retain committed prefixes. Full turn-loop and
desktop composition remain open; city pollution/meltdown is covered below.

W05 city pollution groups cover risk and Solar Plant laws, scenario suppression,
signed intensity multiplication, all twenty B candidates, rejection without
retry, wrapping, memory and notice routing. Reactor cases cover Fusion Power,
all stock difficulty laws, extra unsigned difficulty, actual fallout/population
changes with surviving garrisons/SDI and unchanged diplomacy, and actual C04
restoration before hazard admission. No-pollution/autoplay gates remain distinct.
Nuclear and pollution presentation failures are diagnostics; required RNG
failures retain prior pollution and blast mutations without removing the reactor.
Full F04/desktop phase composition and game acceptance remain open.

P09 throne groups cover threshold wrap and the nonterminating-stage safe stop,
scenario/mode/palace/turn admission, actual V08 scoring, one increment per call,
hidden progress, signed count limits and the piece-7 availability distinction.
Semantic piece/overlay choices validate eligibility and local actor, commit once,
and preserve cancellation/disposal behavior. Owned view reports do not calculate
score; accepted progress/levels round-trip through F06. Private Session cases
reject another participant's reply, invalid choices and stale replies. V01's
creation case verifies initial throne levels. Full turn-loop/desktop integration remains open.

F04 global-composition groups exercise actual old-turn spawning/warming/power/
throne children, the initial-turn skip, signed calendar/peace wrap and retained
private upgrades. Real mission loss and victim decisions pause reset before
reputation/history/arrival; subsequent units reset only after that decision.
History cases cover strict deadlines, autoplay draws, signed deadline wrap,
immutable wealth rankings, last-equal ties and undisclosed rank gaps. Arrival
cases admit extinct slots, process one ship, retain winner/reason and defer the
Won flag until landing acknowledgement. Required failures preserve accepted
prefixes; cosmetic child failures retain diagnostics. Session cases verify
recipient privacy, cancellation/timeout, invalid/stale replies and terminal
idempotence. Full civilization/city and generated desktop acceptance remain open.

Desktop global-turn cases drive actual `turn.end` through direct and console
clients. They pause in old-turn throne selection, preserve the award on cancel,
continue to history after advancement, and retain warming/deadline/upgrade state
through classic save/load. Simultaneously arrived ships verify that post-global
outcome presentation cannot process a second arrival in the same turn.

F04 human-city maintenance cases join W05 and C08 with the captured owner's
current human admission. Actual pollution precedes payment, and a melted reactor
is removed before upkeep can charge or sell it. Cosmetic failures preserve
pollution, building credits and the remaining maintenance scan; required RNG
and quote failures retain committed prefixes. The old synthetic InHock mutation
case is replaced by ordinary payment/credit observations under C08/X01. Desktop
direct/console cases run actual C03 population pollution and classic persistence.

F04 city-pass groups cover entry resets, empty completion, descending live
selection through actual C01 transfers/removal/creation, captured upper limits,
lower-slot reuse and the removed-city result. They check pass-owner alliances,
destroyed/global Apollo markers, observer exclusions, returned balance/size and
disorder inputs to actual A08 rates, signed score addition and terminal required
failures. Desktop turns retain this pass through their real city children.
City-analysis cases cover the resolved stage-5 support and leader contributions,
unsigned allowances, reversed-bound population clamp, signed overflow/narrowing,
independent Bank reduction, Temple conjunction, nonstacking protection, active
wonder expiration and Shakespeare's local exemption. Actual C05 membership feeds
the scores, preserving prior retirement contributions and captured ownership.
Best-shield vectors distinguish twice gross shields minus support from doubled
net shields, compare before narrowing and read intervening calculation changes.
Direct/console city turns check the leader deduction, best-shield publication,
reset across turns and classic save/load retention. These specification-derived
checks do not establish complete generated games.

A08 advance-exchange groups use actual valuation and V03 grants, covering
strict ties, disabled versus admitted prerequisites, directional gift gates,
difficulty/count boundaries, the human-leader override, scenario suppression,
retained government/emissary choices and required-failure prefixes. A V04 parent
case reaches an actual Great Library grant to the human during both exchange
paths, suspends before the second transfer and later relations, then completes
without replaying choices or grants. Other AI diplomacy children remain open.

A08 war-ally cases cover paid/unpaid acceptance, alliance-breaking requests,
admission and enemy cleanup, refusal contact timing, first-enemy return, local
intelligence gates and technology ties. Actual borrowed-technology grants pause
for government decisions before treaty/payment effects. V04/Session cases check
private recipient routing, cancellation at all three decision kinds, cosmetic
diagnostics after committed effects, and required failures/disposal. These do
not supply the remaining relation-review or audience policies.

A08 security cases cover directed human threats including dead/self slots, nuclear
shortcuts, region boundaries 1–62, truncated ratios, shared-city gating, leader
traits and independent third-party treaty terms. Military-aid cases retain both
bounds gates, including a city-marked fallback tile, and verify no transfers on
flat or cylindrical maps. V04 and war-ally Session cases now use the actual aid
scan instead of a gameplay callback. Full relation review and audience remain open.

A08 relation-review cases cover the per-call zero-start repair, final no-contact
overwrite, border marker retention/cleanup, first warnings, recent peace/contact
gates, emissary refusal/acceptance, bilateral intrusion flags, actual withdrawal,
retained decisions, senate draws and Anarchy/war effects. Joined diplomacy turns
now complete after repeated violations and no-intrusion reviews.
Arithmetic cases distinguish signed division from shifts and test signed scores,
wonder transforms, race/rank gates, nuclear pressure and AI-coordination behavior.
The V04/Session case uses actual review, military aid and war-ally policies and
checks private warning routing and cancellation. Full audiences and generated
human/AI acceptance remain open.

V05 technology-negotiation cases exercise later survey ties, blocking wonders,
sales and price thresholds, actual captured-technology choice after the donor
grant, repeated exchange, refusal/gift paths, alternate-offer rejection, required
failure/disposal and nested government decisions. Session cases prove private
routing and non-cancellable technology selection. The displayed wanted advance
does not replace V03's actual chooser. Full audience integration remains open.

V05 gift cases cover blockwise gold valuation, offered amount deduplication,
signed gift/request counters, alternative technology valuation and actual grants.
Military cases use real nearest-city and stack operations, check selective owner
counters and live destination coordinates, and exercise obsolescence and strength
gates. Breakthrough tests cover index-zero suppression and grants without donor
knowledge. Private Session, cancellation, nested government and required-failure
cases preserve committed effects. Full audience integration remains open.

V05 favor/W03 negotiated-map cases distinguish asymmetric feature memory and
city-size sharing, direct unit visibility, map acceptance gates, request wrapping
and publication failures. War cases cover sequential price rounding, signed
distrust, admission overrides, cached payment, nested two-technology grants,
mercenary/betrayal flags and failure prefixes. Actual exchange and Session cases
cover patience repetition, private prompts and cancellation. Full desktop audience
and generated-game acceptance remain open.

V04/V05 treaty cases exercise negotiated wrappers with actual stance evaluation,
hotseat attitude storage, request/contact updates and ceasefire cleanup after the
required notice. Bargaining cases cover peace reasons and wonder compulsion, gold
rounding, payment retention, live post-grant valuation, solidarity/mediated war,
refusal branches and private nested government choices. Cancellation and failure
cases preserve actual prefixes. Full audience integration remains open.

V05 demand/proposal cases exercise conditional government/avoid-war draws, immediate
versus later provocation failure timing, signed role/distance withdrawal gates,
actual relocation, tribute ages and signed amounts, aid rank/technology gaps,
wonder protection, captured request modes and retained grants. Proposal cases
cover options, treaty dispatch, ordered cancellation/expulsion, private government
choices and nested exchange/treaty cancellation. Full audience orchestration and
generated desktop acceptance remain open.

V05 conversation groups compose actual gift/map/proposal effects and retained
government choices, greetings, first-contact emissary reception, forced treaties,
later-tie denunciation and border/region notices. Cleanup cases cover fresh patience
across bounded yields, direction-specific hostility, ceasefire expiration,
ambassador intelligence, post-reset tutorial reads and required/cosmetic failures.
Session cases verify actor-to-recipient-to-actor privacy, cancellation, timeout and
single intelligence-window creation. The local audience now composes entry and
opening; production movement/turn and full desktop audience acceptance remain open.

V05 opening-treaty groups cover alliance gates and later target ties without alive
filtering, solidarity against slot zero, refused-solidarity outcomes, conditional
concession/senate/wonder draws, unsigned peace thresholds and signed cash arithmetic.
Actual government grants suspend before treaty publication; grovel grants scan live
knowledge after earlier decisions. Tests verify cached versus live payments,
required-notice failure after signed treaties, private grant routing and the distinct
zero-accepts cancellation defaults. The local audience now supplies entry and
parent composition; production movement/turn and full desktop integration remain open.

V05 audience groups now join actual scenario permission/actions, stance, emissary,
mode-one technology exchange, opening requests/threats, treaties and common cleanup.
They cover initiation and refusal ordering, live tribute/technology operands,
conditional sampling, historical targets, private grant routing and cancellation
across different reply conventions. Controlled state changes occur at retained
player decisions, not at formatting callbacks. The authored S02 action adapter
executes the real money action; the remaining action domains are still required
owning implementations. Native Core/Session coverage and the App build do not
claim production movement/turn contact integration or graphical audience acceptance.

V04 contact groups compose actual local audiences, security, advance exchange,
research/Library grants, mediated ally-war joins and ally-help requests. They cover
admission/cadence, post-audience contact publication, historical exclusions,
observer/autoplay gates, raw AI treaty transitions, player-civilization reputation,
NATO city ties, directed incidents and committed failure prefixes. Private Session
cases exercise local-mode audience refusal, nested Library government decisions,
cancel/timeout and presentation diagnostics. These service cases do not close
production movement/turn contact integration or graphical audience acceptance.

V04 turn/contact groups now compose actual contact, exchange, relation review and
ally requests. Private Library government and ally-help choices suspend stale-contact
cleanup and later turn work; disposal, required failures and cancellation retain
completed effects. Session tests reject replies from the wrong participant and
report presentation failures after cleanup. The unresolved review delta remains
an explicit failure when needed. Movement and desktop contact composition remain open.

W03/U02 contact integration cases use real audiences and Library grants during
revelation. They verify pre-meeting disclosure, deferred outer visibility, cached
versus live post-contact inputs, synchronous admission and failure/disposal effects.
Actual movement charges and relocates once before the private meeting; final
direction and cleanup wait for its reply. Session privacy, cancellation and timeout
cover direct completion and dispatcher routes, including presentation diagnostics.
These checks do not establish graphical audience or full-game acceptance.

U01/S02 creation groups retain actual contact before tutorials and caller-owned
veteran/home changes. Location cases cover sea occupancy, coastal and foreign-city
gates, first accepted coordinates, count backing and home-name/selector behavior.
MoveUnit cases preserve slot-based selection, descending counts, signed eligibility,
rectangle comparisons and destination narrowing without immediate movement. Private
Session replies, cancellation/timeout and failure/disposal preserve allocated units.
These cases do not close full event dispatch or desktop scenario integration.

V01 placement/contact groups retain real U01/W03/V04 children before capital
assignment and extra-unit admission. They cover live human exploration, disposal,
required failures, cancellation/timeout diagnostics, and private last-city restart
replies. Nested technology help preserves its full reply through Session, lifecycle,
creation and contact without granting an advance or continuing placement. These
native cases do not establish generated desktop or graphical audience acceptance.

V01 forced-removal cases distinguish human-control removal from destruction and
recreation. They cover low-byte flags, sticky stack relinking, stale carrier wakeup,
retained city fields, routes/wonders, dead-city and Ocean radius repair, and actual
foreign spy/recreation children. S02 cases cover one-level recipient resolution,
local defeat ordering, private nested government choices, stale replies and
cancellation/timeout diagnostics. These cases do not claim full event dispatch,
network execution or graphical desktop acceptance.

S02 terrain cases exercise actual city/unit deletion, post-deletion stack lookup,
two rectangle passes, full terrain encoding and remembered-feature updates.
Empty rectangles still run cityless resets without an Alive gate. Actual
last-settler/Library children retain private choices; session cases cover
cancellation, timeout and diagnostic completion. W01 rectangular parity aliases
are tested independently of the shared fallback tile. Full event dispatch and
graphical acceptance remain separate gates.

S02 civilization-action cases cover one-level selectors, Alive admission, actual
alliance expulsion, zero-result effects, source-zero/duplicate/future grants and
retained recipient/advance operands. Library acceptance recalculates the city
through the real government setter. Session cases check private recipients, stale
replies, cancellation/timeout and diagnostic completion after emissary closure.
Retained action dispatch and ordinary matching are covered below; remaining caller hooks and desktop commands remain open.

Retained S02 dispatcher groups join all eleven actions and actual nested gameplay
children. They cover live flags, final-only consumption, actual grant-notice
re-entry, real terrain/reset and destruction/Library choices, required failures
and cosmetic diagnostics after completed gameplay. A real event→creation→contact→
negotiation-event→Library chain verifies private replies and delayed money/text.
Negotiation captures the first permission before actions, while NoSchism runs all
matching events without a Loaded gate. Direct audience and civil-war callers
retain these choices before their normal work. Media cases cover wave fallback,
Sound-only gating, CD retries/close, sparse text lines and autoplay preparation.
These tests use required media/text ports; platform playback, full authored P04
substitutions, S01 suppression consumption, remaining caller hooks and graphical/desktop
acceptance remain separate gates.

Ordinary S02 trigger groups cover all seven kinds, captured turn and signed
interval inputs, controlled RandomTurn draws, live appended events, persistent
wildcard bindings and technology polling through action changes. Actual C09
capture and U06 casualty chains retain Library decisions before their later
ownership/deletion effects. Session cases cover private/stale replies, cancel,
timeout and diagnostics after committed gameplay. Required-failure, invalidated
event and disposal cases preserve completed prefixes. F04/V05/UI hooks and
general desktop/generated-game acceptance remain separate integration gates.

Retained F06 load groups use real save decoding/install and actual S02 dispatch.
Text decisions pause before music/title and invalid-unit cleanup while preserving
the world pin and client identity. Tests verify option/event gates, core input
failure, disposal, invalidation and cleanup resource-failure prefixes. Actual
cleanup retains last-settler restart/Library decisions and observes later live
scan bounds; separate cases check the local-mode and stack-budget boundaries.
Existing synchronous F06 groups also run. Host participant UI and full desktop
load acceptance remain open; these authored cases are not original-game evidence.

F04 turn-entry groups compose actual global advancement, retirement/outcome
reports and all four scenario passes. The resume matrix distinguishes runtime
and saved values, including signed nonzero reprocess flags. Retained choices
separate live turn reads and confirm that later passes do not repeat the entry
gate. Quit suppresses events; Library choices retain private recipients; disposal
and required failures preserve completed effects. Cosmetic global failures still
allow event execution and remain diagnostic failures at completion. Existing
direct/console desktop end-turn regressions run through this shared entry.
Full civilization/AI scheduling, general scenario desktop composition and graphical
acceptance remain open; browser/cross-platform execution remains deferred.

V05 city-transfer cases join real S02 matching/actions, cargo/lifecycle deletion,
C06 eligibility and C08 Leonardo upgrades. They cover descending live ID lookup,
duplicates and same-owner cession, wrapped counters, the mutable current city,
first eligible defender selection with signed cost/defense and divide failure,
event-before-unit ordering, captured turns, live post-event scan bounds and
exploration without feature-memory replacement. Private Library/text choices,
cancellation, timeout, disposal, invalid nearest-city results and required/cosmetic
failures preserve committed effects. Existing C09 tests exercise the shared
production repair. Enclosing offers and desktop negotiation UI remain open;
these are specification-derived native cases, not original-game observations.

F04 politics groups join the actual government prefix, selection/rate operations
and full V04/A08 diplomacy children. They verify imported flag clearing, private
government-to-rate handoff, diplomacy only after the rate child finishes, preference
failure propagation, calendar-driven AI announcements and recursive Library choices.
V02 cases cover captured eligibility, unrestricted identities, the human entry gate,
tutorial timing, explicit rate targets, persisted values and terminal idempotence.
Cancellation, timeout, disposal and invalid routing preserve completed effects;
existing desktop direct/console government and end-turn regressions also run.
Full civilization/AI scheduling and general desktop service composition remain open.

A01 retained assessment cases exercise actual V01 elimination, U01 obsolete-unit
retirement, nested last-settler checks and V06 human pretext decisions. They cover
pending-choice polling, ordered retirement redraw, bounded recreation, disposal,
required-provider failure, private/stale replies and completion after the active
turn flag is cleared. Existing census, assignment, government, production and
desktop direct/console regressions exercise the shared stage iterator. These are
specification-derived native cases; full generated turns and graphical acceptance
remain open.

F04 post-city cases join actual government/rates, diplomacy, assessment and
population/funds operations. Human cases verify census before financial gates,
private choices for a civilization distinct from the command actor, two real rate
children and deferred preference failures. AI cases retain human Library and
nested elimination decisions before census completion or finance, without creating
an AI participant. Explicit financial cases recheck live gates after population
acknowledgment and retain milestone/preview effects on cancellation or failure.
Private/stale replies and disposal at each stage preserve ordering. The lifecycle
case predates the A08 zero-start repair; the relation-review and contact-turn
families now exercise that production continuation.

F04 autosave cases cover each rotation residue, CP1252 byte-prefix names, local
civilization gating within directory scope, retained ordinary-writer effects and
output failures. The command case verifies that autosave can write at the trusted
upkeep boundary while manual save and world replacement remain unavailable.
Authored direct/console turns wait for government/rate decisions before saving;
resume skips autosave, and headless replay preserves the same writer effects.
Native cases exercise actual files, case aliases, backups and failed replacement.
The authored ruler name now survives ordinary save/load. These tests do not
establish full scheduling, general scenario-host composition or graphical acceptance.

V07 report and F04 ship-tail cases cover raw/capped quantities, custom capacities,
strict arrival display, current shared success at confirmation, accepted launch
without revalidation, private replies and retained failure/disposal effects. An
actual structural addition runs between upkeep capture and report; autosave waits
for the real launch decision. Direct/console advisor commands save and replay the
launched state. The isolated native driver additionally exercises the production
Spaceships menu, report, decline/confirm, exact save comparison and reload.

U04 focus cases retain actual activation/contact, distinguish initial focus from
later selection, and validate the live shared active unit after contact. Private
reply, failure and disposal cases preserve accepted prefixes. The authored
selection command uses this path; direct/console cases compare saves and replay
when the requested unit is exhausted, with and without another eligible unit.
General native chooser admission and human-phase scheduling remain open.

U04 stack-selection cases cover entry gates, complete stack validation with nine
captured rows, immediate raw wake followed by cancellation, and actual retained
focus/contact plus the originally selected slot's final revelation. Session cases
keep wake and activation separate, reject private/stale replies and retain wake
changes on cancel/timeout. The authored explicit selection command uses the same
accepted path; its direct/console save/replay cases remain part of the coverage.
General native stack-chooser admission and human-phase scheduling remain open.

The active-unit cycle family uses actual U04 work/movement and automated
children. Cases distinguish handled orders and child dialogs from player-input
waits, retain the execution actor across live selection changes, and check the
twenty-first automated pass through real zero-cost rail movement. An intervening
input wait does not reset the counter. Session cases release the command lane
for actual fortification, preserve private/stale reply rules, block world
replacement while held and release pins on completion/disposal. General native
admission remains open; these are not complete human-turn runs.

`C06.single-player-production-choices` exercises full-session pure eligibility:
owned/current tokens, foreign/stale/missing targets, input readiness, immutable
revisioned values, unchanged RNG/calculation/stock snapshot, and agreement with
the actual retained production menu. The optional native driver tests the example
policy against a loaded full game, plus pause/cancel and replacement:

```sh
python3 tools/dotnet/run_xvfb.py --xvfb /path/to/Xvfb \
  env -u WAYLAND_DISPLAY -u WAYLAND_SOCKET \
  python3 tools/dotnet/run_single_player_automation.py \
  --content /path/to/classic-text --save /path/to/generated-city.SAV \
  --probe tests/OpenCiv2.FoundationProbe/bin/Release/net11.0/OpenCiv2.FoundationProbe.dll \
  --output build/test-results/single-player-automation.json \
  --adapter dotnet src/OpenCiv2.Desktop.Automation/bin/Release/net11.0/OpenCiv2.Desktop.Automation.dll
```

Add `--record-replay` before `--adapter` to record both accepted owners through
policy execution, canceled setup, failed loading and successful replacement. The
driver requires two segments, hides the original captured input directories and
replays without Lua to the exact final owner's save. Check the sequence decoder
and both owners independently through the actual launcher:

```sh
python3 tests/desktop_replay_sequence.py \
  src/OpenCiv2.Desktop.Automation/bin/Release/net11.0/OpenCiv2.Desktop.Automation.dll \
  build/test-results/single-player-automation.json.oc2replay \
  build/test-results/single-player-automation.json.SAV
```

Repeat with `--interaction` before `--adapter` to test pausing/cancelling a task
with its score interaction visible, a frontend reply to that task command, and
closing during an interaction. This is implementation integration evidence using
an authored larger-city/funds fixture, not independent original-game evidence.

The optional Lua suite includes `observation-pages`, `observation-page-bounds` and
`observation-reports`. These cover actual Session ownership/map filtering, pure
reads, changed-revision pages, 1023 owned units through bounded pages, invalid
parameters/oversized replies, exact wide IDs, nullable report facts, all nine
advisor shapes and authority revocation. Report serialization vectors supply
already admitted immutable contracts; existing Session tests own preparation and
privacy semantics. Run `run_single_player_automation.py --observations` with the
same arguments above to execute `inspect-player.lua` against actual full-session
city preparation and all nine advisor providers, including cache invalidation.

The shared Lua groups `authored-dialog-flow`, `authored-dialog-lifetime`,
`authored-dialog-bounds`, and `authored-dialog-replay` exercise private recipient
routing, duplicate/stale/invalid input, bounded text, long waits without interpreter
resumes, pause/cancel/revocation, deadline defaults, accepted inputs retained after
revocation, script error after acknowledgement, local busy admission, and versioned
replay without Lua. The same embedded `choose-plan.lua` runs through headless
recipient replies and native `run_single_player_automation.py --dialogs` (using
the same loaded-game arguments as `--observations`). The native driver waits past
the worker exchange deadline, types a plan name, answers while the task is paused,
allows a default timeout, cancels another prompt, and closes with a prompt pending.

Four owner-replay groups exercise actual generated and loaded full-session graphs:
`G04.generated-owner-input-replay`, `G04.loaded-owner-input-replay`,
`G04.owner-replay-rejections-bounds`, and `G04.owner-replay-save-failures`.
They recreate independent authored content/services, replay without Lua, and compare
actual manual/autosave bytes and both random contexts. Coverage includes two
simultaneous automation controllers, human replies and timeout defaults, founding,
a human/AI round, command retirement, revocation while a prompt is pending, F06/S02
loaded-event/deletion completion, stop requests, changed identity/RNG/audit rejection,
pending/late capture rejection, bounded recording failure and storage failure.
Initialization hashes here label authored fixtures; no original-game or desktop
capture qualification is implied. These cases now encode/decode their journals through
`SinglePlayerReplayCodec` before replay on the independent owner. Four additional
codec groups cover exact full-width IDs and UTF-16 values, rejected target/argument
values, canonical manifest ordering and identity changes, damaged and rehashed
malformed input, unsupported versions/variants, trailing bytes, text/frame/manifest
limits, documents above 16 MiB and aggregate decoded-object limits. The codec has
no filesystem access. Desktop generated-preset capture now wraps this document in a bounded native capsule;
[the format contract](../replay-format.md) defines both envelopes.

Full-session view-context groups add actual generated-game input replay with host
cursor and selected-city changes between inputs and inside a real presentation
callback. Every recorded input kind retains its pre-execution context. The replay
starts with different host view state, restores each frame, and compares actual
save bytes and both RNG positions. Missing/mixed/wrongly restored context is
rejected before inputs; throwing/null capture invalidates export while the game
continues. Format tests cover version 2 view values, malformed presence flags,
unsupported versions and unchanged version 1 output for tapes without view data.
These are host-port integration checks, not desktop replay-launch acceptance.


The optional native launcher records generated presets with `--record TRACE` before
`--game generated`. `run_generated_desktop.py --record-replay` seeds authored existing
backup files, founds a city, completes human/AI rounds, saves and closes, then replays
with the original storage directory moved away. It compares exact classic bytes and
rejects any recreation of the original storage path. Add `--record-storage-failure`
to instead turn the manual save destination into a directory: the ordinary save
reports failure and closing must reject recording export without producing a capsule.

`run_single_player_automation.py --generated --interaction --record-replay` records
actual Lua-issued score commands, pause/cancel, frontend replies and a settled save,
then checks the same isolated headless replay without Lua. Use
`--record-pending-close` instead of `--record-replay` to close during the final
pending score command and require an explicit export failure. The ordinary driver
still covers successful closing during a task interaction when recording is off.

`tests/desktop_replay.py ASSEMBLY CAPSULE` uses a retained native capsule against the
actual launcher to check truncation, trailing data, inner/outer integrity, invalid
document lengths, rehashed profile/engine/seed mismatches, duplicate/unknown
resources, count/per-file/aggregate limits, oversized files and existing-output
preservation. These are implementation integration cases, not original-game
observations or browser/cross-platform qualification.


Loaded replay uses `run_single_player_automation.py --interaction --record-replay`
without `--generated`. `--replay-load-location outside|home|nested` selects the
source layout in private test content. For separate save directories the driver
places valid selected rules beside the save and invalid rules in home, requiring
actual F06 selection to succeed. After recording, it moves both source content/save
and storage directories away, requires byte-identical replay output and verifies
none are recreated. The profile still rejects scenario events/alternatives.

The rejection driver also accepts loaded capsules, checking load-name/location
traversal, scenario-selection names, missing/invalid selected save bytes, and
optionally an authored scenario save with `--scenario-save PATH`. The existing
FoundationProbe `--desktop-load-scenario INPUT OUTPUT` supplies that fixture; it
is not original-game behavioral evidence.


`run_setup_desktop.py --record-replay` uses the optional launcher to capture the
actual wizard. Failed content and cancelled initial setup must permit a fresh retry;
the transcript retains invalid custom sizes, Back, advanced rules, names and title
edit cancellation. The driver compares the final native save with headless replay
after moving input/storage paths away. Add `--map PATH --new-map-pattern` to require
capture of the original premade-pattern clock input; `--acceleration 1` or `2`
exercises actual accelerated F05 initialization. Recording mode covers one successful
owner; the ordinary driver keeps its existing replacement/fresh-save checks.

The actual-launcher capsule rejection driver also admits setup fixtures. It mutates
and rehashes transcript resources to verify counts, tags, flags, truncation, trailing
bytes, duplicate/missing fields, changed questions, invalid choices, missing/unused
steps and malformed selected-map data. These checks exercise the same F05 setup
adapter used by capture; no gameplay child is supplied.


The setup recording driver also accepts `--random` to exercise the graphical
random-parameter branch (with the same custom dimensions and player choices).
`run_single_player_automation.py --interaction --record-replay --wizard-load`
selects ordinary loaded recording through the setup screen, checks a failed load
and retry, and compares the subsequent recorded Lua/manual game with headless replay.
Use `tests/desktop_replay.py ... --require-pattern-clock` with a new-pattern premade
capsule to require the captured clock input and verify wrong-kind rejection.


`run_native_scenario_desktop.py` takes the same content/save/probe/output/adapter
arguments as `run_scenario_desktop.py`, under isolated Xvfb. It authors a hybrid
native package with a pinned base, two complete locales, native load events and
explicit scenario/briefing associations. It checks package/parent cancellation,
literal localized text, reordered semantic choices, generic fallback, actual
scenario setup, `.oc2save` output, damaged-save isolation, mount-independent
resume and native autosaves after a human/AI round. Screenshots and the receipt
are implementation integration evidence, not independent original-game observations
or standalone native-content qualification. `S01.native-briefing-*` adds shared
admission, missing/duplicate-reference, parameter/choice-domain and locale tests.


`S02.scenario-client-*` exercises actual native owners with separately issued
scenario leases: hidden owned reads, revision mismatch, independent read/operation/
recipient grants, player/developer rejection, S02 treasury bounds and RNG stability,
private recipient routing, frontend-only replies, timeout defaults, revocation
before execution and after accepted replies, recipient reassignment, command budget
and host retirement. It verifies that incomplete authority/task state cannot be
saved, including autosave suppression before backup rotation after revocation.
These are specification-derived and implementation-boundary tests; Lua task
execution, durable choices, replay and hotseat are not qualified by these groups.


The shared Lua `scenario-flow`, `scenario-lifetime`, `scenario-authority` and
`scenario-budgets` groups use `WithNativeScenarioOwner` to execute real Lua over
packaged S01/F06 owners. They test hidden reads without RNG draws, S02 effects
before/after a private branch, frontend-only replies, long host waits, typed
timeouts, pause/cancel/revocation, source identity and cross-profile dispatch.
Worker resource tests select both player/scenario profiles and reject an unknown
profile before execution. These do not qualify durable scenario tasks or UI
package-script activation.

`S01.scenario-script-*` validates source ownership/archive restoration, strict
catalog admission and explicit once-per-owner grants. Its owner case follows an
actual private prompt through accepted withdrawal, terminal privacy and a new
prompt, rejecting stale dialog identities. The shared Lua `scenario-package`
group runs archived declared source against this owner.
`run_native_scenario_desktop.py --scenario-scripts` uses the optional Lua launcher
in human mode and extends native setup checks with changed-source failure,
activation cancellation, labeled recovery, multiple tasks, a paused private branch,
hidden-log exclusion and untouched autosave files. These are implementation
regressions, not independent original-game observations.

The shared `scenario-step-*` groups exercise real Lua over native owner leases:
hidden reads, treasury prefixes, private choices, metadata codec round trips,
detach/restore before and after accepted replies, terminal restoration, stale
cursors, invalid state/source/schema, forged calls and resource limits. Worker
tests also cover `ScenarioSteps` framing and instruction/heap caps. These tests
do not establish full world/Session save restoration or desktop package activation
of step source.


`NativeWorkspaceCases` verifies the native retained-world component's fixed byte
prefix, canonical bool/optional reader, digest, truncation, trailing-data and size
admission, signed/stale data, fixed arrays, independent repeated installation and
preservation of fields outside its declared scope. The U03 integration case runs
actual pathfinding, restores its nonempty costs/queue and then changes terrain
costs: an unchanged goal reuses the retained flood; a changed goal recomputes it.
This is a component continuation test, not a complete world or owner save/load.


`NativeMapEntityCases` checks exact native entity backing above/below scan bounds,
null/empty/Unicode/surrogate names, token preservation, wide coordinates and
independent carrier/destination and specialist fields. It exercises spatial
allocation/release, remembered terrain, nullable coarse cells, region bit 63,
fallback binding, independent repeated installation and malformed inputs. The
combined case installs map, entity and retained-workspace components before
resuming actual U03 cache reuse; it does not recreate globals, civilizations,
process rules/RNG or a complete session owner.

`NativeWorldRecordCases` compares every retained record and full history backing
across native decode and independent repeated installation. Inputs include stale
census totals, wide coordinates, default/null payloads, Unicode and isolated
surrogates, independent treaty/regional flags and distinct saved/runtime hotseat
fields. Admission checks cover integrity, canonical tags, malformed text/list
lengths, truncation, trailing bytes and size limits. Actual F04 calendar and V03
knowledge consumers use restored values; the explicit F06 census test verifies
that native installation did not run a classic-load transformation. These tests
qualify the component, not complete owner or hotseat save/resume.

`NativeProcessCases` checks full process record equality and independent mutable
containers across repeated decodes, including nonclassic Unicode/null payloads,
full labels/leader backing and mutable rule values. It exercises malformed input,
text/list and condition-tree budgets, missing/changed executable bindings and
zero invocation during serialization. Real token wrap, city naming and rule
condition evaluation continue from saved state. Test executable stubs isolate
binding/ownership behavior; they do not qualify Lua or complete save/resume.

`NativeWorldContainerCases` exercises event aliases across fields/records,
independent equal-text backing, text after holes, raw scalar operands, preserved
runtime IDs, reset/exhausted cursors and malformed snapshots/streams. The world
container case joins every component with a fresh process fallback and rejects
late inner corruption without exposing a partial pair. Real S02 treasury dispatch
skips saved consumed effects, commits a later one-shot once, and preserves the
append cursor. Real U03 resumes its saved flood after terrain costs change. These
are whole-world component tests, not a complete session/pending-event checkpoint.

`ScenarioCommandStateCases` restores scenario command/authority snapshots into
fresh native-owner sessions. It checks unexecuted dialog requests, suspended
prompts, accepted Unicode text replies, queued default timeouts/cancellation,
revoked leases and retained completed treasury effects. Recipient privacy and
submission/interaction identities survive; earlier effects are not replayed.
Manual clocks verify remaining durations, timeout once, overflow rejection and
reentrant-clock rejection before publication. These tests use a separately
prepared world; complete owner/task/file assembly remains open. The command-state
tests now pass every snapshot through OC2CMD01 encode/decode and verify exact
re-encoding and input-buffer independence. `ScenarioCommandCodecCases` adds
queued/completed treasury restoration without repeated effects, maximum binding
admission, and checksum-valid malformed counters, authority, private recipients,
lifecycle, choices, input actors and queue references. These are authored codec
and Session integration cases, not original-game compatibility captures.
Cancellation before execution skips the retained Begin entry; clearing all
retired command/lease records still preserves the authority-used save guard.


`NativeScenarioOwnerStateCases` restores a complete native engine candidate from
owned checkpoint data without calling F06 loading or S01 setup. The authored
integration cases compare exact world/process bytes, both RNGs, retained human
input, frontend observations/queues, notices and command results before and after
resuming pending or accepted scenario choices, treasury changes and another turn.
They also compare classic export bytes after rebinding opaque map/event records,
check source/candidate independence and retained input consumption, and cover
wrong authority, extra controller/workflow rejection, failed presentation cleanup
and rebased prompt expiry. This is engine-owner regression evidence, not an
independent original-game comparison or desktop durable save/resume acceptance.


Those native-owner restoration cases now cross the OC2OWN01 file boundary before
restoration, including exact re-encoding and independence from the input buffer.
`NativeScenarioOwnerCodecCases` also restores all nine prepared advisor report
alternatives and a populated city report and checks malformed metadata with recomputed checksums, separating
structural/authority admission from accidental corruption. File scratch includes
a lone UTF-16 surrogate. This verifies durable engine-owner state; it does not
yet exercise a desktop save with a restored script task.


The shared Lua suite includes the desktop host's production `DeclaredScenarioTasks`
and OC2TASK1 codec as linked source. Three `declared-task-image-*` groups exercise
actual declared Lua steps across complete encoded engine/task restoration: pending
and accepted private choices, exact treasury effects/world/RNG state, completed
no-op restoration, paused two-task scheduling, cancellation, coroutine/mid-step
capture rejection, schema mismatch and checksum-valid malformed metadata. These
are native/WASM maintenance checks; they do not claim browser product activation
or desktop save-button installation. The existing isolated desktop worker tests
also cover the ScenarioSteps profile and its instruction/heap limits.

The declared-task flow also round-trips the OC2DSK01 desktop envelope with every
optional view field populated before restoring its engine/tasks. Native process
binding checks exercise matching factories over saved definitions, mismatched
fingerprints and rejection before a factory is called on corrupt input. The
isolated `run_native_scenario_desktop.py --scenario-scripts` driver includes actual
Save/New/Load actions during a paused step choice, corrupt/cancelled candidate
admission, removed package mounts, accepted-choice saves and completed-task reload.
These supplement component tests with the optional desktop's real UI and worker.


`S02.native-owner-pending-round-events`, `S02.native-owner-round-cancellation`
and `S02.native-owner-pending-codec-admission` cross the OC2OWN02 owner boundary
at all four ordinary turn-entry event passes. Pending and accepted choices retain
command/prompt identity, frontend delivery, explicit panel following after drained
update queues, exact world/RNG state and prior scenario
command history. Tests compare uninterrupted/restored completion, stop and cancel,
including an accepted reply from a subsequently revoked controller. Extra leases,
world pins, missing events and checksum-valid malformed extension data reject.
Settled human input still emits OC2OWN01 with its unchanged schema.

The native scenario desktop driver also saves a real turn-entry event prompt,
restores it after removing the original package mounts, checks its identity and
prior treasury effect, then compares resumed completion with the uninterrupted
owner. This covers the OC2DSK01/OC2TASK1/OC2OWN02 join with completed declared
steps; other nested mechanics and coroutine checkpoints remain unsupported.

`S02.native-replay-*` exercises OC2NRP01 initial owner images and version 6 scenario
input journals. Full and compact replay compare world bytes and both RNG states,
authority admission, declared activation, private replies, timeout/cancellation,
revocation, retirement and actual player turns. Pending and already accepted
decisions can be initial or final boundaries. Codec cases check all new inputs,
UTF-16 preservation, malformed grants/limits and unchanged version 5 saves.
Candidate failure disposes the staged game; journal overflow leaves live commands
working while rejecting incomplete capture. The optional shared Lua `scenario-replay`
case records a real hidden-state read, treasury effect and private branch, then
replays both success and failure-after-effects without executing producer Lua.
These are engine regression checks; desktop recording controls, resource capture
and hotseat remain outside this profile's qualification.

Native `ClassicTextCaptureTests` compares captured and disk text streams, including
254-byte windows, CRLF boundaries, wide physical seeks, repeated control-byte
failures and closure. Real `TextReader` file/section fallback survives changed
and deleted sources, retains missing files and refuses undeclared lookups. Relative
working contexts and native alias/symlink resolution remain distinct. Capture
limits leave live reads running while refusing incomplete export; checksum-valid
malformed snapshots exercise count, ordering, length, missing/empty and total-byte
admission. These qualify the external text component, not desktop scenario replay.


`run_native_scenario_desktop.py --scenario-scripts --record-replay` records mixed
ordinary/native owner replacements plus a fresh-process native step restore. It
hides source content/package/storage directories before replay and requires the
exact recorded final OC2WLD01 digest without recreating those paths. The real GUI
flow includes private coroutine choices/cancellation, pending and accepted step
checkpoints, completed-task reload and pending turn-entry event restoration.
Checksum-valid malformed envelope/environment inputs must reject without output.
`S02.native-replay-saves` additionally verifies successful and failed native
continuation writes, exact replayed save bytes and unchanged final world/RNGs.
These are authored desktop integration and regression checks, not original-game
interchange evidence, task-stack reconstruction or complete M5 qualification.


`S02.scenario-variable-*` covers versioned native declarations, bounded typed
values, exact old/new process/world images, actual fortress/building/naval rule
sites, pure hook inputs, queued writes, private choices and producer-free replay.
The shared Lua `scenario-variables`, `scenario-variable-steps` and
`scenario-variable-hooks` groups add real interpreter execution, failure after
committed writes and OC2DSK step restoration before/after an accepted choice.
These are authored regressions for the declared-value boundary, not original-game
interchange, editor or hotseat qualification.


`run_native_scenario_desktop.py --scenario-scripts --scenario-values --record-replay`
adds real desktop activation and state changes around a private choice. Its
independent native-component reader compares declared values and revisions in
pending, accepted, completed and turn-event saves and in both source-hidden
replay outputs. Lua assertions verify restored pages, while the frontend
observation must not expose variable names/values. Retained checkpoint files
support subsequent independent inspection. The original empty-schema fixture
remains available by omitting `--scenario-values`.

`S02.scenario-unit-command-owner` and `S02.scenario-unit-command-admission`
exercise the granted native AI-order command through full scenario owners:
queued/terminal owner images, producer-free replay, exact target identity and
owner revalidation, cancellation/revocation, S02 eligibility and unchanged
movement/RNG. The shared Lua `scenario-unit-order` case verifies hidden unit
observations and retained effects after producer failure on native and WASM.
These cases exercise order assignment; ordinary turn movement remains covered by
its existing U04/AI callers and is not redefined by the command.


### Native desktop seat-binding controls

After the Desktop.Automation build, run the actual Avalonia control probe on an
isolated display with the pinned graphics and fonts:

```sh
python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/desktop-bindings-compositor.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts \
  build/test-results/desktop-bindings --desktop-binding-checks
```

The probe renders outgoing maps, changes runtime seats twice, checks cached
private fields and obsolete callbacks, and writes a result, rendered PNGs and
embedded compiled-source identity. Its host is authored: it does not qualify
N04 setup, passwords, timers, restored Lua tasks or native hotseat save/replay.
Run the ordinary native setup driver as a regression for the shared desktop owner
interface. Browser product execution remains deferred.

### Turn timer execution

The `N03.turn-timer-*` and `N04.owner-timer-*` shared groups cover countdown
arithmetic, ordered window closure, start/stop/resume, scheduling failure, queued
callbacks, actual hotseat advancement and an accepted reply surviving expiry.
Use the native probe after the Desktop.Automation build for the real scheduler:

```sh
python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/turn-timer-compositor.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts \
  build/test-results/turn-timer --turn-timer-checks
```

This runs Avalonia's platform event loop, checks countdown expiry and cancellation,
and writes `desktop-timer.json` and the embedded compiled-source identity. It uses
authored window-closure ports, so it does not qualify modal report replies,
authentication, network peers or full hotseat save/resume. Browser execution is
deferred.

### Classic save imports with Modern defaults

Build the App solution in Release. On Linux, run the desktop fixture in a
fresh directory on an isolated display. No original installation is needed.

```sh
out=$(mktemp -d)
python3 -B tools/dotnet/run_xwayland_virtual.py --screen 1400x1100 \
  --compositor-log "$out/display.log" \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  --classic-save-checks "$out"
```

The fixture creates SAV and HOT files with the repository's own writers.
It checks player input, the rules preview, explicit data folders, local
overrides, malformed rules, scenario event sounds, Civilopedia text and
the OC2GRC10 archive. It also exercises the file picker's per-category
choices, OC2GRC11 validation, oversized ignored files, Graphics options,
cancel and reset, and captures both content panels. After moving the
source directory it reopens manual native saves and compares ordinary
replay output byte for byte with and without a local rules override.
This exercise provides no independent evidence of original-game behavior.

### Graphical hotseat new worlds

Run the actual new-world wizard and player controls on an isolated display:

```sh
python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/hotseat-desktop-compositor.log \
  python3 tools/dotnet/run_hotseat_desktop.py \
  --content /path/to/classic-content --output build/test-results/hotseat-desktop.json \
  --adapter dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
```

The driver covers candidate cancellation, two human seats, city founding,
concealed handoffs, HOT saving, real countdown expiry and restoration of the first
player's view, then replaces the game with a freshly rendered single-player world.
It records screenshots, the saved file, compiled-source identities
and selected input/artifact hashes. It sets passwords for both fresh seats,
tests old-password mismatch and cancellation, checks that a failed handoff stays
concealed, authenticates the returning player, and clears a password. Observation
receipts exclude entered secrets. It does not qualify original-game interchange,
native checkpoints or player automation.

For the separate two-city hotseat regression, add `--city-review --review-width 800`
before `--adapter`. Repeat at 1200 with a new output path. Use a 1600×1050
virtual screen and the classic text inputs. Pass explicit `--assets` and `--fonts` paths
after the desktop DLL to select full graphics and fonts. This route sets
an unlimited turn timer, founds a city, changes workers and production,
checks private handoffs and continues through unit completion and a second
city. It exits after cycling cities. Run the default route separately for
timer and save coverage.

Run the ordinary setup driver and native seat-binding probe as shared-control
regressions.

The same driver now exercises graphical HOT loading: malformed input preserves
the current game; a private load message remains concealed after an incorrect
password; cancelling that message restores the old player; successful loading
resumes the saved seat; and re-saving/reloading does not repeat a consumed event.
`--probe` selects the FoundationProbe fixture helper (default: the root Release
build). The helper authors scenario parameters and an invalid unit over the
actual generated HOT; the driver supplies `EVENTS.TXT` and records both inputs
and probe artifact hashes. Use `run_load_desktop.py` as the ordinary-load
regression for the shared candidate/cancel controls.

`ScenarioLocalSetupCases` covers S01's local scenario preparation and human
selection stages. It checks briefing reuse, difficulty/options/timer retry
destinations, retained preferences, resume flags, live simultaneous availability,
signed civilization counts, missing-name-resource membership, cancelled names
and genders, accepted prefixes, zero-count completion and the first-resume versus
last-stored-player distinction. A case follows actual F06 load events and invalid
unit cleanup with both setup stages. These are specification-derived setup
contracts; `HotseatScenarioCases` separately covers the load/reload owner and
private load access. The native graphical driver below covers desktop entry.
Browser delivery remains deferred.

`LocalPasswordChangeCases` covers N01 §9's normal/cancel/mismatch exits,
case-sensitive comparison, explicit empty versus missing input, password flag
publication, retained edits after notice dismissal, stale prompts and gameplay
admission during a pending change. Its real hotseat owner writes a HOT save whose
decoded password is checked through F06. This is an implementation round trip,
not original-game interoperability evidence.

`HotseatLoadCases` runs actual HOT read/completion and N04 resume through
`HotseatGame.LoadClassic`. It checks an unchanged saved turn/treasury, per-seat
view restoration, N01 doubled movement and final rule identity, protected private
load messages, retained money effects and invalid-unit cleanup, ordinary-save
mode conversion, post-load mode rejection, malformed input, throwing presentation
and cancellation before/after an accepted reply. A separate installed owner stays
usable. These authored integration cases do not qualify desktop HOT loading or
original-game file interchange.

`HotseatScenarioCases` exercises the complete classic scenario owner through
actual F06 events, title presentation and invalid-unit cleanup, then S01 local
setup and N01 startup. It checks password rejection before private text, revoked
load observers, delayed doubled movement and preference writes, movie suppression,
first-seat play and HOT output. Separate cases cover alternative-file RNG across
briefing/count/selection retries, failed/cancelled candidates preserving the old
game, and an initial civilization-zero observer with no human records. These are
headless owner integrations; graphical scenario entry has separate coverage below,
while original-game interoperability remains open.

The hotseat desktop driver also authors a protected `.SCN` from its generated HOT
and launches it with **Start scenario**. It checks malformed/cancelled candidate
isolation, private password rejection, masked entry with disabled undo, authored
briefing substitutions, count-to-file retry, two existing-civilization selections
without duplicates, first-selected-seat play and `Scenario.HOT` save/resume without
repeating the consumed event. It retains screenshots and the authored fixture
inputs. Run `run_scenario_desktop.py` as the single-player setup regression for
these shared controls. These authored checks do not establish original-game file
interchange or native task/checkpoint support.

`HotseatInputStateCases` compares uninterrupted and restored N04 input scheduling
for active and idle input, fortification, completed End Turn and timer expiry.
The fixture restores world components through native codecs and both RNGs,
constructs a fresh gameplay graph, then crosses the other human's handoff and
the round boundary. Exact world/process bytes and RNG checkpoints agree.
Live movement-rule/contact values demonstrate that N01 startup is not repeated;
timer callbacks and upkeep counts verify the retained round tail. Admission cases
reject pending host/player work, unanswered and accepted replies, password changes
and malformed/mismatched input state. These are shared scheduler integrations,
not durable owner/file/task or desktop native-save qualification. Mid-handoff,
private-operation and mode-adapted single-player fallback checkpoints remain open.

`NativeHotseatOwnerStateCases` captures an actual generated two-player owner after
city founding, a handoff, password setting and advisor preparation. Restoration
keeps the frontend inaccessible until authentication, rejects a wrong password
without exposing private state, and retains exact observations, reports, queued
updates and result visibility. It resumes accepted input through the next handoff,
compares future client identities, native world/process bytes, both RNGs and HOT
output, and verifies source/candidate independence. Other cases cover pending
End Turn, extra controllers/pins, password-change exclusion, cancelled/failed
candidates, guarded view/timer callbacks and classic scenario event/opaque-record
retention. This is in-memory engine-owner evidence, not a durable hotseat file,
desktop save/load UI, task continuation or original-game interchange result.

`NativeHotseatOwnerCodecCases` adds durable OC2HOT01 round trips through the real
two-player and loaded-classic-scenario owner cases, retaining exact re-encoding,
private authentication, queued results, subsequent handoff identities, world/RNG
state and HOT exports. It covers all advisor alternatives and prepared city
reports at their actual preparation boundary. Recomputed-checksum mutations test
invalid nested components, lengths, frontend counters, duplicate/missing seats,
wrong input actor/scan, unsupported fallback, truncation and trailing data. Decode
owns its bytes and neither admits a player nor changes the running source game.
An actual completed rate-edit decision retains its queued private prompt/results;
the restored historical prompt cannot accept another reply, and forged recipient
metadata rejects even with a recomputed envelope checksum.
These are engine-file tests; desktop save transactions, resources/timers, tasks
and suspended-operation profiles remain separate qualification gates.

`TurnTimerStateCases` compares native paused/restored countdowns with uninterrupted
timers across fractional rounding, clock wrap, blink phases and subsequent
callbacks. It covers expired logical registrations, stopped/failed scheduling,
invalid callback/delay combinations and restoration into an active registration.

The optional `--hotseat-owner-checks` MapProbe route uses the real generated
two-seat engine from `DesktopHotseatOwnerFixture`, restored through OC2HOT01,
and actual Avalonia controls and native timers:

```sh
python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/hotseat-owner-compositor.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts \
  build/test-results/hotseat-owner --hotseat-owner-checks
```

It checks concealment, wrong/stale authentication, exclusion of authentication
wait time, restored private inputs/client identity, real countdown expiry and
the next actual N04 handoff. Native world/process/RNG/input state agrees with the
source advanced through expiry; cancellation leaves that source live. Screenshots
cover the private gate, restored player and next seat. The receipt includes the
foundation fixture assembly's compiled identity. No product file-picker/save
transaction, resource archive, task continuation or original-game interchange is
claimed by this owner integration.

The same route also restores an untimed owner with an already scheduled callback,
prepares a private Military report, and runs the real dispatcher long enough to
consume the callback. Its `untimed/disabled-timer.json` receipt checks unchanged
observation revision, retained report and byte-identical world/process state.
The two enabled-timer variants still exercise expiry and the next handoff.

`ClassicGameplayResourcesTests` qualifies OC2GRC01's future resource set through
actual `ClassicGameplayContent`, ransom and S02 wave consumers. It deletes source
directories before the first mission/revolt/ransom/sound access, retaining
language/explicit-extension selection, section fallback and missing alternatives.
The native tests also cover immutable bytes, changed disk contents, unknown future
wave admission, count/byte budgets, incomplete contexts and malformed envelopes
with recomputed checksums. Media bytes are authored test data; the S02 adapter
records selection without claiming audio-device playback. These component tests
alone do not qualify a product native hotseat file or task continuation.

`--hotseat-file-checks` in MapProbe now exercises the actual desktop OC2DHT01
codec, native file replacement, captured-resource gameplay composition and
password-gated installation. It rejects malformed lengths/flags/timers/view
bindings with recomputed checksums, reports output-open/write/finalization
failure, and proves invalid captures never open a replacement. After deleting
source resources, it authenticates the restored engine, compares exact world/
process and player observations, resaves natively without an F06 intermediary,
and cancels a second candidate without replacing the source.

The existing graphical hotseat driver accepts `--native-save` before `--adapter`.
It copies original text data into isolated temporary storage, runs ordinary HOT
and scenario checks, then removes those copies before native resume. It exercises
the actual save/load buttons, corrupt-file rejection, cancelled/wrong-password
authentication, exact visible continuation, native resaving and the next seat.
This remains a cleanroom regression, not independent original-game interchange.

`--hotseat-continuation-checks FILE` replays the graphical driver's retained
native save through the next human handoff, including intervening AI segments.
Supply its test password with `OC2_HOTSEAT_TEST_PASSWORD`. It records bounded
first-chance exception diagnostics on failure and compiled identities on success.
This caught a V03 grant observer read through N04's absent local human; shared
grant tests now preserve the emissary draw and technology effects while skipping
undeliverable presentation. The owner probe also verifies that native saving at
timer expiry does not enable the narrower password-change action.

`HotseatRuleContinuationCases` exercises actual generated custom owners, both
N01 movement settings, F04 HOT autosave rotation, rule-capsule loading, subsequent
handoffs/autosaves and active-owner isolation. Changed installed tables reject
before gameplay or load presentation; malformed archives and scenario capsules
reject. `MapProbe --hotseat-custom-file-checks` repeats the desktop file probe with
a custom rule archive, including source removal and exact native resaving.

`run_hotseat_rules_desktop.py --content ORIGINAL_TEXT_FOLDER --output RECEIPT
--adapter dotnet DESKTOP_DLL` runs on the isolated virtual display. It generates
a real custom two-seat world with double movement, checks manual/native versus
automatic/rule saves, requires content/valid seeds for rule autosaves, removes the
rule directory, resumes the autosave, rejects a mismatched selected bundle, then
removes classic content and resumes the full native file through another handoff.
The fixture is authored repository rule data; original text inputs are hashed and
left unchanged. Graphical and native file results remain cleanroom regressions,
not original-game interchange or custom scenario/task qualification.

For the same workflow with real pure Lua rules, add `--hooks` and select
`OpenCiv2.Desktop.Automation.dll` as the adapter. The driver supplies `--human`,
validates the optional provider’s compiled identity, and captures hashes for all
six reporting inputs. Both variants require actual handoff controls, skipping
transient preparation screens until a reply or player input is available.

`HotseatTaskCases` in the shared automation suite uses the actual Session handoff
barrier and generated two-seat owner. It verifies suspended ticks, revoked queries,
retained committed and cancelled receipts without resubmission, repeated handoffs,
explicit pause retention, scope rejection and token/ownership revalidation after
return. Scenario authority cannot enter this player suspension API. Run both
native and WebAssembly task/resource suites using `run_automation.py` and compare
their reports. These tests qualify the in-process task boundary, not desktop
per-seat task controls or durable script continuation.

`run_hotseat_scripts_desktop.py --content ORIGINAL_TEXT_FOLDER --output RECEIPT
--adapter dotnet DESKTOP_AUTOMATION_DLL` drives the actual optional launcher on
the isolated native display. Two players independently start a script that ends
one turn, consumes its retained receipt after returning and then waits. The driver
checks private output/control removal at every handoff, both returning tasks,
pause retention, cancellation and the native-save gate while another seat's task
is suspended. After both tasks stop it saves, starts a new outgoing task and loads
the native game; old worker processes must exit and the new owner's script must
remain Ready. The report binds original text inputs, the authored script, compiled
sources, invoked artifacts and reporting inputs. This is cleanroom desktop
regression evidence, not durable task persistence or original-game interchange.
The final case departs while a task is paused and requires that worker to exit
and native saving to become available to the remaining player. The foundation
`N04.owner-participant-lifetime` case checks actual departures with both retirement
policies and the retained-roster versus active-human distinction.

The shared `player-step-flow`, `player-step-admission` and `player-step-lifetime`
Lua cases exercise explicit player metadata transfer over the actual session:
a completed unit-stack effect, a private dialog, pause, an accepted reply not yet
executed, source/version/cursor mismatch, retired records, malformed/corrupt
images, scoped observations, revoked leases, stale targets and preserved effects
after cancellation/error. The isolated worker framing/resource suite also runs
`PlayerSteps`. Run the full shared native/WASM suite and compare its result.
These cases do not establish complete desktop owner save/resume or step-task
hotseat handoff; metadata does not contain the engine or a Lua VM stack.

`run_native_scenario_desktop.py --scenario-scripts --player-steps` runs the joint
player/scenario controls separately from the legacy `--scenario-scripts` regression.
It saves Ready and paused tasks, removes their original script/package sources,
rejects corrupt and cancelled loads without replacing the current dialog, resumes
the player prompt in a fresh `--human` process, restores an accepted reply, then
independently finishes both task sets. It also checks terminal restoration,
explicit restart and cancellation, unchanged treasury prefixes and cursor, and
temporary-file cleanup. Add `--ordinary-player` to run the ordinary-game profile
separately: Ready, paused dialog, accepted reply, completion and cancellation
survive OC2DSP01 loading, including a fresh process after both content and script
source removal. Both profiles reject failed/cancelled candidates without replacing
the live owner. Run with the optional Desktop.Automation adapter on an isolated
display. Shared Lua cases separately exercise OC2DSK02 view round trips, version
separation, malformed lengths/flags and truncation. These are cleanroom regressions;
hotseat steps and player-step replay remain open.

`NativePlayerOwnerCases` checks OC2OWN04's explicit ordinary automation bindings
in a full native scenario owner: submission cursors, private update/effect queues,
production notifications and overflow, and authored dialogs before display,
waiting or after accepted choice/text/cancel/timeout. It preserves prior scenario
history and rejects missing/altered authority, malformed metadata and unsupported
pending gameplay commands. `PlayerStepOwnerCases` joins this engine image to an
actual paused Lua step task after city founding, then consumes the restored dialog
receipt without resubmission or world/RNG changes. This is engine/task continuation
evidence; desktop integration is covered by the graphical profiles above, while
hotseat composition remains open.


`PlayerScenarioTaskCases` runs the production joint task owner against real Lua
and ordinary/native scenario engines. It compares world/RNG and command IDs after pending
and accepted player replies, scenario effects/branches, pause and terminal
restoration. It checks one active step interpreter, Ready-without-start,
cancellation/restart, coroutine/mid-step save guards, source/schema/authority
admission and malformed envelopes. The same tests run in native and WebAssembly
maintenance hosts. Desktop controls, save/load installation and hotseat remain
separate acceptance obligations.

`NativeSinglePlayerOwnerCases` exercises OC2ONE01 ordinary generated/loaded
engine checkpoints under classic and custom gameplay. Real founding/report
commands, retired frontend submissions, subsequent rounds, explicit automation
authorization and pending authored dialogs survive encode/restore. A loaded
classic scenario preserves consumed load events and resumes pending/accepted
turn-entry text without repeating treasury effects. Component/metadata corruption
rejects before granting authority. These are headless specification-derived
checks; desktop packaging is exercised separately by `MapProbe
ASSET_ROOT FONT_ROOT OUTPUT --single-player-file-checks` and the ordinary graphical
profile above. The file probe covers atomic replacement failures, malformed
images, captured-resource removal and native resave without an F06 intermediary.
`MapProbe --single-player-save-identity FILE` decodes native save metadata without
starting a graphical owner; custom-rule graphical checks use it to compare the
archived rule identity. Fresh-setup comparisons require exact world, RNG, gameplay, resource and view
components. Owner metadata also retains new runtime identities and imported
preference/classic adapter records after setup first writes preferences; those
are excluded from fresh-game comparison. Same-owner cancellation/failure checks
still compare complete native images byte for byte.


The `player-step-handoff-*` Lua cases exercise completed and handoff-cancelled
commands over two actual N04 seats, private receipts, pause, wrong/reused binding
rejection, discarded pure-step interpreters, repeated handoff, OC2PST02 checkpoints,
current-cursor staleness and changed-owner/deleted targets. Run
`run_hotseat_scripts_desktop.py --steps` with the automation launcher to qualify
the same graphical per-seat controls and save guard as the coroutine profile.
The step profile must leave no outgoing interpreter process alive after handoff;
loading a game-only hotseat save still starts each selected script in Ready.


`N04.native-codec-cursor` checks exact hotseat frontend cursors for unused bindings,
retained commands, retired results and rejected admissions. It authenticates the
restored lease, resaves identically, checks subsequent command allocation and
rejects forged cursor bounds. Authored version 1 byte images still round trip and
upgrade to version 2 on live recapture; missing legacy submission history cannot
be reconstructed. Existing native-owner resume tests also compare live cursors.


`N04.native-player-*` covers OC2HOT03 automation authority and private dialogs
through the actual hotseat owner. Tests preserve retained old-seat receipts,
submission/delivery cursors, fresh returned-seat privacy and subsequent world/RNG.
Saved grants require both exact host approval and player authentication; wrong
passwords, mismatched scope, duplicate claims and malformed metadata reject.
Dialog cases include queued begin/cancel, pending messages, accepted choice/text,
frontend/owner cancellation and timeout. A long authentication wait cannot consume
the rebased deadline. Desktop hotseat file probes reject task owners inside a
game-only envelope, both before opening output and on forged-envelope admission.


`HotseatPlayerImageCases` adds shared native/WASM checks for the OC2HPT01 archive:
archived source and per-seat status, exact current-seat grants, inert absent-seat
restoration, repeated engine/task round trips, private pending/accepted authored
replies, later paused-seat return and one-time receipt consumption. Malformed
images and source/schema/seat/cursor/history mismatches reject. This validates
the task/engine join. `run_hotseat_scripts_desktop.py --steps` additionally
cold-loads both paused seats after deleting source/content, cancels script
approval and checks wrong-password privacy. Add `--dialog` for cold restoration
of a paused private authored choice, later effects and completed-state reload.

`NativeHotseatScenarioCases` drives declared native package setup from both local
world modes, private literal load text, two handoffs with rebound native media,
source-independent exact restoration and OC2SCN02 autosaves. It checks package
identity tampering, envelope downgrade, rejected script enabling, retry/cancel
isolation and exact approved player bindings. `run_hotseat_desktop.py --native-save
--custom-scenario data --native-scenario` exercises the graphical package path;
use `--custom-scenario hooks` with the automation launcher to exercise pure Lua
rules. These tests are specification-derived, not original-game evidence.


`S02.hotseat-authority-resume/save-choices/save-admission` exercises OC2HOT05's
explicit enabled profile through the real native hotseat owner. Cases retain
activation before/after revocation, exact grants, current-seat player tasks,
private foreign choices before/after display, accepted input, timeout and
revocation. Authentication excludes elapsed file/password wait from pending
scenario deadlines. Restored owners return to the interrupted player and compare
world/process bytes, both RNGs and the next normal handoff with uninterrupted
owners. Corruption, downgrade, wrong grants and overlapping controller identities
reject. `hotseat-scenario-owner` joins real Lua step metadata to the engine image
for pending/accepted choices and completed tasks; shared native/WASM outcomes must
agree. `--hotseat-file-checks` rejects this engine from incomplete OC2DHT01/02 files
before opening replacement output, including forged outer envelopes. These are
engine/task component checks, supplemented by the desktop transaction route below.

The shared `hotseat-scenario-image` and `hotseat-scenario-image-lifecycle` groups
exercise the production declared-task scheduler and OC2HST01 join: Ready, paused
private choices, accepted replies, terminal tasks, mixed player/scenario metadata,
changed schema/cursors, malformed images and coroutine/mid-step exclusion. Run
`run_hotseat_desktop.py --native-save --custom-scenario data --native-scenario
--scenario-scripts` with the automation launcher for actual declared-script enabling,
private recipient handoff, pause/save, source-independent cold loading, approval
cancellation, wrong passwords, effect-once continuation and later normal handoff.
The graphical fixture authors its package over the driver's own generated HOT;
original installation files supply text data, not executable behavior. No hotseat
replay or wider pending-mechanic save qualification is implied.

Add `--scenario-rules keep` or `--scenario-rules revoke` to the data-rule route
to combine fortress/Bank requirements and a Radio-dependent naval modifier with
the declared Lua task. It compares the paused private choice and completed
world/process plus both RNG streams across actual Save controls, a cold process
restart without the source files, and an additional accepted-response load.
Unit selection, city selection and two normal handoffs check the player-visible
rule outcomes and privacy. The two branch receipts retain native save images and
screenshots. Rule inspection explicitly selects the same units and waits for each
Select command and its requested hotseat round, so cached UI selection or a
temporarily empty command lane cannot substitute for settled owner input in the
world comparison. Private replies also wait for their interaction to be consumed
before following the return handoff. Add `--replay-resume` to record the cold
resumed owners and run the automation launcher's producer-free replay after
removing live storage. Its
output must equal the complete final native world. Credentials are retained in a
separate authored-test file, outside the public receipt.

`HotseatReplayCases` separately records the native owner and replays both combined
rule branches through a private choice and two handoffs. It covers wrong passwords,
new binding approval, damaged envelopes, changed replies, private timeouts, update
delivery and recording exhaustion. The shared `hotseat-scenario-rules` Lua group
also replays the real producer's operation transcript for all eight combinations
of waiting/accepted restoration, branch and task success/failure. Replay creates
no interpreter and compares the complete world/process and both RNG streams.
`HotseatReplayPlayerCases` starts with an existing player automation lease and
undelivered completed-command updates. It rejects missing initial identities,
replays further player effects and verifies revocation across two handoffs.
The desktop launcher's native-save recording/replay route now wraps version 33 in
[OC2DHR01](../replay-format.md#desktop-native-hotseat-replay-oc2dhr01).
`OpenCiv2.MapProbe ASSETS FONTS OUTPUT --hotseat-replay-checks` constructs an actual
Avalonia hotseat owner, records a new scenario binding, foreign private choice,
wrong/correct passwords, turn media and two normal handoffs, deletes its sources,
and compares complete replay world/process bytes. Frame audits also check both RNG
streams. A deliberately unstarted test task provider supplies the initial archive;
this probe does not qualify the real Lua producer's desktop lifecycle. It emits
`hotseat.replay`, `expected.world`, test `credentials.json` and a bound identity receipt.
The automation launcher's separate-process replay must reproduce `expected.world`.
Missing/declined consent, wrong credentials, corruption and changed services reject.
The same probe now runs an enabled native timer through suspend/resume, a prepared
private advisor report, actual dispatcher expiry and the next authenticated seat.
It also delivers a callback after desktop-owner disposal and checks that neither
the closed timer state nor the completed replay changes.
OC2DHR02 replay consumes exact clock/scheduler inputs after source deletion; changed
clock samples, missing/extra calls, changed state, missing frames/transcript and
unknown/duplicate delivery IDs reject. `timed-hotseat.replay`, `timed-expected.world`
and `timed-credentials.json` support the separate-process CLI check. The separate `--replay-resume`
route qualifies the real Lua producer for both combined-rule branches, including
three accepted owners per recording and fresh-process replay after storage removal.
`--timed-replay` additionally selects a two-minute human timer for the
`--scenario-rules keep|revoke --replay-resume` launcher route. It retains the
private cold-save and exact uninterrupted/resumed world/RNG comparisons, keeps a
prepared report across countdown ticks, waits for native expiry without End Turn,
checks private concealment and authenticates the incoming seat. The production CLI
replays all three accepted OC2DHR02 owners after source/storage removal; the driver
also inspects the captured clock/schedule/cancel counts and expiry state.
Broader startup profiles remain open.

Add `--joint-tasks` to that scenario route to qualify optional per-seat player
steps in the same OC2DHT03 file. The player’s unit order triggers the scenario’s
foreign private choice; cold restoration removes both script sources and uses
`--human`. Checks cover exact archived approval, suspended-player restoration,
independent pause/resume, separate treasury/rate effects, terminal reload and private
task status through two normal handoffs. The route retains state/screenshots for
assertion failures as well as UI timeouts.
Adding `--replay-resume` records all four accepted joint-task owners, including
the accepted and completed saves that retain a paused player's live binding.
Replay without `--approve-player-commands` must reject and leave no output;
explicit approval permits fresh-process replay after source/storage deletion,
with exact final world/process comparison and per-frame RNG/authority audits.

`run_hotseat_desktop.py --native-save --custom-scenario data --native-scenario
--turn-event initial` uses the ordinary desktop launcher to save a pending native
turn-event text prompt. `--turn-event next-round` exercises the same boundary
at the next global round after the saved civilization cursor. Both routes retain
OC2HOT06 checkpoints, verify unchanged engine/world/resources after malformed or cancelled replacement and
source-independent cold restoration, authenticate the recipient before revealing
the prompt, and finish the one-shot event before normal handoffs resume. The
authored treasury effect precedes the prompt; Consumed publication follows its
acknowledgment. These graphical routes exclude task authority and nested mechanic
choices; shared engine cases provide that broader coverage.

Add `--scenario-scripts` and use the desktop automation launcher to include the
declared task archive in the same turn-event checkpoint. First-entry captures
retain an unactivated Ready task; later-round captures retain a paused task with
a committed treasury prefix. The routes cancel archived-script approval, then
cold-restore with explicit approval and private authentication after deleting
all source directories. Task bytes must remain exact through pending-event
restoration; the engine comparison excludes only OC2CMD01's sampled monotonic
clock and derived checksums, since this fixture has no deadlines. Event
acknowledgment and explicit task resumption retain their separate effects,
followed by terminal reload and normal handoffs. These routes
use OC2DHT03/OC2HST01 with OC2HOT06 at the prompt and OC2HOT05 at settled input;
they do not include a concurrent per-seat player task or nested mechanic choice.


The desktop scenario technology route is exercised by
`run_native_scenario_desktop.py --technology-task --scenario-scripts --record-replay`
with the city-bearing source described in [BUILDING](../BUILDING.md). It retains
pending, legacy-upgraded, accepted and completed save artifacts; checks exact
engine/task/view state; and removes fixture source directories before cold
restoration. OC2DSK03 resource bytes must also match on subsequent restores.
Accepted-result loading deliberately supplies neither a content directory nor a
valid seed. The real Library government decision and the later Lua treasury
effect each complete once. Replay consumes recorded commands with captured
resources, without rerunning producer Lua. The existing `--player-steps` route
checks the same resource envelope around joint player/scenario tasks.
`--single-player-file-checks` additionally exercises the outer resource codec's
length, integrity and routing admission. These are specification-derived
regressions; standalone content startup and original-game interchange remain
separate acceptance gates.


`ScenarioCreationCommandCases` joins native scenario authority to actual S02/U01
creation and W03/V04 contact. It covers ordered domain/occupancy choices, home
name semantics, capacity/no-location outcomes, lifetime reuse/wrap, private
contact refusal/cancel/revocation, malformed requests and saved commands, queued
and terminal native state, replay and hotseat. Native owner restoration now also
covers waiting/accepted contact replies, revocation, audience/intelligence/gift
choices, unchanged allocation counters and request/checkpoint operand mismatch. The shared Lua creation case
runs coroutine/step forms and queued task restoration, including an error after
the unit was created. Existing classic creation tests retain live event-field
mutation during contact. These cases do not qualify the
full set of nested contact choices through the desktop graphical scenario workflow.

`run_native_scenario_desktop.py --creation-task --scenario-scripts --record-replay`
uses an authored first-contact encounter on a generated map. The Lua step creates
one unit, retains its lifetime identity and count, and suspends at the real private
emissary choice. The driver checks corrupted/cancelled load preservation, legacy
envelope upgrade, cold restoration without source files, completed-command loading
while the task is paused, the later treasury effect and terminal reload. Engine,
task, view and captured-resource bytes must match across native restoration; replay
uses recorded commands without producer Lua. The default route refuses the emissary.
`--creation-contact audience` instead restores each nested conversation/gift choice
and gives 50 gold; `--creation-contact intelligence` cold-restores a prepared P07
report before entering that audience. The encounter also restores its opening
technology-concession and peace choices. Each pending choice retains the exact prompt,
world, task and resources, and the created unit and gift survive terminal reload.
Failed tasks retain a native checkpoint for diagnosis.

The `--creation-event` variant exercises a native turn-entry event through the
same refusal/audience/intelligence routes. It retains the actual creation child,
then the later treasury/text actions and late one-shot flag. An inert saved-world
probe checks that the same unit lifetime survives and that Consumed remains false
until text acknowledgment. Both the text checkpoint and completed owner reload
without source directories. The native event uses explicit compatibility unit
mappings against unnamed classic rules; mapping tests cover reordered catalogs,
retained installed display names, absent descriptors, conflicting identities and
malformed slots. These checks do not establish standalone native startup or
hotseat turn-event persistence.

`U01.creation-sequential-contact` exercises two actual audiences during one
creation, with both city-first and unit-first contact. Repeated polling and
replies preserve one allocation and one origin publication, do not repeat the
first neighbor's sentry/city effects, and defer outer observers and creation
notices until both contacts finish. Disposing during the second choice retains
the accepted prefix; two cosmetic close failures are reported after completion.
This qualifies explicit creation/revelation cursors, not contact serialization.

`ScenarioPermissionCheckpointCases` compares uninterrupted and restored S02
permission scans after rebinding event identities, retaining the selected veto,
prepared text, actual Library government choice, one-shot tail, money effects,
live later matches and presentation diagnostics. It rejects malformed progress,
wrong child calls/participants, missing event identities and unsupported children.
The V04 checkpoint cases restore the enclosing contact permission without starting
an audience or publishing contact before its selected veto returns. These are
core continuation regressions, not native owner/file or desktop save evidence.
`V04.contact-ordered-audience-admission` verifies that the second audience tests
the live local civilization after the first closes, retaining both private choices.


`DiplomaticAudienceCheckpointCases` compares independent uninterrupted and
restored runs using the same scripted choices. It checks prepared emissaries and
offers against later live tribute, war and technology operands, actual nested
government decisions, retained scenario vetoes, one-shot prefixes, diagnostics
and unchanged world/RNG on restore. Invalid checkpoint shapes and unsupported nested
children are rejected; exchange checkpoint coverage is described below. The contact regressions
restore both ordered audiences and retain the second audience's live admission.
These are core continuation regressions; native owner/file and graphical
mid-contact saving remain separate gates.


`TechnologyCheckpointCases` compares uninterrupted and restored V03/V05 runs.
It covers research-goal lists, retained Help operands, encyclopedia/path replies,
captured best-value and interactive admission across rebuilds, accepted custom
backed advances, actual government grants, and malformed state. Exchange cases
retain the entry alliance across later refusal conditions, alternate versus
ordinary cached benefits, negative/repeated modes, direct and embedded sale
prices against live wanted technology, private grants in both directions, allied
gifts and status-failure prefixes. The actual contact parent restores both
exchanges and captured choices before publishing common contact once. These are
core continuation checks, not native owner/file or graphical save qualification.

`OpeningTreatyCheckpointCases` compares independent uninterrupted/restored V05
opening negotiations and unchanged world/RNG on capture replacement. It covers
prepared offers with live solidarity and technology operands, cached cash versus
live treasuries, grovel's live future advances and retained ascending cursor,
actual government and intelligence choices, status diagnostics, required failures,
senate draw order and invalid child/state rejection. The actual V04 contact parent
restores the opening child through its audience before common contact publication.
Native owner/file persistence and graphical mid-contact save acceptance remain
separate gates.

`ConversationCheckpointCases` compares independent uninterrupted/restored V05
gifts and conversations. Cases cover prepared menus/options, accepted off-table
gold, live best/second technologies with cached benefit, captured military
destinations with live coordinates, committed transfer before breakthrough grants,
actual private government decisions, one-time greeting/denunciation, round identity,
reception/intelligence, signed cleanup-count continuations, post-reset tutorial
reads, failures and malformed states. The actual contact/audience chain restores
a private gift grant and returns through the common cleanup and contact tail.
Native file/owner and graphical mid-contact save evidence is still required.

`FavorCheckpointCases` compares uninterrupted/restored V05 favor runs and unchanged
world/RNG at replacement. It covers retained target lists, target-zero repetition,
map redraw diagnostics, cached prices with live affordability, later treaty reads
and betrayal draws, live best/second payment advances, both private government
grants, exchange-driven repetition and required publication/notice failure prefixes.
Malformed child identities/calls/phases are rejected. The full contact/audience/
conversation path retains both mercenary grants before war publication and common
cleanup. This is core continuation evidence; native owner/file and graphical save
qualification remain separate.

`ProposalCheckpointCases` compares uninterrupted/restored V05 bargaining and
demands. It covers prepared prices against changed treasuries, retained willingness
and wonder compulsion, live technology valuation after an actual private grant,
solidarity's live target, paid/unpaid abandonment and required failure prefixes.
Demand cases retain the captured request's exchange mode and actual sale/grant
children, one-time withdrawal/request effects and live post-grant ceasefire reads.
Malformed phases/offers/child identities are rejected. Both proposal branches
restore through actual contact/audience/conversation owners before common cleanup.
These are core continuation checks, not native owner/file or graphical save evidence.

`AiContactCheckpointCases` compares uninterrupted/restored A08 exchanges, V05
ally-help and their actual V04 contact parents. It checks both selected advances
through private government/Library grants, one-sided tribute prefixes, original
recipient retention across human-seat changes, emissary intelligence, post-demand
threat reads, positive/negative cached payments and current treasury arithmetic.
Required refusal/notice failures preserve their committed prefixes; malformed
states and mismatched children are rejected. Contact restoration skips common
relation publication, then completes the correct peace or war tail. These are
core continuation tests; engine/event integration and native owner/file qualification remain.

`CreationCheckpointCases` compares uninterrupted/restored U01 creation, W03
revelation and S02 creation wrappers. Cases retain successive city/unit contacts,
entry sight/domain and original neighbors against later rule/owner/type changes,
actual Library grants, one-time origin publication/allocation and delayed tutorials.
Zero and stale allocated lifetime identities survive restoration. Classic event
objects are replaced and rebound by identity while veteran/home stay live; native
operands remain owned. Diagnostics, required tutorial failures, capacity/placement
refusals and malformed child/state rejection are covered. These do not qualify
engine continuation codecs, native files or graphical pending-creation saving.


`ScenarioCreationCheckpointCases` restores actual S02 dispatch, trigger and
permission parents through U01/W03 contact. Cases preserve prior media and
allocation, live later money/text/one-shot flags, post-contact veteran fields,
ReceivedTechnology wildcard progress and newly appended successors. A real
contact → permission → event → creation → contact chain retains the selected
veto. Cosmetic child errors survive a later text checkpoint; required text failure
keeps allocation/money but does not publish Consumed. Malformed child identities
and phases reject. Session event/trigger checkpoint admission now retains prepared contact
presentation; OC2OWN05/OC2ONE02 join turn-entry owner saves.


`NativeContactCheckpointCases` verifies the OC2CON01 envelope, independently
written initial-contact bytes, corruption/truncation, resource limits, Unicode,
zero identities and actual creation restoration. Existing contact/creation
checkpoint cases now encode and decode their actual saved graphs before restore,
including exchange, opening treaty, conversation/gift/favor/proposal, AI help,
Library grants and nested scenario permission creation. These are component
and continuation regressions; scenario creation commands now have a Session/native
owner join, and OC2OWN05/OC2ONE02 join turn-entry events. Graphical qualification
remains open.
The declared schema can be checked with
`python3 tools/dotnet/generate_contact_codec.py --check`.


`NativeCreationEventCases` checks cached creation intelligence through both event
and trigger adapters, with malformed-choice rejection and no repeated preparation.
Native scenario and ordinary classic-scenario owners retain waiting or accepted
contact replies, cancellation, optional player automation authority, exact
world/RNG and single allocation. Later money/text actions execute once and
Consumed remains late. Corrupted contact components and version downgrades reject.
Native owner replay also starts at the suspended creation boundary. These are
headless owner integrations. The desktop creation-event driver separately qualifies
native single-player refusal/audience/intelligence, later text and settled-owner
restoration; hotseat turn-event owner checkpoints remain open.


`HotseatEntryCheckpointCases` replaces N04 turn entry at every S02 pass, retained
creation intelligence and a real Library government choice. It checks unchanged
world/RNG on restoration, one-time global/wonder work, late Consumed publication,
live later passes after admission gates change, selected no-humans exits and
retained presentation failures. Malformed pass/call/child and notice states reject;
pending retirement/outcome reports remain outside this profile. The hotseat round
checkpoint case retains its saved actor and input-handled flag, resumes through
the normal handoff and reaches human input without repeating entry, treasury,
concealment or timer setup. These are continuation checks; pending host command,
authentication/owner codecs and graphical hotseat event files remain separate.

`NativeHotseatRoundCases` joins those continuations to the actorless host command,
private recipient and exact queued reply. OC2HOT06 round trips all four event
passes before the first handoff and after a completed round, actual creation
contact and technology emissaries, later text and late Consumed publication.
World/RNG, prompt, controller identity and delivery remain exact behind password
authentication. Native content and enabled/activated scenario authority compose
with explicitly approved current-seat automation. Downgrades, malformed flags and
corrupted contact components reject. `DesktopHotseatFileChecks` also writes,
loads, authenticates and resaves waiting/accepted event files through the actual
desktop persistence path. Broader graphical event interaction qualification and
other pending hotseat mechanics remain open.

The `S03.event-host-*` groups exercise the trusted single-player event-editor
session: admission, stale revisions/session IDs, shared host handles, settled
world pinning, player/scenario command rejection, save/stop exclusion, cancellation
and disposal. They cover clamp acknowledgement, malformed old files, read/write
failures and Unicode classic-encoding failure without rolling back accepted edits.
Actual ordinary/native owner snapshots cold-restore the resulting graphs and
native resource selections. Version 21 replay covers CITY lookup outcomes,
previous EVENTS bytes, failed output and tampered world/media/result audits without
opening external paths. Codec cases retain all trigger/action draft variants and
malformed rejected inputs. These are contract-derived headless integrations;
desktop event controls and original-game interoperability remain unqualified.

Desktop event controls now have separate `DesktopEventEditorChecks` coverage in
the existing `--editor-checks` probe. It exercises the real trusted owner, all
trigger/action forms, unknown CITY-name confirmation, stale and discarded drafts,
S03 count-nine/tenth-location retention, native sound selection, whole-session
cancellation, save-button gating, and actual EVENTS/BAK output. Encoding failure
is visible while accepted native text remains. Creation forms are rendered at
1100×950 and 800×600; the latter uses the editor scroll view. These checks and the
[workflow guide](../event-editor.md) do not claim original-game interoperability.

`DesktopEventMediaChecks`, in that same probe, joins the real event port to live
media archives and pre-attached ordinary/scenario save callbacks. Oversized-file
rejection stays open; Cancel and clamp notices do not publish; output failure
retains accepted media. Source directories are removed before ordinary/native
scenario restore, resave and isolated native replay. A minimal no-task scenario
provider exercises the production resource wrapper without claiming Lua task
qualification. Authored PCM is decoded; physical audio output remains separate.

`DesktopScenarioMediaChecks` adds scenario-folder transitions to `--editor-checks`:
real S02 sound selection through the captured desktop media, missing-parent
publication, home fallback, later new-folder sound edits, archive-limit rejection
before mutation, and ordinary native file restore/resave after removing sources.
The native event-media case now changes folders before its second sound edit and
qualifies native scenario archive callbacks and isolated replay with both old and
new lookup paths. Shared scenario-mode vectors verify preview is pure and retains
the existing request validation and filesystem trace.

### Native AVI decoder

`NativeVideoTests` checks P10 media input and range obligations using synthetic
raw/Cinepak AVI with silent and PCM-audio variants. Expected colors and samples
are authored independently of decoding. The actual provider cases check closed
range endpoints, source frame identity, relative timestamps, audio trimming,
cancellation, failing host callbacks, malformed input and reuse after failure.
These are decoder regressions, not original-game or graphical playback evidence.
Default runs check pre-provider admission and skip the six provider cases. Run
them explicitly with the tools documented in the [video profile](../content/video-profile.md).

`test_video_build.py` rejects missing/changed decoder deliverables, altered
profiles and relabelled source archives without executing fixture binaries.
`test_publish_notices.py` verifies source/recipe/license inclusion and rejects an
omitted video dependency or missing source. The actual Linux desktop publication
also runs the builder verifier against copied executable/version/library identity.
The provider tests use `OC2_TEST_VIDEO_FIXTURE_FFMPEG` only to encode synthetic
fixtures, keeping that system encoder separate from the pinned production decoder.

`CouncilPresentationCases` checks the private retained P09 media query for explicit
and invited councils, invalid/stale interactions, accepted replies, unchanged
world/RNG, cold restore and hotseat authentication/expiry. `NativeVideoTests`
additionally checks paced frame delivery, unavailable audio and replacement after
cancellation. The actual desktop advisor probe optionally runs synthetic video:

```sh
OC2_TEST_COUNCIL_VIDEO=/absolute/path/to/four-frame-1fps.avi \
  python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/council-video-compositor.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/m2-browser-content/runtime build/local/_deps/dejavu-src \
  build/test-results/council-video-ui --advisor-ui-checks
```

Use a silent four-frame 16×16 AVI at one frame per second, with red, green, blue
and white frames (the native decoder fixture defines the same pixel values).
The receipt records whether video checks ran. They cover actual private rendering,
skip/replay/completion, same captured resource after restore, category replacement,
reply cancellation, authentication, live timer expiry and deliberately late
callbacks. Audio uses `SilentMedia`; these checks do not qualify speakers or A/V
synchronization. Original media is not required or copied into the test tree.


`ClassicCouncilVideoTests` covers the independent archive for all three era
movies: scenario/install precedence, case resolution, empty override versus
absence, malformed/partial/corrupt components, bounded sparse-file rejection,
unchanged earlier resources, and exact source-free clip binding. Reversed authored
ranges remain unchanged for playback to diagnose. Older GRC01/02 images retain
uncaptured movies and never reopen saved paths. Graphics/wave/folder publications
preserve the original council set.

With `OC2_TEST_COUNCIL_VIDEO` enabled, the advisor probe additionally captures
classic era files, deletes their source directories, then verifies actual decoding
in ordinary and authenticated hotseat councils and in their cold-restored pending
saves. The editor archive checks exercise movie retention alongside accepted
graphics in ordinary/native saves and native replay environments. Ordinary replay
checks retain authored movie bytes through generated/loaded/setup recording and
source-free replay. This is synthetic content evidence, not an original council
movie or physical A/V qualification.

`ThronePresentationCases` checks P09 pure viewing against exact world bytes and
both random generators, owned piece/overlay snapshots, signed progress, password
concealment and two distinct hotseat rooms. The desktop Civilopedia UI probe also
checks throne controls for classic/native owners, all piece/overlay identities,
revision invalidation and unchanged world/RNG after rendering. The hotseat owner
probe runs its original Civilopedia deadline case and a separate throne deadline
case, verifying native timer cleanup without a gameplay pump.

`ThroneTextCases` covers classic mode-1 assembly, selected-language scenario/home
fallback, empty/absent sections, split provider windows, EOF/read failure and the
message bound. It exercises retained authored text, rejected selections, accepted
upgrades, explicit decline, cancellation and failure prefixes through both throne
and global-turn operations. `ClassicThroneResourcesTests` binds the real captured
source after deletion and a resource-codec round trip. The desktop advisor probe
now drives actual global-turn upgrades from a source-free restored owner, renders
the authored prompt, accepts or declines, saves the settled round and cold-loads
its persistent room state.

`ThroneCheckpointCases` checks inert restoration, mismatched-world rejection,
captured overlay mode, earlier warming diagnostics, prompt integrity, immutable
text and one-time selection/decline. Ordinary and native package owners retain
unanswered and accepted replies, exact world/RNG and private deliveries through
the resumed round. The native package case clears Scenario, which excludes throne
progress, and runs with ordinary autosaves enabled and no artificial ScenarioExport
requirement. Both exact owner and F06 continuation save paths are exercised.
Desktop advisor checks additionally
save and cold-load those pending choices after deleting the original text source,
follow the retained prompt on attachment and save the completed upgrade.

`ScenarioModePersistenceCases` uses S03's actual mode editor, then exercises
OC2SCN05 with unedited rules, live definitions/unit flags and installed tribes.
It checks inert encoding, invalid option bytes, rejected downgrades, manual
save/load, continued autosaves and exact native owners with both scenario flags
clear. Existing scenario authority retains unanswered and accepted replies under
explicit restore approval. Hotseat covers two handoffs, exact world/RNG, autosaves,
capsule loading and rejection by the single-player loader. Desktop editor checks
use the real mode controls and resource envelope, save after F06 flag clearing,
remove the source directory, and cold-load/resave the disabled-mode package.

### Free stock media

The [free-media profile](../content/free-media.md) records the pinned replacement
selection and its boundaries. `NativeVorbisTests` uses an independently authored
stereo tone and malformed inputs against the pinned provider, preserving rate,
channels, duration and owned bytes; the existing `NativeVideoTests` still cover
original-compatible AVI. `DesktopMediaChecks` decodes all 89 sound/music files,
plays both complete WebP movies with silent audio, checks independently authored
RGB frames, variable timestamps, ranges, cancellation and callback failure, and
round-trips stock fallback PCM after source removal. It preserves empty authored
overrides and earlier absent lookups when new editor resources are acquired.

`DesktopMediaUiChecks` exercises the actual media library under the isolated
Xwayland helper: movie rendering, Stop, selection replacement, silent-audio status
and window close. Rendered Pyramids/herald frames accompany its receipt. These
are replacement-content and UI regressions, not original-game observations or
physical speaker/synchronization qualification.

```sh
dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  --media-checks build/media/runtime build/test-results/free-media.json
python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/free-media-ui-compositor.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  --media-ui-checks build/media/runtime build/test-results/free-media-ui
```


`NativeRansomTextCases` joins W06's native `barbarianRansom` registry to actual
barbarian turns. It distinguishes absent/empty selections, coordinate-selected
literal fragments, malformed-content failures after accepted turn effects, private
replies, Pay/Refuse, conquest and stale replies. Settled native owner restoration
and producer-free replay compare world/process and both random streams. The
`--advisor-ui-checks` desktop probe exercises actual Save before/after the encounter,
End Turn and private Pay/Refuse controls, then repeats from the saved bytes. Pending
barbarian turns remain explicitly unsavable. These authored cases do not qualify
original-game interchange, a cold-process ransom load or graphical hotseat ransom.


`NativeCalendarTextCases` covers the archived native date-label registry, strict
annual/monthly consumption, signed P04 boundaries and actual S01 briefing
preparation (authored/fallback, current turn and both maximum-turn branches).
Native report preparation removes installed classic labels and checks restored
owners and producer-free replay. The desktop advisor probe displays the native
monthly heading across all nine categories; retained report codecs keep captured
text. This is authored regression evidence, not full standalone startup or new
original-game observations.


`NativePackageRuleCases` checks per-scenario host/package selection, inherited and
replaced rows, strict admission, throwing host loaders, actual S01 entry, native
owner replay/restoration, edited-definition capsule loading and N04 doubling
through a complete hotseat round/autosave reload. It also covers public lifecycle
notices while the hotseat view is concealed. `DesktopAdvisorChecks.PackageRules`
checks installed names/operands and actual Save controls followed by a fresh owner
from the saved bytes. These checks do not qualify standalone startup.


`DesktopPackageStartupChecks` drives actual setup, hotseat consent, Military and
Save controls with an empty classic-content field. Independently authored package
fixtures provide their rules/world/text. Host-default packages reject without a
folder, and poison classic files in the output directory remain unselected. Run
entry and resume as separate processes against the same output directory:

```sh
python3 tools/dotnet/run_xvfb.py dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll ASSETS FONTS OUTPUT --package-startup-checks
python3 tools/dotnet/run_xvfb.py dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll ASSETS FONTS OUTPUT --package-resume-checks
```

The single-player path uses its F06 scenario capsule and fresh load seed; hotseat
uses its complete native desktop save and restores seat consent. This checks
original-file-free authored scenario entry and cold load, not a complete base
catalog, ordinary generated-world startup or independent original interchange.

### Automatic desktop wonder completion

`--advisor-ui-checks` includes an authored generated-owner C06 wonder completion:
installed rule title, selected bytes, one playback request, caller hold, Skip,
stale-frame rejection, improvement help, return to input, source-free desktop
owner save/load, and no duplicate completion. A restored timed hotseat owner
checks authentication, movie cleanup without gameplay pumping, late frames and
scenario suppression. The media UI probe additionally renders the pinned
Pyramids animated WebP with its decoded sidecar soundtrack and verifies that
present-empty authored files prevent stock fallback. Audio output is silent in
these probes; this does not qualify physical audio devices.

`ClassicGameplayResourcesTests` covers OC2WVD01/OC2GRC04 selection precedence,
explicit missing/empty inputs, bounded malformed archives, exact soundtrack
retention, source deletion and explicit folder reselection. The existing editor
probe covers source-free ordinary/native media archives and legacy replay
encoding. No browser or additional Core checkpoint support is implied.

### Automatic desktop diplomatic heralds

`HeraldPresentationTests` exercises actual ordinary/native P07-to-V05 audiences,
private current-interaction reads, unchanged world/RNG, existing owner codec
restoration, options and completed-meeting cleanup. `ClassicGameplayResourcesTests`
adds OC2HVD01/OC2GRC05 precedence, authored ranges, absences, empty overrides,
source deletion, explicit reselection, legacy encoding and malformed bounds.

`--herald-ui-checks` is a focused subset of `--advisor-ui-checks`, using the same
ASSETS FONTS OUTPUT arguments. It exercises actual audience media, Skip/Replay,
repaint stability, ordinary desktop save/load, hotseat authentication/expiry and
late-frame rejection. The editor archive suite retains exact herald selections
through source-free ordinary/native save and replay. `--media-ui-checks` renders
the pinned Russian replacement through the automatic view and checks all 72
frames of its greeting/idle ranges without answering the pending question.
These are authored implementation regressions, with silent audio; independent
original-game observations and physical audio remain separate qualification.

### Authored desktop ending text

`EndingPresentationTests` checks P10/V08 arrival and competing-ruler substitutions,
annual/monthly labels, inherited P04 slots, retained prompts, empty or missing
backing, all twelve conquest history slots, and the real report tail after a
malformed narrative. `ClassicGameplayResourcesTests` checks selected-language
scenario/home captions after resource encoding and source removal, empty/missing
sections, line-versus-caption substitution, final uppercase, literal SLAM and
unterminated/oversized input rejection.

`--ending-ui-checks` is a focused subset of `--advisor-ui-checks` with the same
ASSETS FONTS OUTPUT arguments. It restores an authored pending-outcome world
from a settled native save after deleting source files, displays actual ending
captions, verifies repaint stability and existing pending-save rejection, then
follows history and Keep playing to a settled desktop save. Two fresh owners
exercise the same captured input. This is authored regression evidence, not a
cold-process pending-outcome restore or independent original-game observation.


`P10.ending-native-*` shared groups validate all four native message IDs, selected
locales, Unicode/literal tokens, empty fragments, selected-content admission and
missing-value failures. The actual native owner saves before V08, completes the
outcome, restores and repeats, then replays from the archived package; full world
and both random streams must agree. The focused ending suite also exercises the
native desktop Save/End Turn/Continue/Keep playing controls, private recipient,
retained prose and RNG on repaint, pending-save rejection and post-outcome Save.
Its save callback writes the native scenario owner codec, and restoration creates
a fresh owner in the same process. This does not qualify a cold-process pending
outcome or naturally earned spaceship victory. Native arrival unit tests cover
both ruler selections and annual/monthly formatter routing; malformed native
content must preserve V08's history and Keep playing tail.


The ending suite also checks `ClassicEndingVideos` capture, retained absence,
present-empty input, bounds, canonical OC2EVD01/OC2GRC06 encoding, backward
reading and immutable resource replacements. `EndingMediaPresentationTests`
exercises both actual V08 movie identities, private current-interaction admission,
read-only world/RNG behavior and native resource selection without classic
fallback. `--ending-ui-checks` adds original/native automatic movies, real desktop
ordinary save/load after source deletion, native owner restoration, Skip/Replay,
late-frame revocation and the actual arrival/defeat continuation tails. Set
`OC2_TEST_COUNCIL_VIDEO` to the existing authored four-frame AVI fixture to run
the real decoder branch as well; an injected decoder failure always runs.
The full advisor/media suites also regress herald behavior after sharing the
revocable player. Editor archive checks cover ordinary/native replay retention
of captured ending bytes and canonical older envelopes. These tests qualify
cosmetic playback and its caller join, not physical audio or original imagery.


Arrival-notice resource tests exercise P04 title/text substitution, retained
unrelated slots, selected-language scenario/home precedence, source deletion,
present-empty overrides, malformed selectors and output bounds. Desktop ending
checks separately supply prepared fallback prose to a real V08 notice and verify
missing-video/failure display, successful retry cleanup, read-only world/RNG and
the actual continuation tail. They do not establish the still-open number-slot-3
mapping or automatic no-video arrival text selection.


`F05.native-generated-*` covers native package-rule generation through real
single-player/hotseat setup, native city naming, runtime event installation,
invalid-profile admission, exact native owner restoration and single-player
replay, N04 movement scaling and handoff. The desktop MapProbe modes
`--generated-package-startup-checks` and `--generated-package-resume-checks`
use the normal ASSETS FONTS OUTPUT arguments. Run them in that order in separate
processes, with the same OUTPUT directory. Entry drives actual setup, Military
and Save in both modes with an empty classic-folder field and poison adjacent
classic files. Resume loads both outputs and checks private hotseat access and
subsequent Save. Single-player desktop saving uses the existing F06 capsule;
its cold load retains fresh-seed semantics rather than claiming exact native
owner restoration. Complete native catalogs and browser delivery remain separate.


`LaunchMediaPresentationTests`, `ClassicLaunchVideoTests` and
`P10.launch-native-replay` cover private accepted launch identity, stale reads and
replies, read-only media preparation, absent/invalid native resource selection,
hotseat access, native replay and captured launch archives. Existing V07 report
cases cover decline before acceptance and timeout/cancel after acceptance, with
exactly-once launch and failure prefixes. `--launch-ui-checks` takes the usual
ASSETS FONTS OUTPUT arguments and drives actual Spaceship, report, confirmation,
Skip/Replay, Continue and Save controls. Ordinary desktop saves and native owner
snapshots restore before launch after source removal, then finish the real V07
operation. Set `OC2_TEST_COUNCIL_VIDEO` to the authored four-frame AVI to include
real decoding. Decoder failure always runs. Pending launch saving stays rejected;
these checks do not claim a cold-process pending-launch checkpoint or physical
audio. Existing asset/archive probes also verify launch bytes in ordinary/native
replay and legacy canonical envelopes.


`F06.map-export-*` covers enabled/settled host admission, exact raw-map output,
unchanged world/RNG/revision, open/write/close failure and F05 premade reloading.
Its native replay cases compare attempted bytes and full final state.
`DesktopMapExportChecks` runs with `--editor-checks`: actual Save map controls,
asynchronous cancellation/stale selection/disposal, native file publication and
external-path-free replay. These are authored integration checks; original-game
interchange and OS-native picker automation remain separate.


`NativeProductionTextCases` covers native quote/choice catalogs, private replies,
changed-treasury captured prices, cancellation and denied purchases, category
penalties, sales, cargo reports/confirmation, settler cancellation, spaceship-part
retries and aggregate report bounds. Native owner restore/replay compares complete
world/RNG state. The advisor desktop suite uses city-management Buy, Cancel,
confirmation and Save controls, then a fresh desktop owner. Pending purchases
remain unsaveable; this does not add a cold-process checkpoint qualification.


The `spaceship-native-text` groups cover all 30 fragments, selected locale/calendar
labels, report values/overcapacity/Fusion, retained report versus live confirmation,
wrong/stale participant replies, cancellation, accepted launch timing, malformed
content and aggregate bounds. Native owner checks compare uninterrupted launch,
restore-before-launch, settled restore and producer-free replay. Unsupported
pending/media delivery encoding stays rejected. `--launch-ui-checks` additionally
uses actual native ship selector/report/confirmation/Continue and Save controls,
then opens the launched report in a fresh desktop owner. This is same-process
fresh-owner evidence; it makes no new cold-process checkpoint claim.

## Desktop package editor

After building `solutions/OpenCiv2.App.slnx`, run the actual editor and then the
source-free startup in separate processes, reusing the output directory:

```sh
python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/package-editor.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts \
  build/test-results/package-editor --package-editor-checks
python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/package-editor-open.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts \
  build/test-results/package-editor --package-editor-open-checks
```

The first process edits the selected behavior and script declarations, validates
and exports through actual controls, checks inherited/localized archive editing,
and removes the source directory. The second starts the exported archive through
the real wizard and explicit script-disabled recovery. It compares captured rule
and task identities and verifies the actual owner's installed behavior identity
and first player-input boundary. Per-process JSON and compiled source receipts
accompany the archive and editor screenshots. These are authored regressions;
they do not execute the declared test script or qualify original-game interchange.

For the enabled-task editor round trip, build
`solutions/OpenCiv2.Desktop.Automation.slnx`, then run:

```sh
python3 tools/dotnet/run_xwayland_virtual.py --screen 1600x1100 \
  --compositor-log build/test-results/edited-package-compositor.log \
  python3 tools/dotnet/run_edited_package_desktop.py \
  --probe tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  --adapter src/OpenCiv2.Desktop.Automation/bin/Release/net11.0/OpenCiv2.Desktop.Automation.dll \
  --assets build/desktop/content/assets --fonts build/desktop/content/fonts \
  --output build/test-results/edited-package
```

Use a fresh output directory because replay publication refuses to overwrite an
existing recording. The driver creates its archive using actual editor controls,
then runs the production launcher with real input. It records script-disabled
reference, enabled/pending, accepted-response and cold-restored behavior, cancelled
approval isolation and exact save/replay comparisons. The output contains saved
owners, recordings, screenshots and a source/artifact-bound `result.json`. The
fixture selects Go for immediate completion. Stay saves a pending next-turn
subscription, cold-loads it under new consent and compares End turn, the resulting
decision, completion and both producer-free replays against uninterrupted play.

### Desktop gameplay music

After building `solutions/OpenCiv2.App.slnx`, run:

```sh
python3 tools/dotnet/run_xwayland_virtual.py --screen 1600x1100 \
  --compositor-log build/test-results/music-ui.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts \
  build/test-results/music-ui --music-ui-checks
```

The probe uses controlled output to test real mute/next controls, replacement
serialization, unavailable explicit tracks, view lifecycle and authenticated
hotseat restoration. It compares complete world/process state, both random streams
and command cursor across cosmetic controls. It also decodes pinned stock tracks
2 and 12 through the production media path. The compiled identity, assertion list
and rendered controls accompany the result. This is not physical speaker or
original-game evidence; browser product qualification remains deferred.

### Original map-editor interchange

The opt-in observation driver uses an explicitly supplied original MGE installation
and Wine on a dedicated X11 display. It copies selected runtime/text/graphics
files into a fresh **external** workspace and creates its own Wine prefix; it does
not copy personal saves/preferences, launch UIA, patch executables, inspect game
memory or put original binaries in the repository/build. The installation remains
unchanged. The driver requires the observed English dialogs and a Wine installation
with a sibling `wineserver`; it is not a portable product dependency.

First build `solutions/OpenCiv2.App.slnx` and create the desktop export through the
existing `--editor-checks` MapProbe command. Then, substituting external paths:

```sh
python3 tools/dotnet/run_xwayland_virtual.py --screen 1280x900 \
  --compositor-log /tmp/original-map-compositor.log \
  python3 tools/dotnet/run_original_map_interchange.py \
  --installation /external/Civ2 \
  --wine /external/wine/bin/wine \
  --map build/test-results/editor/map-export-True.MP \
  --workspace /tmp/original-map-observation
```

Use a new workspace for every run. The driver selects the original first-run
defaults, uses **Load Map** and **Save Map As**, acknowledges **Map Saved**, then
reloads that output and saves a second copy. Both outputs must match every input
byte. `report.json` records original runtime/driver/input/output hashes, map
header/start arrays, screenshot hashes and results. Screenshots, copied original
runtime files and Wine state stay external; review the displayed map and success
dialogs as well as the receipt. The checked-in
[2026-12-11 receipt](../validation/m5-original-map-2026-12-11.json) contains metadata
only. Its scope and remaining domains are recorded in the
[M5 work record](../m5-desktop.md#original-map-editor-interchange).

### Original scenario and returned-save interchange

The [2026-12-11 scenario observation](../m5-desktop.md#original-scenario-and-returned-save-interchange)
joins an actual desktop `.SCN` export to observed original **Begin Scenario** and
**Save Game**, the production desktop load/save driver above, and original
**Load Game** / **Save Game** of its `.initial.SAV`. The
[metadata receipt](../validation/m5-original-scenario-2026-12-11.json) names each
file, relevant original UI choice, content/runtime identity and comparison limit.

Reproduce the original portions in a fresh external runtime copy and Wine prefix,
using the supplied original executable without UIA/patch injection. Keep original
binaries and screenshots outside the repository/build. Select the exported
`export-True.SCN` from the current `--editor-checks` fixture, choose **tribes 3**,
**Prince**, **Male**, retain **Leader**, and select **Alphabet**. Save under a new
name before ending the turn. Supply that original output to `run_load_desktop.py`
with the same original text/rules directory. Once its complete receipt passes,
copy its `.initial.SAV` to the external original workspace, load it through MGE's
normal **Load Game**, acknowledge the difficulty notice and save under another
new name. Do not substitute the driver's later `.SAV`: that file includes its
separately authored scenario/event regression.

Use the cleanroom CLI's stored inspection on all four files. Compare map/scenario
records and the declared gameplay fields; account explicitly for scenario-entry
city processing/research selection and subsequent token/text-index/view changes.
Original RNG is uncontrolled and no byte-identical whole-save claim is made.
The initial fixture has synthetic rules and blank city names; this observation
uses original stock rules to interpret its exported world. Matching custom-rule,
event and resource interchange needs separate fixtures and observations.

### Original one-time event interchange

The desktop `--editor-checks` run also creates `event-interchange/INTEROP.SCN`
and `event-interchange/EVENTS.TXT` through actual event/scenario controls.
`DesktopEventInterchangeChecks` authors Turn(-1), the distinctive one-time grant
message, ChangeMoney for civilization 1 with amount 23, and JustOnce. Finish must
write the file; scenario export must leave the live event unconsumed and omit its
serialized list so original scenario startup selects the separate EVENTS text.
This adds one named desktop check, not independent original evidence by itself.

For the [recorded original observation](../m5-desktop.md#original-event-execution-and-consumption-interchange),
copy both exact exports to a fresh external original runtime workspace and use
**Begin Scenario**. Choose **tribes 0**, retain the Prince/Male/Leader defaults,
acknowledge the authored grant message and save as `consumed.sav`. Inspect its
event record and treasury through the cleanroom CLI: one Turn event, actions
`0x2049`, receiver 1, amount 23, treasury 23. Run `run_load_desktop.py` against that
original save and its stock text/rules directory. Its first `.initial.SAV` must
retain those values. Load that exact first output in the original game, skip the
settler with Space, and save after advancing to turn 13. Verify treasury remains
23, the event remains consumed, and the authored message did not repeat.

The [metadata receipt](../validation/m5-original-event-2026-12-11.json) binds the
editor, original outputs and desktop input/output. Preserve screenshots and the
original runtime externally. The later authored scenario/event checks in the load
driver have separate provenance and are not evidence of this original event.
Other triggers/actions, matching custom rules and pre-consumption saves require
their own qualification.

### Original indexed pixel-editor acceptance observation

`run_original_pixel_observation.py` uses the original English MGE unit editor and
ordinary BMP output to resolve S04's indexed OK pair. It requires the existing
`INTEROP.SCN` emitted by `DesktopEventInterchangeChecks`, Pillow, Wine and a fresh
external workspace. It copies only selected runtime and top-level TXT/GIF inputs;
existing saves, personal settings and executable patches are not copied.

```sh
python3 tools/dotnet/run_xwayland_virtual.py --screen 1280x900 \
  --compositor-log /tmp/oc2-pixel-compositor.log \
  python3 tools/dotnet/run_original_pixel_observation.py \
  --installation /path/to/original/Civ2 \
  --wine /path/to/wine/bin/wine \
  --scenario build/test-results/editor/event-interchange/INTEROP.SCN \
  --workspace /tmp/oc2-original-pixel-new
```

The native menu, original eyedropper, Clear, palette selections, Cancel and OK
must execute. Assert that Cancel preserves the baseline file, that the sampled
logical9 paints become logical7 on acceptance, and that logical10,201,17,19
remain unchanged. File index9 must survive: it is logical19, not the encoded
source color. Compare every output pixel against the source backdrop and all
sheet pixels outside the edited sprite against the baseline; compare palettes
too. The final result and limitations are in the
[metadata receipt](../validation/m5-original-pixel-2026-12-11.json). Original images,
BMPs and runtime remain external. This establishes the specific indexed pair,
not general native color APIs or cleanroom desktop pixel integration.

### Original five-family asset interchange and capture key

`run_original_asset_interchange.py` consumes retained authored exports from
`--editor-checks`. Run that desktop producer first; then run the original driver
three times with fresh external workspaces and `--unit-control none`, `first` and
`center`. The controls paint logical10 at (0,0) or (32,24), or leave the unit alone.

```sh
python3 tools/dotnet/run_xwayland_virtual.py --screen 1280x900 \
  --compositor-log /tmp/oc2-assets-compositor.log \
  python3 tools/dotnet/run_original_asset_interchange.py \
  --installation /path/to/original/Civ2 --wine /path/to/wine/bin/wine \
  --scenario build/test-results/editor/event-interchange/INTEROP.SCN \
  --units build/test-results/editor/pixels-False-False/exported/UNITS.BMP \
  --sheets build/test-results/editor/asset-targets-False/exported \
  --workspace /tmp/oc2-original-assets-new --unit-control none
```

The original unit, city, improvement, terrain and river editors must load and
write their selected sheets. Assert Cancel byte preservation, exact full-sheet
pixels under the sampled-key capture/composition contract and complete RGB palette
preservation. Original runtime, BMP outputs and screenshots stay external; only
the [metadata receipt](../validation/m5-original-assets-2026-12-11.json) is checked in.
The [work record](../m5-desktop.md#original-asset-interchange-and-capture-key) records
the independently resolved key detail; the subsequent
[capture correction](../m5-desktop.md#sampled-pixel-capture-and-legacy-replay) records
its implementation and compatibility checks. This is
not a complete asset/editor or qualitative presentation acceptance claim.

### Original connected terrain banks

`run_original_connected_terrain.py` takes the same arguments as the five-family
driver above. Supply the authored distinct-palette `--editor-checks` exports and
a fresh external workspace with at least2 GiB free for Wine. It creates two
marked TERRAIN sheets only in that workspace, giving all32 connected cells
distinct colors and using a different set of colors for bulk import.

The driver checks all16 Hills and all16 Mountains after scenario load and after
confirmed Import All, plus the immediately refreshed outer draft. Each captured
64×32 canvas must uniquely match one input cell at all2,048 source-pixel centers.
It checks that initial Cancel and bulk/outer Cancel leave the disk file unchanged,
then paints Mountain16, accepts it and compares every output sheet pixel and RGB
palette entry. The [receipt](../validation/m5-connected-terrain-2026-12-11.json)
records the source-to-target mapping and exact source/capture hashes. Inputs,
original outputs and runtime remain external; no original game implementation is
part of the driver or build. Completed exploratory Wine prefixes are disposable;
the reports, marked sheets and captures are the observation artifacts.

This resolves the P03/S04 bank disagreement. The observation alone does not
qualify the cleanroom integration. `ConnectedTerrainCases` now checks every
initial/accepted connected sprite and a pre-change v38 rejected-command fixture
followed by newly admitted v39 commands. `DesktopAssetTargetChecks` adds first/last
Hills/Mountains edits in ordinary and native owners, exact sheet output and
source-free save/replay. `DesktopTerrainArchiveChecks` also checks accepted relief
through actual map drawing, parent Cancel and restored owner resources. See the
[integration record](../m5-desktop.md#connected-terrain-desktop-integration).
