# M5 desktop work record

**Desktop M5 complete with explicit deferrals, reviewed 2026-12-12.** The
[acceptance audit](m5-acceptance.md) records the Linux results. The user
deferred [protected classic HOT interchange](m5-acceptance.md#protected-interchange-handoff)
with the original game. The failed original controls remain part of this record.
The audit supersedes earlier progress notes for desktop
[M5](implementation-plan.md#m5--complete-scenarios-editors-ui-and-hotseat),
including its four scenario rule integrations. Browser product delivery is
deferred by the user. Shared native/WASM Lua tests remain required maintenance
evidence when interpreter machinery changes; they do not qualify the browser
product. Existing M2/M3/M4 platform deferrals remain explicit.

## Desktop corrective review

The [12 December index](validation/m5-desktop-corrections-2026-12-12.json)
identifies Linux Release builds and reports for the four review findings.
These are cleanroom runs through production controls on virtual displays.
The test harness supplies file choices. Earlier entries below retain their
original builds and scope.

* **Standalone authoring (G13, G14, R01).** The scenario continuation loader
  already recovered the package and media. It now attaches the current-world
  exporter for a standalone autosave too. Availability follows the owner's
  exporter and desktop workspace. The classic editor probe confirms that an
  unsupported owner has no package button.
  `DesktopWorldPackageChecks` ran six processes. Export and open passed 19 and
  17 checks. End turn produced `Single-Ca_Auto.oc2save` before manual Save.
  Manual restore and revised startup passed 14 and 16 checks. Autosave restore
  and revised startup passed 15 and 16. Each path retained the scenario identity,
  unit count, edited technology and AI value, sampled graphic, sound and Radio.
  Continued play did not repeat consumed events. The accepted treasury edit
  reached 888 in each new package and its four notices fired in order.
  F04 scenario continuation still uses a fresh seed. Exact manual owner
  restoration and new scenario startup retain their different semantics.
* **Options (G19, G20).** F03 bit `0x80` selects the P01 movement pointer.
  The desktop uses the nominal eight edge zones around the active unit in
  Move pieces mode. It rechecks the active binding and submits through the
  same U02 movement command as the directional buttons. The restored classic
  menu test covers ordinary picking while disabled, drag, Escape, duplicate
  release and one accepted step. F03 bit `0x40` enables P05 unmodified Enter
  through the P06 close action. Bundled controls exercised both states, Shift,
  rename focus and autosave restoration in both modes.
  The initial option review connected Fast slide and the U02 enemy pause
  callback to the map timeline. That build only extended an existing slide
  and missed pauses for visible unanimated movement. The follow-up below
  separates the pause from the 80 and 200 ms desktop slides. The restored
  movement test observes the fast frame. The view coalesces slides within a
  pump, checks the observer and both visible endpoints, and drops private
  presentation at handoff. Timing is a desktop choice. Other groups retain
  their existing game, report, media and session consumers. The review
  traced waiting and autosave to turn processing, advice and tutorial flags
  to gameplay prompts, sound and music to presentation, graphics to the
  corresponding reports and movies, and message flags to city processing.
  F03 persists the two clear-chat preferences before applying multiplayer
  changes. P05 reserves Chat for network modes. This review makes no claim
  of complete classic sprite or input timing replication.
* **Guidance.** The editor and [build guide](BUILDING.md) describe eligible
  owners, accepted rule/event changes, variable defaults, supported media,
  fresh events and renewed script consent. Live variable editing retains its
  [separate evidence](#scenario-values-and-console-privacy).
* **Shared storage (G14, G15).** The earlier `m5-post-forms` bundled run used
  separate mode directories. The replacement `DesktopBundledContentChecks`
  uses one storage root, including preferences, both Generated and Loaded
  destinations, F04 autosaves and their backups. Entry, cold resume and
  autosave load passed 153, 106 and 44 checks. An extra copy preserves the
  pending hotseat choice before joining replaces the generated file.
  The three processes check byte preservation of opposite-mode saves, resume
  play, and replace and decode each Loaded file after reopening the autosave.
  Generated and stored scenario probes also repeated the legacy-name and
  replacement-failure checks below. Package editor recovery passed 41/14/11
  single-player and 41/10 hotseat checks across authoring and fresh starts.

The [acceptance matrix](m5-acceptance.md) reconciles the remaining exit
criteria and retains the original HOT controls and requalification procedure.

## U02 enemy movement pause follow-up

Core selects the 10- or 15-tick pause at [common finish](algorithms/U02-movement-and-zones-of-control.md#common-finish).
The desktop now holds the next gameplay operation at the pump boundary for
10 ms per requested tick, even when no slide was produced. Rendering and
timer callbacks continue. The delay is observer-local and clears on handoff,
control change or restoration. It is absent from saves and replay inputs.

The `--advisor-ui-checks` regression drives the completion callback without
a slide and checks a queued menu command at 99 and 100 ms. It also checks
the 150 ms deadline, observer mismatch and concealment. The U02 foundation
cases cover the separate Core decisions for animated, unanimated, hidden
animation and skipped pauses. These checks supplement the indexed M5 runs.

## Acceptance inventory

See the [desktop acceptance matrix](m5-acceptance.md) for current exit decisions.

The following gates retain the original plan's scope. Existing foundations or
an isolated passing test do not close an integrated gate.

| Gate | Required desktop result | Incremental evidence and gaps at the time of each entry |
| --- | --- | --- |
| Scenario authority | Separately enabled host-issued scenario client, owned near-global observations, explicit mechanic operations, identity and grants; player scripts cannot acquire these capabilities | Host-issued client and shared Lua tasks now join the native owner with bounded hidden reads, S02 treasury, aggression, retained technology and unit-creation effects, tokenized AI unit orders and private prompts; explicit package activation, durable native authority and producer-free replay are implemented; declared hotseat engine authority and private handoffs are integrated; desktop task hosting and OC2DHT03 step files are integrated; joint player/scenario cold restore is graphically qualified; additional mechanics and event hooks remain |
| Event composition | Classic and native event definitions feed the same S02 model; reactive and random-turn callers retain action order, wildcard state, reentry and late one-shot publication | Native setup, quiescent saves, turn-entry text and nested technology/creation owner checkpoints bind definitions, runtime state and exact media sources; Library government choices and creation contact/intelligence/audience branches have desktop save/load/replay evidence; other nested mechanics, hotseat event persistence, platform playback and reactive caller qualification remain |
| Private choices and effects | A real authored scenario observes hidden state, performs effects and suspends for a private branch; remaining effects resume once | Actual Lua branches now exercise granted effects, private choices, accepted replies, timeouts and failure prefixes; native step branches and declared values now survive desktop save/resume/replay; hotseat private step choices now join desktop save/resume; event stages and nesting/cursors remain |
| Scenario setup/content | Complete S01 setup, authored resources and final-alternative briefing association, safe candidate failure and ordinary saved event-state restoration | Classic and hybrid native desktop launch, briefing and quiescent continuation are integrated. Declared step-task and turn-entry text continuation is integrated; nested technology and creation engine continuation has save/replay coverage, including desktop Library government and creation contact/intelligence/audience choices. Other nested callers and full media remain; the bundled registered English profile and exact native desktop manual saves now have standalone entry/cold-resume evidence |
| Standalone native content | Redistributable rules/names and every required runtime text family, provenance, semantic message/input/default registry, five-component locale selection, dynamic advice, credits and briefings | Format contracts and per-file inventory exist; selected native/classic credits now have content readers and a desktop About view, alongside briefing/council/encyclopedia and live-name production-advice and native throne-text consumers; native city names and production preferences now join actual single-player/hotseat founding, advice/autobuild and owner restoration/replay; native ransom variants now join actual barbarian turns and private replies with settled owner save/replay; explicit package-rule desktop startup now works without classic files, with separate-process single-player/hotseat save restoration; native generated-world startup now uses real F05/W02 setup in both local modes; tutorial, city/turn notice, government/rate, research, Foreign Minister/embassy, local diplomacy, movement/combat, unit-action/lifecycle, production transaction/choice and spaceship report/launch text consumers now have native bindings with desktop restore evidence; the approved stock rules/names and independently authored English catalogs now ship for all registered consumers, including actual empty-folder single-player/hotseat entry and exact native cold saves. Other unregistered consumers and wider presentation acceptance remain |
| Editors/interchange | World/scenario/rules/asset operations, apply/cancel and classic exports; exported maps/scenarios/assets load in the original game | S03 unit/city mutations now join explicit single-player host authority, desktop Apply/Cancel, native continuation and audited replay; direct civilization/turn and name edits also join owned host inspections, desktop drafts and world/process replay audits; technology edits now have desktop single/bulk controls, actual private grant dialogs and native restoration; forced research choices and normal completion also have desktop controls, retained private Help/goal/grant/government dialogs and native restoration; force-government selection now has desktop controls, actual government/rate dialogs, trusted host/replay integration and native continuation with shared holds; scenario parameters now join trusted revision checks, desktop Apply/Cancel, direct map actions, native retention and replay v14; classic scenario export now has a desktop picker, F06 writer effects, truthful failure outcomes and replay v15; scenario-mode confirmation, retained preparation and folder/initial SCN creation now join desktop controls and isolated replay v16; terrain/features now join trusted Apply, desktop drafts/repeat, imported terrain metadata and replay v17; unit creation now joins trusted replay v18, desktop owner/type/filter preferences, retained contact decisions and native owner/file resume; destruction now joins trusted commands, real private lifecycle choices, queued/pending native restoration and replay v19, with desktop confirmation drafts and restored private controls; human-control and reveal commands now join trusted revisions, client revocation, retained rounds, authorized map projection, replay v20 and native-owner continuation; desktop control drafts now rebind frontend/tasks, retain the cursor and restore authorized native map display; completed-round pauses permit returning from No Human; classic EVENTS content encoding now covers all trigger/action forms and retained preambles/trailers, and atomic native replacement retains EVENTS.BAK; Core live event editing now covers accepted drafts, S02 cancellation, limits and export acknowledgement, and explicit native media reconciliation persists edited graphs through snapshots and native owners, with trusted session admission, gameplay/save holds, native resource inspection and isolated replay v21 now integrated; desktop event forms now join all trigger/action choices, draft and whole-session cancellation, declared native audio and classic EVENTS/BAK output; edited classic media now joins fixed-directory live/save/restore and native replay; scenario-folder media now joins live/save/restore/replay contexts; custom ordinary event saves now join native and rule-bound continuation; S04 technology-rule drafts, CIVILIZE encoding and RULES/BAK publication now join trusted session holds, native restoration and replay v22; exact live definitions survive F06 capsules and autosaves; desktop technology-rule controls now stage names/fields, inspect live usage, repair invalid graphs and report RULES/BAK outcomes; nested icon/asset editing remains open; improvement/wonder drafts and ordered IMPROVE/ENDWONDER export now join trusted session holds, exact native/F06 continuation and replay v23; desktop improvement/wonder controls now stage fields and names, preserve first-wonder expiry and report export outcomes; unit-rule output now covers signed UNITS rows, prepared RULES/BAK files and ordered aliased event-name propagation; unit drafts now preserve full flag metadata, captured numeric bounds and event-before-rule Apply with reported failures; unit flag metadata now survives native owners, F06 continuation/autosaves and existing replay; trusted unit sessions now enforce exclusive drafts, independent ordered EVENTS/RULES outcomes, native media reconciliation and replay v24; desktop unit controls now stage all fields, names and abilities, retain hidden values, and preserve renamed classic media through native save/restore; terrain-rule drafts and classic TERRAIN output now cover signed fields, omitted-row mapping and base/resource publication; terrain host sessions now add exclusive drafts, retained output failures, exact native/F06 restoration and replay v25; desktop terrain controls now cover all offered rows, numeric/reference fields, hidden/imported value retention and native output feedback; tribe-rule export now covers ordered GOVERNMENTS/LEADERS/CARAVAN output with retained source gender and title tails; tribe drafts and CITY rewriting now cover first-owner lookup, retained signed imports, government/title/commodity names and atomic file output; tribe parameters now survive ordinary/scenario F06 capsules, hotseat autosaves and native resaves; trusted tribe host sessions now add exclusive holds, ordered independent CITY/RULES outcomes, native/F06 retention and replay v26; desktop tribe controls now stage all supported fields/names, retain imported values and report separate CITY/RULES outcomes; COSMIC export now retains ordered staged values, source comments and read-window/EOF behavior without changing live parameters; cosmic drafts now load F03 defaults and DEBUG descriptions, preserve saved live values and clamp named edits without live publication; trusted cosmic sessions now hold gameplay before resource reads and record RULES/DEBUG inputs plus export outcomes in replay v27; desktop cosmic controls now load resource descriptions/defaults, stage bounded values and export without live publication; generated sessions now resolve rule resources from the selected content home independently of saves; unit sound routing now covers staged values and six roles with exact P10 resource names and prepared native replacement; trusted sound child commands now retain parent holds and audit directory/WAV outcomes through replay v28; desktop native replay now retains first wave bytes and absences independently of later resource publications; desktop sound output now preflights native aliases, publishes captured live/save resources, survives cold restoration and joins ordered native replay through OC2ENV02; ordinary generated/loaded/setup replay now retains semantic content paths, frozen startup inputs and ordered sound media; sound controls now join staged role selection, scenario/home/captured previews, explicit replacement and async cancellation; image sheet codecs now cover all twelve layouts, palette-preserving BMP/GIF import, keyed source composition, shield markers and exact BMP output; accepted asset families now retain bulk imports and compose scoped sheet writers with prepared native output; source-pixel drafts now cover strokes, brushes, keyed undo, markers and import refresh independently of acceptance; accepted graphics now have bounded lossless native archives carried by save resources and initial replay environments; import picker workflows now join bounded native file capture, classic path/type admission, staged single imports and confirmed independent bulk imports; trusted asset source queries now resolve staged rule targets under active parent session/revision checks; city-family bulk imports now join standalone desktop controls, callback holds and source-free native saves/replay; confirmed classic sheet export now joins current editor authority, native file replacement and isolated replay v32; raw map export now joins trusted desktop selection, unchanged world/RNG and isolated output replay; pixel acceptance and nested imports now join desktop save/replay and independent five-family original output checks; connected Hills/Mountains now join initial/accepted rendering and desktop targets with versioned replay admission; other S03/S04 editors, multiplayer mode toggling and wider interchange qualification remain |
| Reports and presentation | Complete advisors/history, diplomacy/chat, Civilopedia/technology links, council/throne and meaningful media; explicit preparation, read-only drawing and layout-independent outcomes | Desktop Civilopedia and ten prepared advisor report panels (including casualty history) are integrated; classic MENU now selects all nine prepared reports and seven Civilopedia categories through the existing private preparation/open handlers; prepared owner/calendar text is retained; wider P01–P10 presentation and final acceptance remain |
| Council/media | Accepted-state/same-line/seen-category/opinion/three-chapter semantics; supported authored media decoding, fallback, completion, skip/cancel and incoming events during playback | Private authored/classic council interactions, retained selection and native saves, F04 invitations and hotseat expiry are integrated. Independent AVI range decoding now has synthetic raw/Cinepak/PCM tests; a source-pinned Linux provider now joins build/publication; native authored council playback now handles skip/replay and hotseat privacy; classic era AVI capture/binding now survives source-free saves/replay and plays in ordinary/hotseat councils; automatic classic/native defeat and arrival movies now join private V08 notices, captured saves/replay and cosmetic Skip/Replay; accepted spaceship launches now join private launch media and exactly-once V07 continuation; automatic per-owner stock playlists and music controls now join single-player/hotseat views with explicit-track priority and foreground/privacy cancellation; physical audio/video alignment, original ending artwork and broader media acceptance remain |
| Hotseat | N04 roster/password/setup, one world, correct humans/participants/actor/resume transitions, per-seat views, save/resume and two concealed handoffs | Signed introduction state, retained password/view handoff, shared gameplay commands, Quit/Retire, local options/roster selection and actual Session round scheduling are implemented with an outgoing-seat authority barrier; desktop generated/classic scenario setup, protected handoffs, timers, HOT save/resume and settled native save/resume with captured resources are integrated; ordinary custom rules and their autosaves/native manual continuation are integrated; explicit player-task native continuation is integrated; Classic scenario custom rules now share native manual continuation and rule-bound autosaves; native package setup and exact continuation are integrated; desktop scenario step hosting/files are integrated; joint player/scenario cold restore and private task status across two normal handoffs are graphically qualified; shared rate holds and queued/waiting/accepted rate-dialog continuation now persist with private authentication; native-save hotseat replay now captures untimed/timed handoffs and accepted owners; native scenario-save replay now includes restored player leases; other suspended mechanics, ordinary-player/startup replay and original-game interchange remain |
| Automation handoff | Conceal console/output/completion/observation caches; detach outgoing subscriptions and suspend/resume tasks under restored authority | Player task suspension/rebinding joins session revocation and current-target checks; desktop per-seat coroutine/step tasks, output/control concealment, pause retention and replacement disposal are integrated; explicit per-seat task files now restore after script approval and private authentication; scenario authority now survives engine handoffs and OC2HOT05 restoration; desktop scenario step hosting and OC2DHT03 files are integrated; joint player/scenario cold restore, independent pause and two normal handoffs are graphically qualified; wider pending mechanics remain |
| Durable task continuation | Versioned sidecars/checkpoints, script hashes, cursors, accepted-command reconciliation, typed scenario data and pending private choices; no persisted VM stacks | Declared scenario steps, typed values, grants and private decisions have complete native desktop checkpoints and explicit recovery; OC2DSK03 retains remaining classic resources and has source-free cold-load/replay evidence for pending technology and creation commands, including an authored creation audience with prepared intelligence, technology concession, peace and gift choices; joint player/scenario engine images now have native desktop controls, archived-source save/load and private dialog restoration; ordinary-game full task owners now retain archived resources and scripts; ordinary and native-scenario rate commands retain queued/waiting/accepted decisions, shared holds and player-task ownership; OC2HOT03 preserves current-seat engine authority and private dialogs, and OC2HPT01 joins archived per-seat task state to engine history, packaged with resources and private desktop state by OC2DHT02; OC2DHT03 now packages declared hotseat scenario steps and optional player tasks; joint player/scenario cold restore and operation replay now have graphical evidence, including timed private handoffs and restored player leases; event cursors beyond supported boundaries and broader player-step startup replay remain |
| Replay and editor authority | Replay task operations and choices without executing producer Lua; retain scenario authority across handoff and explicitly separate editor capabilities | Owned native engine replay now records scenario authority, operations and private decisions without producer Lua; desktop captured-resource replay is integrated; single-player editor access is explicitly host-issued and replayed; native-save desktop handoff replay now includes private authentication, exact captured resources and enabled timer services; initial player leases now join native scenario-save replay under fresh approval; ordinary-player/startup profiles, excluded mutations and other editor operations remain |
| M5-R01 | Scenario package/editor rule selection, exact resources/fingerprints/grants, explicit enabling and safe missing/changed-resource rejection | Native package/owner binding, source/grant capture and failure isolation are integrated; offline editor behavior/script selection, exact archive round trips and fresh-process recovery startup are integrated; editor-produced single-player step packages now retain waiting/accepted choices through cold restore and producer-free replay; wider editor/profile exit review remains |
| M5-R02 | Scenario facts/restrictions at existing terrain/building sites, actual editor/player/direct/queued/AI callers and safe explanations | Declared values bind through existing terrain/building checks and survive desktop saves/replay; real player production/work commands, stale permission resubmission and accepted queued fortress completion now have native-owner save/replay evidence; trusted terrain-editor bypass, A03 terrain recommendations and deleted/reused worker targets now have native restore/replay evidence; human capture now checks production repair against declared facts and new-owner knowledge through the P06 window and settled save/replay; native scenario capture at the required P06 window now has retained owner support with prior one-shot events and accepted replies; actual AI building choice after completion now has full-round, native restore and replay evidence under allowed/revoked permission; actual AI worker selection and farmland completion now have full-round native restore/replay evidence under allowed/revoked permission; other transfers and remaining editor callers still need qualification |
| M5-R03 | Scenario changes to technology/persistent inputs reach city/unit operands and calculations with correct arithmetic/failure prefixes and save/replay | Declared scenario writes and actual technology grants now join Temple content, Barracks city-turn charges and naval movement allowances through native checkpoints/replay; V03 decisions retain their existing continuation evidence; remaining modifier sites, arithmetic/failure prefixes and wider callers remain |
| M5-R04 | Exact effect stages, V03 grant/Library/government order, private branching, persistent variables, pending operations, replay-once and hotseat privacy | Scenario technology commands now retain actual V03 Library/government and emissary decisions through native task/engine checkpoints, hotseat and replay; extension event stages, nested subscription scheduling and remaining effect operations are open |
| Integrated exit review | G13–G15/G19–G22, custom content, stale targets, timeout/reply, discarded drafts and retained accepted effects; native menus, console/scripted hotseat, interrupted resume and qualitative play review | The [post-replay audit](#post-replay-desktop-integration-audit) passes the full native suite and current editor, Civilopedia, advisor and decoder checks; the bundled standalone profile now also has actual desktop startup and cold-save evidence; broader caller coverage, original interchange and qualitative play review remain open; retain browser deferral explicitly |

## Calculation baseline review

The user supplied uncommitted whole-calculation work and confirmed it is ready
to review and build on. It adds optional upkeep, shared building content and
whole happiness replacements to ordinary games. Its contract and measured scope
are in [rule-calculations](rule-calculations.md). This extension is a prerequisite
to scenario integration, not evidence that any M5 scenario gate is complete.
The reviewed baseline is committed as `329e107`.

Review inspected content/provider admission, identity/archive propagation, actual
maintenance/report/rate/city consumers, the guarded Lua runtime, output validation,
failure prefixes and owner save/replay assertions. The existing native/browser
Lua receipts validate against current sources, and numeric resource budgets pass.
The coverage checker identified two unregistered calculation groups; the ownership
ledger now includes both and accounts for 2,119 shared groups. Root, Automation
and Desktop.Automation formatting and verification pass. Fresh Release builds
report zero warnings/errors; native regression checks pass 2,155 tests with two
existing skips and all 35 Lua groups. Logs use the `m5-calculations-` prefix in
`build/test-results/`. Fresh native/browser adapter receipts verify 1,092/1,094
compiled inputs and identical results for all 35 groups. The isolated worker
passes replies, instruction/heap bounds, framing and admission. All 30 supplied
whole-calculation workload trials retain current identities and exact classic,
data-only and Lua-delegation query/save/RNG outcomes. Browser delivery remains
deferred.

## Native event definitions

`NativeEventContent.Load` stages all nine trigger kinds and eleven action
payloads from `openciv2-events/1` into the existing S02 logical records. It binds
installed rule identities, world civilization names and declared audio resources;
native object key order does not select execution order. Definitions cannot carry
Consumed state or saved wildcard bindings. Empty text remains present, unused
slots remain absent/zero, and failed admission leaves the current collection alone.

The five `S02.native-event-*` groups compare nominal classic/native trigger
records, check complete action payloads and strict admission, and exercise real
treasury, creation, movement, terrain, aggression, elimination and advance-grant
mechanics. Retained text choices delay later actions and consumption. Repeated
polling does not repeat earlier effects; sticky city-capture bindings survive
later scans; a failed text action preserves its earlier treasury change. The F06
record codec preserves consumed and bound runtime values separately from fresh
definitions. These are specification-derived integrations, not original-game
observations or a completed scenario product.

Root formatting/verification and the Release build pass with no warnings/errors.
`build/test-results/m5-native-events-final.json` passes all 2,124 foundation
groups, including all five new groups; `m5-native-events-identity.json` verifies
1,068 compiled inputs. The native xUnit run in `m5-native-events-tests.log`
passes 2,160 tests with two existing platform/opt-in skips. The ownership checker
accounts for all groups across 247 families. No Lua runtime code changed in this
boundary; M5 browser product delivery remains deferred.

Each definition retains its resolved audio resource, including owner, exact bytes
and declared path. The native playback adapter must use that binding; classic
SOUND directory search and CD-device rules are not native resource resolution.
Map-aware admission, complete package/setup installation, native platform playback
and complete scenario continuation remain open. The loader alone does not close
the scenario-content gate.

## Fresh event installation and bound media

`LoadDialogServices.NativeEvents` explicitly selects a fresh native event source
when a scenario has no saved runtime events. It bypasses classic EVENTS filename
discovery, stages admission and binds installed event objects to their exact
resource owners and bytes. Saved runtime records retain consumed/wildcard state
and are never replaced by the fresh source. Hosts compose the supplied media
wrapper into the gameplay graph; positive native music tracks bypass classic CD
device admission, while sound keeps its live option gate. Classic events retain
their path and CD rules. Stale/mismatched bindings and failed native playback
never retry through classic filename lookup.

Four added groups check these bindings and actual retained F06 loading: native
ScenarioLoaded effects run under the existing music gate, private text retains
the action cursor, treasury effects occur once, and title/music/invalid-unit
cleanup follow completion. Different candidates with identical audio paths use
their own declared resources. These are specification-derived checks. Fresh
installation does not restore native source/media metadata from a classic save;
the full owner, native continuation and desktop launch joins remain open.

Root formatting/verification and Release build pass with zero warnings/errors.
`build/test-results/m5-native-media-final.json` passes all 2,128 foundation groups;
`m5-native-media-identity.json` verifies 1,070 compiled inputs. The native run in
`m5-native-media-tests.log` passes 2,164 tests with two existing skips. Coverage
accounts for all groups across 247 families. This boundary changes no Lua runtime
code; browser product delivery remains deferred.

## Single-player scenario setup phase

`ScenarioPlayerSetup.Select` implements S01 §§3–4 after the complete F06 load.
The candidate must be inactive before changing the human identity. It applies
remembered options with CheatMode cleared, retains other event effects, prepares
the final selected file's briefing path, dates and eligible active-unit sprite,
and offers every alive civilization 1–7. It preserves the previous human in both
resume fields, selects the new human, then runs the difficulty/gender/name loop.
Gender or name cancellation retries difficulty; briefing, civilization or
difficulty cancellation requests file selection without rolling back accepted
effects. Both title columns reset from installed government defaults. Accepted
names use the existing live/custom-name model, with a 23-character limit.

Five added groups cover those effects, calendar/sprite conditions, retry boundaries,
input admission and actual retained F06 events/cleanup followed by S01 setup.
The input domain explicitly admits nominal difficulty/gender replies. This is
the after-load phase, not a completed scenario launch: outer file reloads, native
briefing identity binding, owner reconstruction, desktop prompts and integrated
play remain open, as do hotseat/network entry and complete native continuation.

Root formatting/verification and Release build pass with zero warnings/errors.
`build/test-results/m5-scenario-setup-final.json` passes all 2,133 foundation
groups; `m5-scenario-setup-identity.json` verifies 1,072 compiled inputs. The native
run in `m5-scenario-setup-tests.log` passes 2,169 tests with two existing skips.
Coverage accounts for all groups across 248 families. No Lua runtime code changes
in this boundary; browser product delivery remains deferred.

## Classic single-player scenario owner

`SinglePlayerGame.StartScenario` now owns the complete classic candidate workflow:
file/alternative selection, actual retained F06 events and decisions, title and
unit cleanup, S01 briefing and player setup, then reconstruction of gameplay for
the selected human. It revokes the temporary load observer before selection and
replaces only the inactive candidate's command registrations. Ordinary session
restarts continue to retain their registrations. The returned game is ready for
F04; setup has not run an ordinary round.

Reloads keep preferences and both RNG streams, using distinct attempt scopes.
The expected reload stream includes F06's 255 password-reset draws per load,
between alternative-file draws. Four new groups cover a different selected
human, classic save/resume with consumed events, the initial observer-zero case,
exact reload choices/RNG and previous-game isolation on cancellation or failure.
Fresh native event sources are rejected by these owners until packaged source/
media continuation exists. Custom scenario rule bundles, native briefing/source
continuation and the desktop scenario launch UI remain open.

Root formatting/verification and Release build pass with zero warnings/errors.
`build/test-results/m5-scenario-owner-final.json` passes all 2,137 foundation
groups; `m5-scenario-owner-identity.json` verifies 1,074 compiled inputs. The native
run in `m5-scenario-owner-tests.log` passes 2,173 tests with two existing skips.
Coverage accounts for all groups across 249 families. The existing ordinary-load
and player-session regressions remain green after sharing graph composition.
No Lua runtime code changes in this boundary; browser product delivery remains
deferred.

## Desktop classic scenario entry and briefing resources

The setup screen now offers **Start scenario** for classic SCN/SAV files. The
candidate completes F06 events and private decisions before S01 briefing,
civilization, difficulty, gender and leader-name selection. Retry/cancel stays
inside the candidate; failure never replaces the paused game. Load-time text uses
fresh P04 parameters, and load-time city/history reports use existing semantic
views. The resulting selected-human owner saves to `Scenario.SAV` and resumes
through ordinary loading without repeating consumed events.

`ClassicDialogResource` decodes the P04 resource state machine, captured
substitutions, option identities, edit defaults/constraints, buttons and layout
hints. The first desktop consumer is the associated SCENARIO briefing, with
SCENARIOLOADED fallback. S01 now records its substitution slots using independently
inspected original text resources; no original executable or reconstruction code
was consulted. Four new shared groups cover parsing, directives, edits and lookup/
append behavior. Other dialog consumers remain separate work.

The isolated native driver authors scenario parameters, explicit civilization
names, events and briefing content over an implementation-generated world. It
checks failed/cancelled replacement isolation, actual load-event expansion,
authored/fallback briefings, a different selected human, difficulty/gender/name
retries, the 23-character limit, consumed-event save/resume and a human/AI round.
Screenshots confirm readable briefing content and the selected leader in play.
This is integration evidence, not independent original-game interoperability.

Custom scenario rule bundles, scenario recording, packaged native event/content
continuation, full title/sprite/media presentation, hotseat and the rest of the
acceptance inventory remain open. The desktop host currently presents the
eligible briefing unit's name; full visual presentation remains in the media gate.
No Lua interpreter machinery changes in this boundary; browser delivery remains
deferred.

Root, App and Desktop.Automation formatting/verification and Release builds pass
with zero warnings/errors. `build/test-results/m5-scenario-ui-final.json` passes
all 2,141 foundation groups; `m5-scenario-ui-identity.json` verifies 1,076 compiled
inputs. The native test run passes 2,177 tests with two existing skips. Coverage
accounts for all groups across 251 families. `m5-scenario-desktop.json` records
nine passing native scenario checks, with briefing/game screenshots alongside it.
`m5-scenario-load-regression.json` records nine passing ordinary-load checks
against the final binaries and reporting sources.

## Exact native content source persistence

`ContentArchive` captures only the selected pack chain and actual resolver reads,
retaining exact manifests, scoped source keys, backing identities, all resolved
locales and bound resource ownership. `ContentArchiveCodec` persists these inputs
in the bounded `OC2PACK1` envelope. Reload uses the existing pack and gameplay
parsers with in-memory mounts; it neither discovers adjacent files nor executes
declared scripts. The [format contract](content/content-archive-format.md) records
byte/count budgets, canonical order and integrity/admission rules.

Five shared groups remove the original mounts before restoring inherited/localized
content, custom nested gameplay, native events and media/world resources. They
preserve declared Lua bytes and signatures without a compiler or execution grant,
and reject corrupted, extra, missing, duplicate, noncanonical and over-budget
inputs. This supplies source persistence for the next native scenario owner join;
world/event bindings, pending tasks, grants and complete save/replay remain open.

Root formatting/verification and the Release build pass with zero warnings/errors.
`build/test-results/m5-content-archive-final.json` passes all 2,146 foundation
groups; `m5-content-archive-identity.json` verifies 1,079 compiled inputs. The native
test run passes 2,182 tests with two existing skips. Coverage accounts for all
groups across 252 families. This boundary changes no Lua interpreter/runtime
machinery or desktop UI; browser delivery remains deferred.

## Native event runtime persistence and rebinding

`NativeScenarioEvents.Capture/Restore` now preserves current logical event records
separately from fresh definitions. The snapshot retains the exact source owner and
receipt, native event IDs/order, all flags/operands and stored string contents.
`NativeEventSnapshotCodec` uses canonical F06 scalar records plus independent
nullable UTF-8 slots, so Unicode text, present empty strings and text after holes
survive without classic text conversion. Its [format](content/native-event-snapshot-format.md)
defines explicit count/byte budgets and integrity/admission checks.

Restore validates the complete source, identity/order and enabled media bindings
before installing anything into an empty candidate. It rebinds actual restored
event objects to the archived resources, retaining consumed flags and wildcard
selections. Fresh definitions do not overwrite changed live operands or refresh
stored names. Stale bindings and unowned event graph changes fail explicitly.

Four new shared groups cover codec/owned-state fidelity, empty catalogs, atomic
admission and actual dispatcher resumption. The integrated case consumes a load
event and binds a city-capture wildcard before serializing both source archive and
runtime snapshot. A new candidate skips the consumed effect, rejects a different
capture participant, retains a changed treasury operand and uses archived audio
without a classic filename lookup. This does not claim complete world or pending-
operation resume: the enclosing scenario owner still needs a matching rule/world
container, safe save boundary, task state and desktop package selection.

Root formatting/verification and the Release build pass with zero warnings/errors.
`build/test-results/m5-native-snapshot-final.json` passes all 2,150 foundation
groups; `m5-native-snapshot-identity.json` verifies 1,082 compiled inputs. The native
run passes 2,186 tests with two existing skips. Coverage accounts for all groups
across 253 families. No Lua interpreter machinery or desktop UI changed in this
boundary; browser delivery remains deferred.

## Native scenario owner continuation

The owner now selects an explicit declared native world/gameplay/events/media
package, completes F06 load decisions, and performs S01 setup. Retry/cancel keeps
the old game intact. The current profile uses host-supplied classic rules, names,
text and S01 presentation; retaining native catalogs does not imply their consumption.

`ScenarioContinuationCodec` joins current F06 world state, exact archived sources,
selected scenario ID, effective rule identity and the native runtime event snapshot
in the [OC2SCN01 envelope](content/scenario-continuation-format.md). Manual saves
require settled commands. Autosaves retain F04 timing, rotation and directories
using `.oc2save`. Only the encoded inner image omits classic events; the live
collection and independent Unicode snapshot remain intact. Native text stays
literal, including strings resembling classic substitution tokens.

Restore installs matching rules and rebinds native runtime events before load
effects. Four shared groups exercise actual custom owner setup, consumed effects,
source-independent save/resume, autosave rotation, failed writes, admission failures,
retry/cancel and pending-decision rejection. Prior owners remain unchanged on
candidate failure. Native replay recording explicitly rejects until its initialization
and operation profile exists.

This closes the quiescent owner composition boundary, not the M5 scenario gate.
Desktop package selection, standalone native rules/text consumers, platform media,
scenario authority, durable private-choice/task resume, replay and hotseat remain
required. No Lua interpreter machinery or desktop UI changed in this boundary;
browser product delivery remains deferred.

Root formatting and verification pass; the Release build has zero warnings/errors.
`build/test-results/m5-scenario-continuation-final.json` passes all 2,154 foundation
groups; `m5-scenario-continuation-identity.json` verifies 1,086 compiled inputs.
The native regression passes 2,190 tests with two existing skips. Coverage accounts
for all groups across 254 families.

## Desktop native package entry and localized briefings

The setup screen now offers **Start package** for explicit native manifests.
Missing pinned base manifests are requested, complete locale selection applies to
all five catalogs, and declared starting worlds are offered by scenario identity.
The owner joins native world/gameplay/events/briefings with installed classic
rules/names and other text services. This is a hybrid profile, not standalone
native-content startup.

`ScenarioBriefingContent` validates the selected documents/text association and
S01 parameter/choice signature, retains source receipts, and renders literal
Unicode once. Reordered translated continue/reselect choices retain their
semantic results; absent associations use the same locale's `scenario.loaded`
message. The [registered interaction](content/scenario-briefing-profile.md) states
its supported fields and remaining catalog scope.

The load action recognizes native capsule magic, restores through the native
owner, and writes `.oc2save` even for classic-mode gameplay packages. Native sound
uses the bound bytes without classic filename discovery. This host currently skips
unavailable logical music tracks. Native scenario replay, full standalone content,
durable pending decisions/tasks and hotseat remain required M5 work.

Shared cases cover briefing selection, literal text, locale persistence, malformed
associations and unauthorized parameter/choice domains. The isolated desktop driver
covers explicit pinned-base/locale/scenario selection, fallback, cancellation,
damaged-save isolation, saved native owners and resumption without original mounts.
Its authored fixtures and screenshots are implementation evidence, not independent
original-game observations. No Lua interpreter machinery changes in this boundary;
browser product delivery remains deferred.

Root, App and Desktop.Automation formatting/verification and Release builds pass
with zero warnings/errors. `build/test-results/m5-native-briefing-final.json`
passes all 2,157 foundation groups; `m5-native-briefing-identity.json` verifies
1,088 compiled inputs. Native regression passes 2,193 tests with two existing
skips. Coverage accounts for all groups across 256 families.
`m5-native-desktop-final.json` records ten passing native desktop checks; its
briefing/game screenshots confirm readable literal Unicode and selected-leader
play. The driver waits for settled control coordinates before each click after
an earlier run exposed a layout-timing miss during cancellation navigation.
`m5-native-classic-regression.json` records nine passing classic scenario checks
against the final binaries and reporting sources.


## Host-issued scenario authority

The initial `IScenarioClient` is separate from player/developer bindings. A native
scenario owner explicitly issues a lease identified by scenario, script hash and
API version. Read scope, operation names and participant/civilization recipients
are independent grants. Owned unit/city/civilization/map pages include hidden
world state without changing knowledge or RNG; requests cannot widen grants.

Two operations use the existing Session lane: S02 treasury changes through
`ScenarioActions`, and private authored dialogs through the shared typed-result
continuation. They have no player actor. Player clients cannot submit these
operations, other scenario clients cannot read their results, and only the
explicit recipient's frontend can reply. Accepted replies settle once even when
the issuer is revoked; reassignment withdraws unanswered prompts. Result retention
is bounded and the trusted owner retires completed commands.

This is the host capability boundary, not a Lua task implementation. Declared
script loading, event dispatch, durable task/grant/choice state, replay and hotseat
remain open. Activation rejects full continuation saves, even after revocation,
and suppresses autosaves before any directory/backup/write operations. Existing
native owners without this activation retain their save/resume profile. Explicit
classic export remains a recovery path subject to classic representability.
See [the current client contract](scenario-client.md).

Validation: root, App and Desktop.Automation formatting/verification and Release
builds pass with zero warnings/errors. The final foundation report
`build/test-results/m5-scenario-authority-final.json` passes 2,162 groups;
`m5-scenario-authority-identity.json` verifies 1,091 compiled inputs. Native
regression passes 2,199 tests with two existing platform skips, including the
expanded immutable-contract checks for the scenario port and generic pages.
Coverage accounts for all groups across 257 families. The isolated normal-desktop
run `m5-scenario-authority-desktop.json` passes ten native package/briefing/save/
resume checks; its briefing and game screenshots were reviewed. The earlier
wrong-executable invocation exited before setup and was rerun with the desktop
host. These checks do not claim desktop Lua scenario execution or durable tasks.
No Lua interpreter machinery changed; browser product delivery remains deferred.


## Shared scenario Lua dispatch

`ScriptTask` now accepts a host-issued scenario lease and checks its API/source
identity before interpreter creation. It reuses the player task loop and budgets
with separate observation/command dispatch. The scenario prelude exposes bounded
hidden-world pages, granted operations and explicit recipient dialogs, with no
player reply or capability-acquisition API. The isolated desktop worker carries
an explicit profile and keeps the same heap/deadline limits.

Shared native/WASM cases exercise actual Lua and the native scenario owner: hidden
observations, a committed S02 treasury effect, an unanswered private choice, an
accepted branch and a subsequent effect. Adversarial cases cover forged worker
operations, mismatched source, denied reads, cancellation after accepted input,
revocation, timeout while paused, failure after effects and instruction/call/output/
command limits. Browser product work remains deferred; these shared interpreter
checks are required maintenance evidence. Declared package-script activation,
durable data/choices/grants, scenario replay and hotseat remain open.

Validation: root, Automation and Desktop.Automation formatting/verification and
Release builds pass. Native regression passes 2,199 tests with two existing skips;
the optional Lua project passes 39 groups. Fresh `m5-scenario-lua-native.json` and
`m5-scenario-lua-browser.json` receipts verify 1,119/1,121 compiled inputs and pass
all 39 shared groups; the parity checker passes. Both isolated worker profiles
pass instruction/heap limits and framing/admission checks. WASM compilation
completed; the publish notice step initially lacked the SDK-layout runtime archive.
Notice generation was completed from the existing cached runtime archive and SDK
licenses in a temporary layout, with the original pinned hash checks intact.
Coverage accounts for 258 families and all 2,162 foundation groups. Logs and
receipts use the `m5-scenario-lua-` prefix in `build/test-results/`.

## Declared package tasks on desktop

Scenario entries can select a strict hashed task catalog. Exact UTF-8 sources are
archived relative to the owning manifest, including inherited packages; loading
never executes them. The optional desktop Lua launcher's human mode offers explicit
activation, cancellation or a labeled recovery game. A native owner binds each
declared task once, limits recipient grants to its actual human seat and disables
continuation saving immediately.

The desktop coordinator runs separate isolated workers in declaration/round-robin
order on the existing owner lane. It follows private prompts, supports pause/
resume/cancel and keeps hidden logs/errors out of player output. Accepted choices
withdraw immediately from the frontend; the issuer alone sees completion. The
GUI test exposed a stale-result fallback in SessionPanel, now covered by a real
recipient withdrawal/replacement regression.

This implements initial package activation, not durable tasks, event subscriptions,
scenario replay, hotseat or standalone content. The shared Lua suite adds an
archived declared-source/actual-owner case. The native driver accepts
`--scenario-scripts` to check changed-source isolation, cancellation, recovery,
private branching while paused, source-independent execution, hidden output and
autosave suppression and cancellation that preserves the committed prefix.

Validation: root, App, Automation and Desktop.Automation formatting/verification
pass, and Release builds have zero warnings/errors. The final foundation report
passes 2,165 groups with 1,094 verified compiled inputs; native regression passes
2,202 tests with two existing platform skips. All 40 shared Lua groups pass on
native/WASM with matching outcomes and 1,122/1,124 verified inputs. Isolated worker
instruction/heap/framing checks pass. WASM compilation and the separate notice
verification use the same cached-runtime/SDK-license layout described above.
The native desktop report passes 16 checks; the private-choice screenshot confirms
readable choices and accessible task controls. The first withdrawal fix was refined
after regression caught the existing terminal-receipt retention requirement.
Coverage accounts for 259 families. Receipts and logs use the
`build/test-results/m5-script-package-` prefix.

## Explicit scenario task continuation boundary

`ScenarioStepTask` evaluates one fresh, bounded Lua function to propose explicit
next-phase/data and one optional granted command. It shares the existing scenario
observations, descriptors and isolated worker, while host dispatch denies direct
effects during evaluation. `OC2STEP1` retains bounded task metadata and consumed
budgets without stacks/closures. A private lease submission cursor rejects stale
metadata and competing submissions before another effect.

The actual native-owner tests transfer tasks while a private choice is unanswered
and again after accepted input is queued. Restoring reconciles the retained command
and resumes its next phase, preserving the earlier treasury effect and applying
the selected later effect once. Cancellation, terminal failure, changed schema/
source, malformed state, corrupted metadata and forged calls are exercised.

This is the explicit task continuation boundary. Whole-world/Session restoration,
including command queues, recipient leases, deadlines and process/RNG state, still
has to join the native save container. Package activation of step source, durable
events, replay and hotseat also remain open; current save guards remain intact.

Validation: root, Automation and Desktop.Automation formatting/verification and
Release builds pass with zero warnings/errors. Native regression passes 2,202
tests with two existing platform skips; the foundation report passes all 2,165
groups and verifies 1,094 compiled inputs. All 43 shared Lua groups pass on
native/WASM with equal outcomes and 1,126/1,128 verified inputs. Worker framing
and instruction/heap checks pass for Player, Scenario and ScenarioSteps. The
initial WASM trim check required replacing reflective checkpoint serialization
with generated metadata and primitive JSON encoding. Compilation and separate
pinned notice verification then passed using the existing cached archive layout.
Coverage accounts for 260 families. Logs/receipts use the
`build/test-results/m5-scenario-steps-` prefix. No desktop UI behavior changed in
this boundary; browser product delivery remains deferred.

## Human input continuation locals

F04 human input and U04 active-unit input now have explicit owned snapshots. They
retain the original loop actor and bounds, iteration and automation counts,
waited/stop flags, view and diagnostic messages. Restoration continues after the
saved yield without repeating selection, focus, orders or the city-window reset.
The outer round host captures its civilization scan position, completed rounds,
fallback state and failure code at the same boundary. It restores only into an
unused host; active segments and nested gameplay decisions are outside this profile.

These are prerequisites for native task/world continuation. The matching world,
process/RNG, session input-handled latch, command queues/leases/deadlines and task
records still need one atomic native save/load boundary. Existing scripted-save
guards remain unchanged, and no new desktop or browser profile is admitted.

Validation: root and Desktop.Automation formatting/verification and Release builds
pass with zero warnings/errors. Native regression passes with the two existing
platform skips. All 2,169 foundation groups pass with 1,095 verified compiled
inputs; coverage accounts for 261 families. Logs and receipts use the
`build/test-results/m5-human-input-` prefix. No Lua automation or desktop UI behavior
changed, so shared Lua/browser and native UI qualification retain their previous
scope; browser product delivery remains deferred.

## Session input consumption

The runtime now captures the single-player session's handled-input latch together
with the round locals. Fresh-graph restoration consumes a completed player order
on the next advance once; without that latch, the saved input remains unanswered.
Capture rejects unfinished player commands, including accepted queued replies,
and reentrant calls from a running step. Queued/pending scenario commands may
coexist, while scenario-recipient replies never set the player-input latch.
Restoration requires an initialized unused graph and no pending commands.

This joins the session/round portion of the native continuation design. Whole-world
and process/RNG serialization, pending command/task persistence and atomic owner
installation are still required; existing scripted-save guards remain intact.

Validation: root and Desktop.Automation formatting/verification and Release builds
pass with zero warnings/errors. Native regression passes 2,209 tests with two
existing platform skips. All 2,172 foundation groups pass with 1,097 verified
compiled inputs; coverage accounts for 262 families. Logs and receipts use the
`build/test-results/m5-session-input-` prefix. No Lua or desktop UI code changed;
previous shared Lua/browser and native UI evidence retains its recorded scope.

## Native retained-world workspaces

The new `OC2WRK01` component retains the world workspaces that an F06 load would
otherwise recreate or omit: U01 state, F04 runtime fields and wonder summaries,
city/mood work, production snapshots/notices, diplomacy/espionage, score,
spaceship work and full U03 costs/queue/cursors. The field audit covers every
declared scalar and fixed array in those workspaces; derived city food/shield/trade
properties share the retained totals. Its explicit endian layout is source-bound
through the compiled identity manifest. Decode checks the complete bounded input
before exposing owned data; installation copies without mechanics or shared arrays.

This is the retained-workspace portion of native world restoration. Entity/map
records and semantic strings, mutable process/rule state, RNG, command/task
records and atomic owner installation still need to join the container. No classic
load transformations are used as a substitute for those values. Existing scripted
save guards remain active.

Validation: root and Desktop.Automation formatting/verification and Release builds
pass with zero warnings/errors. Native regression passes 2,212 tests with two
existing platform skips. All 2,175 foundation groups pass with 1,100 verified
compiled inputs; coverage accounts for 263 families. The actual U03 cache
continuation and codec admission/ownership groups pass. Logs and receipts use
`build/test-results/m5-workspaces-`. Lua automation and desktop UI behavior are
unchanged; earlier browser/UI evidence retains its recorded scope.


## Native entities and spatial storage

`OC2ENT01` retains complete logical unit/city backing and scan bounds. Native
records preserve existing tokens, 32-bit coordinates, independent carrier and
destination fields, optional slot references, specialist fields and exact UTF-16
names. No F06 narrowing, classic name conversion or load-time lifetime renewal
occurs. `OC2MAP01` retains geometry/allocation state, raw logical tiles, remembered
terrain, nullable coarse grids, regional summaries and barbarian backing.
Map installation stages all allocations before replacing storage and keeps the
receiving process's fallback binding. Both formats are compiled identity inputs.

This closes entity/spatial component persistence, not full owner continuation.
Civilizations/globals and other world records, mutable process/rules, RNG, events,
pending commands/tasks and atomic candidate installation remain required. The
combined component test resumes actual pathfinding with its saved cache; it is
not complete native save/load evidence. Scripted-save guards remain active.

Validation: root and Desktop.Automation Release builds pass with zero warnings
and errors. Native regression passes 2,216 tests with two existing platform skips;
all 2,179 foundation groups pass, with 1,105 verified compiled inputs. Coverage
accounts for 264 families. Root and optional-solution formatting verification
pass. Logs and receipts use `build/test-results/m5-map-entities-`. No Lua runtime
or desktop presentation behavior changes in this component boundary.

## Native world records

`OC2REC01` adds the remaining non-event world records to native persistence:
globals, civilizations and their AI/research/diplomacy/ship fields, names, setup,
scenario parameters, multiplayer state, views/layout and complete power,
elimination and casualty history backing. Every semantic field is encoded
independently. In particular, classic masks cannot collapse retained relationship
or regional flag bytes, and saved resume words remain distinct from live runtime
selectors. The codec retains stale census totals and uncounted history slots;
installation does not invoke classic-load transformations.

The component is compiled-identity-bound and structurally checked before exposing
owned records. Installation copies fixed values and immutable text/list payloads.
Process/rule state, RNG, event continuations, pending commands/tasks and atomic
full-owner restoration remain required. Scripted-save guards remain active, and
this component does not close the hotseat or scenario continuation gates.

Validation: root and Desktop.Automation formatting/verification and Release
builds pass with zero warnings/errors. Native regression passes 2,219 tests with
two existing platform skips. All 2,182 foundation groups pass, with 1,108 verified
compiled inputs; coverage accounts for 265 families. Logs and receipts use
`build/test-results/m5-world-records-`. No Lua runtime or desktop presentation
behavior changed; earlier browser/UI evidence retains its recorded scope.

## Native process and rule state

`OC2PRC01` preserves process token counters, preferences, text parameters and
fallback tile, plus installed rule tables, behavior trees, labels, leader names,
titles and naming cursors. Fresh decoding does not apply defaults, rescale unit
movement, renew tokens or reload naming state. Exact UTF-16 payloads and independent
semantic fields remain intact. Mutable containers are newly owned, and the
candidate world must be constructed against the returned process fallback.

Executable hook/calculation objects are supplied afresh by the owner. The stream
records provider/definition fingerprints and rejects missing or mismatched
bindings before exposing a candidate; no program runs during encode/decode.
Archived source admission and semantic owner validation remain separate. This
adds the process component needed by native continuation; event stages, RNG,
pending commands/tasks and atomic complete-owner restoration remain open.
Scripted-save guards are unchanged.

Validation: root and Desktop.Automation formatting/verification and Release builds
pass with zero warnings/errors. Native regression passes 2,223 tests with two
existing platform skips. All 2,186 foundation groups pass, with 1,113 verified
compiled inputs; coverage accounts for 266 families. Logs and receipts use
`build/test-results/m5-process-`. No Lua runtime or desktop presentation behavior
changed; prior browser/UI evidence retains its recorded scope.

## Exact events and staged world restoration

`OC2EST01` preserves runtime event IDs and next cursor, raw semantic values,
Loaded state and shared mutable-string aliases. Equal strings with separate
backing stay separate; text after holes survives. Core restoration validates all
IDs/references and allocates replacement backing before publication. This fills
continuation requirements that quiescent OC2EVT01 package snapshots do not cover.

`OC2WLD01` joins all six logical process/world components. Decoding constructs the
world against its restored process fallback and exposes the pair only after the
last component and outer framing validate. No F06 completion, S01 setup, event
execution, census, rule rescaling or identity renewal runs during restoration.
Actual S02 treasury and U03 cache consumers continue from the decoded world.

This closes logical world/process component assembly. RNG, full session authority
and queues, event media bindings and pending event/turn/command/task continuations
still require complete-owner integration. Scripted save guards remain active;
this is not desktop pending-choice save/resume acceptance.

Validation: root and Desktop.Automation formatting/verification and Release builds
pass with zero warnings/errors. Native regression passes 2,227 tests with two
existing platform skips. All 2,190 foundation groups pass with 1,118 verified
compiled inputs; coverage accounts for 267 families. The real treasury/cache
continuation and late-corruption cases pass. Logs and receipts use
`build/test-results/m5-world-container-`. No Lua runtime or desktop presentation
behavior changed; prior browser/UI evidence retains its recorded scope.

## Scenario command and authority restoration

The trusted Session owner can now capture and restore scenario command state at
an operation boundary: exact scenario identities/grants (including revoked
leases), rejected-submission cursors, completed results/effects, unexecuted
requests, private prompts and accepted queued choices/timeouts/cancellations.
Restoration requires an unused matching candidate, matching participant seats
and explicit approval of every saved identity/grant. It stages continuations
without replaying Begin or previously committed effects, restores command and
interaction counters, and republishes only still-pending private prompts.
Deadlines retain their remaining duration against the destination clock;
already accepted timeout inputs are not scheduled again. Reentrant clock reads
and overflow fail before candidate publication.

The owned snapshot contains no runtime references, VM stack or operation
callbacks. It is currently an in-memory component, not durable file metadata.
Full owner assembly, serialized authority/queues, classic adapter state, native
media bindings and explicit task checkpoints still need to be joined before
scripted desktop saves can be enabled. Existing save guards remain in place.

Validation: root and Desktop.Automation formatting/verification and Release
builds pass with zero warnings/errors. Native regression passes 2,231 tests with
two existing platform skips; all 2,194 foundation groups pass, with 1,120 verified
compiled inputs. Coverage accounts for 268 families. The first test pass exposed
an overly strict storage-pin guard; the final implementation permits the round
host's lifetime pin while excluding active execution. Logs and receipts use
`build/test-results/m5-scenario-command-`. No Lua interpreter or desktop UI
behavior changed; browser execution remains deferred.

## Durable scenario command component

`ScenarioCommandStateCodec` now persists the preceding owned component as
[OC2CMD01](content/scenario-command-state-format.md). The bounded, integrity-checked
image includes authority/grants, counters, submission cursors, retained command
results/effects, prompt identities/deadlines and ordered accepted inputs. Dialog
specifications come from the retained validated request through the same pure
builder used by execution. Decode validates authority references, supported
operation schemas, command/queue lifecycle and private recipient/default/text
relationships before exposing inert data. It never issues authority, starts a
dialog, executes an effect or consumes RNG. Restore still needs independent host
approval and a matching staged candidate.

This closes the command component's file encoding, including unexecuted treasury
work and accepted choices, timeouts and cancellation after issuer revocation.
Every existing command restoration case now uses encode/decode and exact
re-encoding. Dedicated malformed-file cases recompute checksums so semantic
admission is tested independently of corruption detection. Maximum binding and
byte/count limits are covered. Full native-owner assembly, classic adapter
scratch, player delivery/task metadata, content/media rebinding and desktop step
task activation remain open; scripted saves stay guarded.

Validation: root and Desktop.Automation formatting/verification and Release builds
pass with zero warnings/errors. Native regression passes 2,234 tests with two
existing platform skips; all 2,197 foundation groups pass with 1,124 verified
compiled inputs. Coverage accounts for 268 families. Source-integrity inputs now
include the OC2CMD01 contract. Receipts and logs use
`build/test-results/m5-command-codec-`. Shared player-dialog regression is covered
by the native foundation suite; no Lua interpreter or browser execution changed.


## Integrated native engine owner restoration

A native scenario can now capture an owned engine checkpoint at settled human
input and construct a fresh owner from it. The join retains exact world/process
state, both RNGs and call scopes, round/input locals, source archives, event/media
bindings, scenario authority and commands, completed player history, frontend
queues, notices and report caches. Opaque classic adapter records are copied and
rebound to new world/event lifetimes, preserving later classic exports. Pending
scenario prompts and accepted queued choices resume without replaying setup,
load events, committed effects or human-phase entry. Destination prompt deadlines
retain remaining time in both command state and frontend delivery. Candidate
construction failures leave the original owner intact.

This is an in-memory engine-owner checkpoint with encoded world/RNG/content/command
components. Its enclosing metadata still needs durable encoding, explicit task
checkpoint composition and desktop install/save/resume integration. External
presentation/device state belongs to that enclosing host. Scripted save guards
remain enabled; this does not close full native continuation or M5.

Validation: root and Desktop.Automation formatting/verification and Release builds
pass with zero warnings/errors. Native regression passes 2,237 tests with two
existing platform skips; all 2,200 foundation groups pass with 1,129 verified
compiled inputs. Coverage accounts for 269 families. Integration checks compare
resumed world/process/RNG/round state and classic exports, retained private choices
and player input, candidate failure isolation and prompt timeout delivery. Logs
and receipts use `build/test-results/m5-native-owner-`. No Lua interpreter or
desktop UI behavior changed; browser execution remains deferred.


## Durable native engine owner

`NativeScenarioOwnerStateCodec` now persists the integrated engine checkpoint
under [OC2OWN01](content/native-owner-state-format.md). Its envelope joins world,
RNG, source and command components with bounded explicit metadata for frontend
history/delivery, notices/reports, round input, original event bindings and opaque
classic adapter state. Required fields, private identity relationships, counters,
command references, duplicate keys and framing are checked before exposing inert
owned data. Source storage is copied. Restore still requires independent authority
approval and matching executable bindings; it never uses F06/S01 as a shortcut.

The original owner integration cases now restore from encoded bytes. Separate
cases retain every advisor report alternative and a populated city report without recalculation and reject
checksum-valid malformed metadata. This closes durable engine-owner encoding.
Explicit task metadata composition, desktop save/install/resume, pending event
stacks and the broader M5 requirements remain open. Scripted save guards remain
active, and this is not desktop save/resume acceptance.

Validation: root and Desktop.Automation formatting/verification and Release builds
pass with zero warnings/errors. Native regression passes 2,239 tests with two
existing platform skips; all 2,202 foundation groups pass with 1,136 verified
compiled inputs. Coverage accounts for 269 families. The format contract and
closed field schema are compiled-identity inputs. Logs and receipts use
`build/test-results/m5-owner-envelope-`. No Lua interpreter or desktop UI behavior
changed; browser execution remains deferred.


## Declared step task and engine continuation

Scenario catalogs can now explicitly select `execution: "steps"` with a positive
`stateVersion`; omitted execution retains the existing coroutine profile. The
desktop automation host creates the corresponding isolated interpreter profile.
Its trusted task owner finishes one explicit step before rotating to another,
retains terminal task/command history and captures all-step sets with the complete
engine state in OC2TASK1. Restore checks the archived declaration, all activated
tasks, authority/source/schema identities and scheduling cursor, then reconciles
accepted commands against fresh engine leases without starting Lua.

Actual Lua integration cases restore pending and accepted choices and continue
the branch once, compare exact world/RNG state, preserve paused two-task order and
retain completed/cancelled tasks. Malformed metadata and coroutine/mid-step
checkpoints reject. The shared maintenance suite links the actual desktop host
composition source; the Lua assembly's Contracts-only boundary is unchanged.

The desktop save button still uses its existing guard. View/input presentation
restoration, atomic candidate installation and UI file selection for OC2TASK1
remain open, along with pending event stacks and the broader M5 requirements.

Validation: root, Automation and Desktop.Automation Release builds and formatting
verification pass. Native regression passes 2,239 tests with two existing skips;
all 2,202 foundation groups pass with 1,137 verified compiled inputs. All 46 shared
Lua groups pass on native and WASM with matching results and verified source
receipts (1,172 native / 1,174 browser inputs). The isolated desktop worker passes
profile, instruction/heap and framing checks. Coverage accounts for 269 families.
Logs and receipts use `build/test-results/m5-declared-steps-`. WASM is shared-code
maintenance evidence; browser product work and full desktop save/load remain open.

## Desktop step scenario saving and installation

The optional desktop host now saves all-step scenarios through OC2DSK01, including
the complete engine/task image, cursor and selected entities, pending presentation
actions and open/dirty city state. Save/New/Load are outside the gameplay modal
overlay so a settled private scenario choice can be saved or replaced. Admission
checks settled human input, all task interpreters disposed, one frontend and no
outstanding player work. Coroutine sets and scripted autosaves retain their guards.

Saving encodes first, flushes a new sibling temporary file, then atomically
replaces the destination. Loading asks to resume the saved declared tasks, binds
pure rules against decoded saved definitions with fingerprint checks, and stages
engine/tasks/view before installation. Failure or cancellation leaves the previous
game installed. Restored view inputs avoid the fresh-game cursor reset. The
optional host's `--human --game loaded` launch enters the same approval workflow.

The shared suite covers every desktop envelope field and malformed flags; native
checks cover rule binding factories and save admission. The GUI driver covers
pending and accepted choices, corrupt/cancelled loads, removed package mounts,
completed tasks and a fresh process resume. This still uses selected classic
gameplay text/services. Complete native content, pending event stacks, scripted
autosaves, scenario replay, editors and hotseat remain M5 work.

Validation: root, Automation and Desktop.Automation formatting verification and
Release builds pass with zero warnings/errors; the WASM maintenance publication
also succeeds. Native regression passes 2,239 tests with two existing skips, and
all 2,202 foundation groups pass with 1,138 verified compiled inputs. All 46 Lua
groups match on native/WASM with 1,175/1,177 verified inputs. Isolated worker
resource/framing checks pass. The native GUI report passes 22 checks with 918
verified inputs, including a second desktop process launched from the pending
checkpoint. Its treasury stays at 7 through pending/accepted restoration and
reaches 20 once after the chosen branch; completed reload stays at 20. The
restored-choice screenshot confirms readable choices and accessible file/task
controls. Coverage remains 269 families. Logs, receipts and screenshots use
`build/test-results/m5-desktop-resume-`. An initial GUI driver wait was tightened
to wait for actual restored choice geometry before clicking it.

## Explicit classic event continuation state

S02 action dispatch and ordinary trigger scans now retain progress in explicit
fields rather than iterator stacks. Local capture/restore supports entry, prepared
text acknowledgments and completion against the matching world/event image. It
keeps the accepted effect prefix, final-only one-shot consumption, call identity,
random match, captured technology wildcard branch and receiver, live city slot,
and presentation failure messages. Restore and unanswered polling perform no
media, text preparation, random sampling or gameplay effects.

Nine additional shared groups compare uninterrupted/restored world bytes and
exercise source edits, already-consumed pending invocations, appended events,
live knowledge/name changes, repeated restoration and diagnostics from earlier
completed events. Malformed state, missing event identities, disposed/faulted
operations, nested mechanic decisions and arbitrary name callbacks reject.
Existing nested creation/contact, terrain, destruction, research, reentry and
private Session caller checks remain passing.

These are local continuation APIs. No owner save format or desktop admission
limit changes: parent turn/command state, remaining nested mechanics, codec and
prompt joins still need implementation before saving pending classic events.
The broader M5 requirements remain open; browser product work stays deferred.

Validation: root formatting and verification pass; the Release build reports zero
warnings/errors. Native regression passes 2,248 tests with two existing platform
skips. All 2,211 foundation groups pass with 1,138 verified compiled inputs;
coverage accounts for 269 families. Reports use `build/test-results/m5-event-state-`.
No Lua automation or desktop presentation code changed in this boundary.

## Session and round joins for pending event text

Scenario event/trigger adapters now capture supported core boundaries together
with whether their Session completion effect has already been published. Restore
reconstructs the terminal result without publishing again, and pending text still
uses the supplied private recipient mapping. Command correlation, interaction
identity and accepted queued replies remain runtime-owned state.

Turn-entry checkpoints retain the admitted pass, call/acceleration inputs, prior
failure and terminal quit state. Restoration at any of the four ordinary event
passes skips global advancement, the human-wonder snapshot, outcomes and the
already accepted event admission gate. Subsequent passes still read live inputs.
The outer round can capture that active event segment and restore it on an unused
host, returning the segment for its owning command. The round counter, prior
failure, civilization local and segment input-handled flag are retained.

Six new shared groups cover adapter entry/pending/terminal state, one completion
effect, private text routing, choice/cancel/timeout, diagnostics and unsupported
children. They restore all four turn-entry passes, terminal quit and a prior global
presentation failure, then restore a real round segment through its event to human
input. Malformed phase/call/round bindings and reuse of active hosts reject before
installation. Existing Session, round and nested mechanic regressions still apply.

These APIs are not yet a desktop save profile for pending classic events. The
SinglePlayerSession command wrapper, runtime command/prompt/reply queues and owner
file codecs must be joined before widening save admission. Global/outcome choices
and other nested gameplay continuations remain separate work. No Lua automation
or desktop presentation code changed; browser product work remains deferred.

Validation: root formatting and verification pass, and the Release build has zero
warnings/errors. Native regression passes 2,254 tests with two existing platform
skips. All 2,217 foundation groups pass with 1,138 verified compiled inputs;
coverage accounts for 269 families. Reports use `build/test-results/m5-event-session-`.

## Native owner saves during turn-entry event text

OC2OWN02 joins the supported ordinary turn-entry event continuation to its
SinglePlayerSession wrapper, player command, private prompt and accepted-input
queue. Desktop installation explicitly follows the saved player command after
attaching the frontend, including when its update queue was already drained.
The saved owner retains command/interaction identity, committed effects,
frontend update order, delivery cursors and terminal scenario command history.
Restoration reconstructs the existing round segment without repeating command
admission, End Turn mutations, global advancement, event matching, preceding
actions or text/media preparation. Accepted replies remain queued once; a revoked
reply controller is retained only as provenance. A stop request survives graph
construction. Settled human input continues encoding as unchanged OC2OWN01.

Three shared groups exercise all four turn-entry event passes, unanswered and
accepted choices, cancellation/stop, continued world/RNG equality and repeated
reply rejection. Admission checks reject extra player leases/world pins, missing
event identities and checksum-valid malformed phase, call, recipient and reply
fields. The explicit extension schema participates in build source receipts.

The optional desktop's existing step-task persistence now admits this engine
boundary when every declared step is checkpointable. The native GUI driver adds
an actual End Turn event with a treasury prefix, saves at its text prompt, removes
the package mounts, reloads the prompt and compares resumed completion against
the uninterrupted owner. This is a bounded native scenario checkpoint profile;
other pending classic nested mechanics, coroutine stacks and scripted autosaves
remain guarded. Broader M5 work remains open; browser product work remains
deferred.

Validation: root and Desktop.Automation formatting/verification pass. Root,
Automation and Desktop.Automation Release builds succeed with zero warnings/errors.
Native regression passes 2,257 tests with the two existing platform skips; all
2,220 foundation groups pass with 1,140 verified compiled inputs. All 46 native
and browser Lua maintenance cases and their production outcomes match; isolated
worker replies, resource bounds and framing pass. The isolated Linux desktop
run passes 25 checks, including visible restored event acknowledgment, unchanged
prompt identity/treasury prefix, once-only completion and fresh-process step-task
resume. The restored-event screenshot was reviewed. Reports and receipts use
`build/test-results/m5-native-event-`. These are authored implementation regression
checks, not independent original-game captures or whole-M5 qualification.

## Native scenario engine replay

OC2NRP01 binds an exact initial engine owner image to a version 6 command journal.
The journal retains separately issued scenario authority, declared task activation,
submitted commands and rejections, cancellation, revocation and private decisions.
Its boundary audit includes grants, activation cursors and accepted-input queues.
The host must approve initial and subsequent grants and supply the matching engine
and external-service identity. Replay stages an isolated owner and executes recorded
inputs without starting a producer Lua task. Failed candidates are disposed.

Recording begins at a supported owner checkpoint and can end with a pending
decision. Both full and compact advancement journals are supported. Disposing the
recorder detaches recording without stopping the owner; overflow rejects incomplete
capture while gameplay continues. This engine profile does not infer task stacks,
checkpoints or task presentation from command history. Desktop recording controls
and external text/media capture remain open, as do broader M5 requirements. Browser
product work remains deferred; shared Lua browser runs are maintenance checks.

Four shared groups cover owner/world/RNG equality, private decisions, retained
effects, command and authority lifecycle, environment approval, codec corruption
and limits, and previous replay format compatibility. A shared real-Lua case
replays successful and failed branches after hidden reads and accepted effects.
Validation reports for this boundary use `build/test-results/m5-scenario-replay-`.

Validation: root and Automation formatting/verification pass. Root, Automation and
Desktop.Automation Release builds report zero warnings/errors. Native regression
passes 2,261 tests with the two existing platform skips; all 2,224 foundation
groups pass with 1,146 verified compiled inputs and 270 coverage families. All 47
native/browser Lua cases and their production outcomes match; isolated worker
replies, resource limits and framing pass. No desktop replay UI is claimed by
these authored engine checks, and no original-game comparison was performed.

## External native text for scenario replay

The native text capture freezes bytes, resolved paths and absent-file results on
first lookup, with the storage working directory in each identity. Replayed
lookups require a declared tuple and never consult the original filesystem.
OC2TXT01 owns and bounds these inputs independently of an engine checkpoint.
Captured and native files share text-mode processing, including physical seeks
beyond EOF. Failed or over-budget capture refuses export without blocking native
reads that gameplay can still perform.

Five native tests cover real section/file fallback after source deletion, changed
and newly created files, relative working contexts, case aliases and symlink parent
traversal, CRLF/window/control behavior, malformed images and limit failure. These
are authored native I/O regressions. The desktop scenario recorder still needs
to join this text component with storage, media, initial view/service identity and
recording controls; the complete desktop replay gate remains open. Reports use
`build/test-results/m5-replay-text-`.

Validation: root formatting/verification and the root and Desktop.Automation
Release builds pass with zero warnings/errors. Native regression passes 2,266
tests with the two existing platform skips. All 2,224 foundation groups pass with
1,146 verified compiled inputs; coverage accounts for 271 families. No interpreter
or desktop presentation flow changed in this boundary; no new GUI or browser
product qualification is claimed.


## Desktop native scenario replay integration

The optional launcher now accepts `--human --record TRACE` and captures native
packages and supported native checkpoints from their first engine owner boundary.
OC2DNR01 joins the exact owner and journal to frozen text/media lookups, initial
storage and view, and a final full-world digest. Replay uses captured gameplay
services and isolated memory storage without producer tasks or original mounts.
Mixed ordinary/native accepted owners retain separate initialization boundaries;
failed/cancelled candidates are excluded. The native output is an OC2WLD01
comparison artifact, not a task-resumable save. Classic `.SCN` setup recording and
broader task/event/hotseat profiles remain open.

Manual native continuation saves now use the shared journal's status and output
digest path, including failed writes. Pure native owner/task checkpoint capture
remains available while recording and does not advance effects or RNGs. The GUI
driver adds source-hidden replay and checksum-valid malformed admission to its
existing private choices, cancellation, step checkpoint and turn-event flow.
Reports for this boundary use `build/test-results/m5-native-replay-`.


Validation: root and Desktop.Automation formatting and verification pass; root,
Automation and Desktop.Automation Release builds have zero warnings/errors. Native
regression passes 2,267 tests with the two existing platform skips. All 2,225
foundation groups pass with 1,146 verified compiled inputs; the coverage inventory
accounts for 272 families. All 47 shared Lua cases and production outcomes match
on native/browser; isolated worker limits and framing pass. The real Linux desktop
run passes 27 checks, including source-hidden replay of 11 accepted owners (one
ordinary and ten native), cold-process step restore/replay, and eight malformed
capsule/environment rejections per replay. The mixed sequence also passes 24
standalone segment/sequence checks. Retained restored-choice/event and
briefing images were visually checked. This qualifies the described desktop replay
profile, not original-game interoperability or the broader M5 exit gates.


## Persistent scenario values in rule evaluation

Native behavior format 2 declares bounded, typed scenario values as part of the
selected gameplay archive. Separately granted scenario writes update the same
world facts read by existing terrain/building/modifier conditions and declared
pure hooks. Private pages return owned values; player clients receive neither
these reads nor the write capability.

OC2VAR01 and process/world version 2 retain defaults, schema identity, current
values and revision. Complete owner and desktop step checkpoints preserve queued
writes and private decisions; native replay repeats recorded writes without
producer Lua. Empty-schema owners continue to emit unchanged version 1 world
and process images. The [contract](content/scenario-variables.md) defines admission,
revision, save/recovery and replay semantics. Editor integration, event stages,
additional scenario mechanics and hotseat remain open; browser product work is
still deferred. Validation reports use `build/test-results/m5-scenario-variables-`.

Validation: root, Automation and Desktop.Automation formatting and verification
pass; all three Release builds have zero warnings/errors. Native regression
passes 2,271 tests with the two existing platform skips. All 2,229 foundation
groups pass with 1,149 verified compiled inputs; coverage accounts for 273
families. All 50 shared Lua cases and production outcomes match on native/browser,
and isolated worker resource/framing checks pass. The 55 Python schema/gameplay
data tests pass, including the new format and unchanged classic provenance.
These cases exercise the production desktop task codec and owner restoration;
this boundary does not add a new graphical acceptance run or original-game
comparison. Editor, nested-event and hotseat gates remain open.


## Desktop acceptance of declared scenario values

`run_native_scenario_desktop.py --scenario-scripts --scenario-values --record-replay`
now authors a custom behavior package with fortress/Bank conditions and a naval
modifier driven by two declared values. Actual isolated Lua tasks change them
before and after a private choice. The driver inspects the documented native
world component in saved files, rather than reading the engine's mutable state.
Pending and accepted choice saves retain identical revision-1 state. Resuming the
accepted branch changes the phase once, producing revision 2. A subsequent saved
turn-entry event retains that same completed variable image.

The complete Linux desktop run passes 33 checks, including source-hidden replay
of 11 accepted owners (one ordinary and ten native), fresh-process pending-choice
resume and replay, frontend hidden-value exclusion, and eight malformed replay
variants per replay. Both replay outputs are OC2WLD02 and retain the completed
variable component. The standalone mixed-owner sequence suite also passes all
24 segment/sequence checks. Retained restored-choice and turn-event screenshots were
visually checked. Reports and checkpoint artifacts use
`build/test-results/m5-scenario-values-desktop`.

This qualifies native package/task/checkpoint/replay integration of declared
values. Existing foundation cases exercise their terrain/building/naval mechanic
consumers; this GUI flow does not independently exercise every corresponding
editor, AI or queued command. Those broader M5 gates, original-game interchange
and hotseat remain open. No browser product behavior or C# implementation changed
in this acceptance boundary.

The refreshed shared Lua receipts also pass all 50 native/browser cases with
identical production outcomes; the isolated worker resource and framing checks
pass. Browser runs remain interpreter maintenance evidence only.


## Research-grant checkpoint prerequisite

V03 grants, government prompts and V05 emissary reception now retain explicit
operation state instead of compiler iterator state. Captures include the original
arguments, committed phase, first-discovery flag, prepared choice, retry cursor,
recursive Great Library child and cosmetic failure messages. Restore performs no
gameplay or presentation; callers must supply the matching world, installed rules,
RNG and services. Government-entry/effect execution are not checkpoint boundaries.
Capture rejects executing callbacks, failed/disposed operations and grant chains
beyond the 64-level checkpoint budget; that budget does not change gameplay
recursion. Required callbacks still fail with their committed prefix intact.

Seven new foundation groups restore into separately decoded world/process and
RNG images, compare complete final images, and check government acceptance/refusal,
Library loss after child entry, first-discovery retention, emissary refusal/acceptance,
intelligence retries, prepared text, diagnostic messages and malformed snapshots.
The existing acquisition, research, diplomacy and scenario callers continue using
the same retained operation API. This is a prerequisite for the next S02 work:
scenario-dispatch capture and native owner/desktop serialization still reject
these nested decisions. No new save-file format or desktop checkpoint capability
is claimed here.

Validation: root formatting and verification pass, and root plus
Desktop.Automation Release builds have zero warnings/errors. Native regression
passes 2,278 tests with the two existing platform skips. All 2,236 foundation
groups pass with 1,150 verified compiled inputs; the inventory accounts for all
groups across 273 families. Reports use `build/test-results/m5-grant-checkpoint-`.
This boundary changes no Lua automation API and adds no new GUI acceptance or
original-game comparison evidence. The next owner integration must also retain
prepared intelligence windows and already accepted replies without repeating
report preparation or granting effects twice.


## Nested scenario technology owner checkpoints

S02 GiveTechnology now captures its admitted V03 grant rather than re-resolving
live event fields on resume. Dispatch and ordinary trigger scans carry the nested
state through turn entry and the native owner. Government and emissary decisions,
recursive Great Library grants and prepared intelligence windows preserve their
committed prefix, original call and diagnostic messages. Session snapshots retain
the displayed interaction independently of world state; restoration invokes no
report preparation or random draw.

OC2OWN03 adds the nested grant and prepared interaction only at this boundary.
Existing settled and text-only saves keep their version 1/2 layouts. The owner
preserves both unanswered choices and accepted queued choice/cancel input;
version/phase, recipient, choices and parent/child consistency are checked before
installation. Actual cancellation retains the round stop semantics. Later event
text returns to version 2, and successful human input to version 1. The native
replay path accepts these snapshots and resumes recorded choices without producer
scripts. Other nested lifecycle/mechanic states, broader editor/event work and
hotseat remain open. This boundary does not claim new graphical or independent
original-game acceptance; browser product work remains deferred.

Validation: root formatting and verification pass. Root and Desktop.Automation
Release builds have zero warnings/errors. The native suite passes 2,283 tests
with the two existing platform skips; all 2,241 foundation groups pass with
1,153 verified compiled inputs. Coverage accounts for all groups in 273 families.
The desktop driver's owner-container reader accepts version 3 and passes Python
compilation. Reports use `build/test-results/m5-scenario-grant-`. Full-owner tests
exercise government/Library and emissary reception across pending and accepted
choice/cancel boundaries, later text and normal city research; the local adapter
test exercises prepared intelligence restoration without report recomputation.
GUI acceptance for the new owner boundary remains the next validation step.


## Canonical advances in hybrid event packages

Desktop grant qualification exposed a missing event-binding join: classic-loaded
rule definitions have no native ID strings. `NativeEventContent` now resolves
the five registered government-advance IDs through the existing profile mapping,
including received-technology triggers and grant actions. Localized display names
and custom IDs do not change their fixed meanings. Conflicting or duplicate
installed claims and incomplete target catalogs are rejected; other references
still require one installed definition. This follows the existing canonical
identity contract and adds no slot inference from names or array order.

The fix is committed as `fd46d2e`. Root formatting/verification and root plus
Desktop.Automation Release builds pass with zero warnings/errors. Native
regression passes 2,284 tests with two existing platform skips; all 2,242
foundation groups pass with 1,153 verified compiled inputs. The new canonical
advance group is accounted for in the existing 273-family inventory. Headless
reports use `build/test-results/m5-grant-desktop-`. Graphical qualification is
recorded separately below.


## Desktop Library grant save/load and replay

The native scenario driver now accepts `--scenario-grants` with its script and
replay modes. The authored fixture uses an existing owned city for the Great
Library, a live guard for the scenario observation check, and a surviving foreign
city owner holding Monarchy. A turn event grants the second foreign copy and
suspends at the actual human government choice. Installed tribe names preserve
the documented F06 title normalization across the earlier classic-backed save.
These are specification-driven inputs on a generated world, not original-game
observations.

The desktop saves that choice as OC2OWN03 and restores its identity, prepared
prompt, cursor and complete checkpoint with source mounts removed. The comparison
allows only OC2CMD01's captured monotonic-clock field to rebase: the scenario
tasks are completed and the grant has no deadline. Every other component and
field must match. Accepting the revolution enters Anarchy and reaches later
event text with OC2OWN02; settled human input returns to OC2OWN01. A fresh
process restores the grant and reaches the same final gameplay state. Existing
owner tests retain the separate accepted-but-unexecuted reply boundary; ordinary
desktop event replies advance immediately.

All 36 graphical checks pass. The mixed recording contains 12 owners (one ordinary
and 11 native); it and the fresh-process recording replay with classic files,
package mounts, scenario sources and storage hidden. Both produce the same final
OC2WLD02 hash, including the declared scenario values. Each replay rejects eight
malformed resource/environment envelopes. All 25 replacement-sequence checks
also pass (`build/test-results/m5-grant-desktop-sequence.log`). The restored government-choice and
later-text screenshots were visually inspected. Artifacts use
`build/test-results/m5-grant-desktop-resume.json`, including pending/accepted task
images, the pending grant image, later event image, screenshots and both replay
traces/world outputs. Headless formatting/build/regression results are listed
above; no Lua interpreter or browser product change is included.

This closes the graphical Library-government checkpoint slice. Emissary and
intelligence GUI cases, other nested mechanic/parent checkpoints, further scenario
effects, editors, standalone content and hotseat remain within the active M5 goal.

## Scenario commands for AI unit orders

`scenario.order-unit` adds an independently granted mechanic to the scenario
client and declared script catalog. It identifies one unit by slot/token and
expected owner, revalidating both at admission and execution. S02 MoveUnit's
eligibility and order assignment are shared with the classic event path; native
commands leave rectangle/quantity selection to their producer and never relocate
units directly. Invalid destinations fail before mutation. Human/dead owners,
sleeping/working/AI-idle units and off-map units receive no order.

The existing native command component now validates this mutation's request,
result and exact effect arguments. Full native owner tests save a queued order,
execute it after restoration, retain completed results without reissuing effects,
and replay the recorded command without a producer. Separate tests replace,
delete or change the owner of a target after admission, cancel queued work and
revoke its authority. Lua tests use hidden unit observations, issue the real
command and preserve its completed effect after a producer error.

This extends scenario mechanic authority. It does not complete event-stage hooks,
hotseat, editors or the standalone native content gates. The new command's tests
qualify assignment and continuation, not an end-to-end authored campaign's later
AI path execution or original-game interchange.

Validation for this boundary: Release builds for the root, shared automation and
desktop automation solutions completed without warnings or errors; root/affected
optional formatting and verification passed. Native tests passed 2,287 with the
two existing native-audio/Windows-only skips. All 2,245 foundation groups passed,
with 1,156 compiled inputs verified. All 51 shared Lua groups passed and matched
on native and WASM, and the desktop worker resource/lifecycle checks passed.
Receipts use `build/test-results/m5-unit-order-*`; the successful shared browser
receipt is `m5-unit-order-lua-browser-final.json`. An earlier concurrent browser
run hit its driver timeout; the final run completed alone without changing runtime
settings or time limits.

Those shared checks exposed a separate event text restoration defect following
empty UTF-16 pool entries. The [event-state format record](content/native-event-state-format.md#text-construction-regression)
documents the observed constructor loss and the span-constructor correction;
no diagnostic round trips, altered media checks or runtime flags remain in the
implementation. Shared WASM checks are maintenance evidence, not completion of
the deferred browser product.

## Hotseat handoff state and classic view restoration

The N04 audit found that F06's signed introduction words were normalized to
Booleans on import. That changes the required exact-one test: a stored value 2
must introduce the player and select its first occupied owned city. The live
model and classic block adapter now retain the signed words. OC2REC02 extends the
native component for those values while canonical 0/1 states retain OC2REC01
bytes; full native world containers accept either version.

`HotseatHandoff` implements the retained core handoff: case-sensitive N01 password
retries, cancellation's inactive state, the subsequent informational handoff,
outgoing cursor capture, exact-one saved-view restoration or live first-owned-city
selection, introduction publication, actor switching and signed timer-seconds
preparation. It never selects a unit as a cityless player's fallback. Private
passwords are not stored in its decision/checkpoint objects. Restoration runs no
callbacks and does not repeat an already completed outgoing-cursor write.

This is a prerequisite for the desktop hotseat owner, not a playable hotseat
profile. The parent must revoke outgoing controller access and conceal cached
views/reports/console information before prompting; a handoff result cannot itself
create a participant binding. The complete N04 roster, turn loop, upkeep joins,
password/setup UI, timer ownership, HOT save/resume and automation handoff remain
required. The core operation admits mode 1 and player slots 1–7; dormant e-mail
and network mode changes are outside this operation's profile.

Validation uses the `m5-hotseat-handoff-` receipts in `build/test-results/`.
The root and Desktop.Automation Release builds pass with zero warnings/errors;
formatting and verification pass for both solutions. The native suite passes
2,291 tests with two existing skips. All 2,249 foundation
groups pass, and their receipt verifies 1,158 compiled inputs. Coverage accounts
for all groups across 274 families. These are specification-derived core and
format checks, not original-game interoperability or graphical hotseat evidence.
No Lua interpreter or automation code changed; browser product delivery remains
deferred.

## Hotseat round opening and outcome reports

`HotseatTurnEntryOperation` now composes the N04 opening from actual global,
retirement, report and event services. It computes human wonder ranges before
global advancement, uses reset selector -1, honors distinct runtime resume fields,
and performs no initial active gate. After retirement/outcome processing it checks
the live human set. Once selected, the all-humans-dead notice exits even when its
pending acknowledgment is followed by a roster change. Event admission is tested
once before the ordered turn, interval, random and technology passes; later passes
read their live inputs without retesting that outer gate.

`HotseatOutcomeOperation` captures human count before V08's actual history, score,
rating and Hall children. Afterward it removes the live local human only when
another human remains, and uses the captured count with the child's returned quit
value to determine the loop exit. It leaves the participant roster and loop-active
state to the caller. Local retirement and Hall adapters now admit hotseat; their
network/e-mail admission still rejects unsupported entry. Hall output failure
retains the report effects and required roster tail.

The operations retain pending children in memory. Complete native hotseat
checkpointing, the civilization scan/upkeep/movement loop, host-only handoff
interaction and concealed desktop/automation bindings remain required. The test
command used to exercise private Session routing is fixture-only, not a new
player capability or an exposed desktop hotseat mode.

Validation receipts use `m5-hotseat-entry-` in `build/test-results/`. Root and
Desktop.Automation Release builds pass with zero warnings/errors, and formatting
and verification pass for both solutions. All 2,255 foundation groups pass,
including six new N04 groups; the receipt verifies 1,161 compiled inputs. The
native suite passes 2,297 tests with two existing skips. Coverage accounts for all
groups across 275 families. The private-choice fixture explicitly uses a resumed
nonzero turn: V03's turn-zero initialization skips the presentation it exercises.
No Lua interpreter or automation implementation changed; browser delivery remains
deferred. These authored integrations do not establish original-game interchange
or graphical hotseat acceptance.

## Hotseat civilization rounds and outgoing authority

`HotseatRoundHost` now joins actual opening/outcome handling, password/view
handoff, civilization upkeep, start notices and human/AI movement. Each hotseat
civilization transition completes its command segment before asking the host to
conceal and revoke outgoing access. Host-owned prompts require the current
boundary object; old prompt replies cannot advance another decision. A concealment
failure aborts the owner, while cosmetic report failures retain diagnostics.
Human movement narrows the simulation human set to its civilization and later
restores the live participant roster. AI phases clear the human set, publish local
actor -1 and restore the produced saved byte with zero extension afterward.
Resume eligibility uses unsigned comparison; skipped scans get no hotseat fallback.
Selected human timer cleanup survives a changed time limit. Password cancellation
retains its state-change prefix and reaches normal loop cleanup.

The N04 invalid sentinel casualty notification is omitted as the specified safety
repair. The scheduler neither invents a ninth casualty log nor writes civilization
7's counter through an invalid index. Original deferred-drawing backing remains
comparison-only; production does not depend on that private renderer storage.

`PrepareHotseatHandoff` provides the required host authority barrier. It cancels
only outgoing accepted local commands that have not started, without running their
factories, then revokes all outgoing controllers. Running player operations and
queued accepted replies must settle first. Ordinary revocation still retains
accepted work for rebinding. Session-owned scenario authority and waiting private
choices survive handoff and can resume under the recipient's later binding.
The local upkeep/politics/government/rate adapters now admit hotseat with the same
captured-owner and private-recipient semantics.

These scheduler and authority integrations do not expose a desktop hotseat mode.
Full N01 setup/roster controls, concealed map/dialog/report/console caches, actual
timer services, suspended Lua tasks, native continuation/replay and HOT interchange
remain required. The scenario authority test uses an existing scenario fixture
only to exercise the barrier, not to claim conversion of its single-player owner.

Validation receipts use `m5-hotseat-round-` in `build/test-results/`. Root and
Desktop.Automation Release builds pass with zero warnings/errors; both solutions
pass formatting verification. All 2,261 foundation groups pass, including six new
round/authority groups; the receipt verifies 1,164 compiled inputs. The native
suite passes 2,303 tests with two existing skips. The government/rate composition
also runs in both local modes. Coverage
accounts for every group across 276 families. No Lua interpreter or task-runtime
implementation changed; browser product delivery remains deferred.

## Host-owned hotseat execution

`HotseatRoundHost.SubmitSegment` now uses the runtime's cooperative execution lane
without a player actor or frontend binding. Entry and AI work can run while player
views remain concealed. The private command descriptor is unavailable to player
clients, and the trusted owner alone can read the round's results and committed
effects. Existing private interaction delivery handles replies and withdrawal.
The host explicitly supplies the participant for unaddressed local notices;
mechanic-specific recipients take priority. A waiting choice survives controller
revocation and returns to the recipient's later binding. Removing or reassigning
that seat cancels the shown choice; changing a default recipient before a prompt
is published fails the operation without exposing it to the replacement seat.
Accepted replies must settle before a handoff, and pending host work excludes
new player commands.

Four new N04 groups exercise real human/AI rounds with no frontend, a private
retirement notice, recipient changes, and an S02 turn event whose treasury effect
and one-shot completion occur once. These checks establish the host execution
boundary. The complete shared player-command graph, desktop setup/presentation,
timers, automation handoff, native checkpoint/replay and HOT interchange still
need their integrated owners. The single-player owner and its replay profiles
explicitly exclude this lane.

Validation receipts use `m5-hotseat-owner-` in `build/test-results/`. Root and
Desktop.Automation Release builds pass with zero warnings/errors, and both
solutions pass formatting verification. All 2,265 foundation groups and 2,307
native tests pass, with two existing native skips; the foundation receipt verifies
1,165 compiled inputs. Coverage accounts for every group across 276 families.
No Lua interpreter or task-runtime implementation changed. Browser product
delivery remains deferred; these headless cases do not establish desktop hotseat
presentation or original-game interchange.

## Shared gameplay commands in hotseat

`LocalGameplaySession` now owns the common gameplay graph, scoped presentation,
traversal guard and player command implementations. `SinglePlayerSession` retains
its initialization, round scheduler and checkpoint/replay profile over that graph.
`HotseatSession` composes the N04 scheduler and authenticates input admission after
the password/view handoff. Concealment clears that admission before revocation.
Player turn commands request an engine step; only the trusted owner advances the
round, without using the outgoing or incoming player's authority. The shared
observer projection reports the current seat's facts and actual command admission.
Engine research notices work without a player actor and retain their explicit
civilization recipients.

Hotseat movement and city action wrappers leave pending outcomes for N04 after
the civilization's movement phase. This preserves the surrounding roster/count
transition and another human's game. The single-player immediate outcome and
save/replay paths remain separate. Explicit Quit/Retire uses the distinct
departure/elimination tail described below.

Five new N04 groups exercise actual movement, fortification, city rename/report,
rates, private revolution decisions and accepted-reply exclusion across two
authenticated seats. They also cover the outcome boundary, cancelled passwords
without incoming binding, and AI upkeep with no frontend under real presentation
scope. The existing research-notice privacy case now checks actorless host effects
and explicit notice recipients. This is a configured-world session composition,
not complete N01 setup, desktop concealed UI/timers, automation task handoff,
native hotseat persistence/replay or HOT interchange.

Validation receipts use `m5-hotseat-session-` in `build/test-results/`. Root and
Desktop.Automation Release builds pass with zero warnings/errors; both solutions
pass formatting verification. All 2,270 foundation groups and 2,312 native tests
pass, with two existing native skips. The foundation receipt verifies 1,168
compiled inputs, and coverage accounts for every group across 277 families.
No Lua interpreter or task-runtime implementation changed. Browser delivery
remains deferred.

## Hotseat Quit and Retire

`HotseatSession` now admits authenticated Quit/Retire through V08 §7 and N04 §7.
Retire retains the actual power-history, score, rating and Hall sequence; Quit
skips reports. After reports, the operation exposes the participant roster to
V01's actual forced-removal service with kill/recreate arguments zero. The live
kill-on-retirement option determines asset destruction. It publishes the resulting
participants and restores the captured active-human mask only while still in
hotseat mode. The departure latch and inactive human phase are independent of
the round-loop flag, so another participant can continue. The last participant
instead takes the display-close/audio-stop branch without V01 removal.

The host requests round cleanup after accepted departure, including a completed
tail with a report/redraw failure. Cursor-reset, display-close and audio-stop
are semantic presentation effects; graphical hotseat/media integration is still
an outer-owner gate. Network departure is outside this local operation's scope.
Native world-record v3 preserves the departure latch and signed introduction
words; ordinary v1/v2 output and classic F06 layouts remain unchanged.

Seven shared groups cover both kill policies, cancellation, the last participant,
retirement report order and Hall failure, live actor/roster/mode changes, redraw
failure, next-seat continuation, native version admission and an actual nested
restart/Library grant caused by a foreign spy lost inside removal. These
are specification-derived integration checks, not original-game observations.

Validation receipts use `m5-hotseat-departure-` in `build/test-results/`. Root and
Desktop.Automation Release builds pass with zero warnings/errors, and both
solutions pass formatting verification. All 2,277 shared groups and 2,319 native
tests pass, with two existing native skips. The foundation receipt verifies
1,170 compiled inputs; coverage accounts for every group across 278 families.
No Lua interpreter or task-runtime implementation changed. Browser product
delivery remains deferred.

## Hotseat setup options and turn timer

`HotseatOptionsSetup` now implements the local N01 game-option wizard rather
than reusing F05's single-player navigation. It restores default name references,
publishes difficulty/opponents/barbarians, installs standard rules on every Rules
attempt, honors advanced cancellation and preserves accepted local choices across
retries. The shared interaction interface exposes the common option questions;
the hotseat wizard owns its multiplayer settings and Back behavior.

The actual N03 setup timer child follows fixed and custom choices, outer-menu
retry defaults, custom integer parsing, autoplay toggles and the overwritten
modal-result rule for saving custom text. Missing accepted text requires a
producer or explicit retained input. Hotseat forces live chat/simultaneous off
while preserving accepted preferences; the startup gate controls whether the
seventh checkbox is read. No timer scheduling, in-game vote or network packet is
introduced by setup.

Seven shared groups cover these paths, including failures/retries and selected
calendar years. Complete N04 entry still needs to join these options and the
roster child below with world creation and the desktop launch/continuation owner.
This foundation does not close the hotseat product gate.

Validation receipts use `m5-hotseat-options-` in `build/test-results/`. Root and
Desktop.Automation Release builds pass with zero warnings/errors, and both
solutions pass formatting verification. All 2,284 shared groups and 2,326 native
tests pass, with two existing native skips. The foundation receipt verifies
1,173 compiled inputs; coverage accounts for all groups across 279 families.
No Lua interpreter or task-runtime implementation changed. Browser product
delivery remains deferred.

## Hotseat participant and tribe selection

`HotseatRosterSetup` now selects N04's participant count, runs the actual local
N01 tribe chooser and fills AI slots. It clears claimed membership once and
restarts count attempts with empty alive/human membership. Cancelling a later
player restores and removes the preceding player before retrying that player;
earlier names, preferences and other admitted effects remain. Player-count
choices retain their installed/optional rows, disabled entries, unclamped
default and full-width result. The full roster stops safely if that result
exceeds its two-to-seven-player input profile.

The tribe child handles occupied/claimed colors, gender and local-actor
publication, case-sensitive password retries, ordinary empty-name retries,
custom names/titles, city-style selection and failure cleanup. The shared
`LocalPasswordCheck` is also used by the existing retained handoff. No network
claim/lock protocol or password-creation UI is implied by this local checker.

Opponent selection uses the captured human count, consumes duplicate random
draws, normalizes the specified tribe rows 1–7 and retains Random overrides.
Cancelling its chooser returns normally so the outer setup can create the
world. A retained custom name outside the normalized rows resolves through its
color's local names. The eight new shared groups cover these semantics and
failure prefixes. Full world creation, scenario/saved-game roster entry,
desktop launch/concealment, timer scheduling and hotseat persistence remain open.

Validation receipts use `m5-hotseat-roster-` in `build/test-results/`. Root and
Desktop.Automation Release builds pass with zero warnings/errors; both solutions
pass formatting verification. All 2,292 shared groups and 2,334 native tests pass,
with two existing native skips. The foundation receipt verifies 1,177 compiled
inputs, and coverage accounts for every group across 280 families. No Lua
interpreter or task-runtime implementation changed. Browser delivery remains
deferred.

## Hotseat new-world creation

`HotseatWorldEntry` now joins N04's random, premade and custom world actions to
the actual N01 options/tribes, N04 roster, W02 generation and F05/V01 starting
population. Accepted preferences are saved before the specified definition
reloads and menu sound. Start balancing, technology grants and acceleration now
admit hotseat alongside single-player turn zero. The acceleration selection is
converted to its zero-based era, and retained capacity notices remain available
to the caller. Success leaves a configured world for separate session admission.

One owner crosses the fresh-game boundary and retains the candidate across
outer-menu retries. Accepted choices, preferences, file scratch and RNG progress
survive declined choosers; attempt-specific choice identities prevent duplicate
controlled-RNG keys. Cancellation/failure releases the world pin without
rollback and prevents another attempt on a partially generated candidate.
`ClassicHotseatWorldEntry` resets old file scratch once, restores home rule
lookup on each new-world attempt and attaches imported map compatibility/start
hints.

Six shared groups exercise actual random/custom and classic premade worlds,
multiple human starts, accelerated city/unit creation, successful retry,
controlled cancellation prefixes, failures, pin release and fresh-game isolation
on a reused runtime. These are specification-derived checks. Scenario/saved-game
startup, N01 session-begin effects, desktop launch/concealment, timer scheduling
and native hotseat owner persistence remain open; this integration does not
close the complete hotseat product gate.

Validation receipts use `m5-hotseat-world-` in `build/test-results/`. Root and
Desktop.Automation Release builds pass with zero warnings/errors; both solutions
pass formatting verification. All 2,298 shared groups and 2,340 native tests
pass, with two existing native skips. The foundation receipt verifies 1,180
compiled inputs; coverage accounts for all groups across 281 families. No Lua
interpreter or task-runtime implementation changed. Browser delivery remains
deferred.

## Hotseat session-begin effects

`HotseatSession` now performs N01 §13 before admitting the round loop or player
bindings. It applies F03 double movement to the installed land-unit table using
the live saved option, then activates the session/turn loop. With ShowHumanStarts
or Chieftain, turn zero without a live resume shares exploration across the
whole human set through the actual W01 setter. Remembered improvements, unit
visibility and city knowledge remain separate. Contact uses V04's actual flag
operation for every human pair, including self-pairs and humans absent from the
alive set, at any turn/resume state. N04 handoffs do not repeat these effects.

Five shared groups cover those gates and preserved knowledge/treaty channels,
imported nonzero option words, live versus remembered options, already-applied
movement tables and unchanged existing movement counters. A complete generated
world now passes from N04 setup through session beginning into both human input
phases, revoking the outgoing frontend at handoff. These are specification-derived
headless integrations. Graphical launch/concealment, scenario/saved-game startup,
timer scheduling and native hotseat owner persistence remain open.

Validation receipts use `m5-hotseat-start-` in `build/test-results/`. Root and
Desktop.Automation Release builds pass with zero warnings/errors; both solutions
pass formatting verification. All 2,303 shared groups and 2,345 native tests pass,
with two existing native skips. The foundation receipt verifies 1,181 compiled
inputs; coverage accounts for all groups across 282 families. No Lua interpreter
or task-runtime implementation changed. Browser delivery remains deferred.


## Hotseat game owner

`HotseatGame` now joins actual random/custom/premade setup to session beginning,
N04 pumping and classic HOT save/autosave operations. It retains a single fresh
candidate across setup retries and owns all participant/controller binding.
Required concealment runs after outgoing bindings are revoked; incoming view
preparation must succeed before a frontend receives its new capability. Handled
player commands request the next scheduler step, including automatic progression
after the last active unit finishes.

A private decision during a host segment or another player's retained command
uses a separate authenticated recipient gate. Password comparison does not mutate
simulation actors, saved views or loop state. The initiating operation and its
committed effects survive; other unstarted outgoing commands are cancelled.
The accepted reply runs before the responding controller is revoked. Returning
to the interrupted player's view requires another gate. Stale prompts, duplicate
replies, password mismatch, explicit expiry and shutdown while concealed are
covered. Cancellation and content/presentation failure release the candidate;
an unrelated active game remains usable.

Seven shared groups cover actual generated play through two handoffs, city
founding, HOT saves/autosaves, hidden S02 host text, foreign private decisions,
normal password cancellation and failure cleanup. Expected outcomes come from
the specifications and authority design, not original-game captures. Desktop
launch and cache concealment, scheduled timers, scenario/saved-game entry,
joining, automation task resumption and native hotseat checkpoint/replay remain
open. This is an owner integration, not completion of the hotseat product gate.

Validation receipts use `m5-hotseat-owner-` in `build/test-results/`.
Root and Desktop.Automation Release builds pass with zero warnings/errors;
both solutions pass formatting verification. All 2,310 shared groups and 2,352
native tests pass, with two existing native skips. The foundation receipt verifies
1,183 compiled inputs; coverage accounts for all groups across 283 families.
No Lua interpreter or task-runtime implementation changed. Browser delivery
remains deferred.


## Desktop owner and concealment boundary

The desktop shell, setup installer and gameplay view now use `IDesktopGame`.
The single-player wrapper retains its typed owner and existing save/replay hooks;
this is the shared host boundary needed for the hotseat owner. Player controls
still read scoped clients. A view rejects incoming rebinding until the previous
capability is revoked, its task adapter is detached, and its private state is
cleared.

Concealment now releases map scenes and retained draw receipts, dialog text and
reply inputs and accessibility labels, city tabs and rename drafts, work tooltips, production/report models, console
inputs and command suggestions, selections, task status and pending view actions.
Undo cannot restore cleared private drafts. Detached city buttons cannot submit
a command through a later view generation; dialog buttons retain their original
interaction identity. Task detachment returns the adapter to the host and stops
view-driven execution, without silently discarding task state.

`MapProbe --desktop-binding-checks` uses real Avalonia controls on an isolated
native display. An authored host renders two outgoing maps and crosses two actual
runtime lease handoffs. It checks private city/text/draft removal, cleared render
receipts, new observer observations and stale city/dialog callbacks. These checks
are a desktop concealment prerequisite, not the complete N04 product. Graphical
hotseat setup/authentication, N03 timer execution, per-seat task suspension/resume
and native persistence/replay remain open. The probe reuses the repository's
already pinned Avalonia desktop backend; production dependencies are unchanged.

Validation receipts use `m5-desktop-binding-` and `m5-desktop-bindings/` under
`build/test-results/`.
Root and Desktop.Automation Release builds pass without warnings or errors, and
both solutions pass formatting verification. The native control probe passes both
seat changes, including blank concealed renders; its identity verifies 13 compiled
assemblies and 923 source inputs. The actual desktop setup driver passes all eight
checks, including cancellation, replacement and saving. All 2,352 native tests
pass with two existing skips; coverage accounts for all 2,310 shared groups across
284 families. Browser execution remains deferred.

## Turn countdown and hotseat expiry

`TurnTimer` implements N03 §10's start, stop, resume and callback operations.
It keeps countdown, blink and registration state distinct, preserves signed
wrapping and F01 clock arithmetic, and retains an expired registration until
the outer stop. Scheduling failure does not suppress required notifications;
cancelling a registration does not erase an already delivered callback. Expiry
closes the selected windows in order and clears human movement without the
unit-order effects of an End Turn command.

The hotseat owner now detects that ended movement at its retained input boundary.
It finishes admitted commands and accepted replies before consuming that boundary
and running the next round segment. Seven specification-derived shared groups
exercise countdown boundaries, live reads, registration/notification ordering,
actual generated hotseat expiry and a private accepted reply with retained
treasury effects. They are authored integration checks, not original-game traces.

`DesktopTurnTimer` supplies the actual dispatcher scheduler and F01 clock adapter.
The native `MapProbe --turn-timer-checks` runs Avalonia's event loop to verify
expiry, non-repetition of the retained expired registration and cancellation of
a future callback. Its world and window-closure ports are authored. Full graphical
hotseat startup/authentication, real retained-window closure, in-game timer changes,
native timer/task persistence and network transport are still separate joins.
Browser delivery remains deferred.

Validation receipts use `m5-turn-timer-` and `m5-turn-timer/` under
`build/test-results/`.
Both root and Desktop.Automation Release builds pass without warnings or errors,
with formatting verification for both solutions. All 2,317 shared groups and
2,359 native tests pass; the two existing native skips remain. The foundation
receipt verifies 1,185 compiled inputs. The native timer probe passes and verifies
13 assemblies with 926 source inputs. Coverage accounts for all shared groups
across 285 families. No Lua interpreter or task-runtime code changed.

## Graphical hotseat new-world entry

The desktop setup screen now selects hotseat for generated/customized worlds and
classic maps. It uses the existing N01/N04 option, timer, participant, tribe,
name/title and password-check operations on the isolated candidate lane. Cancelled
world attempts return to the hotseat chooser; cancelling setup disposes the
candidate. The shared single-player wizard retains its own behavior.

`HotseatDesktopGame` connects the real owner to the shared player controls,
concealment boundary, native countdown and `Generated.HOT` saving. Handoff and
private-recipient gates show public identity information; secret inputs are
masked, exclude undo and never enter observation files. The outgoing cursor is
retained privately while all visible player data is cleared. Incoming binding
follows accepted owner authentication. Pending host/private decisions are followed
through their actual interaction identities. Timer closure acknowledges retained
city/intelligence reports through their close replies, preserving prior effects.

New-game setup suspends the active countdown; returning resumes it. An incoming
or restored view explicitly reactivates its scene after a previous owner releases
the shared map renderer. Ending a game revokes access and conceals its view.
An explicit locate-unit action supplies convenient navigation without adding a
unit fallback to N04's cityless introduction. It changes only view selection and
cursor position.

The native UI driver uses original-installation text data, real wizard controls,
two named human players, a founded city, classic HOT output, actual dispatcher
expiry and return to the first player. This is implementation integration evidence,
including replacement by an ordinary single-player candidate and fresh rendering,
not an original-game interchange claim. Password-protected saved-game entry and
password changing, scenario/custom-rule hotseat owners, per-seat automation,
native hotseat checkpoint/replay, joining and remaining modal windows are still
open. Single-player recording/task launch configurations cannot silently become
hotseat sessions. Browser delivery remains deferred.

Validation receipts use `m5-hotseat-desktop-` and `m5-hotseat-desktop.json*` under
`build/test-results/`.
Root and Desktop.Automation formatting verification and Release builds pass with
zero warnings/errors. The native suite passes 2,359 tests with two existing skips.
All nine hotseat UI checks, eight ordinary setup checks and two concealed view
handoffs pass. The binding probe verifies 13 assemblies and 928 source inputs;
both graphical drivers verify their compiled identities and selected input hashes.
Coverage accounts for all 2,317 shared groups across 286 families. Screenshots
confirm the located first-player unit and the fresh single-player replacement.
No Lua interpreter or task-runtime code changed.

## Hotseat password management

The desktop **Change password** action uses N01 §9 through a host-owned retained
operation. It checks a nonempty old password case-sensitively, accepts replacement
or explicit empty input, retains an accepted edit across its confirmation, refreshes
all password flags and clears the current player's pending flag on normal exit.
Cancellation and incorrect-old-password notices resume the stopped turn timer.
Missing output and stale replies cannot commit an empty or replacement password.

During a change the owner blocks gameplay commands, saving, pumping and new
controller attachment. Secret text bypasses command history and replay; the native
controls mask it, disable undo and clear it on reply or detachment. The graphical
driver sets both seats' passwords, exercises mismatch/cancel paths, verifies a
failed handoff remains concealed, authenticates the returning player and clears
the first password. Core/session cases also check the password in actual HOT
output. These are implementation integration checks; protected HOT loading,
native pending-operation persistence and original-game interchange remain open.

Validation receipts use `m5-password-` under `build/test-results/`.
Root and Desktop.Automation formatting verification and Release builds pass
without warnings or errors. All 2,319 foundation groups and 2,361 native tests
pass, with two existing native skips. The foundation identity verifies 1,187
compiled inputs; coverage accounts for every shared group across 287 families.
All fourteen graphical checks pass, including protected handoff, password
clearing, real timer expiry and a fresh single-player replacement. The masked
entry screenshot and observation checks retain no entered password text.
No Lua interpreter or task-runtime code changed; browser delivery remains deferred.

## Classic hotseat load owner

`HotseatGame.LoadClassic` reads a separate candidate using the F06 local content
ports. Its first host-owned continuation completes scenario-loaded events and
unit cleanup through authenticated private decisions. Only then does it check the
live hotseat mode, save preferences and apply N01's session-start effects. Final
rule identity and autosave configuration reflect those effects. N04 subsequently
resumes the saved civilization through the usual concealed handoff, without
repeating its already completed upkeep.

New and loaded games share gameplay composition. The load command is absent from
player descriptors, and private load access admits neither gameplay nor saving.
Failures close the candidate while retaining the previous owner. Five shared
groups cover HOT resume/re-save, saved views, doubled movement, protected load
messages, accepted event effects, actual invalid-unit deletion, ordinary-save
conversion, post-load mode rejection, malformed input, throwing presentation and
cancellation before/after a reply.

This boundary is the session-level loader. Desktop HOT entry, new-scenario hotseat
selection, native custom rules/tasks/checkpoint continuation, zero-human or
barbarian-observer files and independent original-game interoperability remain
open. Browser delivery remains deferred. Validation receipts use
`m5-hotseat-load-` under `build/test-results/`.
Root and Desktop.Automation formatting verification and Release builds pass
without warnings or errors. All 2,324 foundation groups and 2,366 native tests
pass, with two existing skips; the foundation identity verifies 1,189 compiled
inputs. Coverage accounts for every shared group across 288 families. The existing
fourteen-check desktop new-world/password/timer regression also passes after
sharing gameplay composition; it does not exercise graphical HOT loading.
No Lua interpreter or task-runtime code changed.

## Desktop HOT loading

The desktop **Hotseat** selection now routes **Load game** to the F06/N04 owner
with selected classic rule/text/event resources and owned media. Actual load
readiness controls installation; normal round pumping waits until the new owner
is installed. Private load messages use masked authentication and the shared
decision controls. Load cancellation remains available while all player views
are concealed. Failure or cancellation retains the paused game and its timer;
successful replacement releases it and activates the incoming view.

Loaded hotseat games save to `Loaded.HOT`. The native driver extends its generated
two-player fixture with malformed input and an authored scenario-loaded message.
It checks concealed password rejection, cancellation during the authenticated
message, restoration of the original player, saved-seat resume and a consumed
event surviving re-save/reload. Its ordinary setup/password/timer and single-player
replacement checks remain included. These are implementation integration results,
not independent original-game interchange evidence.

New hotseat scenario selection, native custom rules/tasks/checkpoints, zero-human
or barbarian-observer inputs and original-game interoperability remain open.
Browser delivery remains deferred. Validation receipts use `m5-hotseat-load-ui-`
under `build/test-results/`.

Root and Desktop.Automation formatting verification pass; the desktop Release
build has no warnings or errors. The `m5-hotseat-load-ui-retry.json` receipt records
all nineteen graphical hotseat checks, and
`m5-hotseat-load-ui-ordinary-retry.json` records nine ordinary-load checks.
Both verify 930 compiled inputs. The private load decision and replacement
screenshots were inspected. Project/coverage checks pass for 44 projects,
289 API families and the unchanged 2,324 shared groups; this desktop-only change
does not rerun or extend the preceding session-level gameplay qualification.

The first hotseat attempt exposed missing underscore keyboard handling in the
driver, now corrected. The first ordinary regression used a custom-title save
outside that driver's unchanged-title expectation across scenario conversion;
the successful retry uses its previously qualified stock-title fixture. Failure
capture now preserves diagnostics when virtual Xwayland cannot capture its root
window. These initial failed receipts remain separate from the passing retries.
No Lua interpreter or task-runtime code changed.

## Local scenario setup stages

S01's post-load briefing now has one implementation shared by single-player and
local preparation, retaining the confirmed classic argument mapping and F04
calendar rules. `ScenarioLocalSetup.Prepare` applies difficulty and local options,
uses the actual N03 timer chooser, preserves accepted preferences across retries,
and leaves both resume-new-game flags zero. It does not assign the game mode or
human roster; N04 owns those surrounding steps.

`SelectHumans` offers alive scenario civilizations with their names and signed
city/military counts. Accepted name and gender effects survive the specified
retry paths. A missing name resource retains the selected human bit. Completion
restores the first resume civilization while leaving stored player identity on
the last selected civilization. Zero/negative counts preserve that distinction
without inventing a player. Nominal difficulty/gender and bounded Unicode names
follow the existing safe input domain.

Seven shared groups test these transitions, including actual F06 retained events
and invalid-unit cleanup before setup. Full hotseat scenario load/reload ownership,
private load authentication, final session construction, desktop entry and native
scenario continuation remain unfinished. The callable e-mail timer skip is a
helper contract only. Browser delivery remains deferred.

Validation receipts use `m5-local-scenario-` under `build/test-results/`.
Root and Desktop.Automation formatting verification and Release builds pass
without warnings or errors. All 2,331 foundation groups and 2,373 native tests
pass, with two existing skips. The foundation identity verifies 1,192 compiled
inputs; project/coverage checks account for 44 projects, 290 API families and
every shared group. The nine-check single-player desktop scenario regression
also passes, verifying 932 compiled inputs and preserving authored/fallback
briefings, selection retries, cancellation and saved-seat resumption. Its briefing
screenshot was inspected. The first foundation run caught an overlength test
name intended for a later gender-rejection check; the corrected input reaches
that check and preserves the accepted name. No Lua interpreter or task-runtime
code changed.

## Classic hotseat scenario owner

`HotseatGame.StartScenario` now composes F06 loading, private authentication and
S01 preparation/count/human selection on the serialized candidate lane. Its
load-only graph accepts actual scenario decisions for the initial observer,
including civilization zero, without inventing a human membership. It admits no
normal gameplay and does not run N01 startup or save preferences. Temporary
clients are revoked before briefing and player selection. The selected roster
then receives a fresh session, final rule identity, startup effects and normal
concealed handoffs.

The owner retains RNG streams and preferences across file/briefing retries and
handles the distinct outer count/selection retry. The caller's wonder-suppression
request is reset at the outer boundary and applied after the briefing's option
restore. Cancelled access, rejected replies, input/media failures and cancellation
release the candidate while preserving the previous game. Four shared groups
exercise those paths, actual event effects/cleanup, delayed doubled movement,
selected-seat play and HOT output. These are implementation integration checks.
Desktop hotseat scenario entry, native package/custom-rule continuation and
original-game interoperability remain open. Browser delivery remains deferred.

Validation receipts use `m5-hotseat-scenario-` under `build/test-results/`.
Root and Desktop.Automation formatting verification and Release builds pass
without warnings or errors. All 2,335 foundation groups and 2,377 native tests
pass, with two existing skips. The foundation report verifies 1,194 compiled
inputs; project/coverage checks account for 44 projects and 291 API families.
All nineteen existing desktop hotseat checks and nine single-player scenario
checks pass, each verifying 933 compiled inputs. The private load screenshot was
inspected. These graphical receipts regress existing entry paths, not the new
scenario owner's still-unwired desktop entry. Initial test fixtures were corrected
for current HOT password-import RNG and its human-dependent Leader-record count;
the passing retry remains separate from the failed report. No Lua interpreter or
task-runtime code changed.


## Desktop hotseat scenario entry

The desktop **Hotseat** option now routes **Start scenario** through the classic
scenario owner. Private load messages use masked setup authentication before the
briefing. Difficulty, S01's six local options, the actual turn timer and player
count precede selection of existing civilizations. Each selection offers the
scenario's leader and signed city/military counts, then name and gender choices.
Previously chosen civilizations are unavailable; an exhausted list disables
acceptance while retaining cancellation and file retry.

Candidate retries release old media and private presentation caches. Failed or
cancelled setup retains the paused game; successful selection installs a fresh
private graph and starts with the first chosen player. These games save to
`Scenario.HOT` and resume through the classic loader. The native driver authors
a protected scenario from its generated two-player HOT and checks private load
rejection/cancellation, briefing slots, count-to-file retry, distinct selections,
first-seat play and consumed-event save/resume. The ordinary scenario driver
regresses the shared setup controls. These are authored integration checks, not
independent original-game interchange evidence.

Native hotseat packages, custom rules/tasks/checkpoints and original-game
interoperability remain open. Browser delivery remains deferred. Validation
receipts use `m5-hotseat-scenario-ui-` under `build/test-results/`.

Root and Desktop.Automation formatting verification pass, and the optional Release
build has no warnings or errors. All twenty-five graphical hotseat checks and
nine single-player scenario checks pass, each verifying 933 compiled inputs.
The private password/message, briefing and selected-player screenshots were
inspected. Project/coverage checks account for 44 projects, 292 API families and
the unchanged 2,335 shared groups. This desktop integration does not extend the
preceding session-level gameplay qualification. No Lua interpreter or task-runtime
code changed.

## Hotseat native input restoration boundary

The hotseat scheduler now exposes owned state at a settled human-input yield.
It retains the civilization scan, saved actor byte, timed-human flag and F04/U04
input position, together with the session's completed-input and explicit-advance
latches. A fresh session over separately restored world/process/RNG data bypasses
N01 startup and resumes this position without replaying upkeep, handoff, orders
or timer callbacks. Restoration validates the saved actor against the live human
phase before creating a client session.

Two shared groups compare active/idle input, fortification, End Turn and timer
expiry through the next human handoff and round completion. They compare exact
native world/process bytes and both RNG checkpoints, preserve live movement and
contact values, and check timer/upkeep counts. Pending host/player commands,
private replies before and after acceptance, password changes and malformed or
mismatched input state reject capture/restoration.

This is a prerequisite for the complete native hotseat owner. Participant and
controller identities, command queues, authentication, durable files/tasks and
external presentation/timer state still need integration. Mid-handoff,
private-operation and mode-adapted single-player fallback checkpoints remain
open. Browser product delivery remains deferred. Validation receipts use
`m5-hotseat-input-` under `build/test-results/`.

Root and Desktop.Automation formatting verification and Release builds pass with
no warnings or errors. All 2,337 foundation groups and 2,379 native tests pass,
with two existing skips. The report identity verifies 1,196 compiled inputs;
project/coverage checks account for 44 projects and 293 API families. The new
cases use the actual shared gameplay/round graph, while graphical native-save
qualification remains with the unfinished enclosing owner. No Lua interpreter or
task-runtime code changed.

## Native hotseat engine owner

Native capture now joins the settled input continuation with world/process/RNG
state, gameplay source identity, all participant seats, terminal player and host
commands, private update/effect cursors, notices and prepared reports. It retains
classic adapter scratch and opaque event/map records for later HOT exports.
The full roster remains distinct from the temporary single-actor simulation mask.

Restoration builds an independent candidate without loading through F06, replaying
S01/N01 or starting a new turn. The saved frontend identity and its delivery state
remain inactive until the returning player authenticates, even when the saved
pending-password flag was already clear. Authentication preserves report caches
and revision; a still-active timed phase resumes only after access is accepted.
External view capture and timer resumption guard owner reentry. Failed/cancelled
candidates retain the existing game.

Three shared groups compare real two-player play, private authentication, advisor
state, queued results, future handoff identities, world/RNG state and exact HOT
exports, including a loaded classic scenario's consumed event and opaque records.
This is the in-memory engine owner. Durable encoding, desktop native save/load,
resource capture, custom-rule autosaves, player/scenario tasks, suspended
operations and mode-adapted fallback remain unfinished. Browser product delivery
remains deferred. Validation receipts use `m5-hotseat-native-owner-` under
`build/test-results/`.

Root and Desktop.Automation formatting verification and Release builds pass
with no warnings or errors.
All 2,340 shared groups and 2,382 native tests pass, with two existing skips.
The report identity verifies 1,199 compiled inputs; project/coverage checks
account for 44 projects and 294 API families. No Lua interpreter or task-runtime
code changed. The shared engine cases provide this boundary's evidence; graphical
native hotseat save/load qualification awaits the desktop integration.

## Durable hotseat engine component

OC2HOT01 now encodes the native hotseat owner in five bounded components: exact
world/process state, both RNGs, selected gameplay sources and explicit owner
metadata. Shared command/report/file fields reuse the frozen OC2OWN01 encoding;
the new envelope validates the entire local roster, private deliveries and input
position. Decode is inert, owns its bytes, and does not execute rules or expose a
frontend. Actual restoration still checks live bindings and authenticates the
returning player.

Five shared groups cover durable two-seat continuation, consumed classic scenario
events and opaque HOT export, every advisor alternative, a prepared city report,
private rate-edit delivery and malformed envelopes/metadata with recomputed
checksums. Existing single-player codec cases continue to exercise the shared
encodings. The enclosing desktop
resource/view/timer transaction, custom-rule autosaves, scenario/player tasks,
suspended operations and fallback are still open. Browser delivery remains
deferred. Validation receipts use `m5-hotseat-codec-` under `build/test-results/`.

Root and Desktop.Automation formatting verification and Release builds pass with
no warnings or errors. All 2,345 shared groups and 2,387 native tests pass, with
two existing skips. Report identity verifies 1,204 compiled inputs; project and
coverage checks account for 44 projects and 295 API families. No Lua interpreter,
task runtime or graphical entry route changed. Desktop native-save qualification
remains with the enclosing integration rather than this engine codec.

## Desktop native hotseat owner and countdown

The desktop owner now captures/restores the engine, private presentation inputs
and paused native countdown. A restored candidate stays unready for installation
until its saved player authenticates. Attaching concealed controls cannot discard
the retained private view. Wrong or stale access leaves the candidate private;
cancelled candidates release resources while the source game remains live.

Native timer restoration retains N03 elapsed tick rounding, blink and the pending
callback's remaining delay while excluding offline/authentication time. It does
not restart the limit or close restored windows. Expired logical registrations
remain inert until the normal outer stop. Two shared timer groups and an actual
Avalonia owner probe cover these boundaries, including native expiry and the next
two-player handoff with exact world/process/RNG/input state. The probe uses
specification-derived fixture content, not an original-game behavioral oracle.

The public desktop owner integration still requires the enclosing resource
archive, durable desktop envelope and product save/load route. Native packages,
custom-rule autosaves, player/scenario tasks, suspended operations and fallback
remain open. Browser delivery remains deferred. Receipts use
`m5-hotseat-desktop-owner-` under `build/test-results/`.

Root and Desktop.Automation Release builds pass with zero warnings/errors;
root, App and Desktop.Automation formatting verification passes. All 2,347 shared
groups and 2,389 native tests pass, with two existing skips. Shared report identity
verifies 1,206 compiled inputs; the actual Avalonia owner probe verifies 1,305.
The complete graphical hotseat regression passes all 25 checks, including
scenario briefing, protected loading, HOT continuation and single-player
replacement, with 941 verified compiled inputs. Project/coverage checks account
for 44 projects and 297 API families.
No Lua interpreter or task-runtime code changed. These results qualify this
owner/view/countdown boundary; they do not close the enclosing native file route.

## Future gameplay resources for native hotseat saves

OC2GRC01 now supplies the complete external lookup set for the existing classic
gameplay content adapter: city/preference text, future spy/revolt/ransom reads,
and each declared S02 sound's scenario/home alternatives. Capture includes missing
files and home sections which have never been read. The native resolver chooses
the bytes; restored paths have no filesystem authority. The bounded codec is
inert and event-coverage validation rejects newly undeclared sound requests.

Six native tests exercise real gameplay content and S02 consumers after source
deletion, selected languages and explicit filenames, section and missing-file
fallbacks, capture limits and malformed envelopes. These are authored fixtures,
not original-game observations or audio-device qualification. The resource set
must be bound before live composition and reused on restoration. The enclosing
native hotseat file route still needs that integration; existing classic desktop
resource policies are unchanged. Browser product work remains deferred.

Root and Desktop.Automation Release builds and formatting verification pass with
zero build warnings/errors. The full native suite passes 2,395 tests with two
existing skips, including all six new resource tests and 2,347 shared groups.
Project and coverage checks account for 44 projects and 298 API families. Receipts
use `m5-hotseat-resources-` under `build/test-results/`. No Lua interpreter, task
runtime or graphical entry path changed in this boundary.

## Desktop native hotseat file route

The OC2DHT01 desktop envelope joins the engine, future resource archive, private
view and countdown. Generated, classic-loaded and classic-scenario hotseat games
freeze the selected gameplay resource set before composition and offer **Save
native game** alongside HOT saving. **Hotseat → Load game** stages native files
without classic load/setup events or original content access. Authentication
precedes installation, and native-loaded games keep native saving as their
primary action. Encoding finishes before opening the atomic file replacement.

The file probe uses actual persistence/composition and Avalonia authentication
after deleting source files. It covers malformed admission, failed output stages,
exact world/process/player observation, retained private inputs, native resave
and cancelled candidates. The graphical driver adds source-removal resume and a
subsequent handoff to its existing classic setup/save/load checks. Custom-rule autosaves, suspended mechanics, player/scenario
tasks, native packages, fallback and replay remain open; browser work is deferred.

The restored AI segment exposed a V03 observer lookup through N04’s local-human
−1. The documented range repair skips undeliverable notices, preserves the
emissary secondary draw and continues the actual technology grant. Shared tests
cover negative and above-range observers, reveal-map mode, repeated grants and
diplomacy retention. Native saving after timer expiry also no longer enables the
more restricted password-change action. The direct captured-file continuation
now reaches the next human handoff through real AI processing.

Root and Desktop.Automation Release builds pass with zero warnings/errors;
root, Desktop.Automation and App formatting verification passes. The native
suite passes 2,395 tests with two existing platform skips. All 2,347 shared
groups pass in a fresh report whose 1,206 compiled inputs verify. File and
continuation probes each verify 1,349 compiled inputs; the private owner/timer
probe verifies 1,307. The full graphical workflow passes all 31 checks with
946 compiled inputs, including source-removal native resume, wrong-password
concealment, the next human handoff and replacement by a single-player game.
The rendering assertion waits for the first restored frame before comparing the
visible state. Private/restored screenshots were inspected. Original text inputs
remain unchanged; these are cleanroom regressions, not original-game interchange
or audio-device qualification. Graph/coverage checks account for 44 projects and
299 API families. Receipts use `m5-hotseat-native-file-`,
`m5-hotseat-native-file/`, `m5-hotseat-native-file-owner/` and
`m5-hotseat-native-continuation` under `build/test-results/`.

## Ordinary custom-rule hotseat continuation

Generated and ordinary classic-loaded desktop hotseat can select an explicit
custom gameplay bundle. Manual saves use OC2DHT01 with exact rules, world/RNG,
resources, private inputs and countdown. F04 autosaves retain their specified
rotation and HOT preparation inside OC2RULE1; loading those rule-bound autosaves
requires classic content and fresh seeds. Their captured source archive supplies
the original custom rule selection. Full native loading ignores a new seed and
requires no original content directory. The setup UI preserves seed validity
until the selected file format is known.

`HotseatGame.LoadContinuation` checks the effective installed-rule fingerprint
before gameplay composition, F06 completion or preference writes. N01 double
movement is previewed on an owned definition snapshot using the same transform
as real startup; admission does not mutate tables or the applied flag. Both
movement settings have actual autosave/restore/handoff coverage. Custom scenario
and event-catalog inputs remain rejected pending their package profile; durable
tasks, pending mechanics and replay remain open.

Root and Desktop.Automation Release builds pass with zero warnings/errors;
root, Desktop.Automation and App formatting verification passes. The native suite
passes 2,397 tests with two existing platform skips; all 2,349 shared groups pass
with 1,207 verified compiled inputs. Built-in and custom desktop file probes each
verify 1,350 inputs. The actual graphical custom workflow passes all nine checks
with both data rules and the Lua provider, verifying 946 and 976 compiled inputs
respectively and six reporting inputs per run. The classic hotseat regression
passes all 31 checks with 946 compiled inputs. Restored screenshots were inspected;
original text inputs remain unchanged. These are cleanroom regressions, not
original-game interchange evidence. Graph/coverage checks account for 44 projects
and 300 API families. Receipts use `m5-hotseat-rules-` under `build/test-results/`.
No Lua interpreter or task-runtime implementation changed; browser delivery
remains deferred.

## Player task suspension across hotseat handoffs

`ScriptTask` now has an explicit host-only handoff boundary. Suspension requires
the outgoing lease to have been revoked; it retains the private VM and command
IDs while stopping interpreter polling and game dispatch. Rebinding requires the
same runtime, session, participant, observer, controller kind and access class.
An explicit user pause remains paused. Cancelled tasks cannot resume, and scenario
tasks retain their separate session authority.

Shared Lua cases use the actual generated hotseat owner to end a turn, conceal
the task through two handoffs, restore the original player and consume the earlier
receipt without resubmitting it. Additional cases check queued-command cancellation,
revoked queries, replaced sessions, wrong seats/grants/observers, and cached unit
targets rejected after ownership or lifetime changes. The desktop must still own
one private task adapter per seat, detach displayed output and retain command
records until their task releases them. This boundary does not provide desktop
task controls or durable task save/resume.

The optional Automation Release build passes with zero warnings/errors. Root
and Automation formatting verification passes. All 54 native Lua contract/resource
tests pass; source-bound native and WebAssembly reports also pass all 54 groups
and agree on their semantic result. They verify 1,249 and 1,251 compiled inputs,
respectively. The browser maintenance run uses Chromium 157.0.8103.50 and pinned
Playwright 1.58.2; it does not qualify browser product delivery. Graph/coverage
checks account for 44 projects, 301 API families and 2,349 foundation groups.
Receipts use `m5-hotseat-task-` under `build/test-results/`.

## Desktop per-seat Lua workers

The optional launcher now admits hotseat through `--script PATH --game new`.
Each authenticated participant explicitly starts an independent worker for the
selected source. `HotseatDesktopGame` detaches its adapter after outgoing
revocation, clears private controls/output and reattaches the host only after the
incoming player authenticates. The returning task waits for an admitted input
phase before obtaining a fresh automation lease. Explicit pause survives a
handoff; accepted command receipts remain retained across both seats.

Replacing the game disposes every old worker and creates Ready adapters without
executing scripts. Full native capture is unavailable while any task is live,
including a concealed paused task. Classic HOT saves/autosaves remain game-only;
durable task checkpoint/replay and native scenario tasks remain open. The host
records no VM stack in its native game file.
Retired or eliminated seats release their tasks using N04's retained participant
roster and civilization liveness. The active-human mask can temporarily exclude
the other players without cancelling their tasks; a departed seat cannot leave
an unreachable worker that permanently blocks native saving.

Root, Desktop.Automation and Automation Release builds pass with zero warnings
or errors. Root and Desktop.Automation formatting verification passes.
The native suite passes 2,398 tests with two existing platform skips,
including actual departures with both retirement policies. All nine graphical
hotseat task checks pass with 977 verified compiled inputs and five reporting
inputs. The restored and departed-seat screenshots were inspected; replacement
starts no task, departed workers exit, private output remains scoped, and original
text inputs remain unchanged. Isolated worker framing and instruction/heap limits
also pass.

Source-bound native and WebAssembly Lua reports pass all 54 groups and agree on
the complete semantic outcome. They verify 1,250 and 1,252 compiled inputs,
respectively; the maintenance browser is Chromium 157.0.8103.50 with Playwright
1.58.2. These are cleanroom regressions, not original-game interchange evidence
or browser delivery qualification. Graph/coverage checks account for 44 projects,
302 API families and all 2,350 foundation groups. Receipts use
`m5-hotseat-scripts-` under `build/test-results/`.

## Explicit player task steps

`PlayerStepTask` and `OC2PST01` add the player side of explicit continuation data.
A fresh bounded interpreter performs scoped reads and proposes one validated
transition and at most one ordinary command. The host publishes the accepted ID
and next phase together, then consumes the retained result without re-submission.
Player and scenario steps share bounded canonical data validation; player reads
reuse the existing observer-filtered adapter. Scenario authority, imperative
replies, command submission and destructive event drains are not exposed inside
a pure step.

The task image binds full lease identity, source hash, API/state versions,
phase/data, command IDs and limits. The live player's submission cursor changes
on every submission, including rejection, and rejects metadata predating later
work on that lease. Private pending dialogs and accepted input stay in the session
while task ownership transfers. The desktop worker accepts the new explicit
profile under its existing isolation and resource limits.

This is task metadata and execution support. Complete desktop owner persistence,
step-task hotseat rebinding and subscription restoration remain required; no VM
stack is saved, and existing desktop save guards remain in place.

Root, Automation and Desktop.Automation Release builds pass with zero warnings
or errors; formatting verification passes for all three solutions. The native
engine suite passes 2,398 tests with two existing platform
skips. Source-bound native and WebAssembly Lua reports pass all 57 groups and
match on their complete semantic outcome, verifying 1,255 and 1,257 compiled
inputs respectively. The shared cases cover a completed effect, a pending private
dialog, task transfer after an accepted reply, script/schema/cursor mismatch,
retired records, malformed images, stale targets and retained effects after
cancellation/error. The isolated worker passes the new profile's context and
transition exchange plus instruction/heap limits and framing checks.

The maintenance browser uses Chromium 157.0.8103.50 and Playwright 1.58.2; this
does not qualify browser product delivery. Graph/coverage checks account for
44 projects, 303 API families and all 2,350 foundation groups. Receipts use
`m5-player-steps-` under `build/test-results/`. These checks establish task metadata
and runtime behavior, not complete desktop owner persistence or original-game
compatibility evidence.

## Player automation in full native engine images

`OC2OWN04` extends the single-player native scenario owner with explicitly
approved ordinary automation leases. Each binding retains its submission cursor,
private unread updates, effect-delivery cursors and bounded production queue,
including dropped notifications. A pending authored player dialog survives before
its first display, while waiting, or after an accepted choice, text, cancellation
or timeout. Remaining deadlines move into the restored clock domain. Scenario
history and prior gameplay effects remain intact without being executed again.

Capture requires an explicit complete list of active automation identities;
restoration requires independent matching authorization and returns those scoped
clients for task reconciliation. Default capture/restore still refuses player
automation. Versions 1–3 retain their existing encoding. Arbitrary pending player
mechanics, player-task replay and hotseat task persistence remain guarded. This
engine boundary does not yet install a composed player task through desktop
save/load controls; that remains M5 work.

The shared Lua integration transfers a paused `PlayerStepTask` across both the
encoded full engine image and its explicit task checkpoint. It checks a completed
city founding followed by a private dialog, including an accepted reply not yet
executed. Restoring and finishing the task preserves world/RNG and submitted IDs.
Engine regressions separately cover every dialog phase, simultaneous scenario
history, independent production queues and overflow counts, missing/wrong authority,
unsupported pending mechanics and checksum-valid malformed metadata.

Root, Automation and Desktop.Automation Release builds pass with zero warnings
or errors. Root and Automation formatting verification passes. The native engine
suite passes 2,402 tests with two existing platform skips. Source-bound native
and WebAssembly Lua reports pass all 58 groups and agree on their complete
semantic outcome, verifying 1,259 and 1,261 compiled inputs respectively. Isolated
desktop worker framing and instruction/heap resource checks pass. The maintenance
browser is Chromium 157.0.8103.50 with pinned Playwright 1.58.2; this is not browser
product qualification. Graph/coverage checks account for 44 projects, 304 API
families and all 2,354 foundation groups. Receipts use `m5-player-owner-` under
`build/test-results/`. These are specification-derived regressions, not independent
original-game evidence or completed desktop player-task persistence.


## Joint ordinary and scenario task checkpoints

`PlayerScenarioTasks` now owns an explicitly started player step task alongside
all enabled declared scenario tasks. `OC2PLAY1` captures their common native engine,
archived player source/name/schema, task states and joint scheduler in one bounded
image. Ready remains unstarted, pause state persists independently for each
profile, terminal tasks remain inert, and restarting requires settled input and
a fresh ordinary lease. One step interpreter completes before another profile
can begin, preserving a checkpoint opportunity around private choices.

Shared real-Lua tests join scenario treasury prefixes and branches to a player
dialog, save pending and accepted replies, restore without interpreter creation,
and finish both original and restored owners with identical world/RNG and command
IDs. They cover disabled scenario scripts, Ready and cancelled states, mid-step
save guards, coroutine exclusion, restart, source/schema/authority mismatches,
malformed binary metadata and stale submission cursors. The tests exposed and
corrected native-owner cancellation admission for ordinary automation and legacy
frontend cursor reconstruction when upgrading an older image to OC2OWN04.

This is the joint engine/task persistence owner. Desktop controls, presentation
wrapping, atomic save/load installation and hotseat task persistence remain open;
no M5 integrated gate is closed by this component alone.

Root, Automation and Desktop.Automation Release builds pass with zero warnings
or errors. Formatting verification passes for all three solutions. The native
engine suite passes 2,402 tests with two existing platform skips. Source-bound
native and WebAssembly Lua reports pass all 61 groups and agree on the complete
semantic outcome, verifying 1,263 and 1,265 compiled inputs respectively. Desktop
worker framing and instruction/heap limits pass. The maintenance browser is
Chromium 157.0.8103.50 with Playwright 1.58.2; browser product delivery remains
deferred. Graph/coverage checks account for 44 projects, 305 API families and all
2,354 foundation groups; the identity and coverage checker tests also pass.
Receipts use `m5-joint-tasks-` under `build/test-results/`. This is cleanroom task
composition evidence, not graphical save/load qualification or original-game
compatibility evidence.


## Desktop player and scenario task continuation

The optional launcher accepts `--script PATH --steps VERSION` for an explicit
player step task. Native scenario owners now expose separate player and scenario
controls over one scheduler. Player Start remains explicit, pause and cancellation
are independent, and recovery mode still labels scenario scripts as disabled.
Scenario results and raw errors remain outside the player's status text.

`OC2DSK02` wraps the joint native engine/task image with the desktop cursor,
selection and pending presentation inputs. Save validates the complete image
before atomically replacing its destination. Loading approves the archived player
source and any scenario authority, restores the exact returned client sets and
follows a retained player dialog before installation. `--human` can resume without
the original script or package mounts. Ready, paused, completed and cancelled
states retain their behavior; an explicit restart acquires a fresh player lease.
Version 1 scenario saves and the existing coroutine launcher remain supported.

This closes the desktop integration portion of the single-player native task
checkpoint slice. Complete ordinary-game task owners, hotseat step persistence,
player-step replay and the broader M5 acceptance inventory remain open. Both
direct step recording and recording loads of version 2 images are guarded,
including images with an unstarted Ready task. Native content still uses its
documented hybrid classic services; this is not original-file-free startup.

Root, Automation and Desktop.Automation Release builds pass with zero warnings
or errors, and formatting verification passes for all three solutions. The native
engine suite passes 2,402 tests with two existing platform skips. Source-bound
native and WebAssembly Lua reports pass all 61 groups and agree on the complete
semantic outcome, verifying 1,263 and 1,265 compiled inputs respectively. Isolated
worker framing and instruction/heap limits pass. The browser maintenance run uses
Chromium 157.0.8103.50 and Playwright 1.58.2; browser delivery remains deferred.
Graph/coverage checks account for 44 projects, 305 API families and all 2,354
foundation groups, with the identity and coverage checker tests passing.
Receipts use `m5-player-desktop-` under `build/test-results/`.

The isolated Linux graphical runs pass 11 joint-task checks and 25 legacy scenario
checks. They cover Ready/recovery controls, ordinary saves that omit task progress,
pending and accepted private replies, cancelled/corrupt load preservation,
source-free cold resume, independent completion, terminal restoration, explicit
restart/cancellation and the recording guard. The retained legacy checks cover
version 1 files, coroutine controls and turn-entry event continuation. Nine hotseat
checks pass for private output concealment, pause retention, replacement disposal
and departure cleanup. All graphical reports bind 987 compiled inputs. The paused
player-choice screenshot was inspected for separate, usable control rows.
Receipts are `m5-player-desktop.json`, `m5-player-legacy.json` and
`m5-player-hotseat.json`. A combined graphical run was terminated with SIGTERM
before reporting; the driver now runs legacy and joint checks separately. These
are cleanroom regressions, not independent original-game evidence or M5 closeout.

## Ordinary single-player engine continuation

`NativeSinglePlayerOwnerState` adds an exact engine checkpoint for ordinary
single-player games, independent of a native scenario package. Its `OC2ONE01`
image retains the gameplay archive, world/RNG, classic file scratch, input,
terminal commands, prepared reports, private deliveries and explicitly admitted
automation leases. It always preserves the frontend's submission cursor,
including rejected/retired submissions when no automation is attached.

Restore approves every saved player identity before creating capabilities,
validates the local-human/mode and live rule identity, and composes the saved
owner without F06 loading, setup or a fresh turn. Supported pending turn-entry
events and authored player dialogs resume their accepted input once. The shared
capture boundary now admits ordinary games while retaining native scenario,
peer-work and replay restrictions at their respective owners.

Five new shared groups cover generated/loaded games with classic/custom rules,
real founding and report commands followed by another round, rejected/retired
submission cursors, dialog display/choice/text/cancel/timeout states, a loaded
classic scenario's turn-entry message, explicit authority mismatch and malformed
images/world identities. The classic-event fixture uses CP1252-compatible text
because its subsequent autosave is a classic file; native dialogs retain Unicode
coverage. These are authored cleanroom regression checks, not original-game
compatibility observations.

This supplies the engine component for ordinary player-task persistence. Desktop
resource/presentation packaging and task composition still need to consume it;
existing ordinary desktop saves continue to omit script progress. Hotseat task
persistence, player-step replay and the wider M5 gates remain open.

Root, Automation and Desktop.Automation Release builds and formatting verification
pass. The native engine suite passes 2,407 tests with two existing platform skips.
Shared native and WebAssembly Lua maintenance reports pass all 61 groups and agree
on their complete semantic outcomes, binding 1,268/1,270 compiled inputs. Desktop
worker replies, framing and instruction/heap limits pass. The browser maintenance
run uses Chromium 157.0.8103.50; browser product delivery remains deferred.
Graph/coverage checks account for 44 projects, 306 API families and all 2,359
foundation groups; identity and coverage checker tests pass. Receipts use
`m5-single-owner-` under `build/test-results/`. No graphical host flow changed in
this engine-only boundary, and this does not close an integrated M5 gate.


## Ordinary desktop saves and player tasks

`OC2DSP01` composes the ordinary `OC2ONE01` engine owner with captured classic
text/media, desktop inputs and optional `OC2PLY01` player-step metadata. Generated,
loaded and admitted classic-scenario games use the same captured resources during
live play and restoration. Classic games retain classic saving and gain a native
save action; custom ordinary games, native-loaded owners and explicitly selected
player steps use native manual saves. Rotating autosaves retain their existing
classic/rule-bound profiles.

The automation launcher archives the selected script, schema, logical task state
and command cursor together with its ordinary player authority. Ready selections
remain Ready; paused, completed and cancelled tasks preserve their controls.
Loading archived scripts asks for explicit approval before restoring any lease.
The native load path needs neither an original content directory nor a fresh
seed, restores desktop selection and follows retained dialogs without rerunning
F06 loading, setup or a turn. Candidate rejection and cancellation preserve the
current game. Native ordinary replay recording and hotseat task persistence remain
separate work.

Three shared Lua groups exercise pending and accepted dialogs, paused/terminal
recovery, explicit restart, malformed images, source/schema/authority mismatch and
stale submission cursors. Desktop file checks cover resource removal, exact native
resave, malformed envelopes and replacement failures. The graphical driver now
checks ordinary task checkpoints alongside the existing native scenario task flow,
including cold resume after removing both content and script sources. These are
cleanroom regression checks, not independent original-game observations.

Root, Automation and Desktop.Automation formatting/verification and Release builds
pass. The native engine suite passes 2,407 tests with two existing platform skips.
The worker protocol, replies and instruction/heap bounds pass. Graph/coverage
checks cover 44 projects, 307 families and all 2,359 foundation groups; identity
and coverage checker unit tests pass. Review also corrected double disposal of
generated-game media when optional task attachment fails.

Linux graphical receipts pass five ordinary-task checks (`m5-ordinary-desktop.json`),
ten joint player/scenario regression checks (`m5-ordinary-joint.json`) and thirteen
custom-rule setup checks (`m5-ordinary-custom.json`), each binding 994 current
compiled inputs. The custom case reloads archived hooks without its rules folder,
without a content directory and with an invalid fresh seed, then resaves exactly.
Ordinary and custom-hotseat file checks also pass against the shared captured
resources. The paused ordinary-dialog screenshot was inspected. Receipts and logs
use `m5-ordinary-` under `build/test-results/`.

Fresh native games retain a new runtime identity and, after the first setup,
imported preference/classic adapter metadata. The fresh-setup regression compares
world, both RNGs, gameplay sources, resources and desktop inputs byte for byte;
same-owner cancellation and native restoration still require complete save equality.
An initial combined graphical run was terminated before reporting, so ordinary
and joint suites now run separately. Interim tests also rejected stale build
identities and the former classic-only save comparison; the final receipts above
use the corrected desktop build and format-aware assertions. This slice closes
ordinary admitted task packaging, not the broader M5 acceptance gates or independent
original-game compatibility evidence.

Shared native and WebAssembly Lua maintenance executions pass all 64 groups,
binding 1,269/1,271 compiled inputs; all case and production stack/effect outcomes
match. The browser run on Chromium 157.0.8103.50 took
59,641 ms. An earlier run exceeded the former 60-second aggregate deadline; the
expanded owner suite now has a 180-second browser deadline and records elapsed
time. Individual Lua instruction, heap and command limits remain unchanged.
Browser product delivery remains deferred.

## Explicit player steps across hotseat handoffs

`PlayerStepTask` now suspends after the Session outgoing-seat revocation barrier
and rebinds only to a fresh exclusive lease for the same runtime, session,
participant, observer and access scope. Accepted transitions and command IDs stay
with their player. Rebinding reconciles retained receipts rather than replaying
commands; queued handoff cancellation and completed commands retain their actual
outcomes. Explicit pause and spent budgets survive. An unfinished pure interpreter
is discarded, so its uncommitted phase reevaluates current authorized observations
on return instead of retaining an old-seat observation cache.

`OC2PST02` stores the inherited submission cursor alongside existing task metadata.
A new submission belongs to the current lease; old accepted receipts remain bounded
and ordered across repeated handoffs. Version 1 output remains unchanged for tasks
without inherited submissions. Neither metadata profile replaces the complete
hotseat engine/task file join: suspended tasks cannot capture through revoked
leases, and native manual saves still exclude every live per-seat task.

The desktop step launcher now uses the same per-seat concealment, explicit Start,
pause/cancel, departure and replacement lifecycle as coroutine scripts. The shared
Lua cases cover completed/cancelled receipts, private result filtering, fresh/wrong
bindings, paused and cancelled tasks, uncommitted interpreter disposal, repeated
handoff, metadata restore, stale cursors and changed-owner/deleted targets. The
native graphical driver has a separate `--steps` profile; it requires no outgoing
step interpreter process to survive handoff. These are cleanroom integration
checks, not independent original-game observations or full hotseat persistence.

Root, Automation and Desktop.Automation formatting/verification and Release builds
pass. The native engine suite passes 2,407 tests with two existing skips. The
isolated worker protocol/resource checks pass. Graph/coverage checks account for
44 projects, 307 families and all 2,359 foundation groups; identity and coverage
checker tests pass. Shared native/WebAssembly Lua executions pass all 67 groups,
binding 1,270/1,272 compiled inputs, with identical case and production outcomes.
The browser execution used Chromium 157.0.8103.50 for required shared maintenance;
browser product delivery remains deferred.

Both Linux graphical profiles pass nine checks and bind 994 compiled inputs
(`m5-step-handoff-desktop.json` and `m5-step-handoff-coroutine.json`). The final
step screenshots show Ready after replacement and Cancelled after departure,
with native saving enabled. An initial coroutine attempt encountered an obsolete
choice during a handoff; the driver now rechecks interaction identity before
clicking, and its rerun passes. Screenshot captures wait for the compositor's
final paint after observation publication. Logs and receipts use the
`m5-step-handoff-` prefix under `build/test-results/`. This boundary implements
in-process step handoff; full hotseat task files and the other M5 gates remain open.

## Exact hotseat frontend cursor

Native hotseat captures now retain the frontend's actual submission cursor in
`OC2HOT02`, including rejected admissions and retired command results. The saved
lease remains inactive until password authentication, then resumes with that
cursor and the saved command allocation counter. This closes a state omission
found while preparing durable hotseat tasks; it does not enable task files.

The version 2 metadata adds a required u64 suffix without changing version 1
fields. The codec checks command ownership, counter bounds and that the cursor
covers every retained command of the frontend. Version 1 files remain readable
and byte-stable on codec round trip; their restoration uses only surviving owned
command IDs, since rejected/retired cursors were never stored. Recapturing a legacy
game writes version 2. Regression cases cover zero, retained, retired and rejected
submissions, private activation, identical new command allocation, malformed
cursors and legacy migration.

Root and App formatting/verification and Release builds pass with zero warnings/errors; the
native suite passes 2,408 tests with two existing skips. Ordinary and custom-rule
desktop hotseat file probes both pass source removal, password authentication,
malformed-input rejection, replacement failures and native resaving, each binding
1,365 current compiled inputs. Graph/coverage checks account for 44 projects,
307 families and all 2,360 foundation groups; identity/coverage checker tests pass.
Logs and desktop receipts use `m5-hotseat-cursor-` under `build/test-results/`.
No interpreter or Lua adapter behavior changes in this boundary.

## Hotseat engine player authority and private dialogs

OC2HOT03 adds current-seat automation bindings and supported pending player dialogs
to the native engine owner. Each binding retains exact submission and delivery
cursors, updates and production notifications. Capture requires the exhaustive
active automation list; restoration requires exact host approval and stages every
grant inactive. Only the saved player's password authentication exposes the
frontend. The trusted task host then claims each approved player binding once and
reconciles task metadata before pumping the candidate.

Private dialogs preserve queued begin/cancel, awaiting choices and accepted
choice/text/cancel/timeout input. Authentication rebases a live remaining deadline,
excluding file loading and password-entry time. Capturing a supported dialog uses
the owner-validated input phase while the standalone input checkpoint API retains
its settled-command guard. Earlier-seat receipts remain private and become visible
again only through that player's later normal handoff. Game-only OC2DHT01 files
reject task owners before output creation or restoration. Full per-seat source and
step metadata packaging remains the next join; this engine profile alone does not
complete durable hotseat tasks.

Root and Desktop.Automation formatting/verification pass. Root, Desktop.Automation
and Automation Release builds pass with zero warnings/errors. The native engine
suite passes 2,411 tests with two existing skips, including the three new hotseat
player groups. Review added pre-authentication expiration suppression and rejection
of retained command actors that disagree with a saved automation identity.

Ordinary and custom-rule desktop file probes pass, each binding 1,366 current
compiled inputs. They also reject valid task engines inside a game-only envelope
and prove that rejected captures never open output. The isolated Lua worker passes
its protocol/resource checks. All 67 native/WebAssembly Lua groups and their
production stack/effect outcomes agree, binding 1,271/1,273 compiled inputs;
Chromium 157.0.8103.50 supplied shared maintenance evidence only. Graph/coverage
checks account for 44 projects, 308 families and 2,363 foundation groups; identity
and coverage checker tests pass. Logs and receipts use `m5-hotseat-player-` under
`build/test-results/`. Browser product delivery remains deferred.


## Hotseat source and per-seat task archive

OC2HPT01 archives the selected player-step source/schema and up to eight private
seat records. Ready and terminal UI states remain distinct from an executing
task. Active tasks must exactly match every saved automation grant and cursor;
suspended tasks have historical identity and retained receipts but no live grant.
The join rejects changed source/schema, foreign seats, omitted active tasks,
stale cursors, missing or foreign receipts and malformed or oversized metadata.

`PlayerStepTask` now captures and restores suspended explicit state without a
client or interpreter. The returning player still needs authentication and a
fresh matching lease, and reconciles its old results before continuing. Spent
budgets, phase/data and explicit pause survive; terminal tasks cannot be revived.
Shared real-engine/Lua cases save both an active and an absent seat, resave them,
return to the paused first seat and consume its end-turn receipt without replay.
Private pending/accepted dialogs and inert Ready/terminal metadata also round trip.

This completes the inert task/engine join. Desktop file-envelope integration,
archived-script approval and attachment after private authentication, cold-start
file tests and the broader M5 acceptance gates remain open. No browser product
work is included.

Root, Desktop.Automation and Automation formatting/verification and Release
builds pass. The core suite passes 2,411 tests with two existing platform skips.
All 71 shared native/WebAssembly Lua groups pass with matching production
outcomes, binding 1,273/1,275 compiled inputs; the isolated Lua worker also passes.
The first identity-checked native report correctly rejected a missing expected
linked-source entry for the archive codec; adding that entry and rerunning the
report resolves it without changing C# behavior. Chromium 157.0.8103.50 supplies
shared-runtime maintenance evidence only. Graph/coverage checks account for 44
projects, 308 API families and all 2,363 foundation groups; identity/coverage
checker tests pass. Logs and receipts use `m5-hotseat-archive-` under
`build/test-results/`. No graphical cold-load claim is made for this component.


## Complete desktop hotseat player-step files

OC2DHT02 joins archived source and every seat's explicit task state to the native
engine, captured gameplay resources, private desktop inputs and timer. Selecting
`--steps` makes native saving the primary Save action. The `--human` launcher can
cold-load the archive without the original script or classic resource directories.
The provider validates the task/history join and obtains script approval before
creating an engine candidate. Saved current-seat grants stay inactive until
password authentication; absent seats remain inert until normal handoff. Loading
preserves Ready, terminal and explicit pause states without starting tasks.

The graphical checks exercise both seats' saved pauses and receipts, approval
cancellation, incorrect-password concealment, source removal, repeated saving,
replacement and player departure. A separate private-dialog path saves a paused
script at its authored choice, cold-loads the prompt, consumes the reply, applies
its rate change and resaves/reloads the completed task. Game-only OC2DHT01 files
retain their encoding and coroutine tasks keep their in-process lifecycle.

Pause now discards only an uncommitted pure interpreter, so a paused step can
always be checkpointed; consumed budgets remain unchanged. Regression work also
fixed command retirement racing between the UI and task host, and prevented a
departing terminal task from reentering owner revocation inside the handoff
callback. The task host now retains its retirement queue until it drains.

Hotseat scenario authority, native player-task replay, unsupported pending
mechanics and the broader M5 inventory remain open. Browser product delivery is
still deferred; shared Lua maintenance is checked on native and WebAssembly.

Root, Desktop.Automation and Automation formatting/verification and Release
builds pass. The core suite passes 2,411 tests with two existing platform skips.
All 71 native/WebAssembly Lua groups and production outcomes agree, binding
1,273/1,275 compiled inputs; isolated-worker checks pass. The lifecycle regression
now verifies that pausing an unfinished pure step permits capture and inert
restoration while retaining its consumed budget, replacing the old save-blocking
expectation.

The actual desktop driver passes 14 two-seat cold-load checks, 5 private-dialog
checks and 9 coroutine regression checks, each binding 997 compiled inputs.
Ordinary and custom-rule file probes pass malformed/empty-task admission,
missing-provider rejection, source deletion, exact restoration, resaving and
replacement failures, each binding 1,367 compiled inputs. Graph/coverage checks
account for 44 projects, 308 API families and all 2,363 foundation groups;
identity/coverage checker tests pass. Receipts use `m5-hotseat-files-` under
`build/test-results/`. These are cleanroom regressions, not independent original
HOT interchange evidence or full M5 closeout.

## Custom rules in Classic hotseat scenarios

The Classic S01/N04 entry loop accepts explicitly selected data rules and pure
rule hooks. Binding occurs before F06 load effects and on each retry. The
temporary load observer still authenticates private messages before briefing,
options and roster selection; only the final roster receives normal turn access.
Declared scenario variables and native event packages still require their own
owner and remain unavailable in hotseat. No adjacent script is discovered.

Custom scenario manual saves use the existing full native desktop envelope.
Captured world/RNG, Classic event consumption, gameplay archive and presentation
resources restore without repeating setup or load effects. Rule-bound autosaves
retain their separate F06 load semantics and still require Classic content and a
fresh seed. No format version or additional authority is introduced.

Two added shared groups cover setup identity/private access, missing or invalid
rule sources, unsupported variable schemas, candidate cancellation, consumed
events, exact native state and two handoffs, and rule-bound autosave restoration.
The native suite passes 2,413 tests with two existing skips. Root and
Desktop.Automation formatting/verification and Release builds pass with zero
warnings/errors. The graph checker covers 44 projects; the ownership ledger
accounts for 308 families and 2,365 shared groups. Eight source-identity and
three coverage-validator tests pass.

The graphical driver passes 32 checks with data-only rules and the same 32 with
pure Lua hooks. These include private load-message authentication, setup
cancellation and count retries, actual custom fortress/airbase eligibility,
primary native saves, corrupt-input and authentication cancellation isolation,
archived-source restoration after deleting rule/scenario/content directories,
resaving, the next private seat, and replacement by an ordinary game. The two
receipts bind 957 and 997 compiled inputs respectively. Logs and receipts use
`build/test-results/m5-hotseat-scenario-`. No interpreter machinery changed;
these are desktop specification-derived regressions, not original-game
interoperability or browser-product evidence.

## Native hotseat package setup and continuation

The native package path now joins the existing authenticated S01/N04 setup loop.
It accepts a declared single-player or hotseat Classic starting world, selects
the package locale/briefing and binds native event definitions, literal text and
exact declared media. It does not discover adjacent EVENTS or Lua files. Native
rule schemas initialize before load effects; retries rebuild from the same
archived world and retain the setup contract. Enabling scenario tasks remains
unsupported here and is rejected explicitly; desktop declarations require the
existing recovery choice without tasks.

OC2HOT04 retains the complete package and native event-binding identities in
addition to the existing world/RNG/roster/private input state. It shares the
player-task authority extension, including approval before restoration and
authentication before claiming leases. Native restoration rebinds saved records
without repeating setup or consumed events. OC2DHT01/02 continue to capture the
remaining Classic resources, private view and timer. Native event audio comes
from the archived resource rather than Classic filename search.

Native hotseat autosaves use OC2SCN02, with the same bounded components as the
single-player capsule and an explicit hotseat mode. They preserve native event
state and package sources but intentionally retain the existing F06 loading and
fresh-seed contract. Full native manual saves retain exact RNG/owner state.
Scenario task authority, suspended native mechanics and hotseat replay remain
open; this integration does not close the full M5 scenario or hotseat gate.

Three added shared groups cover both starting-world modes, literal private load
effects, scenario-variable schemas, exact event/media restoration over two
handoffs, approved player bindings, autosaves, damaged metadata and failed or
cancelled candidates. The native suite passes 2,416 tests with two existing
platform skips. Root and Desktop.Automation formatting/verification and Release
builds pass with zero warnings/errors. Project/coverage checks cover 44 projects,
309 families and all 2,368 shared groups; eight source-identity and three
coverage-validator tests pass.

The actual desktop driver passes 33 checks with data rules and the same 33 with
pure Lua rule hooks, binding 959 and 999 compiled inputs respectively. It covers
localized native briefings, literal Unicode event text, private authentication,
setup retries, rule eligibility, OC2SCN02 loading after package removal, exact
manual restoration after removing all source directories, resaving, subsequent
handoff and ordinary-game replacement. Autosave loading explicitly supplies
Classic content and a fresh seed; exact manual loading requires neither.
Receipts and logs use `build/test-results/m5-native-hotseat-`. These are authored
contract and implementation regressions, not independent original-game
interchange or browser-product qualification. No interpreter machinery changed.

## Hotseat scenario authority and live tasks

The native hotseat engine now retains explicit scenario-script enabling and
binds each declared task once at authenticated human input. Source identity and
capabilities come from the selected package; recipient grants use the retained
roster, independent of N04's active-human mask. Private choices conceal and revoke
outgoing player access while retaining scenario authority. Password checks,
accepted replies, timeouts and issuer revocation use the existing owner lane;
the interrupted player's view returns without changing the simulation actor.

Normal turn handoffs retain the scenario client. Enabled profiles reject the
incomplete OC2HOT04 capture even before activation or after revocation, and their
autosaves skip before filesystem changes. Desktop package selection remains
recovery-only until the task host and complete authority/task continuation are
integrated. This does not close the full hotseat or M5 acceptance gate.

Three shared foundation groups exercise activation/grants, hidden effects and
private access, two normal handoffs, stale access, accepted input, timeout,
revocation, shutdown and persistence guards. The shared Lua task suite adds a
coroutine/step integration with a private foreign-player choice, paused handoff,
step checkpoint rebinding and later effects under the same session identity.

Root, Desktop.Automation and Automation formatting/verification and Release
builds pass. The core suite passes 2,419 tests with two existing platform skips;
all 72 native automation tests pass. The shared native/WebAssembly reports agree
on all 72 Lua groups and the complete production outcome, binding 1,278/1,280
compiled inputs. Browser execution uses the existing explicit Node/Playwright/
Chromium configuration; this is shared interpreter maintenance, not browser
product delivery. Graph/coverage checks account for 44 projects, 310 families and
2,371 foundation groups; eight source-identity and three coverage-validator tests
pass. Logs and receipts use `build/test-results/m5-hotseat-authority-`.


## Durable hotseat scenario engine authority

OC2HOT05 adds an explicit enabled-task engine profile. It retains every activated
declared identity, exact scenario grants and command state, including private
foreign-player choices and accepted input. The interrupted turn seat is separate
from the authenticated displayed recipient. Restoring validates package identities,
roster, counters, command ownership and approval before composing the candidate;
private player/task capabilities remain unavailable until authentication. Active
task leases can then be claimed once, and revoked activation cannot be restarted.
Authentication preserves the remaining decision timeout. Accepted input executes
once, then temporary access returns to the interrupted player.

The engine component supports authenticated input/private choices and coexistence
with current-seat player automation. Concealed/handoff boundaries, arbitrary
pending mechanics and complete desktop scenario task files remain open. Existing
capture APIs and OC2DHT01/02 reject enabled scenario tasks; autosaves still skip.
This preserves the desktop recovery-only selection until its task host and file
transaction can retain all checkpoints.

Three new foundation groups exercise inert round trips, exact approval, password
privacy, pre-activation and revoked identities, mixed player/scenario history,
private choices before/after display, accepted replies, timeout, revocation and
subsequent handoff equivalence. The shared Lua owner case restores real paused
step checkpoints and terminal tasks without repeating earlier treasury effects.
The desktop file probe rejects incomplete scenario envelopes before replacement.

Root, Desktop.Automation and Automation formatting/verification and Release
builds pass. The core suite passes 2,422 tests with two existing platform skips;
all 73 native automation tests pass. Shared native/WebAssembly reports match all
73 Lua groups and the full production outcome, binding 1,280/1,282 compiled inputs.
The isolated desktop file probe passes source removal, private authentication,
native resaving, malformed-envelope admission and replacement-failure checks,
including rejection of incomplete scenario files. Graph/coverage checks account
for 44 projects, 310 families and 2,374 foundation groups; eight source-identity
and three coverage-validator tests pass. The initial coverage check found unsorted
new ownership paths; sorting the manifest fixed it and all remaining checks passed.
Logs and receipts use `build/test-results/m5-hotseat-save-`. Shared browser tests
are interpreter maintenance evidence; browser product delivery remains deferred.

## Desktop hotseat scenario task integration

The optional automation launcher now offers explicit enabling of declared hotseat
scenario tasks and installs one scheduler over scenario tasks and optional private
per-seat player scripts. It finishes a pure step evaluation before switching task
sets. Scenario leases and explicit state survive concealed handoffs; private prompts
are followed only through the authenticated recipient. Controls report generic
scenario status without copying hidden output or exception details.

OC2HST01 stores declared steps, scheduling position and optional OC2HPT01 player
state, validated against the exact OC2HOT05 engine before approval. OC2DHT03 adds
that archive to the atomic native desktop file, including owned package/resources,
view and timer. Restoration asks for script approval, authenticates the displayed
player, then claims saved leases and restores task metadata before installation.
Ready activation, pause and terminal state are retained; accepted commands are not
submitted again. Enabled coroutine sets remain playable but cannot persist VM stacks.
Autosaves, concealed/handoff snapshots, wider pending mechanics and replay remain
separate work. Joint player/scenario graphical qualification is tracked separately
from the scenario-only file flow and shared mixed-metadata tests.

Root, Desktop.Automation and Automation formatting and verification pass. Release
builds pass with no warnings/errors; 2,422 core tests pass with two existing skips,
and all 75 native automation tests pass. Shared native/WebAssembly results agree
on all 75 Lua groups and the full production outcome, binding 1,283/1,285 compiled
inputs. These shared browser checks maintain interpreter behavior; browser product
delivery remains deferred. Graph/coverage checks account for 44 projects, 310
families and 2,374 foundation groups; eight source-identity and three coverage
validator tests pass. The isolated desktop file transaction probe also passes.

The final graphical route passes 27 checks, including declared-script enabling,
private-recipient pause/save, malformed-image and approval-cancellation isolation,
source removal followed by a cold process restart, wrong-password concealment,
accepted-result save/resume, exactly-once later effects, terminal reload and the
subsequent normal handoff. Its report is
`build/test-results/m5-hotseat-tasks-desktop.json`; other logs and receipts use
`build/test-results/m5-hotseat-tasks-`. Preflight found a driver control-name typo;
identity validation also caught a post-build documentation edit and two missing
linked-file entries in the validator. The driver and validator were corrected,
artifacts rebuilt where required, and final pinned runs pass. No original-game
interchange or complete M5 gate is claimed by these implementation checks.


## Joint hotseat player/scenario graphical qualification

The desktop driver’s `--joint-tasks` mode launches an explicit player task together
with the declared scenario step task. The player puts its unit to sleep; the
scenario observes that order through its granted unit page, applies an initial
treasury effect and asks the other player a private question. This deliberate
handshake avoids assuming an interpreter or UI timing order. The player task is
suspended while the scenario choice is paused and the complete joint owner is saved.

After removing the package, custom rules, Classic text and player script, a cold
human-launcher process approves the archived scenario and player sources and
authenticates the private recipient. Wrong-password authentication remains
concealed, and cancelled approval preserves the live choice. Replying returns to
the interrupted player; its running
step is separately paused and saved alongside the accepted scenario result.
Restoration preserves both pause states. Resuming only the scenario applies its
later treasury effect once while player rates remain unchanged. A further reload
keeps the scenario completed and the player paused; resuming that player then
applies its rate change. The final joint reload and two normal handoffs retain
Completed for the issuing seat and Ready for the other seat while preserving
private task status and the final treasury/rate values.

All 31 graphical checks pass in
`build/test-results/m5-hotseat-joint-ready.json`, with compiled source, driver,
fixture, resource and artifact identities. Initial attempts found an incorrect
coroutine-only query in the authored player fixture and an assertion made before
Start became available. The fixture now uses the explicit-step unit page, the
driver waits for the actual control boundary, and assertion failures retain the
observed state. No production change was needed. This qualifies the combined
OC2DHT03 path; unsupported pending mechanics, hotseat replay and the broader M5
acceptance inventory remain open. Original installation inputs are text data,
not original-game executable observations.

The Release desktop build passes with zero warnings/errors. The final shared
native/WebAssembly receipts match all 75 Lua groups and the complete production
outcome, binding 1,283/1,285 compiled inputs. Graph/coverage checks cover 44
projects, 310 families and 2,374 shared foundation groups; all eight identity and
three coverage-validator tests pass. Logs use `build/test-results/m5-hotseat-joint-ready-`.
This boundary changes only the authored fixture, graphical driver and evidence
records; shared browser execution remains interpreter maintenance, with browser
product delivery deferred.


## Scenario-authored aggression

`scenario.make-aggression` accepts explicit `who`/`whom` civilization operands
under its own declared grant. Both local owners execute S02's live recipient
checks and the existing V04 force-war service through their actual gameplay graph.
There is no player impersonation, synthetic treaty implementation or extra
same-civilization prohibition. The scope supplies existing semantic presentation
callbacks without marking player input handled. Dead recipients are checked again
when a queued command executes, including after native restoration.

The API separates V04's integer `result` from Boolean `invoked`: a zero result
can still accompany treaty changes. A completed invocation retains one effect
with exact operands. OC2CMD01 validates that distinction and preserves both queued
and terminal records through the enclosing owner profiles. Native replay uses the
recorded command; it does not rerun producer Lua. The new groups exercise no-contact
zero-result mutation, repeated aggression, denied grants/player access, cancelled
and revoked queued work, dead participants, equal operands and hotseat restoration.
Lua checks cover both task forms and failure after an applied action. Remaining
scenario mechanics and event subscriptions are still separate M5 requirements.


Root, Desktop.Automation and Automation formatting/verification and Release
builds pass with zero warnings/errors. The core suite passes 2,425 tests with
two existing skips; all 76 native Lua tests pass. Shared native/WebAssembly
receipts match all 76 groups and the complete production outcome, binding
1,286/1,288 compiled inputs. Graph and coverage checks account for 44 projects,
310 families and 2,377 shared foundation groups; all eight identity and three
coverage-validator tests pass. The isolated desktop hotseat file checks pass.
Logs and receipts use `build/test-results/m5-scenario-aggression-`. These are
specification-derived integration checks. Browser product delivery remains
deferred, and the wider M5 acceptance inventory remains open.


## Scenario-authored technology grants

`scenario.give-technology` joins the real local V03 graph with S02's explicit
recipient, advance, source-zero and quiet-false semantics. Grants recheck living
recipients at execution, preserve duplicate/future advance behavior and retain
emissary and recursive Great Library/government decisions. Every resume supplies
the existing owning presentation context, without handling player turn input.
The invocation receipt precedes the V03 prefix. Denied private recipients or later
failure preserve already stored knowledge and effects; cancellation answers the
mechanic's current choice rather than rolling the grant back.

OC2CMD02 retains resolved grant children and their prepared private prompt inside
the existing native owner/task envelopes. Queued work rechecks admission, while
pending restoration reuses the resolved operands and prepared intelligence.
Accepted replies remain withdrawn and execute once, including after revocation.
The codec checks operation/child identity, phase, grants, effect order, private
input and terminal results. Other command images keep OC2CMD01.

Foundation cases cover queued/terminal and pending/accepted owner round trips,
Library/government and emissary choices, denied recipients, dead recipients,
revocation, corruption and native replay without producer Lua. Shared Lua checks
exercise coroutine and explicit-step grants, an error after effects, and combined
step/engine restoration while the government choice is pending. Hotseat tests
exercise private authentication and both pending and accepted command images.
This does not close remaining scenario operations, event hooks, graphical
qualification or the wider M5 inventory.


Final root, Desktop.Automation and Automation formatting/verification and Release
builds pass with zero warnings/errors. The core suite passes 2,430 tests with two
existing skips; all 77 native Lua tests pass. The native/WebAssembly receipts match
all 77 groups and the complete production outcome, binding 1,290/1,292 compiled
inputs. Graph/coverage checks account for 44 projects, 310 families and 2,382 shared
foundation groups. All eight identity and three coverage-validator tests pass,
as do the isolated desktop hotseat file checks. Logs and receipts use
`build/test-results/m5-scenario-technology-`. These results are specification-derived
integration evidence; browser product delivery remains deferred and M5 is still
in progress.


## Scenario task resources and graphical technology continuation

New optional-launcher scenario/task saves use OC2DSK03 around the existing
OC2DSK01/OC2DSK02 engine/task/view image and an OC2GRC01 resource set. This closes
the cold-load dependency exposed by the technology task qualification: the older
loader required the original classic directory before it could restore a saved
owner. New loads decode archived resources before consulting a classic path or
seed, obtain the existing script approval, and restore directly without F06/S01.
Resaves preserve the resource collection; native replay uses it as well. Older
unwrapped saves remain readable with classic content and upgrade when saved.
This does not supply redistributable catalogs or original-file-free startup.

`run_native_scenario_desktop.py --technology-task --scenario-scripts --record-replay`
passes all ten checks in `build/test-results/m5-technology-desktop-ready.json`.
The authored Lua task suspends its real `scenario.give-technology` operation at a
Great Library government choice, retains the paused task through corrupted and
cancelled replacement attempts, and upgrades an older checkpoint without changing
engine/task/view bytes. Legacy recapture retains identical text but may include
additional unused missing-wave lookups; new-format restorations require exact
resource bytes too. After removing all fixture package/classic/scenario directories
and the source save, a new process restores the same choice, cursor and native
state. An accepted revolution survives another load with an empty content path
and invalid seed; resuming the task applies its later treasury effect once. A
terminal reload and both source-hidden native replays pass. The retained screenshot
shows the private government choice and paused script controls without clipping.

The joint player/scenario workflow also passes all ten checks in
`build/test-results/m5-scenario-resources-joint.json`, covering independent controls,
private dialog cold restore from archived scripts, failed/cancelled replacements,
accepted and terminal reconciliation, restart/cancel and the player-replay guard.
Both graphical receipts validate 1,009 compiled inputs. These are authored
integration fixtures, not original-game compatibility observations.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,430 tests with two existing
skips; all 77 native Lua tests pass. Native/WASM receipts match all 77 groups and
the complete production outcome, binding 1,290/1,292 compiled inputs. Graph and
coverage checks account for 44 projects, 310 families and 2,382 shared groups;
all eight identity and three coverage-validator tests pass. Desktop single-player
file checks pass, including malformed resource envelopes, bounds and integrity.
Validation logs use `build/test-results/m5-scenario-resources-`. Browser product
delivery remains deferred and the wider M5 acceptance inventory remains open.


## Scenario-authored unit creation

`scenario.create-unit` accepts independently granted civilization/type operands,
zero through ten ordered JSON location pairs, veteran status and an optional home
name. It invokes the same S02 §9 action and U01/W03/V04 child graph as classic
events. The immutable native input adapter preserves all classic live event reads
in the existing adapter; no duplicate eligibility or creation algorithm is added.
World eligibility is checked when queued work executes. Sea-on-ocean occupancy,
coastal-city admission, foreign home-name stopping and barbarian creation keep
their owning contracts.

The private contact continuation runs in the actual owning presentation scope.
One invocation receipt survives denial/failure after allocation; cancellation and
revocation decline the current mechanic choice while retaining accepted effects.
The result distinguishes S02 rejection from a U01 capacity failure and returns the
allocation's original unit identity, including stale/reused slots and F02's zero
wrap. Queued and terminal creation commands survive full native owner/task saves,
hotseat restoration and recorded-command replay without producer Lua. Suspended
creation/contact iterator children remain an explicit persistence gap. The
single-player capture predicate now rejects those unsupported continuations before
advertising Save, matching the existing hotseat behavior.

Five new foundation groups exercise real owner commands, strict malformed-input
and saved-input admission, all S02 location domains, home ordering, capacity,
barbarians, stale allocation identities, zero token wrap, dead/changed terrain at
execution, cancellation, revocation, denied/private contact replies, queued and
terminal save/replay, and hotseat restoration. Shared Lua tests run both coroutine
and explicit-step creation, restore a queued step/engine pair, and preserve the
created unit after producer failure. These are specification-derived integration
cases; graphical creation qualification and mid-contact persistence remain open.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,435 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome, binding 1,293/1,295 compiled inputs. The receipt
validator now includes the new creation group in its required ordered case list.
Graph and coverage checks account for 44 projects, 310 families and 2,387 shared
groups; all eight identity and three coverage-validator tests pass. Desktop
hotseat file checks pass. Validation logs use
`build/test-results/m5-scenario-creation-`. Browser product delivery remains
deferred; the wider M5 acceptance inventory remains open.

## Creation and revelation continuation cursors

U01 creation and W03 surroundings now use explicit operation state instead of
compiler iterator stacks. Creation retains its initialized slot and original
lifetime target while the revelation child is suspended, then runs the live
creation-notice tail once. Revelation retains its cached entry inputs, adjacent
index, current neighbor operands, origin-publication flag and contact child.
After a contact finishes it performs that neighbor's live goal reads before
advancing to the next neighbor; outer observers remain last.

The successive-contact regression drives two real audiences through city-first
and unit-first paths, repeated polling, second-choice disposal and multiple
cosmetic failures. Existing live-read, Library-grant, stale identity, scenario,
movement and creation callers continue to exercise the same services. This is a
prerequisite for durable mid-contact creation: the nested V04/V05 operations
still retain iterator state, so the save boundary remains unavailable. No
accepted prefix is replayed to reconstruct a continuation.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,436 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome, binding 1,293/1,295 compiled inputs. Graph and
coverage checks account for 44 projects, 310 families and 2,388 shared groups;
all eight identity and three coverage-validator tests pass. Desktop hotseat file
checks pass. Validation logs use `build/test-results/m5-creation-cursors-`.
Browser product delivery remains deferred and M5 remains in progress.

## Contact permissions and ordered dispatcher state

S02 negotiation and NoSchism now hold explicit permission/scan state with the
actual event-dispatch child. Their checkpoint retains the permission selected
before actions, current event identity, prepared text or retained V03 grant,
late one-shot consumption and accumulated diagnostics. Restore resolves the
matching event image without rematching the current record or repeating money,
media, text preparation or research. NoSchism continues to inspect later records
live and keeps its invalidated-current-event failure.

V04 contact now owns explicit stages for scenario permission, both ordered
local audiences, common relation publication, AI exchange and ally-help/war.
Its core checkpoint supports entry, the pending scenario-permission child and
completion. Ordinary audiences, exchange and help children remain guarded until
their own continuation contracts are durable. The second audience's admission
still reads the live local civilization after the first finishes.

Seven new shared groups compare restored and uninterrupted permission outcomes,
including text/money prefixes, changed selection fields, multiple schism matches,
retained Library decisions, diagnostic prefixes, strict state validation and
ordered audience admission. This completes another prerequisite for saving
creation mid-contact; full native owner codecs, remaining child states and
graphical qualification remain open. No desktop save guard is relaxed here.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,443 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome, binding 1,294/1,296 compiled inputs. Graph and
coverage checks account for 44 projects, 310 families and 2,395 shared groups;
all eight identity and three coverage-validator tests pass. Desktop hotseat file
checks pass. Validation logs use `build/test-results/m5-contact-permissions-`.
Browser product delivery remains deferred and M5 remains in progress.


## Audience state and supported contact checkpoints

V05 audience entry, opening requests, threats, treaties and conversation now
advance through explicit stages. The core checkpoint retains audience locals,
prepared war/tribute/technology offers, presentation diagnostics and the actual
scenario-permission, emissary or research-grant child. Restoring those boundaries
does not rerun stance evaluation, admission, offer random draws or committed
research. Reply effects still read the specified live tribute, war target and
technology operands. V04 contact embeds the supported audience state for either
ordered audience and keeps the second audience's later live admission.

Seven new shared groups compare uninterrupted and restored world images, initial
and terminal states, prepared versus live operands, both nested grant return
points, government acceptance/refusal, scenario admission/veto and diagnostic
retention. Validation rejects mismatched calls, participants, stages and child
shapes. Existing contact cases now restore the first and second audience, with
the same single relation-publication tail. These are specification-derived core
continuation checks, not original-game evidence.

Technology exchange, opening treaties and conversation still require their own
checkpoint forms. Native owner codecs and graphical mid-contact saving remain
open; the active-creation save guards remain in place. M5 desktop work continues.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,450 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome, binding 1,297/1,299 compiled inputs. Graph and
coverage checks account for 44 projects, 310 families and 2,402 shared groups;
all eight identity and three coverage-validator tests pass. Desktop hotseat file
checks pass. Validation logs use `build/test-results/m5-audience-state-`.
Browser product delivery remains deferred and M5 remains in progress.


## Technology exchange and captured-choice checkpoints

V05 sales and exchanges now retain explicit stages, entry alliance, per-round
survey scores, cached benefit and prepared offers. The checkpoint embeds actual
emissary, sale, grant and captured-technology children. Sales preserve the shown
price while accepting the live wanted advance and subtracting from live gold;
embedded status failures remain visible through a pending government choice.
Repeated exchange finishes the chooser/grant and applies its flags and attitude
tail once before the next live survey. Negative modes retain their specified
repetition behavior.

V03 captured technology and informational research goals now expose validated
checkpoint states. Prepared lists, Help names/prerequisites, encyclopedia and
path decisions survive restore. Captured interactive admission and best identity/
valuation persist across Help rebuilds; live options and human/AI handling keep
their specified reads. Accepted backed custom advances are not revalidated against
the old table. Actual grants complete before result publication and AI production
reset.

Eight new shared groups cover the full chain, including both grant recipients,
government decisions, alternative benefits, sales and allied gifts, diagnostics,
invalid state and terminal restoration. The enclosing audience/contact restores
actual exchange and captured choices before the common relation-publication tail.
Opening treaties, conversation, remaining contact children, native owner codecs
and graphical mid-contact saving remain open. Active-creation save guards remain
in place; M5 desktop work continues.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,458 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome, binding 1,302/1,304 compiled inputs. Graph and
coverage checks account for 44 projects, 310 families and 2,410 shared groups;
all eight identity and three coverage-validator tests pass. Desktop hotseat file
checks pass. Validation logs use `build/test-results/m5-technology-state-`.
Browser product delivery remains deferred and M5 remains in progress.


## Opening treaty checkpoints

V05 opening negotiations now retain explicit alliance, ceasefire, concession and
peace stages. Validated snapshots preserve prepared offers, treaty/concession/
senate outcomes, actual emissary and research-grant children, diagnostics and the
ascending grovel cursor. Restore does not repeat admission, draws, payments or
grants. Cached cash stays distinct from live solidarity targets, wanted advances
and grovel treasuries; subsequent grovel advances are read live after each child.

Seven new shared groups compare uninterrupted/restored runs across the actual
children, live reply inputs, grant failures, status diagnostics, senate draw order,
invalid states and terminal restoration. Audience and contact checkpoints retain
the opening child and finish the common relation tail once. Conversation and
remaining contact children, native owner codecs and graphical mid-contact saving
remain open. Active-creation save guards remain in place; M5 work continues.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,465 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome, binding 1,305/1,307 compiled inputs. Graph and
coverage checks account for 44 projects, 310 families and 2,417 shared groups;
all eight identity and three coverage-validator tests pass. Desktop hotseat file
checks pass. Validation logs use `build/test-results/m5-opening-state-`.
Browser product delivery remains deferred and M5 remains in progress.


## Conversation and gift checkpoints

V05 gift handling now retains explicit choices and actual grant children, captured
military source/destination cities and the cached technology benefit. Prepared
labels survive restore; accepted replies still use the specified live technology,
treasury, unit and destination coordinates. A military breakthrough grant resumes
after transfer and acceptance without repeating those effects.

The conversation owner now retains explicit entry, menu/child, cleanup-count,
reset, intelligence and tutorial stages. Validated snapshots capture round/ended
locals, prepared menus, actual emissary/gift children and diagnostics. Cleanup
restoration skips the committed flag/request prefix, and post-reset intelligence
continues without repeating reset or embassy publication. Actual audience/contact
snapshots embed these supported states.

Nine new shared groups cover uninterrupted/restored state equality, live reply
operands, cached benefit and destination, private government grants, repeated menu
rounds, bounded signed cleanup, post-reset tutorial reads, failure prefixes and
invalid states. Favor/proposal and remaining AI contact child checkpoints, native
owner codecs and graphical mid-contact saving remain open. Active-creation save
guards remain in place; M5 desktop work continues.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,474 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome, binding 1,310/1,312 compiled inputs. Graph and
coverage checks account for 44 projects, 310 families and 2,426 shared groups;
all eight identity and three coverage-validator tests pass. Desktop hotseat file
checks pass. Validation logs use `build/test-results/m5-conversation-state-`.
Browser product delivery remains deferred and M5 remains in progress.


## Favor checkpoints

V05 favors now retain explicit menu iteration, target selection, prepared mercenary
offer and actual exchange and ordered grant children. Snapshots preserve selected
targets and cached prices while accepted replies retain live affordability, best
advance and the second advance after the first grant. Exchange completion performs
its request/patience tail once before another favor round. Restore does not rerun
map exchange, transfer payments, reset choices or publish war prematurely.

Seven new shared groups compare uninterrupted/restored state, both private grant
choices, exchange repetition, retained menus/options, live operands, conditional
betrayal draws, diagnostics, required failure prefixes and invalid snapshots.
Conversation checkpoints embed favors through the actual audience/contact parent.
Proposal and remaining AI contact child checkpoints, native owner codecs and
graphical mid-contact saving remain open; active-creation guards stay in place.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,481 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome, binding 1,313/1,315 compiled inputs. Graph and
coverage checks account for 44 projects, 310 families and 2,433 shared groups;
all eight identity and three coverage-validator tests pass. Desktop hotseat file
checks pass. Validation logs use `build/test-results/m5-favor-state-`.
Browser product delivery remains deferred and M5 remains in progress.


## Proposal checkpoints

V05 treaty bargaining now retains willingness reasons, paid/ended flags, prepared
technology/gold/solidarity offers and the actual research grant. Restore preserves
cached payment prices and wonder-based peace acceptance while replies retain the
specified live technology valuation and war target reads.

Demand checkpoints retain actual allied exchange or grant children after the
request, withdrawal and attitude prefix. The child mode preserves the original
request-count branch; grant completion uses live ceasefire conditions without
repeating withdrawal or resetting the request count. Proposal, conversation,
audience and contact snapshots compose both branches.

Eight new shared groups compare uninterrupted/restored runs, private grant choices,
changed live inputs, diagnostic/required failure prefixes and malformed snapshots.
Remaining AI contact children, native owner codecs and graphical mid-contact
saving stay open; active-creation guards remain in place. M5 remains in progress.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,489 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome. Graph and coverage checks account for 44 projects,
310 families and 2,441 shared groups; all eight identity and three coverage-validator
tests pass. Desktop hotseat file checks pass. Validation logs use
`build/test-results/m5-proposal-state-`. Browser product delivery remains deferred
and M5 remains in progress.


## Remaining AI contact checkpoints

A08 AI exchange now captures both selected advances, its grant cursor and actual
research child. Restore does not reselect technology, repeat random draws or
publish one-sided Tribute again. Private government and nested Library decisions
retain the original second transfer.

V05 ally-help now has explicit admission, emissary, demand and bonus stages.
Checkpoints preserve the original local recipient and prepared payment while
threat, live treasuries and refusal attitude retain their specified read points.
Admitted completion resets once; denied admission performs no reset.

V04 contact snapshots embed both children and retain the ally/enemy pair for the
later notice and war tail. Seven new shared groups exercise uninterrupted/restored
runs, actual private children, live state changes, diagnostic/required failures
and malformed snapshots. The AI contact continuation branches are now covered;
outer creation/revelation capture, native owner codecs and graphical mid-contact
saving remain open. M5 stays in progress with browser product delivery deferred.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,496 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome, binding 1,324/1,326 compiled inputs. Graph and
coverage checks account for 44 projects, 310 families and 2,448 shared groups;
all eight identity and three coverage-validator tests pass. Desktop hotseat file
checks pass. Validation logs use `build/test-results/m5-ai-contact-state-`.
Browser product delivery remains deferred and M5 remains in progress.


## Creation and revelation checkpoints

U01 creation now captures its requested type/owner, allocated lifetime identity
and actual W03 revelation child. W03 captures entry sight/domain inputs, the
current neighbor and scan direction, origin-publication state and actual contact.
Restore neither reallocates a unit nor repeats terrain/city disclosure, waking
orders or prior contacts. Later neighbors and tutorial rules retain live reads.

S02 creation snapshots bind immutable native operands or the matching classic
event identity, with the captured owner and actual U01 child. Rebound classic
events still supply live veteran/home fields after contact. Capacity refusal and
placement refusal preserve their distinct invocation states; stale and zero
allocated identities remain the original reported target.

Six new shared groups compare uninterrupted/restored runs through successive
contacts and private Library grants, changed live inputs, delayed tutorials,
failure prefixes and malformed states. Engine/event continuation codecs, native
owner files and graphical pending-creation saving remain open. M5 stays in
progress with browser product delivery deferred.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,502 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome. Graph and coverage checks account for 44 projects,
310 families and 2,454 shared groups; all eight identity and three coverage-validator
tests pass. Desktop hotseat file checks pass. Validation logs use
`build/test-results/m5-creation-state-`. Browser product delivery remains deferred
and M5 remains in progress.


## Creation checkpoints through scenario events

S02 dispatch now retains the actual creation child and resumes after CreateUnit.
The entry Consumed check and earlier media are not repeated; later enabled flags,
operands and final JustOnce stay live. Ordinary trigger and negotiation/NoSchism
checkpoints embed this boundary with their captured matching and permission state.

Six shared groups compare uninterrupted/restored execution through real contact,
including wildcard technology polling, live successor events, nested negotiation
creation, rebound event objects, cosmetic diagnostics and required-failure prefixes.
Core snapshots do not mutate the matching world or consume RNG while restoring.
Session adapters explicitly reject pending creation snapshots until prepared
contact presentation and native graph codecs are joined. Native file and graphical
save qualification remain open; M5 remains in progress with browser delivery deferred.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,508 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome. Graph and coverage checks account for 44 projects,
310 families and 2,460 shared groups; all eight identity and three coverage-validator
tests pass. Desktop hotseat file checks pass. Validation logs use
`build/test-results/m5-creation-dispatch-`.


## Native contact and creation component

OC2CON01 now stores owned contact, unit-creation and scenario-creation roots,
including their actual nested research, treaty, conversation, gift, favor,
proposal, ally-help and scenario-permission/event children. Its checked-in schema
fixes field order, nullability and variant tags; generated typed code performs no
runtime reflection. Both directions enforce structural budgets before recursive
semantic validation. Decode neither runs gameplay nor grants authority.

Four new shared groups check format bytes, corruption, limits and actual resumed
creation. Existing continuation comparisons now traverse serialized bytes through
real contacts, research choices and nested events, preserving later world/RNG
behavior and canonical encoding. This component still needs prepared private
prompts, Session command/owner authority, accepted replies and desktop save-container
integration. Those guards remain in place. M5 stays active; browser product
delivery remains deferred.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,512 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome. Graph and coverage checks account for 44 projects,
311 families and 2,464 shared groups; all eight identity and three coverage-validator
tests pass. The generated codec matches its declared schema, and desktop hotseat
file checks pass. Validation logs use `build/test-results/m5-contact-codec-`.


## Native scenario creation command checkpoints

OC2CMD03 composes the bounded contact tree with the exact prepared private prompt,
scenario authority and accepted reply. Restoring a pending creation reconnects its
actual S02/U01/W03/V04 children without reallocating, repeating revelation or
re-emitting the invocation receipt. A read-only saved-state walker checks the
recipient, choices and cancellation policy; it does not regenerate intelligence
reports. Older queued/terminal command images remain readable.

Shared owner cases cover waiting and accepted contact replies, cancellation and
revocation, audience/intelligence/gift continuation, unchanged allocation counters,
corrupt operand admission and producer-free replay. This closes the command owner
join; decision-free scheduler boundaries, round-event/trigger creation, pending
Lua-task and graphical save qualification remain separate. M5 stays active with
browser product delivery deferred.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,512 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome. Graph and coverage checks account for 44 projects,
311 families and 2,464 shared groups; all eight identity and three coverage-validator
tests pass. The contact schema check and desktop hotseat file checks pass.
Validation logs use `build/test-results/m5-creation-command-checkpoint-`.


## Turn-event creation owner checkpoints

Session event and trigger adapters now retain the exact prepared contact prompt,
including intelligence, and restore the actual creation child. OC2OWN05 adds the
bounded OC2CON01 child to native scenario turn-entry owners with an optional
player automation extension. OC2ONE02 supplies the same boundary for ordinary
classic-scenario owners. Earlier versions keep their layouts and reject creation
states; later text returns to the existing versions.

Three shared groups cover cached event/trigger presentation, native and ordinary
owner restoration, waiting/accepted replies, cancellation, optional player
bindings, corrupted components/version downgrades, single allocation, ordered
money/text tails, late Consumed publication and native replay. Decision-free
scheduler slices, hotseat turn-event owner persistence and graphical qualification
remain separate. M5 remains active; browser product delivery stays deferred.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,515 tests with two existing
skips; all 78 native Lua tests pass. Native/WASM receipts match all 78 groups and
the complete production outcome. Graph and coverage checks account for 44 projects,
311 families and 2,467 shared groups; all eight identity and three coverage-validator
tests pass. The contact schema check, desktop hotseat file checks and Python driver
compilation pass. Validation logs use `build/test-results/m5-creation-event-owner-`.


## Desktop creation-task continuation

The native scenario driver now qualifies `scenario.create-unit` through the real
desktop host. An authored two-civilization encounter pauses the Lua step at a
private first-contact choice. Corrupt and cancelled loads preserve that choice;
legacy envelope upgrade and cold restoration preserve the engine, task and view.
After package, classic content and fixture directories are removed, the host
restores the exact prompt and captured resources. Refusing the emissary completes
the existing creation; loading that completed command while Lua remains paused
does not allocate again. The resumed task verifies the unit's lifetime identity
and count, applies its later treasury effect once, and survives terminal reload.
Recorded owners replay without producer Lua or source directories.

The shared graphical route retains the technology-task regression and saves a
native checkpoint when a task fails. Qualification exposed a timing-sensitive
legacy command-codec assertion: its two captures could differ only in the sampled
clock. The test now compares both legacy decodes with the same captured image,
retaining an exact byte comparison.

This closes the first-contact refusal path for desktop creation tasks. Graphical
audience/intelligence branches, turn-event creation and hotseat turn-event owner
persistence remain separate work. M5 stays active; browser product delivery is
deferred.

Creation and technology desktop routes each pass all ten checks, including both
source-hidden replay runs; restored-choice screenshots were inspected. Final
receipts use `build/test-results/m5-creation-desktop-final-creation.json` and
`m5-creation-desktop-final-technology.json`. Root, Desktop.Automation and Automation
formatting/verification and Release builds pass with zero warnings/errors. The
core suite passes 2,515 tests with two existing skips; all 78 native Lua tests pass,
and native/WASM receipts match all 78 groups and the full production outcome.
Graph/coverage checks retain 44 projects, 311 families and 2,467 shared groups;
identity/coverage validator tests, contact-codec schema, desktop hotseat file checks
and Python compilation pass. Validation logs use `m5-creation-desktop-final-`.


## Desktop creation audience and intelligence

The creation-task driver now restores the prepared P07 intelligence report in a
fresh process without its source directories. It then saves and reloads each
nested emissary, technology-concession, peace, conversation, gift-menu and gold
choice through the real desktop controls. Prepared prompts, world/task/view bytes
and captured resources remain exact. The authored encounter accepts the demand for
Advanced Flight and the peace offer, gives 50 gold once, then ends the audience. The original created
unit survives with the same lifetime identity; the paused Lua step reconciles its
completed command, applies its later treasury effect once and survives terminal
reload. The resulting native owners replay without producer Lua.

The driver now waits for a fresh atomic save-file replacement instead of treating
a previous success message as completion of a new save. It also waits for the
restored choice buttons to be laid out before selecting one. Refusal and technology
routes are requalified with this stronger save check. These changes qualify the
tested creation-command audience; turn-event creation, hotseat event persistence
and the other M5 inventory gates remain open. Browser product delivery stays
deferred.

The audience route passes 16 desktop checks and the intelligence route passes 18;
refusal and technology regressions each pass ten. Both audience routes preserve the gift through completed-command restoration.
Terminal reload retains two human units and treasury 70 after the single 50-gold
gift and later 13-gold task effect. Restored intelligence, peace, gift and
conversation screenshots were inspected. Receipts are
`build/test-results/m5-creation-contact-audience-confirmed.json` and
`m5-creation-contact-final-{intelligence,refuse,technology}.json`; all four driver
runs exit successfully. The confirmation follows an earlier complete audience
receipt whose display wrapper subsequently returned termination status 143.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,515 tests with two existing
skips; all 78 native Lua tests pass, and native/WASM receipts match every group and
the full production outcome. Graph/coverage retain 44 projects, 311 families and
2,467 shared groups. Identity/coverage-validator tests, contact-codec schema,
desktop hotseat file checks and Python compilation pass. Validation logs use
`build/test-results/m5-creation-contact-`.


## Hybrid unit identities and turn-entry creation

Native unit event references can now bind unnamed installed classic rules through
an explicit `ruleSlots.units` compatibility mapping. The complete selected native
rule catalog and descriptor are validated; absent/ambiguous mappings, out-of-backing
slots and conflicting installed IDs reject admission. The mapping supplies an
identity, while gameplay operands and retained display names still come from the
installed classic rules. This does not enable standalone native startup. The shared
mapping regression checks reordered catalogs and names that cannot identify slots.

The desktop creation-event fixture now supplies a converted catalog and explicit
mapping from the selected classic text data. Its native turn event creates one
Settler, waits through actual first contact, changes treasury by 31 and displays
text before publishing Consumed. A paused no-op declared task exercises the
resource/task envelope; all gameplay effects come from the event. The driver
compares the creation owner (`OC2OWN05`), later text owner (`OC2OWN02`) and settled
owner (`OC2OWN01`) across saved-file restoration. An inert world decoder verifies
unit lifetime identities and event flags without advancing gameplay.

The focused route retains failed/cancelled replacement isolation, legacy upgrade,
fresh-process restoration with source directories removed, exact prepared prompts
and component bytes, and replay without producer Lua. The same event driver can
exercise refusal, nested audience/gift choices, and a prepared intelligence report.
Hotseat turn-event persistence and the other M5 inventory gates remain open.

The final refusal route passes 11 desktop checks, the audience route 17, and the
intelligence route 19. Each saves and restores the event's actual creation tree,
then its later text and settled turn owner. Refusal retains treasury 131; audience
and intelligence retain 81 after one 50-gold gift and one 31-gold event effect.
All three retain the same three occupied unit identities and publish the event's
Consumed flag only after text acknowledgment. Restored emissary, intelligence and
text screenshots were inspected. Each route passes both source-hidden replay runs.
Receipts use `build/test-results/m5-creation-turn-event-confirmed-{refuse,intelligence}.json`
and `m5-creation-turn-event-confirmed-audience-retry.json`. The audience retry follows
an interrupted isolated display run (status 143), which produced no final receipt.

Root, Desktop.Automation and Automation formatting/verification and Release builds
pass with zero warnings/errors. The core suite passes 2,516 tests with two existing
skips, all 78 native Lua tests pass, and native/WASM receipts match every group and
the full production outcome. Graph/coverage checks retain 44 projects, 311 families
and 2,468 shared groups. Identity/coverage-validator tests, contact-codec schema,
desktop hotseat file checks and Python compilation pass. Validation logs use
`build/test-results/m5-creation-turn-event-`. Browser product delivery remains deferred.

The existing creation-task and technology-task routes each pass all ten checks
with the extended driver, including both replay runs. Their receipts use
`m5-creation-turn-event-confirmed-{creation-task,technology-task}.json`.
All five final driver runs exit successfully (67 route checks in total). The
hybrid event identity binding was committed separately as `e103d35`.


## Hotseat turn-entry and round event checkpoints

`HotseatTurnEntryState` retains the admitted N04 event pass and its actual S02
child, including prepared creation intelligence and nested technology choices.
Restoration does not re-run global advancement, wonder ranges, retirement/roster
admission, prior event actions or private prompt preparation. Later event passes
still read their live operands. The selected no-humans notice, terminal exits and
presentation failure code also survive restoration. Pending retirement/outcome
report trees remain outside this capture profile.

`HotseatRoundEventState` retains the enclosing round count, civilization cursor,
saved actor, input-handled flag and failure prefix. An unused round host restores
the suspended segment without timer, view, handoff or entry callbacks, then uses
the ordinary concealed handoff before reaching human input. The five added shared
groups check each pass, actual creation/intelligence and Library grants, malformed
states, late one-shot flags, unchanged world/RNG and the real scheduler handoff.

This is the continuation layer needed by pending hotseat event saves. The native
owner still excludes active rounds: pending host commands, addressed/accepted
input, authentication and owner/file codecs must be joined before enabling that
save boundary. Graphical hotseat event qualification remains open, as do the other
M5 inventory gates. Browser product delivery remains deferred.

Validation for this boundary is recorded under
`build/test-results/m5-hotseat-entry-checkpoint-*` (validation exit 0): root,
Desktop.Automation and Automation formatting/verification and Release builds;
2521 core tests passed with two existing skips; 78 Lua tests and all 78 shared
native/browser outcomes matched. The graph check covers 44 projects, and coverage
checks cover 311 families and 2473 shared groups. Identity/coverage tool tests,
contact codec schema verification and isolated desktop hotseat file checks passed.
These checks do not qualify graphical saving of the newly retained event segment.

## Pending hotseat host events in native owner files

The continuation layer now joins the actual host command, session admission,
normal/temporary private access and owner codecs. `OC2HOT06` retains the event
command without a player actor, including any accepted response and its source.
Restoration rebuilds the scoped segment without session-start or admission work,
then withholds the frontend and event advancement until the displayed recipient
authenticates. A pending event does not restart a human timer. Later actions and
one-shot publication continue once before the ordinary handoff.

The profile supports classic scenarios, archived native packages, and explicitly
approved player/scenario authority. Earlier owner versions keep their bytes and
meaning. Four shared regression groups cover all event passes, first-entry and
later-round boundaries, actual creation contact and technology emissaries,
waiting/accepted responses, private queues, exact world/RNG and malformed files.
The isolated desktop file checks exercise actual event file write/load/authentication
and native resave after source removal. These are file-path integrations; broader
graphical hotseat event choices, other pending mechanics and the remaining M5
inventory gates are still open. Browser product delivery remains deferred.

Validation is recorded under `build/test-results/m5-hotseat-round-owner-*`:
root, Desktop.Automation and Automation formatting/verification and Release
builds passed; 2525 core tests passed with two existing skips; all 78 Lua tests
passed and the 78 native/browser outcomes matched. Graph/coverage checks report
44 projects, 311 families and 2477 shared groups. Identity/coverage tool tests
and contact codec schema verification passed. The initial runner exited 143
during the desktop build; after confirming no validation process remained, only
unfinished steps were resumed. The first desktop event-file check exposed a
fixture that authenticated before attaching its required private view. The
corrected fixture was reformatted, verified, rebuilt and passed under
`m5-hotseat-round-owner-file-confirm-*` (exit 0), including waiting and accepted
event files, source removal, authentication and native resave. Shared engine and
Lua checks did not need repeating for that desktop-only test setup correction.

## Graphical hotseat text-event checkpoints

The native hotseat driver now has `--turn-event initial` and `--turn-event
next-round` routes. They author one native S02 text/treasury/sound event over the
driver's generated HOT, retaining ordinary package, locale, briefing and private
roster setup. The later route follows the saved civilization cursor into the next
global round; it does not assume a new round starts at the selected first seat.

The route saves an actual pending prompt as OC2DHT01/OC2HOT06, rejects malformed
replacement and cancels private candidate authentication without changing the
original owner. It then removes package, custom-rule and Classic text directories,
restarts the desktop process, checks concealment after a wrong password, and
compares the restored command, player observation, engine, world and resource
bytes. The treasury effect is already committed at the prompt; its one-shot flag
must remain clear until acknowledgment. A subsequent OC2HOT04 checkpoint and two
normal handoffs must preserve the effect without another event prompt.

These are implementation regressions from authored inputs, not original-game
interchange evidence. They qualify text-event prompts without task authority;
graphical nested creation/technology decisions and joint task checkpoints remain
separate work, alongside the rest of the M5 inventory. Browser product delivery
remains deferred. This boundary changes only the Python fixture/driver and
coverage documentation; production C# and Lua sources remain unchanged.

Both isolated Linux desktop routes pass 26 checks each (52 route checks), with
receipts at `build/test-results/m5-hotseat-turn-desktop-initial-retry.json` and
`m5-hotseat-turn-desktop-next-round.json`. The pending event has treasury 31 and
Consumed `[true, false]`; acknowledgment retains that treasury and changes the
flags to `[true, true]`. Engine/world/resources match exactly after restoration;
later handoffs do not repeat the event. Pending-prompt and wrong-password
concealment screenshots were inspected. The first initial-route run exposed a
driver race that attempted another password entry before observing the completed
handoff; the corrected driver waits for the transition. That failed run is
retained under `m5-hotseat-turn-desktop-initial*` and is not acceptance evidence.

Python compilation, graph checks (44 projects), coverage checks (311 families,
2477 shared groups), all eight identity-tool tests and all three coverage-tool
tests pass. Each graphical receipt validates its compiled source identities and
unchanged driver/input/artifact hashes. Existing C# and Lua validation from the
preceding owner-file boundary remains applicable; this change does not broaden
its platform or mechanic scope.

## Hotseat host events with archived scenario tasks

The turn-event graphical routes now accept `--scenario-scripts` with the desktop
automation launcher. The first-entry route retains an enabled but unactivated
Ready task at the host prompt. The later-round route commits a task treasury
prefix, pauses the task, and then enters the host event on the next global round.
Both save the actual event and task set together as OC2DHT03/OC2HOT06/OC2HST01.

Cancelled archived-script approval and cancelled authentication preserve the
live event and exact task archive. Cold restoration removes all selected source
directories, asks to approve the archived declaration, conceals task and player
state until authentication, and compares engine/world/resources/task bytes with
the original pending checkpoint, except for OC2CMD01's sampled monotonic clock
and its derived checksums. This fixture has no deadlines; every other command
byte remains exact. The Ready task cannot activate at the pending
event. The paused task cannot resume when the event is acknowledged or the next
normal player is admitted; its treasury tail waits for explicit Resume.

The event contributes 31 gold and the task contributes separate 5- and 13-gold
effects. Completed task saves use OC2HOT05, and later reload and two normal
handoffs must retain both the completed task archive and the event's consumed
flag without another effect. This extends the graphical text-event profile;
simultaneous per-seat player tasks at a host event and nested mechanic decisions
remain separate work. Production C# and Lua-CSharp runtime sources are unchanged.

Both final task-bearing routes pass 28 checks each, and the game-only later-round
regression passes 26 (82 route checks). Receipts are
`build/test-results/m5-hotseat-event-tasks-{initial-confirmed,next-round-confirmed,game-only}.json`.
The task-bearing routes end at 49 gold with Consumed `[true, true]` and Completed
task status; the game-only route retains 31 gold. Ready/paused prompt and
wrong-password concealment screenshots were inspected. The first later-round
run compared the sampled command clock as gameplay state and failed that overly
strict comparison; its files show all other components unchanged. The final
comparison checks the original checksums, excludes only the documented clock
field and derived checksums, and retains every other byte. The failed receipt
prefix `m5-hotseat-event-tasks-next-round` remains diagnostic evidence only.

All 78 native/browser Lua groups and the complete production outcome match with
the final reporting sources, recorded under
`build/test-results/m5-hotseat-event-tasks-confirmed-lua-*` (exit 0). Python
compilation, graph/coverage checks (44 projects, 311 families, 2477 shared groups),
eight identity-tool tests and three coverage-tool tests pass. No production build
was needed; the graphical and shared Lua runners validate their current compiled
source identities and unchanged artifacts. The remaining M5 gates stay open,
and browser product delivery stays deferred.

## S03 unit and city mutation owners

`WorldObjectEditor` implements S03 §5's twelve accepted unit/city edit operations.
It separates direct editor stores from normal gameplay: movement restoration
does not reset orders or fuel; damage and city size keep their low-byte meaning;
shield stock keeps its signed-short conversion. Fortification and trade cargo
check the current type/rules, and home-city choices use live cities belonging to
the captured owner within F02’s representable home slots 0–254. Slot 200 remains
a positive identity; backing slot 255 cannot be assigned as a home. City
unrest/objective changes affect only their named flags.
Building copies can use a foreign city but retain the destination's Palace;
wonder removal clears only matching locations, without destruction effects or
changes to discovery history.

Selections retain the world lifetime, entity token and owner. Apply rejects
ownership changes, deleted/reused slots and replacement worlds before writing.
Home and copied-building references are revalidated at acceptance. The caller
still owns editor authority, cursor/stack selection, draft Apply/Cancel and
presentation refresh. No player or scenario client gains authority from this
service. Session command descriptors, desktop controls, the other S03/S04
operations and original-game exports remain open.

Five new specification-derived groups verify field conversions, unchanged
unrelated object fields, live home and rule availability, all Palace-copy
combinations, preserved wonder/history state and stale-selection rejection.
These are mutation-layer checks, not a graphical editor or interchange claim.

Final root and Desktop.Automation formatting/verification and Release builds
pass with zero warnings/errors. The full core suite passes 2,530 tests with two
existing skips. Graph/coverage checks (44 projects, 312 families, 2482 shared
groups), eight identity-tool tests and three coverage-tool tests pass. Logs use
`build/test-results/m5-object-editor-confirmed-*`; the validation exit is zero.
No Lua-CSharp runtime or task/resource behavior changed in this slice. Desktop
editor controls and authority remain unfinished; browser product work stays
deferred.


## S03 desktop object editing and host authority

Single-player desktop games now expose **Edit tile objects…**. Enabling editing
requires the first-use cheated-game confirmation and is blocked by any present
civilization password. Disabling retains cheated history. The panel selects
units/cities on the cursor tile, stages numeric, home, named commodity and
building-source choices, and applies the twelve §5 operations explicitly.
Cancel draft or Close discards unaccepted values; earlier accepted effects stay.

`IWorldEditor` is issued only through the trusted game/desktop owner. It is not
available through player, developer-command or scenario bindings. Pure inspection
returns owned values only while editing is enabled at settled human input.
Acceptance rejects busy state and changed tokens/owners, then publishes the
observation revision and clears prepared reports. UI repaint does not recalculate
city economics; normal explicit report preparation remains the consumer's job.
The panel preserves a stale draft on rejection until the user reloads it.

Edited state and CheatMode/EverCheated survive ordinary native owner round trips
without creating a privileged controller. Replay v7 records accepted/rejected
host edits, exact receipts and resulting native world digests. Its header keeps
scenario audits optional, so ordinary and native-scenario tape layouts remain
distinct. Older replay formats retain their encoding and decoding.

The new shared cases exercise busy/disabled/password/confirmation admission,
owned observations, malformed and stale inputs, report invalidation, native
restoration and replay divergence. The actual Avalonia probe uses a generated
owner, actual city founding and a U01-created fixture unit; it checks confirmation
cancellation, numeric drafts, Apply/Cancel/Close, home selection, veteran/shield/
objective edits, invalid values, stale ownership and clearing disabled editor
observations. This is authored regression evidence, not original-game evidence.
Other S03/S04 operations, multiplayer mode toggling, exports and independent
original-game interchange remain open. Browser product work stays deferred.

Final root and Desktop.Automation formatting/verification and Release builds
pass with zero warnings/errors. The unchanged final root sources pass 2,534 core
tests, with two existing skips, under `build/test-results/m5-desktop-editor-confirmed-*`.
The graphical probe's subsequent resize correction was formatted, verified and
rebuilt in its affected optional solution; all 18 control checks pass under
`build/test-results/m5-desktop-editor-resize-final-*` (validation exit zero).
The final confirmation, unit/city drafts and settled 840×640 layout were visually
inspected. The smaller layout retains its Close control within the viewport and
preserves exact world bytes through resize/repaint. An earlier small capture ran
before native configure events settled; the final probe waits for native size
and checks bounds explicitly. The first probe also needed a fresh fixture unit
after founding consumed its only settler. Those earlier receipts are diagnostic.
Graph/coverage checks pass for 44 projects, 313 families and 2486 shared groups;
eight identity-tool and three coverage-tool tests pass. No Lua-CSharp runtime or
task/resource behavior changed in this slice.

## S03 direct civilization and turn edits

`CivilizationEditor` implements accepted treasury, treaty, contact, attitude,
reputation, audience-count, research-store, knowledge-copy, gender and turn/date
mutations from §§3,6. Treasury clamps the full input; other numeric edits keep
their required byte/short conversions. Treaty edits compose V04's bilateral
cascades before storing Vendetta/Embassy only in the selected direction. Reset
contact clocks includes all 64 pairs, including dead civilizations and barbarians.
Knowledge copying retains the full local vector and recounts ordinary advances;
it leaves global history, future-tech count, research selection and grant effects
alone. Gender also updates the live tribe rule, without rewriting other
civilizations that share the tribe. Set turn narrows its input before F04 calendar
conversion, then narrows the result into the saved year.

Five specification-derived groups cover numeric boundaries, invalid/dead/barbarian
selections, 256 treaty checkbox/history combinations, unilateral and self relations,
knowledge-copy boundaries, shared-tribe gender behavior and scenario/launch/calendar
conversion. These are mutation-owner checks. Host authority, retained civilization
draft validation, desktop controls and replay joins remain open; gender's process
rule change must be included in continuation/replay audits. Research choice,
technology grants, naming and the other editor workflows remain separate work.

The user's scenario-briefing clarification was checked against S01 §3 and the
existing session/desktop adapters: SCENARIO and SCENARIOLOADED already share
STRING0=name, NUMBER0=raw paradigm, STRING1=current-turn date and STRING2=end date,
with direct formatting of 2000 for zero maximum turns. No behavior change was
needed for that clarification.

Root formatting/verification and the Release build pass with zero warnings/errors.
The core suite passes 2,539 tests with two existing skips. Graph/coverage checks
pass for 44 projects, 314 families and 2491 shared groups; eight identity-tool
and three coverage-tool tests pass. Logs use
`build/test-results/m5-civilization-editor-*`, with validation exit zero. The
initial sandboxed build could not use the MSBuild server and was stopped; it is
not a successful validation receipt. No Lua-CSharp machinery or graphical controls
changed in this slice; browser product work remains deferred.

## S03 desktop civilization and turn editing

The trusted editor port now returns owned civilization/relation observations and
accepts explicit civilization or turn drafts. Enabled mode and settled
single-player input are required. Each draft carries its inspection revision;
any intervening published change rejects it before mutation. Alive nonbarbarian
choices, numeric fields, pair targets and treaty choices are checked at acceptance.
Queries leave world/process state unchanged, and accepted edits publish a revision
and invalidate prepared reports.

The desktop **Edit world…** panel includes **Civilizations and turn** alongside
tile objects. It exposes all direct civilization mutation operations, named
civilizations, directional treaty checkboxes, research progress/cost and world
turn input. Apply commits; Cancel draft, scope/selection changes and Close discard
unaccepted values. Rejected stale drafts remain available for inspection until
Reload. The existing cheated-game confirmation and password gates still apply.

Replay v8 adds civilization inputs with receipts and exact world/process hashes.
The process digest covers mutable tribe gender rules as well as the world-side
leader flag and portrait. Version-7 object/mode journals and older layouts are
unchanged. Native owner continuation preserves both state domains without giving
player/scenario clients editor authority. The new shared regressions exercise
host admission, query purity, accepted operations, native resume and tampered
receipt/world/process/revision replay failures. The graphical probe drives real
Apply/Cancel/Close, treaty cascades/unilateral flags, gender propagation, stale
revision rejection, world turn input and small-window drafts.

Research choice, grants, naming, other S03/S04 editors, multiplayer editing and
independent original-game interchange remain open. Browser product delivery stays
deferred. These are specification-derived and implementation regression checks,
not independent original-game observations.

Root and Desktop.Automation formatting/verification and Release builds pass with
zero warnings/errors. The full core suite passes 2,542 tests with two existing
skips, and all 28 graphical editor checks pass. The final treaty draft at 1200×850
and 840×640, plus the applied turn screen, were visually inspected. Graph/coverage
checks pass for 44 projects, 315 families and 2494 shared groups; eight identity
tool tests and three coverage tool tests pass. Logs and images use
`build/test-results/m5-civilization-desktop-*`, with final validation exit zero.
The first combined runner terminated with status 143 during core tests; no child
remained active, so only the unfinished tests/checks/probe were rerun. Completed
format/build receipts still cover the final code. No Lua-CSharp task/resource
machinery changed.

## S03 name editing with retained preparation

Name editing now uses an explicit preparation action followed by three text
drafts. Choosing the operation is pure. Accepting **Edit names…** materializes
noncustom leader/plural/adjective names in that civilization, marks their shared
tribe entries custom and overwrites all fourteen tribe titles from the generic
government titles. Cancel/Close discards later text but preserves that accepted
prefix. Repeated preparation retains custom local names and refreshes titles.
Other civilizations' local fields and event strings are not rewritten.

This implements architecture's semantic custom-name flags, not native text-pool
ordinals or their zero-negation artifact. Accepted text is limited to 23 Unicode
characters per field without NUL. All three fields are validated before writes;
materializing an inherited label outside that safe local-name domain is rejected
before effects. Unsupported Unicode remains logical text, with classic export
encoding handled by the format adapter's existing admission rules.

The existing host editor revision/mode gates cover preparation and accepted names.
Native owner saves retain both the world names and mutable rules, including after
preparation without text acceptance. Replay v9 adds an optional three-string
payload to civilization inputs and retains receipt/world/process auditing. Earlier
replay layouts remain unchanged. The desktop shows the preparation/cancellation
consequence before acceptance and supports scrolling all name fields and Apply
into view on smaller windows.

Four new specification-derived groups cover inherited/custom combinations,
shared tribes, generic title replacement, repeated preparation, safe input domains,
Unicode, native prefix/accepted-state continuation and replay divergence. The
actual Avalonia probe exercises the explicit prefix, cancelled and invalid text,
Unicode acceptance and small-window scrolling. Research choice/completion/grants,
other S03/S04 workflows and independent original-game interchange remain open;
browser product work stays deferred.

Full root and Desktop.Automation formatting/verification passed. A test-fixture
compile error (attempting to assign an immutable title-list element) was corrected;
the corrected fixture was formatted and verified in both solutions. Both final
Release builds pass with zero warnings/errors, and the full core suite passes
2,546 tests with two existing skips. Graph/coverage checks pass for 44 projects,
316 families and 2498 shared groups; eight identity-tool and three coverage-tool
tests pass. Receipts use `build/test-results/m5-editor-names-*` and the final
fixture/build prefix `m5-editor-names-final-*`.

Visual review found a validation message that remained after correcting draft
text. The UI now clears it on name edits and describes accepted editor actions
accurately. That UI/probe-only correction was formatted, verified and rebuilt in
the affected optional solution; all 36 graphical checks pass under
`build/test-results/m5-editor-names-ui-final-*`, with validation exit zero. The
final 840×640 name panel was visually inspected with all three fields and Apply,
Cancel and Reload in reach after scrolling. The final Core/Session sources are
unchanged from the passing full core run. No Lua-CSharp task/resource machinery
changed.

## S03 retained technology editing

`TechnologyEditor` owns the technology editor's individual and all-knowledge
operations. Its pure options contain only enabled advances, with known and
missing-prerequisite indicators. Individual additions run actual source-zero V03
grants and then recount ordinary knowledge; removals clear local/global membership
and recount without reversing prior grant effects, research choice or provenance.

Give-all invokes all 100 advances in ascending order, including disabled and
already-known advances. It yields between grants, preserves V03's count behavior
and sets FutureTechs to one only after the final child. Take-all uses the captured
branch selected from the live FutureTech count, clears all local/global knowledge,
sets FutureTechs to zero and NumAdvances to one, and retains research/provenance
and first-discovery effects. Summary notices and city refresh run after accepted
changes; cosmetic failures are retained without replaying completed effects.

`TechnologyEditState` retains the chosen phase/cursor, any actual V03 child and
presentation failures. Restoring against separately decoded world/process/RNG
state neither reruns completed grants nor switches to removal after the Future
Technology grant changes the counter. Nested Great Library government/emissary
decisions remain actual grant children. Structural validation checks the child
owner, advance, source, call path and phase. Failed grant children retain their
committed prefix and cannot resume or checkpoint.

`TechnologyEditorOperation` supplies private recipient routing and cooperative
continuation through the existing grant interaction adapter. Authored test
commands verify that an initiating civilization cannot answer another recipient's
Library decision. This adapter issues no authority. Production trusted-host
admission, desktop technology controls, native owner checkpoint serialization and
replay inputs remain unfinished; so do the separate research choice/completion
commands and other M5 gates. Browser product work remains deferred.

Six specification-derived groups cover offered domains, individual and bulk
edits, real Barracks effects, count conversions, checkpoints before and after
Future Technology, nested Great Library decisions, malformed checkpoints,
presentation failures and private/cooperative session continuations. Native
world/process/RNG round trips create separate regression objects; they are not
independent original-game observations or original-interchange qualification.

Root formatting/verification and the final Release build pass with zero
warnings/errors. The full core suite passes 2,552 tests with two existing skips.
Graph/coverage checks pass for 44 projects, 317 families and 2504 shared groups;
eight identity-tool and three coverage-tool tests pass. Final receipts use
`build/test-results/m5-technology-editor-*`, with validation exit zero. Earlier
fixture failures requested Monarchy without enabling it in the editor's offered
list; the final fixtures explicitly enable it. No graphical or Lua-CSharp
machinery changed, so these receipts do not qualify a desktop technology panel
or browser product delivery.

## Trusted technology command integration

The trusted editor port now exposes owned technology choices and accepts explicit
revision-bound technology drafts. Admission requires settled single-player human
input, enabled editor mode, a live nonbarbarian civilization and an enabled
selected advance, including for the all-knowledge action. Busy, disabled, stale
and invalid drafts receive recorded rejections without world changes. The
accepted draft queues one command in the existing cooperative mutation lane.

The editor definition is intentionally absent from player/scenario registries;
even developer player bindings cannot submit it by name. Its result and effects
are delivered to the owning frontend, while real V03 government/emissary choices
use their addressed recipient. Execution installs the actual local gameplay
presentation context and resets its per-slice stack guard. All-knowledge summary
notices and city-report invalidation run through that context. Unexecuted edits
can be cancelled; bulk processing yields between all 100 advances and blocks
other gameplay/editor submissions until completion.

Replay v10 records the draft, assigned command ID and admission receipt. Existing
advance/reply/cancel inputs and command/RNG boundary audits retain subsequent
execution. Earlier replay versions keep their layouts. Terminal native owners
restore the editor's descriptor and effects through a dedicated resolver without
registering player authority. Pending native capture is explicitly unavailable:
serializing queued edits, bulk cursors, prepared prompts and accepted replies is
the next continuation slice, followed by desktop technology controls. Separate
research workflows and the other M5 gates remain unfinished; browser product
work stays deferred.

Four specification-derived groups cover admission and read purity, authority
separation, queued cancellation, real Library and emissary decisions, cooperative
bulk add/remove, completed native restoration, replay and version gating. These
are authored fixtures and regression comparisons, not independent original-game
observations. The existing S01 briefing specification and implementation already
match the confirmed SCENARIO/SCENARIOLOADED substitution mapping; no changes to
that mapping were necessary.

Root formatting and verification pass. The Release build reports zero warnings
and errors; the full core suite passes 2,556 tests with two existing skips.
Graph/coverage checks pass for 44 projects, 318 families and 2508 shared groups;
eight identity-tool and three coverage-tool tests pass. Final receipts are
`build/test-results/m5-technology-host-*`, with validation exit zero. Initial test
failures were incorrect fixture assumptions about preexisting knowledge and the
replay decoder's exception type; the corrected tests verify the specified
recount and existing decoder contract. No graphical or Lua-CSharp machinery
changed, so these results do not qualify a desktop technology panel or browser
product delivery.


## Retained technology editor saves

Queued edits, accepted pre-execution cancellation, cooperative bulk grants and
private technology decisions now survive native owner saves. OC2OWN06 extends
native scenario owners; OC2ONE03 extends ordinary generated/loaded owners. Both
retain the exact frontend submission cursor, request, command/effect history,
queued input, core cursor/phase, actual V03 child, prepared prompt and presentation
failures. Existing automation delivery queues and scenario authority retain their
separate identities. Older owner versions keep their layouts.

Native validation checks the editor descriptor and operands, frontend authority,
command-derived call path, grant source/cursor, private recipient, offered reply
and supported queue boundary. The active editor excludes competing round,
dialog and scenario work. Restore reconnects to the actual gameplay graph without
executing a grant, preparing a prompt or consuming a reply. It preserves the bulk
branch after Future Technology has changed the counter. The public pending-command
identity lets the desktop follow the restored operation; editor authority remains
absent from player/scenario registries.

Six specification-derived groups exercise ordinary and native-scenario saves at
queued/cancelled, waiting/accepted and cooperative boundaries; automation queues;
existing scenario authority; before/after-Future-Technology cursors; real foreign
Barracks effects; malformed native fields/version gating; and replay beginning at
each pending boundary. Exact world/process/RNG, frontend notices and command
results are compared during continued execution. A retained-adapter test proves
that a prepared intelligence window is reused without calling its presenter.
These authored/regression fixtures do not qualify original-game interchange.
Initial fixture admission failures exposed that classic F06 completion and F04
human input require separate advance commands; the corrected fixture enters both.

Desktop technology controls, separate research editor workflows and other M5
gates remain unfinished. Browser product work remains deferred. No Lua task or
resource machinery changed in this slice.

Root formatting/verification and the Release build pass with zero warnings and
errors. The full core suite passes 2,562 tests with two existing skips. Graph and
coverage checks pass for 44 projects, 319 families and 2514 shared groups; eight
identity-tool and three coverage-tool tests pass, as do syntax checks for the two
updated native-envelope inspection helpers. Final receipts use
`build/test-results/m5-technology-checkpoint-*`, with validation exit zero. No
Avalonia controls changed, so graphical technology editing remains unqualified.


## Desktop technology editing

The world editor now has a Technologies scope with owned civilization and enabled
advance choices, known/missing-prerequisite markers, individual give/remove and
bulk give/remove actions. The owned observation includes FutureTechs so the bulk
label reflects S03's counter-based branch. Selection, repaint, resizing and draft
cancellation are pure; stale revision rejection requires an explicit reload.
The next chooser default retains the last accepted advance.

Accepted actions enter the existing trusted command lane. The desktop follows
the command through SessionPanel, displays actual private V03 decisions, and
refreshes choices from its terminal receipt even after command retirement.
Closing the editor clears the draft without cancelling the admitted operation.
Native attachment follows a saved pending editor command through the same dialog
path. No player/scenario editor authority or save/replay format changed.

The graphical editor probe covers enabled/known/prerequisite labels, draft purity,
stale rejection, real Gunpowder/Barracks effects, individual removal and all-100
bulk add/remove with refreshed counts and labels. Actual Great Library government
and emissary prompts are captured and restored from native scenario owner images;
desktop replies are compared with uninterrupted worlds. Screenshots include the
small-window picker and both private decisions. These authored integration checks
do not establish original-game interchange.

Separate research-choice/completion and government editor workflows, the other
S03/S04 operations and broader M5 acceptance gates remain unfinished. Browser
product work remains deferred; no Lua task/resource machinery changed here.

Root and Desktop.Automation formatting/verification and Release builds pass with
zero warnings/errors. The core suite passes 2,562 tests with two existing skips;
the graphical editor probe passes all 63 checks. The small picker, completed bulk
edit and both private decision screenshots were inspected. Graph/coverage checks
pass for 44 projects, 319 families and 2514 shared groups; eight identity-tool and
three coverage-tool tests pass. Final receipts use
`build/test-results/m5-editor-technology-*`. The initial desktop build caught
missing command-ID namespace imports; the corrected desktop build and subsequent
checks pass. The restoration probe explicitly uses the normal desktop attachment
step before observing its saved prompt.


## Retained research selection

S03's research-choice edit calls V03's forced selector, including its real Help
and research-goal operations. `ResearchSelectionState` now retains the initial,
offered-choice, encyclopedia, nested goal and terminal boundaries. It stores the
single recommendation and invocation identity; restoration against matching
world/process/RNG does not reroll, rebuild an offered list or replay earlier
presentation. Accepted old choices retain V03's store-without-revalidation rule.
Faulted, disposed and advancing operations cannot capture or resume recursively.

`ResearchSelectionOperation` privately routes forced choices to the editor's
participant, including when editing an AI civilization. The chooser identifies
that civilization and offers explicit None; cancelling a nested goal browser
returns to the chooser without clearing research. Its checkpoint retains prepared
reference text, validates child/prompt shape and recipient, and preserves terminal
idempotence. This adapter grants no editor authority by itself.

Five specification-derived groups exercise initial/pending/terminal restoration,
each nested Help/goal/path stage, unchanged RNG, changed live rules and accepted
old choices, malformed state, callback reentrancy and failure prefixes. Session
cases reject foreign and stale replies, preserve beakers/knowledge when selecting
None and retain prepared pages across changed rule names. The continuation worlds
and process state are independently decoded before comparison. These fixtures
are regression evidence, not independent original-game observations.

Trusted editor admission, native owner envelope serialization, replay and desktop
research-choice controls remain to be integrated. Research completion and force
government also remain separate operations; broader M5 gates are still open.
Browser product work remains deferred. No Lua task/resource or graphical host
machinery changed in this slice.

Root formatting and verification pass. The Release build reports zero warnings
and errors; the full core suite passes 2,567 tests with two existing skips.
Graph/coverage checks pass for 44 projects, 320 families and 2519 shared groups;
eight identity-tool and three coverage-tool tests pass. Final receipts are
`build/test-results/m5-research-selection-*`, with validation exit zero. No
Avalonia controls changed, so this boundary does not qualify a desktop research
chooser or native owner save workflow for research selection.


## Trusted research-choice admission

`IWorldEditor.SubmitResearchChoice` now admits a revision-bound alive civilization
at settled single-player input. Mode, lease identity, busy state and revision are
checked before queuing. Research-choice commands remain absent from player,
developer-player and scenario registries. Queued cancellation changes no world
state and consumes no recommendation RNG.

The actual owning gameplay graph runs V03 forced selection with its existing
research presentation services. AI civilization choices route to the initiating
frontend, with the selected civilization named in the prompt. Help and goal
navigation retain the recommendation; explicit None or an offered advance
changes research without granting knowledge or changing accumulated beakers.

Full-session replay v11 adds tag 13 for the draft and admission receipt, including
rejections; execution and private replies use the existing journal. Terminal
native owner restoration resolves this private command explicitly without
exposing it as a client capability. Tests cover ordinary and scenario terminal
saves, exact world/process/RNG replay, version gating and unchanged older layouts.
These authored tests do not establish original-game interoperability.

Pending research-choice native checkpoints and desktop controls remain open;
research completion, force government and the wider M5 gates also remain.
Browser product delivery stays deferred. No Lua task/resource machinery or
Avalonia controls changed in this boundary.

Root formatting and verification pass. The Release build reports zero warnings
and errors; all 2,571 tests pass with two existing skips. Graph/coverage checks
pass for 44 projects, 321 families and 2523 shared groups; eight identity-tool and
three coverage-tool tests pass. Final receipts use
`build/test-results/m5-research-host-*`, with validation exit zero. These checks
qualify the trusted host and replay boundary, not graphical research controls or
pending native research-choice restoration.


## Pending research-choice native owners

OC2ONE04 and OC2OWN07 now retain the trusted forced-research edit in ordinary and
native-scenario owners. Queued Begin/Cancel, the chooser, nested goal lists,
captured Help operands, encyclopedia/path pages and accepted replies keep their
actual V03 state. Prepared text and the recommendation survive restoration without
rerunning presentation or consuming RNG. Exact frontend submission cursors and
separately authorized automation deliveries remain intact, including rejected
submissions and accepted prompt withdrawals. Existing scenario authority can
coexist with the edit but cannot issue it.

The codecs cross-check the private descriptor, selected civilization, forced
selector, invocation identity, frontend recipient, offered choices and reply
authority. The new extensions leave older layouts unchanged. PendingPlayerCommand
allows a restored frontend to follow the edit; native-scenario replay can begin
at queued, waiting or accepted boundaries.

Five authored test groups cover ordinary/scenario and human/AI choices, all
nested navigation states, changed live rules after Help/page preparation, nested
cancellation and explicit None, automation queues, exact world/process/RNG and
malformed-save/version rejection. They compare uninterrupted execution with
independently decoded native owners and replay. These are regression fixtures,
not independent original-game interoperability evidence.

Graphical research-choice controls, research completion, force government and
the wider M5 acceptance inventory remain open. Browser product delivery stays
deferred. No Lua task/resource machinery or Avalonia controls changed here.

Root formatting/verification and the Release build pass with zero warnings or
errors. The full core suite passes 2,576 tests with two existing skips.
Graph/coverage checks pass for 44 projects, 322 families and 2528 shared groups;
eight identity-tool and three coverage-tool tests pass, as do Python syntax checks
for both envelope inspection helpers. Final receipts use
`build/test-results/m5-research-native-*`, with validation exit zero. The initial
run found that the shared submission-cursor validator needed to recognize the
new pending command; the corrected full run passes. No graphical host changed,
so this boundary does not qualify desktop research-choice controls.


## Desktop research-choice editor

The Technologies and research scope now shows the selected civilization's
current research and progress and offers an explicit Choose research action.
Selecting a civilization remains a pure draft. Admission uses its captured
revision and the trusted host port; stale drafts remain visible with a reload
message. Pending commands disable conflicting actions and use the existing
private dialog path for actual V03 choices, Help, research goals and explicit
None. Terminal receipts refresh the displayed research even after normal command
retirement. Closing the editor clears its draft while preserving the admitted
choice.

The graphical probe covers human and AI civilizations in ordinary and native
scenario owners, stale rejection, nested goal/Help/reference/path navigation,
cancellation back to the chooser and explicit None. Ordinary and scenario saves
restore at the chooser and captured unit Help through normal desktop attachment.
Identical desktop replies are compared for world/process/RNG, retained beakers
and unchanged knowledge. Screenshots capture both decision types. These authored
integration checks do not establish independent original-game compatibility.

Research completion, force government, remaining S03/S04 editors and the broader
M5 acceptance inventory remain unfinished. Browser product work is deferred;
no Lua task/resource machinery changed in this boundary.

Root and Desktop.Automation formatting/verification and Release builds pass with
zero warnings or errors. The core suite passes 2,576 tests with two existing
skips; all 89 graphical editor checks pass. The named AI chooser, nested Help and
small-window technology/research panel screenshots were inspected. Graph/coverage
checks pass for 44 projects, 323 families and 2528 shared groups; eight identity-tool
and three coverage-tool tests pass. Receipts use
`build/test-results/m5-editor-research-*`, with final validation exit zero. One
validation process was terminated while starting desktop formatting; the unfinished
steps were rerun successfully. Screenshot review prompted an explicitly named AI
fixture; its final desktop format/verify/build and graphical rerun also pass.


## Retained normal research completion

S03's Advance technology operation requires V03's normal completion, including
ordinary initial/next research selection, real grant effects and final government
prompts. `ResearchFlow.Completion` now exposes an owned `ResearchCompletionState`
for initial, selectable, grant, government and terminal boundaries. The completed
identity stays captured across later research changes. Its actual selection,
recursive Great Library/emissary grant and government children restore against
matching world/process/RNG; completed notices and grant effects are not repeated.
Presentation failure messages survive completed child restoration. The parent
rejects capture and recursive resume while advancing, and cannot resume after a
fault or disposal.

Four authored groups exercise every initial/next goal, Help, reference and path
boundary; changed rules after an offered decision; actual Great Library and
emissary children; progress-preservation mode; Future Technology rollover;
terminal idempotence; malformed state; and failure after committed effects.
Continuation worlds and both RNG streams are independently decoded. These are
specification-derived regression fixtures, not independent original-game evidence.

Trusted completion admission, prepared private session prompts, native owner
save/replay integration and desktop completion controls remain to be joined.
Force government and the broader M5 inventory also remain open. Browser delivery
stays deferred. No Lua task/resource or Avalonia machinery changed here.

Root formatting/verification and the Release build pass with zero warnings or
errors. The full core suite passes 2,580 tests with two existing skips.
Graph/coverage checks pass for 44 projects, 324 families and 2532 shared groups;
eight identity-tool and three coverage-tool tests pass. Final receipts use
`build/test-results/m5-research-completion-*`, with validation exit zero. The
combined validation process was terminated after building, so remaining checks
ran separately. The first test run exposed a fixture embassy that selected the
announcement branch instead of the intended emissary; the corrected fixture and
full rerun pass. No graphical host changed in this core checkpoint boundary.

## Retained private research-completion dialogs

`ResearchCompletionOperation` now adapts S03's source-zero completion to the
initiating editor participant. Its checkpoint retains the actual prepared prompt
alongside the core completion and recipient. Ordinary initial/next research choice,
goal/Help/reference/path pages, nested Great Library/government and emissary
choices, and the final government prompt resume without rebuilding an existing
page or repeating committed effects. Ordinary selection has no explicit None;
nested cancellation retains its owning operation's semantics. Terminal output
returns the completed advance and records its effect once, including when a
retained child presentation failure makes the command fail.

Five authored groups independently restore world/process and both RNG streams,
exercise changed live definitions, reject foreign/stale or unoffered replies,
and cover queued cancellation, declined government changes, malformed prompt
state, reentrancy, disposal and failure after a committed grant. Intelligence-page
restoration uses an explicit direct-core branch fixture; it does not establish
that ordinary grant admission offers that option. Shared prompt validation also
continues to cover the existing forced research-choice adapter.

Trusted host admission, native owner save/replay and desktop completion controls
remain separate joins. Force government and the broader M5 inventory remain
open; browser product delivery stays deferred. No Lua task/resource or Avalonia
code changed in this session adapter slice.

Root formatting and verification pass; the Release build has zero warnings or
errors. The full core suite passes 2,585 tests with two existing skips. Graph and
coverage checks pass for 44 projects, 325 families and 2537 shared groups; eight
identity-tool and three coverage-tool tests pass. Receipts use
`build/test-results/m5-completion-session-*`, with final validation exit zero.
The preliminary build caught a missing test namespace import, corrected before
the successful formatting/build/test sequence.

## Trusted normal research completion and replay

`IWorldEditor.SubmitResearchCompletion` now admits S03's Advance technology
operation for an alive nonbarbarian civilization at settled single-player input.
The owner checks editor mode, revision and frontend authority before queuing it,
then rechecks civilization availability and editor mode before execution.
Player/developer/scenario command registries expose no completion capability.
The real owner V03/C06 graph executes source-zero completion: absent research
selects ordinarily, grants retain actual Library/emissary decisions, and local
completion offers next research before the completed advance's government prompt.
The fixed private recipient is the initiating editor participant, including when
the selected civilization is AI. Queued cancellation executes no gameplay.

Replay version 12 records completion admission as tag 14, retaining raw rejected
values, the assigned command ID, status and code. Existing journal inputs audit
all advances, private replies and cancellations; altered receipts or revisions
diverge. Mixed earlier civilization edits retain the version-nine optional name
field. Terminal ordinary/scenario native owner restoration resolves the private
command definition and retains its results/effects without registering a client
capability.

Six authored groups cover admission, revalidation, human initial/next research
and Help/goal navigation, accepted/declined government, actual Library/emissary
grants, turn-zero automatic recommendation, Future Technology rollover, terminal native
restoration and full native-scenario replay. These are repository-contract
regression fixtures, not independent original-game observations. Pending native
completion envelopes, replay starting while completion is pending and desktop
completion controls remain open, along with force government and the wider M5
inventory. Browser product delivery stays deferred; no Lua task/resource or
Avalonia machinery changed here.

Execution-time revalidation also exposed an existing lifecycle mismatch in forced
research choice and technology editing: after admission, an operation must fail
with its specific reason rather than return the admission-only Rejected status.
All three continuations now return Failed with `editor_disabled` or
`edit_unavailable` when those live prerequisites change before execution. The
shared real-owner regression checks each path and verifies no gameplay/RNG change.

Root formatting/verification and the Release build pass with zero warnings or
errors. The full core suite passes 2,591 tests with two existing skips.
Graph/coverage checks pass for 44 projects, 326 families and 2543 shared groups;
eight identity-tool and three coverage-tool tests pass. Final receipts use
`build/test-results/m5-completion-host-*`, with validation exit zero. The first
suite run exposed the execution-status mismatch and a fixture expecting turn-zero
advance-count increment; V03 §10 explicitly skips that increment. Both are
corrected, with a successful full rerun. The replay review also added a mixed
version-12/civilization-edit fixture to retain the optional name-field encoding.

## Pending normal research completion in native owners

OC2ONE05 and OC2OWN08 now retain the trusted research-completion command before
execution, while waiting for a private decision, or after a reply/cancellation
has been accepted. The payload carries the captured completed advance, actual
ordinary initial/next selector and goal children, recursive grant or final
government child, presentation failures, fixed recipient and prepared prompt.
Selection uses the existing frozen research-choice encoding; grants/government
reuse their declared native encodings. Earlier native versions keep their layouts.

Owner capture/restoration retains the exact frontend cursor, command/effect
history, automation delivery queues and accepted input authority. Existing
scenario authority survives alongside the pending editor operation. Decoder
validation cross-checks request, source-zero call, phase/children, prepared
choices and recipient; older-version reinterpretation and malformed records
reject. Restoration binds the real owner graph without consuming an input,
repeating grants/notices, rerolling recommendation or rebuilding prepared pages.
Native-scenario replay can begin from these pending commands and audit their
remaining execution.

Six authored groups exercise ordinary/scenario queued cancellation, waiting and
accepted replies at every initial/next goal/Help/reference/path boundary, final
government, actual Library/emissary grants, nested cancellation, changed rules
and lost wonder ownership, corrupted payloads and replay from pending boundaries.
Independent world/process/RNG restoration and exact results/notices are compared.
These are contract-derived regression fixtures; desktop completion controls and
the wider M5 inventory remain open. Browser product delivery remains deferred.
No Lua task/resource or Avalonia machinery changed in this native-owner slice.

Root formatting/verification and the Release build pass with zero warnings or
errors. The full core suite passes 2,597 tests with two existing skips.
Graph/coverage checks pass for 44 projects, 327 families and 2549 shared groups;
eight identity-tool and three coverage-tool tests pass. Final receipts use
`build/test-results/m5-completion-native-*`, with validation exit zero. The first
suite run exposed an exhaustive navigation fixture using an ordinary research
option hidden by V03's higher-difficulty filter. The route now explicitly uses
Chieftain, while a separate Prince fixture verifies the retained filter and an
already offered identity after its live rule is disabled. The full rerun passes;
no gameplay filtering change was needed.

## Desktop normal research completion

The technology panel now offers **Complete current research** alongside explicit
research selection. It submits the existing trusted source-zero completion command
and follows its real initial/next selector, grant and government children. Stale
drafts retain their revision and reject without effects; pending commands disable
conflicting edits. Closing clears only the draft. Distinct progress and terminal
feedback identifies completion, and terminal receipts refresh known advances,
research and cleared beakers even after command retirement.

The graphical probe uses actual ordinary and scenario owners with current or absent
research. It checks pure selection, small-window button access, stale drafts,
noncancellable ordinary choices without None, goal/Help/reference/path navigation,
final government, and actual AI Great Library/emissary completion children. Native
saves restore through normal desktop attachment at initial/next choice, nested
Help, final government and grant decisions. Replies run through actual controls;
world/process and both RNG streams match uninterrupted execution. These are
repository-contract integration fixtures, not original-game observations. Force
government, wider S03/S04 and the full M5 acceptance inventory remain open;
browser delivery remains deferred.

Root and Desktop.Automation formatting/verification and Release builds pass with
zero warnings/errors. The core suite passes 2,597 tests with two existing skips;
all 187 desktop editor checks pass. Graph/coverage checks account for 44 projects,
328 families and 2549 shared groups; eight identity-tool and three coverage-tool
tests pass. The graphical receipt verifies 1428 compiled inputs across 14
assemblies. Screenshot review covers the small editor, initial/next choices,
nested Help, government/emissary prompts and refreshed completion result. An
initial capture omitted pending layout work; the probe now drains Avalonia's
layout/render jobs before capture, and the final build/probe rerun passes.
Receipts use `build/test-results/m5-completion-desktop-*`, with validation exit
zero. No Lua task/resource machinery changed in this boundary.

## Retained force-government selection and rate decisions

V02's government selector and its actual tax-rate child now capture unstarted
and waiting decision boundaries. State retains offered government identities and
names, the selected government, prepared rate report, submenu, normalized live
baseline, preferred/selected draft values, imported holds and limit warning.
The parent explicitly restores shared hold preferences before binding a child;
restoration itself performs no setter, preview or preference-output work.

S03 unrestricted selection continues to offer all seven identities only to human
civilizations; the specification explicitly makes AI selection a no-op. Queued
cancellation now stops before preparing a selector. Cancelling the rate child
keeps the accepted government, normalization and preview effects and completes
the normal announcement/tutorial tail. Terminal outcomes are idempotent; capture
and recursive resume reject during callbacks, after faults or after disposal.
Rate decisions also ignore unoffered direct continuation inputs without changing
the saved menu or draft. Common prepared-choice validation is shared with research.

Five authored groups compare independent world/process and both RNG streams at
initial government choice and every rate/hold submenu. They include restricted
choices after knowledge changes, prepared text after rule changes, retained city
preview fields, cancellation/timeout, changed live rates, preference-write failure,
legacy and explicit rate routing, tutorial ordering and malformed snapshots.
Draft coverage includes every normalized tax/science pair for each government cap,
all imported hold combinations, negative prepared luxury and later adjustments.
Trusted force-government admission, pending owner formats, replay and desktop
controls remain open, alongside the full M5 inventory. Browser delivery is deferred.

Root formatting and verification pass; the Release build has zero warnings/errors.
The final core suite passes 2,602 tests with two existing skips. Graph/coverage
checks account for 44 projects, 329 families and 2554 shared groups; eight identity-
tool and three coverage-tool tests pass. Receipts use
`build/test-results/m5-government-checkpoint-*`, with validation exit zero.
The initial run exposed two fixture mistakes: a stale-rate test wrote the already
stored zero, and an adjustment expected science to move despite its hold. The
fixtures now make a real stale write and lower tax while retaining held science.
The final run also covers restoration in the luxury-adjustment submenu. No desktop
control or Lua task/resource machinery changed in this continuation boundary.

## Trusted force-government editing and replay

The trusted editor port now admits revision-bound government selection for an
alive nonbarbarian civilization at settled single-player input. The private
command remains absent from player/developer/scenario registries. It rechecks
editor mode and the target before execution, runs V02's unrestricted selector
through the actual owner context, and uses the same preference writer and hold
preferences as ordinary rate editing. AI targets complete without a selection or
world effects. Human targets receive all seven government identities even without
prerequisites or with the scenario government lock set, as S03 requires.

Actual city recalculation/Fanatics conversion precedes the rate child; cancelling
that child retains the accepted government and proceeds through announcement and
tutorial effects. Early-turn preference-output failure retains rates/process
preferences and reports failure. Replay v13 adds admission tag 15 and follows
ordinary private decisions and execution audits; terminal ordinary/scenario native
owners resolve the private descriptor explicitly. Capture hooks retain the real
selector for the next pending-owner integration.

Six authored groups exercise admission and revalidation, all governments, actual
rate/hold submenus, shared player/editor holds, cancellation, AI no-op, preference
failure, terminal native restoration and full native-scenario replay. Replay
failure tests supply the same failed preference-output service explicitly; this
does not claim a new external-I/O recording adapter. Corrupted admission IDs,
status, code and revision diverge; earlier-version reinterpretation rejects.
Mixed version-13 tapes preserve earlier optional civilization-name fields.

Pending native government envelopes, durable hold preferences across native load,
replay beginning inside selection and the desktop control remain open. The broader
M5 inventory and deferred browser delivery remain unchanged. No Lua machinery or
desktop controls change in this host boundary.

Root formatting and verification pass; the Release build has zero warnings/errors.
The final core suite passes 2,608 tests with two existing skips. Graph/coverage
checks cover 44 projects, 330 families and 2560 shared groups; eight identity-tool
and three coverage-tool tests pass. Receipts use
`build/test-results/m5-government-host-*`, with validation exit zero. An earlier
combined runner stopped after its successful build; the final build and test
runs completed separately. The first test run found a fixture startup mistake:
loaded owners needed to finish initialization and reach human input before editor
admission. The corrected fixture passes all six focused groups and the full suite.


## Native force-government decisions and shared rate holds

OC2ONE06 and OC2OWN09 now preserve queued, waiting and accepted force-government
inputs through the actual selector and rate child. Prepared names, reports,
submenus, drafts, shared hold flags, pending replies, committed effects and
frontend/automation delivery state survive restoration against independent
world/process and both RNG streams. Native-scenario replay can begin inside the
government choice, rate menu or any adjustment/hold submenu. Existing scenario
authority remains explicit, and the editor descriptor remains unavailable to
player or scenario command submission.

Shared rate holds are owner state even after a government command finishes or an
ordinary rate dialog is cancelled. The new version is selected whenever holds
are nonzero or a government selector is pending. It retains older pending
technology/research or round/dialog layouts behind explicit flags; owners without
either new requirement keep their earlier format. Restoration binds shared holds
before constructing the child, without replaying setter, normalization, preview,
preference-output, tutorial or announcement effects.

Six authored groups exercise queued and cancelled admissions with optional
player automation and existing scenario authority; waiting/accepted replies at
all government/rate/hold boundaries; prepared names after live definition changes;
exact cursors after rejected submissions; cancellation and actual preference-write
failure; durable holds at settled input and alongside pending research/technology
commands; and replay from pending boundaries. Corruption checks reject older
version reinterpretation, foreign/invalid child identities, restricted selectors,
inconsistent holds, missing children and invalid rate draft/menu/baseline state.
The native delivery validator now admits implicitly addressed ordinary rate
prompts while still requiring the actual interaction's participant and observer
to match the owner. The broader M5 gates, desktop force-government control,
hotseat hold persistence and browser delivery remain open or deferred as recorded.

Root formatting and verification pass; the Release build has zero warnings/errors.
The final core suite passes 2,614 tests with two existing skips. Graph/coverage
checks cover 44 projects, 331 families and 2566 shared groups; eight identity-tool
and three coverage-tool tests pass. Receipts use
`build/test-results/m5-government-native-*`, with validation exit zero. Initial
focused runs exposed the implicit-recipient delivery validation issue above and
two fixture errors: draining updates before capture, and expecting preference
output under Republic rather than an early government. The corrected six groups
and full suite pass. No desktop control or Lua task/resource machinery changed.


## Desktop force-government editing

The civilization editor now displays the selected civilization's current
government and human/AI status, and offers **Force government…**. Human selections
use the actual unrestricted V02 chooser and rate child, including all seven
government identities regardless of prerequisites or the scenario lock. The
world-date draft has no government action. AI selections visibly explain their
specified no-op. The trusted host still validates revision, owner and editor mode.

Accepted commands use the same private desktop dialog and command-following
path as ordinary gameplay. The editor disables competing actions while the choice
is live. Closing it discards its draft while the live government/rate decision
continues. Terminal receipts refresh the government label and distinguish applied
selection, cancelled chooser, unchanged AI government and retained effects when
preference output fails. Cancelling the rate child retains the accepted government.

The graphical probe exercises ordinary and scenario owners at the government
chooser and each hold/tax/science/luxury submenu. Native attachment reopens the
same prompt/identity without repeating setters, city previews or RNG draws;
actual desktop replies match uninterrupted world/process and both RNG streams.
It also checks pure drafts, small-window access, stale rejection, all offered
identities, Fanatics conversion, tutorial, chooser/rate cancellation, immediate
Anarchy, Democracy and preference failure. These are authored graphical regression
fixtures; other S03/S04 editors, hotseat hold persistence, original-game interchange
and wider M5 gates remain separate. Browser delivery stays deferred.

Root and Desktop.Automation formatting/verification and Release builds pass with
zero warnings/errors. The core suite passes 2,614 tests with two existing skips.
Graph/coverage checks account for 44 projects, 332 families and 2566 shared groups;
eight identity-tool and three coverage-tool tests pass. The graphical editor probe
passes 307 checks, and its final identity receipt matches 1439 compiled inputs
across 14 assemblies. Small-window drafts, rate menus, applied government and
failure feedback captures were visually reviewed. The final probe includes the
plain-language preference-failure message. Receipts use
`build/test-results/m5-government-desktop-*`, with validation exit zero. No Lua
task/resource machinery changed in this boundary.

## Native hotseat rate holds

Native hotseat saves now retain the shared V02 tax/science/luxury holds, including
changes made in a cancelled rate dialog. OC2HOT07 stores their signed values with
explicit content, authority and pending-event flags; zero holds continue to use
existing versions. Restoration installs them before command continuations and
private authentication. This closes the settled-owner persistence gap left by
the government editor work; pending ordinary rate dialogs remain separate work.

Authored regression fixtures compare actual rate balancing after independent
restore, with generated and native scenario owners, optional player automation,
two normal handoffs, enabled scenario authority and waiting/accepted host events.
They also check full-width signed multiple holds, clearing back to an older
profile, malformed flags, empty profiles, truncation, trailing bytes and earlier
version reinterpretation. These are implementation tests, not original-game
interchange evidence. No desktop UI or Lua task/resource machinery changed;
browser delivery remains deferred.

Root formatting and verification pass, and the Release build has zero warnings
or errors. The full core suite passes 2,618 tests with two existing platform
skips, including all four new hold groups. Graph/coverage checks cover 44 projects,
332 families and 2570 shared groups; eight identity-tool and three coverage-tool
tests pass. Receipts use `build/test-results/m5-hotseat-rate-holds-*`. The initial
focused run found one fixture error (scenario task activation after a rate command
rather than at authenticated human input); activation now precedes that command,
and the final full suite passes. No optional desktop project changed.

## Native hotseat rate-dialog continuation

OC2HOT08 now retains ordinary rate editing while queued, waiting in any submenu,
or holding an accepted reply/cancellation. The owner restores the actual scoped
player action, its prepared draft/report/choices, shared holds, live-rate baseline,
private command/delivery state and input-completion tail. It does not repeat
preparation or pump work before saved-player authentication. The normal live-rate
check still rejects a changed government/tax/science baseline on the next reply.

Both frontend and approved automation commands are supported for generated,
native-scenario and enabled-scenario owners. Scenario command capture now admits
this separate owner continuation while still excluding it from the public
scenario-only capture API. The native format shares the frozen government-child
rate encoding; old layouts are unchanged. Other pending mechanics, ordinary
single-player rate-owner persistence and hotseat replay remain separate work.

Desktop envelopes and scenario task archives distinguish a pending frontend
command from a pending automation command. Frontend rates require no invented
player task archive; existing automation authorization/history checks remain.
The file probe loads waiting and accepted choices from each submenu, preserves
concealment until authentication, resaves natively, opens the retained controls
and cancels through the actual dialog. Shared Lua task tests join a frontend rate
choice with paused scenario steps and no player task archive. Browser execution
here validates the shared automation machinery required by repository workflow;
browser product delivery remains deferred.

Root, Desktop.Automation and Automation formatting/verification pass. Release
builds have zero warnings/errors. The core suite passes 2,622 tests with two
existing platform skips; all 79 native automation tests pass. Source-bound Lua
reports pass all 79 groups on native and Chromium and their production outcomes
match. Browser validation used the existing local Node/Playwright/Chromium tools.
The graphical hotseat file probe passes all existing checks and ten new waiting/
accepted rate-file cases; restored main/science-menu captures were visually
reviewed. Its identity receipt matches 1490 compiled inputs across 17 assemblies.
Graph/coverage checks cover 44 projects, 332 families and 2574 shared groups;
eight identity-tool and three coverage-tool tests pass.

Receipts use `build/test-results/m5-hotseat-rate-dialog-*`, with final validation
exit zero. Earlier focused runs exposed the missing owner-aware scenario capture
join, a settled-only comparison helper used on a pending dialog, and an invalid
expectation that scenario clocks would not rebase. The corrected checks compare
owned world/process/RNG, prompt and command state at the supported boundary.
The new Lua fixture now reaches a valid named step checkpoint before pausing;
its corrected focused and full native/browser runs pass. Other M5 gates remain
open; this is authored regression evidence, not original-game interchange proof.


## Native single-player rate-dialog continuation

OC2ONE07 and OC2OWN10 now retain ordinary rate editing at queued startup/cancel,
any waiting rate/hold submenu, or accepted reply/cancellation. Both frontend and
explicitly retained player-automation ownership are supported. The common rate
encoding preserves the draft, prepared report/choices, shared holds and live
baseline; the owner retains exact cursors, private deliveries and committed
prefixes. Restoration rebuilds the actual scoped player action after installing
holds, without repeating preparation or consuming input. The next reply still
checks for changed live government/tax/science. Older format layouts are unchanged.

Authored core fixtures compare independently restored world/process and both RNG
streams across all choices, cancellation and subsequent actions. Native-scenario
replay begins at queued, waiting and accepted boundaries. A pending end-game
reason continues through the real action tail exactly once; persistence while
that separate outcome is active remains outside the rate profile. Malformed
prepared prompts, older-version reinterpretation and truncated/trailing images
reject. This does not establish original-game compatibility.

The desktop single-player file probe writes and reloads ten waiting/accepted
submenu cases without source directories, resaves unchanged engine state, follows
the restored prompt and cancels through its actual control. Shared Lua task tests
restore paused automation-owned rate commands and finish without duplicate
submission. Browser execution is the required shared automation maintenance
check; browser product delivery remains deferred. Other pending mechanics and
the wider M5 acceptance inventory remain open.


Root, Desktop.Automation and Automation formatting/verification pass. All three
Release builds have zero warnings or errors. The core suite passes 2,628 tests
with two existing platform skips; all 80 native automation tests pass. Source-bound
Lua reports pass 80 groups on native and Chromium with matching production
outcomes (1394 native inputs/22 artifacts and 1396 browser inputs/3838 artifacts).
The desktop file probe passes its existing checks and all ten new rate cases;
main/science-menu screenshots were visually reviewed. Its identity receipt
matches 1491 compiled inputs across 17 assemblies. Graph/coverage checks cover
44 projects, 333 families and 2580 shared groups; eight identity-tool and three
coverage-tool tests pass.

Receipts use `build/test-results/m5-single-rate-*`, with final validation exit
zero. An initial automation-test build needed an explicit player-identity list to
select the intended save overload. The initial graphical probe omitted the real
host's attachment call; the corrected probe invokes that lifecycle before checking
the retained dialog. The affected formatting, builds and checks pass after these
fixture fixes. The broader M5 goal remains in progress.


## Desktop scenario parameter editor

S03 §7 numeric/calendar parameters, scenario name, objective civilization,
victory thresholds, special rules and direct map ownership/reveal/cover actions
now have a trusted host port and desktop Apply/Cancel scope. Inspections are
owned and read-only; entering or reloading explicitly prepares the current year.
Numeric acceptance preserves signed 16-bit storage without extra clamps, and
victory thresholds retain entered order. Objective totals use the configured
scorer. Map publication preserves fertility and the specified remembered data;
it does not synthesize contact or region recalculation.

Replay v14 retains requests, admission receipts and exact resulting world hashes,
including stale/rejected drafts and mixed older editor inputs. Existing native
owner formats retain the edited state. Authored classic export tests verify the
live parameter block and codec round trip, not original-game interoperability.
Scenario-mode/folder creation, scenario export dialogs, event editing, remaining
S03/S04 operations and independent interchange acceptance remain open.

Root and App formatting/verification pass, and both Release builds have zero
warnings or errors. The full core suite passes 2,634 tests with two existing
platform skips. All 309 desktop editor checks pass, including both new scenario
parameter cases; ordinary/scenario screenshots were visually reviewed. Its
identity receipt matches 1450 compiled inputs across 14 assemblies. Repository
checks cover 44 projects, 334 families and 2586 shared groups; eight identity-tool
and three coverage-tool tests pass.

Receipts use `build/test-results/m5-scenario-editor-*`. Initial focused runs
corrected checked-byte fixture setup and used classic-compatible event text for
classic export. The initial desktop stale-draft assertion now drains the queued
text-change event before clicking Apply, matching the user interaction order.
Final formatting, builds, core tests, desktop checks and compiled identity all
exit zero. Browser delivery and the broader M5 acceptance gates remain open.


## Desktop Save as Scenario

The scenario parameter scope now exposes **Save as scenario…**. The native
launcher supplies the existing F06 storage/writer; the picker only chooses a
path. Selection suspends game/script pumping and disables game controls. Cancel
has no writer effects, changed revisions reject before writing, and owner disposal
prevents a pending picker from exporting into a retired game.

The trusted single-player export entry requires enabled editing and settled
input. It retains F06's saved-as-scenario marker, known-by/first-discoverer rebuild,
civilization-flag clearing and scenario-name preparation, including output
failure. Saved event progress is omitted without removing live event state.
Scenario rules, event definitions and assets remain separately distributed files.
Replay v15 distinguishes export from ordinary saves and rule continuations,
reproduces output failure through bounded, isolated outputs and retains existing
mixed editor/save layouts. Desktop replay never follows recorded external export
paths, while ordinary saves retain their existing storage-root restrictions. Native saves retain the resulting world state.
Ordinary custom-rule games can still save and restore their rule continuation
after exporting: that save clears the export marker without activating scenario
rules. Active scenarios retain their separate continuation requirements.

Authored tests cover successful and failed output, independent native restoration,
replay and actual desktop `.SCN` writes. Cleanroom self-round-trips do not prove
original-game interchange. Scenario-mode/folder creation, event/rule/asset editing
and the rest of the M5 acceptance inventory remain open.

Root and App formatting and full verification pass. Both Release builds have
zero warnings or errors. The core suite passes 2,638 tests with two existing
platform skips; all 311 desktop editor checks pass. The export screenshot was
visually reviewed. The expanded desktop identity receipt matches 1501 compiled
inputs across 17 assemblies, including the native storage and desktop replay
owners. Repository checks cover 44 projects, 335 families and 2590 shared groups;
eight identity-tool and three coverage-tool tests pass.

Receipts use `build/test-results/m5-scenario-export-*`; all 13 final validation
steps exit zero. Review added isolated handling of recorded external export paths
and preserved ordinary rule-continuation saving after the export marker is set.
The final regression run includes both fixes and picker-provider cancellation.
This completes the desktop export action, not independent original-game
interchange or the wider M5 acceptance inventory. Browser delivery remains deferred.


## Desktop scenario mode and folder preparation

S03 §7 now has a separately trusted single-player mode port and desktop controls.
First confirmation commits the cheat flags before the folder draft; cancellation
retains them. The already-cheated path leaves editing unchanged until preparation
finishes. Directory comparison is case-sensitive, names use the declared strict
ASCII profile, and existing entries retry without writes. Accepted folder work
publishes the directory, attempts SOUND and the initial F06 SCN, then enables
scenario mode even if output returns failure. The panel reports that failure.
The native adapter requires the SCENARIO parent and never replaces an existing
output. Mode disabling preserves editing, parameters and directories.

Replay v16 records requests, results, nullable filesystem outcomes and exact
world/file-state hashes. Its folder services are isolated; recorded paths never
reach the filesystem. Existing native owner checkpoints retain accepted prefixes.
Authored tests exercise first-time/already-cheated paths, native restoration,
mkdir/open/write/close failure, stale drafts, actual native output and replay
tampering. Event/rule/asset editors, other S03/S04 work, independent original-game
interchange and the remaining M5 acceptance gates remain open. Browser delivery
remains deferred.

Root and App formatting/verification pass, and both Release builds have zero
warnings or errors. The core suite passes 2,642 tests with two existing platform
skips; all 313 desktop editor checks pass. Scenario-mode screenshots were visually
reviewed. The identity receipt verifies 1511 compiled inputs across 17 assemblies.
Repository checks cover 44 projects, 336 families and 2594 shared groups; eight
identity-tool and three coverage-tool tests pass. All 13 validation steps in
`build/test-results/m5-scenario-mode-validation.json` exit zero, with related
receipts under `m5-scenario-mode-*`. Review corrected the reactivation button
label when scenario status remains on after editing is disabled. This completes
the desktop scenario-mode/folder workflow within the broader active M5 goal.


## Desktop terrain and feature editor

S03 §4 terrain editing now has owned inspection, trusted settled single-player
admission, revision-bound actions and a desktop scope. Accepted actions capture
the original terrain and apply the chosen irrigation-chain value before their
feature or full-terrain branch. A separate terrain-only action preserves accepted
preparation when a later draft is cancelled. Repeat carries the last accepted
feature choices explicitly and selects the new tile's final chain value. Invalid
or cyclic custom chains reject safely before mutation.

Feature edits preserve Unit, rebuild the selected combinations, wrap the pollution
counter and refresh remembered features only for visible civilizations 1–7.
Full replacement preserves features, pollution and remembered layers; ocean
transitions select the neighboring medium's minimum landmass with 63 fallback.
It does not relocate units or run global region repair. Imported opaque terrain
flags clear through the existing classic adapter. Native ordinary/scenario owners
retain these edits, and replay v17 audits exact world/file state without adding
player or scenario command authority.

The desktop uses explicit drafts and named Apply operations; closing discards
unsubmitted values while keeping accepted changes. Repeat preferences survive
closing within the same game view and are explicit command data in replay.
Other world/unit creation commands, event/rule/asset editors, independent original
interchange and wider M5 gates remain open. Browser delivery remains deferred.

Root and App formatting/verification pass; both Release builds have zero warnings
or errors. The core suite passes 2,646 tests with two existing platform skips,
and all 315 desktop editor checks pass. The final terrain screenshot was visually
reviewed, including readable fallback names for unnamed terrain definitions.
The identity receipt verifies 1517 compiled inputs across 17 assemblies. Repository
checks cover 44 projects, 337 families and 2598 shared groups; eight identity-tool
and three coverage-tool tests pass. All 13 final steps in
`build/test-results/m5-terrain-validation.json` exit zero, with related receipts
under `m5-terrain-*`. Classic export tests verify edited live tiles, cleared opaque
terrain flags and codec stability; original-game interchange remains separate.
This completes the desktop terrain action within the active M5 scope.


## Retained unit-creation editor operation

The S03 §4 unit editor now has its own type filter and retained operation over
actual U01 creation. It scans all 62 types, applies the named obsolete/prerequisite
overrides, and distinguishes the alive owner picker from a retained backed owner.
It adds no S02 placement, occupancy, domain, home or production eligibility rule.
U01 keeps nearest-home selection, counts, revelation, contact choices and notices.
Veteran is applied after those children finish; a replaced/deleted created identity
cannot receive the old operation's Veteran write.

The Session adapter follows actual private contact decisions, retains the prepared
prompt, checks its restored recipient and emits one terminal result. Cancelling
before creation leaves the world alone; cancelling a later choice preserves the
allocated unit and follows that child's cancellation semantics. Presentation
failure remains distinguishable from a successful result without erasing effects.
Five authored groups cover selection, placement, capacity/failures, core state and
interaction routing. The child uses the existing bounded native contact codec.
Operation restoration is tested against retained world state and separate runs;
full independent owner restore is still required. Trusted command admission,
desktop controls, durable owner envelopes and full-session replay remain the next
integration work. This operation foundation does not complete the unit editor or
M5. Browser delivery remains deferred.

Root and App formatting/verification pass, and both Release builds have zero
warnings or errors. The core suite passes 2,651 tests with two existing platform
skips; all 315 existing desktop editor regression checks pass. These desktop
checks do not claim a unit-creation UI. The identity receipt verifies 1520 compiled
inputs across 17 assemblies. Repository checks cover 44 projects, 338 families
and 2603 shared groups; eight identity-tool and three coverage-tool tests pass.
All 13 steps in `build/test-results/m5-unit-editor-validation.json` exit zero,
with related receipts under `m5-unit-editor-*`.


## Trusted unit-creation command and replay

The retained S03 §4 operation is now reachable through the host-issued
`IWorldEditor` port in ordinary and scenario owners. Owned inspection returns
current local-human identity, alive owner choices including barbarian zero, and
all eligible type names. Submission checks enabled/idle status and the draft
revision, then queues the actual gameplay graph's U01 creation. It is absent from
player, developer-controller and scenario command catalogs. Accepted creation
retains its normal nearest-home, revelation/contact and notice behavior, and
Veteran remains delayed until the real contact children finish.

Queued cancellation is pure; later contact cancellation retains the created unit.
Execution rechecks cheat mode and eligibility. Capacity failure reports no created
unit. Terminal native ordinary/scenario owners retain the resulting world and
command receipts. Replay v18 records accepted and rejected submissions, command
identities and codes, and follows actual contact replies with private recipients.
It rejects altered receipts/request audits and earlier-version reinterpretation;
mixed earlier editor inputs retain their versioned encodings.

Pending owner capture currently returns unavailable while a unit-creation command
is queued or waiting for a decision. Adding its durable owner extension, exact
pending command and reply restoration, and desktop creation controls are the next
integration work. This boundary does not complete the unit-creation editor or M5.
Browser work remains deferred.

Production integration caught and corrected a result-status mismatch: an accepted
operation whose choice becomes invalid finishes as Failed with `invalid_choice`;
Rejected belongs to admission, not a continuation step. The capacity case also
exercises F02 hole reuse before checking the military extension threshold.

Root and App formatting and verification pass. Both Release builds report zero
warnings or errors. The core suite passes 2,656 tests with two existing platform
skips, and all 315 existing desktop editor regression checks pass. The source
identity receipt verifies 1522 compiled inputs across 17 assemblies. Repository
checks cover 44 projects, 339 families and 2608 shared groups; eight identity-tool
and three coverage-tool tests pass. All 13 steps in
`build/test-results/m5-unit-host-validation.json` exit zero, with related receipts
under `m5-unit-host-*`. Desktop regression counts do not claim a creation UI.


## Pending unit-creation owner persistence

The trusted S03 unit editor now retains queued commands, pre-execution cancellation,
waiting contact decisions and accepted replies in ordinary and scenario native
owners. OC2ONE08/OC2OWN11 preserve shared rate holds, exact frontend submission
cursors, private deliveries and approved player automation leases. A bounded
OC2CON01 U01 child and prepared prompt are tied to the accepted request and actual
contact recipient. Decode grants no editor capability, and competing pending
operations are rejected.

Restoration uses independent world/process/random state and binds the real
creation/contact graph without repeating allocation, revelation, report preparation
or accepted replies. Veteran remains delayed until the actual children return.
Tests cover nested intelligence/audience/gift choices before and after reply
acceptance, cancellation, rate-hold persistence, changed child/request/prompt
bindings and earlier-version reinterpretation. Native-scenario replay can start
inside the retained unit-creation command. PendingPlayerCommand makes the saved
command available to desktop attachment.

Dedicated desktop creation controls, their retained selection preferences and
file/control qualification are next. This persistence boundary does not complete
the unit editor or M5. Browser delivery remains deferred.

All 15 unit-editor groups pass in the focused run. Root and App formatting and
verification pass, and both Release builds report zero warnings or errors. The
full core suite passes 2,661 tests with two existing platform skips; all 315
existing desktop editor regression checks pass. The identity receipt verifies
1525 compiled inputs across 17 assemblies. Repository checks cover 44 projects,
340 families and 2613 shared groups; eight identity-tool and three coverage-tool
tests pass. All 13 steps in `build/test-results/m5-unit-native-validation.json`
exit zero, with related receipts under `m5-unit-native-*`. These desktop regression
counts do not claim a dedicated creation UI or its native file workflow.


## Desktop unit creation controls and native resume

The Create units scope now exposes S03 owner/type selection, Veteran, Show obsolete
units and Ignore technology prerequisites through the trusted editor port. Drafts
and Cancel do not mutate gameplay. Preferences survive closing within the game
view; a changed local human resets the retained owner. Stale revisions require
reload. Capacity failure explicitly reports that no unit was created.

Accepted creation follows the existing private interaction view. Closing the
editor preserves contact decisions, and Veteran waits for the real child to
finish. Ordinary and scenario native engine envelopes attach an independent
desktop view to the same pending command and prompt. Ordinary .oc2save checks
write/load/resave queued, waiting and accepted choice/cancel boundaries, then
finish once through the real controls. Scenario coverage at this boundary is
engine-envelope restoration plus desktop attachment, not the optional scenario
desktop file wrapper.

The authored graphical checks cover filters, retained preferences, cancellation,
stale drafts, capacity feedback, small-window access, private contact and exact
restored world/RNG outcomes. Screenshots were inspected at 840×640 and 1000×800.
These results do not close the other S03/editor gates, original-game interchange
or M5. Browser delivery remains deferred.

Root and App formatting/verification pass. Both Release builds report zero
warnings or errors. The core suite passes 2,661 tests with two existing skips;
all 375 desktop editor checks and the native file suite pass, including four
pending unit-creation boundaries. Both desktop identity receipts verify 1527
compiled inputs across 17 assemblies. Repository checks cover 44 projects,
341 families and 2613 shared groups; eight identity-tool and three coverage-tool
tests pass. `build/test-results/m5-unit-ui-validation.json` records all 14 checks
and the separate successful core rerun after the combined process terminated
before a core result. Related logs and receipts use the `m5-unit-ui-*` prefix.


## Retained destruction editor composition

S03's destruction operations now compose the actual U01/C01/V01 lifecycle.
Destroy units queries the cursor's first stack, including Absent, and runs
whole-stack deletion. Destroy civilization accepts an alive nonbarbarian owner,
clears human membership, retains the city high-water bound, deletes owned live
cities descending, then calls the normal destruction check with the live local
human. It adds no separate all-unit purge or retirement behavior.

Real supported-unit loss and final elimination can suspend for research and
government choices during recreation. The session adapter routes these privately,
treats cancellation before execution as pure, and preserves accepted effects when
a later child choice is cancelled or times out. Required failures stop with their
earlier valid effects retained. Completed operations publish one terminal effect.

Five authored groups cover stack selection and Absent, actual descending city
removal and recreation, the captured scan across a real nested grant decision,
safe invalid selections, failure prefixes, private replies and cancellation.
These are core/session composition tests. Trusted production admission, desktop
controls, durable pending owner state and replay integration remain open. This
boundary does not complete the S03 destruction workflow or M5; browser delivery
remains deferred.

All five focused groups pass. Root formatting/verification and the Release build
pass with zero warnings or errors. The full core suite passes 2,666 tests with
two existing platform/opt-in skips. Repository checks cover 44 projects,
342 families and 2618 shared groups; eight identity-tool and three coverage-tool
tests pass. All eight steps in `build/test-results/m5-destruction-core-validation.json`
exit zero, with related logs under `m5-destruction-core-*`. No desktop UI or
durable pending-state qualification is claimed by this foundation boundary.


## Trusted destruction commands and replay

`IWorldEditor.SubmitDestruction` now accepts exactly one cursor or civilization
with a current draft revision. Host admission requires enabled, settled
single-player editing; civilization selection requires an alive nonbarbarian
slot. Player, developer-controller and scenario catalogs do not expose the
command. Execution rechecks editing mode and civilization availability. Queued
cancellation remains pure.

The operation runs through the actual owning U01/C01/V01 graph. Whole-stack
deletion includes the Absent case; civilization removal performs the descending
city pass and normal final destruction/recreation check. Actual last-settler
loss can suspend for a private espionage pretext. Accepted replies and later
cancellation retain prior deletion, then finish the real child once.

Completed ordinary/scenario native owners retain command receipts and exact
world/process/RNG outcomes. Replay v19 adds tag 20, preserves rejected shapes,
follows private lifecycle replies and detects altered identities, status/codes,
targets and prior-version reinterpretation. Mixed earlier editor inputs retain
their versioned layout.

Queued or waiting destruction currently makes native capture unavailable.
Durable lifecycle checkpoints, their owner integration and desktop controls
remain next work. This boundary does not complete the destruction editor or
M5. Browser delivery remains deferred.


All six focused host groups pass. Root and App formatting/verification and Release
builds pass with zero warnings or errors. The full core suite passes 2,672 tests
with two existing platform/opt-in skips, and all 375 desktop editor regression
checks pass. The desktop identity receipt verifies 1,532 compiled inputs across
17 assemblies. Repository checks cover 44 projects, 343 families and 2,624 shared
groups; eight identity-tool and three coverage-tool tests pass. All 13 steps in
`build/test-results/m5-destruction-host-validation.json` exit zero, with related
logs and receipts under `m5-destruction-host-*`. These checks do not qualify
pending destruction saves, new desktop destruction controls or browser delivery.

## Checkpointable unit and city removal

The lower U01/C01 operations now use explicit continuation state, shared by
existing synchronous and retained lifecycle callers through iterator adapters.
Basic deletion preserves its captured position/home and pending V01 check after
the actual token/count/stack changes. Whole-stack deletion retains its next member;
cargo loss retains its land/ocean/lifted branch and captured position, and the
destroy wrapper retains its redraw tail. City removal preserves the accepted
count decrement and captured city identity/location/owner while supported-unit
children run. After each child it restarts from the live unit upper bound.

Typed checkpoints validate phases and child bindings, restore against the matching
world/process image and reject capture after failure/disposal or during execution.
No iterators or VM stacks are persisted. Four authored groups compare independently
decoded native worlds after resuming actual V01 checks, including last-human
defeat, stack/cargo variants, city removal and C09's old-owner filter. They also
cover malformed states, retained effects after failure and terminal idempotence.

These are lower lifecycle checkpoints. Elimination, spy escape, civilization
recreation and the destruction parent still need explicit retained state and
native owner-file integration before pending destruction saves can be enabled.
Desktop destruction controls and browser delivery remain open/deferred respectively.

The focused run passes 46 checkpoint/lifecycle groups. Final root and App
formatting/verification and Release builds pass with zero warnings or errors.
The full core suite passes 2,676 tests with two existing platform/opt-in skips;
all 375 desktop editor regression checks pass. The identity receipt verifies
1,536 compiled inputs across 17 assemblies. Repository checks cover 44 projects,
344 families and 2,628 shared groups, with eight identity-tool and three
coverage-tool tests passing. All 13 steps in
`build/test-results/m5-loss-state-validation.json` exit zero; related logs and
receipts use the `m5-loss-state-*` prefix. This evidence qualifies the lower
checkpoint operations and existing caller regressions, not pending destruction
owner files or new desktop controls.

## Checkpointable escape and espionage incidents

V06 escape/capture now shares an explicit operation with its existing lifecycle
callers. Its checkpoint retains the accepted roll/movement prefix, the actual
U01 loss child and the original unit identity/type/owner used by the caught
notice. Completion emits that notice once and returns the required incident;
positive victim counters are preserved, never masked into a valid civilization.
Successful escape retains its completed result without rerolling or relocating
again. The incident operation separately restores the prepared human-victim
pretext, then executes its normal live treaty/war/leniency/senate tail.

Five authored groups compare independently decoded world/process and RNG images
at initial, pending and completed boundaries. They cover failed escape rolls,
caught notices, successful relocation/promotion, victim sentinels and unsupported
positive counters, private choices, automatic war/leniency and senate consequences.
Malformed parent/child/participant state rejects; failed operations retain earlier
effects but cannot advertise a successful checkpoint. Existing gameplay and
destruction callers use the same operations through their retained adapters.

Civilization recreation and elimination still need explicit checkpoints before
the destruction parent and native owner files can retain the whole graph. Pending
destruction saves and desktop controls remain open; browser delivery is deferred.

All 50 focused checkpoint/lifecycle groups pass. After correcting a missing
namespace import in the added validation guard, final root and App formatting,
verification and Release builds pass with zero warnings or errors. The full core
suite passes 2,681 tests with two existing platform/opt-in skips, and all 375
desktop editor regression checks pass. The identity receipt verifies 1,539
compiled inputs across 17 assemblies. Repository checks cover 44 projects,
345 families and 2,633 shared groups; eight identity-tool and three coverage-tool
tests pass. All 13 final steps in
`build/test-results/m5-spy-state-validation.json` exit zero, with related logs
and receipts under `m5-spy-state-*`. These results qualify the typed operations
and existing caller regressions, not pending lifecycle owner files.

## Checkpointable recreation and starting-site search

V01 creation now retains explicit stages for catch-up research, bounded site
search and first/second/defender placement. Its checkpoint owns the old tribe,
leader-reuse result, original alive flag, next catch-up advance, captured regional
counts, hints and actual grant/contact children. F05 search retains both its
signed attempt counter and random-choice epoch. Restoring binds the saved state
to the owning world and services without repeating reset, leader selection,
grants, allocation or completed candidate draws. Existing callers use the same
operations; no retry ceiling is introduced for human turn-zero searches.

Six authored groups cover independently decoded world/process/RNG restoration
for search slices and nested catch-up Library/government choices, late hints,
retained counts, signed counter wrap and completed idempotence. Contact tests
compare separate executions with and without retained-world restoration through
private audiences and technology-help pages. Faulted/disposed capture and
malformed parent/child bindings reject. These are typed Core checkpoints, not
full native owner files or original-game behavior captures.

The remaining destruction path needs explicit elimination frames, the editor
parent checkpoint, native owner integration and desktop controls. Browser
delivery remains deferred.

All 49 focused creation/search/elimination/editor groups pass. Final root and
App formatting, verification and Release builds pass with zero warnings or
errors. The full core suite passes 2,687 tests with two existing platform/opt-in
skips; all 375 desktop editor checks pass. The identity receipt verifies 1,543
compiled inputs across 17 assemblies. Repository checks cover 44 projects,
346 families and 2,639 shared groups; eight identity-tool and three coverage-tool
tests pass. All 13 steps in
`build/test-results/m5-recreation-state-validation.json` exit zero, with logs
and receipts under `m5-recreation-state-*`. This qualifies the typed checkpoints
and existing callers; pending destruction owner persistence remains unfinished.

## Checkpointable elimination frames

V01 elimination now shares explicit runtime frames between its synchronous
adapter and retained lifecycle callers. Frames retain the captured descending
unit scan, actual basic/stack/cargo/city loss, nested last-settler checks,
interrupted foreign-spy escape and its private incident, and recreation through
grants, bounded site search and placement contact. The synchronous adapter still
delegates nested checks/incidents to configured effects. Accepted history,
spaceship, removal and password effects are not replayed during restore.

The typed checkpoint validates adjacent frame identities and active leaf phases.
A separate recreation restorer binds an already-started child; restoring never
calls the original restart-entry callback. Failed/disposed/executing operations
cannot be captured. Seven authored groups restore independently decoded
world/process/RNG images for all initial/terminal entry kinds, captured bounds,
nested incidents with separate replies, and loss/city parents suspended by actual
Library/government choices. Retained-world placement/contact restoration compares
separate executions. These are continuation regressions, not original-game
captures or durable owner-file evidence.

The destruction editor parent, native owner codec/integration and desktop
destruction controls remain open. Browser delivery is deferred.

All 82 focused lifecycle/spy/loss/editor groups pass. Final root and App
formatting, verification and Release builds pass with zero warnings or errors.
The full native suite passes 2,694 tests with two existing platform/opt-in skips;
all 375 desktop editor checks pass. The identity receipt verifies 1,547 compiled
inputs across 17 assemblies. Repository checks cover 44 projects, 347 families
and 2,646 shared groups; eight identity-tool and three coverage-tool tests pass.
All 13 steps in `build/test-results/m5-elimination-state-validation.json` exit
zero, with related logs/receipts under `m5-elimination-state-*`. This evidence
qualifies typed elimination checkpoints and existing callers; it does not yet
qualify pending destruction owner files or new desktop controls.

## Destruction editor and native lifecycle component checkpoints

S03 destruction now retains its request, phase, descending city cursor and
actual elimination child. Restoration preserves the captured city bound and
accepted human-membership/removal effects; the final V01 check still reads the
live world. Recreation uses an explicit inert restorer, so its entry callback
is not repeated. The Session adapter retains prepared private prompts, including
intelligence reports, and validates their choices and recipient on restoration.
Bounded site searches retain a ready continuation without inventing a prompt.

OC2CON01 adds elimination and destruction roots without changing the existing
contact/creation layouts. Its declared schema covers the actual lower removal,
spy, recreation and search children, with explicit frame tags and all 21 starting
hints. Generated serialization remains inert and bounded before Core validation.
The component does not contain world/RNG state or command authority.

Six new shared groups exercise independent world/process/RNG restoration,
retained city bounds, reused unit slots, government/incident/contact prompts,
prepared intelligence, cancellation and one-time completion. Existing elimination
checkpoint tests now serialize their saved frames before restoring them.
Independent envelope vectors, rehashed corruption, truncation, wrong roots and
resource limits cover the new native component. These are specification-derived
and implementation regression checks, not original-game observations.

Queued/pending destruction still needs the native owner command join, desktop
save/load and replay qualification, and desktop controls. Browser delivery
remains deferred.

All 29 focused destruction/elimination/native-contact groups pass. Root and App
formatting, verification and Release builds pass with zero warnings or errors.
The full native suite passes 2,700 tests with two existing platform/opt-in skips;
all 375 desktop editor checks pass. The identity receipt verifies 1,549 compiled
inputs across 17 assemblies. The schema check, 44-project boundary check,
348-family/2,652-group coverage check, eight identity-tool tests and three
coverage-tool tests pass. All 14 steps in
`build/test-results/m5-destruction-state-validation.json` exit zero, with related
logs and receipts under `m5-destruction-state-*`.

## Native destruction command ownership

OC2OWN12 and OC2ONE09 join the S03 destruction checkpoint to its trusted command,
exact submission cursor, private deliveries, shared rate holds and accepted
input. Queued Begin/Cancel, waiting private choices, accepted Choice/Cancel and
source-free Proceed inputs for bounded recreation searches have distinct
validated shapes. Request operands and correlation calls must match the retained
editor. Other pending player/scenario/editor work is excluded; terminal scenario
authority and explicitly authorized player automation remain separate.

The restored host binds the actual elimination/removal graph and an inert
recreation factory. It does not repeat accepted human-membership changes,
elimination history, city/unit removal or report preparation. Scenario-command
capture admits the separate trusted owner while retaining its own command ledger.
Replay can begin at queued, waiting and accepted-reply destruction boundaries.

Six new shared groups cover both native owner formats, player automation replies,
terminal scenario authority, retained rate holds, exact delivery/world/RNG,
bounded searches through completion, malformed components and version downgrades.
Desktop file checks add four destruction boundaries, load/resave with source
resources removed, restore usable private controls and complete accepted work
once. These are native engine/desktop regressions, not original-file interchange
or original-game behavioral evidence. New destruction editor controls and the
remaining M5 acceptance inventory stay open; browser delivery remains deferred.

All 26 focused destruction and native unit-editor groups pass. Root and App
formatting, verification and Release builds pass with zero warnings or errors.
The full native suite passes 2,706 tests with two existing platform/opt-in skips;
all 375 desktop editor checks pass. Desktop file validation passes the four new
destruction boundaries alongside ten rate and four creation boundaries, including
accepted input and exact resaves. Both identity receipts verify 1,552 compiled
inputs across 17 assemblies. Schema, 44-project graph, 349-family/2,658-group
coverage, eight identity-tool and three coverage-tool checks pass. All 16 steps
in `build/test-results/m5-destruction-owner-validation.json` exit zero; related
logs and receipts use `m5-destruction-owner-*`.

## Desktop destruction controls

The explicit world editor now offers cursor-stack and alive-civilization
removal through the existing trusted port. Each action prepares a target-specific
confirmation without submitting work. Cancellation, reload, closing or changing
sections discards that draft. Confirmation retains the inspected revision, so
intervening changes reject until reloaded. Accepted commands disable repeat
submission and use the ordinary private lifecycle dialogs; closing the editor
does not cancel accepted effects. Completion refreshes the civilization picker.

Graphical checks run both actions on ordinary and native-scenario owners. They
exercise pure drafts and queued cancellation, stale revisions, small-window
confirmation reachability, actual whole-stack removal, empty cursor behavior and
city/human-control removal without introducing a separate unit purge. Real
last-settler incidents restore through native owners into the same private desktop
controls, and replies/cancellation preserve exact world/process/RNG outcomes.
The broader S03/S04 editor and original-game interchange inventory remains open.
Browser delivery stays deferred.

The final graphical editor run passes 441 checks, including 66 added destruction
checks. Confirmation and restored private-dialog captures were inspected at
1000×800 and 840×640. Root and App formatting, verification and Release builds
pass with zero warnings or errors. The native suite passes 2,706 tests with two
existing platform/opt-in skips. Desktop file validation passes ten rate, four
creation and four destruction boundaries. Both identity receipts verify 1,554
compiled inputs across 17 assemblies. Schema, 44-project graph,
350-family/2,658-group coverage, eight identity-tool and three coverage-tool
checks pass. All 16 steps in `build/test-results/m5-destruction-ui-validation.json`
exit zero; related logs, screenshots and receipts use `m5-destruction-ui-*`.

## Human-control and reveal mutation owner

`WorldControlEditor` adds S03 §§2–3's direct Set Human, No Human,
Reveal All, Normal View, civilization-view and ASCII reveal-toggle operations.
Human selection revalidates alive slots 1–7; view selection admits all slots
0–7, including dead civilizations. Set Human changes saved player, current turn
and local identity without starting a turn. No Human clears only membership and
player-active state. A civilization view changes local identity/membership while
preserving the turn owner. All/Normal clears the view override to its negative
sentinel; the shortcut changes only the reveal flag.

Four shared groups cover every alive mask, retained choices and stale rejection,
all eight view identities, view defaults, active/inactive human phases, existing
map knowledge, whole world/process preservation and native world round trips.
The public API admits semantic offered choices; arbitrary original modal return
values are outside its declared X01 domain. It supplies no session authority.

Session integration remains open: existing recipient closures and frontend
bindings retain the original human, native owners constrain observer/control
identity, and projection currently follows the admitted observer. Those joins
must retain the existing human input continuation and keep privileged revealed
observations separate from ordinary client authority. Core success does not
qualify desktop controls or a native game-owner save after a control change.

Root and App formatting/verification and Release builds pass with zero warnings
or errors. The native suite passes 2,710 tests with the two existing platform
skips; the portable report passes all 2,662 groups and verifies 1,384 compiled
inputs. The 44-project graph and 351-family coverage inventory pass. All eleven
steps in `build/test-results/m5-control-core-validation.json` exit zero; related
reports use `m5-control-core-*`. No desktop interaction or original-game
compatibility claim is added by this Core-only boundary.

## Human-control session and observation integration

Trusted `IWorldEditor` control drafts now bind to the inspected revision and
revalidate their semantic choices at settled input. Human/control changes revoke
the old participant's player clients and issue a new frontend while preserving
the round, movement operation, selections, other game state and RNG. The next ordinary
pump consumes the accepted control input, including No Human's cleared active
flag. Private recipients resolve the participant's current civilization. View-only
choices retain the player binding and do not advance the input continuation.

`IWorldEditor.ObserveMap` supplies authorized actual terrain, features, huts,
units and cities when RevealMap is enabled. Foreign units remain display-only,
and cities carry AuthorizedReveal knowledge. Ordinary frontend and automation
observations remain filtered, even while the host sees the full map. Neither
projection updates exploration or remembered terrain. Barbarian observations
use actual features on explored tiles, as P02 specifies.

Replay v20 records the control input, receipt and full native world/process hash,
then follows the new frontend without replaying synthetic bind operations.
OC2OWN13 and OC2ONE10 prefix an existing layout discriminator so all already
supported pending mechanics remain composable. They retain earlier civilizations'
terminal commands and notice histories, original round/active-cycle selectors,
current control and counters. Old-format reinterpretation rejects; restored
private government questions belong to the new human. Ordinary/scenario owner
round trips and replay preserve these boundaries without reinitializing a turn.

Eight new shared groups cover admission, authority, native continuation, private
choices, replay, version/corruption rejection, reveal privacy and real input after
selecting a different civilization view. Single-player sole-human input follows LocalHuman;
multiple-human hosts and hotseat retain the TurnCiv gate. Desktop controls,
view rebinding and saved desktop attachment after a control change remain open.
Browser delivery and independent original-game interchange remain deferred/open
under their existing milestone scope.

Root and App formatting/verification and Release builds pass with zero warnings
or errors. The native suite passes 2,718 tests with the two existing platform
skips; all 2,670 portable groups pass and verify 1,387 compiled inputs. The
44-project graph, codec schema and 352-family coverage inventory pass. All twelve
steps in `build/test-results/m5-control-host-validation.json` exit zero; related
reports use `m5-control-host-*`. This validates the session boundary, not the
remaining desktop controls or independent original-game compatibility.

## Human-control desktop integration

The Human control and map view editor section supplies explicit Set Human, No
Human, all civilization views, Reveal All, Normal View and reveal toggle drafts.
Human selection has no default; reveal defaults follow S03. Apply keeps the
inspected revision, and stale choices require Reload. Cancel/close discard drafts.
The desktop rebinds the frontend after control changes, clears old command/report
displays and retains the cursor. Its map uses the trusted editor projection while
SessionPanel and player scripts retain ordinary knowledge limits. No Human's
cleared active flag allows the desktop to advance the accepted input boundary.

The optional task adapter releases revoked player interpreters and their save
authorizations. A fresh Start is explicit. Scenario tasks keep independent grants
and scheduling. Their original civilization-scoped private recipients do not
automatically follow the new human; native task validation preserves those grants.
Graphical cases cover ordinary/scenario controls, stale drafts,
small-window access, reveal privacy, cursor/round retention, No Human pumping and
barbarian/full-map native desktop attachment. Native desktop files load/resave
changed humans, barbarian views and No Human, retaining engine/input state.
Shared native/browser Lua cases
cover running/paused task release, native metadata and explicit restart. The shared
browser tests maintain the Lua implementation; browser product delivery is still
deferred. Remaining scenario/rules/asset editors and independent original-game
interchange retain their existing M5 scope.

Control edits still use the host's settled human-input admission boundary.
F04 supplies a fallback human phase after an all-AI round, but its membership
gates can end that phase without waiting. This first desktop boundary did not
qualify return to human control; the completed-round pause below addresses it.

Root, App, desktop-automation and automation formatting/verification pass, as do
the native Release builds. The native suite passes 2,718 tests with two existing
platform skips. All 497 graphical editor checks pass, including the inspected
840×640 control draft. Native desktop file checks pass all three control states
alongside existing rate/creation/destruction continuations; both graphical and
file reports verify 1,561 compiled inputs across 17 assemblies. All 81 shared Lua
groups pass on native and browser, with matching production outcomes; six report
validation tests and three coverage-tool tests pass. The 44-project graph and
353-family coverage inventory pass. All 24 recorded steps in
`build/test-results/m5-control-desktop-validation.json` exit zero; associated
reports use `m5-control-desktop-*`. Browser product delivery, remaining M5 editor
work and independent original-game interchange remain outside this evidence.

## Returning from No Human at a completed round

The desktop offers **Pause to change control…** during automatic play. It finishes
accepted work, leaves private questions unanswered and opens the control editor
at the next settled boundary. Cancel pause withdraws only that request. At a
completed F04 round, control/view choices and the editing-mode toggle are admitted;
other object/gameplay editors still require human input. This allows recovery
even when editing was disabled before resuming all-AI play. The existing F04 human
membership and fallback exit gates are unchanged.

Open editors hold automatic advances and task ticks. Set Human at a completed
round replaces the frontend and releases revoked player task authority without
manufacturing an input continuation or consuming next-round input. Closing the
editor resumes normal F04 entry, including any research/private choices for the
new human. Replay v20 records these control edits at their actual boundary.
Native saving is available at the next supported human input/continuation; the
completed-round pause itself is not a new native checkpoint format.

Host cases cover ordinary/scenario round boundaries, rejected object edits,
editing-mode recovery, revoked clients, pure inspections, resumed human input,
native world/RNG equality and replay. Actual desktop controls cover cancelled
pause requests, held script/world/RNG state, returning human research choices,
native save/restore and preservation of pending private government questions.

Root and App formatting/verification and root, desktop-automation and automation
Release builds pass. The native suite passes 2,719 tests with two existing
platform skips; all 547 graphical editor checks pass, including the inspected
840×640 completed-round pause. Desktop file checks retain all three control states
and existing rate/creation/destruction continuations. Both application reports
verify 1,561 compiled inputs across 17 assemblies. All 81 shared Lua groups pass
on native/browser with matching results, and six report validation tests pass.
The 44-project graph and 353-family/2,671-group coverage inventory pass.
Results are recorded under `build/test-results/m5-control-return-*`; the final
validation receipt has 19 successful steps. An interrupted combined runner and
browser publish were rerun; they are not counted as successful evidence. These
are contract-derived regressions, not independent original-game observations.
Browser product delivery remains deferred; the wider M5 inventory remains open.

## Classic event text encoding

`ClassicEventWriter.Encode` supplies S03 §12's pure content encoder for all nine
trigger kinds and thirteen recognized action flags, using Windows-1252 and CRLF.
It preserves signed values, wide coordinates, stored names, action flag order,
first-hole text termination and the distinct live-name/indirect recipient rules.
Embedded line feeds undergo native text translation without quoting or escaping.
An optional readable previous file contributes its exact preamble/marker and
trailer bytes, including otherwise undecodable bytes outside the event block.
Missing markers and unbacked operands reject without modifying live events.

Four authored groups compare exact output, every trigger/action, invariant
numeric formatting, envelope chunks and rejection boundaries. Real S02 parsing
checks nominal emitted definitions and the documented losses: Consumed is not
restored, sticky selectors can return to their saved wildcard spelling, missing
text terminates output and Negotiation parsing reestablishes Deny. Unknown tags
and unsupported negotiation classes retain their defined output shapes without
claiming those shapes are complete, playable definitions.

The encoder does not perform filesystem replacement or claim its output is
equivalent to a native saved event collection. Backup/replacement operations,
truthful I/O reporting, trusted live editing, desktop controls and independent
original-game interoperability remain required M5 work. Browser delivery remains
deferred; no Lua or graphical code changed in this boundary.

Root formatting and verification pass. The Release build has zero warnings/errors;
all four focused writer groups and 2,723 native tests pass, with two existing
platform skips. The graph check covers 44 projects and the coverage inventory
accounts for 354 families and 2,675 shared groups. All eight recorded checks in
`build/test-results/m5-event-writer-validation.json` pass; related logs use the
`m5-event-writer-` prefix. These are specification-derived outputs and cleanroom
parser regressions, not independent original-game export/import evidence.

## Native event-file replacement

`ClassicEventFile.Write` selects EVENTS plus the language extension, reads the
previous file and prepares its complete replacement before publication. Encoding
or I/O failures propagate to the owning caller; accepted event edits and Loaded
remain unchanged. Invalid/path-bearing extensions and the BAK collision reject.

The new `IBackupFileStorage` port keeps this preparation independent of native
storage. `ClassicStorage.ReadAll/ReplaceWithBackup` resolves ASCII case aliases,
stages, flushes and closes output, then atomically replaces the target while
retaining its former contents as EVENTS.BAK. A first export removes a stale
backup and publishes exclusively. The process working directory is never changed.
X01 explicitly permits this safe-failure policy: prior coherent files survive
preparation failures and targets never expose partial replacement bytes. Backup
changes are not a multi-file transaction, and this does not emulate S03's original
truncation damage or false-success helper returns. F06's existing `Replace`
behavior is unchanged.

Shared cases cover selected paths, preparation/publication order, error propagation
and unchanged event payload/Loaded. Real native file cases cover exact backup
rotation, preamble/trailer preservation, held readers, case aliases, first export,
working-directory retention, malformed old content, directory collisions and
staging cleanup. Trusted live editor admission, UI integration and original-game
interoperability remain open. Browser product delivery remains deferred.

Root formatting/verification and the Release build pass with zero warnings/errors.
Both shared export groups, five native file cases and the full 2,730-test native
suite pass, with two existing platform skips. The graph check covers 44 projects;
the coverage inventory accounts for 355 families and 2,677 shared groups. All
nine checks in `build/test-results/m5-event-file-validation.json` pass. Related
logs use `m5-event-file-`. Native filesystem evidence is from Linux; it does not
qualify other desktop platforms, browser delivery or original-game interchange.

## Live event-editor drafts

`ScenarioEventEditor` implements S03 §§8–11 as explicit accepted drafts. It covers
all nine trigger kinds and recognized actions, nominal civilization/unit/advance
choices, live names, confirmed unknown CITY names and preserved unrelated fields.
Edits clamp the specified numeric/coordinate ranges without inventing map parity
or rectangle ordering checks. Ten accepted creation locations retain pair nine
but store count nine; Text retains holes, and deleting Text clears only its first
slot. Imported actions remain editable even when their trigger excludes adding
them. Editing Negotiation does not set its runtime Deny permission.

The owner supplies logical record/text limits. Text accounting includes retained
fields and slots after holes, rather than an emulation of native allocation sizes.
A whole draft validates before publication; rejection leaves events and the clamp
notice unchanged. Owned inspections and discarded drafts are pure. The owner must
hold exclusive access and stop gameplay for the editor's lifetime.

Opening retains an S02 copy. Session Cancel copies it back while preserving original
event objects/IDs, post-hole aliases and the separate Loaded indicator. IDs issued
to cancelled additions stay retired. Disposing an open session cancels it. Finish
first acknowledges any clamping and stays open; a subsequent Finish compacts,
exports through the existing adapter and ends the session even when export throws.
It does not roll back accepted edits or claim a failed write succeeded.

Seven shared groups cover lifecycle/aliases, every trigger/action, availability,
invalid domains, limits, clamping and failure retention. A real S02 turn dispatch
executes an edited one-shot money event once. Trusted host admission/revisions,
replay, native media catalog rebinding, desktop controls and independent original-game
interchange remain open. This boundary changes no Lua or graphical code; browser
product delivery remains deferred.

Root formatting/verification and the Release build pass with zero warnings/errors.
All seven focused groups and 2,737 native tests pass, with two existing platform
skips. The graph check covers 44 projects; coverage accounts for 356 families and
2,684 shared groups. All eight checks in
`build/test-results/m5-event-editor-validation.json` pass; related logs use
`m5-event-editor-`. This is specification-derived cleanroom evidence; it does not
qualify desktop integration or independent original-game interchange.

## Edited event media and native persistence

`NativeScenarioEvents.AcceptEditorChanges` accepts a completed S03 graph with an
explicit ordered sound choice for every live event. Existing handles keep their
native identity; additions receive deterministic editor IDs with collision
avoidance. Full preparation precedes binding publication. Missing resources,
wrong resource kinds, mismatched enabled-wave paths and stale handles reject.
A null sound choice explicitly enables classic filename lookup; native logical
music remains bound to the package host. Unapproved collection replacement still
invalidates capture. Cancelled editor sessions restore original handles/bindings;
accepted bindings survive later EVENTS export failure.

OC2EVT02 persists edited event identities and nullable audio resource IDs, retaining
the exact original source receipt and archived resources. OC2OWN14 and OC2HOT09
carry the same choices alongside exact world event records, preserving logical
IDs, text aliases, Consumed and retained selectors. Legacy profiles continue to
require the original catalog order and count, with unchanged encoding. New
profiles accept empty edited graphs; readers reject stripped owner prefixes and
extra binding metadata.

Four shared groups exercise accepted/cancelled edits, ID collisions, explicit
native/classic sound dispatch and native music, failed output, stale/missing media,
empty graphs, snapshot restore and one-shot money execution. Exact rebind retains
sparse aliases. Authored owner-envelope extensions cold-restore and resave edited
graphs through the real single-player and hotseat owners; these are format fixtures,
not trusted editor commands. Host admission/revisions, replay, open-editor lifetime
and desktop controls remain work. No Lua or graphical code changes in this boundary;
browser product delivery remains deferred.

Root formatting/verification and the Release build pass with zero warnings/errors.
The final native suite passes 2,741 tests, including the four new groups, with
two existing platform skips. The graph check covers 44 projects; coverage accounts
for 357 families and 2,688 shared groups. All seven final checks in
`build/test-results/m5-event-bindings-validation.json` pass; logs use
`m5-event-bindings-`. Earlier compile errors were corrected before this final run.
This evidence does not qualify the remaining trusted editor commands, replay,
desktop UI or original-game interchange.

## Trusted event-editor sessions and replay

`SinglePlayerGame.EventEditor` admits S03 editing at a settled human-input boundary
with editing mode enabled. It pins the world, holds command execution and other
editors, and excludes saving/stopping until Finish or Cancel. Every accepted edit
publishes a revision; the opening revision also identifies the session across
native checkpoints. Multiple trusted handles share the active session and its
services. Ordinary player and scenario clients gain no editing authority.

Owned inspections expose installed picker names, retained event strings and all
ten stored creation locations separately from the count. Declared native audio
choices preserve exact resource paths; classic wave drafts retain S03 normalization.
Cancel restores original event handles and retires added IDs. Disposal cancels an
open session. Finish first acknowledges clamping when needed, then validates and
publishes native bindings before attempting EVENTS output. Read, encoding or write
failure closes editing, reports failed output and retains accepted graph/media;
Loaded is unchanged.

Replay version 21 records typed drafts and results, CITY membership answers,
previous EVENTS bytes, publication outcomes and world/media hashes. Replay uses
the same port with recorded external inputs and does not open event files. Native
replay also works when recording begins after an earlier editing session. Existing
replay encodings remain unchanged when no event-editor inputs occur.

Five shared groups cover the admission/lifetime boundaries, ordinary and native
cold restore, successful/failed export, exact native audio choices, all typed
codec variants and audit tampering. This boundary adds no desktop event controls
and no Lua or browser changes. Remaining S03 desktop controls, broader M5
acceptance items and independent original-game interchange stay open.

Root formatting and verification pass; the Release build has zero warnings and
errors. The final native run passes 2,746 tests with the two existing platform
skips. Graph checks cover 44 projects; coverage accounts for 358 families and
2,693 shared groups. All seven final checks in
`build/test-results/m5-event-host-validation.json` pass; logs use
`m5-event-host-`. The first restricted build could not use MSBuild services and
was stopped before rerunning outside that sandbox. A test-fixture compile error
and the missing classic-encoding failure handler were corrected before the final
run. Unrelated map/rendering edits were preserved and are outside this commit.


## Desktop event controls and file adapter

The single-player world editor now offers an Events section through the explicitly
configured trusted port. Begin holds gameplay, saving, section changes and other
editing. All nine trigger forms and action parameter forms submit revision-bound
drafts; unknown CITY names need explicit acceptance. Selection changes, Cancel
draft and Reload discard unsubmitted input. Deletion has an Apply confirmation.
Closing the editor cancels the whole event session; Finish retains accepted edits
and reports classic export success/failure. A clamp notice requires another
Finish. Save availability now reflects the open event session in both owner and UI.

Installed picker choices retain the full S03 nominal domain. Creation exposes the
tenth stored location while retaining count nine. Text forms retain lines after
holes for native saving; classic output keeps S03's first-hole stop. Native audio
selection uses declared resources and exact paths, while classic filename drafts
keep their ten-character input/uppercase/extension behavior. Received-technology
actions select the correct stored trigger-receiver value.

The desktop adapter captures immutable working/search/home/scenario/language
context at Begin. CITY matching reads complete trimmed F03 lines with the
established classic comparison profile, never live city records. EVENTS/BAK use
the atomic native adapter without changing the process working directory. A
new integration regression exposed `TextReader.Open` converting a null section
into empty memory; the reader now preserves absence, with whole-file/fallback/
reuse tests. Output failure retains accepted native event text and closes editing.

The graphical editor probe drives all nine trigger forms, the action parameter
forms, restricted action availability, unknown-name confirmation, stale drafts,
clamping, ten-location backing, post-hole text, exact native audio, explicit
creation receiver, deletion/discard and whole-session/close cancellation. Real
native output preserves preamble/trailer and exact backup bytes. Screenshots
cover the event list, clamp notice, creation form at desktop/compact sizes and
encoding failure. These are cleanroom UI/storage/owner integrations, not
independent original-game interchange. The remaining M5 acceptance gates stay open.
The user workflow is documented in [the event-editor guide](event-editor.md).


The existing custom-rule ordinary-owner restriction is still an M5 follow-up:
`NativeSinglePlayerOwnerState` excludes scenario/event-bearing custom ordinary
worlds at capture and restore. Native scenario owners and non-custom ordinary
owners have edited-event persistence coverage; this UI work does not remove that
restriction or claim save support for the excluded combination.

A second follow-up is desktop media-archive closure after editing classic wave
filenames. `DesktopClassicGameplayContent` retains the resource set selected at
load; ordinary cold restore calls `ValidateEvents`, which rejects newly referenced
wave paths absent from that set. The new UI probe qualifies file export and native
resource selection, not recapture/publication of newly edited classic media or a
full desktop-file cold restore after such edits. Complete that live/save/restore
join before closing the event-editor acceptance gate.

Root and App formatting/verification pass, and both Release builds report zero
warnings and errors. The native suite passes 2,746 tests with two existing skips;
the final desktop editor probe passes all 549 checks. The compact creation check
now arranges the resized view before scrolling and proves Apply is reachable;
its final screenshot was visually inspected. Graph and coverage checks account
for 44 projects, 359 families and 2,693 shared groups. The validation receipt is
`build/test-results/m5-event-ui-validation.json`, with logs under `m5-event-ui-`.
These checks do not qualify the remaining media/save integrations above.
Unrelated map/rendering edits are preserved outside this commit.

## Desktop edited-media archive publication

Accepted event-editor Finish now prepares a replacement classic wave archive,
then publishes it to live content after the session closes. Both ordinary and
native scenario save callbacks read the current archive. Native recording follows
publication and retains prior lookup identities for earlier frames. Existing
bytes, missing-file observations and text stay immutable; only newly selected
classic paths are read. Native sound choices keep their exact package bindings.

Capture limits or read failures reject Finish while preserving its open session,
accepted drafts and prior archive. Stale or malformed Finish, cancellation and
clamp acknowledgement perform no capture. EVENTS text failure still retains
accepted media. Deleted sound actions retain their stored names but require no
active media lookup. The desktop owner now explicitly supplies its event port
alongside its media lifetime, replacing the global game-only factory.

`DesktopEventMediaChecks` covers real ordinary native-file save/load/resave after
source removal, both successful and failed EVENTS output, correction after a
failed capture, and a decodable authored PCM resource. Native-scenario checks use
a minimal no-task provider around the production resource wrapper and exercise
its archive callback, exact native choices, source-free restore/resave and isolated
desktop native replay. This does not qualify physical audio or Lua task envelopes.

The previous edited-wave follow-up is resolved for an unchanged scenario/home
media context. The audit also confirms a separate directory transition gap:
`ScenarioModeEditor` changes `files.ScenarioDirectory` on folder creation, while
existing desktop media retains its original directory. Rebind that live/save/
replay context and qualify folder transitions before closing the broader editor
gate. Custom-rule ordinary event saves and the remaining M5 inventory stay open.

Final root/App formatting and verification pass; both Release builds have zero
warnings/errors. The native suite passes 2,748 tests with two existing skips.
All 552 desktop editor checks and the existing single-player file probe pass,
including the explicit replay-environment byte assertion. Graph/coverage checks
cover 44 projects, 359 families and 2,693 shared groups. Logs and the validation
receipt use `build/test-results/m5-event-media-`; unrelated map/rendering edits
remain outside this commit. Fixture import, identity and setup errors found by
the first probe attempts were corrected before these final runs.

## Scenario-folder media context

The desktop scenario-mode port now uses a pure, revision-bound folder preview to
prepare the new directory's active classic wave lookups before mutation. Preview
shares the existing path/admission rules, excludes native audio bindings and does
not invoke filesystem services. Archive-limit failures leave the folder draft,
world, file context and previous resources unchanged. After accepted directory
publication the live archive changes even if mkdir or initial SCN output failed,
preserving S03's accepted prefix. Home fallback and old replay lookup identities
remain captured. Native sound package identities are unaffected.

The desktop owner explicitly supplies its scenario-mode port alongside the event
port and media lifetime. Direct desktop media and native replay use current
owner/file directory providers. Ordinary and native scenario save callbacks retain
the changed resource context; later event edits capture new filenames from that
folder. Source-free restore/resave and native replay cover the transition.

Tests drive both parent-present and missing-parent outcomes, actual S02 sound
selection without a physical device, stale/existing-folder rejection, archive
exhaustion before mutation, subsequent new-folder sound capture, and pure preview
with unchanged world, RNG and filesystem trace. The preceding directory-transition
follow-up is resolved for these single-player desktop paths. Custom-rule ordinary
event saves, other editors/hotseat work and the remaining M5 acceptance inventory
still require completion. These are contract-derived checks, not independent
original-game interchange evidence.

Root/App formatting and verification pass, and both Release builds report zero
warnings and errors. The final native run passes 2,749 tests with two existing
skips. All 556 desktop editor checks and the existing single-player file probe
pass. Graph/coverage checks cover 44 projects, 359 families and 2,693 shared groups.
Logs and the validation receipt use `build/test-results/m5-media-folder-`. The
first build's test storage-constructor error and review's empty-graph replacement
issue were corrected before the final run. Unrelated map/rendering edits remain
preserved outside this commit.


## Custom-rule classic scenarios and event saves

The former ordinary-owner admission guard no longer rejects classic scenario
flags or event catalogs solely because a custom rule bundle is selected. Exact
native capture/restore retains archived rules, live bindings, world/RNG, event
consumption and supported pending replies. Native scenario packages, declared
scenario variables and task/grant authority retain their dedicated profiles.
No checkpoint format changed.

Classic S01 startup now binds an explicitly selected custom bundle before F06
load effects and player selection. Rule-bound F06 manual saves, rotating
custom autosaves and their load/replay paths admit classic scenario and event
state, including event blocks without scenario flags. Desktop scenario startup
chooses the `.oc2save` extension for a custom selection; native manual saving
remains the primary desktop path for that owner.

Expanded shared regressions cover selected-human setup, invalid bindings before
scenario effects, consumed one-shot load events, scenario autosaves, empty event
blocks, rule-save replay and unanswered/accepted pending turn events through
exact restore. Desktop event and scenario-folder probes now run with both builtin
and custom rules. Their native files cold-load and resave after removal of source
files, including accepted EVENTS output failure and failed folder output. These
are authored cleanroom checks, not independent original-game interoperability.

The supplied SCENARIO/SCENARIOLOADED substitution mapping already matches S01,
ScenarioBriefingSetup and DesktopScenarioSetup: STRING0 is the name, NUMBER0 the
raw paradigm, STRING1 the converted current-turn date, and STRING2 the converted
maximum-turn date or directly formatted 2000. No briefing change was needed.

Browser product delivery and the remaining M5 acceptance gates stay open.

Root and App formatting/verification and both Release builds pass with zero
warnings/errors. The final native suite passes 2,749 tests with two existing
platform skips; four focused continuation groups also pass. The desktop editor
probe passes 560 checks, and the single-player file probe passes native cold
restore/resave, malformed admission, replacement failure and pending operation
cases. Graph/coverage checks pass for 44 projects, 359 families and 2693 shared
groups. Receipts use `build/test-results/m5-custom-events-*`. Initial test-fixture
failures were corrected: autosave testing must enter human play after loading,
and replay comparison at that boundary must not request a settled input
checkpoint. No production workaround was added. Existing rendering changes
remain untouched and outside this commit.


## S04 technology-rule drafts and classic output

`AdvanceRuleEditor` stages all 100 technology definitions independently of live
rules. Field changes report signed AI-value corrections, and renamed text admits
19 Unicode characters. Apply preserves semantic IDs and the existing Enabled
flags, publishes the names and six fields, relinks enabled advances through the
first prerequisites of disabled advances, and recounts enabled rows. It does not
rerun player research, technology grants, obsolescence or the F03 loader. Usage
rows read live unit/advance dependencies and names, preferring the first matching
prerequisite. Cancel discards unsubmitted work.

The declared editor input profile admits No/None and advance slots 0–99, epochs
0–3 and categories 0–4. Disabled chains are validated in unpublished tables using
the existing F03 normalization repair; a nonterminating chain rejects without
changing the live rules and leaves the draft open for correction. Enabled cycles
remain admitted. The caller must provide exclusive ownership and acknowledge
numeric corrections before accepting a draft.

`ClassicRuleWriter` emits exact S04 CIVILIZE rows with invariant signed numbers,
fixed F03 abbreviations, Windows-1252 and CRLF. Section replacement follows the
255-character text-mode scan, keeps the existing header and terminating separator,
and preserves unrelated source bytes. Missing sections/separators, unsafe token
names and unrepresentable text reject before any output publication. A writer
failure cannot undo an already accepted rule edit. RULES/BAK path selection,
filesystem replacement and their failure prefixes remain host integration work.

Five authored shared groups cover draft isolation, all-row publication, retained
Enabled flags, relinking and cycle repair, live usage, Unicode names, exact file
rows, actual F03 reimport and preserved section surroundings. F03 reimport can
recompute Enabled from prerequisites; S04 Apply deliberately does not. These are
cleanroom component checks, not independent original-game interoperability.
Trusted session admission, live rule identity/resource updates, save/replay,
desktop controls, nested asset editing and other S04 domains remain open.
Browser product delivery remains deferred; M5 remains active.

Root formatting and verification pass; the Release build has zero warnings and
errors. All five focused S04 groups pass, and the full native suite passes 2,754
tests with two existing platform skips. Graph/coverage checks pass for 44
projects, 360 families and 2698 shared groups. Receipts use
`build/test-results/m5-advance-rules-*`. No Lua machinery or desktop controls
changed in this component boundary; browser product work remains deferred.


## S04 RULES/BAK selection and native publication

`ClassicRuleFile` now prepares immutable CIVILIZE output with explicit source,
destination, backup and destination-kind metadata. Exact case-sensitive home
versus scenario directory equality follows S04. Home edits write only RULES.BAK;
a missing scenario file starts from home rules and preserves any stale scenario
backup; an existing scenario file supplies its own contents and rotates the prior
file into RULES.BAK. Missing source files, failed reads and malformed source
sections are distinct failures. Existing malformed scenario rules never fall
back silently to home. Language extensions cannot alias the backup or escape the
selected file name.

Accepted rule edits precede export and survive every preparation/output failure.
The prepared image owns bytes and paths, so later live rule changes do not alter
an accepted output. Its HomeBackup metadata remains available to the caller
when publication fails, for the required saving-to-backup notice. The caller
must retain exclusive ownership of this file context through publication.

`IExportFileStorage` extends the existing prepared-backup port with replacement
that changes only its destination. The native adapter stages, flushes and closes
before a single publication. Home output therefore preserves the original RULES
file and replaces only BAK; first-time scenario output leaves stale BAK alone.
This uses X01's safe staged replacement instead of truncating a live output or
changing the process working directory. Failed publication keeps the preceding
complete destination; backup changes need not form a multi-file transaction.
Existing event exports share the unchanged backup semantics and staging helper.

Three shared groups and four native-file tests cover destination selection,
read/preparation/output failures, accepted Unicode edits that fail classic export,
owned prepared bytes, retained backup failure prefixes, native filename aliases,
old readers, missing parents, blocked targets and staging cleanup. These are
authored storage/format checks, not original-game interoperability. Trusted
session admission, live rule identity/resource rebinding, save/replay and desktop
Apply/Cancel/warning/error controls remain required work. M5 stays active and
browser product delivery remains deferred.

Root formatting/verification and the Release build pass with zero warnings and
errors. Twelve focused rule/event file checks pass; the final full native suite
passes 2,761 tests with two existing platform skips. Graph/coverage checks pass
for 44 projects, 361 families and 2701 shared groups. Receipts use
`build/test-results/m5-rule-files-*`. No Lua machinery or graphical controls
changed, and existing rendering work remains outside this commit.

## S04 technology-rule host, native restoration and replay

`SinglePlayerGame.AdvanceRuleEditor` now issues a trusted host port over the S04
staged editor. Begin requires enabled editing mode and settled single-player
input; later inputs require the active session and latest revision. All handles
share that session and its captured file services. Open drafts hold player and
scenario commands, pumping, stopping, other editors and saves. Cancel and owner
disposal discard drafts and release the hold. This does not register a player,
developer-console or scenario command.

Inspection returns owned draft rows and captured output context. Usage keeps the
specified live-rule semantics. Raw field domains reject before enum conversion;
signed AI corrections produce one acknowledgment before Finish can proceed.
Disabled prerequisite cycles reject before mutation and remain repairable.
Successful Apply preserves Enabled, publishes all definitions and then attempts
RULES/BAK output. Read, encoding and publication failures close the editor while
retaining accepted rules. The home-backup notice remains available on failure.
No research, acquisition, treasury or RNG work is introduced by these edits.

Existing native owner envelopes already retain both initial and live rule tables.
Ordinary and native scenario restoration now has direct tests after these edits,
including a live Enabled flag intentionally unlike F03's recomputed result.
Replay v22 records requests, results, bounded source reads, output outcomes and
world/draft hashes. Playback drives the actual host port from recorded bytes and
never opens recorded paths. Both ordinary and native scenario recordings retain
accepted edits and reject altered outcomes, reads or hashes.

The initial `RuleIdentity` remains the replay admission identity. Native owner
restoration is exact, but this does not qualify external-rule F06 capsules or
autosaves after editing. Those paths still need live identity/resource rebinding
that respects the distinction between S04's retained Enabled and F03 reimport.
Home BAK output and failed output also cannot silently replace the original rule
selection. Desktop controls and warning/error presentation are the next separate
integration, alongside that save boundary; other S04 domains and independent
original-game interchange remain open. M5 stays active; browser delivery remains
deferred.

Root formatting and verification pass, and the Release build has zero warnings
and errors. All eleven focused rule/event host groups pass. The full native
suite passes 2,767 tests with two existing platform skips; graph and coverage
checks pass for 44 projects, 362 families and 2707 shared groups. Receipts use
`build/test-results/m5-advance-host-*`. One initial test incorrectly accessed a
disposed runtime; retaining the definitions before disposal corrected the test.
No Lua automation or graphical controls changed. Existing rendering work is
unchanged and excluded from this commit.

## Live rule definitions in F06 capsules

Accepted S04 edits now survive rule-bound F06 saves and autosaves independently
of successful RULES/BAK publication. OC2RULE2 and OC2SCN03 extend the ordinary and
packaged scenario envelopes with a canonical native definition carrier and live
identity. The initial selection identity remains separate, as in native owner
saves. Unchanged owners still emit the older formats, and old capsules retain
their matching-rule admission. No classic reserved bytes change.

On loading the new profile, source archives and definition hashes are checked,
behavior/hook/calculation providers bind against saved definitions, and the full
live identity is verified before gameplay construction. F06 installs the saved
table without F03 normalization, retaining S04 Enabled flags and accepted names.
World records and per-civilization leader customizations still follow F06.
Hotseat snapshots already contain their movement transform; restoration marks
that transform applied before N01 startup so it is not doubled again.

Manual saves, builtin and custom autosaves, subsequent capsule loads and native
owner restoration use the original/live identity distinction. Builtin autosaves
switch to `.oc2save` when rules change, retaining F04 rotation within that file
family. Repeated saves continue to carry the edited table, including after a
failed classic export or home-only BAK output. Explicit classic exports remain
ordinary F06 files. Capsule loading still uses fresh host-selected RNG seeds and
host-supplied classic text/content services; it is not a full native checkpoint
or standalone resource loader. Desktop format selection and captured replay
recognize the new scenario envelope.

Six shared groups cover edited ordinary/native-scenario capsules, changed external
rule values, preserved Enabled, repeat saves/autosaves, native owner restoration,
hotseat movement, numeric-hook and calculation binding, missing/changed provider
admission, malformed identity pairs and replayed save bytes. Legacy continuation
checks remain in the focused validation. These are authored integration checks;
independent original-game interchange and desktop rule-editor controls remain
open. M5 stays active, with browser product work deferred.

Root and App solution formatting/verification pass. Both Release builds have
zero warnings and errors. All six focused live-rule groups pass, and the final
full native suite passes 2,773 tests with two existing platform skips. Graph and
coverage checks pass for 44 projects, 363 families and 2713 shared groups.
Receipts use `build/test-results/m5-live-rules-*`. Initial test assumptions were
corrected to distinguish F06 readiness from the subsequent human-input boundary
required for normal-turn autosaves and native owner capture. No Lua interpreter
or graphical controls changed; the desktop change is format recognition, and no
new graphical acceptance is claimed. Existing rendering work remains unchanged
and outside this commit.

## Desktop technology-rule controls

The world editor now offers **Technology rules** for generated, loaded and
restored desktop owners. Begin captures an exclusive session over all 100
advances. Names and six fields stage independently; row navigation discards only
unsubmitted inputs, and usage lists show current live dependencies. Apply all
publishes the table and attempts native RULES/BAK output. Closing or Cancel all
discards the session and releases gameplay/save holds. The output language
comes from the active classic text context unless explicitly overridden.

The panel exposes numeric correction acknowledgment, stale-draft reload,
repairable disabled prerequisite cycles and both backup and output-failure
notices. Accepted edits survive encoding/output failure. The shared host and
continuation tests cover their subsequent native save, replay and F06 capsule
retention. Desktop checks exercise ordinary and packaged scenario owners,
including coexistence with Events, actual native backup files and controls in an
800×600 window. Delayed Avalonia text notifications are compared with accepted
draft values so programmatic normalization cannot leave Apply all disabled.

S01's existing briefing contract already matches the clarified SCENARIO and
SCENARIOLOADED slots: name, raw technology paradigm, current-turn date and end
date (direct year 2000 for zero maximum turns). The setup regression now also
asserts that authored and fallback paths reuse the prepared arguments unchanged.
No new scenario algorithm or resource-slot interpretation was needed.

These are authored specification and integration checks, not independent
original-game observations. Nested icon/asset editing, other S04 rule domains,
standalone native catalogs and original-game interchange remain open. M5 stays
active; browser delivery remains deferred.

Root and App formatting verification pass; both Release builds have zero warnings
and errors. The native suite passes 2,774 tests with two existing platform skips.
The desktop editor receipt passes all 562 recorded checks, including both rule
owners; final small-window and successful-output screenshots were inspected.
Graph and coverage checks pass for 44 projects, 364 families and 2714 shared
groups. Receipts use `build/test-results/m5-rule-ui-*` and
`build/test-results/m5-rule-ui/`. No Lua automation changes were made. Existing
rendering/documentation work remains unchanged and excluded from these commits.

## Improvement and wonder rule drafts and export

S04 improvement editing now has an owned 67-row draft with name, cost, upkeep,
prerequisite and expiry fields. Numeric edits clamp to 0…255; Apply retains
stable identities, limits names to 24 characters and publishes prerequisites
without F03 normalization. Only rows 40…66 publish expiry. Row 39 shows the live
first-wonder expiry instead of original private scratch, and Apply preserves
that live value even when its draft field changes. Cancel discards staged edits.
No building acquisition, upkeep charge, wonder-removal or other C08 operation
runs as part of Apply; subsequent existing queries use the changed definitions.

The classic writer now emits exact IMPROVE and all 28 ENDWONDER rows, including
the unchanged first-wonder expiry. A shared sequential replacement routine
preserves source bytes outside the registered sections and requires IMPROVE
before ENDWONDER with a terminating separator for each. Preparation rejects
missing/out-of-order sections and unrepresentable text before native publication.
`ClassicRuleFile.PrepareImprovements` uses the existing home backup, absent
scenario and scenario replacement paths. Accepted rule changes survive output
failure; home RULES remains unchanged.

Six authored groups cover all rows, Unicode/name limits, numeric corrections,
nominal reference rejection, preserved identities and first-wonder expiry,
independent drafts and cancellation. Existing maintenance and wonder queries
observe edits without immediate city/treasury/wonder-state effects. Exact output
reimports through F03, and replacement retains mixed line endings, surrounding
sections and opaque bytes. Prepared output checks cover all three destinations,
backup retention and failed writes/encoding. These are component and format
checks, not independent original-game interchange evidence. Trusted session
admission, native save/replay integration, desktop controls and nested asset
editing for this domain remain the next work; M5 stays active.

Root formatting and verification pass; the final Release build has zero warnings
and errors. All six focused groups pass, and the full native suite passes 2,780
tests with two existing platform skips. Graph and coverage checks pass for 44
projects, 365 families and 2720 shared groups. Receipts use
`build/test-results/m5-improvement-rules-*`. No optional desktop or Lua sources
changed, so this boundary makes no new graphical or browser acceptance claim.
Existing rendering/documentation work remains unchanged and excluded.

## Trusted improvement editing and continuation

The S04 improvement/wonder draft now joins a separately issued owner port for
ordinary and native-scenario games. It exposes owned rows and advance names,
identifies wonder/expiry-editability semantics, validates raw references before
narrowing and admits Begin only at enabled, settled editor boundaries. Revision
and session IDs reject stale requests; multiple handles share the active draft.

The draft holds world, technology and event editing, gameplay/scenario commands,
classic/continuation saving and native capture. Cancel and owner disposal discard
unpublished rows and release the hold. Numeric correction requires a second
Finish; no files or live rules change during its acknowledgment. Apply retains
the first wonder's expiry and publishes all other accepted fields before output.
Read, write and encoding failures close the draft with truthful retained-change
and home-backup outcomes. The active language selects the RULES extension.

Native owners and repeated ordinary/scenario F06 capsules retain the exact edited
table, including Unicode names after failed classic output. Shared file-context,
observed-output and replay storage types now serve both scalar editors. Replay
v23 adds improvement inputs and audits draft/world hashes and attempted output
bytes. Captured reads/outcomes drive real host operations without external file
access. Technology-only tapes retain their version 22 encoding; mixed tapes
exercise both editors and the common exclusive hold.

Seven added shared groups exercise both owner kinds, cross-editor exclusion,
player/scenario denial, stale/raw-input rejection, cancellation/disposal, clamp
acknowledgment, preserved first-wonder expiry, retained failed-output edits,
exact native and repeated F06 restoration, ordinary/native replay and tamper
rejection. Desktop improvement controls, nested icon/assets, other rule domains
and independent original-game interchange remain open. M5 remains active with
browser delivery deferred.

Root and App formatting/verification pass; both Release builds have zero warnings
and errors. All 14 focused technology/improvement host groups pass. The full
native suite passes 2,787 tests with two existing platform skips. Graph and
coverage checks pass for 44 projects, 366 families and 2727 shared groups.
Receipts use `build/test-results/m5-improvement-host-*`. This boundary changes
shared contracts and host/replay code, with desktop compilation verified; it
makes no new graphical acceptance claim. No Lua interpreter changes were made.
Existing rendering/documentation work remains unchanged and excluded.

## Desktop improvement and wonder rule controls

Generated, loaded and restored desktop owners now expose **Improvement and
wonder rules** in the world editor. The panel offers all 67 rows, initially
selects row 1, and stages names independently from cost, upkeep, prerequisite
and expiry fields. Ordinary improvements hide expiry. The first wonder displays
its retained expiry read-only with an explanation; later wonders allow changes.
Names and fields stay unpublished until Apply all, with explicit numeric
correction acknowledgment. Row navigation drops only unsubmitted input.

The exclusive session disables saving and scope changes. Cancel all and closing
the editor release it without changing live rules or files. Stale drafts require
reload. Delayed field notifications retain the latest availability gate, so they
cannot enable Begin while another editor owns the game. Native RULES/BAK output
reports both retained edits and the backup destination on failure. Generated,
ordinary-load, native-load and scenario-load factories all bind the new port.

Graphical checks drive ordinary and native scenario owners, including all three
content editor panels together. They exercise row/name retention, malformed
input, numeric correction, independent staging, hidden/read-only/editable expiry,
small-window scrolling, cancellation/close, stale draft reload and actual
IMPROVE/ENDWONDER backup output. Failed text encoding leaves accepted Unicode
names in the live table and preserves the previous backup. Neither gameplay nor
presentation RNG advances. First-wonder, small-window and failure screenshots
were inspected. Native saving and replay retain separate host evidence.

Nested icon/asset editing, remaining rule domains and independent original-game
interchange remain open. This is another desktop integration boundary; M5 stays
active and browser delivery remains deferred.

Root and App formatting/verification pass, and both Release builds report zero
warnings and errors. The final desktop receipt passes all 564 recorded checks,
including both improvement-rule owner cases. The native suite passes 2,787 tests
with two existing platform skips. Graph and coverage checks pass for 44 projects,
367 families and 2727 shared groups. Receipts use
`build/test-results/m5-improvement-ui-*` and `build/test-results/m5-improvement-ui/`.
No Lua interpreter changes were made. Existing rendering/documentation work is
unchanged and excluded from this commit.


## Unit-rule output and event-name propagation

S04's unit editor now has an output foundation. `ClassicRuleWriter` emits all
62 UNITS rows using signed-byte fields, truncating movement/HP division and
15 descending ability positions. It prepares complete Windows-1252/CRLF output
before replacing the selected section; unrelated bytes remain intact. The shared
RULES/BAK path supports home-only backup, new scenario and existing scenario
rotation, including explicit preparation/publication failures.

`ScenarioEventUnitNames` visits the four retained unit-name references in each
live event in order. Exact case comparisons and shared logical string identities
preserve alias effects and cascading renames. Safe bounded replacement never
changes numeric selectors, filters by active actions or compacts the pool.
Specification-derived cases exercise those behaviors and real S03 output;
all 62 nominal exported rule rows also reimport through F03.

This does not yet implement the unit draft or Apply orchestration. Retained
compatibility flags, event output before rule publication, trusted session
admission, native continuation/replay, desktop controls and nested icons/sounds
remain open. Upper unassigned ability bits currently belong to immutable Formats
input sidecars; their edited lifecycle needs integration before the unit editor
can claim full flag retention. Browser delivery remains deferred.

Root formatting and verification pass. The Release build has zero warnings/errors;
all five new focused groups pass, and the native suite passes 2,792 tests with two
existing platform skips. Project and coverage checks pass for 44 projects,
368 families and 2732 shared groups. Receipts use
`build/test-results/m5-unit-output-*`. No desktop controls or Lua runtime changed;
unrelated rendering/documentation work remains unchanged and excluded.


## Unit-rule drafts and Apply

`ClassicUnitRuleEditor` now stages all 62 rows, signed numeric loads, bounded
names and all 32 flag positions. Keeping this draft in Formats preserves the
architecture boundary: only named abilities enter gameplay tables, while owned
unassigned flag metadata accompanies the editor and its Apply result. Accepting
abilities clears all upper bits; cancelling that child retains the full word.
The imported RuleInput metadata is never mutated.

Numeric capture corrects values using the setup movement bound and HP maximum12.
Changing domains does not discard hidden holds/range; untouched unknown imported
role/domain bytes also survive. New choices require nominal values. Apply uses the live road
multiplier, reduces products to bytes and publishes every row without normalizing
advance references or rescaling existing unit damage/movement. Event renames run
first in ascending type order, retaining aliases and cascades. Changed events are
exported before any rule publication, regardless of Loaded; expected file/content
failures return a failed output outcome and publication continues. The host still
owns subsequent RULES output and truthful presentation of both results.

Specification-derived tests cover all rows, admission/cancel, full flag retention,
reopening from returned metadata, exact abilities replies, numeric boundaries and
real U02 reads after Apply. Existing event export and rule-output foundations are
used to check retained changes on later failure. Trusted session/desktop controls,
compatibility metadata lifecycle in native save/replay, nested assets and independent
original-game interchange remain open. M5 remains active; browser is deferred.

Root formatting/verification and the Release build pass with zero warnings/errors.
All 11 unit draft/output groups pass, and the native suite passes 2,798 tests with
two existing platform skips. Graph and coverage checks pass for 44 projects,
369 families and 2738 shared groups. Receipts use
`build/test-results/m5-unit-drafts-*`. No App or Lua implementation changed;
unrelated rendering/documentation work remains unchanged and excluded.


## Unit compatibility metadata lifecycle

Rule-input rebinding now preserves attached unassigned ability bits. Formats owns
live metadata tied to the RuleTables lifetime; fresh-game table replacement cannot
inherit it. Unit editor Apply publishes metadata together with its rule changes,
while Cancel leaves the live association unchanged. A present all-zero override
records intentionally cleared imported bits, distinct from absent metadata.

Native process versions3/4 append 62 upper-bit words after the existing process
payload. Versions1/2 remain unchanged when metadata is absent. Canonical definition
carriers preserve the same optional block; the definitions-only decoder rejects
metadata-bearing inputs rather than dropping the metadata. Ordinary/scenario F06
capsules keep their existing outer versions and restore both definitions and
metadata. Metadata-only edits select continuation autosaves even in builtin mode;
explicit classic export remains ordinary F06 output.

Specification-derived tests cover input copies, editor retention, fresh lifetimes,
corrupt/truncated metadata, versioned process round trips, ordinary/scenario/hotseat
continuation, repeated saves, source override rejection, native owners and existing
save/gameplay replay. The unit-edit session port and replay command are still open,
as are desktop controls, nested assets and independent original-game interchange.
M5 remains active and browser delivery remains deferred.

Root formatting/verification and the Release build pass with zero warnings/errors.
All 17 unit editor/output/metadata groups pass, and the native suite passes 2,804
tests with two existing platform skips. Graph and coverage checks pass for 44
projects, 370 families and 2744 shared groups. Receipts use
`build/test-results/m5-unit-metadata-*`. No App controls or Lua runtime changed;
unrelated rendering/documentation work remains unchanged and excluded.


## Unit-rule session and replay

The trusted unit-rule port now owns an exclusive revision/session draft for all
62 rows, including retained upper ability bits. It validates raw choice domains
before narrowing, captures language and both output contexts, and acknowledges
numeric corrections before Apply. Other editors, gameplay and saves remain held
until Apply or cancellation; disposal cancels an open draft. A zero road multiplier
rejects Begin without inventing divided movement values.

Apply propagates stored event names in ascending unit order, reconciles native
media bindings and attempts EVENTS output before publishing unit rules. RULES
output follows. Both results are reported independently, and file failures retain
accepted changes. Unchanged native wave filenames preserve declared sound bindings;
a changed shared filename uses classic fallback. Native saves retain event aliases,
selectors and accepted bindings, while F06 continuation retains edited rules and
stored event text.

Replay v24 records both external-output streams and world/draft/media hashes.
Mixed technology/improvement/unit tapes replay through the real ports without
external file access. Earlier tapes retain their own versions. The retained-memory
budget now also includes improvement-editor payloads, matching recorder accounting.
Specification-derived tests cover admission, correction, flags, cancellation,
ordered output and independent failures, language/zero-road handling, native media,
continuations, mixed replay, tamper detection and both source-byte budgets.

Desktop unit controls, nested assets and independent original-game interchange
remain open. M5 remains active; browser delivery remains deferred. This boundary
changes no App controls or Lua runtime. The supplied scenario-briefing slot mapping
was already represented in S01, implementation and fallback regression tests.

Root formatting/verification and the Release build pass with zero warnings/errors.
All nine new unit-host groups pass; the complete native suite passes 2,813 tests
with two existing platform/opt-in skips. Graph and coverage checks pass for
44 projects, 371 families and 2753 shared groups. Receipts use
`build/test-results/m5-unit-host-*`. Unrelated rendering/documentation changes
remain unchanged and excluded from this commit.


## Desktop unit-rule controls and renamed media

**Edit world… → Unit rules** opens all 62 types with prerequisite/obsolescence,
role/domain and eight numeric fields. Names and fields stage independently. Domain
selection changes holds/range visibility without clearing either value. The abilities
child offers all fifteen named positions; Accept replaces the staged set and Cancel
retains it. Switching rows discards only unstaged inputs. Cancel all or closing the
editor discards the session, including an open abilities child. Corrections require
acknowledgment before Apply. Gameplay and saving stay held while editing.

Generated, loaded and restored desktop owners now attach the unit-rule port.
The adapter writes RULES using captured qualified paths and EVENTS in its captured
scenario context. Feedback distinguishes each output failure, retained accepted
changes and home RULES.BAK output. The panel remains scrollable in small windows.

A read-only, admitted Finish preview clones the event collection and applies unit
renames in order, preserving aliases and cascades without touching live state.
Matching declared native sounds are excluded from classic capture. The adapter
captures resulting classic wave identities before Apply, rejecting capture failures
while leaving the draft open. Accepted Apply publishes the prepared archive even
when EVENTS or RULES output fails, so native saves and replay retain the new media.
Stale requests, cancelled drafts and correction notices do not capture media.

Graphical checks use actual ordinary/native owners and native files; media checks
include oversized inputs, shared unit/wave names, independent output failures,
source removal and cold save/restore. These are specification-derived checks,
not independent original-game interchange evidence. Nested asset editing and the
remaining M5 gates stay open; browser delivery remains deferred.


Root/App formatting and verification pass, as do both Release builds with zero
warnings/errors. The native suite passes 2,813 tests with two existing skips.
All 568 graphical editor checks pass; 1,621 compiled source hashes match the
current checkout. Graph and coverage checks pass for 44 projects, 372 families
and 2753 shared groups. Current receipts use `build/test-results/m5-unit-rule-ui-*`
and `build/test-results/m5-unit-rule-ui/`. Earlier S03 unit-editor receipts retain
their historical scope. Unrelated rendering/documentation work is unchanged and
excluded; no Lua runtime changes require browser maintenance tests here.


## Terrain-rule drafts and classic output

Terrain-rule editing now stages all 33 stored rows and exposes the documented
31-choice mapping, omitting resource rows13 and24 from the picker. All rows keep
signed basic fields. Nine numeric controls correct to 0…127; new work-result,
transformation and government choices use their specified domains. Untouched
imported bytes remain representable. Names retain stable identities with bounded
publication. Resource-row auxiliary drafts are inert, and Apply preserves live
resource work state while replacing base-row work definitions. No tiles, regions,
units or city calculations are changed as a side effect.

TERRAIN encoding writes exact base/resource rows using the shared F03 abbreviation
table, signed-byte decimals and classic text encoding. Prepared section replacement
preserves unrelated bytes and uses the existing home/new/existing RULES/BAK paths.
Failures leave already accepted rule changes in place. These outputs reimport
through F03 in specification-derived tests; they do not establish independent
original-game interchange.

Eight new shared groups cover mapping, exhaustive byte loads, Apply/Cancel,
correction/admission, live W04 reads, exact text, re-import and output failures.
Trusted terrain-rule sessions/replay, desktop controls and nested assets remain
open. M5 remains active and browser delivery remains deferred.

Root formatting/verification and the Release build pass with zero warnings/errors.
All eight terrain-rule groups pass; the full native suite passes 2,821 tests with
two existing skips. Graph and coverage checks pass for 44 projects, 373 families
and 2761 shared groups. Receipts use `build/test-results/m5-terrain-rules-*`.
No App or Lua implementation changed; unrelated rendering/documentation work
remains unchanged and excluded.

## Terrain-rule session ownership and replay

The trusted terrain-rule port now owns an exclusive revision/session draft for
ordinary and native scenario games. Its inspection includes all 33 stored rows,
the 31 selectable rows and government names. It rejects omitted rows and checks
raw result/government integers before narrowing them. Other editors, gameplay,
saving and stopping remain held until Cancel or accepted Finish. Multiple handles
share the active draft; disposal cancels it. Numeric correction requires a separate
acknowledgment before publication.

Apply publishes basic fields and base-terrain work without changing tiles, units,
cities, events or RNG state. Resource work remains untouched. Unedited imported
signed bytes and transformation=ImproveInPlace survive even though newly chosen
values use the nominal picker domains. Invalid or absent base work rejects before
acquiring the editing hold. Captured language and file context drive RULES/BAK
output, and read, write or encoding failures retain accepted definitions and close
the draft with a truthful failure result. Exact definitions survive native owner
restoration and repeated F06 continuation saves.

Replay v25 records terrain requests, results, captured file inputs/outcomes and
world/draft hashes. Playback uses the real trusted port without external files,
including cancellation, correction notices, mixed technology/terrain edits and
accepted output failures. Tampered audits, unrecorded file reads/writes and terrain
tags in older versions reject. Retained-file accounting includes terrain inputs.
Older rule-only tapes keep their existing version selection.

Eight new shared groups cover admission, publication, continuation, ordinary and
native replay, codec budgets, imported state and language selection. Successful
export cases use authored named terrain definitions because the general generated
game fixture leaves terrain names blank; invalid classic names still produce
truthful output failures. These remain specification-derived tests, not independent
original-game observations. Desktop terrain controls and nested assets remain
open, alongside the remaining M5 inventory. Browser delivery stays deferred.

Root formatting/verification and the Release build pass with zero warnings/errors.
All eight terrain-host groups pass; the full native suite passes 2,829 tests with
two existing skips. Graph and coverage checks pass for 44 projects, 374 families
and 2769 shared groups. Receipts use `build/test-results/m5-terrain-host-*`.
No App or Lua implementation changed; unrelated rendering/documentation work
remains unchanged and excluded.

## Desktop terrain-rule controls

**Edit world… → Terrain rules** now stages names and all nine numeric fields for
the 31 offered terrain/resource rows. The picker omits stored rows13 and24 while
preserving their publication. Base rows expose irrigation, mining, transformation
and both government thresholds. Work-result choices change field visibility
without clearing values; resource rows hide auxiliary controls and retain their
live work definitions. Staging a name rebuilds the row list and all three result
selectors while retaining pending selections and numeric input. Field staging
preserves a pending name. Row navigation discards only unstaged input.

Imported signed bytes are displayed as loaded. Non-nominal government values and
transformation=ImproveInPlace appear as retained choices; Apply without field
staging preserves them. To stage fields on such a row, choose nominal replacements
explicitly. Numeric correction requires review and a second Apply. Cancel all or
closing discards the entire rule session, while stale input requires Reload.
The shared hold disables gameplay, saving and other editor sections.

Generated, loaded and native-restored desktop owners attach the terrain port.
Native RULES/BAK output uses the captured language and directory. Home output
reports the backup destination; encoding failure preserves accepted live edits
and the prior complete backup. Desktop controls have no immediate map, city or
RNG effects beyond accepted rule publication.

Actual Linux graphical checks exercise ordinary and native scenario owners,
including both omitted row boundaries, hidden-field retention, renamed result
lists, imported values, stale edits, cancellation, correction notices and
small-window Apply access. Native file checks verify home preservation, surrounding
source bytes and truthful encoding failure. The small-window and failure captures
were visually reviewed. These authored checks do not establish independent
original-game interchange. Nested asset editing and the remaining M5 inventory
remain open; browser delivery stays deferred.

Root and App formatting/verification and Release builds pass with zero
warnings/errors. The native suite passes 2,829 tests with two existing skips.
All 570 desktop editor checks pass, and all 1,630 distinct compiled source hashes
match the final checkout. Graph and coverage checks pass for 44 projects,
375 families and 2769 shared groups. Receipts use
`build/test-results/m5-terrain-ui-*` and `build/test-results/m5-terrain-ui/`.
No Lua implementation changed. Unrelated rendering/documentation edits remain
unchanged and excluded.

## Tribe-rule text and source-tail retention

S04 GOVERNMENTS and CARAVAN output now writes current government names, generic
titles and commodities with the specified padding and commas. LEADERS consumes
21 source rows through the F03 reader and writes installed leader names, color,
style and signed traits. It preserves each source row's clamped gender and exact
remaining custom-title suffix; it does not substitute the live selected gender or
serialize a new set of title overrides. Custom-name markers use their stored
leader text rather than an arbitrary civilization's local names.

The shared RULES section engine now supports source-consuming writers. Tribe
replacement follows GOVERNMENTS, LEADERS, CARAVAN order and begins each separator
scan after the writer's consumed rows. Outer bytes remain unchanged; absent or
out-of-order sections, missing separators and short leader sources reject before
publication. Prepared output uses the existing home/new/existing RULES/BAK
selection and owns its bytes independently of subsequent live edits.

Seven new shared groups cover exact text, title tails, source consumption, invalid
input, F03 re-import and file publication. They include the F03 254-character read
window, empty and repeated title tails, retained raw suffix bytes, invariant signed
values, long names with minimum padding, and failed publication. These authored
checks do not establish original-game interchange. Tribe drafts, CITY rewriting,
cosmic editing, host/replay/desktop integration, nested assets and the remaining
M5 inventory stay open. Browser delivery remains deferred.

Shared name validation now permits the F03 blank marker, semicolons, @ and
surrounding spaces. These are emitted literally; F03 applies its normal token
trimming on re-import. Commas, line breaks, NUL and control-Z still reject as
structural characters. This corrects the earlier writer restriction that caused
blank installed terrain names to fail export. Existing named terrain fixtures
remain useful deterministic inputs; their earlier validation scope is unchanged.

Root formatting/verification and the Release build pass with zero warnings/errors.
All seven focused groups pass; the full native suite passes 2,836 tests with two
existing skips. Graph and coverage checks pass for 44 projects, 376 families and
2776 shared groups. Receipts use `build/test-results/m5-tribe-output-*`.
No App or Lua implementation changed. Unrelated rendering/documentation edits
remain unchanged and excluded.

## Tribe drafts and CITY name rewriting

S04 tribe drafts now load the first matching civilization in slots 1–7 even when it is dead,
with name queries for displayed plural/adjective and the current city style.
Unmatched tribes use installed leader values. Draft snapshots own their contents;
Cancel discards changes. Newly staged fields require the offered style 0–3 and
trait 0–2 choices without a clamp notice. Imported signed styles/traits remain
visible and survive Apply unchanged when left unstaged.

Apply repeats the civilization lookup, publishes all installed leader styles and
traits, and changes the first matching civilization's style. Government names,
generic male/female titles and commodity names publish with their existing stable
identities. Installed leader names/custom titles and separate tribe definition
defaults remain retained. This avoids narrowing a live signed16 style into a
byte-valued default. X01 owned text replaces the original unterminated title
scratch; government/title drafts admit 14 characters and commodities 9. Native
process round trips retain the resulting installed values, and existing RULES
output reads them.

CITY preparation captures raw local plural names separately from displayed draft
names and repeats the first-owner lookup. Its text writer uses ordered,
case-insensitive prefix matching, exempts STOP headers, admits an empty matching
prefix and consumes 255-character text-mode chunks. Replaced chunks become an
uppercase staged header; other physical bytes remain unchanged. Prepared output
distinguishes same-home skips, absent scenario files and replacement. Directory
comparison remains case-sensitive. X01 staged publication preserves the previous
complete file on failure and leaves unrelated CITY.TMP files alone.

Six new groups exercise these drafts and file effects. A composed failure case
performs CITY output, accepts tables despite failure, then attempts RULES output;
accepted rules remain after either output failure. These are specification-derived
checks, not independent original-game observations. Trusted session/replay and
desktop integration, cosmic editing, nested assets and the remaining M5 inventory
stay open. Browser delivery remains deferred.

The next host integration must extend or otherwise qualify F06 continuation for
edited installed leader scalars. Its current rule capsule carries definitions and
unit flags, while tribe edits deliberately retain definition defaults separately.
The process round-trip check here establishes native process retention only; it
does not establish classic-capsule retention of these edits.

Root formatting/verification and the Release build pass with zero warnings/errors.
All 13 focused tribe groups pass; the full native suite passes 2,842 tests with two
existing skips. Graph and coverage checks pass for 44 projects, 377 families and
2782 shared groups. Receipts use `build/test-results/m5-tribe-drafts-*`.
No App or Lua implementation changed. Unrelated rendering/documentation edits
remain unchanged and excluded.

## Installed tribe parameters in F06 continuation

Ordinary version 3 and scenario version 4 capsules now retain all 21 installed
tribe city styles and personality traits when they differ from definition
defaults. The new block has exactly 105 bytes: signed16 style and three signed8
traits per row. It does not change classic save records or encode VM/task state.
Older capsules keep their prior version selection and remain readable.

Capture now examines installed rules as well as definitions and unit metadata.
Scalar-only drift triggers builtin `.oc2save` autosaves even when initial/live
rule identities remain equal. Single-player, native scenario and both hotseat
loaders restore the parameters before content callbacks and F06 effects.
Repeated capsule saves and native-owner restoration retain them; explicit
classic exports remain ordinary F06 images with their rule-content dependency.

A regression check exposed a government 0 title reload defect. The existing
captured-definition loader represented tribe titles with classic override triples,
where zero terminates the list. It now restores government 0 directly from the
captured definition, preserving the tribe title after a generic title rename.
All other F06 gender/name/custom-marker/cursor restoration remains in place.

Seven groups cover signed parameter capture, actual editor changes, ordinary and
custom owners, scalar-only autosaves, scenario capsules with unit metadata,
ordinary/doubled hotseat and native scenario hotseat. They exercise native resaves,
repeat capsule loading, older envelope versions and malformed admission before
content effects. The twelve prior live-definition/unit-metadata groups also pass.
These remain authored contract/regression checks, not independent original-game
interchange evidence. This closes the scalar-capsule gap noted in the prior
checkpoint; trusted tribe commands, replay and desktop controls remain open,
alongside cosmic editing, nested assets and the rest of M5. Browser is deferred.

Root formatting/verification and the Release build pass with zero warnings/errors.
The 19 focused continuation groups pass, and the full native suite passes 2,849
tests with two existing skips. Graph and coverage checks pass for 44 projects,
378 families and 2789 shared groups. Receipts use
`build/test-results/m5-tribe-continuation-*`. No App or Lua implementation changed.
Unrelated rendering/documentation edits remain unchanged and excluded.

## Trusted tribe-rule sessions and replay

The separately issued tribe port now stages all 21 tribe styles/personalities,
seven government names and generic title pairs, and sixteen commodity names on
ordinary and native scenario owners. Begin captures the file language/directories
and holds gameplay, other editors and saving. Raw choices reject before conversion;
untouched imported values remain retained. Stale input, whole-session cancellation
and disposal follow the existing owner lifecycle. No player/scenario capability
implicitly grants access to this trusted editor.

Finish captures raw local CITY mappings before changing live rules, attempts CITY
output, accepts the tables even if that output fails, then attempts RULES output.
Results distinguish skipped home CITY, absent files, success and failure, with a
separate RULES result and home-backup indication. Failures close the accepted
session without rollback. The established ASCII case profile is used for CITY;
unavailable comparisons report output failure. The lower-level writer still
accepts an explicitly supplied comparison profile. Desktop controls remain open.

Replay version26/tag27 carries the request/result and separate CITY/RULES read
and publication records, plus world/process and draft hashes. Replayed commands
use captured bytes and outcomes without filesystem access. Both file payloads
count toward codec and recorder retention budgets. Existing tapes preserve their
version selection. Native scenario replay covers both successful and failed CITY
writes and rejects altered file hashes and read records.

Eight groups cover admission and exclusive holds, ordinary/native publication,
CITY-before-Apply ordering, independent failures, accepted native/F06 save/load,
mixed ordinary replay, native scenario replay, codec budgets and imported/language
inputs. Native CITY tests resume from a directory distinct from home; fresh entry
correctly exercises the home skip. These are authored contract/regression cases,
not independent original-game interchange evidence. Tribe desktop controls,
cosmic editing, nested assets and the remaining M5 inventory stay open; browser
is deferred.

Root formatting/verification and the Release build pass with zero warnings/errors.
All eight tribe-host groups pass; the full native suite passes 2,857 tests with
two existing skips. Graph and coverage checks pass for 44 projects, 379 families
and 2797 shared groups. Receipts use `build/test-results/m5-tribe-host-*`.
No App or Lua implementation changed. Unrelated rendering/documentation edits
remain unchanged and excluded.

## Desktop tribe-rule controls and file feedback

Desktop generated, loaded, scenario and restored owners now attach the trusted
tribe editor. The panel groups tribe styles/personalities, government names and
generic titles, and commodity names. It preserves independent pending inputs
across groups, identifies groups with unstaged changes, and requires staging
before Apply. Row navigation discards only that row's unstaged input. Signed
imported choices remain visible and survive Apply unless explicitly replaced.
All seven governments, fourteen titles, sixteen commodities and twenty-one
tribes are available; tribe plural/adjective names remain display labels.

The shared hold disables gameplay, saving, editing-mode changes and other editor
scopes. Cancellation and closing discard the draft; stale input requires reload.
Accepted output reports RULES and CITY independently, including the home BAK/CITY
skip, absent CITY, rewritten CITY and either or both file failures. Accepted rule
changes remain live after failed output. Native file operations use captured
qualified paths without changing the process working directory.

The graphical probe exercises ordinary and native scenario owners, including
real scenario-folder transitions and actual CITY/RULES files. It covers nominal
selectors, invalid name lengths, imported signed values, pending inputs across
groups, rename/field independence, row discard, cancellation/close, stale reload,
mutual holds and 800×600 Apply access. Native output preserves old leader-title
tails and home RULES; failed encoding preserves the previous backup. Screenshots
of imported values, titles, small-window controls and independent failure notices
were inspected. These are authored contract/regression checks, not independent
original-game interchange evidence. Cosmic editing, nested assets and the other
M5 acceptance inventory remain open; browser/cross-platform delivery is deferred.

The Linux graphical harness passes all 572 checks. Its build receipt matches
all 1,645 distinct compiled source files (3,405 recorded entries). Receipts use
`build/test-results/m5-tribe-ui-*` and `build/test-results/m5-tribe-ui/`.
Root and App formatting/verification and Release builds pass with zero
warnings/errors. The full native suite passes 2,857 tests with two existing
skips. Graph/coverage checks pass for 44 projects, 380 families and 2797 shared
groups. No Lua implementation changed. Unrelated rendering/documentation edits
remain unchanged and excluded.

## Cosmic staged output and retained source comments

S04 COSMIC output now writes all twenty-two named staged parameters in classic
order, right-padding decimal values to width8 and retaining each source chunk's
first-semicolon suffix. It reads at most127 text-mode characters per row,
collapses input CRLF and emits output CRLF while preserving raw comment bytes.
Long physical lines can therefore supply multiple parameter rows. Missing
comments emit the specified `(null)` without a newline. EOF repeats the last
successful chunk; first-read EOF stops without inventing incoming backing.

The enclosing section replacement resumes its separator scan at the writer's
consumed source position. It preserves unrelated bytes and later duplicate
sections, rejects missing sections/separators, and prepares a complete image
before file publication. `PrepareCosmic` reuses the existing home/new/existing
scenario RULES/BAK policy through a shared image-preparation helper. Failed
publication retains previous files. Source reads and later draft replacements
do not alter the prepared bytes.

Unlike the other rule editors, cosmic output does not publish draft values to
live rules or run F03 normalization. A staged odd food-box row count exports
unchanged; a later F03 load makes it even. Six groups cover exact values/padding,
comments and raw bytes, newline/chunk boundaries, retained EOF/missing-comment
behavior, admission, actual F03 re-import and prepared file outcomes. These are
authored contract/regression cases, not independent original-game interchange.
Cosmic resource/default loading, draft controls, trusted host/replay and desktop
integration remain open, alongside nested assets and the remaining M5 inventory.
Browser delivery stays deferred.

Root formatting/verification and the Release build pass with zero warnings/errors.
The full native suite passes 2,863 tests with two existing skips. Graph/coverage
checks pass for 44 projects, 381 families and 2803 shared groups. Receipts use
`build/test-results/m5-cosmic-output-*`. No App or Lua implementation changed.
Unrelated rendering/documentation edits remain unchanged and excluded.

## Cosmic resource defaults and named drafts

The cosmic draft now keeps two immutable parameter snapshots: the running game's
saved values and the selected resource's loaded defaults. Named parameter edits
clamp at every S04 bound before byte conversion. Editing food-box rows does not
repeat F03's even-number correction. Finish returns the staged export snapshot
and closes; Cancel only closes. Neither operation has a live-table publication
path. Closed drafts reject further edits and repeated completion.

`ClassicCosmicDraft.Load` uses the real F03 reader and cosmic loader for resource
selection, language fallback, parsing and normalization. It leaves loaded defaults
unpublished, preserving the live parameters while retaining reader workspace and
resource effects. DEBUG/EDITCOSMIC lines are trimmed and associated with named
parameters through Formats' explicit classic order. Reading stops below three
bytes or after twenty-two descriptions. Long physical lines split at F03's window;
EOF/read failure retains its empty-line/closed-stream behavior without invented
labels. Missing resources and early numeric EOF stop. A missing final numeric row
follows the existing backed token cursor rather than a new row-count policy.
Normal and failed loads close their owned stream while retaining workspace state.

Six draft groups cover resource/live separation, fallback/language and read limits,
description stops, missing resources and numeric read boundaries, all field bounds,
immutable captures, cancellation/completion and composed successful/failed export.
The twelve cosmic draft/output groups pass in a focused run. These are authored
contract/regression cases, not independent original-game interchange evidence.
Trusted host holds, command/replay integration and desktop controls remain open,
alongside nested assets and the rest of M5. Browser delivery stays deferred.

Root formatting/verification and the Release build pass with zero warnings/errors.
The full native suite passes 2,869 tests with two existing skips. Graph/coverage
checks pass for 44 projects, 382 families and 2809 shared groups. Receipts use
`build/test-results/m5-cosmic-draft-*`. No App or Lua implementation changed.
Unrelated rendering/documentation edits remain unchanged and excluded.

## Trusted cosmic sessions and resource-aware replay

Ordinary and native scenario owners now expose a separately issued cosmic editor
port. Begin validates mode, revision, request shape and language, then acquires
the shared gameplay/save/editor hold before opening RULES or DEBUG. It captures
the scenario/home directories and language. Failed preparation, including
unexpected resource exceptions, releases the hold; an alias cannot reenter Apply
from a resource callback. No player/scenario capability implicitly grants this
trusted port.

Inspections expose all twenty-two saved/default rows for audit, with absent
descriptions marking unavailable choices. Only described parameters admit edits;
full-width integers clamp before narrowing. Cancel and disposal discard drafts.
Finish exports the staged values through the captured file context and closes
on success or failure, retaining the home-backup notice. It never publishes
cosmic parameters to live rules. Complete world/process images and RNG states
remain unchanged through successful/failed output. Reopening reloads defaults
from the resource, including F03's separate food-box normalization.

Replay version27/tag28 records requests/results, RULES/DEBUG resource reads and
failures, RULES output attempts/outcomes, world/process hashes and all draft rows.
The cosmic file-output record allows eight reads for F03 fallback attempts;
older tags retain their two-read limit. Replay uses captured bytes/outcomes
without filesystem access. Source limits and both codec/recorder retention
budgets include resource payloads even when the draft is later cancelled.

Seven groups cover ordinary/native admission and mutual holds, held resource
reads, failed preparation and alias reentry, missing/short descriptions, raw
clamping, cancellation/disposal, output failures, reload behavior, language and
imported live values. Mixed ordinary and native scenario tapes replay actual
ports, reject altered reads/results/draft/world/output hashes, and preserve older
version selection. These remain authored contract/regression cases, not
independent original-game interchange. Cosmic desktop controls, nested assets
and the remaining M5 acceptance inventory stay open; browser is deferred.

Root formatting/verification and the Release build pass with zero warnings/errors.
All seven focused cosmic-host groups pass; the full native suite passes 2,876
tests with two existing skips. Graph/coverage checks pass for 44 projects,
383 families and 2816 shared groups. Receipts use `build/test-results/m5-cosmic-host-*`.
No App or Lua implementation changed. Unrelated rendering/documentation edits
remain unchanged and excluded.

## Desktop cosmic rule controls and generated content home

Desktop generated, loaded, scenario and restored owners now attach the cosmic
editor. Its controls load defaults from RULES/COSMIC and labels from
DEBUG/EDITCOSMIC, display saved live values and bounds, and offer only described
rows. Whole-number input stages through the host's clamps, with corrected values
shown immediately. Navigation discards only unstaged input; stale edits require
reload. Shared holds pause gameplay, saving and other editors. Cancel and closing
discard the draft. Export reports success/failure and home RULES.BAK routing,
then closes without changing live cosmic parameters. Missing descriptions report
preparation failure; short or empty resources retain their available choices and
allow export of loaded defaults.

Generated desktop games also now pass the actual selected content directory into
the session's resource home. Previously this context used the autosave directory,
so rule editors could resolve the wrong RULES file when content and saves were
separate. Autosaves retain their independent destination. Existing hosts that omit
the new optional home retain their prior fallback. Native continuations preserve
the recorded home; existing saves are not silently migrated.

One shared group covers distinct directories, fallback, early invalid-path
rejection, native restore and replay. Two actual Linux desktop cases cover
ordinary and native scenario owners, all twenty-two choices, saved/default
separation, odd-food loading versus staging, invalid/clamped input, navigation,
stale reload, cancellation/close, mutual holds, small-window export access,
native BAK output/failure and short/empty descriptions. World/process bytes and
both RNG states remain unchanged. These are authored contract/regression cases;
independent original-game interchange, nested assets and the remaining M5
acceptance inventory remain open. Browser/cross-platform delivery stays deferred.

Root and App formatting/verification and Release builds pass with zero warnings
or errors. The focused directory regression passes; the full native suite passes
2,877 tests with two existing skips. All 574 desktop graphical checks pass, and
normal/small/failure captures were inspected. The graphical source audit matches
1,658 distinct sources across 3,418 entries with no mismatches. Graph/coverage
checks pass for 44 projects, 385 families and 2817 shared groups. Receipts use
`build/test-results/m5-cosmic-ui-*` and `build/test-results/m5-cosmic-ui/`.
No Lua implementation changed. Unrelated rendering/documentation edits remain
unchanged and excluded from this checkpoint.


## Staged unit sound routing and prepared WAV replacement

S04 sound selection now reads the unit-rule draft's attack, domain, range and
abilities. Attack zero disables every role before identity checks. Test/custom
units precede missile/domain rules; aircraft expose the specified attack, bomb,
crash and sputter identities; naval/land orders also expose the large explosion.
Signed imported attack/range values remain distinct from field-editor clamps.
Fixed unit identity controls the mapping even after renaming, without requiring
a live unit or touching world state. Closed drafts reject sound inspection.

Formats maps all thirty-five selected identities to P10's exact filenames.
Prepared output owns the selected bytes, requires the scenario SOUND entry and
writes only the chosen resource. It does not create the folder, select a home
fallback or rotate backups. X01's staged replacement keeps prior complete bytes
on failure and supports choosing the current destination as the source. Accepted
sound output is independent of parent-rule Apply/Cancel. WAV decoding and import
limits belong to the future host; the file adapter copies resource bytes exactly.

Five shared groups cover routing, priority, signed/staged values, filename mapping,
owned preparation, admission and failure/cancellation boundaries. Three native
cases cover case aliases, decodable byte-exact WAV output, retained readers,
unrelated files, same-source replacement and missing/non-directory/colliding
paths. These are authored contract/regression cases, not original-game evidence.
Trusted sound host/replay, media capture/preview, desktop controls, image assets
and the remaining M5 acceptance inventory remain open. Browser stays deferred.

Root formatting/verification and the Release build pass with zero warnings or
errors. All five focused shared groups and three native sound-file cases pass;
the full native suite passes 2,885 tests with two existing skips. Graph/coverage
checks pass for 44 projects, 386 families and 2822 shared groups. Receipts use
`build/test-results/m5-unit-sound-*`. No App or Lua implementation changed.
Unrelated rendering/documentation edits remain unchanged and excluded.


## Trusted unit sound child commands and replay

Ordinary and native scenario owners now issue a separate trusted sound-editor
port. It exists only as a usable child of an active unit-rule draft; it does not
implicitly grant player or scenario-script authority. Inspections read staged
fields/abilities and names. Session/revision checks, offered-slot validation and
the supported WAV decoder run before external file access. Selected input is
owned bytes, not a path granting read authority, with a 32 MiB per-input bound.

The child uses the parent's captured scenario directory and shared hold. A
successful replacement changes only the selected sound file; folder/output
failures report failure without closing the parent. Accepted attempts advance
revision, including output failures. Parent and child aliases cannot mutate
through file callbacks. Unexpected failures invalidate recording but release the
reentry guard; the parent remains cancellable. Cancelling the parent discards its
rule draft and preserves successful sound output. Disposal revokes the port.

Replay version28/tag29 records selected bytes, directory lookup outcome, output
attempt/result and complete world/process and parent-draft hashes. Both recorder
and codec budgets include payload bytes even when an attempt fails or rejects.
Ordinary/native replay consumes those records without filesystem reads/writes.
A host callback can publish successful replacements into isolated in-memory
media at the recorded point; failed writes produce no callback. Desktop captured
media must preserve initial bytes separately from later replacements when this
callback is wired, so earlier replay frames cannot observe later sound content.

Six groups cover ordinary/native admission, staged routing, holds, failure and
reentry prefixes, cancellation/disposal, mixed successful/failed ordinary tapes,
native tapes, ordered publication callbacks, corruption rejection, version gating
and retention budgets. These are authored contract/regression cases. Desktop
resource mutation/cold restoration, preview and controls, original-game
interchange, image assets and the remaining M5 gates remain open. Browser stays
deferred.

Root formatting/verification and the Release build pass with zero warnings or
errors. All six focused sound-host groups pass; the full native suite passes
2,891 tests with two existing skips. Graph/coverage checks pass for 44 projects,
387 families and 2828 shared groups. Receipts use
`build/test-results/m5-unit-sound-host-*`. No App or Lua implementation changed.
Unrelated rendering/documentation edits remain unchanged and excluded.

## First captured sound inputs in desktop native replay

The scenario briefing clarification was checked against S01 §3 and the existing
implementation. Both classic sections use STRING0=name, NUMBER0=raw technology
paradigm, STRING1=current-turn F04 date and STRING2=end date, with direct 2000
formatting when maximum turns is zero. The fallback reuses the same prepared
arguments. No specification or implementation correction was needed.

Desktop native replay previously exported the latest captured wave resources.
That would make an earlier frame hear a later unit-sound replacement. Recording
now seeds a separate first-input capture at its first supported checkpoint.
Later resource publications contribute new lookup identities while existing
bytes and captured absences remain unchanged. Publications before the checkpoint
remain part of its initial state. Both source lookups and captured resources use
the same bounded wave collector; cumulative count/byte overflow invalidates
replay export without undoing accepted live work.

Seven desktop probe checks exercise absent source directories, repeated/replaced
inputs, preserved missing observations, owned exported arrays and aggregate
count/byte limits. The existing actual native recording case now publishes
changed resources and verifies that the environment retains original bytes and
absences before source-free replay. These are authored regression checks, not
original-game observations. Wiring successful sound commands into live media,
ordered replay publication, cold save/restore and preview/UI remains open.
Browser remains deferred.

Root and optional App formatting/verification pass. The desktop Release build
passes with zero warnings or errors; all five existing S01 setup groups pass.
The complete desktop editor probe passes 581 checks, including the new capture
cases and actual isolated native replay. Build identity matches all 1,666 distinct
source paths across 3,426 entries. Graph/coverage checks pass for 44 projects,
387 families and 2828 shared groups. Receipts use
`build/test-results/m5-replay-wave-inputs-*` and
`build/test-results/m5-replay-wave-inputs/`. No Lua implementation changed.
The full native suite was not repeated for this desktop-only change; its last
sound-host result remains recorded above. Unrelated rendering/documentation edits
remain unchanged and excluded.


## Desktop unit sound resources, cold continuation and native replay

`SinglePlayerDesktopGame.UnitSoundEditor` now binds a separate trusted child port
on generated, loaded and restored desktop owners. Successful output prepares a
bounded immutable resource replacement before the native write, then publishes
it to live media and existing save callbacks. Parent cancellation retains the
accepted WAV. Missing SOUND and native write failure after preflight preserve the
previous captured bytes and report the sound output failure independently.

The preflight resolves captured reads against the directory entry being replaced.
It covers case spellings, relative/dot paths, directory aliases and leaf-link
chains, including captured absences. Replacing a symlink entry updates reads
through that entry without changing its former target's capture. Distinct files
with the same basename remain separate. The preparation never rereads WAV bytes
or creates directories; count/byte failures occur before publication.

Desktop native replay captures the affected path list for each successful output.
OC2ENV02 extends the existing environment with bounded ordered lists; environments
without sound writes retain OC2ENV01. The engine's version28 sound input already
owns output bytes. Initial WAV inputs remain frozen while the callback applies
new samples at each recorded sound input, without native path lookup or writes.
Capture and playback both reject missing/unconsumed publication evidence.

Three new native cases cover alias replacement, leaf-link/target distinctions,
preflight limits and cold resource encoding. The desktop probe exercises actual
ordinary and native owners, stale inputs, parent cancellation, repeated writes,
missing directories, post-preflight write failure, save callbacks, cold resave
and native replay after source removal. Direct replay checks verify the decoded
samples change in order and reject wrong destinations, unused output records,
unknown paths and duplicates. These are authored regression/contract cases,
not independent original-game or physical audio-output observations.

Preview and UI controls remain next. Ordinary generated/loaded replay capsules
still need their media integration; their existing materialized-content profile
is separate from native owner replay. Independent original-game interchange,
other editors and the full M5 acceptance inventory remain open. Browser remains
deferred.

Root and optional App formatting/verification pass. Both Release builds finish
with zero warnings or errors. All 12 focused native resource tests pass; the full
native suite passes 2,894 tests with two existing skips. The complete desktop
editor probe passes 583 checks. Its build identity matches all 1,668 distinct
source paths across 3,428 entries. Graph/coverage checks pass for 44 projects,
388 families and 2828 shared groups. Receipts use
`build/test-results/m5-unit-sound-media-*` and
`build/test-results/m5-unit-sound-media/`. No Lua implementation changed.
Unrelated rendering/documentation edits remain unchanged and excluded.

## Ordinary replay media and semantic startup paths

Generated, ordinary loaded and graphical setup recordings now use version-3
capsule profiles. `DesktopReplayStartup` freezes the allowlisted F03 text and
selected F06 save while retaining the real home/source identities. Accepted
editor output during recording therefore reaches the selected content folders.
Replay resolves those identities against captured bytes and memory storage;
it never opens or recreates the original content or save folders. Premade maps
retain their existing fixed private materialization and recorded pattern clock.

The required OC2OMD01 media resource retains the initial gameplay text context,
first wave bytes/absences across publications and ordered successful sound alias
lists. Capture binds the completed media resource into the initialization hash.
Playback applies exact audited sound bytes at each successful input and rejects
missing, mismatched or unused publications. Native and ordinary codecs share the
same alias-list validation; OC2ENV01/02 behavior is unchanged. A Boolean selection
binds the presence of explicit rules, so missing custom archives cannot fall back
to built-in rules. Existing capsule budgets and ordinary scenario/alternative
exclusions remain; native ordinary checkpoint recording is still open.

The new probe runs 14 actual startup combinations: built-in/custom rules across
generated presets, home/child/outside classic loads and random/custom/premade
wizard setup. Each records event media and two sound replacements, cancels the
parent unit draft, verifies the real output file, deletes source folders, and
reproduces the exact saved output from the capsule. It also checks frozen startup
ownership, aliases, independent read cursors and invalid publication metadata.
Only five allowlisted original text filenames are read, with hashes in the
receipt; maps, waves and behavioral expectations are authored regression inputs.
These checks are not independent original-game or physical audio evidence.

Building the optional replay launcher exposed a stale linked-source list in
`RuleHookWorkloads`. The probe now references the desktop assembly, with explicit
friend access and complete assembly identity reporting/verification. Its lock
adds the already pinned desktop dependencies. A seven-city classic smoke run
passes generation, load, pure queries and one AI round; the workload validator
accepts its current source identity. No Lua implementation or execution policy
changed, and historical performance results retain their recorded scope.

Root, App and Desktop.Automation formatting/verification pass. All three Release
solution builds finish with zero warnings/errors. The desktop editor suite passes
583 checks. The ordinary probe passes its 14 startup combinations plus the frozen
startup check. Both graphical receipts match 1,671 distinct source paths across
3,431 entries. The real optional launcher passes 24 generated, 35 custom-loaded
and 45 custom-premade rejection/output checks (104 total), including missing or
malformed media, sound publications and startup paths. Its Python manifest parser
now recognizes the existing scenario-presence byte in replay versions 7 and later.
Graph/coverage checks pass for 44 projects, 389 families and 2828 shared groups.
Receipts use `build/test-results/m5-ordinary-replay-*`. All 49 protected unrelated
files remain unchanged and excluded from this commit.

Sound preview and controls are next. Image assets, other editors, native ordinary
checkpoint recording, independent interchange evidence and the full M5 acceptance
inventory remain open. Browser delivery remains deferred.

## Desktop unit sound controls and preview

The unit-rule panel now opens a sound child for the selected staged row. It
requires row/name changes to be staged first and offers exactly the six S04 roles
that have effect identities. The inactive unit fields are hidden while the child
is open, with parent Apply held. File selection owns bounded bytes and validates
WAV decoding; preview and discarding the selection do not publish anything.
An explicit replacement uses the captured row/session/revision through the
existing audited child port. Accepted output survives child close and parent
Cancel, while a failed write reports its outcome without discarding earlier sound
resources. The normal single-player game view wires the port for ordinary and
native owners.

`IUnitSoundPreviewSource` revalidates the staged inspection before any source read.
The desktop adapter previews retained captured bytes when known, otherwise reads
the selected effect's bounded scenario WAV with home SOUND fallback. A present
but invalid scenario override reports an error rather than falling back. Selected
file previews use their already owned decoded samples. Preview calls the existing
presentation-media provider directly, leaving game options, RNG and editor
revision untouched; it introduces no gameplay or replay input. Stop, close,
reload and visual detachment cancel pending work. An operation generation prevents
late picker or playback completion from affecting a reopened child.

The graphical probe drives actual controls and trusted ports on ordinary and
native owners with authored picker/media replies. It covers staged role routing,
scenario/home and retained-resource preview, malformed WAVs, explicit replacement,
missing folders, stale selection and preview, parent Cancel, delayed picker/audio
completion, Stop/close/detach cancellation and 800×600 access. Complete game-view
checks also verify the nested sound controls are connected. Screenshots were
visually inspected. These are regression and decoded-sample checks; they do not
claim physical audio output or independent original-game compatibility.

Final root/App formatting and verification pass. Root, App and
Desktop.Automation Release builds complete with zero warnings/errors. The full
editor suite passes 635 checks and exits cleanly; the ordinary replay matrix
passes all 15 checks, including its 14 generated/loaded/wizard combinations.
Both receipts match 1,674 distinct source paths across 3,434 entries. The checks
also caught and corrected invalid WAV errors escaping the preview handler and
stale parent row labels after closing the child. Graph/coverage checks pass for
44 projects, 389 families and 2828 shared groups. Receipts use
`build/test-results/m5-sound-controls*`. All 49 protected unrelated files remain
unchanged and excluded. No Lua implementation changed.

Image editing and the remaining desktop M5 inventory stay open, together with
independent interchange and final integrated acceptance. Browser remains deferred.


## Indexed asset sheets

The shared Formats layer now owns all twelve S04 §9 source-sheet layouts,
nominal picker domains, family identities and §11 bulk import traversal. It
preserves the unused terrain/flag picker cells and the 63rd unit sprite. Owned
indexed sprites retain logical classic palette slots and a transparency key.
BMP/GIF import reuses the bounded independent sheet decoder, applies the file
index offset and imports only the available palette entries in slots 10…201;
the remaining initialized palette is retained. Extraction normalizes source
color9 to transparent7 without mutating the loaded sheet.

Sheet painting clears each live sprite's own extent, then draws the chosen
keyed backdrop and sprite with sheet clipping. It preserves surrounding source
regions and supports explicit unit shield-marker output. BMP encoding follows
P03's fixed headers, bottom-up pixels, palette offset and reserved system colors,
with the documented deterministic zero repair for reserved palette bytes.
Publication and file replacement remain caller responsibilities.

Six shared specification-derived groups exercise cell boundary vectors, split
layouts and coast ordering, bulk traversal/omissions, independently authored
BMP/GIF inputs, palette retention and input ownership, malformed files, keyed
composition, live dimensions, clipping, shield markers and exact BMP bytes.
These are codec tests, not independent original-game observations. Pixel-editor
staging/tools, family-level live publication, desktop controls, resource/save/
replay integration and independent original-game interoperability remain open.

Validation: root Release build and formatting/verification pass with no build
warnings or errors. The full native suite passes 2,900 tests with the two existing
platform/audio skips. The graph checker covers 44 projects; the coverage ledger
covers 390 families and 2,834 shared groups. Logs use
`build/test-results/m5-asset-sheets-*`. All 49 protected unrelated file hashes
remain unchanged. Browser delivery remains deferred.

One pixel-editor contract question remains: S04 §10 supplies encoded surface
colors `0x109` and `0x107` for OK, and Appendix A explicitly forbids inferring
raw9→7 without P03. P03 currently does not define that decoding. The question
has been sent to the contract owner; it does not affect §11's explicitly defined
raw imported-sprite conversion or the sheet codecs above.


## Accepted asset families and sheet publication

`ClassicAssetFamily` now retains the accepted sprites in each original sheet
family, independent of copies held by an outer draft. Bulk import prepares and
publishes only the selected mode's live cells, preserves all unit offsets and
performs no file write. Initial unit loading scans the last marker4 in each
border; valid marker row63 starts at zero and has no exported sprite. P03's
EDITORPT backdrops are extracted with color9 intact, unlike imported sprites.

Family composition follows S04's actual writer scopes and order: technology
icons alone, buildings/wonders plus cursor/explosions, complete cities/flags/
miscellaneous art, both terrain families and all63 units with shield markers.
It paints live dimensions and each required backdrop, preserves unrelated source
regions and the loaded palette, and returns a separate sheet. Pixel-overlap
vectors establish epoch-major technology, paired city variants and interleaved
terrain resource order without synthetic callback traces. Land improvements
use their own height under X01's documented repair.

`ClassicAssetFile` tries scenario BMP, scenario GIF and home GIF, retaining
fallback diagnostics and rejecting an unusable final source. It prepares owned
BMP bytes for direct `IExportFileStorage.ReplaceAll` publication. It does not
remove the old destination first, produce a GIF/backup or change process cwd.
Accepted sprites survive source and output failures. Native tests exercise
case-alias replacement, frozen prepared output and a missing destination after
preparation while preserving accepted art and archived input.

Six additional shared groups cover publication/ownership, marker/backdrop
semantics, writer scope/order, fallback and output failures; two native tests
cover actual storage. These remain implementation/specification tests, not
independent original-game interchange. Trusted desktop asset ports, pixel
controls, live resource refresh and save/replay continuation are still open.
The encoded-color question for pixel-editor OK remains pending.

Validation: root formatting and verification pass; the Release build has zero
warnings/errors. All twelve focused asset groups and both native file tests
pass. The full native regression suite passes 2,908 tests with two existing
platform/audio skips. The 919 checked compiled source hashes match the current
working tree. Coverage accounts for 391 families and 2,840 shared groups; the
project/lock checker covers 44 projects. All 49 protected unrelated hashes are
unchanged. Logs use `build/test-results/m5-asset-families-*`; browser delivery
remains deferred.


## Source-pixel editing drafts

`ClassicPixelEditor` now stages source pixels without changing accepted family
sprites or files. It implements S04's fixed-point line path and omitted endpoint,
dots, captured stroke colors, outside/reentry behavior and all three clipped
brushes. Raw replace and the three-pass swap retain their special palette0/1
semantics. Undo swaps keyed images and marker state: palette254 holes preserve
current pixels rather than restoring a whole array unconditionally. Markers are
separate from sprite pixels and clamp only through the marker tool.

The caller supplies unit/tile backdrops and an explicit shared
`ClassicPixelColors` owner. Palette picks, previous swatches, eyedropper and
transparent selections retain their ordering and the remembered paint tool.
Closing a draft preserves those shared swatches; a fresh owner starts from the
documented defaults. The nominal API requires an actual left/right button for
stroke input, excluding the original buttonless unproduced-color path.

Single import normalizes the picked cell and changes only working pixels/key,
without changing the initial editor extent or refreshing undo. After a separately
accepted family bulk import, refresh retains the old extent and marker state,
and uses the live target's own keyed image for undo. Cancelling that draft leaves
the accepted bulk family untouched. The preview snapshot owns its pixels.

Eight shared groups use explicit pixel vectors for forward/reverse/descending
lines, endpoint omission, dots/reentry, held colors, brushes/clipping, raw color
tools, keyed undo, swatch ordering, markers/backdrops, fixed-extent imports,
accepted bulk publication/cancellation and invalid/closed input. These are
specification-derived state tests, not desktop controls or original-game evidence.
`Snapshot` is preview-only: the unresolved S04 `0x109`→`0x107` decoding still
prevents adding pixel-edit acceptance. Desktop controls/ports, live resource
refresh and durable asset continuation/replay remain open.

Validation: root formatting/verification pass and the Release build reports zero
warnings/errors. All eight focused pixel groups pass; the full native suite
passes 2,916 tests with two existing platform/audio skips. The 921 checked
compiled source hashes match current files. Coverage accounts for 392 families
and 2,848 shared groups; project/lock checks cover 44 projects. All 49 protected
unrelated file hashes remain unchanged. Logs use
`build/test-results/m5-pixel-drafts-*`; browser delivery remains deferred.


## Accepted graphics continuation

`ClassicAssetSnapshot` and `ClassicAssetArchive` now own accepted family pixels,
full live dimensions, transparency keys, the initialized palette, editor
backdrops and all 64 unit-marker rows. Mutable family copies cannot alter an
archive or its canonical identity. OC2GFX01 is a bounded native component,
separate from original BMP output, which can clip large live sprites and omits
marker row63. It validates complete live-cell sets, canonical ordering, palette
and marker values, dimensions, presence flags, checksum and aggregate pixels
before accepting a candidate. The 8 MiB pixel budget counts each serialized
occurrence even when the in-memory sprites share a reference.

OC2GRC02 carries nonempty accepted graphics through desktop resource saves;
empty archives retain the exact OC2GRC01 encoding. Folder changes, extra wave
capture and prepared sound replacement retain graphics unchanged. Ordinary
media preserves the initial archive. OC2ENV03 freezes it when native recording
starts, includes it in the services identity, and stays within the existing
64 MiB replay environment limit. A later graphics resource mutation explicitly
invalidates recording until graphics commands have ordered audited inputs;
it cannot silently produce a replay that drops the change.

Four new shared groups cover all-family round trips, immutable ownership,
malformed encodings and cumulative budgets. Native resource tests check source-
free restoration and subsequent media/folder updates. Desktop probe coverage
joins ordinary and native owner cold-load/resave, ordinary replay media and an
actual native recording/replay after source removal. These checks qualify
retention of initial accepted graphics; they do not establish live rendering,
editor authority, new graphics-edit replay or original-game interoperability.
Pixel-edit acceptance still awaits the encoded-color clarification. Trusted
asset ports, desktop controls, resource refresh and final M5 integration remain
open; browser delivery remains deferred.

Validation: root and App formatting/verification pass. Root, App and
Desktop.Automation Release builds report zero warnings/errors. All four focused
archive groups and 14 native resource tests pass; the full native suite passes
2,922 tests with two existing platform/audio skips. The desktop editor probe
passes 646 checks, including source-free graphics restoration and native replay;
the ordinary replay probe passes all 15 checks. Both desktop receipts verify
1,687 distinct compiled source paths (3,447 entries), and the three root test/format
assemblies verify 924 source entries. Coverage accounts for 393 families and
2,852 shared groups; project/lock checks cover 44 projects. All 49 protected
unrelated file hashes remain unchanged. Logs and receipts use
`build/test-results/m5-asset-archives-*`. These are cleanroom integration checks;
original-game interchange and browser delivery are not qualified by them.


## Asset import picker workflow

`ClassicAssetImport` now joins S04 §11 source-file admission to the existing
pixel drafts and accepted families. It checks the case-insensitive family
prefix, odd/even terrain digit and whole-path BMP-before-GIF rule before decoding.
Decoded pixels and the initialized/imported palette remain owned after the input
file or caller buffers disappear; the source SHA-256 is retained. It initially selects
cell zero and permits all offered source cells, including terrain 11–21 and
flags 16–17 that have no corresponding live bulk target.

Pixel `BeginImport` restores the remembered paint tool before the chooser, so
cancellation and load failure leave marker/eyedropper mode correctly. Single
acceptance changes only the open pixel draft, retaining its initial extent,
markers and old undo. Confirmed bulk import updates the complete mode
selection, refreshes the explicitly supplied current live target (independent of
the selected source cell), retains markers and closes the picker. Those accepted
sprites survive outer cancellation and graphics-resource serialization. A declined
confirmation leaves both drafts/live sprites unchanged. Cursor advertises no
bulk action; its direct invocation retains the specified empty loop and common
refresh/close tail. Invalid or closed targets reject before mutation. The safe
prepared-selection profile retains the old preview on invalid source selection.

`ClassicAssetImportFile` adapts native separators and case-aware file resolution,
bounds the selected file to 4 MiB before allocating its buffer, and closes the
stream before returning the picker. It does not write a sheet or reopen the file
on later selection/publication. Shared and native tests cover authored BMP/GIF,
path/type admission, immutable inputs, actual pixel outcomes, cancellation,
missing/malformed/oversized files and resource restoration after source deletion.
These helpers do not grant host authority or enable desktop controls. Parent
session admission, live graphics publication/rendering, ordered edit replay,
pixel OK color decoding and independent original-game interchange remain open.

Validation: root formatting/verification pass and the Release build reports zero
warnings/errors. All five focused import groups and both native file tests pass;
the full native suite passes 2,929 tests with two existing platform/audio skips.
The Formats, Platform.Native, FoundationCases and Base.Tests compiled-input
records verify 1,048 source entries. Coverage accounts for 394 families and
2,857 shared groups; project/lock checks cover 44 projects. All 49 protected
unrelated file hashes remain unchanged. Logs use
`build/test-results/m5-asset-import-*`. No desktop controls, Lua interpreter or
browser delivery changed in this boundary.


## Trusted rule asset selection

`SinglePlayerGame.RuleAssets` now issues an `IRuleAssetSource` query bound to its
owner. Each request identifies the advance/unit/improvement/terrain parent,
its active session and current revision, selected rule row, action and chooser
reply. It admits only an open parent outside its publication callbacks. Staged
technology category/epoch and staged names supply the result; file paths remain
the parent's captured context. A rename, field change, sound publication,
cancel, replacement parent or owner disposal invalidates the earlier request.
The existing parent retains gameplay/save exclusion. Pure queries neither
publish a revision nor touch world/RNG, files, replay or script/player authority.

`ClassicAssetRouting` covers technology, all live unit sprites, improvement and
miscellaneous ICONS selections, city styles/sizes/variants and city miscellaneous
choices, base/resource terrain, connected forest, rivers/mouths, coasts and
terrain miscellaneous. Invalid replies reject instead of clamping. The rule
source excludes improvement-row-zero icons, noneditable terrain rows and the
extra unit sprite beyond the 62 editable rules; those distinctions do not remove
legitimate offered import cells. Resource rows use the separate resource columns
rather than the unused sheet column. Connected forest choices are available.
Connected Hills/Mountains choices explicitly remain unavailable: P03 §5 loads
Hills at y=199/bank 32 and Mountains at y=265/bank 48, while S04 §11 assigns
those editor banks to Mountains and Hills respectively. A clarification request
is pending; no guessed target is admitted. Base Hills/Mountains icons remain
available. This also needs resolution before connecting edited overlays to the
existing map-art loader.

`ClassicAssetKind` and `ClassicAssetTarget` live in Base so Contracts and Formats
can share the selection without a frontend dependency on engine types. Existing
OC2GFX01 numeric kinds are unchanged. Inspections retain the parent's marker row
separately from the routed source cell; they do not dereference marker backing,
including for technology rows beyond 63. Pixel entry/acceptance still requires
its own valid marker handling and the pending encoded-color resolution.

Six shared groups check routing and actual ordinary/native parent integration,
including staged values, immutable results, invalid and stale requests, shared
trusted handles, callback exclusion, closed/replaced parents and disposal.
City routing is a data helper only; standalone city-asset browser authority,
child mutation ports, live resource/rendering publication and ordered graphics
replay remain open, as do desktop controls and final M5 qualification.

Validation: root and App formatting/verification pass. Root, App and
Desktop.Automation Release builds report zero warnings/errors. All six focused
routing/source groups pass; the full native suite passes 2,935 tests with two
existing platform/audio skips. Seven affected library/test compiled-input records
verify 1,768 source entries. Coverage accounts for 395 families and 2,863 shared
groups; project/lock checks cover 44 projects. All 49 protected unrelated file
hashes remain unchanged. Logs use `build/test-results/m5-asset-routing-*`.
This validates trusted selection and compilation of its consumers, not graphical
asset editing or original-game interchange. Browser delivery remains deferred.

## Desktop unit import resources and replay

The trusted all-unit import command now binds to generated, loaded and restored
single-player desktop owners. It uses accepted UNITS data when available;
otherwise it reads the first usable scenario BMP, scenario GIF or home GIF
within the input byte limit, using P03's mode-0 initial palette. Merely reading
the source does not publish it. Accepted imports replace the owned resource
archive, reach map presentation and native saves, retain other families and
survive parent cancellation. No source sheet is written. Generated replay
owners now expose the same current graphics provider as ordinary owners.

Desktop ordinary/native journals match explicit publications to v29 import
frames, including successful identical imports. General resource refreshes
must retain the current graphics. Untracked changes invalidate capture even
if later restored. Captured source archives must match the preceding accepted
state; before the first accepted import, only missing UNITS may be initialized.
Replay applies owned archives in command order and verifies this chain without
opening source paths. Existing initial-resource envelope versions remain valid;
the frames already own the required import data. Legacy ordinary profiles
without captured media cannot carry these new commands.

Regression coverage includes ordinary/native cold saves, missing and oversized
sources, failed and identical imports, resource retention after cancellation,
and source-free playback. The ordinary matrix interleaves sound and graphics
publications across generated, loaded and wizard paths with builtin/custom
rules. Direct journal checks reject missing, extra, mismatched, unannounced,
restored and forged publications. Interactive import controls, pixel acceptance,
other asset families and independent original-game interchange remain open;
this boundary does not complete M5. Browser delivery remains deferred.

Validation: root/App formatting and verification pass. The root, App and
Desktop.Automation Release builds pass with zero
warnings/errors. The native suite passes 2,942 tests with two existing
platform/audio skips. The desktop editor probe passes 726 checks and the
ordinary replay matrix passes all15 checks. Compiled inputs match the checkout:
1,874 entries across seven affected project receipts, and 3,465 entries covering
1,705 distinct paths in each desktop probe. Coverage and graph checks retain
396 families, 2,870 shared groups and 44 projects. All49 protected unrelated
file hashes remain unchanged. Logs use `build/test-results/m5-unit-asset-desktop-*`.

## Desktop all-unit image controls

Unit rules now offer an image-import child. It captures a chosen local UNITS
BMP/GIF within 4 MiB, preserving the full classic path used for filename/type
admission. The preview service checks the captured parent/revision and uses the
current accepted palette, or a bounded initial UNITS source read. Previewing
does not initialize accepted resources or issue a recorded command. All 63 cells
are offered, including the extra unit sprite, and the indexed preview preserves
initialized colors outside the imported range and the normalized transparency key.

Import all requires a separate confirmation, then submits the existing audited
command. The selected preview cell does not replace the current live target or
reduce the bulk operation. Declining, discarding or closing retains accepted
images. Parent cancellation also retains accepted imports while releasing the
gameplay/save hold. Closing, parent cancellation and visual detachment cancel
pending chooser work and prevent late completions from changing a reopened view.
The confirmation explains that native saves retain these images; classic save
files alone do not carry the archive.

Ordinary and native scenario controls are exercised with authored picker input,
including full-game-view wiring, staged names, exact preview pixels, confirmation,
stale revisions, repeated selection and cancellation, pending completions and
small-window access. Seekable and nonseekable input checks bound file capture
and verify ownership. Screenshots are implementation checks. This delivers the
all-unit import child; single-image pixel acceptance, remaining pixel tools,
other asset-family controls and independent original-game interchange remain
open. Browser delivery remains deferred.

Validation: root/App formatting and verification pass. App and
Desktop.Automation Release builds report zero warnings/errors. The desktop
editor probe passes 775 checks and the ordinary source-free replay matrix
passes all 15 checks. Both probe receipts match the current checkout across
3,469 compiled entries and 1,709 distinct source paths. The preview/confirmation
screens were inspected at 680×600. Coverage and graph checks retain 396 families,
2,870 shared groups and 44 projects; all 49 protected unrelated file hashes are
unchanged. Logs use `build/test-results/m5-unit-asset-controls-*`. No portable
gameplay or Lua interpreter implementation changed at this boundary.

## Accepted city graphics presentation

`MapArtSelection.ApplyAccepted` now layers CITIES alongside UNITS in the desktop
map. The S04 family order is translated to the renderer's interleaved wall
variants for all 48 city bodies. The 16 bright/dark flags, fortification, fortress
and airbase sprites also use their accepted pixels. Occupied airbases retain
owner-specific primary/secondary recoloring. Conversion keeps each sprite's
exact transparency key, initialized palette and full live extent.

S04 bulk imports do not refresh marker offsets. City population and flag anchors,
and civilization label/shield colors, therefore remain from the selected baseline
art; absent overrides use stock defaults. The accepted archive conveys sprite
replacement, not a new city-anchor/color mutation. The existing owner refresh
path restores baseline art when a family is removed and reapplies current city
graphics when returning from a canceled candidate. The separately edited map
renderer implementation is untouched.

Shared checks cover every city and flag mapping, retained custom anchors/colors,
occupied-airbase placeholders, exact transparency, oversized live sprites and
combined city/unit archives. The desktop probe founds a city through the actual
command and verifies its drawn pixels through refresh, removal, canceled-candidate
recovery, cold native-save restoration and resaving after source deletion.
These are specification-derived and implementation regression checks. City
editing ports/controls, other sheet presentation, pixel acceptance and independent
original-game interchange remain open; M5 and browser deferral are unchanged.

Validation: root/App formatting and verification pass. Root, App and
Desktop.Automation Release builds report zero warnings/errors. Both focused
accepted-art groups pass; the full native suite passes 2,943 tests with two
existing platform/audio skips. The desktop editor probe passes 784 checks.
Seven affected project receipts match 1,880 compiled entries; the desktop probe
matches 3,471 entries across 1,711 distinct source paths. Coverage and graph
checks account for 396 families, 2,871 shared groups and 44 projects. All 49
protected unrelated file hashes remain unchanged. Logs use
`build/test-results/m5-city-graphics-*`. These results do not establish
original-game interchange or qualify city editing authority.

## Shared rule-linked bulk import authority

`IRuleAssetImporter` now admits confirmed S04 §11 bulk imports under current
advance, improvement, terrain and unit rule-editor sessions. It uses the existing
staged target queries, so a technology's category/epoch chooses its image and
parent rows cannot be substituted for source cells. Accepted imports replace
only the selected kind's bulk sprites, preserve other kinds sharing the sheet,
other families, markers and backdrops, and survive parent Cancel. No source path
is opened and no sheet file is written. The command checks bounded image input,
complete captured archive state and aggregate pixel capacity before publication.

Shared guards exclude reentry from asset callbacks and the four parent commands.
Source failures return a truthful rejection; unexpected publication failures
invalidate recording. Recorder budget exhaustion leaves accepted effects intact
and refuses capture. Ordinary and native replay v30 capture the resolved target,
source read, result, output identity, world/process and parent draft. Replay can
deliver complete owned replacement archives to an isolated in-memory consumer.
The unit-only v29 command and wire format remain available unchanged.

Cursor single-image acceptance and connected Hills/Mountains target selection
retain their explicit contract deferrals. Generic desktop resource journals,
controls, remaining sheet presentation and independent original-game interchange
are still open. Desktop capsules explicitly reject generic import frames until
their publication journal is integrated, so these frames cannot silently lose
resource effects. Existing desktop unit imports continue through v29. M5 remains
in progress; browser and cross-platform delivery remain deferred.

Validation: root/App formatting and verification pass; root, App and
Desktop.Automation Release builds report zero warnings/errors. Six focused
shared groups pass, and the final full native suite passes 2,949 tests with the
two existing platform/audio skips. The desktop editor probe passes 784 checks.
Seven affected project receipts match 1,857 compiled entries; desktop receipts
match 3,475 entries across 1,715 distinct source paths. Coverage/graph checks
account for 397 families, 2,877 shared groups and 44 projects. All 49 protected
unrelated file hashes remain unchanged. Logs and receipts use
`build/test-results/m5-rule-asset-host-*`. These results do not establish
generic desktop editor availability or independent original-game interchange.

## Desktop rule-linked resource integration

`DesktopRuleAssetImporter` now binds the shared S04 bulk-import command and inert
previews on generated, loaded, scenario and restored ordinary/native desktop
owners. The selected parent supplies captured paths and staged target identity.
The shared native source adapter initializes only a missing selected sheet,
uses the bounded classic fallback order, and prefers already accepted graphics.
Preview selection does not publish resources or revisions. Confirmed imports
join the owner's resource notifications and native save envelope without writing
an image file; parent Cancel retains the accepted family.

The desktop graphics journal now handles mixed unit-only v29 and generic v30
inputs in exact order. For a first read, removing the newly initialized sheet
must recover the previous accepted archive. Subsequent reads must match that
archive directly. Failed/rejected imports cannot advance this state, and every
accepted replacement needs a matching announcement, including identical imports.
This prevents unrelated source changes, missing sheets, stale archives, omitted
or reordered publications and unannounced resource replacement from being hidden
by a later valid import. Both replay paths consume owned complete archives.

Desktop fixtures cover all four parents and every admitted bulk kind, initialized
and missing source sheets, oversized native inputs, inert/stale previews, source
preservation, mixed legacy/generic imports, cancellation, cold native save/resave
and replay after source deletion. The ordinary startup matrix now imports ICONS,
UNITS, TERRAIN1 and TERRAIN2 across generated, loaded and wizard owners, including
custom rule profiles, and checks final graphics alongside exact saved outputs.
These are authored regression cases. Generic interactive controls, remaining
sheet presentation, pixel acceptance and independent original-game interchange
remain open. M5 continues with browser and cross-platform delivery deferred.

Validation: root/App formatting and verification pass. Root, App and
Desktop.Automation Release builds report zero warnings/errors. The final desktop
editor probe passes 1,174 checks; all 15 ordinary replay matrix cases pass.
Both probe receipts match 3,478 compiled entries across 1,718 distinct paths;
the three directly affected project receipts match 507 entries. Coverage/graph
checks account for 398 families, 2,877 shared groups and 44 projects. All 49
protected unrelated files retain their prior hashes. Logs and receipts use
`build/test-results/m5-rule-assets-desktop-*`. The shared gameplay implementation
was unchanged in this slice; its preceding native-suite result is not relabeled
as a new run. No browser, physical audio or independent original-game claim.

## Desktop rule-linked image controls

Technology, improvement/wonder and terrain rule editors now offer **Import
images…** after the current row changes have been staged or discarded. Choose
the image group, select the corresponding indexed BMP/GIF and preview any of
its source cells. The terrain picker labels the unused source cells as preview
only. **Import all** names the actual number of images and requires a separate
confirmation; it imports the complete group independently of the previewed cell.
Improvement row zero offers explosions without inventing a building icon. Cursor
bulk import is unavailable, and connected Hills/Mountains target selection is
still deferred; the supported bulk overlay operation uses S04's defined traversal.

The shared child captures the staged parent session/revision. Parent fields and
rule export remain held while it is open; Close returns to them and Cancel all
is still available. Accepted imports survive outer rule cancellation and require
a native save for retention. Invalid files, stale confirmations, discarded
selections and declined confirmation do not publish graphics. Closing, parent
Cancel and detachment abandon outstanding picker work, and late completions
cannot repopulate a reopened child. The existing native picker and exact indexed
preview renderer are shared with unit imports. Full game views supply the port
on both ordinary and native owners.

Actual controls exercise all seven non-unit groups, staged entry, source-cell
ranges, preview-only omissions, separate confirmation, malformed/wrong-family
input, stale parent edits, independent retained imports, asynchronous cancellation
and small-window access. Preview and confirmation captures at 680×600 are
inspected. This joins the generic desktop resource/save/replay integration above;
remaining sheet presentation, pixel and single-image acceptance, city controls
and independent original-game interchange remain open. M5 continues; browser
and cross-platform delivery remain deferred.

Validation: root/App formatting and verification pass; the root formatter retry
completed after an earlier exit143 without diagnostics. App and
Desktop.Automation Release builds report zero warnings/errors. The final desktop
probe passes 1,390 checks. Its receipt matches 3,480 compiled entries across
1,720 distinct source paths; the two directly affected project receipts match
353 entries. Coverage/graph checks account for 399 families, 2,877 shared groups
and 44 projects. All 49 protected unrelated files retain their prior hashes.
Final 680×600 preview/confirmation captures were inspected. Logs and receipts use
`build/test-results/m5-rule-asset-controls-*`; initial failed fixture runs are
retained separately and are not qualification evidence. Shared gameplay and the
ordinary replay implementation were unchanged in this UI slice, so their prior
results are not relabeled as new runs.


## Accepted terrain graphics presentation

`MapArtSelection.ApplyAccepted` now layers TERRAIN1 bodies, both resource rows,
roads, railroads and terrain details over the owner's baseline. TERRAIN2 supplies
rivers, connected forest, river mouths and all coast quarters/variants. Pixels
retain the accepted palette, exact transparency key and full live dimensions.
S04 §11 does not rebuild P03 §5's separately loaded blend and fog sprites, so
those retain the baseline selection or stock fallback.

The existing P03/S04 Hills/Mountains bank disagreement is still unresolved. Both
connected banks retain baseline art and the selection reports a diagnostic; no
ordering is inferred from reconstructed code. This restriction does not affect
the unambiguous overlays above. ICONS presentation, city editing authority,
pixel acceptance, independent interchange and the wider M5 gates remain open.

Two shared groups check all mappings, key/extents, baseline retention, archive
ownership and mixed-family composition. The desktop regression imports terrain
through its actual staged parent, observes rendered pixels and cache refresh,
retains the import after parent Cancel, restores baseline on archive removal and
recovers current art after a canceled candidate. A cold native load and resave
retain the accepted pixels after source removal. These are implementation checks,
not independent original-game observations. Browser delivery remains deferred.

Validation: both focused groups and 2,951 native tests pass (two existing
platform/audio skips). The desktop editor probe passes all 1,400 checks. Root,
App and Desktop.Automation Release builds finish with zero warnings/errors;
root/App formatting and verification pass. Initial desktop test builds required
namespace/nullable-access corrections before the final successful build.
The probe's 3,483 compiled source entries across 1,723 paths and six affected
project receipts (1,454 entries) match the checkout. Graph/coverage checks pass
for 44 projects, 399 families and 2,879 shared groups. Logs and receipts use
`build/test-results/m5-terrain-graphics-*`. All 49 protected unrelated files
remain unchanged and excluded. No Lua implementation changed; the ordinary
replay matrix was not rerun for this presentation-only change. M5 stays active.


## Map-facing ICONS presentation

P03 §5 classic ICONS loading now supplies the selection cursor, grid, city-radius
grid, city-disorder marker and all eight explosion frames through the existing
scenario-BMP/scenario-GIF/installation-GIF selection. Failed candidates retain
diagnostics and fall back without publishing partial sprites. Accepted ICONS
archives replace the cursor and explosion frames using exact keys, palettes and
live dimensions. Grid/radius/disorder and nuclear art are absent from S04's
accepted family targets and retain their baseline selections.

Two shared groups enumerate every rectangle and accepted frame, source fallback,
transparency, oversized sprites, ownership and baseline retention. The desktop
probe renders every distinct explosion frame through a live owner/view, imports
replacements through the staged improvement parent, retains them after parent
Cancel, refreshes cached effects and recovers from candidate cancellation/removal.
Cold native saving, loading and resaving work after source deletion. Effect frames
are authored presentation inputs; these tests do not qualify combat scheduling.

Technology/building icon UI, city editing authority, pixel acceptance, the
Hills/Mountains bank question, independent interchange and the wider M5 gates
remain open. Browser delivery stays deferred. The renderer's separate edits are
preserved; this join uses its existing art-selection API.

Validation: both focused groups, 2,953 native tests and all 1,418 desktop editor
checks pass; two existing native platform/audio tests are skipped. Root/App
formatting and verification pass, as do root/App/Desktop.Automation Release
builds with zero warnings/errors. The probe's 3,486 compiled entries across
1,726 paths and six project receipts (1,457 entries) match current source bytes.
Graph/coverage checks pass for 44 projects, 399 families and 2,881 shared groups.
Logs and receipts use `build/test-results/m5-map-icons-*`. All 49 protected files
remain unchanged. No Lua implementation changed; ordinary replay was not rerun
for this presentation join. M5 remains active.


## Technology and building icon presentation

`RuleIconBindings` declares all 20 category/epoch technology images and the 66
improvement/wonder images from P03 §5/S04 §9. Their opaque stock atlas keys are
also accepted native theme keys with 36×20 logical registration. Classic ICONS
loading and accepted archives populate the same keys; the desktop uses accepted
art over its baseline and cached pinned art when neither supplies an image.
Invalid category/epoch or building IDs show no invented/clamped icon.

Technology and improvement rule editors display their staged row's image;
uncommitted dropdown changes do not redirect the accepted icon. City information
and management show images beside facilities and building/wonder production,
using the IDs already admitted by their immutable reports. An art revision
refreshes a retained report without preparing city state, exposing additional
information or discarding a city-name draft. Existing sell targets and stale
control guards are preserved. Image controls dispose their bitmap on replacement
and detachment, retaining owned pixels for subsequent rendering.

The desktop regression uses actual staged parent imports and a live game view,
then cold native load/resave after source deletion. Separate authored report
vectors check facility/wonder boundaries, same-report art replacement, stock
fallback, name drafts, sell targets and concealment. It captures staged/imported
technology, a wonder and city production views. Shared checks cover every mapping,
classic/native precedence and registration, exact keys/extents and ownership.
These are implementation tests; broader research/encyclopedia consumers, city
asset controls, pixel acceptance and independent interchange remain open. M5
stays active with browser delivery deferred.

Validation: all three focused groups and 2,956 native tests pass, with the two
existing platform/audio skips. The final desktop probe passes 1,535 checks;
all six technology/wonder/city captures were visually reviewed, including stock
art. Its first run exposed repeated logical-tree references in the test's
selected-tab lookup; distinct-control lookup fixed the probe before the full
successful rerun. Root/App formatting and verification plus root/App/
Desktop.Automation Release builds pass with zero warnings/errors. The final
probe's 3,491 entries across 1,731 paths and six project receipts (1,462 entries)
match current source bytes. Graph/coverage checks pass for 44 projects, 400
families and 2,884 shared groups. Receipts use `build/test-results/m5-rule-icon-ui-*`.
All 49 protected unrelated files remain unchanged and excluded. No Lua code or
replay behavior changed; ordinary replay was not rerun for this presentation work.

## Native encyclopedia catalog admission

`NativeEncyclopediaContent` now reads the selected native §7 catalog against
installed rules. It preserves literal titles/prose, ordered links and distinct
concept identities, validates scenario policies and requires one topic for every
P08 list-eligible rule, including explicit unavailable descriptions. Authored
topics for disabled rules may remain in the data, but eligible lookup never
exposes them. Current rule names and slots remain separate from authored titles
and topic order. A failed reload cannot mutate an earlier catalog.

`content validate-encyclopedia` is the real authoring caller: it installs rules in
an isolated validation state, admits the selected locale and reports source
ownership/hash plus topic, eligible and unavailable-description counts. It does
not create a game session. Tests cover all seven topic kinds, reordered source
rows, missing/wrong-kind/duplicate subjects, cyclic and repeated links, literal
Unicode, policy combinations/defaults, newly eligible rules and locale overlays
loaded from an archive after source deletion. CLI checks use real files and
verify both reports and unchanged inputs.

This completes a bounded native-content boundary, not P08 or M5. Classic
DESCRIBE/PEDIA, fact assembly, observer-specific knowledge, desktop browsing and
technology navigation remain open. Browser delivery remains deferred.

Validation: 2,961 native tests pass with the two existing platform/audio skips;
all 19 rule/content CLI tests pass. Root/App formatting and verification pass,
and both Release builds finish with zero warnings/errors. Six project receipts
(1,391 source entries) match the final files. Coverage/graph checks pass for
401 families, 2,889 shared groups and 44 projects. Evidence uses
`build/test-results/m5-encyclopedia-*`; the initial build's missing namespace
import was corrected before successful builds/tests. All 49 protected unrelated
files remain unchanged. No UI/replay/Lua behavior changed in this slice, so the
desktop compositor and replay matrices were not rerun.

## Classic encyclopedia input readers

`ClassicEncyclopediaContent` adds DESCRIBE index/concept population and description
lookup, plus PEDIA improvement, unit and advance fact readers. It uses the real
F03 section resolver, preserving language and per-section home fallback. Entries
keep actual rule items and description ordinals separate; repeated concept titles
stay distinct. Missing sections produce fresh empty categories and explicit absent
source receipts. Malformed indices, unterminated lists, missing mandatory fact
rows and selected empty unit facts reject before publishing a replacement.

Descriptions count `@@` headers after their index section, preserve raw whitespace
and literal caret/asterisk/token text, omit leading-semicolon comments and retain
the 4,095-character cutoff. Raw reads share F03 provider validation while bypassing
token/edge trimming. Improvement facts retain marker stripping and ordered spacing;
unit facts perform all fifteen reads and discard character zero unconditionally
for selected capabilities. Advance facts perform all thirteen reads, retain the
two facts for advance 15, distinguish suppression from input availability, and
preserve the expiration-prefix spacing. Streams are closed after use, and no
world state or RNG is available to these readers.

Seven shared groups cover all category domains, fallback/missing reloads, literal
prose and chunk boundaries, malformed content/read failure, all capability rows
and all 100 advance fact identities. Terrain abbreviations and label 704 are
explicit inputs; the nominal `Gls` resource mapping is a pending contract question.
Desktop source capture/restore, scenario presence gates, numeric rule facts,
observer knowledge and actual Civilopedia/technology navigation remain open.
M5 stays active; browser delivery remains deferred.

Validation for this reader slice: 2,968 native tests pass with the two existing
platform/audio skips; all 19 rule/content CLI tests pass after the shared F03
refactor. Root/App formatting and verification and both Release builds pass with
zero warnings/errors. Six project receipts (1,393 source entries) match current
files. Coverage/graph checks pass for 402 families, 2,896 shared groups and 44
projects. All 49 protected unrelated files remain unchanged.

A separate read-only harness admits only `Describe.txt` and `PEDIA.TXT` from the
user's original installation. With authored all-enabled rules it reads 292
entries (including 25 concepts), obtains 270 descriptions and 22 unavailable
results, reads 66 improvement blocks, exercises all 15 capability rows and 200
advance selections including suppression. The receipt records exact input
hashes and the authored rule/profile scope; no original prose is copied into the
repository. This is original-file input evidence, not an original-executable
observation or proof of the `Gls` mapping. Logs, harness and receipts use
`build/test-results/m5-classic-encyclopedia-*`. Desktop rendering, replay and Lua
behavior did not change and their UI/runtime matrices were not rerun.

## Captured Civilopedia text and presence inputs

Desktop gameplay-resource capture now includes DESCRIBE/PEDIA in the selected
language and records absences for every search/home/scenario lookup. The immutable
`ClassicEncyclopediaResources` source applies the separate P08 description and
advance-fact presence gates, including empty scenario files with home-section
fallback. It performs no filesystem reads or simulation/RNG changes. Older native
envelopes still load, with uncaptured inputs distinguished from known absence.

Accepted S03 folder preflight adds newly selected text inputs before creation;
existing bytes and absences remain frozen. Relative lookups retain their original
working directory even after that directory disappears. Ordinary/native recordings
retain the union of first text inputs independently of subsequent resource
publications. Saves, restores and replay use the existing text/resource formats.

Authored native tests cover presence combinations, source removal, legacy input,
folder transitions, saved working identities and aggregate limits. Desktop probes
exercise actual scenario-folder edits, save/restore/resave and native replay, plus
all fourteen ordinary startup/custom-content replay combinations. They mutate or
remove source files and attempt later input replacement. Encyclopedia fixtures
are authored here; the ordinary replay installation allowlist remains its five
previous text files. Numeric rule facts, observer knowledge, Civilopedia UI and
technology navigation remain open; M5 is active and browser delivery is deferred.


Validation: 2,977 native tests pass with the two existing platform/audio skips.
The actual desktop editor probe passes all 1,535 checks, ordinary replay passes
all 16 checks, and the automation launcher passes 24 replay rejection/output
checks. Root/App formatting and verification and root/App/Desktop.Automation
Release builds pass with zero warnings/errors. Eight project receipts (1,716
source entries) and both probe identities match current source. Coverage/graph
checks pass for 403 families, 2,896 shared groups and 44 projects. All 49 protected
unrelated files remain unchanged. Evidence uses
`build/test-results/m5-encyclopedia-capture-*`; browser delivery was not tested.


## Rule-derived Civilopedia facts and research Help

`Query.EncyclopediaRuleFacts` now prepares immutable P08 facts from active installed
rules. Building costs and upkeep keep their unsigned interpretation; unit cost,
combat values, hit points and movement use the specified signed values and integer
scales. Terrain facts include work-result precedence, positive work/time values,
transformation targets, road claims, both resource banks and the grassland shield
exception. Resource comparisons carry exact label identities and ordered typed
arguments, keeping prose formatting at the content/presentation boundary.

Advance facts preserve repeated prerequisites and ordered unfiltered dependents,
including a dependent advance's other prerequisite. Wonder expiration retains the
strict-positive detail test and the separate advance-zero expiration relationship.
A reachable technology graph visits at most 100 nodes and preserves repeated edges
and cycles. The query receives no world, participant, RNG or gameplay-calculation
provider; it cannot infer possession or mutate the simulation. Catalog eligibility
and observer knowledge remain separate from static rule relationships.

Existing private research Help now uses these queries for costs, scaled unit
statistics, movement, building/wonder facts and advance dependents. Each request
uses a current immutable rule snapshot. Seven new shared groups cover numeric and
identity boundaries, resource comparison branches, dependency order, cyclic graphs
and invalid references. Existing V03 interaction tests assert actual private Help
text, unchanged RNG and continued cancellation/timeout behavior. The actual desktop
editor probe opens the unit facts in ordinary/scenario owners and native restores,
checks identical values/RNG and captures both rendered pages. Full authored
Civilopedia page composition, observer knowledge and desktop browsing/technology
navigation remain open; M5 stays active and browser delivery is deferred.


Validation: 2,984 native tests pass with the two existing platform/audio skips.
The actual desktop editor probe passes 1,537 checks, including identical unit facts
before/after native restore for ordinary and scenario owners. Both rendered fact
pages were visually reviewed; the text and navigation controls are readable.
Root/App formatting and verification and root/App/Desktop.Automation Release builds
pass with zero warnings/errors. Eight project receipts (1,917 source entries) and
the desktop probe's 3,500 source entries match current files. Coverage/graph checks
pass for 404 families, 2,903 shared groups and 44 projects. All 49 protected unrelated
files remain unchanged. Evidence uses `build/test-results/m5-encyclopedia-facts-*`.
Browser and Lua runtime matrices were not rerun; no Lua implementation changed.


## Scoped Civilopedia preparation for desktop owners

The single-player and hotseat owners now provide an explicit, read-only
`EncyclopediaContext` through the desktop lifetime interface. It contains an owned
current rule snapshot, labels with null/empty distinctions, Scenario mode, selected
native scenario/catalog and only the authenticated observer's own technologies.
Native catalogs come from retained content and rebind to current custom rule names;
invalid replacement associations fail without publishing another context or mutating
world/RNG. Old contexts remain immutable historical data and confer no live authority.

Uninitialized/stopped owners and staged content edits do not expose a context.
Hotseat also rejects unauthenticated handoff, password changes and temporary access
to a different player's private interaction. Desktop preparation honors concealment,
restoration, suspension and disposal. The renderer still needs to clear any private
context/history on revocation and request a fresh context for the incoming seat.

Three shared groups cover own-versus-foreign knowledge, label distinctions,
immutability, native source-free restore/current names, malformed catalog isolation,
password changes and an actual two-seat handoff. Existing private-interjection tests
assert unavailable preparation while the recipient is temporarily authenticated.
The desktop hotseat owner probe covers the password gate, native restored binding,
next seat and disposal. Civilopedia controls and authored page composition remain open;
this preparation boundary does not satisfy the complete Civilopedia gate. M5 remains
active, with browser-platform delivery deferred.

Validation: 2,987 native tests pass with the two existing platform/audio skips.
The actual desktop hotseat owner probe passes authentication, restored binding,
timer expiry, next-seat handoff and candidate cancellation. Root/App formatting
and verification and root/App/Desktop.Automation Release builds pass with zero
warnings/errors. Eight project receipts (2,278 source entries) and the desktop
probe's 3,107 source entries match current files. Coverage/graph checks pass for
405 families, 2,906 shared groups and 44 projects. All 49 protected unrelated files
remain unchanged. Evidence uses `build/test-results/m5-encyclopedia-context-*`.
Browser and Lua runtime matrices were not rerun; no Lua implementation changed.


## Civilopedia page composition

`EncyclopediaPages` prepares owned pages for all seven categories from an
`EncyclopediaContext` and explicitly supplied, already decoded authored text.
Rule names and numeric facts come from the current snapshot. Descriptions retain
null versus intentionally empty text; fact fragments remain literal and ordered.
Custom labels preserve empty strings. Prerequisites, dependent rules and their
other requirements, wonder expiration, terrain work/roads/resources and resource
comparisons compose into rows with stable topic IDs. Missing eligible link targets
remain named, without a navigation ID. Authored links preserve order/repetition;
unknown non-null IDs reject the page rather than retargeting it by display order.

The technology view is a bounded graph with repeated/cyclic edges and only the
observer's own possession flags. Changing catalog order or using duplicate names
does not change targets. Repeated page preparation is read-only; failed text reads
or unsupported label formats publish no replacement and preserve earlier pages.
Resource comparison labels support literal text, `%%` and sequential typed `%s`/
`%d`; other printf forms currently produce a safe diagnostic. Inserted text is
never expanded again. Fallback captions are project-authored; original text data
is not copied into this implementation or its tests.

Four shared groups cover all categories, authored text and label distinctions,
statistics, terrain rows and typed resource formatting, reordered/duplicate-name
links, unavailable targets, cyclic graphs, failure isolation and unchanged world
bytes/gameplay/presentation RNGs in a real generated owner. These are composition
checks, not rendered-screen or original-game comparison evidence. Classic/native
source adapters, complete native fact selection, desktop controls and the full M5
acceptance inventory remain open. Browser-platform delivery remains deferred.


Validation: 2,991 native tests pass with the two existing platform/audio skips.
Root/App formatting and verification and root/App/Desktop.Automation Release builds
pass with zero warnings/errors. Eight project receipts (2,280 source entries)
match current files. Coverage/graph checks pass for 406 families, 2,910 shared groups
and 44 projects; all 49 protected unrelated files remain unchanged. Evidence uses
`build/test-results/m5-encyclopedia-pages-*`. No desktop controls changed, so rendered
UI probes were not rerun. Browser and Lua runtime matrices were not rerun; no Lua
implementation changed. M5 stays active.


## Captured classic content joined to desktop pages

`DesktopEncyclopedia` joins the classic DESCRIBE catalog and source-specific PEDIA
readers to `EncyclopediaPages`. It preserves current rule names, kind/slot identities,
concept ordinals, literal descriptions, unit ability rows, improvement/wonder facts,
advance fact order and the expiration prefix. It applies the existing captured
presence policies, including advance-fact suppression independently of Scenario mode
and expiration text retained through a PEDIA override. The desktop chooses active
rule names rather than the reference Gls suffix; no abbreviation mapping is guessed.
The classic reader's optional suffix profile remains separately unresolved.

Desktop owners expose a trusted page preparation callback after their context gate.
Unauthenticated, concealed, suspended, stopped and disposed owners do not invoke the
content provider. Ordinary generated/load, save restoration and hotseat attachment
sites select current captured resources; accepted single-player resource replacement
is visible to a new book. An earlier book keeps its own immutable source. Native
catalogs are explicitly excluded from the classic adapter; native text/fact registry
and source composition remain implementation work.

The dedicated content probe captures and codec-restores authored resources, removes
all original files, and prepares seven categories across all combinations of scenario
DESCRIBE/PEDIA presence and Scenario mode. It checks duplicate names, own knowledge,
custom-name refresh, failed replacement isolation and an actual single-player desktop
owner's resource/disposal boundary. The actual hotseat owner probe now asserts that
content callbacks are not invoked behind a password gate or after disposal and that
new books use the incoming seat. These are captured-content and owner integration
checks; desktop Civilopedia controls, complete native content and the full M5
acceptance inventory remain open. Browser-platform delivery stays deferred.


Validation: the source-free classic content probe passes 144 checks, the actual
hotseat owner probe passes authentication/declined-access/disposal, timer expiry and
next-seat checks, and the existing desktop editor/load matrix passes 1,537 checks.
Root/App formatting and verification and root/App/Desktop.Automation Release builds
pass with zero warnings/errors. Content/hotseat receipts each verify 3,110 source
entries; the editor receipt verifies 3,508. Coverage/graph checks pass for 407
families, 2,910 shared groups and 44 projects, with all 49 protected files unchanged.
Evidence uses `build/test-results/m5-encyclopedia-classic-*`. Portable implementation
and its shared tests did not change; the full native suite, browser and Lua matrices
were not rerun for this desktop join. M5 remains active.

## Native Civilopedia facts and page policies

The selected native text catalog now supplies 28 captions and 101 fact roles through
`EncyclopediaTextProfile`, documented in the [authoring profile](content/encyclopedia-text-profile.md).
`NativeEncyclopediaTextSource.Load` validates complete P08 coverage, selected-locale
compatibility aliases, parameter types and literal runs. Resource comparisons use
named text/integer values rather than classic printf parsing. Native facts retain
authored empty text, whitespace, Unicode and token-like strings without another
classic marker or template pass. Missing required facts reject explicitly.

`NativeEncyclopediaPages` joins that text with the selected encyclopedia catalog,
current rule facts and observer knowledge. It preserves the separate description,
standard-advance-fact and expiration gates. Authored links retain order and repeated
targets; disabled rules retain their current names without becoming navigable.
Native desktop owners choose this adapter without accessing classic text sources.
For the hybrid host, missing classic subject IDs are resolved through the selected
native rules' validated compatibility slots into the owned snapshot. Current names,
operands and existing IDs remain unchanged; runtime rules are not modified.

Five shared groups cover registry admission, capability/advance selection, typed
resource facts, compatibility alias errors, all scenario policy combinations,
disabled links and hybrid subject binding. Existing owner cases now prepare native
pages before and after source-free native restoration. The desktop content probe
adds a real native owner, rejects any classic source access and verifies that page
preparation changes neither world bytes nor either RNG. These are contract-derived
content/owner checks; rendered browsing, technology navigation and full standalone
native startup remain open. No Lua implementation or save format changed. Browser
and cross-platform delivery remain deferred, and M5 remains active.

Validation: 2,996 native tests pass with the two existing platform/audio skips.
The classic/native content probe passes 151 checks, and the actual hotseat owner
probe passes its authentication, timer-expiry, seat-change and cancelled-candidate
checks. Root/App formatting and verification pass; root/App/Desktop.Automation
Release builds pass with zero warnings/errors. Eight core receipts verify 2,284 source entries; content/hotseat probe receipts each
verify 3,114. Coverage/graph checks pass for 408 families, 2,915 shared groups and
44 projects, with all 49 protected unrelated files unchanged. Evidence uses
`build/test-results/m5-encyclopedia-native-text-*`. The initial probe selected a
disabled fixture improvement and correctly rejected it; the final fixture explicitly
admits that improvement before checking its native facts. No production behavior
changed for that test correction. Browser and Lua matrices were not rerun.

## Desktop Civilopedia browsing and private-view cleanup

`EncyclopediaView` now displays all seven P08 categories through the prepared
classic/native page adapters. It provides category filtering, name search, stable
links, Back/Forward history, unavailable descriptions, literal authored facts and
a bounded technology prerequisite view. Duplicate names retain distinct IDs;
repeated and cyclic edges retain their meaning without recursive control creation.
The [desktop guide](civilopedia.md) describes navigation and refresh behavior.

`SinglePlayerView` prepares a book only on explicit open/refresh. Filtering and
layout use owned data; navigation prepares a detail before replacing the visible
page/history. A failed detail retains the earlier page and restores selection;
a failed whole-book refresh removes old topics/history. World revision changes
invalidate the snapshot and request refresh. Editor entry, human-control rebinding,
private decisions, hotseat concealment and visual detach discard it. Actual native
timer expiry clears the panel without requiring another gameplay pump. Opening the
panel does not stop clocks or introduce a game command.

The dedicated graphical probe uses real classic and native single-player owners,
removes original classic text files, visits every category, follows duplicate-name
and cyclic prerequisite links, tests history and failure recovery, and compares
world bytes and both RNGs around browsing. It renders technology and concept pages
at 1100×850 and 800×600 with actual viewport-size assertions. The hotseat owner
probe opens the real panel during a retained native deadline and checks private
book/history removal before the subsequent seat receives access. These are desktop
presentation regressions, not original-game observations or cross-platform evidence.
Wider reports/media, research-entry integration and the full M5 inventory remain
open. Browser delivery remains deferred.

Validation: the final classic/native Civilopedia UI probe passes 79 checks. The
hotseat owner probe passes authentication, real timer expiry with an open book,
incoming-seat isolation, disposal with an open book and candidate cancellation.
The existing desktop editor/load matrix passes 1,537 checks. Root/App formatting
and verification and root/App/Desktop.Automation Release builds pass with zero
warnings/errors. Final UI/hotseat receipts each verify 3,116 source entries; the
editor receipt verifies 3,514. Coverage/graph checks pass for 409 families, 2,915
shared groups and 44 projects. All 49 protected unrelated files remain unchanged.
Evidence is in `build/test-results/m5-encyclopedia-ui-ui`, `-hotseat` and `-editor`
with matching build/format logs. Large and 800×600 screenshots were inspected.
Portable gameplay and its shared tests did not change; their full native suite and
the browser/Lua matrices were not rerun for this UI change. M5 remains active.

## Research Help to Civilopedia

V03 Help pages now carry an explicit rule subject through the existing interaction
text-value codec. Advances, units, buildings and wonders retain their exact slot;
a prerequisite Help choice uses the operand captured by its preceding submenu.
No prompt/name parsing or displayed-list position determines navigation. V03 can
also offer improvement zero, which P08 excludes; its inline Help now reports the
unavailable entry without attempting invalid P08 facts or exposing a link.

Selection/completion and nested contact/creation checkpoint validation accept only
the actual retained subject. Older prepared prompts with null targets remain
unchanged on restoration. This adds no native file schema or gameplay command.
The ordinary/scenario owner matrix preserves the target through saved private
questions, and nested creation/contact coverage rejects a mismatched target.

The desktop link rechecks the current dialog identity, recipient, observer and
subject, then prepares the book through existing owner admission. It opens the
exact topic over the disabled question. Close restores the question without a
reply or cancellation. External replies, new questions and revoked observers
clear the book; stale captured links cannot reopen it. Missing topics report
absence and explicit Refresh retries the same subject. Native policies and classic
authored text keep their existing meaning. Private hotseat interjections still
cannot acquire a normal observer book.

The rendered editor checks now use complete native encyclopedia resources and
captured classic resources, including actual native owner restoration during Help.
They check unchanged pending decisions, world bytes and both RNGs after browsing,
missing-target recovery and stale callbacks. The general Civilopedia UI checks
add duplicate-name research targets and external replies for both content sources.
This closes the research navigation join; artwork, broader reports/media and the
remaining M5 inventory stay open. Browser/cross-platform delivery remains deferred.

Validation: final native suite 2,998 passed with the two existing platform/audio
skips; Civilopedia content 151 checks, UI 97 checks and editor/load 1,571 checks
pass. The isolated hotseat probe passes authentication, actual timer expiry with
an open book, next-seat isolation and disposal. Root/App formatting and verification
pass, including reformatting/rechecking the sole final fixture correction; all
three Release solution builds have zero warnings/errors. Coverage/graph checks
pass for 410 families, 2,917 shared groups and 44 projects. Final UI/content/hotseat
receipts each verify 3,118 source entries, the editor receipt verifies 3,516, and
all 49 protected unrelated files remain unchanged. Classic/native research-page
screenshots were inspected. Evidence is under
`build/test-results/m5-research-encyclopedia-final-*` with matching format/build logs.

The initial full run exposed a candidate-budget mismatch in the newly constructed
nested-contact test wrapper; the corrected final full run passes. A concurrent
hotseat run missed its fixed 1.8-second timer assertion while formatters and other
probes were active; the unchanged probe passes in isolation. Both logs are retained,
and the isolated pass does not establish timer performance under heavy load. No Lua
machinery changed, and browser execution remains deferred. M5 remains active.

## Civilopedia illustrations from selected artwork

Civilopedia headings, related topics and technology-tree links now show advance,
building/wonder, unit, terrain/resource and government artwork. Research Help uses
the same illustrations when it opens its retained subject. Advance category/epoch
comes from the book's immutable rule snapshot; illustration controls retain only
public topic data. Explicit graphics refresh updates the pictures without reading
text again or replacing the page, selection, history or pending research question.
Missing artwork leaves facts, authored prose and navigation available.

The existing selected-art source supplies accepted editor pixels before native or
classic content and the pinned stock fallback. Unit transparency remains intact;
terrain previews layer the base, isolated relief and resource, including the
dedicated shield-grassland sprite. The existing Hills/Mountains bank-order question
still retains baseline art. Government portraits use the P03 resource-86 mapping
and validated 34×34 logical extents, including uniform integer-scale native images.
They are separate from the 86 classic ICONS bindings and introduce no editor slot.

Shared cases check government mappings, native size validation and immutable
advance classification. The graphical Civilopedia probe checks stock bindings,
accepted/native precedence, exact pixels/transparency, terrain layers, image-only
refresh, source-free archive restoration and private-book cleanup. Research checks
also require artwork before and after actual native owner restoration. World bytes
and both RNGs stay unchanged while browsing. Inline research-choice artwork and
the broader reports/media/editor inventory remain open; browser delivery is deferred.

Validation: final native suite 2,998 passed with the two existing platform/audio
skips; Civilopedia content 151 checks, UI 222 checks and editor/load 1,579 checks
pass. The isolated hotseat probe passes authentication, actual timer expiry with
an open book, next-seat isolation and disposal. Root/App formatting and verification
and root/App/Desktop.Automation Release builds pass with zero warnings/errors.
Coverage/graph checks pass for 411 families, 2,917 shared groups and 44 projects.
Final UI/content/hotseat receipts each verify 3,120 source entries; the editor
receipt verifies 3,518. All 49 protected unrelated files remain unchanged. Final
technology, government, accepted-unit and restored research screenshots were
inspected. Evidence is under `build/test-results/m5-encyclopedia-art-final-*`,
with matching format/build logs. No Lua machinery changed; browser execution
remains deferred. M5 remains active.


## Retained research-choice illustrations

V03 next-advance choices, research-goal lists and Help submenus now carry optional
public illustration metadata. Advance classification is captured when the question
is prepared; unit/building slots retain their offered identities. Help prerequisites
use the retained operand. Future technology uses its rule classification; control
choices and improvement zero have no invented illustration. Labels, choice values,
reply identity and gameplay behavior are unchanged.

Native owner options now have an explicit local version discriminator: legacy
text-only records retain their exact encoding, while illustrated records append
validated kind/index fields. This shared codec covers ordinary/scenario/hotseat
owners and nested questions. Local JSON checkpoints retain an optional typed object.
Old questions remain text-only; restoring never fabricates metadata or reruns rules.
Unknown versions/kinds and invalid indices reject. Execution receipts deliberately
exclude cosmetic artwork metadata, preserving earlier audit meaning; native owner
bytes retain it under their integrity hash.

Desktop choice templates resolve metadata through the existing selected-art source.
Art-only refresh walks template visuals and replaces image controls without replacing
buttons or their captured handlers. Absent artwork preserves text and input. Shared
cases cover domain boundaries, classification retention, goal/Help subjects and
legacy restoration. The native matrix round trips exact metadata, rejects malformed
records and restores downgraded legacy records through a real answered question.
Graphical checks cover advance/unit goal lists, Help operands, accepted-art refresh
with unchanged world/RNG and exact metadata after native owner restoration.
The broader reports/media/editor inventory remains open; browser delivery is deferred.


Validation: the final native suite passes 3,000 tests with the two existing
platform/audio skips. The final editor/load probe passes 1,603 checks, Civilopedia
UI passes 222, and isolated hotseat passes authentication, actual timer expiry,
next-seat isolation and candidate cancellation. Root/App formatting and verification
pass; the final App correction was formatted and verified again. Root, App and
Desktop.Automation Release builds pass with zero warnings/errors. Coverage/graph
checks pass for 412 families, 2,919 shared groups and 44 projects. Final UI/hotseat
receipts each verify 3,124 source entries; the editor receipt verifies 3,522. Core,
Base.Tests and FoundationCases build inputs also match the final checkout. All 49
protected unrelated files remain unchanged. Stock and restored selected-art
screenshots were inspected.

Evidence is under `build/test-results/m5-research-art-current-editor`,
`m5-research-art-final-ui` and `m5-research-art-final-hotseat`, with matching native,
format and build logs. Earlier graphical runs exposed a template reparenting error:
the label now detaches before entering the illustration grid. The probe finishes
queued layout before inspecting template visuals, and art refresh walks the visual
tree. Those failed logs remain retained. A later format-document clarification was
included in refreshed source receipts and a repeated native/editor run. No Lua
machinery changed; browser execution remains deferred. M5 remains active.


## Desktop advisor report panels (2026-12-03)

The desktop now opens the nine existing P07 prepared report types: city status,
attitudes, top cities, military census, military losses, trade, science, wonders
and demographics. Each opening or explicit refresh submits one `advisor.prepare`
command. Search, stable name sorting, resizing and selected-art refresh consume the
owned snapshot and never schedule another calculation. Rows retain signed values,
unavailable disorder income, technology classification, demographic unit scaling
and the leader details already admitted by the report owner. Owned-city buttons
retain exact slot/token identity and recheck the report, observer and live revision.

The actual hotseat probe exposed immediate input-tail advancement invalidating a
newly prepared report before display. The desktop pump now stops at report command
completion and holds that boundary while the panel remains open. Other pending
commands still run. Native timer expiry continues independently, clears private
content and releases the hold; there is no timer pause or report recalculation.
World changes require explicit refresh. Closing a pending preparation does not
cancel its admitted effects or reopen the panel later. Cancelled preparation,
editor entry, private decisions, handoff and detach discard old private rows.

`DesktopAdvisorChecks` runs real classic and native owners through every category,
checks command counts and unchanged world/both RNGs during presentation, exercises
stale/current city callbacks and cancellation, and renders large/small layouts.
Authored row vectors cover repeated names and disclosure/scaling boundaries. A
separate real hotseat restoration checks authentication, the input hold, native
deadline expiry without a game pump, the next seat and disposal. These are
implementation regressions, not independent original-game captures.

This closes the initial desktop binding for the nine typed reports. Richer owner
and scenario-calendar labels, further P07 interactions, the wider P01–P10 inventory
and final integrated M5 acceptance remain open. Browser/cross-platform delivery
remains deferred and M5 remains active.

Validation: root and optional App formatting/verification pass. App and
Desktop.Automation Release builds report zero warnings/errors. The final advisor
probe passes 170 checks, Civilopedia passes 222, the editor suite passes 1,603 and
the existing hotseat owner suite passes. Graph/lock checks cover 44 projects and
the coverage inventory maps 413 API/test families and all 2,919 shared groups.
Evidence is under `build/test-results/m5-advisor-{final,encyclopedia,editor,hotseat}`;
source receipt verification matches 3,128 inputs for advisor/Civilopedia/hotseat
and 3,526 for the editor suite. All 49 protected unrelated file hashes are
unchanged. Shared gameplay, persistence and Lua machinery were not changed, so
the broad native gameplay and browser/Lua matrices were not rerun for this UI
boundary. Browser execution remains deferred.


## Prepared advisor names and dates (2026-12-03)

Advisor headings now capture annual or scenario-monthly date text from the current
F04 calendar value and P04 installed labels. `CalendarText` is pure, preserves
empty labels, reports unavailable labels as absent text and safely formats signed
minimum values. It does not convert the turn a second time or mutate shared text
scratch. Top Cities now captures each city's actual civilization name and ordered
custom wonder names along with the existing identity/ranking facts. Desktop drawing
uses those retained strings and no longer prepares an unrelated Civilopedia rule
snapshot. Legacy reports retain their raw identities/date when text is absent.

Local native record versions retain the new text for scenario, ordinary and hotseat
owners. Version 1 keeps its exact previous fields; version 2 adds required date or
civilization/wonder text. Unknown versions, missing required members and mismatched
wonder/name counts reject. Restoration never recomputes display metadata. The
format and schema are documented in `docs/content/native-owner-state-format.md`
and its base schema. Existing automation JSON and execution audit values remain
unchanged; owner integrity hashes include the new retained bytes.

Shared regression cases cover monthly positive/nonpositive/zero boundaries,
minimum values, unavailable and empty labels, custom civilization and wonder names,
immutability, real ordinary/scenario owner restoration, malformed metadata and exact
legacy re-encoding from independently composed record bytes. The desktop probe now
renders named top cities and annual/monthly headings through both actual owner
modes. These are authored regression cases, not original-executable observations.
The preceding entry's owner/calendar-label follow-up is now implemented. Further
report interactions, wider P01–P10 presentation and final M5 acceptance remain open;
browser/cross-platform delivery remains deferred.

Validation: root/App formatting and verification pass, and root/App/
Desktop.Automation Release builds report zero warnings/errors. The final native
suite passes 3,002 tests with the two existing audio/Windows skips. The advisor
probe passes 190 checks, including real restored hotseat, and the existing hotseat
owner probe also passes. Source receipts match 3,130 inputs for each UI probe;
root Core/Base.Tests/FoundationCases build identities match 483/127/587 inputs.
Graph/lock checks cover 44 projects; coverage maps 414 families and all 2,921 shared
groups. Logs and rendered receipts use `build/test-results/m5-advisor-text-*`.
All 49 protected unrelated hashes are unchanged. No Lua automation implementation
or JSON surface changed; browser execution remains deferred. M5 remains active.

## Desktop Foreign Minister and embassy entry (2026-12-03)

The desktop Foreign Minister button now submits `civilization.foreign` through
the ordinary player admission and action tail. Its private chooser captures P07
contact names, appraised attitudes, treaties and permitted treasury/military facts,
plus installed power/reputation labels. Selecting a civilization opens the
existing embassy report with government, traits, capital, treasury, research,
relationships, cities and advances. Civilization choices retain their slot IDs.
Entry and refresh recheck target survival, live embassy and score-lock access,
using the chooser's captured intelligence-wonder permission. Unavailable access
produces a private explanation without appraising the target.

Only a report opening or explicit refresh performs A08 preparation. Returning to
the contact list reuses its owned text; layout and idle do not touch simulation or
random state. Closing or cancelling preserves accepted appraisal effects. The
existing private interaction host handles hotseat visibility and disposal.
Pending foreign-report commands use the ordinary busy/save gate. Contact
negotiation, attitude editing, technology links and persistence of an open report
remain separate M5 follow-ups; this entry does not close P07 or M5.

Authored regressions exercise real ordinary/native command owners, recipient and
choice rejection, retained text, explicit refresh, revoked embassy access,
vanished targets, empty lists and cancellation before/after appraisal. The desktop
probe opens and renders contact/embassy views on both owner modes and checks the
restored hotseat entry/disposal path. These are implementation checks, not
independent original-executable observations. S01's SCENARIO/SCENARIOLOADED slot
mapping was also checked against the existing specification, implementation and
scenario setup regression cases; it already matches the clarified contract.

Validation: root/App formatting and verification pass. Root, App and
Desktop.Automation Release builds have zero warnings/errors. Native tests pass
3,004 cases with the two existing audio/Windows skips. The expanded advisor probe
passes 201 checks and the existing hotseat owner suite passes. Source receipts
for both UI suites match 3,132 inputs. Graph/lock checks cover 44 projects and
coverage maps 414 families and all 2,923 shared groups. Evidence and screenshots
are under `build/test-results/m5-foreign-*`; contact and embassy renders were
inspected. All 49 unrelated file hashes are preserved. No Lua machinery changed;
browser/cross-platform delivery remains deferred and M5 remains active.

## Foreign-report attitude actions and advance links (2026-12-03)

The Foreign Minister now offers the nine P07 attitude categories for each
admitted civilization. Opening a draft captures its current category without
appraisal or mutation. Accepted choices store the specified directed values
`0,5,17,31,50,68,82,95,100`, publish the accepted effect and prepare a fresh
contact report. Back/cancel leaves the draft unapplied; a vanished civilization
cannot receive a stale choice. Local owners have no network peers to notify.

Embassy reports now expose their captured known advances, retaining stable rule
IDs and category/epoch illustrations even when names repeat. Selecting an
advance opens rule-derived help with the existing identified Civilopedia link.
Returning through help/list/embassy reuses captured reports without another
appraisal, gameplay mutation or RNG draw. Desktop tests traverse the actual
content provider and Civilopedia control, then return to the same intelligence
facts. The classic fixture captures both advance entries and removes the source
files; native content rejects any attempt to request classic resources.

P07 §10 now records the user's clarified Contact gate: loaded S02 Negotiation
events may veto before Contact/RecentContact publication or a meeting, with no
extra treaty, attitude or scenario-option test. Its first-match permission,
stored-selector control classification, network-only reversed matching and
consumed JustOnce veto are explicit and refer to S02's existing checker. No
external reconstructed implementation was consulted. Contact negotiation and
pending foreign-command persistence remain implementation follow-ups; the
previous entry's attitude and technology-navigation follow-ups are implemented.

Validation: root/App formatting and verification pass, including the final probe
correction. Root, App and Desktop.Automation Release builds have zero
warnings/errors. The final native run passes 3,006 tests with the two existing
audio/Windows skips. The expanded advisor probe passes 212 checks and the
existing hotseat owner suite passes. Real ordinary/native session cases cover
all mapped values, direction, draft cancellation, dead targets, duplicate advance
names and pure help navigation; the graphical probe also commits the
authenticated hotseat seat's attitude without altering the reverse value.

Evidence uses `build/test-results/m5-foreign-actions-*`, with final UI results in
`m5-foreign-actions-ui-verified` and `m5-foreign-actions-hotseat`. Earlier failed
graphical logs exposed missing fixture content binding and a one-entry classic
index; those were corrected and the full probe rerun. Both final UI receipts
match 3,134 source inputs; Session/Base.Tests/FoundationCases identities match
450/127/589 inputs. Graph/lock checks cover 44 projects; coverage maps 414 families
and all 2,925 shared groups. Rendered attitude choosers were inspected. All 49
unrelated file hashes remain unchanged. No Lua implementation changed. M5 remains
active, with browser/cross-platform delivery deferred.

## Foreign Minister Contact and scenario veto (2026-12-03)

The Foreign Minister's Contact action now uses P07's clarified S02 gate. Loaded
Negotiation events select and capture permission before executing their actual
retained actions. Private event decisions stay inside the accepted command.
A veto shows the semantic PEACENOBETRAY explanation and exits the report before
Contact publication or a meeting. Earlier appraisal and event effects remain;
consumed JustOnce actions do not remove the event's continuing veto.

Allowed local human actors publish bilateral Contact and enter the shared V05
audience with its own independent entry check. Those checks are intentionally
separate: an allowed non-JustOnce event can run twice, and the second entry can
observe a changed permission after the first captured its result. The actual
conversation owns gifts, treaties, research and intelligence decisions. Ending
or cancelling a conversation retains accepted transfers. Two-human hotseat uses
the local branch without reversed Negotiation matching or RecentContact writes.
A vanished participant stops before initial event execution or, if it vanishes
during an event decision, before Contact and the meeting; accepted effects remain.

Four authored shared cases exercise real ordinary/native owners, selector control
classification, first-match permission, consumed actions, unloaded-event bypass,
private recipient rejection, idle purity, cancellation, separate audience entry,
vanished participants and an actual gold gift. The desktop probe follows scenario
text through denial and performs a real gift on both owner modes. Its restored
hotseat case rejects reversed event matching and enters the local audience.
These are implementation regressions, not independent original-game observations.
The user-provided behavioral clarification was used through P07/S02; no external
reconstructed game implementation was consulted. Saving an open foreign command
still uses the ordinary busy/save gate and remains a separate M5 follow-up.

Validation: root/App formatting and verification pass. Root, App and
Desktop.Automation Release builds have zero warnings/errors. The full native
suite passes 3,010 tests with the two existing audio/Windows skips. The final
advisor UI probe passes 229 checks and the existing hotseat owner suite passes.
The denial and conversation renders were inspected after layout; buttons and
complete text are visible. Evidence uses `build/test-results/m5-foreign-contact-*`.
Both final UI receipts match 3,136 source inputs; Session/Base.Tests/FoundationCases
identities match 451/127/590 inputs. Graph/lock checks cover 44 projects and coverage
maps 414 families and all 2,929 shared groups. All 49 unrelated file hashes are
unchanged. No Lua implementation changed. M5 remains active; browser and
cross-platform delivery remain deferred.

## Foreign Minister checkpoint component (2026-12-03)

Foreign-report navigation and Contact now expose owned, validated capture/restore
state. The report retains its chooser, embassy facts and text, advance identities
and help target, attitude draft, selected civilization and preparation counter.
Restoring does not prepare another appraisal or look up replacement report text.
Returning from the advance list now releases its unused list reference, keeping
the retained intelligence state unambiguous.

Contact retains the actual S02 permission child, its captured decision and private
text, the denial window or the shared V05 audience. The audience adapter retains
its exact prepared prompt and reconnects its actual pending core decision. Child
participant/call/focus bindings and offered choices are validated; restoration
checks recipient routing. Advancing, disposed, failed and completed adapters do
not offer a checkpoint. Prior permission diagnostics and accepted effects remain.

The inert OC2FOR01 component stores these values with an 8 MiB envelope, bounded
text and report collections, exact UTF-16 code units and a checksum. It reuses
native-owner interaction encoding and additive OC2CON01 audience/permission roots
6/7, preserving existing root layouts. Unknown views, invalid selections,
mismatched prompts/children, bad envelopes and oversized inputs reject. Raw
byte-valued advance classifications remain valid inputs with no invented artwork.
The new format contract and contact schema are included in build receipts.

Five authored component cases replace the actual continuation at each report
view, absent/empty contacts, event text, veto, audience entry and gift choices.
They verify unchanged world/RNG during restoration, no duplicate appraisal or
transfer, captured permission after event changes, and distinct report/audience
entry checks. A real terrain action supplies retained redraw diagnostics; they
survive both permission boundaries. Incorrect recipient rebinding and malformed
states reject. These are component and implementation regressions, not original
executable evidence or full owner save/resume acceptance. Integrating this state
into ordinary/native/hotseat owner admission, accepted replies, native save
versions and desktop save controls remains the next M5 work.

Validation: root/App formatting and verification pass, including the final
failure-fixture correction. Root, App and Desktop.Automation Release builds have
zero warnings/errors. All five focused checkpoint cases pass; the full native
suite passes 3,015 tests with the two existing audio/Windows skips. The existing
desktop advisor probe passes 229 checks, including real ordinary/native gifts and
two-human hotseat Contact. Its conversation render was inspected. These UI checks
verify the shared adapter regression, not restoration through a desktop save.

Evidence uses `build/test-results/m5-foreign-state-*`, with the final focused run
in `m5-foreign-state-focused-verified.log`. The UI receipt matches 3,183 inputs;
Session/Base.Tests/FoundationCases identities match 458/130/594 inputs. Graph/lock
checks cover 44 projects; coverage maps 415 families and all 2,934 shared groups.
The contact codec generator matches its declared schema. All 49 unrelated file
hashes remain unchanged. No Lua machinery changed. M5 stays active, with browser
and cross-platform delivery deferred.

## Foreign Minister single-player owner saves (2026-12-03)

`LocalForeignState` joins the retained report/Contact graph to the actual scoped
player command and its input tail. Ordinary and native-scenario single-player
owners admit queued submissions, captured report views, pending permission and
audience children, and already accepted replies. Restoration preserves command,
interaction and effect identities, frontend/automation cursors, deliveries and
shared rate holds; it does not appraise or replay effects. The owner exposes the
pending command through its public metadata so the desktop follows it on attach.

OC2ONE11 and OC2OWN15 add the Foreign Minister command extension without changing
older layouts. The extension owns an OC2FOR01 block, descriptor, request, actor,
update and optional queued input. Admission binds the captured report and meeting
call to the command, validates the current mechanic's private observer and reply
authority, and excludes competing pending work. Scenario authority is retained
separately; it cannot supply a player reply. Existing control and edited-event
prefixes remain available. The full format is recorded in
[the Foreign Minister contract](content/native-foreign-minister-state-format.md).

`ForeignMinisterOwnerCases` compares source/restored worlds, both RNGs, commands,
effects and controller deliveries across report navigation, queued Begin/Cancel,
accepted choices, veto text/denial, the separate audience entry gate and actual
conversation/gold gifts. It exercises frontend and player automation commands,
retained scenario authority, malformed actor/recipient/presentation joins,
downgraded/truncated/trailing envelopes and replay from a pending veto. Native
fixtures retain their package's event handles/media bindings. The desktop advisor
probe follows restored attitude decisions from owner metadata, saves through the
ordinary native-save port, and completes through actual controls without drawing
RNG or repeating report preparation.

Hotseat Foreign Minister owner saving and authenticated interjection routing
remain the next slice. Browser execution is deferred. Other M5 content, advisor,
media and interchange gates remain open; this is not milestone completion.

Validation: root and App formatting plus verification passed, including targeted
passes after the final metadata/UI fixture corrections. Release root, App and
Desktop.Automation builds passed without warnings/errors. All 3,021 native tests
passed, with the two existing isolated-audio/Windows-sharing skips. The desktop
advisor probe passed 240 checks, including restored ordinary/native decisions and
the ordinary save port. Coverage checks account for 415 families and 2,940 shared
groups; the 44-project graph and contact-codec schema checks pass. Final Session,
FoundationCases, Base.Tests and MapProbe compiled inputs match the checkout, as do
all 3,186 inputs in the UI receipt. All 49 protected unrelated file hashes remain
unchanged. Evidence: `build/test-results/m5-foreign-owner-*`.


## Foreign Minister hotseat owner saves (2026-12-03)

OC2HOT10 embeds the existing validated foreign command record in the hotseat
normal-input owner. Generated and native scenario owners retain the prepared
report/Contact graph, accepted input, command/effect identities, delivery cursors,
shared rate holds and approved player automation. Retained scenario authority
can coexist only with settled scenario commands. Older encodings stay unchanged.

The cold owner remains concealed and inert until the original seat authenticates.
Report actors, nested mechanic observers and accepted reply authority must belong
to that normal seat. Actual local diplomacy routes audiences to the current local
human, and this profile introduces no other-seat interjection. The original
player-input tail remains attached, so completion permits normal N04 handoff.

`HotseatForeignOwnerCases` covers frontend/automation ownership, generated/native
content, enabled scenario authority, report navigation, queued Begin/Cancel,
accepted replies, scenario text/veto, real audience/gold gifts, password failure,
malformed records and later handoffs. Byte recapture precedes draining deliveries.
World and both RNG streams are compared while commands are pending; the separate
settled-input capture API is not used during live commands. Desktop checks restore
unanswered and accepted attitude input, authenticate, follow the pending command,
resave through the native port and complete through actual private controls.

Browser execution, hotseat replay and other retained mechanics remain separate.
This closes this report's normal-seat owner persistence, not M5 as a whole.

Validation: root and App formatting/verification passed, with targeted App passes
after final graphical fixture corrections. Release root, App and
Desktop.Automation builds passed with no warnings/errors. All 3,026 native tests
passed, with the two existing isolated-audio/Windows-sharing skips. All five new
shared hotseat groups passed. The desktop advisor probe passed 272 checks; the
separate owner-file probe passed authentication, timer expiry, next-seat and
cancelled-candidate checks. The view retires terminal commands, so the graphical
completion assertion checks the savable owner and absent pending-command metadata.
Native scenario fixtures supply explicit silent media ports.

The 44-project graph, contact-codec schema and coverage check pass (415 families,
2,945 shared groups). Session/FoundationCases/Base.Tests/MapProbe compiled inputs
match the checkout (460/596/130/193 inputs); both graphical receipts match all
3,187 inputs. All 49 protected unrelated hashes remain unchanged. Evidence uses
`build/test-results/m5-hotseat-foreign-*`. No Lua machinery changed. M5 remains
active, with browser and cross-platform delivery deferred.


## Science and Trade report actions (2026-12-03)

The Science panel now offers identified Civilopedia links for its captured known
advances and the existing V03 Research Goals command. The Trade panel now offers
the existing C07 Supply Search command, including its live Trade-discovery gate
and retained private supply/demand report. These actions add no new research
assignment, economy calculation or information-disclosure rule.

Each callback retains its originating report and rechecks observer/revision/input
admission. Sorting and duplicate display names never choose a different advance.
Closing, refreshing or invalidating the report makes old callbacks inert. Current
ordinary Civilopedia pages hold the input boundary while being read, including
Help entered from a hotseat report. Pending commands run; revision changes release
the hold for their accepted tails. Native timer expiry still clears private
content independently of the game pump. Interaction-scoped Help retains its
existing caller continuation and private-reply rules.

`DesktopAdvisorChecks.Actions` uses actual ordinary, native-scenario and restored
hotseat owners for these flows. It checks unchanged world and both RNGs while
reading Help, stable duplicate-name IDs, detached and changed-revision callbacks,
research cancellation without assignment, C07 chooser/report/back behavior and
missing Trade. Hotseat checks cover an accepted End Turn while Help is open and
a separate native deadline without game pumping. Broader P07 presentation, other
M5 acceptance gates and deferred browser/cross-platform delivery remain open.

Validation: root and App formatting and verification passed. Release root, App
and Desktop.Automation builds passed with no warnings/errors. The final isolated
advisor probe passed 329 checks, Civilopedia navigation passed 222 checks, and the
hotseat owner probe passed authentication, timer expiry, next-seat and cancelled
candidate checks. The rendered Science/Trade action bars were inspected. App and
MapProbe compiled inputs match the checkout (182 and 194); all three graphical
receipts match 3,188 inputs each. Graph/package checks cover 44 projects, and the
coverage ledger accounts for 415 families and 2,945 shared groups. The prior
native gameplay implementation is unchanged by this UI slice; no Lua machinery
changed. All 49 protected unrelated hashes remain unchanged. Evidence uses
`build/test-results/m5-advisor-actions-*`. M5 remains in progress.

### P09 authored council opinion preparation

`Core/CouncilOpinions` now supplies all five P09 §2 opinion selectors and the
P06 technology-era selection needed by authored council content. Preparation
captures the era and evaluates Military, Science, Economic, Foreign and Domestic
in order. The selectors retain inactive-rival participation, unsigned technology
and active-unit counts, signed route/mood fields, last-Palace selection, separate
relationship counts and the live local human's intelligence perspective.

Economic advice invokes actual C03 mode-1 trade distribution before reading
income, excludes disorder income, and quotes actual C08 upkeep. Selected custom
upkeep retains each city's context in building/city order. Domestic consumes the
shared mood-refresh request before performing required C03 city calculations.
Failures retain completed effects; advice never pays maintenance or credits
income. Military, Science and Foreign remain read-only calculations.

Twelve shared specification-derived groups cover all advice outcomes, era and
priority boundaries, inactive/equal rivals, capability versus owned-unit counts,
last Palace, signed fields, local-human intelligence, capitalization/disorder,
wonder upkeep exemption, custom upkeep ordering and failure, and mood-refresh
consumption. Authored chapter parsing, native council admission and session/UI
composition remain open. This foundation does not close P09 or M5; browser and
cross-platform delivery remain deferred.

Validation: all 12 targeted council groups passed, followed by the complete
native suite: 3,038 passed and two existing environment-specific skips (isolated
audio output and Windows delete-sharing). Root and App Release builds completed
with zero warnings/errors; root/App formatting and verification passed. Coverage
maps 416 families and 2,957 shared groups; the 44-project dependency check passes.
Compiled inputs match current Core (488), FoundationCases (598), Base.Tests (130)
and App (182) source hashes. All 49 protected unrelated hashes remain unchanged.
Artifacts are `build/test-results/m5-council-opinions-*`. No Lua machinery or UI
flow changed, so browser/Lua and graphical execution were not repeated for this
Core foundation. M5 remains active.

### Native authored council content and selection

`NativeCouncilContent` now admits the selected `openciv2-council/1` locale:
all three eras, all 34 named opinions per era (including reserved Science 6),
literal opening/anarchy captions and complete reachable acyclic dialogue graphs.
It rejects unknown/mismatched identities, dangling or unreachable steps, cycles,
non-tenths probabilities and undeclared/non-video clip references. Integer
probabilities use exact arithmetic; reversed and signed frame ranges remain
preserved data for the later media owner.

`CouncilDialogue.Select` produces an owned list of at most three chapters from
prepared P09 opinions. Opening speakers may respond once; skipped responses do
not mark speakers heard, while suppressed captions still count as chapters.
Selection stops immediately at the third chapter. Chance steps use the separate
presentation RNG's inclusive 1..10 law, selecting success above `10-k` and drawing
even for zero/one probabilities. Explicit operation/era/advisor/opinion/step keys
retain choice identity across graph object reordering and checkpoint replay.
Painting and media skipping consume the selected result without rerunning choices.

`content validate-council` exposes real pack admission with JSON/human reports,
selected source receipts and era/opinion/step counts. It includes selected rules
and gameplay validation, while stating that classic conversion, media decoding,
real opinion preparation and desktop council composition are separate gates.
Locale overlays and content archives retain selected captions and video bytes
after source removal. This closes the native content/selection foundation;
classic chapter conversion and council session/UI integration remain open, along
with the wider M5 inventory. Browser/cross-platform execution remains deferred.

Validation: nine targeted council groups passed, covering all 110 combinations
of tenths probability and ten-outcome draw, zero/one draws, 4,001-step traversal,
response/limit boundaries, strict admission, media ranges and archive/replay.
All 21 real-file CLI tests passed. The full native suite passed 3,047 tests with
two existing environment-specific skips (isolated audio and Windows delete-sharing).
Root/App Release builds completed with zero warnings/errors, and root/App format
and verify passes completed cleanly. Coverage maps 417 families and 2,966 shared
groups; the dependency check passes for 44 projects. Compiled-input hashes match
Formats (248), CLI (120) and FoundationCases (600); all 49 protected unrelated
file hashes remain unchanged. Evidence is `build/test-results/m5-native-council-*`.
No Lua machinery or graphical flow changed; those execution matrices were not
repeated. M5 remains active, with browser execution deferred.

### Classic council conversion and explicit publication

`ClassicCouncilContent` now reads P09's M/S/T/F/A opinion sections through the
actual F03 reader, including scenario/home and selected-extension fallback. It
compiles same-line `#` and R continuations into native response/chance edges,
retaining acceptance across successful R gates and clearing it on rejected
responses or failed gates. Conversion tracks possible opinions and heard
responders, so impossible branches and content after the third chapter are not
decoded. The resulting graph contains no runtime parser cursor/acceptance flag.

The adapter preserves F03 integer/radix/wrap behavior for frames, decimal-only
opinion/R suffixes, trimmed Windows-1252 captions with remaining commas, literal
opening `*`, suppressed response captions, empty captions and reversed ranges.
Constant random gates still produce native chance steps. Unknown retained-
category syntax, unsuccessful reachable paths and explicit resource-budget
exhaustion reject before publication; reading closes on every exit.

`ContentConversions.Council` converts three explicitly supplied era files into
all 102 native opinions, resolves declared video dependencies and runs the native
catalog admission before returning output. It reports source/dependency hashes,
selected locale and conversion limitations. `content convert-council` exposes
this operation through real files and publishes only to a new separate output;
existing sources/destinations remain unchanged. Anarchy performs no fabricated
text lookup: the native caption is null and optional media is not inferred.

Seven shared groups cover grammar/control flow, branch constraints, constant and
nested choices, captions/frame arithmetic, read windows/fallback/failure, complete
catalog conversion and deterministic receipts. Real CLI cases also re-admit the
output, verify source hashes and reject without publication or overwriting.
Automatic desktop resource binding, council session/UI composition and video
playback remain open, along with the wider M5 gates. Browser/cross-platform
execution remains deferred.

Validation: all seven targeted classic council groups and all 23 real-file CLI
tests passed. The full native suite passed 3,054 tests with two existing skips
(isolated audio and Windows delete-sharing). Root/App Release builds completed
with zero warnings/errors. Root/App formatting passed; verification exposed one
CLI whitespace block, which was corrected, rebuilt and checked through all 23
CLI tests again. Final root/App verification passed. Coverage maps 418 families
and 2,973 shared groups; the dependency check passes for 44 projects. Compiled
inputs match Formats (250), CLI (121) and FoundationCases (601), and all 49
protected unrelated hashes remain unchanged. Logs use
`build/test-results/m5-classic-council-*`. No Lua machinery or graphical flow
changed; their execution matrices were not repeated. M5 remains active.

An additional read-only input check converted the supplied original installation's
`COUNCIL0.TXT`, `COUNCIL1.TXT` and `COUNCIL2.TXT`; all 102 opinions passed native
admission. `build/test-results/m5-classic-council-stock.json` records source hashes,
output identity and explicit scope. Output stayed in a temporary directory.
The check used a declared placeholder video resource and did not decode media,
execute the original game, inspect reconstructed code or establish independent
original-game behavioral observations. It is stock configuration compatibility
evidence, separate from the specification-derived grammar expectations.

### Captured classic council text

Classic gameplay resource capture now freezes all three selected-language council
files in both F03 search/home layers before local gameplay composition. Future
eras, unvisited opinions, section fallback and absent alternatives survive the
existing OC2GRC01/02 save envelopes. `ClassicCouncilResources` compiles those owned
bytes with explicit video identities and a fresh parser workspace per preparation;
restoration and preparation never consult the filesystem. No ANARCHY text file is
inferred. Existing limits and wire encoding remain unchanged.

Legacy or partial archives remain loadable and report uncaptured council inputs
separately from observed missing files. Resource replacements retain the same
text context and prior bytes/absences. Capture is inert; malformed sections fail
only when prepared, while oversized capture rejects the candidate archive.
The native-file tests cover all 102 opinions, source removal, language/case/relative
resolution, replacement, legacy/partial capture and failure isolation. Video
resource admission, council session/UI integration and playback remain open;
this closes the text ownership step, not the wider M5 goal.

Validation: the full native suite passed 3,061 tests with the two existing
environment skips (isolated audio sink and Windows delete-sharing), including
the seven new council resource cases. The initial focused run exposed only a
test expectation for oversized capture's exception type; it was corrected to
the existing incomplete-recording API before the final build/run. Root/App
Release builds completed with zero warnings/errors; formatting and verification
passed for both solutions. Coverage remains 418 families and 2,973 shared groups,
and the dependency check passes for 44 projects. Compiled inputs match
Platform.Native (126), Base.Tests (131) and App (182); all 49 protected unrelated
hashes remain unchanged. Evidence uses `build/test-results/m5-council-resources-*`.
No Lua machinery or graphical flow changed, so their execution matrices were not
repeated. M5 stays active with browser/cross-platform execution deferred.

### Council command and native authored interaction

The desktop now offers High Council through the private `council.open` command.
Single-player and hotseat F04 invitations open the same child after acceptance.
Native scenario owners supply their archived selected council catalog, including
after owner restoration; hosts without an authored provider retain the existing
stock summary. Malformed declared native content fails instead of falling back
to unrelated prose.

`CouncilOperation` prepares all five P09 opinions once, retaining the actual
C03/C08 effects, then selects the initial Military dialogue. Category selections
are retained for the interaction. Revisiting a category, polling, repainting and
stale replies cannot rerun opinion calculations or draw new content choices.
Anarchy presents its authored chapter and disables ordinary categories. Closing,
cancelling or timing out preserves completed preparation effects; changed actors
cannot continue the private council. Selected chapters retain video references
and frame ranges, but this presentation currently displays captions only.

Seven shared groups cover preparation/selection retention, anarchy, cancellation,
failure/stock behavior, local/hotseat command privacy, F04 invitations and native
owner restoration before opening. The display-backed advisor suite now also
drives the High Council button, all five categories, stale controls and repeated
painting on ordinary/native owners, and captures both rendered council panels.
Classic authored dialogue/media binding, saving during pending council work,
dedicated native timer cases and video playback remain open. M5 remains active.

Validation: all seven focused council session groups passed. The final full native
suite passed 3,068 tests with the two existing environment skips (isolated audio
sink and Windows delete-sharing). The final display-backed advisor suite passed
349 checks, including the new council routes; native/stock panels were rendered
and the authored panel was visually inspected. Root/App Release builds completed
with zero warnings/errors, and formatting/verification passed for both solutions.
Coverage maps 419 families and 2,980 shared groups; the graph check passes for 44
projects. Compiled inputs match Session (461), FoundationCases (602), App (182)
and MapProbe (195). All 49 protected unrelated hashes remain unchanged. Artifacts
use `build/test-results/m5-council-session-*`. No Lua machinery changed; its shared
execution matrices were not repeated. Browser/cross-platform execution remains
deferred.

### Pending High Council command persistence

Explicit `council.open` commands now survive native save/resume in ordinary
single-player, native scenarios and hotseat. The new OC2CNL01 component retains
prepared opinions, source identity, selected response-node IDs, cached categories
and the current private prompt. OC2ONE12/OC2OWN16/OC2HOT11 embed it alongside the
actual pending command, accepted input, effects, exact cursors and delivery state.
All older mechanic layouts remain unchanged.

Restoration rebinds the selected chapters to the archived catalog and validates
possible paths under opinion, repeated-speaker, probability and chapter-limit
rules. It neither recalculates gameplay advice nor samples new content choices.
Queued commands, unanswered prompts and accepted replies resume through the
existing player action tail. Hotseat restores the original password gate before
exposing the council or advancing a saved reply; player-task and scenario grants
remain explicit and independently validated.

Six shared groups cover graph-path validation, operation snapshots and malformed
inputs, ordinary/native command navigation, queued cancellation, hotseat password
concealment and automation/scenario ownership. The desktop advisor probe also
opens a cold-restored pending council, changes its category and closes it through
the actual view. These are specification-derived and implementation regression
checks, not independent original-game observations.

This closes pending-save support for the explicit player command. Council work
nested in the F04 turn-notice continuation still needs its enclosing round state
persisted. Classic authored binding, video playback, dedicated native timer cases
and the broader M5 inventory remain open. Browser/cross-platform work is deferred.

Validation: all six focused checkpoint groups passed. The full native suite
passed 3,074 tests with the two existing isolated-audio/Windows-sharing skips
(3,076 total). The final display-backed advisor suite passed all 360 checks.
The initial UI fixture omitted the desktop owner's pending-command follow and
panel-attachment calls; after matching the actual load path, cold restoration
passed without a production UI change. Root/App Release builds completed with
zero warnings/errors. Both solution formatting/verification passes completed;
the final UI-fixture-only adjustment was also formatted and verified in the App
solution. Coverage maps 419 families and all 2,986 shared groups; the 44-project
graph check passes. All 49 protected unrelated hashes remain unchanged. Evidence
uses `build/test-results/m5-council-checkpoint-*`, with the final UI result under
`m5-council-checkpoint-ui-final2`. No Lua machinery changed, so its execution
matrices were not repeated.

### Pending turn-start invitations, councils and tutorials

F04's yielded turn-start notices now have an explicit continuation state. A save
retains the selected council city, invitation or prepared council, current private
prompt and tutorial phase. Restore does not repeat city draws, centering, turn
entry, upkeep or opinion preparation. Tutorial conditions still read live state at
their original boundaries; acknowledging one-city and expansion notices applies
the deferred last-city-turn update exactly once.

The OC2TNT01 component embeds an optional OC2CNL01 council. Ordinary, scenario and
hotseat round owners use OC2ONE13, OC2OWN17 and OC2HOT12 respectively to preserve
the surrounding round command, accepted reply, effects, delivery identities and
exact frontend cursor. Existing layouts are unchanged. A restored stock summary
stays stock even if a provider is available for future councils. Hotseat restores
the normal seat's authentication barrier and starts the human timer only after
its retained notices finish.

Five shared groups cover all tutorial phases, centering failures, live deferred
updates, stock/authored councils, category retention, accepted/unanswered replies,
cancellation and ordinary/native/hotseat restoration. The desktop advisor probe
also cold-restores invitations and selected councils into the actual view, then
accepts, navigates and closes them to human input. These are specification-derived
and implementation regression checks, not independent original-game observations.

This closes the enclosing F04 checkpoint gap. Classic authored council binding,
video playback, dedicated native timer-expiry cases and the broader M5 acceptance
inventory remain open. Browser and cross-platform qualification remain deferred.

Validation: all five focused checkpoint groups and seven existing notice/replay
groups passed. The final full native suite passed 3,079 tests with the two existing
isolated-audio/Windows-sharing skips (3,081 total). The display-backed advisor
suite passed all 391 checks. Root/App Release builds completed with zero warnings
or errors, and both solution formatting and verification passes completed.
Coverage maps 419 families and all 2,991 shared groups; the 44-project graph check
passes. All 49 protected unrelated hashes remain unchanged. Evidence uses
`build/test-results/m5-invited-council-*`. No Lua machinery changed, so its shared
execution matrices were not repeated.

### Classic authored council binding

The desktop classic gameplay adapter now supplies its captured council text to
P09's shared interaction. It compiles all three selected-language era files using
F03's existing scenario/home section fallback, admits the resulting graph and
caches it for the current resource set. Ordinary, classic-scenario and hotseat
owners use this adapter; native scenarios retain their declared native catalog.
Legacy uncaptured text and captured absence retain stock advice. Present malformed
or incomplete authored text reports preparation failure rather than silently
substituting stock content.

The catalog uses a deterministic compiled-document hash for pending-council
identity. Chapters retain classic era/start/end-frame operands separately from
admitted native video resources. This does not manufacture video resources or
load media. The existing council checkpoint preserves opinions, selected response
nodes and category cache, and restoration recompiles only retained text. It runs
no gameplay preparation or presentation draws. Existing desktop resource/save
layouts already retain the required text, so no new save version is needed.

The resource tests check full session admission, all eras, response frame ranges,
selection restoration, stable identity after source removal, captured absence,
legacy input and partial-content failure. The display-backed probe now loads real
ordinary and hotseat desktop files, opens all council categories, verifies literal
selected-language captions and section fallback, saves a selected category through
the actual transaction and restores its private view without the original files.
These remain authored contract and implementation regression checks. Video binding
and playback, dedicated native timer-expiry cases and broader M5 acceptance remain
open; browser/cross-platform work remains deferred.

Validation: all 50 focused council tests passed. The final full native suite
passed 3,080 tests with the two existing isolated-audio/Windows-sharing skips
(3,082 total). The desktop advisor suite passed all 417 checks; the rendered
classic hotseat council was visually inspected. Initial hotseat probe failures
were fixture setup errors (saved cursor and view/authentication/attachment order);
matching the real load sequence resolved them without a production UI change.
Root/App Release builds completed with zero warnings or errors. An earlier full
suite and formatting verification ended with termination code 143 and no failure
diagnostics; final checks were rerun sequentially. Evidence uses
`build/test-results/m5-classic-council-binding-*`, with the completed full suite
in `m5-classic-council-binding-native-final.log`. No Lua machinery changed.
Both solution formatting and final verification passes completed successfully,
including formatting the final UI fixture adjustment. Coverage maps 419 families
and all 2,991 shared groups; the 44-project graph check passes. All 49 protected
unrelated hashes remain unchanged.

### Council dismissal at hotseat turn expiry

This joins P09's required presentation contract to N03 §10's actual deadline.
An explicit High Council interaction previously remained pending after the native
turn timer cleared the human phase. It could keep the next hotseat round waiting
for a cosmetic council reply. The trusted desktop owner now withdraws an
unanswered council through normal cancellation as soon as the phase ends and
refreshes its private dialog without pumping gameplay.

Already accepted replies keep their queue position. The host checks again after
the accepted reply resumes: an accepted Close finishes normally, while a newly
selected category closes before the next view refresh. Earlier
opinion effects and presentation draws are retained, with no repeated appraisal.
Only the current human's explicit council is affected; F04 invitation/council
notices remain on their separate round path before timer startup. Authentication
is required, and the resulting queued cancellation uses the existing native
checkpoint format.

The shared `P09.council-turn-expiry` group covers stock, native and scenario-authorized
owners; unanswered/accepted input; repeated expiry checks; stale replies; retained
world/RNG/effects; and cold restoration of the queued cancellation behind the seat
password. The desktop advisor probe covers actual Avalonia timer expiry with stock
and authored councils, no gameplay pump during the wait, accepted-reply ordering,
a saveable expired boundary and the next normal human handoff. This is semantic
presentation/deadline integration, not a claim about original modal callbacks.
Video playback and broader M5 acceptance remain open. Browser/cross-platform
work remains deferred.

Validation: the focused expiry group passed, followed by 3,081 passing native
tests and the two existing isolated-audio/Windows-sharing skips (3,083 total).
All 494 desktop advisor checks passed, including the actual timer/council matrix.
Root/App Release builds completed with zero warnings or errors. Coverage maps
419 families and all 2,992 shared groups; the 44-project graph check passes.
Evidence uses `build/test-results/m5-council-timer-*`. No Lua machinery changed,
so its execution matrices were not repeated.
Both solution formatting and final verification passes completed successfully.
All 49 protected unrelated hashes remain unchanged.

### Independent native AVI decoder

The council content path already retains selected clip ranges, but the desktop
has no player. `NativeVideoDecoder` now supplies the independent P10 AVI boundary
needed by that player: owned captured input, explicit trusted FFmpeg/ffprobe paths,
validated stream metadata, closed frame ranges, ordered streaming BGRA and
optional range-trimmed PCM. Callbacks can pace frames without retaining a whole
decoded movie. Fractional frame rates use rational audio sample boundaries.
The decoder has no access to gameplay, resource selection, devices or UI clocks.

Malformed/unsupported metadata, out-of-range clips and failed decoder output
produce explicit failures. Cancellation and callback failure terminate/reap the
provider and discard temporary input. The [video profile](content/video-profile.md)
records supported inputs, memory/output bounds, time budgets and provider
provenance. This first qualification uses the separately installed Ubuntu
FFmpeg 8.0.1-3ubuntu2. Synthetic cases use no original game media; no original
or reconstructed game implementation was consulted.

Synthetic raw/Cinepak movies contain independently specified colors, with silent
and PCM variants. Tests check both inclusive endpoints, frame identity/order,
relative positions, exact trimmed samples at integer/fractional frame rates,
cancellation, callback failure, malformed resources and subsequent decoder reuse.
These are decoder regressions. Actual desktop frame/audio scheduling, private
council resource delivery, completion/skip controls, pinned provider deployment,
broader original-media qualification and M5 acceptance remain open. Browser
product work remains deferred. No Lua machinery changed.

Validation: the final full native suite passed 3,088 tests with the two existing
isolated-audio/Windows-sharing skips (3,090 total), including all seven decoder
cases. Root/App Release builds completed with zero warnings or errors. Coverage
maps 420 families and all 2,992 shared groups; the 44-project graph check passes.
Evidence uses `build/test-results/m5-native-video-*`; the tools receipt records
both executable hashes and full version/configuration output.

An additional temporary harness invoked the built adapter against the supplied
installation's `LOSER.AVI` (SHA-256
`a3c50995d3819de9957cf0f6bfdf27962ff10f5a73ebfae0960775c42b613581`).
It decoded all 244 Indeo 4 frames at 320×120/15 fps, with no audio, producing
37,478,400 streamed BGRA bytes. The source remained outside the repository;
no game executable was opened or copied. The receipt and harness are retained as
`m5-native-video-installed.json` and `m5-native-video-installed-probe.cs`.
This is one real-media decoding smoke check, not an independent gameplay
observation, pixel oracle, playback timing test or full original-media gate.
Both solution formatting and final verification passes completed successfully.
All 49 protected unrelated hashes remain unchanged.

### Pinned Linux video provider and publication

The independent decoder now has a distributable provider. `dependencies.json`
pins the official FFmpeg 8.0.4 source archive. `build_video.py` compiles internal
decoders and the AVI/raw-output/filter profile with file/pipe protocols, no
network or optional external-library detection, and no GPL/nonfree/version-3
configuration. Both executables statically include FFmpeg libraries and retain
only OS runtime library dependencies. Other platforms remain deferred.

Linux desktop build/publish now verifies and copies both tools, their receipt,
the exact unmodified source archive, full license, rebuild recipe and builder
provenance into `video/`. The ordinary dependency-notice collector includes that
material's identity and checks missing or altered files. Build verification also
checks versions, license banners and linked libraries. Fixture tests reject
changed/omitted artifacts, changed profiles, relabelled source and omitted
publication inventory. The initial build caught the license check's assumption
about banner line wrapping; normalizing whitespace fixed the verifier. Actual
decoder tests then caught the difference between FFmpeg's configure muxer name
and its CLI format name. Correcting the profile enabled float PCM output; the
builder now checks the actual muxer/demuxer/protocol inventory before publication.

The decoder tests can now use a separate system encoder to create known fixtures
while using only the pinned provider to probe/decode them. Linux CI builds this
provider and exercises those tests before desktop publication. The
[video profile](content/video-profile.md) documents build/offline commands and
publication contents. No original/reconstructed game implementation was used.
Playback scheduling, council resource binding/controls and broader M5 acceptance
remain open. Browser/cross-platform work remains deferred; no Lua machinery
changed.

Validation: all seven native decoder cases passed with the pinned tools and a
separate fixture encoder. All four builder and twelve notice tests passed.
Root/App Release builds completed with zero warnings or errors. Actual
framework-dependent Linux desktop publication completed, with 28 locked packages
and 35 notice files. The copied provider passed executable/source/profile
verification, and the normal publication verifier retained its dependency entry.
The published tools also decoded all 244 frames of the installation's Indeo 4
`LOSER.AVI`; source identity remains the earlier recorded hash. No display/audio
playback or original gameplay observation is claimed by that smoke check.

Evidence uses `build/test-results/m5-video-package-*`, including the actual
publication under `m5-video-package-published`, its receipt and the installed-media
probe/harness. Coverage maps 420 families and all 2,992 shared groups; the
44-project graph check passes. This change affects provider packaging and fixture
selection, not gameplay/session code; the focused decoder/publication tests were
run, and the earlier full-native-suite receipt retains its original scope.
Both solution formatting and final verification passes completed successfully.
All 49 protected unrelated hashes remain unchanged.


### Native council video playback and private retained queries

The Linux desktop now plays native authored council clips through the packaged
independent AVI provider. `NativeVideoPlayer` schedules relative frame times,
holds the last frame through its interval, owns the PCM playback lifetime and
serializes replacements until cancellation releases the previous decoder/audio.
Invalid media returns a visible unavailable diagnostic. Video completion, failure,
skip and replay never submit a council reply or change prepared game effects.

The session exposes a private retained chapter query for the exact current
command/interaction. It checks participant and observer access and traverses the
owning explicit or F04-invited council without appraisal, source reads or random
draws. Hotseat owners additionally require normal seat authentication and no
concealed/handoff/password-change state. Restored native owners use the already
captured clip bytes. Accepted responses immediately make the query unavailable.

The dialog renders owned BGRA frames, captions, skip and replay controls. Every
asynchronous frame checks a presentation generation; category replacement,
accepted replies, detach and actual hotseat expiry clear the bitmap and invalidate
late callbacks. Skip leaves the council pending, and replay uses the same selected
chapter ranges. Classic frame operands without admitted AVI bytes report missing
video; classic AVI capture/binding remains open. Browser and cross-platform work,
other P10 flows and physical audio/video alignment remain deferred or unqualified.

The synthetic desktop matrix renders a four-frame silent AVI and checks skip,
replay/completion, category replacement, accepted close, source-free restored
bytes, authentication and an actual deadline without pumping gameplay. It also
deliberately delivers callbacks after skip and expiry to check concealment.
The rendered council screenshot was inspected. This is authored regression
coverage, not an original-game observation or physical audio qualification.
The first provider run caught an uncaught invalid-data exception, now reported
as unavailable. The full native run also caught the extra hotseat round wrapper
in invited councils; the query now follows that wrapper with ownership checks.

Evidence uses `build/test-results/m5-council-video-*`. No Lua machinery changed.

Root/App Release builds completed with zero warnings or errors. Both required
formatting passes and their final verification passed. The final desktop advisor
matrix passed all 505 checks with video enabled. Coverage maps 420 families and
all 2,993 shared groups; the 44-project graph check passes. All 49 protected
unrelated file hashes remain unchanged.

The final full native suite passed 3,091 tests with two existing platform skips
(isolated audio output and Windows delete-sharing). All nine video provider/player
cases ran with the pinned decoder tools and a separate synthetic-fixture encoder.
The earlier failed run is retained separately; the final receipt is
`m5-council-video-native-final.log`.


### Classic council movies in owned resources and replay

The desktop maps P09's three normal era movie identities into VIDEO beneath the
selected scenario/install media locations, using scenario precedence and native
case/relative resolution. `ClassicCouncilVideos` captures all three choices,
including absence, under a combined 128 MiB payload limit. Empty or malformed
scenario files remain the selected input; they do not silently fall back. Capture
is inert, and playback diagnoses unsupported files/ranges. Stock anarchy/flavor
movie selection and original CD/drive discovery are not added by this path.

OC2CVD01 owns those immutable movie bytes and identities. OC2GRC03 carries it
alongside optional graphics, while legacy GRC01/02 images remain loadable and
canonically writable with uncaptured video. The captured resource resolver binds
each classic chapter's exact frame operands without changing captions, condition
interpretation, response identity, RNG or opinion preparation. Wave/graphics edits
and scenario-folder changes preserve the council set with its original text.

Ordinary media archives and OC2ENV04 retain the initial movie component for
source-free replay. Their bounded outer budgets include its declared allowance;
individual existing text, wave, storage, graphics and gameplay-tape limits remain
unchanged. Saved paths are identities, never permission to reopen files. Actual
ordinary/hotseat desktop saves restore selected chapters and render captured AVI
frames after the original directories are deleted, with seat authentication still
required. The synthetic fixture does not qualify unavailable original council
movies or physical audio/video synchronization.

Evidence uses `build/test-results/m5-classic-council-video-*`. Browser/cross-platform
work remains deferred; no Lua machinery changed.

Validation: all 35 focused classic-resource tests passed. The final full native
suite passed 3,095 tests with the two existing isolated-audio/Windows-storage
skips. All 509 advisor UI checks passed with video enabled, including decoded
classic frames after source deletion and private cold restoration; the final
hotseat screenshot was inspected. All 1,605 editor checks passed. Ordinary replay
passed its two frozen-input cases and all fourteen generated/loaded/setup cases
with standard/custom rules, retaining movie bytes through source-free replay.

Root/App Release builds completed without warnings or errors; both required
formatting passes and final verification passed. Coverage maps 420 families and
all 2,993 shared groups, and the 44-project graph check passes. All 49 protected
unrelated file hashes remain unchanged. The supplied installation has council
text but no council AVI files, so these checks make no original-council-media or
physical A/V qualification claim.

## Private desktop throne viewing

The desktop now offers a read-only throne room for the authenticated normal
player. `ReadThrone` copies all eight piece levels, seven overlay flags and the
signed progress count without constructing a score service or awarding progress.
Hotseat password/handoff/interjection gates expose no room; the UI discards its
snapshot on concealment, native timer expiry, revision change and detachment.
Opening the room holds the normal information boundary while native timers and
pending commands remain live. Piece and decoration numbers preserve exact stored
identities; this slice does not assign undocumented semantic artwork names.

The original upgrade mechanics remain separate. Authored THRONE/ADDTOTHRONE text,
upgrade presentation and broader continuation qualification remain open. Browser
and cross-platform delivery remain deferred. Evidence for this boundary uses
`build/test-results/m5-throne-*`; it is specification-derived regression coverage,
not independent original-game evidence.

Validation passes 3,097 native tests (two existing platform/opt-in skips), 238
classic/native graphical checks, and both hotseat owner deadline runs. The latter
retain authentication, timer expiry without a game pump and the next normal
handoff. The 800×600 classic/native throne captures were visually inspected.
Root and desktop builds report no warnings or errors; the coverage ledger
accounts for all 2,995 shared groups across 420 families. Protected unrelated
files remain unchanged.

## Authored throne upgrade text

The selected classic game-message file now supplies `THRONE` and `ADDTOTHRONE`
through the existing captured resources. The P09 reader follows F03 mode-1
windows, preserves commas, literal markers, blanks/comments and one trailing
space per line, and requires an explicit `@` terminator. Missing sections retain
stock prose; present empty sections remain empty. Malformed input fails rather
than falling back, and fragments over 65,536 characters are rejected explicitly.

Actual F04 global-turn upgrades capture both fragments once before presenting
choices. Polling and drawing cannot reread content or repeat progress. The same
binding reaches generated and restored classic desktop owners without a save
format change. A semantic “Leave room unchanged” choice declines the upgrade
while continuing the turn and retaining earned progress; whole-command
cancellation retains its separate scheduler meaning. Accepted selections keep
the existing piece/overlay identities and one-time mutation.

This closes the classic authored-text binding, not full pending-throne native
continuation. Saving at a pending global-turn upgrade remains unsupported;
settled accepted/declined state and its captured source files are retained.
Native text-profile coverage and the broader M5 presentation gates remain open.
Evidence uses `build/test-results/m5-throne-text-*` and authored cleanroom fixtures.

The graphical advisor probe passes 512 checks, including both real desktop throne
outcomes and cold save restoration. The 1000×800 authored upgrade capture was
visually inspected with its introduction, selection text, all eight feature
choices and the explicit decline action visible. Pending upgrade checkpointing
is deliberately not claimed by this evidence.

The final native suite passes 3,102 tests with two existing platform/opt-in skips.
Root and desktop builds report zero warnings/errors. Coverage maps all 2,999
shared groups across 420 families, and the 44-project dependency graph passes.
All 49 protected unrelated files retain their original hashes.

## Native throne checkpoints and disabled scenario mode

Commits `44e0f8d3` and `bd798ad6` close the later persistence gaps left open by
the authored throne-text record above. Pending throne upgrades now retain the
awarded progress, exact room state, prompt and queued response in OC2THR01 and
its enclosing owner formats. Restore continues after the already completed
turn prefix. The earlier checkpoint evidence passed 3,105 native tests with two
expected skips and 548 graphical advisor checks.

Disabling scenario mode now preserves a native package, its captured content and
existing explicitly authorized scenario choices through manual saves and
autosaves. OC2SCN05 represents a capsule with both classic scenario status bits
clear; opening it does not re-enable either bit. Initial scenario admission and
new authority grants keep their existing gates. This later fix passed 3,108
native tests with two expected skips, 81 automation tests and 1,606 graphical
editor checks; root/App/Automation builds and root/App formatting checks passed.
The resource-envelope desktop test uses the no-task persistence provider, so it
does not expand the recorded Lua task qualification. Evidence prefixes are
`m5-throne-checkpoint-` and `m5-mode-continuation-` in `build/test-results/`.

## Selected authored desktop credits

P10 credits now have native document admission, classic text import and desktop
About selection. Native records preserve headings, blanks, literal Unicode,
empty/repeated text and extra pack identities. Classic input maps base,
multiplayer, fantastic-worlds and scenarios to CREDITS, MPCREDITS, FCREDITS and
SCREDITS, always selecting section CREDITS through F03. Mode-1 trimming/window
semantics remain, one leading caret means heading, and EOF or an @ line ends the
section. Failure is diagnosed and every reader is closed. SC.TXT is not a fallback.

Classic gameplay resources capture all four selected-language search/home inputs,
including explicit absences, before play. Existing native envelopes retain them
without a version bump. Older archives distinguish uncaptured credits from an
observed missing file and never reopen saved filesystem paths. Native selection
uses the retained locale's documents; absent native records cannot borrow classic
text. The pure local-owner preparation boundary is independent of Civilopedia
rules and private technology facts.

The desktop view switches standard and authored identities, wraps literal text,
keeps emphasis and blank rows, and supports Close/Escape. It submits no gameplay
command, releases content on detach/handoff, and yields to the actual native
turn deadline. Missing, empty and failed content have distinct results. The new
tests compare world bytes, both RNGs and command cursors, exercise source-free
archives/owner restore and desktop cold save/resave, and render classic/native
views. These are authored specification and implementation checks, not independent
original-game observations. Complete standalone catalogs, original-peer timing,
browser delivery and the remaining M5 gates are still open.

Validation: root/App Release builds report zero warnings/errors; required
root/App formatting and full formatting verification pass. All 3,115 native
tests pass, with two expected skips (audio device opt-in and Windows delete-share
semantics). Native video tests were enabled. All 585 graphical advisor checks
pass, including the new credits flows; council video playback was not opted in
for this graphical run. Coverage/graph checks account for 421 API families,
3,011 shared groups and 44 projects. Logs and rendered credits use the
`build/test-results/m5-credits-` prefix. The 49 protected unrelated files remain
byte-identical to their pre-task hashes.

## Scenario state and technology command integration

The native scenario-owner tests now join M5-R02/R03 declared state to real player
and scenario commands. A compound state/Radio gate changes Temple content,
Barracks upkeep and naval movement allowance. State alone is insufficient, a
real scenario technology grant enables the operands, and withdrawing state
disables them while retaining the advance. The next city turn deducts the actual
custom upkeep. Repeated report reads leave world bytes and both RNGs
unchanged.

Production and terrain-work choices expose the declared restriction identity.
Scenario authority serializes pending permission changes: concurrent player
submissions are rejected without command history, and resubmitting a stale choice
uses the new permission. Earlier accepted production remains selected. Accepted
fortress work completes through normal human selection after permission is
withdrawn; ordinary Sleep commands let the worker run before ending each turn.
Native saves retain both a queued variable write and unfinished worker orders.
Restored completion and recorded replay match the final world and both RNGs.

These authored fixtures exercise the existing implementation; no game algorithm
was changed. They qualify the named native-owner joins, not all scenario rule
sites, editor/AI/hotseat callers or independent original-game compatibility.
Browser delivery and the wider M5 exit gates remain open. Evidence uses the
`build/test-results/m5-scenario-rules-` prefix.

Validation: all 3,118 native tests pass with two expected platform/audio skips;
native video tests were enabled. Root Release build and formatting verification
pass with zero warnings/errors. Coverage maps 3,014 shared groups across 421
families, and the 44-project graph passes. All 49 protected unrelated files
retain their prior hashes. No graphical or browser run was required for this
shared-test-only change.

## Desktop city image imports

The World editor now offers City graphics independently of rule drafts. Choose
city images, fortifications/airbases or civilization flags, inspect source cells,
then confirm replacement of that group. Closing or changing sections cancels an
unsubmitted selection and ignores late file-picker results; accepted imports
remain. The original image files are not overwritten. Native saves retain the
accepted graphics through the existing resource archive.

Trusted inspection resolves S04's 48 city targets and 20 miscellaneous choices
under enabled idle editor authority and a current revision. Imports acquire a
short gameplay/save hold around source and publication callbacks, releasing it
on success or failure. Other sheet groups, city markers and civilization colors
remain intact. Native replay v31 records city-import authority and uses the
existing graphics journal, including mixed unit/rule/city sequences.

This closes desktop bulk city-family import authority and its resource flow.
It does not close pixel editing, single-image acceptance, original-readable sheet
output or independent original-game interoperability. The S04 encoded-color and
P03/S04 connected Hills/Mountains questions remain separate open contracts.
Evidence uses the `build/test-results/m5-city-assets-` prefix.

Validation passes 3,121 native tests with two expected platform/audio skips;
native video cases were enabled. Root/App Release builds report no warnings or
errors, and required formatting and verification pass. The graphical editor suite
passes 1,784 checks, including ordinary/native city imports, cold resource replay,
late picker cancellation and visible preview-pixel assertions. Both final city
confirmation captures were visually reviewed. Coverage accounts for 3,017 shared
groups across 421 families and the 44-project dependency graph passes. All 49
protected unrelated files retain their pre-task hashes.

## Classic asset-sheet export

Image import panels now offer Export accepted images with a separate destination
confirmation. The trusted exporter requires the current rule parent or enabled
idle city editor, rejects stale selections and preserves the staged rule draft.
Only accepted graphics reach the writer; unsubmitted picker previews stay local.
Successful output replaces the selected scenario BMP atomically without a backup
or GIF. ICONS technology and building writers retain their distinct scopes; other
families use the S04 complete-sheet traversal and preserve untouched source regions.

A missing required backdrop loads from installation EDITORPT.GIF, retaining raw
color9. Missing/malformed sources and output failures are reported while preserving
accepted live images and an existing output file. Native saves retain the original
lossless archive independently of BMP publication. Replay v32 captures exact input
archives, file reads and output outcomes, then verifies composition without writing
to or reopening recorded filesystem paths.

The desktop ordinary/native owner probes join actual exports to mixed graphics
history, cold saves and source-free replay. Shared host cases cover all five editor
parents, rejection without reads, failure cleanup, RNG/world preservation and forged
replay outcomes. Independent original-game import of these exported sheets, pixel
acceptance and the remaining M5 gates are still open. Evidence uses the
`build/test-results/m5-asset-export-` prefix.

Validation passes 3,127 native tests with two expected platform/audio skips;
native video cases were enabled. Root/App Release builds report zero warnings
and errors, and required formatting plus verification pass. The graphical editor
suite passes 1,882 checks, including explicit oversized-source rejection, cancelled
and failed exports, accepted pixels versus unsubmitted previews, native saves and
source-free replay. Final unit, technology and city export confirmations were
visually reviewed. Coverage maps 3,021 shared groups across 422 families, and the
44-project dependency graph passes. All 49 protected unrelated files retain their
pre-task hashes. The mixed graphics probe keeps one representative sheet export
per recording within the unchanged 64 MiB production limit; shared export replay
cases cover every admitted parent and read/write failures.

## Scenario-rule target and caller boundaries

Native scenario integration now exercises declared permissions across actual editor
unit destruction and recreation. A previously eligible worker target stays invalid
after its slot is reused, including when the replacement belongs to another
civilization. Stale and foreign commands return `unit_not_available`, reveal no
work choices and leave world/RNG unchanged. A fresh owned replacement resolves its
own current eligibility. Native owner restoration and replay preserve these results.

The trusted terrain editor can place a fortress while the scenario permission
blocks the player work command, preserving S03's separate authority and W04's
player-only gate. A03 terrain recommendations read an authored farmland condition
after actual scenario-variable commands: closed, open, cold-restored open and
closed again. Repeated recommendations change neither world nor RNG. Both flows
retain their native owner/replay evidence.

These checks extend M5-R02's integrated boundaries; they do not qualify full AI
turns, same-incarnation city/unit ownership transfer, other editor callers or
independent original-game behavior. Browser work remains deferred. Evidence uses
the `build/test-results/m5-rule-boundaries-` prefix.

Validation: all six affected scenario-rule integration groups pass. The root
Release build reports zero warnings/errors; root formatting and verification
pass. Coverage maps 3,024 shared groups across 422 families, and the 44-project
dependency graph passes. All 49 protected unrelated files retain their starting
hashes. This shared-test-only change required no graphical or browser rerun.

## Scenario-rule production after city capture

An authored native scenario now drives an actual player move into an enemy city
whose retained production is a Bank. Its rule requires both a declared campaign
permission and Radio. The old owner knows Radio; the new owner receives it only
through the scenario technology command in the selected cases. The actual scenario
editor disables conquest technology so capture cannot accidentally satisfy that
independent requirement. A second rival city prevents this case from becoming a
victory-flow test.

C09 retains Bank production only when both requirements pass. Either missing
requirement selects the fixture's sole available defender before the mandatory
P06 city window. The city keeps its token through ownership transfer; the player's
production query changes from unavailable foreign information to current owned
choices with the correct rejection identity. Native saves after completion and
producer-free replay retain the resulting world and RNG state.

This qualifies human conquest production repair for these declared requirements.
Suspended capture-window save/resume, other transfer modes, full AI turns and the
broader M5 gates remain open. Evidence uses `build/test-results/m5-rule-capture-`.

Validation: the registered capture group passes all three permission/knowledge
paths, including explicit pre-capture knowledge and retained-production checks.
Root Release build, formatting and formatting verification pass with zero build
warnings/errors. Coverage maps 3,025 shared groups across 422 families, and the
44-project dependency graph passes. All 49 protected unrelated files retain their
starting hashes. This shared-test-only change required no graphical/browser rerun.

## Capture production retained state

C09's production continuation now captures its entry, actual supported-unit
loss/lifecycle child, required P06 city visit and completion. Restore rebinds
those values without repeating loss, production repair, exploration or the
CityProcessing entry store. Only a reply to the retained window performs its
close store. AI completion restores without another C06/A02 selection.

Authored core tests compare native-cloned world and RNG state before and after
resuming entry, a nested espionage pretext, the city visit and completion.
Retained city/owner/call identities and child phases are validated, and callbacks,
failed operations and disposed operations cannot publish checkpoints.

This is a core prerequisite for suspended capture saving. The enclosing capture
and movement operations, native continuation codecs and actual desktop save/load
admission remain open. It is not original-game observation or browser evidence.
Validation logs use `build/test-results/m5-capture-production-state-`.

Validation: all 34 C09 groups and the native scenario captured-production group
pass. Root Release build has zero warnings/errors; root formatting and formatting
verification pass. Coverage accounts for 3,028 shared groups across 422 families,
and the 44-project dependency graph passes. All 49 protected unrelated paths
retain their starting hashes. No graphical or browser code changed.

## Population and partisan retained state

C09 population loss now retains entry, the actual C01 deletion/lifecycle child
and completion. Its size change and conditional choice are already accepted
when deletion suspends. Restore does not repeat them, and the parent's remaining
city identity changes to None only after route, wonder and spatial cleanup.
Authored tests compare a native-cloned pending deletion and verify one-time
removal publication, conditional choices and inert completion.

Partisan creation now uses explicit state instead of an iterator. It retains the
computed count/veteran threshold, attempt index, selected coordinates, successful
count, most recent allocation result, actual U01/W03 child and completed cosmetic
failures. Tests restore at first and later S02 contacts, including a later contact
after the first unit's fortification, veteran choice and sound. Subsequent terrain
queries remain live. Negative counts, late allocation failure, callback capture,
malformed children, required notice failure and disposal are covered.

These are core continuation prerequisites. Civil war, the enclosing capture and
movement states, native codecs and desktop suspended-capture admission remain
open. No browser or independent original-game evidence is claimed. Validation
logs use `build/test-results/m5-capture-children-`.

Validation: all 41 C09 groups and the native scenario captured-production group
pass. Root Release build has zero warnings/errors; formatting and verification
pass. Coverage maps all 3,035 shared groups across 422 families, and the
44-project dependency graph passes. All 49 protected unrelated files retain
their starting hashes. No graphical or browser code changed.

## Civil-war retained state

V01 civil war now uses explicit permission, creation and fallback-transfer phases.
Its checkpoint owns the selected rebel, original capital and position, raw region
population sums, actual S02 and civilization-creation children, captured fallback
target, transferred population and completed presentation failures. Region sums
remain those from before creation, while later city scans use live ownership,
positions and bounds. Candidate-search budgets remain inputs to each advance.

Restore does not invoke the ordinary creation-entry callback. A pending creation
requires an inert factory that reconstructs the exact saved child; missing or
mismatched factories fail. Authored tests retain multiple NoSchism actions even
with events-loaded clear, pause on real Library government decisions, change
live sizes/capital preferences, and restore accepted fallback work into a
native-cloned world. Terminal restore, malformed states, faults, disposal and
callback reentry are covered.

This completes the core civil-war checkpoint prerequisite. It does not add the
enclosing capture/movement checkpoints, their native file codecs or desktop
suspended-capture save admission. Browser and independent original-game evidence
remain outside this change. Logs use `build/test-results/m5-civil-war-state-`.

Validation: all 11 civil-war groups, five schism groups, 41 C09 groups and the
native scenario captured-production group pass. Root Release build has zero
warnings/errors; formatting and formatting verification pass. Coverage accounts
for 3,040 shared groups across 422 families, and the 44-project dependency graph
passes. All 49 protected unrelated files retain their starting hashes. No
graphical or browser code changed.

## City-capture parent retained state

C09 capture and incitement now use explicit parent phases. Checkpoints retain the
original city, owners and center, cached name and numeric presentation state,
restoration flag, remaining city, replacement capital, plunder and exactly one
actual pending child. Palace replies use the retained destination and cost; the
later plunder clamp still reads live gold. Restore binds the existing civil-war,
population, CityTaken, technology, production, elimination or partisan child
without repeating accepted effects. Final founder and capture-turn stores wait
until all children finish.

Authored core tests cover every child kind, all capture modes, incitement, negative
incitement, entry and completion, changed live names/gold, one-time effects,
malformed state, callback reentry, faults and disposal. These are specification-
derived continuation tests. Session P06 presentation state, enclosing movement,
native continuation codecs and desktop suspended-capture save admission remain
open. Browser and independent original-game evidence remain outside this change.
Validation logs use `build/test-results/m5-capture-parent-`.

Validation: all 49 C09 groups, seven incitement groups, the retained CityTaken
trigger and native scenario captured-production group pass (58 groups). Another
199 movement, special-movement, combat, paratrooper and related caller groups
pass. Root Release build has zero warnings/errors; formatting and formatting
verification pass. Coverage maps all 3,048 shared groups across 422 families,
and the 44-project dependency graph passes. All 49 protected unrelated files
retain their starting hashes. No graphical or browser code changed.

## Movement finish child checkpoints

U05 aircraft and Coast-bound finish now retain entry, actual basic/cargo-aware
loss children and completion. Their checkpoint owns the original loss slot/type,
shared movement operands and completed presentation diagnostics. Restore binds
an equal reconstructed movement object without rerunning fuel checks, coast
choices, sounds or deletions. It forwards an inert recreation factory when the
actual lifecycle child is waiting on civilization creation. The loss notice still
reads the current type name, local-human flag and observer after its child ends.

U04 long-move checkpoints retain entry, the accepted warning and completion.
Restoring a warning preserves its actor and target and does not increment the
timer again. Replies still update the retained slot's live order and timer.
Shared U02 movement snapshots retain the original slot bound, answer, origin,
local-human/work/attack flags and options rather than deriving them from a later
world.

Authored tests compare native-cloned continuations for basing, survival, basic
and cargo-aware loss, actual espionage pretexts, recreation/Library grants and
long-move replies. They cover changed live notice data and orders, one-time
effects, inert entry/completion, malformed states, faults, disposal and callback
reentry. These core prerequisites do not yet provide hut/enclosing movement
checkpoints, session presentation, native codecs or desktop pending-movement
saving. Browser and independent original-game evidence remain outside this
change. Logs use `build/test-results/m5-movement-tail-state-`.

Validation: all 121 U02, U05, U04 long-move and native scenario captured-production
groups pass, including rejection of unstarted deletion children in pending-loss
checkpoints. Root Release build has zero warnings/errors; formatting and formatting
verification pass. Coverage maps all 3,054 shared groups across 422 families, and
the 44-project dependency graph passes. All 49 protected unrelated files retain
their starting hashes. No graphical or browser code changed.

## City-creation retained state

C01 city creation now has explicit entry, defender and completion phases. Its
checkpoint retains the allocated city slot and actual U01/W03 contact child.
Restore does not repeat allocation, token assignment, naming, production
selection or first-AI-city catch-up work. The route, environment, area and
commodity tail still runs after defender contact and reads the live state. The
legacy synchronous creation entry keeps its existing behavior.

Authored tests compare native-cloned entry/completion, reused city holes and a
wrapped-zero token. Pending defender tests restore actual S02 contact, retain
city/unit identities, change terrain/name/size/production during the decision,
and compare completion against uninterrupted execution. City-limit completion,
invalid phase/child identity, failure, disposal and callback capture are covered.
This is a core prerequisite for retained hut rewards. Hut/enclosing movement,
session presentation, native continuation codecs and desktop pending-movement
saving remain open. Browser and independent original-game evidence remain
outside this change. Logs use `build/test-results/m5-city-creation-state-`.

Validation: all 199 C01, W06, U02, affected accelerated-start and A03 founding-site
groups pass. Root Release build has zero warnings/errors; formatting and
formatting verification pass. Coverage maps all 3,058 shared groups across
422 families, and the 44-project dependency graph passes. All 49 protected
unrelated files retain their starting hashes. No graphical or browser code changed.

## Hut reward checkpoints

W06 hut entry now retains explicit outcome and child phases, the captured entrant
and point, redirect index, actual C01/U01/V03 children, accepted city visit and
completed cosmetic diagnostics. Restore binds the same shared movement operands
without replaying initial draws, notices or accepted rewards. The repeating
0→5→4 cycle remains bounded per resume without an invented total cap. Late city
awards, unit home changes and barbarian visibility/stride reads preserve their
original position after the relevant child.

Authored tests compare native-cloned entry/completion for ignored entries and
all primary outcomes, repeated redirect checkpoints and actual government grants.
Actual mercenary/nomad and first-AI-defender contact tests retain reward identities,
change live local-human/year inputs, and verify one-time awards. City visits retain
the accepted name/token and prior cosmetic diagnostics. Invalid child identities,
changed shared movement, fault/disposal and callback capture are rejected. These
are core continuation checks; enclosing movement, session presentation, native
codecs and desktop pending-movement saving remain open. Browser and independent
original-game evidence remain outside this change. Logs use
`build/test-results/m5-hut-state-`.

Validation: all 186 C01, W06, U02 and native scenario captured-production groups
pass. Root Release build has zero warnings/errors; formatting and formatting
verification pass. Coverage maps all 3,064 shared
groups across 422 families, and the 44-project dependency graph passes. All 49
protected unrelated files retain their starting hashes. No graphical or browser
code changed.

## Movement-finish parent checkpoints

U02 ordinary arrival and common finish now retain explicit entry, capture,
revelation, aircraft/coast, hut, long-move and completion phases. The checkpoint
owns the original step/finish inputs, separately captured finishing unit, shared
movement operands, actual pending child and completed diagnostics. Inert restore
binds equal shared movement and forwards the recreation factory to capture/loss.
The selected actor is still reloaded after capture, and cleanup still compares
the original slot bound before returning its full result. C09's evolving numeric
text slot remains child state, separate from movement's original capture input.

Authored retained-service tests compare uninterrupted/restored world images and
check one-time landing counts, capture-selected actors, timer increments, actual
S02 revelation, aircraft/coast loss, repeated hut redirects, unit rewards, grants
and accepted city visits. Loss tests preserve the prior result until cleanup,
where a changed unit bound correctly overrides it. Entry/completion restoration,
malformed child identities, unequal shared movement, faults, disposal and callback
capture are covered. These are core continuation tests; cold owner/native codecs,
prepared Session reports, the outer dispatcher and desktop pending-movement saving
remain open. Browser and independent original-game evidence remain outside this
change. Logs use `build/test-results/m5-movement-finish-state-`.

Validation: all 241 U02, W06, C09, U05, U04 long-move and native scenario
captured-production groups pass. Root Release build has zero warnings/errors;
formatting and formatting verification pass. Coverage maps all 3,070 shared
groups across 422 families, and the 44-project dependency graph passes. All 49
protected unrelated files retain their starting hashes. No graphical or browser
code changed.

## Movement-admission choice checkpoints

V04 attack confirmation now retains entry, accepted warning/party text and its
blocked/completed result. Restore does not repeat treaty/alive admission; an
accepted reply still runs the live senate and allowance-notice rules. U05 landfall
retains its selected passenger, ship prompt, shared movement and restart result.
Restoration does not rescan after passenger eligibility changes or reset the
already cleared captured bound. U02 expulsion now retains entry, its accepted
offer/choice and completion with cosmetic diagnostics. It restores without
repeating qualification or text capture, while later role/city/human/autoplay
and race reads keep their specified live behavior.

Authored tests restore pending choices into independently decoded worlds and
compare continuation bytes, random state and presentation effects. They exercise
all attack warning kinds/replies, altered live senate state, accepted passengers
that no longer qualify, later autoplay changes, expulsion role changes and
one-time attitude sampling. Entry/completion, invalid identity/shared operands,
fault/disposal and callback capture are covered. These are core prerequisites;
land/foreign-unit/foreign-city and combat parents, the enclosing dispatcher,
prepared reports, native codecs and desktop pending-movement saving remain open.
Browser and independent original-game evidence remain outside this change.
Logs use `build/test-results/m5-movement-admission-state-`.

Validation: all 257 U02, U05, V04 and U06 groups pass. Root Release build has zero
warnings/errors; formatting and formatting verification pass. Coverage maps all
3,076 shared groups across 422 families, and the 44-project dependency graph
passes. All 49 protected unrelated files retain their starting hashes. No
graphical or browser code changed.

## Nuclear-action and foreign-city checkpoints

U07 action now retains entry, its ordered unit-pass position, selected stack and
actual U01/V01 loss/recreation child, and completion. Restore does not repeat
notice, SDI, animation, diplomacy or earlier deletions. Later neighbor lookups
remain live, and the separate blast still starts only after all unit loss ends.
U02 foreign-city admission now retains its original/shared mover, captured victim
and actual attack, nuclear or intercepted cargo-loss child. Detonation clears
the original pair's aggression after the blast; interception finishes cargo loss
before redrawing the origin and restoring the original mover.

Authored tests compare native-cloned nuclear entry/completion, first/middle/
center-last pending loss, changed later neighbors and actual recreation research
grants. Retained-service foreign-city tests compare uninterrupted execution at
attack, detonation and interception, including changed city ownership and
cosmetic diagnostics. Entry/completion, malformed child identities, unequal
shared movement, fault/disposal and callback capture are covered. These are core
continuation checks; land/foreign-unit and combat parents, the outer dispatcher,
prepared Session reports, native codecs and desktop pending-movement saving
remain open. Browser and independent original-game evidence remain outside this
change. Logs use `build/test-results/m5-nuclear-city-state-`.

Validation: all 252 selected U07, U02, U06, V06, A06 nuclear and G07 loaded-owner
nuclear-delivery groups pass. Root Release build has zero warnings/errors;
formatting and formatting verification finish without diagnostics. Coverage maps
all 3,083 shared groups across 422 families, and the 44-project dependency graph
passes. All 49 protected unrelated files retain their starting hashes. No
graphical or browser code changed.

## Combat entry and bounded-round checkpoints

U06 entry now retains captured preparation, movement options, the prior charge,
actual V04 warning and terminal result. Restore binds an equal shared combat
workspace without charging or admitting again. Accepted replies still use live
alliance, treaty/government and difficulty inputs. Damage rounds now retain
initialization, the finite batch budget, next primary/reroll ordinal and result.
Completed damage stays in the world; restore performs no HP query, draw or
animation. Later HP and normal-combat reads retain their original ordering.
Shared workspace snapshots own cache, notice, viewer and animation fields,
including retained array entry zero.

Authored tests compare independently decoded worlds through warning replies,
entry/completion, actual AI government changes, first and later finite batches,
reroll ties, edited live rules/HP/mode and zero/negative firepower. They reject
malformed children, unequal workspace, ordinal overflow, faults, disposal and
callback capture/reentry. These are core checkpoints; casualty, resolution,
aftermath and survivor children, the execution/movement parents, native codecs
and desktop pending-save admission remain open. Browser and independent
original-game evidence remain outside this change. Logs use
`build/test-results/m5-combat-entry-round-state-`.

Validation: all 222 selected U06, U02 and V04 groups pass. Root Release build
has zero warnings/errors; formatting and formatting verification pass. Coverage
maps all 3,088 shared groups across 422 families, and the 44-project dependency
graph passes. The final test invocation was corrected after the runner rejected
an unsupported middle wildcard; no test failure occurred. All 49 protected
unrelated files retain their starting hashes. No graphical or browser code changed.

## Combat casualty checkpoints

U06 casualty processing now retains entry, between-loss, UnitKilled, deletion
and completion phases. Its snapshot owns the current/raw-next slots, casualty
ordinal, captured event operands, shared combat workspace, completed diagnostics
and actual S02/V01 children. Restore does not repeat accepted history, saturated
loss counters or event actions. It forwards an actual recreation restore factory.
Event replacement still leads to basic deletion of the retained current slot;
the next casualty follows the raw link captured before history and callbacks.

Authored tests compare independently decoded worlds at entry, later stack yields,
completion, nested last-settler incidents and recreation research grants.
Retained-service event tests restore actual Library and prepared-text choices,
replace current/next records, compare uninterrupted final world/state images and
run the final tail in a decoded world. Invalid child identities, changed shared
workspace, deferred failure on an invalid raw link, faults, disposal and callback
capture/reentry are covered. Fixture setup explicitly restores the intended unit
type and stack after shared event setup. These are core continuation checks;
resolution and remaining combat parents, native codecs and desktop pending-save
admission remain open. Browser and independent original-game evidence remain
outside this change. Logs use `build/test-results/m5-casualty-state-`.

Validation: all 389 selected U06, S02, U02 and V01 groups pass. Root Release
build has zero warnings/errors; formatting and formatting verification pass.
Coverage maps all 3,093 shared groups across 422 families, and the 44-project
dependency graph passes. All 49 protected unrelated files retain their starting
hashes. No graphical or browser code changed.

## Combat resolution checkpoints

U06 resolution now retains entry, casualty, city-removal, elimination and terminal
phases. Its snapshot owns captured combat operands, ransom eligibility, the city
selected after casualties, shared workspace, completed diagnostics and actual
child states. Restore performs no presentation, promotion, loss or population
change and forwards actual recreation restoration. Later cache changes do not
replace the captured city. Post-removal memory and treaty-notice cleanup still
run at their specified completion boundaries.

Authored tests compare independently decoded worlds for wins/losses, cargo,
ransom, late city-cache selection, nested incidents and actual recreation grants
inside city removal and the subsequent elimination check. Retained-service event
tests restore actual Library and prepared-text choices and compare uninterrupted
final world images. Invalid child identities, changed shared workspace, faults,
disposal and callback capture/reentry are covered. The recreation fixture uses
valid map coordinates and preserves F05's minimum starting-site distance. These
are core continuation checks; aftermath/survivor and execution/movement parents,
native codecs and desktop pending-save admission remain open. Browser and
independent original-game evidence remain outside this change. Logs use
`build/test-results/m5-resolution-state-`.

Validation: all 394 selected U06, S02, U02 and V01 groups pass. Root Release
build has zero warnings/errors; formatting and formatting verification pass.
Coverage maps all 3,098 shared groups across 422 families, and the 44-project
dependency graph passes. All 49 protected unrelated files retain their starting
hashes. No graphical or browser code changed.

## Combat aftermath checkpoints

U06 aftermath now retains initial, actual ally-help and completed phases with
captured combat/result/force-war inputs, equal shared combat workspace and
completed diagnostics. Restore does not repeat publication, multiple-loss notices,
barbarian reward or ally activation. The actual V05 child preserves the admitted
recipient, intelligence visit, demand and cached payment. Advisor refresh remains
after help completion, including refusal.

Authored tests compare independently decoded worlds for both result orientations,
autoplay/notice gates, wrapped rewards, ally activation, emissary/intelligence
retry, demand, bonus and refusal cleanup. Later observer, name, treasury and shared
notice changes cannot replay prior effects or change an existing offer; payment
inputs remain live before offer creation. Cosmetic failures survive restoration;
invalid child identities, unequal workspace, required failures, disposal and
callback capture/reentry are rejected. The payment fixture respects V05's regional
threat and available-gold cap. These are core checkpoints; survivor and enclosing
execution/movement parents, including A04 response/U05 paradrop dependencies,
native codecs and desktop pending-save admission remain open. Browser and
independent original-game evidence remain outside this change. Logs use
`build/test-results/m5-aftermath-state-`.

Validation: all 380 selected U06, U02, V04 and V05 groups pass. Root Release
build has zero warnings/errors; formatting and formatting verification pass.
Coverage maps all 3,102 shared groups across 422 families, and the 44-project
dependency graph passes. All 49 protected unrelated files retain their starting
hashes. No graphical or browser code changed.

## Paradrop checkpoints

U05 paradrop now retains initial, attack-confirmation, city-capture, revelation
and terminal phases. Its snapshot separates captured owner/origin/range/target
operands and the original unit from the continuing actor reloaded after capture.
Restore binds actual V04/C09/W03 children and forwards recreation restoration
without repeating admission, approach draws, landing or accepted child effects.
Only capture completion reloads shared moving-unit; subsequent contact work keeps
that continuing actor through later shared-state changes.

Authored tests compare independently decoded worlds through direct/player entry,
rejection/completion, live senate replies after changed range/origin/tile owner,
capture research/government choices and replacement-actor completion. Inert
fixture constructors bind actual capture/research/lifecycle services without
reinitializing the decoded world. Retained-service scenario-contact tests restore
Library and prepared-text choices and compare uninterrupted final world/effect
images. Invalid child identities, impossible actor replacement, required failures,
disposal and callback capture/reentry are covered. These are core checkpoints;
A04 response and enclosing survivor/execution/movement parents, native codecs and
desktop pending-save admission remain open. Browser and independent original-game
evidence remain outside this change. Logs use
`build/test-results/m5-paradrop-state-`.

Validation: all 558 selected U05, U06, A04, C09, V06, V03 and S02 groups pass.
Root Release build has zero warnings/errors; formatting and formatting
verification pass. Coverage maps all 3,107 shared groups across 422 families,
and the 44-project dependency graph passes. All 49 protected unrelated files
retain their starting hashes. No graphical or browser code changed.

## AI attack-response checkpoints

A04 immediate response now retains entry, its selected original paratrooper,
actual pending U05 child, completed ground-retasking count and diagnostics.
Restore forwards recreation state without rerunning unit selection, pathfinding,
order assignments or landing. A selected drop still ends the response regardless
of refusal; later candidates and ground response are not reconsidered. The
selected paratrooper remains separate from a post-capture continuing unit.

Authored tests compare independently decoded worlds for ground response,
successful/refused drops, changed candidate eligibility, attack cancellation,
capture technology/government and city-window decisions, and replacement-actor
completion. Terminal restoration preserves later edits to orders. Retained-service
scenario-contact cases compare uninterrupted final world images after shared
moving-unit changes. Malformed child identities, partial states, faults, disposal
and callback capture/reentry are rejected. These are core checkpoints; enclosing
survivor/execution/movement parents, native codecs and desktop pending-save
admission remain open. Browser and independent original-game evidence remain
outside this change. Logs use `build/test-results/m5-response-state-`.

Validation: all 416 selected A04, U05, U06, C09 and S02 groups pass. Root Release
build has zero warnings/errors; formatting and formatting verification pass.
Coverage maps all 3,111 shared groups across 422 families, and the 44-project
dependency graph passes. All 49 protected unrelated files retain their starting
hashes. No graphical or browser code changed.

## Combat survivor and nuclear-delivery checkpoints

U06 now retains the initial, nuclear, deletion, response and completed phases of
survivor/nuclear delivery, with captured combat operands, equal shared workspace,
the admitted survivor actor and AI-city predicate, and actual U07/V01/A04 child
state. Restore forwards recreation services and does not repeat aircraft
exhaustion, wrapped fuel increments, accepted losses, blast work or response
selection. Nuclear response eligibility stays live after detonation; SDI deletion
continues to use the original attacker. Child diagnostics reach the parent,
including deletion diagnostics previously omitted by the iterator implementation.

Five authored groups compare independently decoded worlds for ordinary/air/SDI/
blast entry and completion, nested deletion and nuclear incidents, actual
recreation government choices, and AI paradrop Palace/window choices. Later
moving-unit/cache changes do not replace captured survivor operands. Completed
restoration leaves later world edits untouched. Tests also preserve retained
child diagnostic messages and reject malformed child identities, unequal
workspaces, faults, disposal and callback capture/reentry. These are core
continuation checks; enclosing execution/movement, native codecs and desktop
pending-save admission remain open. Browser and independent original-game
evidence remain outside this change. Logs use
`build/test-results/m5-survivor-state-`.

Validation: all 499 selected A04, U05, U06, U07, C09, S02 and V01 groups pass.
Root Release build has zero warnings/errors; formatting and formatting
verification pass. Coverage maps all 3,116 shared
groups across 422 families, and the 44-project dependency graph passes. All 49
protected unrelated files retain their starting hashes. No graphical or browser
code changed.

## Combat execution checkpoints

The U06 execution parent now retains its initial, attack-entry, bounded-round,
resolution, aftermath, nuclear, survivor and completed phases. Its checkpoint
owns admitted arguments, captured combat, force-war and outcome values, equal
shared workspace, diagnostic messages and one actual pending child. Restore
forwards recreation services and derives the existing decision without repeating
charge, preparation, opening presentation, random draws, losses, rewards, fuel
or response selection. Normal result values and the both-zero-firepower loss
path remain unchanged.

Eight authored groups compare independently decoded worlds across no target,
ordinary win/loss, SDI/blast entry, charged warning replies, later alliance/rule
changes, finite round batches, nested last-settler and consumed-unit incidents,
ally-help choices and actual recreation government decisions through casualty,
nuclear and interception paths. The real combat-to-A04/U05/C09 path retains
Palace and city-window decisions, including a changed continuing actor. Actual
UnitKilled scenario Library and prepared-text choices are restored over retained
services and compared with uninterrupted final world images. Tests reject
mismatched children, unequal workspaces, faults, disposal and callback
capture/reentry; terminal restore preserves later world edits and diagnostics.

These are core continuation checks. Enclosing movement parents, native codecs
and desktop pending-save admission remain open. Browser and independent
original-game evidence remain outside this change. Logs use
`build/test-results/m5-execution-state-`.

Validation: all 713 selected A04, U05, U06, U07, C09, S02, V01, V04 and V05
groups pass. Root Release build has zero warnings/errors; formatting and
formatting verification pass. Coverage maps all 3,124 shared groups across 422
families, and the 44-project dependency graph passes. All 49 protected unrelated
files retain their starting hashes. No graphical or browser code changed.

## Foreign-unit movement checkpoints

U02's foreign-unit parent now retains initial, expulsion, fatigue, combat and
completed checkpoints, with its captured inputs, equal shared movement, displayed
fatigue offer, actual expulsion/combat child and diagnostic messages. Restore
forwards recreation services without repeating admission, garrison clearing,
combat charges, random draws or prior child effects. The admitted U06 actor and
options remain separate from the live U02 operands used when combat returns.
A nonzero executed result still finishes at the original position; no-execute
movement still fights and inverts the result before restoring the original unit.

Eight authored groups compare independently decoded worlds across ordered
stopping gates, full diplomat membership values, expulsion replies and autoplay
attitude sampling, captured fatigue values with a replacement actor, finite
combat yields and live execute-option return routing. Nested loss, nuclear and
consumed-unit incidents and actual recreation government decisions retain their
pending children. Retained-service UnitKilled Library and prepared-text cases
compare uninterrupted final images after later admission-rule changes. Tests
reject malformed child/result relationships, unequal movement/workspace, faults,
disposal and callback capture/reentry; terminal restoration preserves later world
edits and reported cosmetic failures.

These are core continuation checks. Land-entry and the outer movement dispatcher,
native codecs and desktop pending-save admission remain open. Browser and
independent original-game evidence remain outside this change. Logs use
`build/test-results/m5-foreign-unit-state-`.

Validation: all 806 selected A04, U02, U05, U06, U07, C09, S02, V01, V04 and
V05 groups pass. Root Release build has zero warnings/errors; formatting and
formatting verification pass. Coverage maps all 3,132 shared groups across 422
families, and the 44-project dependency graph passes. All 49 protected unrelated
files retain their starting hashes. No graphical or browser code changed.

## Caravan entry and delivery checkpoints

C07 now retains initial entry/direct delivery, displayed menus, donation/deletion,
paid delivery/deletion and completed checkpoints. Restoration rebinds the actual
lifecycle child and forwards recreation services without repeating eligibility,
notices, shields, payment, food, random samples or accepted unit losses. Captured
payment/home/cargo/participants and pre-deletion unit type survive later changes;
route insertion and reciprocal selection still consume live city inputs after
loss completes. Cosmetic diagnostics and fault prefixes remain visible.

Six authored groups compare native-cloned continuations across entry/direct-call
autoplay differences, menus followed by changed owners/production, nested donation
and delivery incidents, Food and actual recreation Library government choices.
They verify inert/terminal restoration, later supply/demand reads, retained
reciprocal type and diagnostic messages, and reject malformed children, faults,
disposal and callback capture/reentry. These are core continuation checks, not
native codec or graphical save qualification. Land-entry's mission children,
the dispatcher and desktop pending-save admission remain open; browser and
independent original-game evidence remain outside this change. Logs use
`build/test-results/m5-caravan-state-`.

Validation: all 405 selected C07, U02, U01, V01, V03 and V06 groups pass. Root
Release build has zero warnings/errors; formatting and formatting verification
pass. Coverage maps all 3,138 shared groups across 422 families, and the
44-project dependency graph passes. All 49 protected unrelated files retain their
starting hashes. No graphical or browser code changed.

## Unit espionage checkpoints

V06's unit-mission and direct-bribe operations now retain initial, menu, bribe,
sabotage escape and completed checkpoints. Displayed subjects, cached price,
affordability and old owner survive later live changes. The actual escape/loss
child and recreation restorer preserve accepted sabotage, draws and losses.
Transfer still uses the target's live type and retained price/old owner; accepted
sabotage does not recheck menu admission. Completed restore does not repeat any
transfer or presentation. Fault and disposal boundaries remain explicit.

Six authored groups compare independently decoded worlds for admission/terminal
paths, changed menu actors/types/control/rules, forced unaffordable bribe replies,
live target owner/type changes, actual last-settler pretexts and recreation Library
government decisions. Invalid offer/child relationships and callback capture/
reentry are rejected. These are core continuation checks; city-mission children,
land-entry, native codecs and desktop pending-save admission remain open. Browser
and independent original-game evidence remain outside this change. Logs use
`build/test-results/m5-unit-mission-state-`.

Validation: all 411 selected U01, U02, V01, V03, V06 and C07 groups pass. Root
Release build has zero warnings/errors; formatting and formatting verification
pass. Coverage maps all 3,144 shared groups across 422 families, and the
44-project dependency graph passes. All 49 protected unrelated files retain their
starting hashes. No graphical or browser code changed.

## Embassy and investigation checkpoints

V06 now retains initial embassy/investigation, required visit, actual loss and
completed checkpoints. Captured mission/type/Spy classification and the admitted
human branch remain distinct from later live control and unit changes. Restore
rebinds actual plain deletion, escape or AI destruction, forwarding recreation
services without repeating embassy acquisition, sound, movement costs or accepted
losses. Displayed city information is retained while later investigation flags
and victim notices continue to read live state.

Six authored groups compare independently decoded worlds across entry and
existing-embassy fallback, restored windows with changed city/type/control data,
captured ordinary units becoming veteran Spies, nested plain/escape losses, AI
cargo destruction and actual recreation Library government decisions through all
three loss routes. The cargo case retains U01's next slot through recreation,
including deletion of a new unit that reused that slot. Tests reject malformed
window/child relationships, faults, disposal and callback capture/reentry, and
verify inert terminal restoration.
These are core continuation checks. Other city-mission children and controller,
land-entry, native codecs and desktop pending-save admission remain open. Browser
and independent original-game evidence remain outside this change. Logs use
`build/test-results/m5-city-visit-state-`.

Validation: all 417 selected U01, U02, V01, V03, V06 and C07 groups pass.
The 210 P07/S02 groups also pass after checking the supplied Negotiation-veto
clarification against the existing specs and local contact implementation.
Those checks cover stored-selector classification, permission captured before
actions, consumed JustOnce vetoes and retained earlier report effects; network
reversal remains outside the local owner domain. Root Release build reports zero
warnings/errors; formatting and formatting verification pass. Coverage maps all
3,150 shared groups across 422 families, and the 44-project dependency graph
passes. All 49 protected unrelated files retain their starting hashes. No
graphical or browser code changed.


## Technology theft checkpoints

V06 technology theft now uses explicit continuation phases and retains the
cyclic candidate, displayed treaty/specific/hard question and accepted route.
Restore rebinds actual V03 captured selection, research grants and V01/V06 loss
children, forwarding recreation services without repeating admission, draws,
notices or stored advances. Ordinary theft sets TechnologyStolen before escape;
targeted theft sets it after the final escape/incident, including fatal outcomes.
Later defender scans, government effects and unit escape read live inputs.

Seven authored groups compare independently decoded worlds across entry and AI
fallbacks, declined treaties, changed donors/city/type/control, newly placed
foreign defenders, targeted research-help and ordinary/targeted government
choices. Actual capture and final-escape incidents and recreation Library
choices retain their child state and accepted prefixes. Invalid question,
selection, grant and loss relationships, faults, disposal and callback capture/
reentry are rejected; terminal restoration is inert. These are core continuation
checks, not native codec or desktop save qualification. Other city-mission
children, the controller, movement and desktop pending-save admission remain
open. Browser and independent original-game evidence remain outside this change.
Logs use `build/test-results/m5-theft-state-`.

Validation: all 424 selected U01, U02, V01, V03, V06 and C07 groups pass. Root
Release build has zero warnings/errors; formatting and formatting verification
pass. Coverage maps all 3,157 shared groups across 422 families, and the
44-project dependency graph passes. All 49 protected unrelated files retain their
starting hashes. No graphical or browser code changed.

## Desktop hut government save path

The selected end-to-end path is an ordinary, frontend-owned single-player ground
unit entering a hut whose scroll grants Monarchy, then waiting at “Begin a
revolution from Despotism toward Monarchy?”. Charge, relocation, hut removal and
technology acquisition have already happened. The existing finish, hut and
research-grant checkpoints supply the actual nested children; the dispatcher now
resumes that finish directly. No land-entry or espionage checkpoint expansion is
needed. The previously validated sabotage/poison changes remain parked until
this integration passes.

OC2ONE15 retains the displayed prompt, request/generation token, command and
private delivery state, accepted choice/cancellation and both RNG contexts.
Restore checks frontend authority and committed world coherence before creating
a candidate. The desktop already follows `PendingPlayerCommand`, so this owner
extension connects to its ordinary Save button and existing interaction dialog.
Other pending movement phases, automated player owners, native scenario packages
and hotseat are explicitly excluded. Browser and other-platform qualification
remain deferred. This authored fixture is implementation regression evidence,
not an independent original-game observation.

`HutMoveNativeCases` exercises both decisions and cancellation, waiting and
already-accepted responses, invalid/versioned files, stale unit generations,
private reply routing and unsupported owners. `run_hut_move_desktop.py` drives
the production application with X11 input on isolated Xvfb: move, save the visible
choice, terminate, load in a fresh process, answer and save completion. It also
runs an uninterrupted baseline and compares complete native world and RNG state
at the saved choice and after completion. Screenshots, state observations, save
hashes and compiled-artifact identities accompany the receipt under
`build/test-results/m5-hut-desktop-cold/`.

Reproduction (the test requires Xvfb and the pinned content roots):

```sh
python3 tools/dotnet/run_xvfb.py python3 tools/dotnet/run_hut_move_desktop.py \
  --assets build/desktop/content/assets --fonts build/desktop/content/fonts \
  --probe tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  --output build/test-results/m5-hut-desktop-cold \
  --adapter dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
```

Validation: root and desktop Release builds pass with zero warnings/errors.
All 261 selected M5, U02, W06, V03 and native rate-dialog groups pass, including
waiting/accepted accept, decline and cancellation, exactly one movement/command
completion effect, and restored-lease disposal without clearing a later move.
Root and desktop formatting verification pass. Coverage maps all 3,159 shared
groups across 423 families; the 44-project dependency check passes. All 49
protected unrelated files retain their starting hashes.

The final Linux/Xvfb receipt reports three fresh application processes and all
three comparisons pass: independently reached pending choices, saved versus
cold-restored pending state, and uninterrupted versus restored completion.
The native comparison includes the full world/process image and both RNG
checkpoints; pending command updates match too. The displayed prompt and usable
Save/choice controls were inspected in the screenshots. The receipt validates
all recorded assembly source inventories and binds executable/content/save
hashes. The identity verifier was corrected to include three already compiled
contact-format documents and the desktop video helper. Interrupted validation
attempts produced no success receipt and were rerun sequentially. Xvfb was
extracted into `/tmp` from the distribution package without system installation.

This closes the selected desktop nested-choice save/cold-restart gate only.
Capture, espionage, other movement choices, scenario/hotseat variants and the
remaining M5 acceptance inventory remain open. The sabotage/poison stash stays
parked pending the next integration-priority review.


## Desktop capture city-report save path

The second integrated arrival path is an ordinary frontend-owned land move into
an undefended surviving city, paused at its required P06 report. OC2ONE16 retains
the actual MovementCompletion → CityCapture → CaptureProduction chain, its city
generation, original owner/name, current number, plunder, replacement and errors.
It carries the already prepared report and optional accepted Close/Cancel through
the same private command/lease restoration used by the hut path. Restoration does
not rerun charge, relocation, capture effects or report preparation. The remaining
capture and movement work resumes after the report closes.

`CaptureMoveNativeCases` covers waiting and accepted Close/Cancel, unchanged world
and both random states, exact prompt/delivery, one completion, preserved gold/size/
city counts and repaired production. Invalid replies, competing/automation owners,
downgraded/truncated/trailing data and a stale captured-city generation reject.
The existing hut groups still exercise their unchanged OC2ONE15 byte profile and
movement-lease lifetime checks. The arrival adapter was generalized only for these
two boundaries; no new general Core checkpoint families were added.

`tools/dotnet/run_hut_move_desktop.py --flow capture` drives production Move, Save
and Close controls under isolated Xvfb. It compares uninterrupted execution with
saving at the report, terminating the application and restoring in a fresh
process. The source-bound receipt is
`build/test-results/m5-capture-desktop-cold/receipt.json`; it records three distinct
processes and 1,928 validated compiled inputs. All three display “City: Last
Citadel”; native comparisons check complete world/process bytes, gameplay and
presentation RNG, and the pending command/report. The restarted screenshot was
inspected: the report and Close control are visible and Save remains available.

The existing hut path also passes a new three-process desktop regression in
`build/test-results/m5-arrival-hut-regression/receipt.json` using the shared driver.
The pre-change OC2ONE15 pending file from the earlier hut receipt also restores
and matches the new equivalent world/RNG/command state
(`build/test-results/m5-arrival-legacy-hut.log`).
Root and desktop Release builds pass with zero warnings/errors. The selected
M5/U02/W06/V03/C09 and native-rate regression run passes all 312 groups in
`build/test-results/m5-capture-arrival-tests.log`. Coverage accounts for 3,161 shared
groups across 423 families; dependency checks cover 44 projects. Root and desktop
formatting and `--verify-no-changes` both pass (`m5-capture-format*.log` and
`m5-capture-app-format*.log`). All 49 protected unrelated files remain unchanged.

This is cleanroom regression evidence, not an independent original-game capture.
Queued moves, earlier or other capture decisions, espionage, automation-owned
moves, native scenario owner envelopes and hotseat remain outside pending arrival
saving. The fixture retains a rival city and avoids later technology, lifecycle
and partisan decisions; those existing branches are not newly qualified by this
receipt. The complete M5 acceptance inventory above remains open, with browser
product and existing platform deferrals unchanged.


## Scenario restrictions during an actual AI building turn

M5-R02 now has an authored native-scenario case through the full F04 round caller.
The rival cities begin with Granaries ready to complete; the observed city's
actual A02 production chooser selects a Bank only while the declared permission
is enabled. The denied variant first enables then revokes permission through the
scenario client before the round, so a stale allowed value cannot satisfy it.
The package includes a valid authored council catalog and follows the normal
return to human input rather than disabling that presentation path.

The native owner saved before End Turn restores and executes the same round.
Producer-free replay executes the recorded scenario writes, round commands and
council responses. Both comparisons require identical full world/process images
and gameplay/presentation RNG, the original city generation/owner, completed
Granary, selected production and declared value. The normal and restored runs
observe exactly one completed AI pass. The human player cannot inspect the rival
city's production options before or after the round, restoration or replay.

Root Release build, formatting and formatting verification pass. All 156 selected
M5 scenario-rule, A02 and F04 regression groups pass. Coverage accounts for 3,162
shared groups across 423 families; the project checker covers 44 projects. Logs
are `build/test-results/m5-scenario-ai-turn-{build,tests,format,format-verify}.log`.
All 49 protected unrelated files remain unchanged.

This closes the integrated AI building-choice caller check within M5-R02. The
fixture has no AI units and deliberately disables alternative production choices;
it does not qualify A03 worker execution, other transfers, every AI scoring input,
original-game compatibility or the complete M5-R02 exit gate. Those remaining
callers and the other M5 acceptance gates stay open. No new Core checkpoint
support or Lua interpreter behavior is introduced.

## Scenario restrictions during actual AI worker execution

`M5.scenario-rule-ai-worker-turn` runs a real native scenario round with a rival
Settler beside its home city, on irrigated grassland with authored one-turn work.
The scenario client enables the declared farmland requirement; the denied case
then revokes it before End Turn. The AI must select and execute local irrigation
to make farmland only while permitted. The allowed case also requires the same
unit generation, owner and location, its local-irrigation task, spent movement,
cleared work counter and completed order. The fixture prevents competing city
production from completing during this round.

A native owner saved before End Turn restores and runs the same round; replay
executes the recorded scenario commands and player responses without producer
Lua. Both compare the entire world/process and both RNG states to uninterrupted
execution. Each run completes exactly one AI pass and returns to human input
through the normal authored council catalog. The human cannot inspect the rival
worker's work choices in the initial, completed, restored or replayed state.

This qualifies the A03 selection → U04/W04 execution caller for the declared
farmland gate within M5-R02. It does not qualify every worker order, other
transfer/editor callers, original-game compatibility or the complete M5 gate.
No gameplay implementation, pending-save admission or Lua runtime behavior changes.

Root Release build, formatting and formatting verification pass. All 283 selected
M5 scenario-rule, A03, U04, W04 and F04 regression groups pass with no skips.
Coverage accounts for 3,163 shared groups across 423 families; the project checker
covers 44 projects. Logs are
`build/test-results/m5-scenario-ai-worker-{build,tests,format,format-verify}.log`.
All 49 protected unrelated files remain unchanged. Browser product delivery
remains deferred.


## Native scenario capture-report save path

OC2OWN19 extends the previously integrated desktop capture-report path to native
scenario owners. The exact boundary is frontend-owned ordinary land arrival into
an undefended surviving city at the required P06 window, after capture events and
production repair. It retains the prepared report, pending command, accepted
Close/Cancel response, exact frontend cursor, archived content, declared values,
event bindings/runtime state and terminal scenario-command history. It reuses the
existing movement/capture/production continuation without adding Core checkpoints.

The scenario command component now permits that separately retained owner command.
Ordinary and native scenario restoration share arrival-world validation before
candidate composition: movement lease, unit generation/owner/location and captured
city generation/owner/location must match. Other pending moves and earlier attack,
research or scenario event choices continue to reject; ordinary player automation
owners and hotseat are not admitted by this extension.

`ScenarioCaptureMoveCases` exercises allowed and revoked declared Bank permission,
waiting and accepted Close/Cancel, exact pending updates and report restoration,
retained plunder/size/city count, one-shot CityTaken treasury/text effects and
producer-free replay. It rejects foreign replies, extra player bindings, queued
movement, earlier event text, stale city generations, mismatched versions,
truncation and trailing bytes. Restoration consumes neither the prior event nor
its money effect twice and does not repeat movement charges or report preparation.

The desktop driver adds `--flow scenario-capture` with the automation launcher.
Its authored empty-task envelope contains the real native owner and archived
resources; production loaders validate it and retain normal resume approval.
The driver acknowledges the earlier capture text while Save is unavailable,
uses Save at the city report, terminates, loads in a third process, checks the
same report with Save enabled and closes it. It compares complete world/process,
both RNG streams and pending command/report state against uninterrupted play.
This is cleanroom integration evidence, not an independent original-game capture.

Root and desktop-automation Release builds pass with zero warnings/errors. Root
and affected App formatting and verification pass. All 469 selected M5, U02,
W06, C09, S02 and V03 regression groups pass with no skips. Coverage accounts for
3,165 shared groups across 423 families; the graph check covers 44 projects.
Logs use `build/test-results/m5-scenario-capture-`.

The source-bound graphical receipt is
`build/test-results/m5-scenario-capture-desktop-cold/receipt.json`: three distinct
processes, 1,931 matching compiled inputs, identical pending/final state and a
visible restored city report with Save enabled. The completed event and its money
remain applied once. The fixture has no producer task; engine tests separately
cover terminal scenario-command history and declared permission writes. No Lua
interpreter behavior changes. All 49 protected unrelated files remain unchanged.
The wider M5 gates and existing browser/platform deferrals remain open.


## Production advice text delivery

P06 production advice now displays selected classic/native authored text after
the actual A02 recommendation. Military/domestic headings and live unit/building
names select the body; wonders use the general wonder message and renamed or
unlisted items use the default. Parameter insertion is literal and one-pass.
The desktop publishes military then domestic text through the actor's private
Messages feed. The command keeps its numeric result and A02 effects; observing,
painting, restoring or replaying a retained notice does not run the chooser.

The native reader validates advice references, duplicate identities/names,
parameter types and noninteractive fragments in the selected locale. Bad selected
content fails while retaining the already-published A02 prefix. Native owner
save/load and producer-free replay preserve the authored notices and both random
streams. New classic desktop resource archives capture both ADVICE lookup layers,
including absence, and remain usable after source removal. Older archives still
load, but requesting uncaptured advice fails explicitly. Section-name construction
uses the declared managed-string extension described in the native content format.

Validation: root and optional desktop Release builds pass with zero warnings or
errors. Required root/desktop formatting and verification pass. All **228 selected
regressions** pass without skips (P06/C06/A02/M5/P04/F03 and classic resource tests).
The actual desktop Production advice button and private Messages control join
**590 advisor UI checks**, including repaint world/RNG stability and no duplicate
commands/notices. The graphical record is
`build/test-results/m5-production-advice-desktop/desktop-advisors.json`; its compiled
identity binds **1,885 current inputs**, and `native-production-advice.png` records
the scrolled panel. Build/check logs use `build/test-results/m5-production-advice-`.
Coverage accounts for **3,170 shared groups / 424 families**; project boundaries
and locks pass for 44 projects. All 49 protected input files remain unchanged.

These are independently authored regression fixtures, not original-game
observations. This closes the production-advice text consumer, not full standalone
catalog completeness, original-file-free startup, media qualification or M5.
Browser/platform deferrals remain unchanged.


## Native city names and production preferences

Native scenario composition now binds the selected city-name and production-
preference components to actual single-player and hotseat gameplay. Desktop native
entry skips classic CITY/CITYPREF reads before that binding. It copies preference
state before applying the native update, preserving caller state on failed
admission and the specified unchanged defense-priority behavior. Other classic
content inputs remain part of the hybrid host.

C01 uses the leader's pooled plural label through the civilization's current
tribe reference. S03's separate custom civilization display name does not change
that selector. The naming tests distinguish those fields and verify the actual
name cursor. Initial native admission still diagnoses classic preference-name
collisions; restoration resolves already admitted stable improvement IDs even
after live editor renaming creates such a collision. Catalog shape, starting
name coverage and preference IDs remain validated.

The four new shared groups cover actual founding, A02 advice and automated
production, malformed-content failure isolation, native owner restoration and
producer-free replay. They compare complete world/process and both random streams,
including retained names and an accepted improvement rename whose classic export
fails. Hotseat restoration requires authentication and preserves founding across
the next concealed handoff, revoking the outgoing client and hiding its city from
the next seat. A native host test rejects accidental classic CITY/CITYPREF reads.

Root and optional App Release builds pass with zero warnings/errors. All **485
selected regressions** pass without skips. Required root/App formatting and
formatting verification pass. The graphical receipt at
`build/test-results/m5-native-city-content-desktop/desktop-advisors.json` passes
**596 checks**, with **1,887 current compiled inputs** verified against its identity.
The actual Found control shows `Native Home` in the private naming prompt; accepting
it opens the corresponding city report. Repainting preserves world/RNG state and
does not submit another command. The two screenshots are `native-city-name-prompt.png`
and `native-city-founding.png` in that directory. Those initial screenshots used
the test host's inherited system theme; the corrected desktop-theme evidence is
recorded below.

Build/check logs use `build/test-results/m5-native-city-content-`. Coverage accounts
for **3,174 shared groups / 425 families**; project boundaries and locks pass for
44 projects. All 49 protected unrelated files remain unchanged. These are authored
integration regressions, not independent original-game observations. Full native
catalogs, original-file-free startup, final presentation qualification and the
wider M5 gates remain open. Browser/platform delivery remains deferred.

### Advisor evidence theme correction

The advisor test host now explicitly requests the light theme, matching
`SeamApp.Initialize`. Its inherited system theme had rendered light text on the
dialog's light background; that mismatch did not reflect the production app's
configured theme. No product or gameplay code changes in this correction.

The refreshed receipt at
`build/test-results/m5-advisor-theme-desktop/desktop-advisors.json` passes all
**596 checks** and binds **1,887 current compiled inputs**. Visual inspection of
`native-city-name-prompt.png` and `native-city-founding.png` confirms readable dark
text in the naming prompt and city report. This run supersedes the earlier
native-city-content run for current visual evidence; the earlier behavioral
results retain their recorded scope. The optional App Release build passes with
zero warnings/errors. Required root/App formatting and verification pass. All
49 protected unrelated files remain unchanged. Logs use
`build/test-results/m5-advisor-theme-`.


## Native throne upgrade text

Native package gameplay now selects `throne.introduction` and `throne.selection`
from its archived text locale at the actual F04 upgrade boundary. The shared
informational-fragment reader also serves production advice; it validates required
IDs, literal runs and each consumer's admitted parameters without interpreting
unused message payloads. Throne fragments cannot supply choices, inputs or defaults.
Empty text remains empty, optional titles are retained and classic substitution
markers remain literal. Missing or malformed selected text fails after earned
progress, without undoing that prefix or falling back to host classic prose.

The existing P09 admission still disables upgrades in scenario mode and hotseat.
The native fixture disables scenario mode before the tested turn while retaining
its selected package. New owner cases exercise waiting and already accepted
upgrade/decline replies through native encoding/restoration, complete world/process
and both random streams, and producer-free replay. Existing checkpoints retain the
prepared text and command ownership; this change adds no continuation format or
pending-operation domain.

Validation passes **286 selected regressions** (M5/P09/P06/F04 and classic gameplay
resources), with no failures or skips. Root and optional App Release builds have
zero warnings/errors; required formatting and verification pass. The graphical
receipt `build/test-results/m5-native-throne-desktop/desktop-advisors.json` passes
**612 checks** and binds **1,891 current compiled inputs**. The real End turn control
reaches the native prompt; a decoded pending owner attaches the same private
question and its upgrade/decline controls complete with the same world and RNGs
as uninterrupted execution. Its captures `native-throne-upgrade.png` and
`native-throne-decline.png` show the restored authored prompt and selected control,
including the scrolled decline option. This is encoded-owner desktop attachment,
not a new terminate/relaunch qualification.

Logs use `build/test-results/m5-native-throne-`. Coverage accounts for **3,178 shared
groups / 425 families**, with project boundaries and locks checked for 44 projects.
All 49 protected unrelated files remain unchanged. These are authored integration
regressions, not independent original-game observations. Full standalone catalogs,
other native message families, qualitative presentation review and the wider M5
gates remain open; browser/platform delivery remains deferred.

## Native city espionage option text

Native scenario gameplay now binds the selected archived locale's eight city
mission labels and four separately lazy revolt labels. The registered labels are
literal, including empty text, classic substitution markers and Spy suffix spacing.
Core still owns availability, ordering, prices, reply values and effects. Missing
or malformed required labels fail at their owning read without classic fallback;
the already-published Contact prefix remains. Unrelated label payloads stay opaque.

Actual diplomatic movement cases establish an embassy or decline ordinary and
treaty-dependent revolt offers. They verify private replies, unchanged treasury
on decline, directed embassy effects, native owner encoding before/after the
mission and producer-free replay against the complete world/process and both RNGs.
Pending enclosing espionage movement remains explicitly unsavable; this change
adds no Core checkpoint state or native save version.

Validation passes **278 selected regressions** (M5/V06/U02/F03), with no failures
or skips. Root and optional App Release builds have zero warnings/errors. Full
root/App formatting and verification pass; the later MapProbe-only sequencing
correction also passes its focused formatting/verification. The desktop driver
finishes the stack-selection contact dialog before submitting the actual Move
command, then exercises native embassy and treaty revolt/decline controls.

The receipt
`build/test-results/m5-native-espionage-desktop/desktop-advisors.json` passes
**631 checks** and binds **1,894 current compiled inputs**. Visual inspection of
`native-espionage-options.png` and `native-revolt-options.png` confirms readable
authored labels and the preserved literal marker. Painting preserves the complete
world/process and both random streams; the Save control rejects the pending mission.
Logs use `build/test-results/m5-native-espionage-`.

Coverage accounts for **3,183 shared groups / 426 families**, with project boundaries
and locks checked for 44 projects. All 49 protected unrelated files remain unchanged.
These are authored integration regressions, not independent original-game
observations. Paid revolt and hotseat graphical qualification, broader standalone
text catalogs, original-file-free startup and the wider M5 gates remain open;
browser/platform delivery remains deferred.

## Scenario restrictions during paid city revolt

`M5.scenario-rule-incited-production` qualifies V06 incitement through actual
native player movement, the city mission chooser, payment, Spy escape, C09 city
transfer, a one-shot S02 CityTaken event and the required P06 report. Its nine
variants combine ordinary payment, treaty-incident payment and double payment
with allowed, revoked or unmet-technology Bank requirements. Permission changes
and Radio acquisition use the real scenario client before movement. The Bank
survives only when both the live declared permission and the new owner's Radio
knowledge permit it; otherwise production repairs to the available defender.

The fixture's base revolt price is 71, its capture share is 42 and its one-shot
event awards 17. Assertions at the pending event and after completion distinguish
the payment, capture share and event award, require exactly one subversion
increment, and retain the same city generation under the new owner. The event is
still unconsumed at its private text choice and consumed after completion. Each
variant restores a settled pre-move native owner and executes the same choices;
settled post-move restoration and producer-free replay also compare complete
world/process images and both random streams.

The actual desktop test completes stack-selection contact before moving, chooses
Incite and double payment, closes the event text and the city report, and verifies
the allowed/revoked production difference and exact treasury balances. The Save
control remains disabled during the incitement report. Repainting that report
preserves the complete world/process and both RNGs. The captures
`native-revolt-allowed.png` and `native-revolt-revoked.png` were visually inspected;
they show the readable new-owner report with Bank (fixture improvement 10) or
defender (fixture unit 2) production, respectively.

Validation passes **346 selected regressions** (M5/V06/C09/S02), including all nine
variants, with no failures or skips. Root and App Release builds have zero warnings
or errors. Required root/App formatting and verification pass. The desktop receipt
`build/test-results/m5-scenario-revolt-desktop/desktop-advisors.json` passes
**653 checks** and matches **1,896 current compiled inputs**. Logs use
`build/test-results/m5-scenario-revolt-`. Coverage accounts for **3,184 shared groups
/ 426 families**; project boundaries and locks pass for 44 projects. All 49
protected unrelated files remain unchanged.

This is integrated qualification of existing behavior, not a gameplay change or
independent original-game observation. Pending incitement remains unsavable; no
Core checkpoint or native save version was added. Negotiated city cession,
hotseat paid-revolt qualification and the wider M5 gates remain open. Browser
and platform deferrals remain unchanged.

## Combined scenario rules across a private hotseat choice

`M5.scenario-rule-hotseat-private-continuation` joins custom fortress/Bank
requirements and a Radio-plus-variable naval movement modifier in one native
two-human scenario. Declared scenario commands create the worker and ship,
enable the conditions, grant Radio and award 13 gold before presenting a private
branch to the other seat. Actual player commands found the city, select Bank
production and reject fortress work before permission is enabled.

Four variants cross waiting/already-accepted replies with Accept/Decline. Native
encoding and restoration preserve declared authority, exact world/process state
and both random streams. Before consent, the restored owner exposes no player
or decision and cannot advance. The private recipient cannot inspect the original
actor's city, worker or ship; outgoing clients are revoked. On return, the earlier
award remains exactly 13. The subsequent declared commands retain or revoke the
conditions and award 5 or 7 once. Two turn handoffs, real fortress-work admission
and a final native round trip match uninterrupted execution.

The desktop advisor driver restores both waiting and accepted cases, uses actual
consent/reply controls and verifies that handoff clears cached play/city views.
Native capture and repaint preserve prior effects and both RNGs. The returned
actor still has Bank/fortress eligibility and naval movement allowance 12. Visual
inspection of `hotseat-scenario-rule-choice.png` confirms readable authored text
and Accept/Decline controls.

Validation passes **366 selected regressions** (M5/N04/S02/V03), with no failures
or skips. Root and App Release builds have zero warnings/errors; required full
root/App formatting and formatting verification pass. The desktop
receipt `build/test-results/m5-scenario-rule-hotseat-desktop/desktop-advisors.json`
passes **674 checks** and matches **1,898 current compiled inputs**. Logs use
`build/test-results/m5-scenario-rule-hotseat-`. Coverage accounts for **3,185 shared
groups / 426 families**; project boundaries and locks pass for 44 projects. All
49 protected unrelated files remain unchanged.

This harness invokes declared scenario-client commands from C#; it does not
execute the declared Lua source. It qualifies owner encoding and the desktop
capture port, not a new Save-button/file/cold-process path. Hotseat Lua task
execution, replay, changed/missing script handling and the full M5 scenario-rule
exit gate remain open. No gameplay implementation, Core checkpoint or native
save version changed. These are authored regressions, not independent
original-game observations; browser/platform delivery remains deferred.

## Lua continuation for combined hotseat scenario rules

`hotseat-scenario-rules` runs a fresh declared `ScenarioStepTask` against the
combined fortress/Bank and Radio-dependent naval modifier fixture. Lua observes
the other civilization's units through its separate scenario grant; the ordinary
player cannot obtain those units or submit scenario variable writes. The task
enables both variables, grants Radio and awards 13 gold, then asks the second
seat to Keep or Revoke the conditions. Its suffix changes the variables and
awards 5 or 7, followed by either successful completion or an intentional Lua
failure. Unit creation and city founding are fixture preparation before the fresh
rule task; they are not claimed as Lua effects in this case.

Eight variants cross waiting/already-accepted replies, both branches and terminal
success/failure. Task metadata and native owner bytes each undergo encoding and
decoding, then restore behind recipient consent. Restoration and paused ticks
create no interpreter. Changed or empty source and mismatched state versions
reject before execution, leaving the world unchanged. These are explicit adapter
input-rejection checks; they do not simulate a missing file beside a desktop save.

The restored task is compared with the original retained task through completion
and two ordinary handoffs. Both preserve all earlier effects, apply each later
award once, submit exactly eight commands, retain observer-safe rules and match
the complete world/process and both random streams. Failure after the final
award retains those effects. A final native/task restore of either terminal
outcome executes no interpreter and preserves the result.

The required trimmed maintenance build exposed generic `JsonArray.Add` calls in
the shared council converters and content fixtures, plus reflection-based fixture
serialization. They now select the `JsonNode` overload or build explicit nodes;
the schemas and values remain unchanged. Trimming diagnostics stay enabled.
The default ILLink cache did not match the lockfile; locked restore/publication
uses the existing `build/desktop-aot/upstream-nuget` cache, with no pin changes.

Validation passes **231 affected native regressions** with no failures or skips.
All **82 shared Lua task/resource groups** pass on native and browser; the
case results and complete production stack/effect outcome match. The bound
reports contain **1,757 native / 1,759 browser compiled inputs**, and both pass
the six report-rejection checks. Browser execution reports no page errors.
Root and optional Automation Release builds pass without warnings/errors, and
trimmed browser publication succeeds. Required full root/Automation formatting
and verification pass; all 49 protected unrelated files remain unchanged.
Evidence and logs use
`build/test-results/m5-hotseat-rule-lua-`. Coverage accounts for **3,185 shared
groups / 426 families**, with project boundaries and locks checked for 44 projects.

This adds shared Lua adapter integration without new gameplay, checkpoint fields
or save versions. The combined desktop task scheduler/file/cold-process path and
hotseat producer-free replay remain open. Existing replay recording is owned by
`SinglePlayerGame`; this test does not relabel restoration as replay. Authored
regressions are not independent original-game observations. Browser product and
platform delivery remain deferred; shared browser task checks are maintenance
validation under the repository workflow.

## Stable hotseat city preparation

The combined desktop rule test exposed a P06/N04 input-boundary bug. Opening a
city submitted `city.prepare`, whose successful completion requested another
human turn segment. That segment invalidated the just-published report, so the
desktop repeatedly prepared the city instead of opening its window.

City preparation now retains the current human input boundary while preserving
ordinary player-command admission and failure handling. It still performs the
explicit C03 calculation and publishes the report. Other commands retain their
existing input handling; no checkpoint field or save version changes.

`N04.owner-play-files` reproduces the original failure and now checks that the
prepared report, observation revision and save availability survive idle owner
pumping. An explicit End Turn still reaches the other player, who cannot read
the first player's report. A desktop diagnostic loads the completed native
scenario, opens the city, observes Bank eligibility on the Production tab,
closes the window and returns to the other seat successfully.

All **319 selected N04/P06/C02/S02/M5 regressions** pass without failures or skips.
Root and desktop-automation Release builds have zero warnings/errors. Full
formatting of both solutions and verification of all three changed C# files
pass. All 49 protected unrelated files remain unchanged. Logs use
`build/test-results/m5-hotseat-city-preparation-`; the retained red-test log
records the failing assertion before the fix. Coverage remains **3,185 shared
groups / 426 families**, with project boundaries and locks checked for 44 projects.

All **82 shared Lua task/resource groups** also pass on native and browser, with
equal case results and complete production stack/effect outcomes. Both bound
reports pass the six report-rejection tests; browser execution reports no page
errors. Reports use `build/test-results/m5-hotseat-rule-desktop-*-lua.json` and
bind **1,757 native / 1,759 browser compiled inputs**. This is required shared
maintenance validation; browser product delivery remains deferred.

## Combined hotseat rules through desktop cold loads

The authored native hotseat scenario now joins its Lua step task, private choice,
declared variables and terrain/building/naval rules through the actual desktop
scheduler and file controls. Both `--scenario-rules keep` and
`--scenario-rules revoke` pass **32 graphical checks**. The fixture creates one
Caravel, enables fortress/Bank requirements, grants Radio and Banking to their
respective seats and awards the interrupted actor five gold before the private
choice. The accepted branch retains or revokes those rule permissions and awards
thirteen more gold once.

The driver saves the paused choice, removes the authored package, behavior and
copied Classic text sources, finishes an uninterrupted reference branch, then
terminates the application. A fresh process loads the saved choice through
explicit script approval and private authentication, including a wrong-password
attempt. The retained interaction specification (prompt and both choices) is
identical. Saving that restored pending state preserves the complete world/process
and both random-stream checkpoints byte-for-byte. The production loader validates
the full envelopes; comparison excludes only host timer/command-clock metadata.

After accepting the choice, the driver saves and reloads the accepted response
before resuming the task. Completion matches the uninterrupted world/process and
both RNG checkpoints exactly. A terminal reload retains completion and the total
eighteen-gold award. Two normal seat handoffs preserve privacy: the city owner sees
Bank eligibility only in the keep branch; the actor sees fortress eligibility and
Caravel movement allowance **15** when kept, **9** when revoked. Opening and closing
the actual city Production tab also exercises the city-preparation fix above.
The other seat cannot observe the actor's created Caravel.

Receipts are `build/test-results/m5-hotseat-rule-desktop-keep.json` and
`build/test-results/m5-hotseat-rule-desktop-revoke.json`. Each binds **1,377 compiled
inputs**, **9 reporting sources**, **218 invoked artifacts** and **4 original text
inputs**, all checked against current hashes. Adjacent `.pending.oc2save`,
`.restored-pending.oc2save`, `.uninterrupted.oc2save` and
`.resumed-completed.oc2save` retain the compared files. The private-choice and city
screenshots were inspected; the revoke screenshot displays Bank's rule rejection.
The shared **82-group native/browser** maintenance reports described above bind
this driver and pass with equal outcomes and no browser page errors. All 49
protected unrelated files remain unchanged.

The fixture's city-name/preference catalogs now satisfy the native package
contract, using the selected original RULES.TXT leader plural names as text input.
This remains an authored hybrid scenario regression, not an independent
original-game observation or full original-file-free fresh-start qualification.
No new gameplay checkpoint or save version was needed. Hotseat producer-free
replay, remaining editor/event integrations and the full M5 acceptance gate remain
open. Browser product and cross-platform delivery remain deferred.

## Native hotseat operation replay

The combined rule scenario now has a producer-free hotseat replay path, separate
from its task checkpoint and desktop cold-load path. An authenticated native
scenario owner records commands, replies, private authentication, normal handoffs,
dialog timeouts and explicit player-update delivery. Recording wraps each complete
owner advance, so nested round/runtime work is not replayed twice. The shared
bounded recorder retains a complete world/process and authority audit alongside
the command and two RNG audits.

OC2HRP01 binds the initial native owner and version-33 input transcript. Decoding
does not activate tasks or authorize replay. The caller independently restores and
authenticates an isolated owner, supplies the exact engine/services identities,
approves scenario leases and new task bindings, and provides credentials again.
Input frames contain password presence and outcomes, never entered passwords.
The initial owner remains a private archive containing its saved authentication
data. Unsupported inputs invalidate recording while ordinary play continues.
No gameplay continuation or native save version changed.

`M5.scenario-rule-hotseat-replay` records both rule branches through the foreign
private choice and two normal handoffs, then compares complete world/process,
both RNG states, owner input state and city/unit rules after isolated replay.
`N04.replay-authentication-authority` covers rejected/correct passwords, explicit
new-binding approval, absence of entered passwords from the transcript and a
tampered reply. `N04.replay-private-timeout` checks withdrawal while the private
view is concealed. Damaged envelopes and recording exhaustion also reject.
Player update delivery is recorded because queued updates affect retirement;
the replay runner reproduces delivery calls rather than guessing when to drain.

The actual shared Lua `hotseat-scenario-rules` fixture now also replays all eight
waiting/accepted × keep/revoke × success/failure variants. It executes the
recorded operations and replies without constructing another interpreter,
preserving effects committed before task failure and matching complete world
and random state after two handoffs.

All **226 selected N04/M5/G04/replay regressions** pass without failures or skips.
The three new cases also pass against the final formatted build. All **82 shared
Lua task/resource groups** pass on native and browser with equal case results and
complete production stack/effect outcomes; the browser reports no page errors.
Both bound reports pass the six report-rejection checks and bind **1,760 native /
1,762 browser compiled inputs**, **93 reporting inputs**, and **22 native / 4,084
browser artifacts**, all checked against current hashes. Reports and build/test
logs use `build/test-results/m5-hotseat-replay-`.

Root and optional Automation Release builds have zero warnings/errors; trimmed
browser publication succeeds. Required full root/Automation formatting and
verification of all 14 changed C# files pass. Coverage accounts for **3,188 shared
groups / 427 families**, project boundaries and locks pass for 44 projects, and
all 49 protected unrelated files remain unchanged.

This qualifies native owner and shared Lua replay, not the desktop replay
launcher or human-turn timer flow. Initial player automation leases, classic file
saves, password changes, explicit stop and expired-council closure remain outside
this journal profile. Desktop captured-service/consent integration and the full M5
acceptance gate remain open. These authored regressions are not independent
original-game observations. Browser checks are required shared maintenance;
browser product and cross-platform delivery remain deferred.

## Disabled desktop timer callbacks retain input state

The desktop hotseat timer wrapper now preserves N03's zero-limit early return.
An already scheduled callback is consumed without publishing a world revision
when the timer is disabled. Previously that publication invalidated prepared
private reports and introduced an idle mutation outside the native replay input
stream. Enabled timer callbacks retain their existing publication behavior.

The actual Avalonia owner probe first failed with `disabled timer must not publish
an unrecorded world revision`. With the fix, it restores an untimed native owner,
authenticates, prepares a Military report and consumes the scheduled callback
through the real dispatcher. The observation revision, report and complete
world/process bytes remain unchanged. Both existing enabled-timer variants also
pass, including expiry, private-window withdrawal and the next seat's handoff.
Receipts are under `build/test-results/m5-hotseat-idle-timer/`; the disabled case
is `untimed/disabled-timer.json`. Build, formatting and regression logs use the
`build/test-results/m5-hotseat-idle-timer-` prefix.

All **114 selected N03/N04 regressions** pass on the final build. Root and optional
App Release builds have zero warnings/errors. Full root/App formatting and
verification of the three changed C# files pass. Coverage remains **3,188 groups /
427 families**, project boundaries and locks pass for 44 projects, and all 49
protected unrelated files remain unchanged.

This authored regression fixes a prerequisite for desktop replay; it is not an
independent original-game observation. Desktop captured-service, consent and
recording integration, enabled-timer replay and the full M5 gate remain open.
Browser product and cross-platform delivery remain deferred.

## Desktop native hotseat replay capsule

Historical untimed baseline at `4fb6e688`; the timed extension below supersedes
its timer exclusion. Counts and hashes in this section describe that build.

The desktop recorder now accepts a native scenario save through its existing task
approval and private authentication flow. OC2DHR01 wraps the native owner journal
with captured gameplay resources, initial memory storage and view inputs. Accepted
owners participate in the existing recording sequence; canceled candidates do not.
Capture occurs before task/owner teardown, and an unsupported recording does not
stop ordinary play. Classic/new hotseat recording and enabled timers remain open.

Replay verifies engine and services identities, separately approves initial and
new scenario authority, asks for credentials again and runs the recorded commands
without producer task execution. The automation launcher accepts a bounded JSON
credential list in prompt order plus explicit scenario-command approval. It rejects
missing/surplus credentials and writes output only after the complete replay passes.
Original resource paths are retained as identities, not opened during replay.

The actual Avalonia `--hotseat-replay-checks` route loads an authored OC2DHT03 owner,
records a new scenario binding, a foreign private choice, rejected/correct passwords,
a native turn sound/text event and two normal handoffs. After deleting the source
and storage directories, isolated replay matches complete world/process bytes;
per-frame audits also compare both RNG streams and owner/command state. A separate
launcher process reproduces the same world. Missing/declined consent, wrong
credentials, corruption, changed service bytes and enabled timers reject. Timer
rejection preserves the live game. The fixture uses valid PCM WAV data and an
explicit unstarted test task provider; it does not qualify the real Lua producer's
desktop lifecycle.

The real desktop Lua producer is separately qualified by
`run_hotseat_desktop.py --scenario-rules keep|revoke --replay-resume`. Both branches
pass **33 graphical checks** each: the actual Save controls, cold pending-choice
restore without source files, accepted-response reload, exact uninterrupted/resumed
world/process and both RNG comparisons, rule outcomes and two normal handoffs.
The resumed process records three accepted owners in OC2MULT1. After removing live
storage, another launcher process replays all three without producer execution and
matches the final native world byte for byte. Each receipt binds **1,381 compiled
inputs**, **9 reporting inputs**, **218 invoked artifacts** and **4 classic text
inputs**, all checked against current hashes. The final receipts and retained saves,
replay capsules and screenshots use `build/test-results/m5-desktop-hotseat-live-keep-r7`
and `m5-desktop-hotseat-live-revoke-r7`.

The driver waits for private replies to be consumed and for Select's requested
hotseat round to finish. A completed Select and an empty command lane alone can
precede that owner round; the existing password-control admission supplies the
settled-owner check. A focused two-load reproduction confirmed this boundary before
the full reruns. The complete state comparisons remain unchanged.

Artifacts use `build/test-results/m5-desktop-hotseat-replay/` and logs/reports use
`build/test-results/m5-desktop-hotseat-replay-`. The replay archive and supplied
credentials are private inputs; this fixture's passwords are authored test data.

All **243 selected N03/N04/M5/G04/replay regressions** pass without failures or
skips. Root, Desktop.Automation and Automation Release builds have zero warnings
or errors. Full root/App/Desktop.Automation formatting and verification of the
13 changed C# files pass. The focused probe's current compiled identities match,
and `final-cold.world` is byte-identical to `expected.world`. Three separate CLI
rejections (missing consent, missing credentials and surplus credentials) leave
no output file. Coverage remains **3,188 groups / 427 families**, project boundaries
and locks pass for 44 projects, and all 49 protected unrelated files are unchanged.

All **82 shared Lua task/resource groups** pass on native and browser with identical
case results and complete production stack/effect outcomes. Both reports pass six
rejection checks; the browser reports no page errors. Current hashes verify **1,760
native / 1,762 browser compiled inputs**, **93 reporting inputs**, and **22 native /
4,126 browser artifacts**. Browser execution is shared maintenance evidence only.

Enabled-timer replay, initial player-task leases, broader startup profiles,
remaining editors, events/media and the complete M5 gate remain open. These checks
are authored regressions, not independent original-game observations. Browser
product and cross-platform delivery remain deferred.

## Desktop enabled-timer hotseat replay

The native scenario-save recorder now uses OC2DHR02 for an enabled human-turn
limit. The archive contains exact initial timer state and registration identities,
then ordered clock samples, schedule/cancel results and a timer-state boundary for
every owner input. Version-34 callback/control inputs wrap whole timer deliveries
and outer suspend/resume operations; nested private replies and publication remain
inside the same frame. The existing complete owner/world/process/authority/command
and both-RNG audits remain unchanged.

Isolated replay recreates registrations without a native scheduler and consumes
recorded service inputs. It preserves the recorded clock epoch, while native save
restoration continues rebasing elapsed ticks after authentication. Unknown or
duplicate deliveries, changed clock/state, missing or extra service calls and
incomplete transcripts reject. Cancellation does not erase a callback already
delivered by the host. Replay teardown cannot mask the original divergence.

The graphical probe uses the authored native scenario fixture and its unstarted
test task provider. Its minimal rules do not supply a complete Civilopedia catalog;
the timer test therefore opens an actual prepared advisor report. No interpreter
executes in this probe. Existing real-Lua untimed desktop evidence above retains
its historical scope; shared Lua maintenance checks exercise the changed journal
against current builds. This extension does not qualify a timed Lua-produced
private scenario choice through the full launcher.

The final Avalonia probe passes with three native callbacks, suspend/resume,
private report dismissal and one authenticated handoff that starts the next seat's
countdown. Its 27-frame timed capsule and the existing untimed capsule both match
complete world/process bytes after source/storage deletion and fresh launcher
process replay. Eight timed transcript/input mutations reject, and the plain CLI
rejects a timed capsule without consent while leaving no output. The probe identity
matches all 1,978 recorded compiled inputs. Artifacts are under
`build/test-results/m5-hotseat-timed-replay-final/`.

All 249 selected N03/N04/M5/G04/replay and P07 Foreign Minister contact regressions
pass with no skips or failures. Root, App, Desktop.Automation and Automation Release
builds have zero warnings/errors. Coverage accounts for 3,190 groups across 427
families; boundaries and locks pass for 44 projects. Logs use the
`build/test-results/m5-hotseat-timed-` prefix.

All 82 shared Lua task/resource groups pass natively and in Chromium with
identical complete production stack/effect outcomes. Both reports pass six
validation/rejection checks. Current hashes verify 1,761 native / 1,763 browser
compiled inputs, 93 reporting inputs and 22 native / 4,168 browser artifacts.
The first browser attempt exceeded the existing 240-second harness deadline
while overlapping formatting verification. The isolated `-r2` retry passed with
the same timeout and no source or test-expectation changes; the failed log remains
available. Full root/App/Desktop.Automation formatting and verification of the
16 intended C# files pass. All 49 protected unrelated files retain their hashes;
unrelated editor settings remain unstaged.

Initial player-task leases, new/classic hotseat startup recording, password
changes, classic saves, explicit stop and expired-council closure remain excluded.
Broader scenario/editor/media and integrated M5 acceptance gates remain open.
These are authored regressions, not independent original-game observations.
Browser product and cross-platform delivery remain deferred.

## Timed Lua producer and countdown report retention

The full `--scenario-rules keep|revoke --replay-resume --timed-replay` route
selects the two-minute setup timer and retains the actual Lua producer, private
pending/accepted cold saves, uninterrupted/resumed world and RNG comparisons,
rule outcomes and normal handoffs. It adds a prepared report held across live
countdown ticks, natural expiry without End Turn, concealment before incoming-seat
authentication and source/storage-independent replay of three accepted owners.
`timer_replay_summary` inspects the documented OC2MULT1/OC2DHR02 service records
only after the production replay succeeds; it does not implement game behavior.

Integration review found a production bug: each enabled native tick published a
world revision, clearing prepared reports even when N03 changed only countdown
and progress. The new real-timer regression failed before the fix. Desktop and
isolated replay now publish the human-phase transition at expiry; countdown-only
callbacks retain the world revision and prepared report. Actual command effects
keep their normal publication. The test seam's `advisorPrepared` flag is false
when the panel is concealed and reveals no report contents.

The focused final probe passes report preservation, three native callbacks,
suspend/resume, expiry, one authenticated handoff and eight rejection checks.
Its 28-frame timed capsule replays in a fresh launcher process to the exact world
bytes. Artifacts use `build/test-results/m5-timed-producer-probe/`; the failing
pre-fix probe is retained under `m5-hotseat-timer-report-red`.

The first complete-driver attempt exposed a stale outgoing-seat observation after
End Turn. Named `playable` waits now require the requested seat instead of returning
the still-actionable outgoing snapshot. The next attempt reached the prepared-report
step but clicked below the 850-pixel viewport. The driver now scrolls the sidebar
to the observed report-button bounds before clicking. Failed logs and snapshots
remain under `m5-desktop-hotseat-timed-keep-r1` and `-r2`; neither is a passing full
qualification receipt.

Both complete branches now pass all 35 graphical checks. Receipts are
`build/test-results/m5-desktop-hotseat-timed-keep-r3.json` and
`build/test-results/m5-desktop-hotseat-timed-revoke-r1.json`. Each verifies 1,383
compiled inputs, nine reporting inputs, 218 invoked artifacts and four original
text data files against the current checkout. Both preserve complete world/process
and both RNG states through pending and accepted cold restoration, then replay all
three accepted owners after source/storage removal without executing the producer.
The final timed segments have 15,042 and 15,127 frames respectively, each including
expiry and the incoming seat's fresh pending 120-second countdown. The different
frame counts reflect real host timing; replay consumes each captured transcript.

Full root/App/Desktop.Automation formatting and verification of the four changed
C# files pass. App and Desktop.Automation Release builds have zero warnings/errors.
The final focused probe matches all 1,978 compiled inputs. Python compilation,
project boundaries/locks (44 projects) and coverage accounting (3,190 groups across
427 families) pass. Logs use `build/test-results/m5-timed-producer-`. All 49 protected
unrelated files retain their hashes; unrelated editor settings remain unstaged.
This change does not alter the shared Lua interpreter or task adapter; the prior
native/browser maintenance evidence retains its recorded scope and identities.

This closes timed qualification of the supported real-Lua native-save replay
route. Initial player-task leases, broader startup profiles, password changes,
classic saves, explicit stop and expired-council closure remain excluded from this
replay profile. Other scenario/editor/media and integrated M5 gates remain open.
These are authored regressions, not independent original-game observations.
Browser product and cross-platform delivery remain deferred.

## Desktop timer delivery after teardown

A focused late-delivery regression reproduced an unhandled
`ObjectDisposedException`: the recording wrapper entered `HotseatGame` before the
timer's own disposal guard. `HotseatDesktopGame.DispatchReplayTimer` now ignores
delivery after owner disposal or stop, before notifying execution-boundary
subscribers. Cancelled deliveries while the owner remains live are unchanged.

The test invokes the trusted delivery entry point after disposal and verifies
that the callback does not run, the timer state stays fixed and the completed
replay bytes remain identical. The red log is `m5-timer-teardown-red.log` under
`build/test-results/`. The final native probe under `m5-timer-teardown-final/`
passes that regression, live report retention, suspend/resume, three native ticks,
expiry, authenticated handoff and eight altered-input rejections. Its 28-frame
capsule also replays in a fresh launcher process to identical world bytes;
all 1,978 compiled source identities match. This simulates a late host delivery;
it does not claim that an operating-system race was observed spontaneously.

Full root/App/Desktop.Automation formatting, verification of both changed C#
files, both affected Release builds, project boundaries/locks and coverage
accounting pass. Builds report zero warnings/errors. Logs use the
`build/test-results/m5-timer-teardown-` prefix. All 49 protected unrelated files
retain their hashes. The full timed Lua receipts above retain their historical
source scope; this follow-up changes teardown only. The wider M5 gates and
browser/platform deferrals remain open.

## Joint player and scenario operation replay

Native hotseat operation replay now covers the existing OC2DHT03 joint-task path.
The trusted desktop task host supplies its exact active player identities
when capturing the initial owner. Suspended tasks have no active lease. Replay
requires separate approval of saved player authority, authenticates the saved
seat and claims those bindings with their existing command history and delivery
buffers. The existing native owner and v33/v34 input encodings carry this state;
no new Core checkpoint or interpreter snapshot is introduced.

`DesktopHotseatReplayConsent.ApprovePlayers` and the launcher's additional
`--approve-player-commands` flag provide fresh approval. The joint desktop driver
now records all four accepted owners, checks rejection with no output when that
approval is absent, and compares the final producer-free replay world after both
script sources and live storage have been removed.

The focused `N04.replay-initial-players` case preserves undelivered completed
commands, rejects omitted identities, replays a further rates change and verifies
revocation over two handoffs. All five selected hotseat replay groups pass in
`build/test-results/m5-joint-replay-development-tests-r2.log`. The first test
attempt incorrectly queried the original revoked client's identity after handoff;
it now uses the identity captured before revocation. This was a test defect, not
a relaxation of the authority barrier.

Full root/App/Desktop.Automation formatting and verification of the ten intended
C# files pass. Root, Desktop.Automation and Automation Release builds have zero
warnings/errors. The browser maintenance target publishes successfully. All 246
selected N03/N04/M5/G04/replay regressions pass with no skips or failures. Coverage
accounts for 3,191 groups across 427 families; project boundaries and package locks
pass for 44 projects. Logs use `build/test-results/m5-joint-replay-`.

All 82 shared Lua task/resource groups pass natively and in Chromium, with identical
complete outcomes and no browser page errors. Both reports pass six validation
checks. Those receipts bind 1,762 native / 1,764 browser compiled inputs, 93
reporting inputs and 22 native / 4,210 browser artifacts. The first two browser
attempts stopped before tests because the existing module and browser cache paths
were not selected. The headless-shell attempt then hit the 240-second outer limit
without a report. The `-r4` run with the existing pinned full Chromium executable
passed in 169,956 ms under the unchanged limits; no runtime or harness source was
changed between those attempts. Failed logs remain available.

The native replay probe under `m5-joint-replay-probe/` passes the existing untimed
and timed profiles, late delivery after disposal and eight timed rejection checks.
Its 28-frame timed capsule matches complete world/process bytes in a fresh launcher
process. All 1,979 compiled source identities match.

The first joint desktop run completed cold restoration and both task effects, then
asserted the incoming task's Start availability before the owner round had settled.
The task correctly showed Ready with Start disabled. The driver now waits for the
actual enabled control, as it already does on initial entry, and retains the same
assertion. The failed log and snapshot remain under
`build/test-results/m5-desktop-hotseat-joint-timed-replay-r1`.

The full rerun passes all 36 checks in
`build/test-results/m5-desktop-hotseat-joint-timed-replay-r2.json`. It preserves the
private scenario choice while the player task is suspended, reloads accepted and
completed saves with the player independently paused, completes the rates effect
once, and crosses two normal handoffs. It then retains a prepared report through
countdown, expires without End Turn, conceals private views and authenticates the
incoming seat. Production CLI replay rejects absent player approval without output;
with approval it reproduces the exact final world/process after source/storage
removal. All four accepted v34 owners are replayed; the final segment has 15,120
frames and ends with the incoming seat's pending 120-second countdown. The receipt
verifies 1,383 compiled inputs, nine reporting inputs, 218 invoked artifacts and
four original text-data inputs against the current checkout.

This qualifies the existing native scenario-save joint-task path, including its
player unit order, private scenario choice and subsequent rates effect. It does
not enable new/classic startup recording, ordinary-player step recording, classic
saves, password changes, explicit stop or expired-council closure. Unsupported
pending mechanics retain their existing rejection. Broader M5 scenario/editor,
media, standalone content and original-interchange gates remain open. These are
authored regressions, not independent original-game observations. Browser product
and cross-platform delivery remain deferred.

The first final browser attestation at the original limits also timed out on the
same compiled binaries. The runner now reports startup timings and gives the full
82-group batch 300 seconds, with 420 seconds for startup/suite/teardown instead of
180/240. Passing executions were already about ten seconds below the old page-wait
limit. Individual Lua instruction, heap, command and task budgets are unchanged.
The final `m5-joint-replay-lua-{native,browser}-final-r2.json` receipts pass all 82
groups with identical outcomes and six validation checks each. Chromium startup
was 197 ms, page loading 23 ms and the suite completed in 170,317 ms, with no page
errors. All compiled, reporting and artifact hashes are current, including the
passing desktop driver and updated aggregate guards. No passing result is claimed
for the earlier timed-out attempts. All 49 protected unrelated files remain
unchanged; unrelated editor settings remain unstaged.


## Post-replay desktop integration audit

After joint-task replay, the broader desktop gates were reassessed instead of
extending checkpoint or replay coverage by default. The current editor, report,
Civilopedia and media suites provide fresh integration evidence for their existing
supported callers. They do not close the full G13–G15/G19–G22 domains.

The complete native suite passes 3,291 tests with no failures and 11 skips in
`build/test-results/m5-exit-native-audit.log`. A separate opt-in run passes all
11 video/Vorbis tests without skips using the existing pinned FFmpeg 8.0.4
provider, with `/usr/bin/ffmpeg` only authoring synthetic fixtures. This includes
raw/Cinepak ranges, PCM sample boundaries, fractional rates, Vorbis channel/rate
retention, cancellation, replacement and silent-output completion. Its log is
`m5-exit-media-audit.log`. Physical audio output and the Windows delete-sharing
storage check remain unqualified here; decoder results do not establish physical
A/V alignment or original-game interchange.

Visual review of the first editor run caught white-on-white text in its captures.
The isolated editor probe inherited the system theme, unlike `SeamApp`, which
explicitly selects Light. Editor and Civilopedia probes now select that same
theme. This fixes the evidence harness; product theme behavior is unchanged.
The first editor/advisor runs passed their semantic checks, but the first editor
captures are not accepted visual evidence. Final captures of rule-image
confirmation, unit-image preview, native technology and the small concept page
were inspected and have readable text and controls.

The final graphical runs pass:

| Current receipt directory under `build/test-results/` | Checks | Verified compiled source hashes |
| --- | ---: | ---: |
| `m5-exit-editor-final/` | 1,882 | 1,988 |
| `m5-exit-encyclopedia-final/` | 238 | 1,905 |
| `m5-exit-advisors-final/` | 674 | 1,905 |

All receipt hashes match the checkout. Root/App formatting, affected-file format
verification and the final App Release build pass; the build has zero warnings
or errors. Content validation passes 27 schemas, nine complete examples and the
inventory, with the two fragments rejected as intended; all 31 schema tests pass
using the existing `/tmp/openciv2-media-commit-venv` environment. The default
Python lacked those developer dependencies; no package installation was needed.
Graph/lock and coverage checks pass for 44 projects, 427 families and 3,191 groups.
All 49 protected unrelated file hashes are unchanged. No Lua machinery changed,
so the previous native/browser maintenance receipts retain their recorded scope.

The audit also corrects the text inventory: `CITY.TXT` supplies W06's
`BARBARIANS` ransom-message variants as well as C01 city names. Native city-name
support does not replace `ClassicRansomText`, which still supplies that caller
for native owners. The next bounded implementation is a native text mapping and
binding exercised through actual barbarian turns, private acceptance/decline and
settled owner save/replay. Preserve distinct absent-section and nonpositive-count
outcomes and the coordinate-based selection already specified by W06. This is
implementation work, not a new behavioral-contract question, and requires no
broader pending-operation checkpoint support.

The other open gates retain their scope: complete standalone catalogs and startup,
remaining scenario event/mechanic callers, remaining editors and pixel acceptance,
independent original-game interchange, wider media and qualitative play review.
The previously recorded pixel-color and connected-terrain contract questions are
not resolved by these passing tests. Browser product and cross-platform delivery
remain deferred. M5 is still in progress.


## Native barbarian ransom text

`NativeRansomText` now supplies W06 from the archived selected text locale. Its
`barbarianRansom` mapping is an ordered list of informational message IDs, or an
explicit null. Null retains the absent classic section's chooser-finish outcome;
an empty list retains ordinary neighbor/attack continuation without an offer.
Nonempty lists use the actual city coordinates and W06's existing selector.
Literal markers, empty selected text and authored title/body fragments are retained.
Native mapping/fragment failures are reported at the owning read, without classic
fallback. Demand, admission, private routing, replies and payment/deletion remain
with the existing Core operation.

`NativeScenarioBinding.Gameplay` supplies the provider through the shared local
gameplay content. Ordinary classic hosts retain their injected provider. Native
restoration and producer-free replay reconstruct the source from existing archived
content; this adds no save version, Core checkpoint or script capability. Unrelated
advice, briefing and encyclopedia readers allow the new optional catalog field but
do not require it. An eligible native ransom encounter does require an explicit
mapping, including null when an author wants the absent-source outcome.

Five focused groups cover selected locales/variants, absent/empty/literal content,
malformed admission, actual barbarian turns, private and stale replies, failure
prefixes and exact settled owner restoration/replay. Pay removes the nearby
barbarian actor and preserves the city; Refuse continues into actual conquest.
Absent and empty catalogs follow their different actual turn outcomes. Missing or
broken mappings retain the accepted global-turn prefix without charging the demand.

The desktop probe uses actual End Turn, Pay/Refuse and Save controls. It saves
before the encounter, finishes, saves the settled result, then creates a fresh
owner from the first Save's bytes and repeats the controls. Prompts, final
world/process and both random streams match. Repainting changes none of them.
The native source files have already been removed by the fixture; the retained
catalog supplies the text. This is fresh-owner restoration within the probe,
not a claim of cold-process ransom loading. Pending barbarian turns continue to
reject Save explicitly. Graphical hotseat ransom, wider native catalogs and
original-file-free startup remain open, alongside the other M5 gates.

Validation: the isolated full native run passes 3,296 tests with 11 skips
(`build/test-results/m5-native-ransom-native-final-r2.log`). The preceding run
exited 143 without a summary and is not counted as passing evidence. The final
desktop advisor probe passes 718 checks, including 44 ransom checks
(`build/test-results/m5-native-ransom-desktop-final/`); all 1,908 distinct compiled
source hashes in its identity receipt match the checkout. Both restored Pay and
Refuse prompt screenshots were visually reviewed. Root/App formatting,
affected-file formatting verification and both Release builds pass, with zero
build warnings or errors. Content validation passes 27 schemas, nine complete
examples and the inventory, rejecting the two fragments as intended; all 32
schema tests pass. Graph/lock and coverage checks pass for 44 projects, 428
families and 3,196 groups. All 49 protected unrelated file hashes remain unchanged.
No Lua automation machinery changed; existing native/browser receipts retain
their historical scope. These results close the bounded native ransom binding
and desktop interaction slice, not the remaining M5 acceptance gates.


## Native calendar text in briefings and reports

The startup dependency review found S01 date formatting and P07 report headings
still consulting installed classic labels in native package sessions. The new
`NativeCalendarText` reader supplies the selected archived locale's annual or
monthly labels to the existing P04 formatter. F04 remains responsible for turn
conversion; S01's unlimited-turn end date still formats 2000 directly. Missing
selected labels fail instead of falling back. Literal markers and empty labels
remain authored text. No live label table, game state, random stream, or retained
report heading is modified by formatting.

Desktop native scenario setup now uses the provider through its briefing content;
shared single-player/hotseat advisor preparation receives it through native
gameplay binding. Existing report/save codecs retain prepared dates, and a fresh
preparation after restoration/replay uses the same archived native locale.
`LiteralLabels` shares strict consumed-label admission with the existing espionage
reader, keeping unrelated label payloads opaque and IDs unique.

Four shared groups cover selected locales, annual/monthly and signed boundaries,
empty/literal labels, invalid content, actual S01 current-turn/end-turn briefing
preparation and native owner report save/replay with installed classic labels
removed. The existing desktop advisor probe checks the native monthly heading
across all nine advisor categories and layout/repaint operations. Its conflicting
installed classic month name ensures the native label is the source.

This removes these two date consumers' classic label dependency. It does not
claim complete native rules startup, full catalogs, original-file-free fresh
play, or newly qualified graphical hotseat/scenario-entry flows. Those gates and
independent original-game interchange remain open.

Validation: the final native suite passes 3,300 tests with 11 skips
(`build/test-results/m5-native-calendar-native-final.log`). The development run
found two positional fixture assumptions after adding calendar labels; both were
corrected without weakening the missing-content assertions. The final desktop
advisor probe passes all 718 checks
(`build/test-results/m5-native-calendar-desktop-final/`); its 1,911 distinct
compiled-source hashes match the checkout. The native City Status screenshot was
visually reviewed and displays the literal authored monthly date. Root/App
formatting and changed-file verification pass; both Release builds have zero
warnings/errors. Graph/lock and coverage checks pass for 44 projects, 429 families
and 3,200 shared groups. Schema validation passes 27 schemas, nine complete
examples and the inventory, with both fragments rejected as intended; all 32
schema tests pass. The updated native-scenario driver passes Python syntax
validation; its full scenario-entry flow was not rerun for this slice. All 49
protected unrelated file hashes remain unchanged. No Lua automation machinery
changed; prior native/browser receipts retain their recorded scope.


## Explicit native package rule installation

A scenario can now declare `ruleSource: "package"` to install the resolved native
rule catalog and compatibility mapping. Omission or `"host"` retains the existing
hybrid loader. The selection belongs to the scenario row, follows whole-array
inheritance/replacement, and is retained by the exact manifest archive. Both
local entry paths and F06 capsule loaders select it before existing F03 rule
installation/behavior binding. Invalid native rules fail without calling the
host loader or changing the prior active game. No save envelope changes.

The shared cases replace the host rule loader with a throwing delegate. They
exercise initial package definitions, native owner restoration/replay, capsule
reload before and after actual S04 rule edits, and hotseat movement doubling,
round completion and autosave reload. Selected rule operands and names flow to
the ordinary mechanics/report graph. The desktop probe opens Military through
actual controls, saves the owner and reopens the report on a fresh owner decoded
from those Save bytes. This is in-process fresh-owner restoration, not a new
physical cold-start or original-game observation.

The hotseat round exposed a lifecycle presentation bug: public destruction news
at the concealed AI phase attempted to use viewer -1 as a civilization. Public
destruction, spaceship-loss and civil-war announcements now queue for each human
seat when the hotseat viewer is absent. Explicit spy/incident recipients and
creation tutorial routing are unchanged. Focused notice checks cover both human
queues, exclusion of AI recipients and no duplicate publication on idle polling.

The desktop still requires its explicit classic-content location for remaining
services; this is not complete original-file-free startup or a redistributable
base catalog. Default hybrid packages retain their previous rules source.

Validation: the final native suite passes 3,305 tests with 11 skips and no failures
(`build/test-results/m5-package-rules-native-final.log`). The final desktop advisor
probe passes 734 checks (`build/test-results/m5-package-rules-desktop-final/`);
all 1,913 distinct compiled-source hashes match the checkout. The Military report
capture shows the authored unit name and movement, and the live/restored PNGs are
byte-identical. Root/App formatting and changed-file verification pass; both
Release builds have zero warnings/errors. Graph/lock and coverage checks pass
for 44 projects, 430 families and 3,205 shared groups. All 33 schema tests pass,
along with 27 schemas, nine complete examples and the inventory; both intentional
fragments are rejected. All 49 protected unrelated file hashes remain unchanged.
No Lua automation machinery changed; earlier native/browser evidence retains its
recorded scope.


## Desktop package startup without classic files

The setup screen now admits an empty classic-content folder for an explicitly
selected package-rule scenario. Both desktop loaders check the selected or
archived scenario row before constructing the candidate. Omitted/host rule
selection still rejects without a folder. Single-player and hotseat entry and
F06 scenario capsule loading use native rules and their existing normalization,
identity, event and setup machinery. A supplied folder retains hybrid resource
selection.

With no folder selected, the desktop constructs the classic resource lookup
closure as explicit absences, without probing nearby files. Native text, names,
briefings and events supply their registered consumers; selected stock sound
fallback remains available. Native owner saves retain these resource absences.
The output directory provides a logical path base and preference/save storage,
not implicit permission to load classic content from that directory. No original
files are copied or synthesized, and no new checkpoint or envelope is introduced.

The dedicated desktop probe clicks Start package with a blank content field,
answers real setup controls, reaches playable input, opens Military and saves in
both local modes. A separate process loads those saved files through setup with
no source package or content directory. It checks package names, consumed load
events, hotseat consent and subsequent Save. Poison RULES.TXT/GAME.TXT files in
the output directory ensure this path does not accidentally select nearby classic
content. The resource regression also starts with real authored classic files
on disk and confirms that explicit absences survive source removal and encoding.

This closes authored package scenario entry and cold loading without original
content files. It does not supply the complete redistributable base catalog or
ordinary generated-world native startup. Single-player F06 capsule loading keeps
its existing fresh-seed semantics; this is not a new claim of exact pending-owner
restoration. Broader M5 presentation, media, editor and original-interchange gates
remain open, with browser/platform work deferred.

Validation: the final native suite passes 3,306 tests with 11 skips and no failures
(`build/test-results/m5-standalone-native-final.log`). The dedicated resource run
passes all 41 cases. Separate desktop entry and resume processes pass 22 and 17
checks respectively (`build/test-results/m5-standalone-final/`), including both
host-rule rejections and cold hotseat consent. Each receipt's 1,914 distinct
compiled-source hashes match the checkout. The entry and restored Military
captures were visually reviewed with readable package names and movement values.
Root/App formatting and verification pass, including the final prompt-text
whitespace check; both Release builds have zero warnings/errors. Graph/lock and
coverage checks pass for 44 projects, 430 families and 3,205 shared groups. All 49
protected unrelated hashes remain unchanged. No Lua automation machinery changed;
existing browser/native Lua evidence retains its recorded scope.

## Automatic desktop wonder completion

C06's desktop wonder callback now opens the selected P10 media with the installed
wonder name. Playback is presentation only: the wonder has already been
published, no game response is synthesized, and Skip cannot undo construction.
Continue retains the language-enabled improvement help (wonder + 39). Desktop
pumping holds at the callback's completed operation step until the completion
information closes. Real choices and hotseat timer cleanup take priority;
control changes, detach and seat conceal discard private cosmetic requests and
revoke asynchronous frames. Game options, autoplay/local ownership and scenario
suppression remain at their existing owning contracts.

Classic resource acquisition now selects all 28 `VIDEO/WONDERnn.AVI` identities,
scenario before home. Present-empty or malformed files prevent fallback. Stock
fallback adds the pinned Pyramids WebP and encoded Ogg sidecar only to absent
selections. OC2WVD01/OC2GRC04 and native replay OC2ENV05 preserve bytes and
absences; source-free restoration never reopens movie paths or uses a newer
stock catalog. Explicit scenario-folder changes can select a new movie set.
The bounded component permits 128 MiB combined video/audio payloads. Oversized
resource sets reject acquisition atomically. The playback queue and position
are cosmetic and are not resumed; existing engine save admission is unchanged.

Validation for this slice:

- Root/App Release builds and root/App formatting plus formatting verification
  passed with zero build warnings/errors. Full native suite: 3,309 passed,
  11 existing platform/provider skips, zero failures (3,320 total, 249.873 s).
  The focused resource suite also passed all 44 checks.
- Desktop advisor suite: 750 checks passed, including real C06 publication,
  selected bytes and live rule names, Skip/Continue/help, gameplay/random
  stability, return to input, source-free desktop restore, hotseat timeout and
  stale frames. Its receipt matches all 1,918 compiled inputs.
- The isolated editor suite wrote a passing 1,884-check receipt, including
  exact wonder bytes through ordinary and native replay after source deletion;
  all 2,002 compiled inputs match. The display wrapper subsequently returned
  status 143. This qualifies the recorded assertions, not clean process teardown.
  An earlier parallel attempt also returned 143 without a final receipt and is
  not counted as passing evidence.
- The media UI probe passed 13 checks and rendered the pinned animated Pyramids
  through the automatic view with decoded sidecar audio and silent output. The
  final screenshot was reviewed for visible title, frame and controls. Physical
  audio output is not qualified.
- Project graph/package checks passed for 44 projects; coverage validation
  passed for 430 families and 3,205 shared groups. Both modified Python drivers
  compile. All 49 protected unrelated files retain their prior hashes.

Evidence is under `build/test-results/m5-wonder-final-*`, with focused resources
in `m5-wonder-resources.log` and formatting logs under `m5-wonder-format-*` and
`m5-wonder-verify-*`. The work uses repository contracts and authored regression
fixtures; it does not claim independent original-game media observations.

This closes the automatic wonder caller slice, not the full M5 media gate: automatic herald and
other movie callers, missing stock content, physical audio and deferred platforms
remain separate work.

## Automatic desktop diplomatic heralds

Actual private V05 audiences now display the selected P10 herald greeting and one
idle range inside their existing dialog. The read-only Session query requires the
current command, interaction, recipient, observer and retained meeting. It neither
reevaluates diplomacy nor publishes intelligence caches. Skip and Replay affect
only media; real diplomatic answers continue through the original controls.
Council presentation takes precedence. Authentication, seat concealment, dialog
replacement and detach revoke frames; hotseat expiry suppresses further playback
until the seat rebinds without answering a required diplomatic choice.

All 21 original herald identities are captured scenario-before-home with P10's
five authored ranges. Present-empty input prevents fallback. The pinned Russian
replacement supplies its own video and ranges, including greeting 0–35 and idle
36–71. OC2HVD01/OC2GRC05 and native replay OC2ENV06 retain bytes, optional audio,
ranges and absences. Earlier archives remain readable without filesystem lookup.
The combined encoded video/audio budget is 128 MiB. Explicit folder reselection
can acquire new movies; restoring a save cannot. Existing ordinary/native audience
checkpoints supply the meeting state, with no new Core checkpoint support.

This closes the automatic desktop herald caller slice. Decorative looping and
response-specific staging are optional. Other movie callers, absent stock media,
physical audio, complete native base content and the broader M5 acceptance gates
remain open. Browser and additional platform work remain deferred. All added
expectations are repository-contract or authored implementation regressions,
not independent original-game observations.

Validation for this slice:

- Root and App Release builds passed with zero warnings/errors. Both required
  formatters and full formatting verification passed; the final fixture-only
  deletion also passed focused verification in both solutions.
- Full native suite: 3,314 passed, 11 existing platform/provider skips, zero
  failures (3,325 total, 273.389 s). Focused ordinary/native audience restoration
  passed both cases. The initial run identified a fixture that incorrectly
  disabled its native event binding; the corrected full rerun is the final evidence.
- Desktop advisor suite: 773 checks passed, including audience playback,
  Skip/Replay, ordinary desktop save/load, authenticated hotseat timeout and
  stale-frame rejection. All 1,923 compiled-source hashes match the checkout.
- Desktop editor suite: 1,886 checks passed, including source-free ordinary and
  native replay retention of herald bytes and frame ranges. All 2,008 compiled
  inputs match; the display wrapper exited successfully.
- Media UI: 19 checks passed, including actual Russian WebP rendering and exactly
  72 greeting/idle frames without answering diplomacy. Audience and stock-frame
  captures were visually reviewed. Audio output remains silent in these tests.
- Graph/package checks passed for 44 projects; coverage validation passed for
  430 families and 3,205 shared groups. Both updated Python drivers compile.
  All 49 protected unrelated files retain their previous hashes. No Lua
  automation machinery changed, so existing shared Lua evidence is unchanged.

Final evidence is in `build/test-results/m5-herald-final-native-fixed.log`,
`m5-herald-final-advisors-fixed/`, `m5-herald-final-editors/` and
`m5-herald-final-media-ui/`. Build, formatting and focused restore logs share
that `m5-herald-` prefix. These results complete this integration only; M5 remains
active with the acceptance inventory above.

## Captured classic ending narratives

P10's authored ARCHAEOLOGISTS0–3, CENTAURI0–3, CENTAURI_BEATEN0–4 and SLAM
captions now join the actual V08 outcome/report flow. The existing captured
GAME-language file supplies scenario/home resolution after source removal.
Ordinary captions join mode-1 lines with spaces before P04 expansion; CENTAURI3
expands lines separately, final defeat text is uppercased, and SLAM is literal.
Missing and present-empty sections remain distinct. Explicit terminators and
bounded text are required. Substitutions retain P10's first-known advance,
selected/local ruler, launch/arrival labels and population-counter suffix;
remaining P04 slots are captured without mutating the process parameter store.

The prepared narrative stays fixed across repaint. Conquest presentation now
visits all twelve history slots, as P10 requires. Missing defeat advance backing
or conquest tail input safely fails authored presentation; malformed text also
reports failure. V08 still follows its real history/scoring/continuation tail,
preserving the failure and committed game effects. No Core continuation or save
profile was added, and pending outcomes remain explicitly unsavable.

This completes the captured classic narrative consumer, not the full ending
presentation gate. Native-package narrative catalogs, ending artwork/video and
the distinct no-video CENTAURI prompt adapter remain open. Browser/additional
platform qualification and independent original-game observations remain deferred.
The separate S04 pixel-acceptance color-decoding gap remains open; clarification
was requested again while this integration proceeded independently.

Validation for this slice:

- Root/App Release builds passed with zero warnings/errors. Both required
  formatters and final root/App formatting verification passed. The final
  fixture cast correction also passed whitespace verification.
- Full native suite: 3,322 passed, 11 existing platform/provider skips and no
  failures (3,333 total, 283.372 s). All six focused ending-presentation cases
  pass, including monthly/annual dates and the malformed-narrative report tail.
- Desktop advisor suite: 787 checks passed, including 14 new ending checks
  across two fresh restored owners. It verifies captured scenario/home text,
  installed calendar labels in both summary and narrative, repaint stability,
  pending-save rejection, history, Keep playing and a settled native save.
  All 1,926 compiled-source hashes match the checkout. The final dialog capture
  was visually reviewed for readable captions, dates and Continue controls.
- Graph/package checks passed for 44 projects; coverage validation passed for
  430 families and 3,205 shared groups. All 49 protected unrelated hashes remain
  unchanged. No Lua automation machinery changed.

Final evidence: `build/test-results/m5-ending-final-native-rerun.log`,
`m5-ending-final-focused.log`, `m5-ending-final-advisors-rerun/`, the
`m5-ending-final-*-build.log` files and `m5-ending-verify-*-rerun.log`.
Earlier native/format-verification attempts terminated with status 143 before
final results and are not counted; the recorded reruns completed successfully,
with the final desktop run executed separately. This is contract-derived and
authored regression evidence. M5 remains active.

### Native-package ending narratives

The native ending consumer now joins the actual V08 outcome flow through
`GameReportServices`. Four selected-locale message IDs cover defeat, arrival,
competing arrival and conquest. Semantic values preserve the first known advance,
selected/local ruler, launch/arrival calendar labels and population-counter suffix.
Native title/body runs retain Unicode and literal classic markers without P04
expansion. The summary also uses the native package's calendar labels. Classic
captions retain their separate adapter and inherited P04 parameter behavior.

Only the reached native message is required. Empty fragments remain empty;
missing/invalid content, unknown parameters and authored controls fail explicitly.
A referenced absent advance is not invented. Native conquest prose does not need
classic SLAM animation tail input; its summary still includes all twelve history
slots. Prepared text is immutable across repaint. Content and calendar failures
follow the existing V08 history/scoring/Keep playing tail and retain committed
effects. Native consumers never substitute classic captions.

The authored native owner fixture saves before the outcome, completes it, then
restores and repeats from archived content and checks replay. Full world and both
random streams must agree. The desktop fixture uses actual Save, End Turn,
Continue and Keep playing controls, checks private delivery and retained prose,
and saves settled completion. Its save callback writes the native scenario owner
codec and restores a fresh owner in the same process. The pending outcome itself
remains unsavable. This adds no Core checkpoints or archive versions and does not
claim naturally earned spaceship victory, cold-process pending-outcome restore,
or independent original-game observations.

This closes the native narrative consumer left open by the preceding classic
slice. Ending artwork/video, the separate classic no-video CENTAURI prompt,
complete native catalogs, remaining M5 gates and the S04 pixel-acceptance contract
question remain open. Browser/additional-platform delivery remains deferred.

Validation for this slice:

- Root/App Release builds pass with zero warnings/errors. Both full required
  formatters ran; the later fixture-only corrections also ran targeted whitespace
  formatting before rebuilding.
- Fifteen focused presentation/native-registry/owner-replay/rate-continuation
  tests pass, with theory pre-enumeration enabled so the named shared rows run.
- Desktop ending suite: 37 checks pass across the captured classic and native
  package paths. The native path compares restored and uninterrupted final world
  and both random streams, private recipient/observer delivery, immutable repaint,
  unsupported pending Save, history, Keep playing and settled Save. All 1,984
  compiled-source hashes match. The restored native dialog was visually reviewed.
- Graph/package checks pass for 44 projects; coverage accounts for 430 families
  and 3,208 shared groups. All 49 protected unrelated hashes remain unchanged.
  No Lua automation machinery changed.

The first full suite found one pre-existing rate-outcome fixture without its now
required native conquest message; the fixture now authors ending content while
retaining the successful-continuation assertion. The first desktop attempt used
the optional specification recipient in its new assertion; the corrected check
reads the actual session-delivery recipient and observer. These failed attempts
are retained in the logs and are not counted as passing evidence.

Evidence includes `build/test-results/m5-native-ending-focused.log`,
`m5-native-ending-ui-final/`, `m5-native-ending-ui-final.log`, and the
`m5-native-ending-final-*-build.log` files. This remains authored contract-derived
regression evidence; M5 remains active.

Final full native suite: 3,330 passed, 11 existing platform/provider skips,
zero failures or errors (3,341 total, 286.337 s), recorded in
`build/test-results/m5-native-ending-final-native.log`. Final root/App formatting
verification both completed successfully; logs are
`m5-native-ending-final-verify-root.log` and
`m5-native-ending-final-verify-app.log`.

### Captured desktop ending movies

Defeat and successful-arrival movies now join the actual private V08 notice.
The notice carries a semantic ending identity; the read-only media query validates
its live command, interaction, participant and observer. Hotseat owner guards and
the desktop conceal/timer path apply before exposing media. Competing arrival and
conquest have no AVI identity in P10 and retain their existing narrative/history
presentation. Media never awards victory or supplies a new game response.

Classic capture retains installation-home `LOSER.AVI` and `VIDEO/WINWIN.AVI`,
including explicit absence and present-empty inputs, in bounded OC2EVD01.
OC2GRC06 and replay OC2ENV07 carry those bytes through ordinary/native saves,
resource publications and replay without reopening source paths. Old resource
versions remain canonical. Scenario-folder changes retain installation-bound
ending selections. No ending stock movie is invented. Native packages instead
select optional `ending.defeat-video`/`ending.arrival-video` resources from their
existing archive, with no classic/stock fallback; missing or wrong-kind content
reports media unavailability while the game continuation remains usable.

The shared dialog movie player now serves herald ranges and whole ending movies.
Skip, Replay, completion and decoder failure preserve the retained notice and
world/RNG state. Accepted Continue, changed dialog identity, conceal, timer expiry
and detachment revoke outstanding frame callbacks. Arrival follows history and
Keep playing; defeat follows history and its actual Quit tail. Pending outcomes
remain explicitly unsavable, and native codecs reject ending interaction metadata
rather than silently dropping it. No Core checkpoint domain was broadened.

Authored desktop fixtures exercise classic/native defeat and arrival, source-free
ordinary desktop save/load, native owner restoration, exact captured media,
repaint, Skip/Replay, late-frame revocation and the real continuation tails. A
four-frame authored AVI exercises the actual decoder with silent output; another
case injects decoder failure. These are contract-derived regression checks, not
original-game observations, naturally earned victories or physical-audio tests.
Original ending artwork/portraits, the classic no-video CENTAURI adapter, complete
native catalogs, remaining M5 gates and the S04 pixel-acceptance contract question
remain open. Browser/additional-platform delivery remains deferred.

Final root/App Release builds and formatting verification passed. The full native
suite passed 3,339 tests with 11 existing platform/provider skips, zero failures
or errors (3,350 total, 308.968 s). Logs use the
`build/test-results/m5-ending-movie-final-` prefix; verification logs are
`m5-ending-movie-verify-root.log` and `m5-ending-movie-verify-app.log`.
The final advisor suite passed 929 checks with the authored four-frame AVI enabled;
its receipt matches all 1,934 recorded source inputs. The shared media UI suite
passed 19 checks with silent audio. The rendered arrival notice preserves its
narrative, completed frame, Replay and Continue within the dialog. Graph/lock
checks pass for 44 projects; coverage accounts for 430 families and 3,208 shared
groups. Both modified Python archive readers compile successfully.
Final editor/archive checks passed 1,888 assertions; their receipt matches all
2,020 recorded source inputs. All 49 protected files remain unchanged. The staged
integration includes only its 48 reviewed paths. This completes the captured
movie integration, not the broader M5 acceptance gates.

### Arrival text resource and unavailable-video presentation

The separate P10 `CENTAURI` dialog now has a P04 reader over selected captured
GAME-language resources. It retains the title and text, expands caller-supplied
slots once, distinguishes missing sections from present-empty overrides, and
bounds resulting text. The classic gameplay content adapter exposes this reader;
native package binding clears it. Original dialog return values do not create a
new outcome branch.

The shared movie view accepts prepared unavailable-media prose and displays it
only when a movie/provider is missing or decoding fails. Replay clears it before
trying again; successful retry, dismissal and detachment leave no stale text.
Authored desktop fixtures exercise this behavior at a real V08 arrival notice,
checking unchanged world/random state and the actual history/Keep playing tail.
These fixtures explicitly supply the prepared prose: they do not yet qualify
automatic derivation of the no-video prompt from an arrival.

The live caller join remains open pending a P10 contract clarification:
“fresh numeric arrival year” in number slot 3 does not explicitly distinguish
raw signed `SpaceshipArrivalYear`, its absolute value, and the year magnitude
after monthly division by twelve. The question is pending with the user. No
interpretation is installed in gameplay. This blocks only that prompt mapping;
the broader desktop M5 goal remains active with browser/platform deferrals.

Validation: both Release builds and root/App formatting verification pass with
zero warnings/errors. The full native suite passes 3,341 tests with 11 existing
skips and zero failures/errors (3,352 total, 314.835 s). Desktop advisor checks
pass 942, including 13 prepared-fallback checks; shared media UI checks pass
19 with silent output. The advisor receipt matches all 1,935 recorded source
inputs. The missing-video capture was visually reviewed for readable fallback
prose and Continue. Logs/receipts use `build/test-results/m5-arrival-fallback-`.
Graph/lock and coverage checks pass for 44 projects, 430 families and 3,208 shared
groups. All 49 protected files remain unchanged. These results cover the reader
and prepared-media presentation, not the unresolved automatic slot mapping.


## Native generated-world desktop startup

A selected package-rule profile with `world: null` now starts the real F05/W02
world-generation and player-setup path in single-player or hotseat. Package rules
and names feed initialization and acceleration; runtime native events bind after
setup. Generated entry neither sets Scenario nor dispatches ScenarioLoaded or
requires its briefing. Ordinary turn events retain their existing behavior.
Host-rule or stored-world selections are rejected by the generated owner before
setup. The desktop selector retains the existing stored-world path and offers
random/customized generation for null-world package profiles.

Both modes use explicit classic-resource absences when the content-folder field
is blank, even with poison RULES.TXT/GAME.TXT beside the saves. The existing native
binding supplies names, production preferences, text, media, autosaves and package
identity. Single-player default Save uses the existing F06 scenario capsule and
its fresh-seed load semantics. Hotseat uses the existing native desktop owner save
and concealed access on restoration. Engine-level native single-player snapshots
and producer-free replay separately preserve exact world and both RNG streams;
this change introduces no checkpoint format or pending-operation admission.

The three `F05.native-generated-*` groups exercise native rules, actual founding
with native names, post-setup event timing, owner restoration/replay, N04 double
movement, private restore and subsequent handoff, plus early invalid-selection
rejection. The desktop probe drives real setup, Military and Save controls, then
a separate process reloads both outputs without source content. These are authored
composition regressions, not original-game observations or a complete native
base catalog. Browser/platform work and the other M5 acceptance gates remain open.

Validation: the final native run succeeds with 3,344 passed, 11 existing skips
and zero failures (`build/test-results/m5-native-generated-native-final.log`).
Both Release builds have zero warnings/errors. Generated desktop entry and
separate-process resume pass 20 and 17 checks; the stored-world regression passes
22 and 17 (`build/test-results/m5-native-generated-ui-final/` and
`build/test-results/m5-native-generated-stored-regression/`). All four receipts
match 1,937 distinct compiled-source hashes. The generated Military captures
show readable native unit names and movement values after entry and reload.
Root/App formatters ran; root verification passed, and App's brace-insertion
whitespace findings were corrected and verified with the full App whitespace
check plus affected-file verification. Graph/lock and coverage checks pass for
44 projects, 430 families and 3,211 shared groups. All 49 protected unrelated
file hashes remain unchanged. No Lua automation machinery changed; browser
execution and original-game interoperability retain their separate evidence scope.


## Automatic desktop spaceship launch media

The real Spaceship command now retains accepted launch confirmation in a private
media stage. Its Continue action runs the existing V07 launch once. Closing media,
Skip/Replay, rendering and decoder completion do not perform the launch or submit
a second decision. Cancellation/timeout delivered after acceptance resolves the
stage and still performs the accepted launch; declining the earlier confirmation
continues to preserve the unlaunched ship. Pending launch saving is explicitly
rejected by both owner/checkpoint codecs, with no broader checkpoint admission.

Classic entry captures the installation home's `VIDEO/LAUNCH.AVI` in OC2LVD01,
carried through OC2GRC07 resource closures and OC2ENV08 replay environments.
Missing and present-empty inputs remain distinct; immutable replacements retain
them and older versions remain canonical. Native packages select the optional
`spaceship.launch-video` resource and never substitute a classic movie. Queries
require the current private command/interaction and hotseat access authority.

The desktop binds both adapters to its shared revocable movie player. Actual
Spaceship/report/confirmation, Skip/Replay, Continue and Save controls are covered
alongside owner-level exact-effect, stale-reply and hotseat checks. Settled saves
restore before launch after source removal; native completion also compares the
entire world and both random streams. An authored four-frame AVI exercises real
decoding, and an injected failure exercises the same V07 continuation. This is
composition evidence, not an original-game observation or physical audio test.
Browser/platform work, pending-launch persistence and broader M5 gates remain
separate.

Validation: root and App formatting/verification and Release builds pass with
zero warnings/errors. `build/test-results/m5-launch-native-final2.log` records
3,353 passing native tests and 11 existing platform/opt-in skips. The final
`m5-launch-advisors-final/desktop-advisors.json` records 1,040 passing checks with
the authored four-frame AVI enabled, including all seven launch profiles;
`m5-launch-editor-final/desktop-editor.json` records 1,890 passing checks,
including captured-resource save/replay regressions. The editor receipt binds
2,028 current compiled inputs, and the advisor receipt binds 1,941; both match
the checkout. Decoded and unavailable launch captures were visually inspected.
Project/lock checks pass for 44 projects, and coverage accounts for 430 families
and all 3,212 shared groups. The 49 recorded unrelated files remain unchanged.


## Desktop classic map export

**Edit world… → Scenario parameters → Save map…** now writes the current map
through F06's raw `.MP` stream, under the existing separately issued editor
authority. The enabled owner must be settled. The writer captures the complete
header, all 21 X and Y starts, and compatible tile records before opening output;
it does not run scenario-save preparation or change world/process, revision or
either random stream. Open/write/close failures remain explicit.

The shared scenario/map picker flow holds desktop pumping, ignores duplicate
requests, rejects a changed revision, and discards a late result after disposal.
Cancellation writes nothing. Native replay v35 records map output status and
attempted bytes; desktop replay uses bounded memory outputs and never recreates
the recorded external path. Existing scenario exports retain their behavior.

Owner tests cover both ordinary and native-package games, all output failure
stages, raw-map round trips and actual F05 premade loading/normalization. Desktop
checks exercise the actual button/picker continuation and native filesystem
writer, cancellation, stale selection, disposal and isolated replay. These do not
establish original-game interoperability or qualify the OS-native picker itself.
Hotseat editing, browser and additional-platform work remain outside this slice;
M5 remains in progress.

Root and App formatters, affected-file verification and Release builds pass with
zero warnings/errors. `build/test-results/m5-map-export-focused-final.log` records
eight passing map/scenario export cases; `m5-map-export-native-final.log` records
3,356 passing native tests and 11 existing platform/opt-in skips. The final
`m5-map-export-editor-final/desktop-editor.json` passes 1,892 checks, and its
receipt matches all 2,030 compiled source inputs. The rendered Save map result was
visually inspected. Graph/lock checks pass for 44 projects; coverage accounts for
431 families and all 3,215 shared groups. All 49 protected unrelated files retain
their recorded hashes.

## Native tutorial text integration

The selected native text catalog now supplies fourteen existing F04/V03/U02/V05
tutorial callers, including the five human-turn hints and six advance tutorials.
The local gameplay owner supplies an operation-scoped reader. Core still owns
eligibility, ordering, recipients and acknowledgment effects. Missing selected
native messages fail explicitly; classic/ordinary callers retain their existing
stock prose. No checkpoint format or gameplay timing changes are introduced.

Five focused regression groups pass: catalog selection/admission, private caller
routing, retained prompt restoration without a new lookup, and complete native
owner restoration for waiting and already accepted tutorial replies. Completion
matches uninterrupted world, notices and random state. The desktop advisor suite
passes 1,008 checks on an isolated KWin virtual Xwayland display, including exact
authored prompt text, repaint stability and Continue returning to player input.
The receipt is `build/test-results/m5-tutorial-advisors-final/desktop-advisors.json`;
its 1,947 source-identity inputs matched the tested checkout. Optional council
video was disabled in this run. These are implementation regression observations.

Both required solution formatters pass and preserve all unrelated C# inputs.
The full native suite passes 3,361 tests with 11 expected skips and no failures
(`build/test-results/m5-tutorial-native.log`). Formatting verification in both solutions and final desktop source-identity
reconciliation pass. Classic
TUTORIAL section/parameter mapping, additional tutorial callers and complete
standalone locale qualification remain open. This integration does not complete M5.

## Scenario technology modifier site qualification

M5-R03 now has an expanded native scenario regression using all nine registered
modifier sites. Its authored world includes a Temple, Colosseum, Cathedral,
Barracks and naval unit. Real scenario variable commands and a V03 Radio grant
jointly enable the operands; neither state nor technology alone suffices. Closing
the state gate removes their effects while retaining the acquired technology.

The C03 building contribution changes from 3 to 20: Temple `(2+3)*2`, Colosseum
`3+4` and Cathedral `-2+5`. Fundamentalist tax rises by exactly 17 and returns to
its baseline on revocation. Barracks upkeep changes from 4 to 9, and naval
movement from 6 to 12. Actual turn completion charges the quoted upkeep and
collects the calculated tax. Queued variable restoration, settled native owner
restoration and isolated replay preserve the resulting world and random state.
Repeated report observation remains read-only.

Nineteen related scenario-rule and production-advice groups pass, including the
original and expanded operand groups; the separate native city-preference group
also passes.
These are specification-derived integration regressions, not original-game
observations. Root and app formatters and affected-file verification pass, with
all 2,012 protected C# files unchanged. The root Release build passes without
warnings/errors, and graph/coverage checks pass (44 projects, 431 families,
3,221 shared groups). Test receipts are
`build/test-results/m5-all-modifiers-related.log` and
`build/test-results/m5-all-modifiers-city-preferences.log`. This qualifies the
named operands in this scenario/city-turn domain; C04 mood ordering, failure
prefixes and other remaining M5-R03 callers still require their own evidence.


## Scenario mood-stage integration

A native scenario fixture now uses a twelve-citizen city to expose C04's facility
stage before the government stage. The matrix covers Monarchy, Communism,
Republic, Democracy and Fundamentalism with actual scenario-variable commands,
a V03 Radio grant and the selected authored building modifiers. State alone leaves
the baseline unchanged; state plus technology changes the facility contribution
from 3 to 20. The test requires more than three unhappy citizens before facilities,
checks the resulting stage-2 count, and checks that the final prepared city report
matches the recorded happy/unhappy history. Closing the state gate restores the
baseline without removing Radio. Read-only observation consumes no gameplay RNG.

Native owner restoration retains the enabled calculation and isolated replay
matches the final world/RNG state after gate reversal. All 21 related scenario-rule,
production-advice and native city-preference regression groups pass, including
this five-government matrix (`build/test-results/m5-mood-related.log`). The root
Release build also passes. Root/app formatters and affected-file verification
pass; all 2,012 protected C# files remain unchanged. Graph/coverage checks pass
for 44 projects, 431 families and 3,222 shared groups.

These are specification-derived integration expectations. This fixture does not
exercise every government/wonder/garrison/war-unhappiness combination, excess
unhappiness or failure prefixes; their wider M5-R03 qualification remains open.
No product gameplay, checkpoint format or browser behavior changes in this slice.

## Native city-turn notice integration

The selected native text package now supplies all 27 existing food, production,
support, mood, pollution, upkeep and spaceship notice branches. The typed
`city-notice.*` registry admits only each caller's named values; literal Unicode,
classic percent markers and carets are preserved. Spaceship arrival uses the
package's annual/monthly calendar labels. Missing or invalid selected fragments
fail explicitly. Ordinary/classic owners keep their existing stock prose.

The session carries the selected reader into each operation context, including
restored native owners. Core still owns eligibility, effect timing and recipients.
City-private notices suppress catalog lookup during autoplay. A removed producing
city retains its supplied name/owner, and public wonder/space announcements retain
their existing explicit audience. No checkpoint format or pending-save admission
changes.

Five shared groups cover all message IDs and parameters, calendar selection,
admission failures, recipient privacy, autoplay and removed-city names. Actual
upkeep with a missing `in-hock` message retains the building loss and 20-gold
credit, completes the required city tail and reports the presentation failure.
Actual Temple construction publishes the custom Garden Hall message once;
restored native owners and isolated replay match uninterrupted world/RNG state.
The desktop check restores before production, clicks End turn, answers any
intermediate choices and checks the Messages panel and read-only repaint.

Validation passes: the full native suite reports 3,368 successes and 11 existing
platform/opt-in skips (`build/test-results/m5-city-notice-native.log`); all ten
focused city-notice/presenter groups pass on the formatted build
(`build/test-results/m5-city-notice-focused.log`). Root and App Release builds,
both required formatters and affected-file verification pass. All 2,005 protected
C# files remain unchanged. Graph/coverage checks account for 44 projects,
431 families and 3,227 shared groups.

The final desktop receipt is
`build/test-results/m5-city-notice-advisors-final/desktop-advisors.json`:
1,014 checks pass, with optional council-video decoding disabled. Its identity
receipt matches all 1,951 current source inputs. The first desktop attempt
exposed a test-driver loop that selected the Military council tab repeatedly;
the corrected driver selects Close council and the full rerun passes. This was
a driver correction, not a gameplay change.

These are authored integration regressions, not original-game observations.
Complete standalone catalogs, classic GAME section mappings, other runtime text
families and wider M5 acceptance remain open; browser/platform delivery stays
deferred.

## Native turn-notice integration

Native packages now supply all 18 existing global/civilization-turn notice
branches: warming warning/transformation, six uprising descriptions, seven
border notices, war ending and singular/plural casualty summaries. Only the
reached `turn-notice.*` message is required. Its admitted values preserve literal
Unicode and substitution markers, with invariant decimal coordinates/counts.
Catalog content cannot introduce choices or change gameplay eligibility.

Core retains recipient, revelation and autoplay gates. Actual W05 tests cover
the warning threshold and terrain transformation, missing-message failure after
which terrain/counter work still completes, and autoplay suppression before
lookup. Actual A08 withdrawal retains relocation and intruder-marker clearing
when native text fails. W06 spawning retains its creation and revelation behavior;
an unrevealed uprising never consults its message. V04 stale-war notices use live
installed civilization names, and casualty summaries stay private to their
supplied owner. Ordinary/classic owners keep their existing stock prose.

A whole native owner saves before warming, completes the next round, then
restores/replays from archived content. World and both random streams match
uninterrupted execution, with one authored warming notice. The desktop check
restores that owner, clicks End turn, closes intermediate council choices and
verifies the Messages panel. Repainting changes neither world/RNG state nor
notice count. No new pending-operation support or codec version is added.

Validation: all 3,375 native tests pass, with 11 existing platform/opt-in skips
(`build/test-results/m5-turn-notice-native.log`). The formatted build passes all
12 selected new/native and existing presenter groups
(`build/test-results/m5-turn-notice-focused-final.log`). Root/App Release builds,
both required formatters and affected-file formatting verification pass. All
2,008 protected C# files remain unchanged. Graph/coverage checks pass for
44 projects, 431 families and 3,234 shared groups.

The desktop receipt at
`build/test-results/m5-turn-notice-advisors/desktop-advisors.json` passes 1,020
checks, with optional council-video decoding disabled. Its identity receipt
matches all 1,954 current source inputs. These checks use real controls in the
isolated desktop compositor; no new physical-media or original-game evidence
is claimed.

These are authored integration regressions. Complete native catalogs, classic
GAME mappings, remaining text consumers and the wider M5 acceptance gates remain
open. Browser and additional-platform work remains deferred.

## Native government decision text

Three V02/V03 government decisions now use the selected native package: the
government chooser, the player's revolution confirmation and the revolution
offer following a research grant. Native fragments admit only the caller's current
and proposed government names. Confirmation labels supply prose only: Start=0
and Keep=1 for the player action, versus Keep=0 and Start=1 for the research offer.
Available governments, identity/order, cancellation and private recipients remain
with the existing operations. Ordinary/classic wording remains unchanged.

Seven new shared groups cover the selected locale, literal markers/Unicode,
missing/invalid messages and labels, government selection through its real rate
child, both player replies, the Library grant's private replies and committed
acquisition on missing text. A direct checkpoint check makes the catalog reader
unavailable after preparation and verifies that the government picker still
renders its saved prompt and completes without a new lookup. Whole-owner tests
cover waiting and accepted responses, saved command ownership and isolated replay.
Accepted scenario replies withdraw the player's visible interaction; their
private command result remains with the authorized scenario client.

The desktop probe opens the real Library offer, saves through the actual Save
control, reads the encoded file into a fresh owner in the same process, checks
the restored prompt/labels and interaction identity, then answers Keep and Start
through their controls. Both outcomes match uninterrupted world and random state,
retain the acquired advance once and keep completed scenario results private.
This text binding adds no checkpoint format or pending-operation support. A
pending ordinary player revolution remains unsavable; rate-dialog text is a
separate consumer. This probe does not claim a new separate-process cold restart.

Validation: all 3,382 native tests pass, with 11 existing platform/opt-in skips
(`build/test-results/m5-government-text-native.log`). The formatted build passes
all 13 selected new and existing government groups
(`build/test-results/m5-government-text-focused-final.log`). Root/App Release
builds, both required formatters and affected-file formatting verification pass.
All 2,008 protected C# files remain unchanged. Graph/coverage checks pass for
44 projects, 432 families and 3,241 shared groups.

The desktop receipt at
`build/test-results/m5-government-text-advisors/desktop-advisors.json` passes
1,038 checks, with optional council-video decoding disabled. Its identity receipt
matches all 1,958 current source inputs. Both restored government screenshots
were inspected; the authored prompt and both action labels are visible. These
checks exercise real controls in the isolated desktop compositor and provide no
new original-game or physical-media evidence.

These are authored integration regressions. Full native catalogs, classic GAME
bindings, remaining presentation consumers and broader M5 gates remain open.
Browser and additional-platform delivery stays deferred.


## Native government-to-rates flow

The next menu after native government selection now uses selected authored
content for the rate report, tax/science/luxury adjustments, hold selection and
percentage labels. Numeric reply identities, captured caps, balancing, shared
holds, preview calculations and accepted changes remain owned by V02. Existing
ordinary/classic wording is preserved. The content registry permits government
names, prepared report values and translated rate/hold names without giving
content control over the offered choices.

Four shared groups cover selected locales and literal values, malformed/missing
content, every menu boundary with waiting and accepted responses, real player
rate commands and government children, authorized recipients, native file
restoration and isolated replay. Saved prompts survive unavailable later catalog
access. Missing overview text after selecting Monarchy retains that government
and the already applied preview. The binding adds no Core checkpoint or codec
version and does not expand supported pending-operation admission.

The desktop probe opens the civilization editor, invokes government selection,
chooses Republic, sets a science hold and enters tax adjustment. Actual Save
writes the pending draft; a fresh owner in the same process reads that file and
restores the exact prompt, options and interaction identity. Repaint does not
repeat preview effects. Apply and Cancel are compared against uninterrupted
completion, with one government effect, at most one accepted rate effect and
matching world and both random streams. This is an authored integration check,
not a new cold-process or original-game observation.

Validation: all 3,386 native tests pass, with 11 existing platform/opt-in skips
(`build/test-results/m5-rate-text-native.log`). All 18 selected native-rate,
government and existing rate-editor groups pass against the final formatted
build (`build/test-results/m5-rate-text-focused-final.log`). Root/App Release
builds, required formatters and affected-file formatting verification pass.
Graph/coverage checks cover 44 projects, 433 families and 3,245 shared groups.
All 2,016 protected C# files remain unchanged.

The receipt at `build/test-results/m5-rate-text-advisors/desktop-advisors.json`
passes 1,060 checks, with optional council-video decoding disabled. Its identity
receipt matches all 1,962 compiled source inputs. Both restored-rate screenshots
were inspected: authored report values and percentage choices are readable in
the scrollable dialog. The probe exercises real desktop controls in the isolated
compositor. It provides no new original-game or physical-media evidence.

Complete catalogs, classic GAME mappings, remaining runtime consumers and wider
M5 acceptance remain open. Browser and additional platforms stay deferred.


## Native research navigation and retained Help

The V03 navigation consumer now reads 18 selected native fragments: ordinary and
forced research prompts, goal and Help prompts, Help/future/prerequisite option
labels, four research/steal path forms and the goal/category/None/Back/Continue
controls. Choice identities, captured Help operands, illustrations, reference
targets, cancellation gates and the one retained recommendation remain with the
existing operations. Forced selection no longer prepares an unused ordinary
prompt. Ordinary/classic wording is preserved.

Three new shared groups exercise every fragment with selected locales and literal
operands, reject malformed/missing content, and restore waiting/accepted input at
every boundary of the actual forced selector's goal/Help/path sequence. A foreign
civilization remains the subject while the local editor retains the private
choice. Native owner files and replay preserve world/random state, research
progress and unchanged knowledge, with one selected-research effect. Missing
forced-choice text releases the editor without selecting a research target.
The native encyclopedia-owner fixture explicitly supplies the navigation text
needed by its science-advisor goal action as well.

The desktop check opens the technology editor, chooses a foreign civilization,
opens research goals, switches to units and enters unit/prerequisite Help. Actual
Save writes that nested choice. A fresh owner in the same process restores the
exact authored prompt and interaction identity; repaint does not reroll the
recommendation. Both research and explicit None finish through Help, the path
page and selection controls, matching uninterrupted state and terminal receipts.
This does not add checkpoint formats or pending admission, and makes no new
separate-process cold-restart claim.

Validation: all 3,389 native tests pass, with 11 existing platform/opt-in skips
(`build/test-results/m5-research-text-native.log`). All 13 selected new navigation,
research-editor and prepared-checkpoint groups pass against the final formatted
build (`build/test-results/m5-research-text-focused-final.log`). Root/App Release
builds, required formatters and affected-file formatting verification pass.
Graph/coverage checks cover 44 projects, 434 families and 3,248 shared groups.
All 2,017 protected C# files remain unchanged.

The final desktop receipt at
`build/test-results/m5-research-text-advisors/desktop-advisors.json` passes 1,078
checks, with optional council-video decoding disabled. Its identity receipt
matches all 1,966 compiled source inputs. Both restored Help screenshots were
inspected: the authored prompt and both captured subjects are readable. The
final compositor log is `build/test-results/m5-research-text-compositor-final.log`;
the initial log retains the missing-fixture-content failure. These checks use real
controls in the isolated compositor and provide no new original-game or physical
media evidence.

Research advice/notices, the rule-derived P08 Help fact body, complete catalogs
and classic mappings remain open, together with broader M5 acceptance. Browser
and additional platforms stay deferred. These are authored integration regressions.

## Native research notices and rule facts

The native research path now consumes 30 selected `research-information.*`
fragments for completion, abilities, advice, acquisition, emissary knowledge,
Barracks sales, golden ages, wonder expiry, revolution announcements and short
rule-derived Help. Native owners bind the reader through the existing Session
content context. Ordinary/classic owners retain their existing wording. Installed
rule names, numeric `EncyclopediaRuleFacts`, recipient gates and effect ordering
remain owned by their existing callers. The same reference renderer serves
Foreign Minister advance Help and research tutorials.

Advice preserves its retained recommendation and Core item order. Future counters
and prerequisite option names use the research-navigation fragments. Parameter
values are literal, numeric values use invariant decimal text, and malformed or
missing reached native content fails without an English fallback. Fragments and
composed notices/pages have a 65,536-code-unit bound. Parsed-fragment caches never
retain live operands or rendered text. Full Civilopedia prose is a separate
content surface.

Shared regressions cover all 30 selected fragments in two locales, malformed and
unavailable operands, unrelated unselected content, private recipients, custom
rule names/facts and unchanged world/random state. Actual completion grants the
advance before showing its next choice. Waiting and accepted native owner saves
restore that choice, completion/advice notices and the already applied discovery;
continuation and replay match uninterrupted execution. A missing completion
fragment fails after the grant and cleared progress, preserves those effects and
releases editor authority. Existing navigation regressions now traverse authored
unit/advance fact pages at every waiting/accepted boundary.

The desktop probe opens **Edit world → Civilization → Complete current research**,
displays the authored completion/advice in Messages, and saves during the next
research choice through the actual Save control. A fresh owner in the same
process reopens the file, retains the exact private interaction and messages,
and completes with one discovery, one terminal effect and matching world and both
random streams. The companion research navigation probe saves on the unit Help
fact page and finishes both research selection and explicit None. Repaint does
not change state or republish notices. These are authored integration regressions;
they add no pending-operation admission or separate-process cold-restart claim.

Validation: all 3,393 native tests pass, with 11 existing platform/opt-in skips
(`build/test-results/m5-research-information-native-final.log`). All 15 selected
research information/navigation, private notice and completion-host groups pass
against the formatted build (`m5-research-information-focused-final.log`). Root
and App Release builds and both required full formatters pass. Graph/coverage
checks cover 44 projects, 435 families and 3,252 shared groups. All 2,017 protected
C# files remain unchanged. The earlier incomplete native run ended with signal
143 and is not counted as passing evidence; the completed final run supersedes it.

Affected-file formatting verification passes for both solutions. The final
receipt at `build/test-results/m5-research-information-advisors/desktop-advisors.json`
passes 1,092 checks, with optional council-video decoding disabled. Its identity
receipt matches all 1,969 compiled source inputs. Final restored unit-Help and
completion screenshots were inspected: the authored fact rows, reference link,
Back control and next-research choices are readable. The probe runs real desktop
controls in the isolated compositor; it adds no original-game or physical-media
observation.

Complete locale catalogs, classic GAME section mappings, remaining runtime text
consumers and the wider M5 acceptance gates remain open. The earlier movement
cold-restart qualification remains separately scoped. Browser and additional
platforms stay deferred.

## Native Foreign Minister and embassy text

P07's Foreign Minister and embassy report flow now consumes 57 selected
`foreign-report.*` fragments. The profile covers report headings and contact
rows, power/reputation, navigation, attitude marking, embassy facts and traits,
relationships, city annotations, advance category/epoch names, disclosure
fallbacks and the S02 negotiation-veto notice. Native power/reputation operands
are their existing clamped ordinal values, without classic indexed-label reads.
Ordinary/classic owners keep their prior presentation.

`SinglePlayerIntelligence` still renders an immutable prepared report. Its native
binding also reaches the shared emissary/city-mission intelligence window through
`SinglePlayerWindows`. Foreign-report admission, embassy and difficulty disclosure,
A08 appraisal, explicit refresh and private recipient rules remain with their
existing owners. Back navigation and repaint reuse prepared content. Native text
cannot add choices, authorize hidden fields or alter reply identities. Fragment
and composed-report bounds are 65,536 UTF-16 code units; selected missing/invalid
content fails explicitly after any earlier committed effects.

Shared cases cover all selected fragments in two locales, strict parameters,
literal tokens, trait/category/epoch/city fact composition and report bounds.
A report with no embassy and a higher difficulty succeeds without private
military/treasury/intelligence fragments, shows no private treasury value, and
rejects a foreign observer's reply. Waiting and accepted native owner saves at
all report/advance/attitude boundaries preserve captured prompts and later
navigation, with one accepted attitude effect and matching world/random state.
Producer-free replay matches the final operation state.

The veto fixture declares a Negotiation event in the native package before
installation. Its one-shot treasury effect precedes the authored veto dialog;
waiting/accepted save restoration and replay retain that credit once, without
Contact publication or a meeting. Missing report-heading text preserves the
completed A08 NuclearThreat effect. Missing veto text preserves both the credit
and consumed event while still preventing contact. The first fixture attempted
to append an unbound event after installation and was rejected by native save
validation; the corrected fixture uses the actual package lifecycle.

The desktop probe uses the Foreign Minister toolbar, intelligence, advance Help,
attitude controls and Save. It saves either the intelligence report or the veto,
reopens the file into a fresh owner in the same process, and compares actual
navigation/Close with uninterrupted completion. Text, options, private interaction
identity, world and both random streams must match; repaint performs no additional
appraisal. The option comparison uses decoded values and labels rather than
collection reference identity. This is authored integration evidence, not a new
separate-process or original-game observation.

Validation: all 3,399 native tests pass with 11 existing platform/opt-in skips
(`build/test-results/m5-foreign-text-native-final.log`). All 32 selected P07
foreign/contact/intelligence groups pass against the formatted build
(`m5-foreign-text-focused-final.log`). Root and App Release builds and the required
full formatters pass. Graph/coverage checks cover 44 projects, 436 families and
3,258 shared groups. All 2,022 protected C# files remain unchanged.

Affected-file formatting verification passes for both solutions. The final
receipt at `build/test-results/m5-foreign-text-advisors/desktop-advisors.json`
passes 1,108 checks with optional council-video decoding disabled. Its identity
receipt matches all 1,973 compiled source inputs. Restored intelligence and veto
screenshots were inspected: custom leader/civilization/city values, authored
facts and navigation render in the existing scrollable dialog, and the private
veto exposes its Close action. The final native/UI checks use the formatted
source; earlier rejected fixture/assertion runs are not passing evidence.

Full redistributable catalogs, V05 audience/conversation prose and wider M5
acceptance remain open. No Core checkpoint format or pending-operation admission
changes. Browser and additional platforms remain deferred.

## Native audience to gold gift flow

The integrated native path is **Foreign Minister → Contact an ally → conversation
→ Offer a gift → Gold → choose 50 gold → end audience**. It uses the existing
P07/V05 continuation tree and native owner codec. No Core algorithm, pending
operation admission or checkpoint component changed. The selected locale supplies
72 `audience.*` fragments for reception, audience demands, conversation menus and
notices, and gift selectors/notices. Technology/city/unit selectors keep their
captured identities and names; grant children retain the existing native research
and government consumers. Other diplomatic branches still have separate stock
presentation consumers, as listed in the [profile](content/data-format.md#audience-conversation-and-gifts).

Conversation labels are read only for the Core-admitted menu subset. The allied
restore case deliberately omits alliance/peace proposal and tribute/withdrawal
labels. Semantic recipients and disclosure gates remain unchanged. Selected
invalid content fails explicitly; unavailable actions do not require their
fragments. Literal native percent/caret characters are not classic substitutions.
Fragments and composed notices have the existing 65,536-character bound.

Shared cases cover the complete selected fragment domain in two locales, malformed
and missing fragments, all audience/conversation/gift/emissary notice variants,
and recipient privacy. Waiting and accepted saves at conversation, gift menu,
gold selection and post-payment return preserve private text, interaction identity,
notices and random state. Completion transfers 50 gold exactly once and matches
producer-free replay. A foreign controller cannot inspect or answer the choice
or receive its private notices. That controller test is separate from the
single-frontend save fixture; a revoked extra frontend does not silently become
an authorized restorable owner.

Failure checks distinguish an unavailable amount label from a failed acceptance
notice. Before payment, a failed prompt preserves the already entered audience
workspace and charges nothing; disposal does not invent the gameplay cleanup
that the unfinished conversation never reached. After payment, failed acceptance
presentation stops the operation with its transfer and unfinished audience
workspace intact. Successful completion tests normal cleanup separately. Neither
failure retries or repeats effects on a later pump.

The desktop probe uses the actual Foreign Minister toolbar, Contact, conversation,
gift and Save controls. It writes the pending gold selector to a native owner
file, reads it into a fresh owner in the same process, compares displayed text,
options and identity, then answers both original and restored windows. It checks
one transfer, one native acceptance notice, normal meeting cleanup and identical
world/both random streams. Repaint applies no effects. This is authored desktop
integration evidence, not a new cold-process or original-game observation. The
mandatory earlier nested-choice cold-restart gate retains its recorded scope.

Validation: all 3,404 native tests pass with 11 existing platform/opt-in skips
(`build/test-results/m5-audience-native-final.log`). All 42 selected audience,
emissary and P07 foreign-report/contact groups pass against the formatted build
(`m5-audience-focused-final.log`). Root and App Release builds, the required full
formatters, and affected-file formatting verification pass for both solutions.
Graph/coverage checks cover 44 projects, 437 families and 3,263 shared groups.
All 2,017 protected C# files remain unchanged.

The final receipt at `build/test-results/m5-audience-advisors/desktop-advisors.json`
passes 1,118 checks with optional council-video decoding disabled. Its identity
receipt matches all 1,977 compiled source inputs. The restored gold-selector
screenshot was inspected: the native prompt, Cancel and all four amounts
(50/100/150/200) are visible, with literal percent/caret markers intact. The save
file is `native-audience.oc2owner` beside that receipt. Earlier fixture runs
caught duplicated catalog setup, extra frontend ownership and an incorrect
failure-cleanup expectation; they are not passing evidence. Final validation
uses the corrected fixtures and formatted source.

M5 remains open: complete redistributable catalogs, other diplomatic text
consumers, editor interchange observations, broader scenario/event joins and the
remaining acceptance matrix are not completed by this path. Browser and additional
platforms remain deferred.

## Native local diplomacy text integration

The remaining existing local V04/V05 Session consumers now use 124 selected
`diplomacy.*` fragments alongside the earlier audience and Foreign Minister
profiles. This completes these consumers' native text bindings, not the full
redistributable catalog or the M5 acceptance matrix. The profile includes opening
alliance/peace/ceasefire and concession offers, treaty bargaining, technology
sale/exchange/captured selection, mercenary favors, ally aid, border requests,
attack permission, and war/contact/treaty announcements. Research and government
children keep their established native profiles.

All nine existing attack-prompt callers pass their operation context. Numeric
reply identities, participant ownership and Core conditions remain unchanged;
opening offers still distinguish zero-as-accept from concession acceptance, and
an accepted attack warning still grants permission without declaring war. Native
composition preserves only the selected payment, technology, city and treaty
operands, with no built-in prose surrounding selected text. Names come from the
existing captured decisions or installed rules. Each fragment and composed
message is bounded to 65,536 UTF-16 code units.

Shared checks cover all selected fragment kinds in two locales, schema/operand
failure, the full implemented notice enum domains and their private versus viewer
recipients. The notice test records delivery separately from the existing
64-entry private history, and checks its retained suffix. Optional city and treaty
fragments can be absent on branches that do not read them. Real Core/Session
checks cover treaty technology/gold/solidarity cancellation and timeout, opening
alliance acceptance/decline, reception before technology exchange, direct sales,
paid help, gold/technology mercenary prices, a war-alliance request, and all four
attack-warning consequences. These checks preserve the original outcomes and
controlled random choices.

The native owner integration follows **Foreign Minister → Contact an ally →
Request a favor → Exchange maps → end audience**. Waiting and accepted saves at
the conversation, favor and post-exchange boundaries retain prepared text and
responses, then compare world, notices and both random streams with uninterrupted
execution. Producer-free replay matches the final world. The partner's previously
known tile becomes known to the requester, both treasuries remain unchanged, and
there is exactly one native acceptance notice.

The desktop probe uses actual toolbar/dialog and Save controls, writes the favor
choice to a native owner file, then opens a fresh owner in the same process.
It checks restored text, options, identity and inert repaint before completing
both branches through the real Exchange maps button. This adds desktop evidence
for existing checkpoint support; it does not expand pending-operation admission
or make a new cold-process claim. Earlier cold-restart qualification retains its
recorded scope.

Failure checks retain Core ordering. Missing favor text leaves the entered contact
without map disclosure; a missing map-acceptance notice also stops before the
exchange. A missing negotiated-treaty announcement leaves the already formed
alliance intact. Subsequent pumps do not repeat these effects. Existing privacy,
authentication and unsupported-operation rejection remain in force.

Validation: all 3,410 native tests pass with 11 existing platform/opt-in skips
(`build/test-results/m5-diplomacy-native-final.log`). All 244 selected V04/V05 and
P07 foreign-report/contact groups pass against the formatted build
(`m5-diplomacy-focused-final.log`). Root and App Release builds, the required full
formatters and affected-file formatting verification pass for both solutions.
Graph/coverage checks cover 44 projects, 438 families and 3,269 shared groups.
All 2,018 protected C# files remain unchanged.

The final receipt at `build/test-results/m5-diplomacy-advisors/desktop-advisors.json`
passes 1,129 checks with optional council-video decoding disabled. Its identity
receipt matches all 1,981 compiled source inputs. The restored favor-menu
screenshot was inspected: the partner name, native prompt and all four action
labels are visible, wrapping within the dialog with literal percent/caret markers
intact. The save file is `native-diplomacy.oc2owner` beside that receipt. Earlier
fixture runs incorrectly expected an unbounded notice history and skipped the
actual reception before exchange; final validation uses the corrected fixtures
and formatted source.

The next standalone-content gate still requires complete redistributable locale
catalogs and remaining runtime families beyond diplomacy; classic text-section
mapping remains separate. Original-game editor interchange, wider event/mechanic
joins and the remaining M5 acceptance review remain open. Browser and additional
platforms remain deferred.


### Native movement and combat text

The existing local movement/trade/village and combat/capture presentation
consumers now select 87 `movement.*` fragments from the native content archive.
Landfall, automated-movement stop, caravan actions, expulsion/fatigue, palace
relocation and captured-technology choices preserve their numeric response and
cancellation contracts. The selected reader travels through the existing local
operation context; ordinary/classic owners retain their stock prose. The
[profile](content/data-format.md#movement-trade-combat-and-capture) documents each
fragment and its permitted operands. No Core mechanic, file version or checkpoint
admission changed.

The integrated desktop path is **native scenario land move → surviving city
capture → one-shot CityTaken event → required captured-city report**. It reuses
the existing movement/capture children, native scenario owner codec, session
reply ownership and desktop Save controls. The fixture authors visibly distinct
native capture notices containing literal `%STRING0` and `^`. Captured ownership,
plunder/population effects and the event's treasury change are already applied at
the report. The saved report, private notices, full world/process state and both
RNG checkpoints must agree with uninterrupted execution after restoration and
completion. Waiting and accepted responses, cancellation, stale replies and
producer-free replay are covered separately by automated owner regressions.

The initial village-scrolls candidate was smaller mechanically but fails the
existing native scenario admission rule: `CanCaptureScenarioArrivalBoundary`
requires a capture child. The implementation retains that rejection and tests
it explicitly. Native village text and the nested Monarchy choice are covered
without broadening Save admission. Earlier ordinary-owner hut cold-restart
qualification retains its recorded scope.

The desktop driver supports `--flow native-capture-text`. It starts three distinct
application processes: uninterrupted baseline, save-and-terminate, then cold load
and completion. It uses real Move, event acknowledgment, Save and city-report
controls. The fixture's empty task envelope grants no scenario script authority;
existing resume approval controls remain exercised. Comparisons include private
notice history and require exactly one native capture notice when present.

Reproduction on the isolated Linux KWin/Xwayland display:

```sh
DOTNET_PROCESSOR_COUNT=4 python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/m5-movement-cold-compositor.log \
  python3 tools/dotnet/run_hut_move_desktop.py --flow native-capture-text \
  --assets build/desktop/content/assets --fonts build/desktop/content/fonts \
  --probe tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  --output build/test-results/m5-movement-desktop-cold \
  --adapter dotnet src/OpenCiv2.Desktop.Automation/bin/Release/net11.0/OpenCiv2.Desktop.Automation.dll --human
```

This closes another native runtime text family, not the M5 acceptance inventory.
Unit-execution/lifecycle and other unbound consumers, complete redistributable
catalogs, classic section mappings, original-game interchange and wider M5
qualification remain open. Browser and additional-platform delivery stay deferred.
All fixtures here are authored cleanroom regressions, not independent original-game
observations.


Validation: root, App and desktop-automation Release builds pass with zero
warnings/errors. Full root/App formatting and affected-file verification pass.
All 498 focused movement/combat/trade/capture/village groups pass; the full native
suite passes 3,418 tests with 11 existing platform/media skips (3,429 total).
The desktop advisor suite passes 1,129 checks. Coverage accounts for 3,277 shared
groups across 439 families; all 44 project boundaries pass.

`build/test-results/m5-movement-desktop-cold/receipt.json` records three distinct
application processes and all three successful pending/completed comparisons.
Its 2,039 compiled source identities match the validated workspace. The restored
`City: Last Citadel` report and enabled Save/Close controls were inspected in
`restarted/pending.png`. The advisor receipt independently matches 1,984 compiled
inputs. All 2,024 protected C# files retain their initial hashes, including the
unrelated rendering changes. Logs use `build/test-results/m5-movement-`.

The final successful runs supersede preliminary fixture/launcher failures: the
shared fixture now adds only the text reader to the operation context, and the
cold driver runs the automation launcher with `--human`, preserving resume
approval. No production authentication or checkpoint rule was relaxed.

### Native city founding and unit-action text

The existing founding, disband, airlift, terrain-work, ransom and lifecycle
consumers now bind 101 `unit-action.*` native fragments. This includes rule
rejection explanations used in admitted own-player queries and command results,
eight role names and seven work labels. The [profile](content/data-format.md#native-unit-actions-and-lifecycle-text)
records allowed parameters and unchanged numeric replies. Core mechanics,
checkpoint codecs and Save admission are unchanged. Ordinary/classic owners
retain their existing prose; selected native fragments fail explicitly when
required content is missing or invalid.

The integrated path is **native scenario settler → editable city name → required
city report → report close → desktop Save → fresh desktop owner**. The test uses
visibly distinct native prompts and notices, including literal `%STRING0`, `^`
and Unicode. It edits the suggested `Native Home` to `Native Haven`, requires
exactly one founding notice, closes the report through its actual button and
uses the actual Save button. A fresh desktop owner reads the native file and
shows the same city. Full world/process state, both random streams and private
notice history must agree. Repainting and read-only terrain-work queries may not
change those values.

Pending naming remains explicitly rejected and the desktop Save button is
checked disabled at that boundary. The report must be closed before this path
becomes saveable. This check does not add pending founding support and does not
claim a new cold-process qualification. The previously qualified nested
movement/capture cold-restart gate retains its recorded scope.

Focused regressions also cover strict catalog bounds and types; naming reply
ownership and stale/foreign queries; required-notice failure after the city is
founded and the settler consumed; keep/disband, ransom pay/refuse and airlift
warning cancellation; espionage pretext replies after an already-applied loss;
private lifecycle recipients and public announcements during concealed hotseat;
rule explanations without structured-result changes; settled owner restoration
and producer-free replay. Expected text is authored cleanroom fixture content,
not an independent original-game observation.

Reproduce the desktop checks with:

```sh
DOTNET_PROCESSOR_COUNT=4 python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/m5-unit-action-compositor-final.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts \
  build/test-results/m5-unit-action-advisors --advisor-ui-checks
```

This closes existing unit-action/lifecycle native text bindings. Complete
redistributable catalogs, other remaining text consumers and classic section
mapping still gate standalone content. Original-game interchange, wider
scenario/mechanic integration and the remaining M5 acceptance inventory stay
open. Browser and additional platforms remain deferred.

Validation: root and App Release builds pass with zero warnings/errors. Full
root/App formatting passes. All 463 focused groups and the full native suite pass
(3,426 passed, 11 existing skips, 3,437 total). The desktop advisor suite passes
1,146 checks. Coverage accounts for 3,285 shared groups across 440 families;
all 44 project boundaries pass.

The successful desktop receipt is
`build/test-results/m5-unit-action-advisors-recheck/desktop-advisors.identity.json`:
all 1,988 compiled source hashes match the workspace. The native naming prompt
and `Native Haven` restored city view were visually inspected in that directory.
The saved owner is `native-unit-action.oc2owner`. Notice comparison uses saved
items and omission counts, excluding live observation metadata that can change
when a fresh view selects its city. Full world and both RNG comparisons still
must match. This successful run supersedes preliminary harness assertions that
read the initiator's private prompt, omitted the required report close or compared
live observation metadata. No production behavior was relaxed to pass those checks.

All 2,027 protected C# files retain their initial hashes, including the unrelated
rendering changes. Logs use `build/test-results/m5-unit-action-`; the successful
GUI log is `m5-unit-action-compositor-recheck.log`. Only the GUI assertion changed
after the passing full native suite, followed by the App rebuild and desktop rerun.
Affected-file root and App formatting verification also passes after that final
GUI assertion correction.

### Native production transactions and city-turn choices

Existing C06/P06 production selection, category-change confirmation, purchase
and sale now bind selected native text. The same reader covers C06 settler
abandonment, C07 cargo menus/confirmation/reports and V07 spaceship-part choices.
The [profile](content/data-format.md#native-production-transactions-and-city-turn-choices)
defines 39 fragments. Installed names, numeric responses, Core price/stock
snapshots and required calculation order remain unchanged. Selected missing or
invalid fragments fail explicitly; ordinary/classic owners retain their prose.
Joined native cargo reports have an aggregate 65,536-character bound.

The integrated desktop path is **native city management → Production tab → Buy
→ Cancel → reopen city → Buy → confirm → Save → fresh desktop owner**. The
fixture's native quote names `Native Guard`, costs 105 gold and shows treasury
1000. Cancel preserves treasury and 10 shields. Confirmation leaves 895 gold and
40 shields, publishes one purchase effect and creates no unit prematurely. The
actual Save button writes the settled native owner; a fresh desktop owner must
retain the full world/process state, both RNG streams and notice items/omission
counts. Repainting the pending quote cannot recalculate, charge or draw RNG.

Pending purchases remain explicitly rejected and Save is checked disabled at
that point. This adds no checkpoint or cold-process qualification; the earlier
nested movement/capture cold-restart gate retains its scope. Closing a transaction
closes city management, so the second purchase uses the actual Manage selected
city control and a new explicit city preparation.

Focused regressions cover strict catalog types/bounds, captured purchase prices
after treasury changes, foreign/stale responses, category-penalty acceptance and
rejection (including the retained clearing of automation flags), sales and denied
purchases. Unoffered accept labels need not be present. City-turn cases preserve
settler cancellation, caravan/report/confirmation and supply writes, full-part
retry and spaceship counts. An oversized composed cargo report fails after its
already-created caravan and shield spending, without replaying that prefix.
Native owner snapshots and producer-free replay compare complete world/RNG state
before/after a settled purchase. These are authored cleanroom regressions, not
independent original-game observations.

Reproduce the desktop flow with the advisor suite:

```sh
DOTNET_PROCESSOR_COUNT=4 python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/m5-production-text-compositor-final.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts \
  build/test-results/m5-production-text-advisors --advisor-ui-checks
```

Complete redistributable rules/names/text catalogs, other runtime consumers and
classic resource mappings still gate standalone content. Original-game
interchange and the wider M5 acceptance inventory remain open. Browser and
additional platforms remain deferred.

Validation: root/App Release builds and full formatting pass. All 190 focused
production/cargo/ship/founding groups pass, alongside all 3,432 native tests with
11 existing skips (3,443 total). Coverage accounts for 3,291 shared groups across
441 families; all 44 project boundaries pass. All 2,041 protected C# files retain
their initial hashes, including unrelated rendering work. Logs use
`build/test-results/m5-production-text-`.
Affected-file root/App formatting verification passes. The final desktop advisor
suite passes 1,170 checks and exits successfully. Its receipt,
`build/test-results/m5-production-text-advisors/desktop-advisors.identity.json`,
records 1,992 compiled source hashes, all matching the validated workspace.
`native-production.oc2owner` is the saved owner beside that receipt. The native
purchase prompt and restored Production tab were inspected; the latter shows
`Native Guard · 40/40 shields`. Opening that restored city repeats neither the
purchase charge nor unit completion. The successful final run supersedes
preliminary harness failures involving duplicate logical-tree traversal and
reopening city management after cancellation.


## Native spaceship report to launch flow

The standalone-content audit found V07's ship selector, calculated status and
launch confirmation still used stock prose after native ship-part production had
been bound. This integration closes that existing runtime consumer with 30
selected `spaceship.*` fragments. It does not claim a complete redistributable
catalog. The reader enforces per-kind literal parameters, nonblank/bounded text,
no authored choices and an aggregate report bound. The selected native calendar
formats saved arrival years directly; equality stays in flight, strict earlier
arrival displays arrived. Raw part counts, overcapacity and Fusion variants,
population/mass scaling and one-decimal flight time retain V07's prepared values.

The integrated desktop path is **native ship selection → status → launch
confirmation → cancel; reopen → confirm → private launch presentation → Continue
→ Save → fresh desktop owner → launched status**. Native authored markers,
Unicode and literal classic-looking tokens identify the reached catalog. The
ordinary launch movie suite also remains in the same check run. Existing V07
calculations and command responses are unchanged: report text is captured once,
confirmation reads live shared success, and only the launch acknowledgement runs
the existing launch effect. Cosmetic playback cannot answer the command.

Focused regressions exercise all fragment kinds, two locale selections, annual
and signed monthly dates, all-existing-ships selection, raw counts/overcapacity,
Fusion, nonlaunchable reports without unoffered text, cancellation, other-player
and stale replies, current confirmation scratch, accepted launch without a second
eligibility check, failed-content prefixes and composed text bounds. Native owner
checks compare complete world/RNG for uninterrupted and restored-before-launch
execution, settled restoration and operation replay without producer Lua.

Pending ship reports/confirmation/launch remain unsavable. An undelivered launch
media interaction also remains rejected by the existing codec, even after the
command completes; the regression explicitly verifies this boundary before
consuming the player's updates as the desktop does. No queued information is
silently dropped. This work adds no Core checkpoint or archive version. The GUI
restoration is a fresh owner in the same process, not a new cold-restart claim;
the already-qualified movement/capture cold-restart gate retains its own scope.

Full standalone catalogs, other unbound consumers/classic mappings, original-game
interchange and remaining M5 acceptance gates stay open. Browser and additional
platforms remain deferred. All new scenarios are authored cleanroom regressions,
not independent original-game observations.


Validation: full root/App formatting and Release builds pass with zero build
warnings/errors. The 41 focused V07/P10 tests and all 3,437 native tests pass
(3,448 total, 11 existing skips). Affected-file root/App formatting verification
passes. The final desktop launch suite passes 114 checks and exits successfully,
covering both this native text flow and existing ordinary/native launch media
behavior. Its `launches.identity.json` receipt records 2,051 compiled source
hashes, all matching the workspace. All 2,047 protected C# files retain their
starting hashes, including unrelated rendering changes. Coverage accounts for
3,296 shared groups in 442 families; all 44 project boundaries pass.

Evidence is under `build/test-results/m5-spaceship-text-launches-final/`:
`native-spaceship.oc2owner`, `native-spaceship-launch.png`,
`native-spaceship-restored.png`, `launches.json` and `launches.identity.json`.
The restored report was visually inspected: it displays the native pre-year-zero
arrival label and only Close report. The launch caption and explicit missing-video
state were also inspected. Logs use `build/test-results/m5-spaceship-text-`.
The completed run supersedes the interrupted pre-pause validation and the initial
GUI assertion that incorrectly assumed an after-year-zero fixture date.

Reproduce the desktop flow:

```sh
DOTNET_PROCESSOR_COUNT=4 python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/m5-spaceship-text-compositor-final.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts \
  build/test-results/m5-spaceship-text-launches-final --launch-ui-checks
```

## Approved stock rules and city names

The user identified `codex/classic-menus-civilopedia` as an approved redistributable
source for stock rules and city-name catalogs, explicitly excluding its Civilopedia
content. This integration adopts the four rule/name/preference/compatibility JSON
files and their unchanged conversion receipt from revision
`03b586456fd42f3c55a4533deff65f190eb30753`. No branch Civilopedia, menu, other
presentation payload or legacy game implementation was imported. The existing
receipt preserves the original data provenance, conversion normalizations and
historical scope; it is not a new original-game observation or an MIT relicensing.

`ClassicRulesContent.Builtin` verifies the embedded component hashes and uses the
current native rule and city-content readers. Its immutable source bytes compose
into ordinary content archives. The branch's general data loader and stock-data
checks were reused and adapted to current APIs; gameplay still comes from this
repository's specification-derived runtime. Fresh installation copies mutable tables and
scales raw movement once. The components include all twelve rule tables and
classic slots, city lists for every starting tribe, and 24 fallback names. No
CITYPREF source was supplied; empty preferences retain the F03 defense policy.
The omitted terminal `@end` selector remains the documented source-conversion
limitation. The `BARBARIANS` naming list does not supply W06 ransom text.

The integrated desktop path is **stock package-generated Roman game → Found →
accept suggested Rome → required city report → Close → Save → fresh desktop
owner from that file**. It uses the actual command and dialog controls with an
authored native presentation fixture, without installed classic rules or names.
The test compares complete world and both random streams, the single naming-cursor
increment, notices and once-scaled movement. Redraws must not consume names or
random choices. Pending founding stays explicitly unsavable; this work adds no
Core checkpoints or archive version. Desktop restoration creates a fresh owner
in the same process; the separately qualified capture/hut cold-process gate keeps
its original scope.

Focused checks also compare uninterrupted generated founding with restored-before-
founding execution, settled owner restoration and producer-free replay. Hotseat
uses real package generation with double movement and verifies restoration does
not double it again. Mounted CLI tests reorder both rule and mapping arrays and
verify identity/slot admission, stock values, complete names and empty preferences.
Data tests validate schema, receipts, all identity/reference shapes, recorded
source samples and reversible ID normalization without accessing original files.

This closes the stock rule/name source and current-runtime admission portion of
the standalone-content gate. It does not supply a complete playable pack:
redistributable presentation catalogs, menu binding, remaining editor and
interchange gates still need work. Browser and additional platforms remain
deferred. All current gameplay checks are cleanroom regression evidence.

Validation: both Release solutions built without warnings/errors; all
125 focused F03/F05 checks and 3,440 native tests passed (3,451 total, 11 existing
skips). The five stock-data schema/receipt tests and all 24 mounted-file CLI tests
passed. Gameplay components, 27 content schemas, conformance inventory, 44 project
boundaries and 443 coverage families/3,299 shared groups passed their metadata
checks. The desktop probe's initial failure was an expected-text mismatch copied
from a different authored fixture; inspection confirmed the correct Rome prompt.
Only its text expectations were corrected, leaving runtime and foundation code
unchanged.


After that correction, both full formatting passes, the desktop Release rebuild
and affected-file root/App formatting verification passed. The complete desktop
advisor suite passed 1,189 checks, including the 19 stock founding/save/restore
checks. Its receipt contains 2,004 compiled source hashes, all matching the final
workspace. All 2,061 protected C# files retain their starting hashes. The naming,
required city report and restored Rome screens were visually inspected.

Evidence is in `build/test-results/m5-stock-data-advisors-final/`:
`stock-rules.oc2owner`, `stock-rules-name-prompt.png`, `stock-rules-founding.png`,
`stock-rules-restored.png`, `stock-rules-founding.view.json`,
`desktop-advisors.json` and `desktop-advisors.identity.json`. Validation logs use
`build/test-results/m5-stock-data-`; `compositor-ui-fixed.log` records the completed
desktop execution and supersedes the initial fixture assertion failure.

```sh
DOTNET_PROCESSOR_COUNT=4 python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/m5-stock-data-compositor-ui-fixed.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts \
  build/test-results/m5-stock-data-advisors-final --advisor-ui-checks
```

## Native desktop menu actions

The native `menus` component previously had a schema and source archive but no
main-game consumer. The prototype shell's menu adapter did not route the main
desktop game's controls. `NativeMenuContent` now admits selected-locale action
trees and literal catalog labels, validates identities and bounded structure,
and checks registered/required actions at the owning surface. No authored field
can introduce a handler, predicate or command argument.

`DesktopMenuActions` registers the existing main-game controls. The menu routes
through the same handlers, live enabled state and command admission as those
controls, preserving direction/work operands and current actors/targets.
Authored grouping/order and action identity are independent. Missing/unknown
required actions yield a visible diagnostic; invalid native content does not
fall back to an application menu. Ordinary owners use application labels.
Actual live label transitions replace initial authored text, while repaint does
not reset it. This work adds no Core checkpoint or native archive version.

The native desktop flow is **authored nested menu → Found → Rome naming choice
→ city report → menu Save → fresh owner using archived menu content**. It checks
one accepted command, disabled pending-founding Save, stale selection rejection,
no duplicate activation and unchanged names/world/RNG after settled restoration.
A second flow is **ordinary menu → rates → Adjust tax → menu Save while pending
→ fresh owner → answer retained choice → Apply**, compared to uninterrupted
completion with identical command receipt, one rate publication and full world
and both random streams. These restorations use fresh owners in the same process;
the separately qualified movement/capture cold-process gate retains its scope.

Menu opening retains the client and selected targets. Deadline close, hotseat
concealment, editor player rebind and window detach invalidate old menu controls;
a fresh seat cannot reuse the old controls even after opening its own menu.
Authentication remains the existing hotseat boundary. The preflight caught a
missing deadline menu invalidation beside the existing report close callback;
that callback now invalidates the menu as well, without changing timer semantics.

This closes native action-tree consumption for currently registered main-game
controls. Original MENU decoding/row mappings, unimplemented actions or finer
availability predicates, complete standalone presentation catalogs, and remaining
M5 editor/interchange gates stay open. The code uses in-window Avalonia menus on
the current Linux desktop; browser and additional-platform qualification remain
deferred. Fixtures and expected gameplay are authored cleanroom regressions,
not independent original-game observations or imported Civilopedia content.

The static hotseat menu accessor also keeps selected content independent of timer
suspension and pending authentication. The frontend still conceals the menu until
it has a player binding. An unavailable private view must not make native content
look like an ordinary profile and silently select application labels. A regression
checks native selection while the restored player's access remains concealed.

Validation: root/App formatting, both Release builds, and affected-file formatting
verification pass. The seven focused P05/stock checks and all 3,443 native tests
pass (3,454 total, 11 existing skips). The final desktop suite passes 1,230 checks,
including native menus, pending Save/restoration, invalid content, live labels,
detached controls and the existing hotseat deadline/authentication suite. The last
accessor correction affected only App and its GUI check; it received a fresh
Release rebuild and desktop run after formatting verification on those sources.
The final receipt records 2,010 compiled source hashes, all matching the workspace.
All 2,059 protected C# files retain their starting hashes. Coverage accounts for
3,302 shared groups in 444 families, and all 44 project boundaries pass.

Evidence is in `build/test-results/m5-menu-advisors-content-final/`:
`native-menu-orders.png`, `native-menus.oc2owner`, `native-menus-name-prompt.png`,
`native-menus-founding.png`, `native-menus-restored.png`,
`menu-pending-rates.oc2owner`, `menu-pending-restored.png`,
`desktop-advisors.json` and `desktop-advisors.identity.json`. The open Orders popup
and restored tax-choice screenshots were visually inspected. Logs use
`build/test-results/m5-menu-`; `compositor-content-final.log` records the completed
final desktop execution. Preflight evidence retains the discovered deadline
invalidation failure, rather than relabeling it as a pass.

```sh
DOTNET_PROCESSOR_COUNT=4 python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/m5-menu-compositor-content-final.log \
  dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  build/desktop/content/assets build/desktop/content/fonts \
  build/test-results/m5-menu-advisors-content-final --advisor-ui-checks
```


## Classic MENU resource integration

2026-12-11: P05's original MENU input now reaches the desktop's existing command
routes. This is the next integration gate after native menu selection; it adds no
Core checkpoint domain and does not complete M5.

`ClassicMenuText` reads GAME, KINGDOM, VIEW, ORDERS, ADVISORS, WORLD, CHEAT, EDITOR
and PEDIA through F03. The fixed 99 action IDs and 27 separators preserve row
accounting; the first row names each group. Only the first lookup supplies MENU's
filename, with selected extension/search/home resolution; subsequent lookups reuse
and may rewind that stream. A missing section retains preceding groups. Truncated
row reads reject. Labels remain literal and shortcut suffixes grant no bindings.
Fixtures are independently authored from the repository contract; no original or
reconstructed game code, stock MENU text or branch Civilopedia payload was used.

`ClassicGameplayResources` captures both MENU lookup layers, including absence.
`ClassicMenuResources` distinguishes absent files from older archives that never
captured this input. Existing resource/save/replay formats retain these entries
without version changes or restoration filesystem access. The desktop composition
binds the resource provider for single-player and hotseat owners; selected native
menu catalogs take precedence. Legacy uncaptured input gets a visible diagnostic.

Implemented classic actions map to the existing control handlers: Save/Load,
Password where offered, Retire/Quit, Tax/Throne/Revolution, Build/Join, the seven
terrain jobs, Automate/Pillage/Unload/Goto/Paradrop/Airlift/Home/Fortify/Sleep/
Disband/Wait/End Turn, Council/City/Foreign reports, Score/Spaceship and About.
Conditional availability and stale-input/privacy barriers remain those of the
existing desktop surface. Unsupported IDs have no handler and appear disabled;
application actions without a supplied classic binding remain in supplemental
groups under More. Similar report/editor names are not treated as interchangeable commands.
Full P05 availability/action coverage, mutable classic label variants, view-mode
commands, the companion MAPMENU registry and complete redistributable presentation
catalogs remain open. Browser/additional-platform deferrals are unchanged.

The actual desktop regression opens authored classic Tax (`0x201`), enters its
nested percentage choice, then uses classic Save (`0x110`). The production
`DesktopSinglePlayerPersistence` writer/codec/loader retains the choice and menu,
with source files deleted before use. A fresh owner restores the exact private
interaction, resaves through its restored menu, answers 30% and applies rates.
Its terminal receipt, one rate publication, complete world and both RNG streams
match uninterrupted execution. Unsupported and duplicate clicks have no added
effects; partial menus and legacy input diagnostics are exercised separately.
This is same-process fresh-owner validation, not another cold-process claim; the
earlier mandatory movement/capture cold-process evidence retains its own scope.

Validation: required root/App formatting, affected-file formatting verification
and Release builds passed. Seven focused P05 groups passed, as did all 59 native
resource tests. Full native regression passed 3,448 tests with 11 existing
environment/platform skips (3,459 total). The final App layout adjustment received
both formatting verifications, a fresh App build and a final actual-desktop run:
1,248 checks passed, including a visible More submenu at the tested window size.
All 2,068 source hashes in the final compiled identity receipt match the checkout;
all 2,061 protected C# files remain unchanged. Coverage/graph/conformance checks
passed: 445 families, all 3,305 shared groups and 44 managed projects. No browser
or additional-platform qualification is claimed. These are cleanroom regressions,
not independent original-game observations.

Final desktop evidence is under
`build/test-results/m5-classic-menu-advisors-layout-final/`: `desktop-advisors.json`,
`desktop-advisors.identity.json`, `classic-menu-game.png`,
`classic-menu-restored.png`, and `classic-menu-saves/menu.oc2save` plus its restored
resave. The Game popup and restored nested choice were visually inspected.
Validation/build logs use the `build/test-results/m5-classic-menu-` prefix; the
final layout validation log records the receipt/source-preservation checks.
Earlier preflight receipts retain their own scope. Unrelated working-tree changes
were preserved and excluded from this commit.


## Bundled standalone English desktop

This closes the registered native-content/standalone-startup gate using the
[shipped English pack](content/bundled-classic.md). Approved stock rules, names,
preferences and identity mapping retain their original conversion provenance.
Presentation is independently authored in this repository: 735 messages, 139
labels, 101 P08 facts, rule topics plus 20 concepts, all 102 council era/opinion
entries, desktop menus and four credits modes. No original prose catalog or
Civilopedia payload from the approved source branch is imported. Graphics/fonts
and optional media keep their existing independent pins and notices.

Leaving the classic folder empty now starts the actual F05/W02 wizard with the
embedded pack in both local modes. All registered native fragments and component
references are admitted before play. An external staging helper composes the same
bytes and notices. Menu labels follow U01 direction and U03 job identities; text
schemas now admit the existing registered camelCase parameters without relaxing
catalog/rule ID grammar.

Plain native-package single-player games now use the exact OC2DNC01 manual-save
envelope through the normal desktop Save/Load controls. It carries existing OC2OWN
state, view and captured resources, follows retained command ownership, and neither
reruns F06 nor substitutes a fresh random seed. Script-bearing states reject before
output and retain their task-aware approval path. Hotseat keeps OC2DHT authentication.
Unsupported pending operations remain rejected; no Core checkpoint branch was added.

The actual UI regression starts fresh single-player and two-player hotseat games
with no original directory (invalid nearby RULES/GAME files are deliberately
present). It uses menus to found Rome, read the owned Settlers article, open all
council categories and credits modes, set a hotseat password, then save inside
**Tax rates → Adjust tax**. The producer finishes the choice uninterrupted to
record its comparison state and exits. A fresh process loads the pending files,
checks the exact prompt/interaction/submission cursor, and completes **30% → Apply
rates**. Full world/process and both RNG states and private notices match. The
single-player next full turn also matches; hotseat End turn conceals the outgoing
player. Wrong-password restoration exposes neither the choice, Civilopedia nor
Save. Pending founding is still visibly unsavable. This supplements the previously
qualified movement/capture cold path and does not replace its evidence.

Validation artifacts use `build/test-results/m5-bundled-*`. Root, App and
Desktop.Automation Release builds passed with no warnings. Full native regression
passed 3,452 tests with 11 existing environment/platform skips (3,463 total).
The 36 Python content/schema tests and schema, coverage, project-boundary and
conformance metadata checks passed: 446 families, all 3,309 shared groups and
44 managed projects. Metadata checks do not execute gameplay.
Required full root/App formatting and affected-file formatting verification both
passed, including the final test-fixture correction.

Actual desktop checks passed: bundled startup 69, separate-process cold resume 34,
the single-player file suite, and all 1,248 advisor checks. The external generated
package regression exposed missing first-turn tutorial fragments in its older
authored fixture; those fragments now accompany its other text, and the UI fixture
attaches restored command ownership through the production view hook. After this
test-only correction, generated-package entry passed 20 checks and cold resume 17.
Fresh builds and the four generated, four bundled and 17 launch-focused native
groups passed, followed by fresh bundled startup/cold-resume runs. No production
code changed after the full native/file/advisor runs.

Final bundled evidence is in `build/test-results/m5-bundled-desktop-final/`:
`entry.json`, `resume.json`, their compiled identity receipts, per-mode
`pending.oc2save`/`expected.json` files, and pending/restored/completed screenshots.
The restored choice and owned Civilopedia page were visually inspected. All 2,075
source hashes in the final cold-resume identity match the checkout; all 2,064
protected C# files and 14 unrelated baseline files retain their captured hashes.
External-package receipts are in `m5-bundled-package-final`; file/advisor receipts
retain their separate `m5-bundled-files-final`/`m5-bundled-advisors-final` scope.
Unrelated changes are excluded from the commit.

These are authored implementation regressions, not original-game observations.
The remaining M5 scenario/editor/hook and interchange gates, wider classic menu
coverage and other unimplemented consumers stay open. Browser and additional
platform delivery remain deferred.

## Classic report and Civilopedia menu routes

The next G19/G20/G21 integration closes the known classic MENU bindings for
information views and adds the missing casualty timeline. P05 Appendix B report commands now select
City Status, Military, Attitudes, Trade, Science, Casualty History, Wonders, Top
Cities and Demographics through the real P07 preparation command. The seven
Civilopedia commands select Advances, Improvements, Wonders, Units, Governments,
Terrain and Concepts. Government and terrain identities remain distinct from
visual category order. Existing Foreign Minister, Score and Spaceship commands
retain their own owning operations.

Decoded classic IDs carry their typed report/category operand alongside the
existing base control. Dispatch still checks menu generation, authenticated client,
selected unit/city/cursor and live availability, consumes an open-menu context
once, and calls the existing handler. Native authored IDs cannot opt into these
classic routes. Category opening selects the first eligible topic in that category;
refresh retains its filter and explicit subject links preserve their target.
Casualty History reads only the admitted actor's existing U06 ring, newest first,
with stored battle date, position and opponent name/color. It does not reuse the
aggregate Military Losses comparison. Immutable row identities survive sorting;
Show location centers that captured position after checking the current report's
private owner and revision. No hidden live city names are queried. Invalid ring
metadata produces a preparation failure; an unknown unit type retains its numeric
identity without art. Formatting uses the installed date provider, with a numeric
year when no date label is available.

The cached CasualtyReport adds OC2OWN01 advisor union tag 10; existing tags and
record encodings remain unchanged. Existing world history storage is reused.
No pending-operation checkpoint branch or native content catalog is expanded.

Actual desktop regression checks every report against direct semantic preparation
from the same saved owner: report data, complete world/process and both RNG streams.
Duplicate clicks submit once; filter/sort/repaint do not repeat preparation. All
seven categories use captured authored French MENU/DESCRIBE/PEDIA resources with
the source directory removed, and refresh stays in the selected category. The
ordinary fixture includes a wrapped two-record casualty history and explicitly enables its otherwise disabled building/wonder entries
for this reference test. Production native file restoration retains the terrain
route without looking up source files. A protected hotseat owner hides the routes
before authentication; its real deadline clears the private book/menu, a retained
outgoing report control cannot act for the next player, and a fresh Military
command prepares the incoming player's report.

The actual Linux desktop advisor run passes 1,348 checks; the separate
Civilopedia run passes 238. Evidence is in
`build/test-results/m5-casualty-final/` and
`build/test-results/m5-casualty-encyclopedia-final/`, with per-run JSON and compiled
identity receipts. The casualty and Government-category screenshots were visually
inspected. All 2,079 advisor and 2,022 Civilopedia compiled source hashes match
the checkout; the 2,071 protected C# files and 14 unrelated baseline files retain
their captured hashes. The two
new shared groups cover history/date/privacy/immutability and exact native
owner/report restoration. The history fixture explicitly names its test unit;
an earlier unnamed-fixture expectation failed and is superseded by the final run.

The final native suite passes 3,454 tests with no failures and 11 existing skips
(`m5-casualty-native-final.log`); the two new focused groups also pass against
the rebuilt fixture. Full root/App formatting, intended-file formatting
verification and Release builds pass with zero warnings/errors. Coverage records
446 families and all 3,311 shared groups; the 44-project boundary check and native
content schema checks pass. No Lua interpreter machinery changed. The final logs
use the `m5-casualty-` prefix in `build/test-results/`.

This qualifies the listed classic information commands, not the remaining
option/view/editor/chat routes,
MAPMENU, original-game interchange or the full M5 presentation exit review.
Browser and additional-platform work remain deferred. These fixtures are owned
cleanroom regressions, not original-game observations.

## Desktop package authoring and archive startup

The next M5-R01 integration adds **New / load game → Edit scenario package**.
The offline draft selects an existing source manifest or captured `.oc2pack`,
explicit pinned base manifests and an optional language override. Editing the
manifest can select its gameplay bundle/behavior documents and declared script
catalog. Format is explicit; validation captures the selected inputs and displays
the resulting behavior fingerprint and each task's source hash, API, read scope,
operations and recipients. It does not compile, run or authorize scripts.

The editor has no session capability. Opening, validating or exporting it cannot
replace the active game. Draft changes cancel/discard prior results; stale close
and start controls cannot replace a newer editor. Closing clears the manifest and
candidate. Export stages the captured bytes in the destination directory and
publishes after the final cancellation check. Source edits after validation do
not silently change the export. Invalid hashes, missing declared files, omitted
parents and unavailable archive references reject. Failure leaves an existing
destination intact and removes the temporary file.

`.oc2pack` uses the existing exact-source `OC2PACK1` envelope; there is no second
resolver or checkpoint format. Archive edits remount only captured owner keys and
cannot reopen historical source paths. Startup accepts the same archive, offers
its complete languages and retains the existing profile and script-consent
choices. Declared scripts still require fresh explicit enabling. The ordinary
launcher offers a labeled recovery game when task execution is unavailable.

The actual desktop regression edits an owned source manifest to select a different
behavior requirement and a declared task catalog, validates it through the real
controls and exports the captured resources. It then changes source bytes to prove
export does not reread them. The test script deliberately errors if executed;
editor/selection tests only inspect its declaration. Another fixture pins a base
package, changes English/French selection, deletes both manifest paths, edits the
archive and re-exports it. Missing references, checksum corruption, cancelled
export, failed publication and stale validation are checked explicitly.

After deleting the entire source directory, a separate process opens the exported
package using the actual setup controls, explicitly chooses script-disabled
recovery, binds the edited behavior identity into the real game and reaches player
input. This qualifies an authoring/export/startup round trip, not execution of that
task, its native continuation or its replay. Existing task-owner qualifications
retain their separate fixtures and scope. This editor does not yet inline-edit
resource documents, export the current edited world, or rebind a running owner's
rules. Wider M5-R01, other scenario hooks/editors, original-game interchange and
presentation exit review remain open; browser and additional platforms stay
explicitly deferred.

The broader stored-package entry regression exposed missing first-turn tutorial
fragments in its earlier authored fixture. Those fragments now accompany the
fixture's scenario and gameplay text. The editor's cold-start check also advances
through the real startup notices and requires `CanAct` and `CanSave`, rather than
using owner readiness as a substitute for playable input. These are test-fixture
and assertion corrections; no gameplay/tutorial behavior changed.

The next R01 acceptance slice should start an editor-produced archive with a real
declared step task, save during its private branch, restore after fresh consent,
and compare once-only effects, selected rule identity and producer-free replay.
That work can reuse supported task/engine boundaries; this authoring integration
adds no pending-operation checkpoint support.

Validation on Linux: the actual editor passes 33 checks and its separate-process
playable startup passes 6. Existing stored-package entry/cold resume passes 22/17,
generated-package entry/cold resume 20/17, and bundled single-player/hotseat
entry/cold resume 69/34. Receipts are in
`build/test-results/m5-package-editor-final/`,
`m5-package-editor-package-final/`, `m5-package-editor-generated-final/` and
`m5-package-editor-bundled-final/`. The editor manifest and validation/grant summary
screenshots were visually inspected. Each editor/bundled receipt has 2,084 matching
compiled source hashes; each stored/generated-package receipt has 2,026. All
2,082 protected C# files and the 14 unrelated baseline files retain their captured
hashes.

The full native suite passed 3,454 tests with 11 existing skips before the last
fixture/assertion correction. After rebuilding that correction, all seven selected
native generated/package-rule groups passed. The initial focused invocation
selected no cases because theory pre-enumeration was disabled; the final recorded
run uses `-preEnumerateTheories` and executes seven tests. Native logs are
`m5-package-editor-native-full.log` and `m5-package-editor-native-focused.log`.
Full root/App formatting and Release builds passed with zero warnings/errors.
Coverage records 447 families and all 3,311 shared groups; the 44-project boundary
check and 27 native content schemas also pass. No Lua interpreter machinery
changed. These are owned implementation regressions, not original-game evidence.

Final root/App formatting verification passes for all 11 intended C# files.
The completed integration preserves the unrelated checkout changes.

## Edited package task continuation and replay

M5-R01 now joins the package editor's exact export to the optional desktop task
host. The owned fixture uses the same actual editor controls to select the altered
behavior document and a versioned step task, validate its resources and export
`Authored.oc2pack`. The source directory is deleted before any game starts. Its
script-disabled reference run establishes the initial treasury; the enabled run
requires explicit consent and applies exactly one seven-gold prefix. It then asks
**Edited package branch**, with **Go** and **Stay** options. This evidence chooses
Go, whose remaining effect is one thirteen-gold credit.

The Linux driver uses real X11 input against the production Avalonia desktop,
including script approval, Pause, Save, New/load, cancel approval, Return and the
private reply controls. Export preparation is the existing MapProbe actual-control
fixture; the task host is a separate production process. Cancelling saved-script
approval leaves the original owner, question, pause state and prior effects
unchanged. A response can be accepted while the producer remains paused; that
accepted boundary is separately saved before its remaining reward executes.

The driver terminates the desktop, hides the exported archive and starts fresh
processes from both the pending and accepted files. Each load requires fresh
script approval. The pending question's full interaction identity/specification,
selected behavior and prior credit survive; the accepted response is not asked
again. Both complete with the same single reward as uninterrupted execution.
Comparisons retain every world/process, gameplay RNG, presentation RNG, source
archive, authority/command, owner metadata, task and desktop-view component. Only
the documented sampled monotonic command clock is normalized; the fixture has no
deadlines. Completed files match the uninterrupted retained state under that same
comparison. Recordings from uninterrupted, pending and accepted owners each replay
through the production replay command to the exact completed world/process image,
with the source package and manifests absent and without running producer tasks.

The test driver binds the invoked binaries, pinned graphics/fonts, reporting
scripts and live compiled identities. A stale resource-envelope assertion was
updated to recognize the already implemented OC2GRC07 launch-resource closure.
The managed identity verifier now mirrors the build's entire gameplay JSON glob,
including the approved stock rules/names and provenance. Formats additionally
hashes its bundled English catalogs and provenance into its compiled identity.
A regression verifies that changing a catalog changes the expected identity;
none of these changes relaxes admission to stale or missing inputs.

The required shared Lua maintenance run exposed reflection-based `JsonArray.Add`
overloads in earlier owned fixtures. Explicit `JsonNode` insertions preserve their
content while allowing the normal trimmed test host to publish. The correction
is confined to shared test fixtures; it does not change gameplay or add browser
product work. No Core checkpoint branch, command ownership rule, task interpreter,
script grant or native save schema changes in this integration.

This closes the missing editor-produced single-player step-task round trip.
Hotseat package-editor qualification, live-world export and the remaining M5
scenario/editor/presentation exit review retain their scope. Arbitrary coroutine
stacks and unsupported pending operations remain explicitly unsavable. Browser
and additional platforms remain deferred; shared Lua WebAssembly execution is
maintenance evidence only.

The owned scenario fixture uses sparse presentation catalogs; its restored dialog
screenshot retains the existing missing-menu diagnostic. This run qualifies the
named task/save/replay path, not complete native menu or catalog presentation.
Those consumers retain their separately recorded bundled-content evidence.

The final real-desktop run passes all 18 continuation/replay checks after the
33 editor checks. Its evidence is in `build/test-results/m5-edited-task-final/`:
`result.json`, pending/accepted/restored/completed `.oc2save` files, three checked
`.replay` outputs and their world images, plus pending/restored screenshots.
The restored private question was visually inspected. All four live desktop
identities validate against 1,458 current compiled inputs; the receipt also binds
400 invoked artifacts, 20 graphics/font inputs and 79 reporting sources. No
original-game executable or reconstruction implementation was consulted.

Final regression validation passes 3,454 native tests with 11 existing skips.
All 82 shared Lua groups pass on native and WebAssembly, with identical production
stack/effect outcomes; the current receipts bind 1,849/1,851 compiled inputs.
The six Lua evidence-rejection tests and nine managed-identity tests pass. Normal
trimmed WebAssembly publication succeeds after the typed-node fixture corrections.
Native, browser and desktop logs use the `m5-edited-task-` prefix under
`build/test-results/`. The initial orchestration inherited no Node module path;
its browser launch failure is superseded by `m5-edited-task-lua-browser-corrected.log`
and the validated native/browser JSON comparison.

WebAssembly maintenance used the repository's Node 24.19.0 and Playwright 1.58.2
pins with Chromium 145.0.7632.6. This Ubuntu 26.04 host required
`PLAYWRIGHT_HOST_PLATFORM_OVERRIDE=ubuntu24.04-x64` to select the pinned Linux
browser payload. Tools and browsers are isolated under `build/browser-tools` and
`build/browser`; `NODE_PATH` and `PLAYWRIGHT_BROWSERS_PATH` were supplied explicitly.
This is a test environment record, not an added browser/platform product claim.

Root, App and Desktop.Automation formatting and affected-file formatting
verification pass. Release builds of the root, App, Desktop.Automation and
Automation solutions pass without warnings or errors. All 2,074 protected C#
files remain unchanged, preserving the unrelated checkout work.

## Automatic desktop gameplay music

The active desktop game now starts the pinned stock music playlist. Its toolbar
provides **Mute music** and **Next track**, with playback status and truthful
unavailable/skipped outcomes. Generated games, classic loads and native restores
attach the same per-owner controller in single-player and hotseat. F03's live
Music option gates playback. The local mute and stock position are cosmetic,
per-owner controls; they are not game commands or checkpoint fields.

Explicit native scenario track requests replace the stock selection. An unavailable
requested track reports its identity and stops; refresh does not substitute another
track or repeatedly retry a failed decoder/device. After successful completion the
stock playlist continues in catalog order without consuming either game RNG.
Replacements cancel and await the prior output before opening the next, and late
completion cannot overwrite a newer selection. Candidate owners remain silent
until their authorized game view is displayed, so cancelled setup cannot seize
the current owner's music.

Leaving the game, private hotseat concealment and owner disposal cancel playback.
Active council/herald/ending/launch/wonder movies and the media library take
priority. Ordinary private text choices may retain scenario music; skipping a
foreground movie resumes music without answering the gameplay question. Cold
restoration gates music behind the normal hotseat password; it neither reconstructs
a prior audio offset nor reexecutes scenario effects. Classic CD hardware remains
unsupported. Browser/additional-platform delivery remains deferred.

`DesktopMusicChecks` exercises controlled output completion, delayed cancellation,
late callbacks, absent explicit tracks, synchronous silent output and decoder
failure. Actual game controls compare complete world/process state, both RNG
streams and submission cursor before and after cosmetic changes. View detach and
return, F03 option changes, foreground diplomacy, wrong/correct hotseat passwords
and disposal exercise the production UI lifecycle. Pinned stock tracks 2 and 12
also decode through the production Ogg path. These checks use controlled/silent
audio; they do not establish physical speaker output or A/V alignment. No Core
checkpoint, save schema, Lua task machinery or gameplay operation changes.

Final validation passes all 32 music checks, 19 media UI checks, 69 bundled
startup checks, 34 separate-process bundled resume checks and 1,348 advisor
checks. The final music controls screenshot was visually inspected. Current
probe identities verify 2,096 compiled inputs. Root, App and Desktop.Automation
Release builds and formatting/verification pass without warnings or errors;
coverage and graph checks account for 448 families, 3,311 groups and 44 projects.
All 14 unrelated tracked changes and 2,075 protected C# files remain unchanged.
Evidence uses the `m5-music-` prefix under `build/test-results/`.

The existing editor-produced task path was also rerun through actual production
desktop controls after this shared-view change: 33 editor checks and all 18
waiting/accepted cold-restore, approval-isolation and producer-free replay checks
pass. `m5-music-edited-package/result.json` binds the four live desktop identities,
invoked artifacts, selected graphics/fonts and reporting sources. This preserves
the earlier completed integration and does not expand checkpoint admission.
M5's remaining editor, event integration, original-game interchange and broader
qualitative presentation gates remain open.

## Original map-editor interchange

The ordinary desktop **Edit world → Scenario parameters → Save map** fixture now
has an independent original-program observation. Its 80×50 round map (2,000
stored tiles), pattern seed 91 and all 21 absent starting positions opened and
displayed in the supplied MGE `Civ2Map.exe`. **Save Map As** produced an exact
12,098-byte copy. Reloading that original output and saving it under a second
name again preserved every byte. The map display and both original **Map Saved**
confirmations were inspected. This qualifies that concrete export's original
readability and round trip; it does not claim new original terrain-generation
evidence or a cleanroom import of a newly edited original map.

`tools/dotnet/run_original_map_interchange.py` makes the observation repeatable on
an isolated X11 display. It reuses this repository's generic XTest input helper;
its only game-specific automation is the observed English map-editor dialogs and
shortcuts. F06 section 4 supplies the map layout used for receipt summaries.
The driver does not read executable code/private memory, inject hooks or patch
the original. Original runtime/text/graphics files are copied only to a new
external workspace; personal saves, preferences and UIA files are excluded.
The source installation hashes remain unchanged. Only metadata is committed in
[the observation receipt](validation/m5-original-map-2026-12-11.json).

Observation provenance, 2026-12-11 UTC:

- Supplied installation: `/home/peter/project/civ2/Civ2`. Original map-editor
  SHA-256 `32b0b137177515e6fd7cb3a3281c52de8acd6097d73641088f4c9b26db43d31b`.
  The receipt identifies every selected runtime/data file. Executable vendor
  patch authenticity was not independently established; the claim is bounded
  to this supplied binary, not every MGE installation.
- Wine 11.0, official `wine-stable_11.0.0.0~resolute-1_amd64.deb`, SHA-256
  `3ea2463584eb0891f3e1230c3d1d71d09c9f3a03f696d46d98d79bce17808194`.
  The WineHQ signed InRelease and Packages hashes were verified with signing key
  `D43F640145369C51D786DDEA76F1A20FF987672F`. It was extracted outside the repository;
  no system package installation was needed. The driver records its Wine launcher
  hash and version separately from this package provenance.
- Fresh current desktop probe: `build/test-results/m5-original-export-inputs/`.
  `desktop-editor.json` passes 1,892 checks; all 2,129 compiled input hashes in
  `desktop-editor.identity.json` match the checkout. The source is
  `map-export-True.MP`, exported through the real control and picker continuation
  to the native filesystem adapter. The fixture supplies its picker result;
  it does not qualify the operating system's native picker.
- Input and both original outputs: SHA-256
  `a5c4f7356e5584eab93903b10258be810a698ed1a542bca1e64b5e84c8ee2b48`.
  Original runtime, prefix, output maps and 12 screenshots remain outside the
  repository at `/tmp/openciv2-m5-original-verified/`. The checked-in report's
  SHA-256 is `521e8d546bcdc454f1df8e184ea9487522721e3fc9c8c4917dfa22e52767607f`.

The initial automated attempt wrote the exact map but stopped at the original
**Map Saved** dialog before reload. The final driver explicitly acknowledges that
dialog and the full repeat passes. The earlier manual observation is corroborating
evidence, not counted as another map domain. No C# or production behavior changed.

Flat maps, nonempty/custom starts, additional dimensions and terrain/feature
domains, original scenario/save loading, scenario assets and original edited-map
imports still need their own independent evidence. Full M5 editor/event/hotseat
and qualitative presentation acceptance remains open. Browser and additional
product platforms retain their existing deferrals; Wine here is an external
comparison tool, not a new supported product platform.

## Original scenario and returned-save interchange

One actual desktop scenario export now completes this observed path:

1. **Edit world → Scenario parameters → Export scenario** produces the current
   editor fixture's `export-True.SCN`.
2. The supplied original MGE executable opens it through **Begin Scenario**,
   displays the briefing and civilization choices, enters play as civilization 4
   and writes `returned.sav` through **Save Game**.
3. A fresh production cleanroom desktop loads that original save through its
   setup controls and saves `OUTPUT.initial.SAV`. The nine existing load-driver
   checks also pass, including candidate failures/cancellation, the separately
   authored event, reload and a continued human/AI round.
4. The original game opens the unchanged `.initial.SAV` through **Load Game**,
   displays the same ruler/date/difficulty, reaches its map and writes `final.sav`.

This is independent original-program file-interchange evidence joined to actual
desktop controls, with [metadata and field differences retained](validation/m5-original-scenario-2026-12-11.json).
Original interaction was driven with keyboard/pointer input on an isolated X11
display, following inspected dialogs. The generic helper is this repository's
`run_application_native.X11`; no reconstruction code, game-memory access,
executable patching or UIA injection was used. The original files, Wine prefix,
UI screenshots, detailed CLI inspections and command transcript remain external
at `/tmp/openciv2-m5-scenario/`. All 55 selected installation files retain their
source hashes. Personal saves/preferences were excluded from the runtime copy.
The executable SHA-256 is
`edd3cead9eb76eeb49cb29a23029e7717807b626a1c88addf4c3432a21120c5c`;
Wine package provenance is the same verified Wine 11.0 package as the preceding
map observation. Vendor patch authenticity was not independently verified.

The source is the existing synthetic `WithGovernmentOwner` regression world,
with an 80×50 round map, two city records, five unit slots, turn 12, scenario
government lock and technology paradigm 10. The original uses its stock rules
and resources; this is not a claim that the fixture's custom rules were exported.
The briefing showed 3450 B.C. to A.D. 2000 and 10/10 research cost. The selected
choices were **tribes 3**, **Prince**, **Male**, **Leader**, then **Alphabet**.
The initial original city processing raised gold 123 → 124, research progress
0 → 1, food 0 → 1 and shields 0 → 2, with other derived city/civilization changes
listed in the receipt. It did not alter map header, all 2,000 tile records,
remembered/coarse/region records, five unit records or scenario parameters.
Whole-save byte identity at scenario entry would therefore be the wrong check.

The cleanroom desktop displayed turn 12 / 3450 B.C., 124 gold, Fundamentalism,
Alphabet progress 1/10 and tax/science/luxury 4/6/0. Its first save and the final
original save both decode and pass available stored-file validation. Comparing
the original `returned.sav` to original `final.sav` finds only ten decoded field
changes: three unit tokens, two city tokens, four leader-title text indices and
one `track_moves` view preference. All other decoded fields agree, including
treasury, research, economy, city identity/ownership/location and scenario data.
This does not compare independent simulation/RNG continuations: classic files
carry no mandatory cleanroom RNG metadata and the original random state was
neither controlled nor captured.

All four files are 43,535 bytes. Their SHA-256 identities are:

| File | SHA-256 |
| --- | --- |
| Desktop scenario export | `346bd1778130bfeecc00fe2ede6eb737ade8475a1b76ec33e80ea9367f980ce3` |
| Original save | `d0388facb111a798b0d04eede9ce533693ba0f703f413e8008cd031a11846553` |
| Cleanroom desktop save | `cc93d2bb83a6759bc174681e770a3c912fce191be146dcf929e0f332195718b4` |
| Original reopened save | `1aaa3681632494bdd18fd4ccbaab19e2ec6f8a05a8263390e1f12f6e1b9b485c` |

`run_load_desktop.py` now retains its first saved output, screenshot and hash,
separately from its later authored scenario/event output. The final run is
`build/test-results/m5-original-scenario-return.json`, SHA-256
`1e3c17781733cf3355d0094173183c82ac2436acf0f4f7302d2aacdb89140551`.
All nine checks pass and all 1,416 compiled inputs, invoked artifacts, selected
content and reporting-source hashes match. The preceding unchanged driver also
passed its nine checks in `m5-original-scenario-load.json`; these are repeated
runs of the same domain, not eighteen independent acceptance cases. The source
export retains the preceding editor probe's 1,892 checks / 2,129 input identities.
The first desktop screenshot and original briefing/map/save screenshots were
inspected. No C# or production behavior changed.

Limitations remain explicit: the synthetic fixture has blank city names and
its own test-rule history; matching custom rules, original event execution,
scenario asset/media interchange and other scenario forms need their own
observations. The desktop driver used the basic map presentation without pinned
graphics, so it does not qualify visual feel. The later authored event/candidate
checks are cleanroom regressions, not original event evidence. Broader M5
editor/event/hotseat and qualitative acceptance remains open; browser and
additional product-platform deferrals are unchanged.

## Original event execution and consumption interchange

The actual desktop event and scenario editors now supply a focused independent
original-program fixture. `DesktopEventInterchangeChecks` opens the trusted
editor, authors an every-turn trigger, the text
“OpenCiv2 interchange: one-time 23 gold grant.”, a 23-gold grant to human
civilization 1 and JustOnce. **Finish** writes `EVENTS.TXT`; the actual scenario
export control writes the matching turn-12 `INTEROP.SCN` without executing the
event or serializing its event list. Both files are used unchanged in the
original observation. This fixture avoids the existing all-actions editor
fixture's unrelated destruction, movement and media effects.

The supplied MGE executable accepted those exports through **Begin Scenario**.
Choosing tribes 0 / Prince / Male / Leader reached the authored message and
changed treasury from 0 to 23. Its `consumed.sav` contains exactly one event:
trigger 4 (Turn), turn −1, receiver 1, amount 23 and action word `0x2049`
(Text, ChangeMoney, JustOnce and Consumed). The original save retains the exact
authored text and receiver name `tribes 0`.

A fresh production desktop then loaded that original save through its setup
controls, displayed 23 gold, and saved it through **Save game**. Its first output
retains the same logical event, strings, treasury and turn. The original game
reopened that exact output. Skipping the settler with Space advanced to turn 13
/ 3400 B.C.; the grant message did not recur and gold remained 23. The resulting
original `nextturn.sav` still contains one consumed event with the same action
word, recipient, reward and text. This tests real parser/executor/file/desktop
joins and persistence across a repeated matching turn, not just codec symmetry.

The [metadata receipt](validation/m5-original-event-2026-12-11.json) records the
input/output hashes, logical event fields, observed UI sequence and limitations.
Original runtime, command transcript, detailed inspections and screenshots remain
outside the repository at `/tmp/openciv2-m5-event-original/`. All 55 selected
original installation files remain unchanged. This uses the same supplied
executable and verified Wine 11.0 package as the preceding scenario observation;
the receipt links that runtime provenance. No game-code inspection, executable
patching, private-memory access or UIA injection was used.

| Artifact | SHA-256 |
| --- | --- |
| Desktop `INTEROP.SCN` | `a82cdc848ccc55430dd9e4e6ab5a756097bb650d25b0d60a7e328245be10c18e` |
| Desktop `EVENTS.TXT` | `0167d41ea0b6ae7d84bc846e52200971f0b85aacaeb17ad4fe13c0b9d4c842c1` |
| Original consumed save | `a6854cefc2831ede7fe4239215f31f613406f79cfefcc53d43eee7c544723949` |
| Cleanroom desktop save | `73820a4cbe6da3e78a0b3496d317acae0561a0d4c6e943679d2fdad14e54c810` |
| Original next-turn save | `0453019cc3520a079404b7642f1911b086c86fca179be56c79d969fc65608927` |

`build/test-results/m5-event-interchange-editor/desktop-editor.json` passes all
1,893 checks; all 2,130 compiled input hashes match. The new fixture checks
accepted recipient/reward, unconsumed state, real output and scenario/event-file
separation. `m5-original-event-load.json` passes eight actual desktop load/save,
candidate failure/cancellation, authored event/reload and continued-play checks;
all 1,416 compiled inputs and the invoked artifacts/content/reporting inputs
match. Its later authored scenario/event checks remain cleanroom regressions;
only its first saved output participates in this mixed-engine event observation.
Original grant/play/reload/next-turn images and the editor/desktop screenshots
were inspected. Root and App formatters, affected-file formatting verification
and the App Release build pass; the build has zero warnings/errors. Graph and
coverage checks retain 44 projects, 448 families and 3,311 shared groups. All
14 unrelated tracked changes and 2,096 protected C# files remain unchanged.

This closes the observed Turn/Text/ChangeMoney/JustOnce path only. Other trigger
and action families, interrupted execution before Consumed, matching custom
rules, scenario assets/media and broader editor/event/hotseat acceptance remain
open. The world has synthetic test-rule history and the original uses its stock
rules; independent simulation and RNG parity are not claimed. The desktop load
driver uses basic map presentation without pinned graphics, so this does not
qualify visual feel. Production code and pending-save admission did not change.
M5 remains active with the existing browser/additional-platform deferrals.

## Classic Editor menu routes

The next integrated G19/G14 slice connects classic EDITOR IDs 802–809 to the
existing technology rules, city graphics, cosmic effects, improvement rules,
terrain rules, tribe rules, unit rules and event panels. P05 Appendix B supplies
command identity; labels and shortcut suffixes do not choose behavior. Admission
requires the actual optional capability, current editing/scenario mode, unequal
home/scenario directory strings and an available host editor. Menu dispatch
rechecks these conditions alongside its existing client, target and generation
checks. A visible editor, content hold or pending player response cannot be
replaced. Opening selects the appropriate panel without implicitly beginning a
content session, changing the world or consuming randomness. The general editor
remains in More for scenario preparation and other world operations.

`DesktopClassicEditorMenuChecks` prepares a real scenario through the general
editor controls, checks all eight classic destinations and captured labels,
rejects duplicate/stale clicks and missing capabilities, then opens Events from
the menu, begins a real content session, authors a Turn 77 trigger and exports
EVENTS.TXT into the selected scenario directory. Finishing releases the hold.
A later pending tax choice prevents another editor from opening and remains
unanswered. Navigation compares complete encoded world state and both random
streams. This closes these menu entry routes; the panels' prior Begin/Finish,
file, asset, replay and save contracts remain their existing owners' work.

Validation: the App Release build passes with zero warnings/errors; root and App
formatters and affected-file verification pass. The full graphical editor probe
passes 1,949 checks (56 in the new menu flow), and the advisor/menu probe passes
1,348 checks, including existing report/category routing, private hotseat
behavior, nested Save and restored desktop menus. Reports, build identities,
exports and screenshots are under `build/test-results/m5-editor-menu-editor/`
and `build/test-results/m5-editor-menu-advisor/`; build/formatter/compositor logs
use the `build/test-results/m5-editor-menu-` prefix. All 2,131 editor and 2,098
advisor compiled source hashes match the checked-out inputs. These are authored Avalonia
integration regressions on Linux, not new cold-process or original-game evidence.
The event-export screenshot was inspected; it does not qualify overall visual
feel. Graph/coverage checks retain 44 projects, 448 families and 3,311 shared
groups. The 14 unrelated tracked changes and 2,093 protected C# inputs are
preserved.

Classic scenario toggle (801), Cheat actions, other unmapped commands, remaining
editor/event/hotseat acceptance and full qualitative desktop review remain open.
No Core checkpoint coverage, native archive format or script grants changed.
M5 remains active with browser/additional-platform deferrals.

## Original pixel-editor color contract

An independent original-executable observation resolves the previously recorded
S04 pixel-OK color question. For the classic indexed editor, encoded pair
`0x109` → `0x107` means logical palette9→7. The file adapter's palette origin10
makes these file indices255→253; file index9 means logical19 and remains intact.
This conversion applies to the accepted sprite; later sheet composition can
draw backdrop color9 again. P03 now states this specific decoded pair, and S04
references it. This is not a
general rule for arbitrary encoded colors, fills or RGB surfaces.

`tools/dotnet/run_original_pixel_observation.py` runs the original English MGE
unit editor on the existing authored INTEROP.SCN fixture. It creates a fresh
external runtime copy and Wine prefix, selects the scenario, enables editing,
and saves one unedited icon as a baseline. The experiment clears the working
unit sprite, samples the unit backdrop's logical9 with the original eyedropper,
paints that over a logical7 backdrop position, and paints four ordinary control
colors. It first cancels, then repeats the same draft and accepts. This uses
only real UI input and ordinary image files; no game memory, executable patches
or reconstruction code are involved. The generic X11 helper supplies pointer
motion/buttons without forcing focus onto transient native menus.

The final fresh-workspace run passes. Cancel leaves the baseline BMP byte-for-byte
unchanged. On OK, source pixel(32,6) becomes file253/logical7, while controls at
(36,6),(40,6),(44,6),(48,6) remain file0,191,7,9 / logical10,201,17,19.
The complete 64×48 accepted sprite equals the original unit backdrop except for
those four control pixels. The palette and every pixel outside that sprite,
including shield-marker rows, remain unchanged. Both BMPs are 308,278 bytes;
baseline SHA-256 is `b386b0f50875758d8ddc10ff3c3ba4dd7cc7013d4381663a97819b2f58335875`
and accepted SHA-256 is `11d2bb39efe6d9df80b0e179530b8270b403582052f75854458e15dfec5038d6`.
The original editor/menu, identical painted drafts and accepted-unit screenshots
were inspected. The supplied original executable, Wine and all 55 unchanged
original input files are identified by the
[metadata receipt](validation/m5-original-pixel-2026-12-11.json).
Original runtime, images and full interaction records remain in
`/tmp/openciv2-m5-pixel-verified/`; no original asset payload enters the repository.

The reusable driver passes Python compilation and rejects existing workspaces,
repository workspaces and workspaces beneath the source installation. Its final
source hash matches the successful observation, as do all receipt file/helper/
screenshot hashes. Graph and coverage checks retain 44 projects, 448 families
and 3,311 shared groups. All 14 unrelated tracked changes remain unchanged.
Earlier exploratory UI work,
including a terminated interactive process and a corrected one-row coordinate
error, is not substituted for the final fresh-workspace result. The supplied
executable's pristine vendor patch authenticity has not been independently
established; the receipt bounds the evidence to that executable. No other pixel
tool, marker change or editor family is claimed as independently qualified.

This removes the color-decoding blocker, but does not expose cleanroom pixel
acceptance yet. The next implementation must join the existing draft, validated
host asset authority, accepted sprite/marker publication, failure-preserving sheet
output, save/replay resources and actual desktop controls. Connected Hills/
Mountains mapping and broader M5 acceptance remain open. No C# production code,
checkpoint support, script grants or platform scope changed in this slice.


## Desktop pixel acceptance

The accepted-pixel path now joins S04's owned draft to the trusted host, current
editor selection, accepted graphics archive, classic sheet writer, native saves
and replay. The supported desktop flow is **Unit editor → Images → Edit selected
pixels → paint or import one cell → Apply pixels and write sheet → Cancel the
outer rule draft → native Save → restore accepted graphics**. The same host
validates admitted advance, improvement, terrain and city targets; the actual
non-unit integration check edits the staged technology ICONS cell.

Apply validates the parent session/revision, complete source identity, fixed
sprite extent, reserved palette entries and defined marker backing. It converts
logical9 to7, publishes the selected sprite/palette and UNITS marker, then attempts
classic sheet output. Failure retains accepted graphics and reports that only
file output failed. A duplicate or stale Apply cannot republish. Opening, painting,
single import and Cancel leave live resources untouched until acceptance. Accepted
images survive outer rule Cancel. Required backdrops and palettes are captured
with accepted resources, so later source deletion does not prevent reopening.

The desktop child provides pointer painting, palette selection, line/dot tools,
brushes, eyedropper, unit marker, numeric color/pixel controls, undo, clear,
replace/swap and staged single-image import. It cancels late chooser callbacks on
close/reopen and excludes competing bulk import/export while open. Color choices
are shared within the content owner. Native graphics archives retain exact
pixels, keys, dimensions, palettes, all markers and backdrops; drafts are not
checkpointed. Replay v36 records final owned input and file outcomes, bounds
retained frame cost and all three sheet fallback reads, audits first-read initialization against prior accepted
resources, and replays without reading or writing recorded paths.

Validation: the final graphical editor suite passes all **2,179 checks**, including
**230 new pixel-flow checks**, across ordinary/native owners and empty/initialized
archives. It covers routed canvas/palette pointer input, line continuity over the
palette, marker placement, undo, single import, stale/cancelled/late input, actual
BMP output, failed output after source deletion, exact fresh-owner restoration,
source-free replay and rejection of injected unrelated graphics. The final report
is `build/test-results/m5-pixel-editor/desktop-editor.json`; its companion identity
matches all **2,139 source hashes** in the checkout. The captured 720×700 pixel
window was inspected; this is not a full visual-feel qualification.

The final S04 run passes **198 tests**, including the four pixel host groups and
the three-path output-failure replay. Its log/XML are
`build/test-results/m5-pixel-s04.{log,xml}`. The preceding full native run passed
3,457 tests with 11 environment-specific skips; subsequent changes were covered
by the final S04 and desktop runs. Root/desktop formatting, affected formatting
verification, Release build (zero warnings/errors), graph (44 projects) and
coverage (449 families, 3,315 shared groups) pass. All 14 unrelated tracked files
and other baseline C# inputs are preserved. These authored checks do not extend
the independent original-executable observation above.

Remaining limitations: marker rows >=64 are explicitly unavailable, unresolved
connected Hills/Mountains choices remain rejected, and desktop bulk-under-pixel
refresh and wider target-choice controls remain open. This is a fresh-owner
same-process restoration check, not a new cold-process claim. Independent
original-game loading of sheets exported by this cleanroom path, broader editor
qualification, the separate v32 sheet-export fallback-read audit, classic
scenario/Cheat routes and the other M5 gates remain open.
No Core checkpoint coverage, script authority, hotseat authentication or platform
scope changes. Browser and additional-platform deferrals remain in place.

## Nested pixel import and export fallbacks

The desktop pixel picker's **Import all images → Replace group now** now uses
the existing unit/generic bulk-import authority and refreshes the same outer
pixel draft. It updates working pixels and undo from the current live target,
not the selected source cell. The original working extent, transparency key and
both marker values survive the refresh. Bulk publication does not write a sheet,
and survives pixel Cancel and outer rule Cancel. A later pixel Apply can retain
an 80×50 working extent even after the bulk import replaced its live source with
a 64×48 cell. The trusted host accepts bounded owned draft extents/keys while
retaining exact current parent/revision/source checks, palette admission and
resource limits. It no longer incorrectly requires equality with the newly
imported live sprite's dimensions/key.

The picker requires separate bulk confirmation, disables competing single-cell
acceptance, rejects stale confirmation, ignores duplicate/abandoned confirmation
and retains late-chooser cancellation. Cursor bulk import stays disabled. Pixel
Apply also displays its concrete sheet destination. `AcceptedSprite` is an owned
raw target supplied by the preview adapter; it prevents a backdrop-composed
preview from replacing the proper undo input. If a post-publication refresh is
unavailable, accepted images remain and the child closes with a reopen notice.

Standalone sheet export can read EDITORPT followed by scenario BMP, scenario GIF
and home GIF. Its previous two-read replay bound invalidated recording when the
later fallback paths were needed. Version37 now admits the complete bounded
four-read trace; shorter traces retain their existing encoding. A fifth read and
an extended trace relabeled as version36 are rejected. Missing-sheet replay
reports the same output failure without reopening paths or losing accepted
images. Pixel acceptance's separate three-read output contract is unchanged.

The desktop evidence includes ordinary/native unit flows with empty/initialized
archives, preserved large working extents, nested-import decline/accept/Cancel,
source-cell/target distinction, marker preservation, no bulk file write and mixed
bulk/pixel/export replay after source deletion. Generic controls cover technology,
building, explosion, terrain/resource, miscellaneous terrain, connected overlay
and coast groups. Native regressions cover an old key253 and 80×50 extent over a
new key7/64×48 live target, and three/four-read export traces with legacy-version
and excessive-read rejection. These are authored regression checks, not a new
original-game observation or cold-process claim.

Wider target-choice controls, unsupported marker rows, connected-terrain contract
questions, independent original-game loading of cleanroom-exported sheets, visual
qualification and the other M5 gates remain open. This slice does not expand Core
checkpoint support, script grants, hotseat authentication or platform scope.

Validation: the full native suite passes **3,460 tests**, with 11 environment-specific
skips and no failures (`build/test-results/m5-pixel-workflow-native.log`). The final
actual desktop run passes **2,347 checks**, including 370 pixel checks, and all
2,139 source hashes in `build/test-results/m5-pixel-workflow/desktop-editor.identity.json`
match the current source. Its report is `desktop-editor.json` in the same directory;
`pixels-True-True/bulk-confirmation.png` records the reachable confirmation in the
720×700 viewport. Root and desktop formatting and verification pass, as do Release
builds with zero warnings/errors, the 44-project graph and coverage inventory
(449 families, 3,317 shared groups). All 14 unrelated tracked files are unchanged
from the work-start baseline. Browser and additional-platform work remain deferred.

## Desktop asset target selection

The image editor now separates **Image group**, **Image to edit** and **Preview
source image**. S04 §9 choices reach the existing trusted host rather than always
opening the group's first target. The desktop exposes all 48 city style/size/wall
combinations, four city miscellaneous images, 16 normal/dark flags, eight explosion
frames, the map cursor, 24 terrain details, 20 rivers/mouths and 32 coast quarters.
The Forest base row offers its base texture and 16 connected variants; resource
rows keep their own texture. Host admission still excludes the unresolved
Hills/Mountains banks. Technology and improvement targets continue to follow
their staged rule row. Marker rows outside the established backing stay rejected.

Changing a target cancels abandoned draft/chooser work. Open pixel drafts, file
choosers and output confirmations lock target/group selection; accepted edits keep
the selected target. City selection also preserves its current row for subsequent
miscellaneous-image operations. Cursor bulk controls are disabled and reject forced
button events; single-image import and pixel Apply use the existing ICONS writer.
No Core state, replay wire format, resource authority or checkpoint domain changes.

`DesktopAssetTargetChecks` runs against ordinary and native scenario owners in actual
Avalonia windows. It browses every offered target and paints twelve representative
selections per owner: the final walled city, occupied airbase, final dark flag,
final explosion frame, cursor, final Forest overlay, final railroad, final river
mouth, final coast quarter, Hills/Mountains base textures and a Forest resource.
Each accepted pixel must reach its exact live target and BMP rectangle while other
live sprites in the group remain unchanged. Parent closure retains accepted images
and releases saving. The native recorder must contain exactly twelve accepted
pixel commands and successful sheet outputs. Source directories are then removed;
replay, fresh-owner restoration and resave must retain the exact graphics archive
without recreating output paths. These are authored same-process regression checks,
not an independent original-game import or a new cold-process qualification.

Original-game loading of cleanroom-exported sheets, the unresolved connected-terrain
contract, visual/play qualification and the remaining M5 acceptance gates remain
open. Browser and additional-platform work stay deferred.

Validation: the final desktop run passes **3,725 checks**, including 1,378 target
checks. `build/test-results/m5-asset-target/desktop-editor.json` records the result;
all 2,141 source hashes in the adjacent `desktop-editor.identity.json` match the
final source. `asset-targets-False/dark-flag-target.png` and `dark-flag.png` in that
directory show the named target and reachable Apply controls at 720×700. Root and
desktop formatting, affected-file formatting verification and the Release desktop
build pass (zero warnings/errors). Graph and coverage checks pass for 44 projects,
449 families and 3,317 shared groups. The 14 unrelated tracked files remain unchanged.
This slice changes desktop controls only; it adds no new native gameplay-suite or
browser qualification claim.

## Original asset interchange and capture key

`run_original_asset_interchange.py` loads actual desktop-exported UNITS, CITIES,
ICONS, TERRAIN1 and TERRAIN2 BMPs alongside the authored INTEROP.SCN in a fresh
external original MGE runtime. It opens the original unit, city, improvement,
terrain and river editors and writes each family through pixel OK. The desktop
fixtures now retain their exported files separately before deleting source
directories for the existing restoration/replay checks. Their distinct palette
colors are authored test data; no original assets enter the repository.

Three fresh original runs pass: no unit paint, logical10 painted at source(0,0),
and logical10 painted at source(32,24). Unit opening/Cancel leaves the input BMP
byte-for-byte unchanged. The original displays the exported sprites; the full
output-pixel comparisons establish the following accepted-target capture:
after logical9→7 normalization, the new transparency key is the working surface's
top-left pixel. The subsequent writer fills with this new key, draws the original
backdrop and draws the captured sprite using that key. S04 §10 now states this
previously unspecified capture detail explicitly.

| Original operation | Changed file pixels | Captured logical key |
| --- | ---: | ---: |
| UNITS, no paint | 1,440 backdrop pixels | 42 |
| UNITS, top-left control | 1 painted pixel | 10 |
| UNITS, center control | 1,440 backdrop pixels and 1 painted pixel | 42 |
| CITIES, first city OK | 1,440 backdrop pixels | 13 |
| ICONS, Palace OK | 0 | 13 |
| TERRAIN1, Desert OK | 960 backdrop pixels | 13 |
| TERRAIN2, first river OK | 960 backdrop pixels | 13 |

All 15 sheet outputs match that ordered capture/composition comparison exactly,
including every pixel outside the selected rectangle and the complete RGB palette.
The three unit controls distinguish top-left sampling from a uniform-image-only
optimization. BMP byte identity is not claimed: original output can vary reserved
palette bytes while preserving pixels and RGB entries. The
[metadata receipt](validation/m5-original-assets-2026-12-11.json) binds all inputs,
driver/helpers, screenshots, original outputs and source hashes. The three full
reports and original payloads remain in `/tmp/openciv2-m5-asset-final-{none,first,center}`.
All 55 selected original installation files remain unchanged. The supplied binary
and Wine are the same pinned executables used in the earlier original observations;
pristine vendor-patch authenticity remains unestablished.

The updated desktop producer passes 3,725 checks, with all 2,141 captured source
hashes matching. Root/desktop formatting, affected-file verification and Release
build pass with zero warnings/errors. This is original-file loading and output
evidence for the stated fixture, not completed cleanroom pixel parity: current
`NormalizeAcceptance` retains the incoming key. Correct that acceptance behavior,
audit stored-resource/replay compatibility, and repeat the integrated checks next.
No production gameplay, checkpoint coverage or script authority changed here.
Connected Hills/Mountains mappings, broader editor/play qualification and the other
M5 gates remain open; browser and additional platforms stay deferred.

## Sampled pixel capture and legacy replay

Pixel acceptance now normalizes logical9→7, then uses the normalized top-left
pixel as the accepted sprite's transparency key. Drafts still retain their own
extent/key and remain unchanged by `PrepareAcceptance`. The trusted host always
uses the corrected capture for new live edits, including nested bulk-import
refreshes. Existing graphics archives retain their recorded keys.

Replay format38 distinguishes new sampled captures (tag41) from legacy captures
(tag40) without enlarging the pixel payload or changing its budget accounting.
Version36/37 frames retain incoming-key behavior exclusively during replay.
Both kinds can appear in one history. Live edit requests cannot select legacy
behavior, and recorded inputs still grant no file access or scenario authority.

The authored [pre-fix fixture](../tests/OpenCiv2.FoundationCases/Fixtures/README.md)
replays unchanged, including its 80×50 draft, key253, first pixel42, accepted
bulk import and later marker. A new accepted edit follows it, and the combined
history encodes/restores/replays through format38 with matching world and RNG
audits. Flipping the legacy capture mode is rejected when its effects diverge.
A derived format37 header checks the older decoder as well; it is not a second
historical capture. Positive dimensions, normalization ordering, source ownership,
stale edits, output failures and budget rejection retain focused checks.

The actual desktop editor run passes 3,749 checks. It asserts sampled keys across
unit drafts, nested bulk refreshes and 24 ordinary/native target selections,
retains exact sheet pixels and unselected sprites, saves/restores the accepted
archives and replays without the deleted source directories. All 2,142 captured
source hashes match. Root and App formatting, affected-file verification and
Release builds pass with zero warnings/errors.

Three fresh original MGE processes load these updated desktop exports and pass
all 15 full-sheet pixel/RGB-palette comparisons. Cancel preserves input bytes.
The unit no-paint/center controls now sample logical11, the authored backdrop
present in the corrected desktop export; the top-left control samples logical10.
Changed-pixel counts remain 1,440 / 1 / 1,441. City and both terrain controls
retain their earlier counts, and Palace has no changed pixels. All 55 selected
original installation files remain unchanged. Original images/runtime remain
external in `/tmp/openciv2-m5-pixel-key-{none,first,center}`. This qualifies the
stated exported fixtures and capture rule, not all possible sprite geometry or
qualitative presentation. The earlier vendor-patch authenticity limitation remains.

All 3,319 shared native groups pass through a diagnostic runner that enumerates
`FoundationSuite.Names` and calls `FoundationSuite.Run`, with one START/PASS pair
per group. Its complete inventory matches the prior 3,317 groups plus the two new
groups. Two standard report-only attempts exited143 without reports, including
one isolated attempt; their termination cause remains unknown and neither is
counted as passing evidence. The diagnostic runner uses the same FoundationCases,
Contracts, Formats and Session DLLs as the desktop run (verified byte hashes).
The [metadata receipt](validation/m5-pixel-capture-2026-12-11.json) binds the
runner, complete log/report, desktop identity, original inputs/outputs and captures.

Connected Hills/Mountains mappings and marker rows outside defined backing remain
explicitly unavailable. Broader editor callers, original interchange and the
other M5 acceptance gates remain open. No Core checkpoint coverage, Lua machinery,
authentication rules or browser/platform delivery scope changed in this slice.

## Original connected terrain bank resolution

An independent original MGE run resolves the P03/S04 bank discrepancy. All 16
Hills choices use TERRAIN2 cells 48–63, starting at y=265; all 16 Mountains choices
use cells 32–47, starting at y=199. These mappings are identical after initial
scenario loading and after confirmed Import All. P03's former origin pair was
swapped; its table is corrected, and S04 now names the target cells explicitly.
This observation does not establish internal reset/allocation traversal order.

The new `run_original_connected_terrain.py` driver uses the preceding desktop
fixture exports, with distinct colors authored into each connected cell of two
external sheet copies. Different initial/imported color sets distinguish retained
bulk effects from unchanged initial art. It checks all 32 variants in both phases
and the immediately refreshed outer draft: 65 canvases, 133,120 source-pixel center
RGB comparisons and 82 captured screenshots. Initial Cancel leaves the disk sheet
unchanged. Accepted bulk import survives outer Cancel and all 32 later reopen/
Cancel observations, also without a disk write.

A subsequent Mountain16 center-pixel edit and OK writes TERRAIN2. All 307,200
sheet pixels and the complete RGB palette match the S04 composition, including
the retained imported banks and selected cell47. There are 65,536 changed pixels
relative to the marked initial sheet. All 55 selected original installation
files remain unchanged. Current driver/helper, input, screenshot and returned-file
hashes are verified in the [metadata receipt](validation/m5-connected-terrain-2026-12-11.json).
The complete report, marked inputs, outputs and captures remain external in
`/tmp/openciv2-m5-connected-final2`. The supplied-executable authenticity limitation
from the earlier observations remains; no game memory or reconstruction code was
consulted.

Python compilation and a mocked low-space preflight pass. Exploratory fresh Wine
prefixes exhausted the temporary filesystem before the qualifying run; only
completed exploratory prefixes were removed, preserving their reports and
captures. The driver now rejects a workspace filesystem with less than 2 GiB
free before launching Wine. The final current-source run exits successfully.
This resource incident does not establish the cause of earlier test exit143
results. No C# implementation or associated validation result changes here.

The next integrated slice must correct initial relief extraction and accepted
terrain rendering, enable the now-defined editor targets, and verify actual
desktop selection/output, source-free persistence and replay compatibility.
Connected choices remain unavailable until that integration lands. Other M5
acceptance gaps, unsupported pending operations and browser/platform deferrals
remain unchanged.

## Connected terrain desktop integration

Initial classic relief extraction and accepted TERRAIN2 presentation now both
use Hills cells48–63 and Mountains cells32–47. The rule asset source admits all
16 connected choices for each base terrain, and the existing host-filtered
desktop selector exposes them alongside the base texture. Resource rows retain
their existing base-only choices. No graphics archive cell/key migration is
needed; separately loaded blends and fog retain their existing behavior.

Replay format39 distinguishes new import/export/pixel admission from historical
requests. Earlier tags still reject connected Hills/Mountains during replay,
including recorded requests which the old desktop UI hid. New live commands
always use the resolved mapping. The per-input tag preserves mixed histories
without increasing payload size or relaxing authority, revision or isolated
source/output checks. Pixel key sampling remains independently versioned.
The authored pre-change v38 fixture contains twelve rejected requests and parent
Begin/Cancel; its capture DLLs match the previous validation receipt. Tests replay
that unchanged fixture, append accepted import/export/pixel operations, and reject
mode tampering and unsupported-version tags. The older v36 pixel-key fixture
also continues to replay and compose with new edits.

The initial-art regression distinguishes every Forest/Hills/Mountains cell and
checks all opaque pixels and transparent alpha against source-free accepted
archives. RGB payload under transparent pixels is deliberately not compared:
the two image paths retain different invisible bytes. Desktop target checks
exercise both ends of both connected banks in ordinary and native owners, browse
all offered targets without mutation, retain exact selected/unselected pixels
and verify exported BMPs, saved archives and source-free replay. A separate
owner/view check renders imported Hills and Mountains on the actual map after
parent Cancel and restores Mountain art after saving and deleting source files.
These restore checks use newly created owners in the probe process; they do not
add a new application-process restart claim to the earlier cold-restart gate.

The final desktop run passes 4,615 checks with all 2,143 compiled-source hashes
matching the checkout. Its four non-unit exported sheet families are byte-identical
between ordinary and native owners. A fresh original MGE process loads these
exports and passes all five complete-sheet pixel/RGB-palette comparisons. Every
connected-bank pixel (65,536 total) survives original output, and cells32,47,48,63
retain their authored logical101 edit and RGB `ffcc22`. The original run captures
17 screenshots and leaves all 55 selected installation files unchanged. Inputs,
runtime, captures and returned sheets remain external in
`/tmp/openciv2-m5-connected-integration-original`. This extends fixture-specific
interchange evidence; the supplied-executable authenticity limitation remains.

All 3,321 shared native groups pass through the diagnostic runner against the
same DLLs as the final desktop run. The full group inventory matches current
registration with one START/PASS pair per group. Root/App formatting, affected-file
verification and final Release build pass with zero warnings/errors; the final
test-only correction also passes whitespace verification in both solutions.
Project boundaries account for 44 projects and coverage for 450 families. The
[metadata receipt](validation/m5-connected-terrain-integration-2026-12-11.json) binds
the reports, compiled identities, historical fixture and original outputs. An
earlier native attempt stopped at two obsolete rejection expectations; both were
replaced by accepted-import checks before the complete successful rerun.
All 14 unrelated files retain their pre-slice hashes.

This closes the connected-terrain routing/rendering/editor integration gap. It
does not complete the whole editor gate or M5. Marker rows outside defined
backing remain explicitly unavailable, supported pending-operation boundaries
remain unchanged, and no Core checkpoint, Lua machinery or authentication/privacy
policy is expanded. The next acceptance review should reconcile the remaining
S03/S04 caller and lifecycle requirements with the actual desktop controls and
interchange evidence, then prioritize the next integrated M5 gate. Browser and
additional platform delivery remain deferred.

## Classic world-editor menu routes

The S03/S04 desktop audit found the classic Scenario toggle and every CHEAT row
still unbound even though their underlying editors were implemented. This slice
connects all 17 CHEAT commands and EDITOR 801 to the existing single-player
controls. Toggle enters the established confirmation/password notice; Scenario
enters its preparation/folder flow; Save Scenario opens the actual asynchronous
export chooser. Other entries select the intended draft and leave acceptance to
its existing controls. Year selects world turn, Money selects treasury, Reveal
and Human select distinct actions, and Unit/City select the corresponding object
at the captured cursor. Civilization commands default to the live local slot
without falling back to another civilization. Research completion and government
selection retain their normal child commands rather than direct stores.

The existing menu generation/client/target checks still run before dispatch.
Single-player, current availability, capabilities and cursor objects determine
admission; another visible editor, a pending player response or a stale menu
cannot replace the active operation. Control/view and editing-mode toggle retain
the existing completed-round admission, while other edits require an idle player.
The general editor remains reachable through More. No native menu registry,
content catalog, Core checkpoint, save/replay format or authentication rule changes.

Actual Avalonia checks pass **4,725 editor checks**, including **110 new world-menu
checks**, and **1,348 advisor/menu checks**. The new cases open every route, compare
complete world and both RNG states across navigation and duplicate clicks, cancel
confirmation/destruction/export, apply treasury/turn/reveal edits, and write/decode
a classic SCN through the menu. Scenario preparation now also starts from 801 in
the prior event-authoring test. Folder cancellation keeps accepted editing flags;
disabling Scenario retains its folder and does not toggle twice on duplicate clicks.
Password and busy-response cases preserve the original choice and world state.
The export screenshot was inspected; it is not a full qualitative play review.

The final reports and compiled identities are under
`build/test-results/m5-world-menu-editor/` and `m5-world-menu-advisor/`.
All **2,145 editor** and **2,112 advisor** source hashes match the checked-out
inputs. Root/App formatting and affected-file verification pass; the desktop
Release build has zero warnings/errors. Graph and coverage checks retain 44
projects, 450 families and 3,321 shared groups; the shared headless suite was not
rerun for these frontend-only changes. The
[metadata receipt](validation/m5-world-editor-menus-2026-12-11.json) binds reports,
exports, screenshot and build/format logs. All 14 unrelated tracked files retain
their pre-slice hashes. Initial compile/launcher mistakes were corrected before
the successful build and full graphical runs.

This closes classic single-player world-editor menu access, not M5. Multiplayer
cheat override/timer behavior is not newly qualified; other unmapped classic
commands, S03/S04 caller/lifecycle and custom-content interchange review, remaining
scenario/event/hotseat gates and qualitative desktop review stay open. The new
SCN check uses the cleanroom decoder and adds no independent original-game or
cold-process evidence. Earlier interchange and mandatory nested-choice cold
restoration results retain their recorded scope. Unsupported pending operations
remain rejected; browser and additional-platform delivery remain deferred.

## Original rule-editor interchange

The remaining S04 interchange audit identified that the rule-editor desktop
checks used small synthetic rewrite files. The new optional
`--rule-interchange-checks` probe starts the approved bundled stock definitions,
prepares a scenario folder through the actual desktop controls, and uses all six
rule editors to publish one complete RULES file. External original RULES/DEBUG
provide only the rewrite context and cosmic descriptions; their paths/hashes
are recorded, and their bytes are not committed as fixtures. The source
installation remains read-only.

The authored changes cover technology name/AI value/modifier, improvement
name/cost/upkeep, unit name/cost/movement, terrain name/food/trade, government
name/title, commodity name and the cosmic road multiplier. Cosmic export leaves
the current live parameters unchanged, as S04 requires. The final desktop
scenario export accompanies the complete rules file. All 47 actual-control
checks pass and both random streams are unchanged by rule authoring.

The supplied original MGE executable, in the existing pinned Wine runtime and
a fresh external application/prefix, loads those exact desktop outputs. Its
editors display the authored values. Accepting the original editors rewrites
all nine sections: COSMIC 22, CIVILIZE 100, IMPROVE 67, ENDWONDER 28, UNITS 62,
TERRAIN 33, GOVERNMENTS 7, LEADERS 21 and CARAVAN 16. The original unit editor
changes the first unit's build cost from five to six shield rows. All **356
required rows** match the cleanroom export plus that edit. The separate
`--rule-return-checks` command loads both files through the production F03
reader and compares the entire RuleInput, including definitions, references,
movement scaling and title overrides, after applying only that expected edit.
It passes. The original-written file stays outside the repository.

The final desktop reports are under `build/test-results/m5-rules-desktop-final/`;
the original observation is `/tmp/openciv2-m5-rules-original-qualified/`.
Although the original run consumed the preflight export paths, both input hashes
exactly match the fresh final desktop outputs. All **2,122 compiled source
hashes** match the final tree. The 20 original screenshots include the loaded
editors and the accepted unit-cost draft; representative original and desktop
captures were visually inspected. The original's 55 selected installation files
retain their hashes. Its pristine vendor-patch authenticity remains unestablished,
as in the earlier observations.

A separate diagnostic is **not a passing comparison**: typing 19 in the
original technology AI field displays 19 but exports 0, including after leaving
the field with Tab. The unchanged-field control preserves the loaded 17, and
the passing interchange profile uses that control. The first attempted typing
driver also wrongly assumed Ctrl+A selected all; its appended-digit results
were discarded, then editing was repeated with End/Backspace. This evidence
does not resolve the original numeric-control discrepancy or justify changing
S04's explicit signed-byte numeric contract. No gameplay implementation was
changed from these observations. `--advance-input 19` retains the diagnostic
and fails when that discrepancy recurs; it is separate from the default profile.

Root/App formatting and affected-source verification pass. The final desktop
Release build has zero warnings/errors; all four bundled-content admission,
rejection, single-player and hotseat regression groups pass. Project/coverage
checks retain 44 projects, 450 families and 3,321 registered groups. An earlier
App formatter terminated with 143; its replacement completed successfully.
The [metadata receipt](validation/m5-original-rules-2026-12-11.json) records the
positive scope and the separate failed diagnostic. All 14 unrelated tracked
files retain their pre-slice hashes.

This adds complete-file rule interchange evidence; it does not establish every
custom value combination, original numeric-edit behavior or the full M5 exit
gate. Earlier capture-choice cold restoration retains its scope. No Core
checkpoint, native archive, automation grant or privacy policy changes. The next
integrated capability should address M5-R01's current-world scenario package
export, rather than further expanding retained-state coverage. Other scenario,
event, hotseat and qualitative play requirements remain open; browser and
additional-platform delivery remain deferred.


## Current-world scenario package export

M5-R01 now connects **Edit world → Scenario parameters → Export current-world
package** to the session's existing F06 scenario writer and native source archive
publisher. The qualified path is **standalone bundled single-player → name the
world Native Workshop → set the human treasury to 777 → export CurrentWorld.oc2pack
→ terminate the probe → start that archive in a fresh desktop process**.
The new owner reaches playable input with the authored name, treasury and player
unit count intact, using no original installation directory. An invalid adjacent
RULES.TXT is deliberately ignored. The package remains unchanged after startup.

The exporter keeps the captured base chain and all declared scenario rows, replacing
only the selected starting world. It retains source provenance, locale catalogs,
behavior documents and declared script bytes; script declarations do not transfer
runtime grants or task state. Reopening still uses the existing explicit script
consent path. The world image contains no saved event block. This is a fresh S01
scenario start, so authored events and ScenarioLoaded can run again, task execution
starts afresh if enabled, and F01 supplies new startup seeds. Exact continuation
remains the native save owner's responsibility.

The source must have package-owned rules and a valid selected briefing. A fresh
process exposed that the bundled generated profile lacked its fallback briefing;
independently authored `scenario.loaded` text now closes that dependency. Bundled
content admission checks its native parameter contract. No original or branch
Civilopedia text was imported.

The initial profile rejected pending/content work, live rule edits (including
retained tribe parameters and unit flags), live event edits, scenario variables,
enabled/previously used scenario authority and edited desktop sounds/graphics.
The desktop attaches the export port only for standalone native package starts;
restored desktop owners and installation-backed games reject, and hotseat/network
owners have no port. These limits prevent silently exporting old packaged
resources in place of accepted edits. The [later authoring runs](#reauthoring-standalone-packages-and-restored-games) supersede this initial scope.

Chooser cancellation, duplicate invocation and stale revision completion preserve
the live owner and write nothing. Once admitted, export uses the existing F06
scenario preparation and its replay save record. Later packaging/output failure
retains those accepted preparation effects. Archive publication uses the existing
private staged file, flush and atomic replacement. No Core checkpoint, native
save version, replay version, command ownership or authentication policy changes.

Final validation uses the actual Avalonia desktop controls in separate Xwayland
processes, with an injected asynchronous file chooser. The operating system's file
picker is wired through the production launcher but is not separately qualified
by this semantic-control fixture. The 11 export checks and 8 fresh-start checks
pass. Fourteen native shared groups cover the new export/admission and isolated
producer-free replay, existing archives, bundled single-player/hotseat content and
S01 briefing selection/admission/locale. Replay reproduces the full world/process,
both random streams and the exact exported SCN bytes. Cancelling export preserves
both random streams; the newly started scenario deliberately uses fresh seeds.

Evidence is recorded in
[`m5-world-package-2026-12-11.json`](validation/m5-world-package-2026-12-11.json),
with local reports and screenshots under `build/test-results/m5-world-package-final/`.
These are owned integration regressions, not original-game compatibility evidence
or a new pending-choice cold-restoration claim. The earlier nested-choice gate
retains its recorded scope. Browser and additional-platform work remain deferred.

This completes the basic current-world package/startup connection. The remaining
M5 review still needs broader authoring profiles, including accepted rule/event/media
edits and scenario variables, restored-owner export, hotseat package-editor
qualification and the remaining G13–G15/G19–G22 presentation/editor exit gates.
See the [current matrix](m5-acceptance.md) for subsequent work and remaining gaps.

The existing desktop editor suite also passes all 4,725 checks. The release build
has zero warnings/errors, root/App formatting and final verification pass for all
16 intended C# files, project boundaries cover 44 projects, and coverage accounts
for 451 families / 3,323 shared groups. Content validation passes 27 schemas and
9 complete examples with 2 expected rejected fragments. Export/startup identities
match 2,117 compiled source hashes each; the wider editor fixture matches 2,150.
The 14 unrelated worktree files retain their original hashes. These checks do not
claim a clean-HEAD build excluding those separately owned changes.

## Desktop save and package recovery

The Linux Xwayland MapProbe runs in `build/test-results/m5-save-review-2/`
used the production Avalonia controls, a shared directory per generated/stored
profile and separate processes. DesktopPackageStartupChecks exercised both
modes with absent classic content, actual Save, legacy unprefixed Load, private
hotseat admission and Save again. Generated entry/resume passed 34/40 checks.
Stored scenario entry and repeated resume passed 36/41 checks on the final
reports. Each save compared the other files byte for byte. Prefixed destinations
also separate native autosaves and their rotations. Existing input magic, schemas
and classic F06 in-place writes are unchanged.

Native ClassicStorage continuations publish a closed, flushed private sibling
by overwrite rename. The probes injected write, flush and pre-publication errors,
inspected the prior file during staging, abandoned an open replacement, checked
cleanup and decoded the surviving image. Native desktop rotation copies the
old slot before replacement. The automation scenario writer already stages
and flushes. This checks process-level replacement on Linux, without claiming
power-loss durability or qualifying other filesystems.

DesktopPackageEditorChecks passed 37 authoring and 6 fresh-start checks,
including malformed reads/validation, an archive with extra parents and export
over an invalid existing path followed by repair. DesktopWorldPackageChecks
passed 13 export and 8 startup checks, including a rejected extension and injected
invalid-data chooser failure. Choosers were supplied asynchronously. These
are cleanroom regressions, independent of OS picker qualification and original
interchange. See the [exit matrix](m5-acceptance.md) for remaining work.

## Reauthoring standalone packages and restored games

These cleanroom integration runs supersede the authoring restrictions recorded
in the earlier current-world slice. Linux Xwayland MapProbe used production
Avalonia controls with injected asynchronous file selection. See the
[package workflow and resource IDs](content/content-archive-format.md#exporting-a-current-desktop-world).
The four consecutive processes in `build/test-results/m5-review-run/world/`
reported 17, 13, 11 and 13 checks. Their roles were as follows.

1. Export from a bundled world after accepting a unit sheet, sound replacement,
   technology name and AI value, once-only turn notice, treasury 777 and the
   scenario name Native Workshop. Reject duplicate/stale chooser results and
   invalid destinations before successful publication.
2. Start the exported package with the original sheet and WAV removed. Check the
   accepted pixel, decoded samples and technology fields. End the turn, see
   the notice once and save.
3. Load that native save, check the same content, advance without repeating the
   notice, set treasury 888 and publish Revised.oc2pack.
4. Start Revised.oc2pack, check 888 and the accepted content, observe the fresh
   one-shot, continue and save. A new start resets event consumption.

The offline editor runs in `editor/` and `editor-hotseat/` each passed 39
checks followed by nine checks in a new process. A wrong-type edit retained
the draft. Revised integer, Boolean and text defaults survived removal of the
source directory. Both starts checked behavior and script identities, selected
explicit script-free recovery and saved at human input. The separate step
fixture in `m5-play-final/editor/` passed 37 and eight checks without a variable
declaration. This does not test a running script changing a variable and then
re-exporting its value. No original-game execution or physical playback was
involved.

## Bundled desktop play review

Reviewed the 1100 × 900 Linux window captures and control outcomes in
`build/test-results/m5-play-final/bundled/` (79 entry and 34 cold checks).
No installation directory was selected. The opening map centers the revealed
terrain, with the selected city outlined and named. The large dark area is
unexplored. The city view shows workable tiles with food, shield and trade
values. Production shows Phalanx, 0/20 shields and ten turns. City Status
shows the same order alongside Rome's four food, two shields and two trade.
The fixed sidebar needs scrolling for the later reports at this size. The
Reports menu provides another way to reach them.

A usability issue was visible after the last settler founded Rome. Unit orders
still appeared actionable. Movement, location and orders now require a selected
unit. Production and refresh similarly require a city. Checked both profiles,
including a second unit remaining in hotseat. The native menu also led to
Civilopedia, credits, council and tax choices. Saving inside Adjust tax and
choosing 30% after reload completed the same command. Single-player reached
the next turn with matching world and both random streams. Hotseat concealed
the outgoing view. This is a control-driven qualitative review of bundled play.
The probe uses no physical output device or original installation.

## Private handoffs and city invalidation

The bundled Xwayland run in `build/test-results/m5-city2/bundled/` extends
the play review to 95 entry and 44 cold checks. In each mode removing a worked
tile produced an entertainer. Reassigning the tile removed the specialist and
restored its worked indication. A detached worker button and a delayed refresh
on a closed city did not submit. City actions now check the visible, enabled
report before using the captured city target.

Both hotseat processes revoked the outgoing client, cleared a private console
draft, city list and report, and passed to a different participant. Delivering
the outgoing End turn menu click again left the new submission cursor unchanged.
The second player set a password to refresh N01 pending flags. On return the
first player authenticated and recovered Rome on the next turn. In the cold
branch cancelling that check, then delivering the stale Continue click, cleared
the password, stopped the owner and kept private input concealed. A successful
password check by itself clears pending. The test does not assume a prompt at
every handoff.

The 1,366 advisor checks in `m5-city2/advisor-ui/` include classic and native
owners opening a specific city from its report, C01 transfer to a rival and
back, then C01 deletion after reopening. These tests publish the real mechanics
directly on the fixture runtime. In both cases the city closed, the selection
cleared and stale refresh submitted nothing. These checks cover the desktop
observer of the change. Combat and espionage initiation have separate cases.

## Original hotseat interchange

The [exchange record](validation/m5-hotseat-interchange-2026-12-11.json)
covers a two-human, password-free version 44 game. The cleanroom side used
`--hotseat-interchange-checks` with generated setup answers, production desktop
owners and actual Save and End turn controls. The external side used an isolated
Wine 11 installation and Xwayland with keyboard and mouse input. The observation
driver is adapted from the earlier external scenario run. Its transcript and
screenshots remain in `/tmp/openciv2-m5-hot-observation/`. The executable hash
matches the earlier scenario observation. Patch authenticity remains unverified.

The original loaded the generated file as Caesar, founded Rome and passed to
Hammurabi. The cleanroom desktop loaded the original's save as Hammurabi, saved
again and advanced to the next handoff. A second original process reopened
the resave, founded Babylon, reached Caesar, selected research and saved. A
fresh desktop process loaded Caesar at turn 2 with 51 gold, saved and advanced.
The two cleanroom resaves changed 56 and 48 common decoded fields respectively,
including leader storage, unit fields, options, layout and view state. The first
also changed saved seat centering. Neither changed a city field. No claim of
byte identity, full stored validation or matched independent RNG outcomes follows.

**Protected HOT interchange was subsequently deferred.** An earlier graphical fixture and a copy resaved
after changing its password through desktop controls both loaded with their
fixture passwords in cleanroom. The original identified Seat Two but rejected
both. F06 §9 specifies
the transform and N01 §9 the prompt. The observation alone does not identify
which boundary differs. Preserve these findings separately from native
authentication and the successful password-free exchange.

An independent control narrows the failure. From the fresh game the original
set a four-character synthetic password for Caesar using Set Password and
saved `test.hot`. The cleanroom owner authenticated, saved `back.hot` and
advanced. All encoded password fields agree between the two files. Separate
original processes under the same Wine and keyboard/pointer conditions
rejected both the resave **and the untouched original save**. This blocks a
positive protected comparison on that setup. There is no evidence here for
changing the F06 transform. A qualifying control needs an original installation
and input method that accepts its own protected HOT after restart. Repeat the
same original load against the unchanged desktop resave and record the result.

## Scenario values and console privacy

In `build/test-results/m5-live1/package-edits/` separate processes passed 39
editor, 13 open/export and 10 revised-start checks. The first game starts with
phase 7, gate true and title Second. A restricted test-host client issues a
real scenario integer command setting phase 12. The editor publishes Live.oc2pack.
The new behavior fingerprint, retained script hash, unchanged other two values
and live phase 12 are checked after fresh startup with explicit recovery.
This tests the host port, with no automatic permission to run archived code.

In `build/test-results/m5-console2/` the bundled game passed 102 entry and 47
cold checks. City completion inserted the disclosed slot and token and submitted
one city preparation. Previous recovered it in the same binding. A new binding
and a cold reload had no recall. The two-handoff desktop binding check also
exercised command completion, Previous, Next, unfinished input, detached replies,
concealed rendering and task detachment. Console history is bounded to 32
parsed lines of up to 4,096 characters, with consecutive duplicates collapsed.

## Desktop regression audit

The [acceptance matrix](m5-acceptance.md) distinguishes the desktop criteria
from the [original HOT exchange](#original-hotseat-interchange). The
[2026-12-11 Linux index](validation/m5-desktop-review-2026-12-11.json)
records SHA-256 values for local reports under `build/test-results` and
their corresponding identity files where available. These were successive
working-tree runs. In particular the review includes the existing map changes.
The hashes identify the tested builds and do not certify a subsequent checkout.
See [the test guide](testing/README.md) for invocation details.

- **G13.** The four `m5-worldchain` processes (17/13/11/13 checks) authored
  three JustOnce messages in reverse trigger-stage order. End turn presented
  Turn, Interval and RandomTurn in that order. Native resume presented none.
  Export from that restored world produced all three again at the next fresh
  start. Denominator one here forces delivery. S02 `random-trigger-scans`
  independently checks exact hit/miss draws, invalid denominators and consumed
  entries. `native-event-gameplay-actions` and `action-reentry-failures` test
  chaining, late consumption and committed effects. The shared-storage
  `m5-hotchain` startup and cold load passed 46 and 52 checks. Each continued
  through two actual hotseat handoffs and delivered one recurring Turn notice
  without repeating ScenarioLoaded or exposing its text behind a gate.
- **G15.** The bundled startup/resume pair in `m5-quit` passed 105/47 checks.
  After the two authenticated handoffs the window closes while awaiting
  confirmation on another turn. Disposal followed by a queued Continue leaves
  the owner stopped, without save access, a player or reference pages.
  The cold branch instead cancels password entry. The owner and file probes
  exercise observer changes, protected entry and expiry. The N04 groups
  `outcome-roster`, `round-scan-actors`, `handoff-views` and `round-resume`
  distinguish active humans, retained participants, current actor and resumed
  view, including a change during an outstanding outcome.
- **G19.** The 1,378 advisor checks in `m5-mapmenu2` include archived French
  MENU rows for VIEW 310/311, 320/321/322/324, 327, 330 and 340 (hexadecimal).
  The sidebar's Map view tools use the same camera, grid and bare-terrain
  actions. Changing display layers, zoom and center submits no order and
  preserves world/process and gameplay randomness. A collapsed expander could
  lose inherited disabling. The explicit map gate now prevents a queued zoom
  during the tax decision while the classic Save row still saves that decision.
- **G20.** The same run exercises report layouts, filters, equal-name city
  identities, tax apply after nested restore, admission, mission and audience
  decisions, ship launch and herald controls. The P07 groups
  `advisor-attitude-preparation`, `advisor-trade`, `demographics-ranking-disclosure`
  and `historian-ranking-privacy` check prepared results independently of
  rendering. `foreign-minister-human-admission` covers full signed ShowHumanStarts,
  difficulty, membership and directed contact. P07 §10 sends a human actor to
  local diplomacy below network mode even for a human target. The hotseat
  foreign-owner cases exercise permission veto, audience and cancellation.
  N02 chat and V05 peer request delivery require the network mode in M6.
- **G21.** The 238 encyclopedia checks cover knowledge, custom art/text,
  duplicate titles, category and technology navigation. The advisor run
  exercises all five authored council categories, restored prompts, stale
  dismissal, repeat painting without either random stream advancing, and
  throne choices. P08 technology-graph and P09 military/science/foreign/
  economic/domestic priority and refresh tests cover the underlying queries.
  P09 `native-council-responses-limit`, `classic-council-accepted-continuation`
  and `classic-council-seen-constraints` check the three-chapter limit,
  continuation and category gates. The throne threshold, score-progress,
  piece-cancel and checkpoint cases check earned progress and persistence.
  The advisor run had council video disabled. Playback has separate evidence.

The native regression run with Linux video enabled passed 3,475 cases, with
two platform/environment skips (isolated audio device and Windows file sharing).
The shared Lua resource runs passed 82 cases per runtime with comparison and
desktop worker checks. This is shared interpreter maintenance only. The Release
builds covered the root, App, Automation and Desktop.Automation solutions.
The graph check covered 44 projects, coverage metadata 451 families and 3,323
groups, and the Python suite passed 118 tests. The content check accepted
27 schemas and nine complete examples and rejected two expected fragments.
Conformance, asset and gameplay data checks are metadata or data checks.
The P03 and S04 registry digests reflect the existing indexed color and
connected terrain clarifications. None of these totals implies new original
observations or completion of all scenario integrations.

### Private choice and next-turn continuation

The 23 checks in `m5-turn4/edited-package/result.json` use the actual launcher
and package editor. Go finishes immediately. Stay commits a private response
and waits for a global turn change. The host releases the interpreter and shows
the wait. A manual save at this point survives a fresh process and new approval.
End turn and the subsequent reply yield the same world, process and random
streams as uninterrupted execution. Both recordings replay without the producer.

The [step contract](content/scenario-step-checkpoint-format.md) binds the signed
turn cursor to a declared task with civilization read access. The next settled
input on the same turn, including another human seat, cannot consume the wait.
An unexpected jump fails explicitly. This is a single global-turn subscription.
It cannot deliver a nested acquisition callback at the V03 grant site.

The later `m5-orders` advisor run passed 1,382 checks. Classic Orders 468 and
480 (hexadecimal) use the sidebar Activate and Skip turn controls. Revolution
and Skip follow current eligibility. The map and unit gates are reevaluated
across pending input.

### Legacy save and flat map exchanges

The [legacy comparison](validation/m5-legacy-interchange-2026-12-11.json)
used a copy of the external version 39 tutorial save with stale adjacent replay,
native save and Lua inputs. Desktop Load used the classic game and did not
start a script. Save, Wait and Save produced version 44 files. The original
game under Wine opened the played file, advanced the American turn and saved.
A new desktop process opened turn 2 at 3980 BC, saved and played on. The
comparison-only conversion to current records never supplied a game input.
On the return leg 25 common fields changed during desktop load and resave,
with no city, unit or tile field changes. This checks one legacy input and
specific transformations, without claiming exact byte equality or patch identity.

The [flat map comparison](validation/m5-flat-map-2026-12-11.json) extends the
earlier original map observation. The desktop world editor exported a 100 × 40
flat map with pattern 24, two glacier rows and 21 nonempty starts. The original
map editor read it and wrote topology 1 in place of 32768. Both indicate flat
geometry. All terrain bytes, starts, dimensions and pattern matched. Other tile
bytes changed, so the first exact comparison failed. A new original process
loaded that returned file and saved, reloaded and saved it again byte-for-byte.
The desktop setup and world editor in `m5-flat-return` then retained topology 1,
all starts, terrain and pattern through reexport. All 16 ordinary replay checks
passed. Rebuilding the live world again changed tile metadata. The receipt
records both sets of differences. Only the external program runs are independent
observations. No original runtime or authored asset accompanies the receipts.

### Trigger and map dispatch review

**G13.** The four `m5-tech2/world` processes passed 18, 15, 13 and 15
checks. In the desktop editor the player added a ReceivedTechnology notice
before the other three rows and a GiveTechnology action on Turn. The generated
world lacked Radio. On entry to the exported scenario the first playable input
already had Radio and the four notices in F04 order. The next End turn did
not repeat them. A fresh process restoring the native save kept Radio with
zero notices. Exporting that restored world as a new scenario retained Radio
and reset all four one-shot rows. ReceivedTechnology tests knowledge at the
F04 poll even on the revised start with preexisting knowledge. This does not
replace V03 acquisition effects. The earlier three-notice probe counted all
notices through End turn, including those presented at entry.

G13 coverage also includes the following actual callers in the native suite.

- The hotseat package has an empty briefing list, which exercises generic
  scenario entry. S01 `setup-briefing` checks missing text, prepared dates,
  sprite suppression and reselection. `native-briefing-selection` checks custom
  and generic messages. S02 `classic-event-reader` tests a missing section
  without losing the prior list. The original scenario exchanges cover custom
  classic sections and ordinary-save continuation.
- U06 `composed-private-casualty-event` interrupts UnitKilled with a private
  decision, rejects a foreign reply, then publishes consumption before final
  cleanup. C09 `composed-capture-event` orders the retained government decision,
  CityTaken, ownership and city window. The desktop paid revolt path also
  exercises CityTaken under changed ownership.
- The hotseat advisor probe uses Negotiation at the actual two-human contact
  gate. V01 `civil-war-veto` and S02 `schism-retained-events` exercise
  NoSchism at the real permission boundary. These denial paths have no action
  editor. The desktop event controls submit all nine trigger forms, reject
  forbidden additions and support whole-session cancellation.

This is integrated evidence across the desktop and its actual mechanics.
The original program was not used to observe every trigger. Scenario-script
extensions and supported interruption points have separate assessment.

**G19.** All 1,386 `m5-pick` checks passed. After saving and restoring a
nested tax choice with captured French menus, the new view inspected a
revealed adjacent land tile and cleared the selection. This left both the
submission cursor and the unit unchanged. The direction button then moved
the same slot and token to that tile with one submission. This exercises
the controller after a resolved pick. Physical picking, wrapped edges and
camera projection retain the separate M2 map matrix scope.

### Editor cancellation, seat subscriptions and media

**G14.** The `m5-guard3` editor probe passed 4,740 checks. The initial
confirmation now expires on cancellation, loss of input, enabling elsewhere
or appearance of any password. Late acceptance cannot set either editing flag.
The single-password notice uses the singular and both endpoint slots contribute
to the count. Real technology image controls open and cancel at row 63.
Rows 64 and 99 reject even a queued pixel-open callback and leave the archive
unchanged. The safe policy rejects the unavailable backing read before opening
a draft, without inventing a marker or writing outside the 64 offsets. Within
bounds, Apply still publishes the sprite and marker and parent Cancel retains
accepted bulk changes. S04 `unit-rule-event-names`, `unit-host-event-outputs`,
`advance-host-cycle-repair` and `terrain-rule-consumers` check safe renames,
live references and consumers alongside the graphical edit and reload checks.

The [later host-input test](#local-game-menus-and-joining-a-running-game) supersedes this earlier gap.
S03 §2 admits a multiplayer mode toggle only under the multiplayer cheat-menu
allowance, with no passwords. P05 refers to a menu-mode override but neither
section supplies its source or how a local host sets it. Current desktop
hotseat does not issue that authority. Package authoring before startup and
hotseat play of its output are qualified separately. The unresolved question
is which host action or stored input, if any, asserts this allowance in N04.
An affirmative answer requires the timer stop, saved limit, zero limit and
restoration sequence and a protected-roster denial check. No permission is
inferred from the lack of a password alone.

**Private subscriptions.** `m5-detach2` passed 111 entry and 52 cold-resume
checks. A bound automation client could neither drain city-production events
nor inspect cities at the gate, after the next handoff or when the same
participant returned. Binding during authentication failed. Fresh bindings
received their own empty queues and the appropriate city visibility.
The cold branch cancelled password entry. This checks detachment and does not
claim production completed in this run. The native player owner delivery case
separately restores a 32-entry queue with three overflow reports, preserves the
second binding's drain cursor and delivers the next command once.

**G22.** `m5-video-review` passed 1,421 advisor checks with the synthetic
silent four-frame AVI enabled. The private council rendered, skipped, restarted
and completed. Captured classic bytes played after cold load. Category changes,
a reply and real timer expiry detached the old view. Directly delivered late
frames could not cross the privacy gate. The ending and launch paths also
tested failed playback, Skip, stale callbacks and retained decision identity.
The wonder caller had already published the C06 building before playback,
opened improvement help on Continue and resumed once. Credits, greeting/idle
heralds, explicit scenario music and the stock playlist use their separately
recorded checks. The [free baseline](content/free-media.md) supplies only two
movies. Explicit AVI playback remains available in the library. No missing
stock movie was fabricated. P10 makes stock cosmetic playback optional.
These checks qualify semantic Linux behavior with silent audio. Physical
speakers and synchronization are unverified. N02/N03 remote traffic requires M6.

### Scenario requirement and modifier review

**R02.** The 1,393 checks in `m5-copy` include a paid revolt with a Bank
restriction. The new owner saw the campaign condition, and production had
already changed to Warriors. The trusted editor selected the captured city and
a surviving foreign source. Closing the draft copied nothing. Apply copied
the Bank directly without moving the Palace or changing production. The
restored native owner retained the Bank and did not offer a duplicate.
S03 editing uses the direct mutation contract. It does not satisfy or change
the scenario condition. S03 terrain editing and W04 worker admission have the
same distinction in `M5.scenario-rule-editor-terrain`. The existing capture,
incitement, AI full-turn, replaced-worker and queued player groups qualify
actual production and terrain consumers. No new mid-espionage save is implied.

**R03.** In addition to the five government comparisons, the expanded
`M5.scenario-rule-mood-stages` case passed with a Radio grant enabling
temple operands whose addition and multiplication wrap to zero. Both C03
content and C04 facility-stage unhappiness retained the base colosseum
contribution through preparation, native restoration and operation replay.
A separate case injected an invalid Oracle reference after the real grant.
At failure, the technology remained known and the base three-point reduction
had already occurred. This diagnostic uses an intentionally invalid reference
inside the test, never as a playable save. The existing phase withdrawal keeps
Radio known while reverting its conditional effect. The test is an integration
check against the specified arithmetic and order, not an original measurement.

## Global rules and city navigation

The offline package editor reads the selected locale’s named global-rule
help and applies the same S04 bounds as the classic COSMIC editor. The new
leaf selects a digest-bound rules resource and preserves inherited files.
Classic RULES publication continues to leave live parameters alone. Bundled
English supplies all 22 descriptions with a rejection test for missing help.
In `m5-globals`, the editor retained an invalid draft, displayed the authored
range description and bounded 101 to 100. After removing the source tree,
both modes loaded the revised value and variables. Single-player world export
and new startup retained the parameter and changed live value. The five
[indexed reports](validation/m5-desktop-review-2026-12-11.json) cover
41/14/11 and 41/10 checks.

Find City sorts the bound map’s city identities by name and slot, then
rechecks the chosen slot, token and location before centering. Bundled desktop
controls exercised cancellation, centering on Rome without command submission
and removal of the private list on handoff (`m5-find/bundled`, 117 entry and
52 resume checks). Classic KINGDOM 210 routes to this picker and GAME 106 to
the available media library. This qualifies ordinary map navigation.

## Local game menus and joining a running game

The Linux bundled startup and cold resume probes in
[the report index](validation/m5-desktop-review-2026-12-11.json) exercise N04 §6.
Enable **Allow joining** in setup, then choose **Join game…** at settled human
input. The gate stops the clock and conceals the outgoing view before offering
computer seats with their city and military counts. Existing participants are
disabled. The probe accepts a name, cancels gender, retries with the retained
name, rejects a delayed picker callback, adds a third human and authenticates
the return to the original actor. Saving and reopening in a separate process
retains the larger roster, leader and double movement/production. Cancelling
the picker there preserves the actor and city. Declining Quit also invalidates
the old confirmation. The separate protected game cases cover private handoffs,
suspension, revocation, loading and failed password checks.

GAME 101–104 edit drafts for game, graphics, messages and multiplayer options.
Apply checks the binding and snapshot. Grid changes update the map and saved
preference. Game profile (105) displays the roster and settings. Find City
checks the current player's knowledge, explicit whole-map or unrestricted
inspection, shows the owner and objective value and rechecks the target before
navigation. DesktopAdvisorChecks covers the first three option groups, stale
controls, grid and city navigation. The bundled handoff exercises multiplayer
options. Join (130), timer (132), password and configuration changes invalidate
an active recording if it cannot represent the operation. Replay evidence is
limited to the documented recording profiles.

The returned HOT game in the timer probe admits **Change timer…**. A custom
9-second request stays open, 113 seconds starts a new clock, cancellation
resumes the remaining time, and unlimited stops scheduling. The probe finishes
with classic save and end turn. This test does not claim an original reload
of its modified timer. Ordinary play denies the multiplayer cheat toggle. With
an explicit test host allowance, cancellation preserves the clock, confirmation
marks the game cheated and suspends the limit, and disabling restores the
113-second limit. Two protected participants still block it. The allowance is
a host input rechecked on confirmation, never inferred from an empty password,
a script grant or an editor session.

### Original menu observation

In the same Wine 11.0 installation as the [HOT exchange](#original-hotseat-interchange),
the first start stalled after the herald advisory. A new run (driver commands
018–043) loaded password-free fresh.hot as Rome at 4000 BC. CHEAT entries
including Toggle Cheat Mode were disabled, also after Ctrl+K. GAME allowed
Change Timer and disabled Join and Load. This supports the default on this
fixture. It neither proves the override unreachable nor identifies a positive
original trigger. S03's conditional input is qualified synthetically only.
No additional end-user bypass is supplied. The installation has no pristine
attestation. SHA-256 provenance for the external observation follows.

| Item | SHA-256 |
| --- | --- |
| Program | `edd3cead9eb76eeb49cb29a23029e7717807b626a1c88addf4c3432a21120c5c` |
| fresh.hot | `4ccf47ebc497750a8e1de0f02c1ad8b59996ea67c6e495f1bbdee10cd96c7af2` |
| Driver | `84ea09e4df7c3a9dd4d0088c469e07c0cae608f47235e40f5c01993f146b224e` |
| Concatenated ordered commands including first start | `1623acec22355657579d0e897e48fc7ef1ccb555701ff3f187855eb228f978e3` |
| CHEAT 029 | `38a8ac200d14c1f1dd8a85a5d8b6adf832b6583533984645b7c5b27e4f27795a` |
| GAME 033 | `a7e9dad89216a8b023f398a0b187ef4958a4f2558da0528b63ca10a633fc0237` |

## Desktop scheduling and content audit

The [effect stages](content/scenario-scripts.md) define invocation, terminal
command and settled global Turn for API 1. S02 retains nested dispatch and late
one-shot publication. V03 owns grant, government and Library continuation
without entering Lua recursively. See [graphical technology continuation](#scenario-task-resources-and-graphical-technology-continuation),
[combined cold loads](#combined-hotseat-rules-through-desktop-cold-loads) and
[turn subscription](#private-choice-and-next-turn-continuation).
ScenarioCases, ScenarioStepCases, ScenarioClientEffectsAndPrivacy,
RevocationAndRecipients and AdmissionAndBudget cover forged identities, stale
cursors, hidden reads, recipient checks, overflow and committed prefixes.
PlayerStepHandoffCases and [joint replay](#joint-player-and-scenario-operation-replay)
cover revoked bindings, pending commands and producer-free delivery.
[Declared package tasks](#declared-package-tasks-on-desktop) require new
approval on recovery. Missing or changed scripts cannot inherit authorization.
Classic saves without matching metadata do not resume tasks. Legacy coroutines
are never serialized. Editor-only descriptors confer no play authority.

For loose files, run `python3 tools/inventory_classic_text.py DIRECTORY`
with optional `--world FINAL.scn` and `--events EXPLICIT`. This name-only
preflight uses the compatibility inventory, reports unclassified and provisional
inputs, and does not select, read or redistribute their contents. ConversionCases,
CityContentCases, ClassicGameplayContentCases and PackLocaleAdmission exercise
conditional conversion, overflow, name cursors, duplicate preferences,
NoDefend and five-component precedence. NativeBriefingLocale, NativeCouncilLocale
and NativeEncyclopediaLocale exercise actual selected documents.

## Desktop forms, contextual help and map focus

The [bundled registry](content/bundled-classic.md#local-form-and-help-bindings)
supplies typed local forms with owner-constrained inputs, choices and defaults.
The `m5-forms2` run passed 126 entry and 67 cold checks. The graphics draft
showed the selected label and default without applying it. Join inherited the
leader and retained the accepted change through a later cancellation and cold
load. The bundled reader also rejects unknown default choices, wrong input
kinds and a length beyond the owning name limit. The first launch against an
outdated embedded catalog failed admission and was excluded. Rebuilding the
embedded resources produced the indexed runs.

The `m5-forms-edit` probe passed 4,746 checks. Selection help opened the
overview before selection. Action and trigger help used the captured sections
after deleting HELP.TXT. Reading help with a turn of 77 still in the draft
preserved it through Apply, Finish and the EVENTS file. The localized
HERALD.FRE warning and option text also survived source removal. The capture
test now checks all four new search/home records individually. Uncaptured
old archives and recorded absences do not read later files.

The `m5-views` advisor run passed 1,441 checks with the synthetic council video.
VIEW 302 enters inspection through the bound session. VIEW 301 uses U04
focusActive(1), including the existing contact continuation if needed.
Together they advanced the submission cursor twice. A pending tax choice
disabled focus. VIEW 328 closes the city and returns to the primary map without
submitting gameplay. The desktop has no secondary map windows. Local modes
exclude network chat (507). Its network delivery remains M6. These controls
and the [earlier navigation checks](#trigger-and-map-dispatch-review) cover
the game-facing effects independently of original key codes and geometry.

## Protected HOT restart controls

A follow-up isolated the origin of the world and the visible dialog input.
The [HOT record](validation/m5-hotseat-interchange-2026-12-11.json) pins the
two runs, separate driver, ordered actions, dialog captures, file hashes and
desktop receipts under `restartControls`. The installation and Wine 11.0
qualification limits are unchanged. Driver startup and unsuccessful captures
before command 136 do not count. The executable, game data, captures and test
inputs remain external.

| World | Original save and restart | Desktop file probe |
| --- | --- | --- |
| Desktop fresh.hot opened in the original | Set Password for Caesar, save pilot.hot, restart and load. Password Rejected. | Loaded, authenticated, saved and reached handoff 2. |
| New Hot Seat Game in the original, two humans | Set Password for Caesar, save local.hot, restart and load. Password Rejected. | Loaded, authenticated, saved and reached handoff 2. Another process did the same with this desktop resave. |

Both original saves were confirmed at 4000 BC. The SHA-256 of each file
before and after the original load matched. For each game the two original
dialogs identified Caesar. The driver sent the same four synthetic characters
and the rendered input regions matched pixel for pixel. The second world had
no desktop file in its creation or original restart path. The three desktop
processes each showed Caesar at turn 1 with 50 gold, saved before End Turn
and concealed the current view at the next handoff. Their output file hashes
are distinct. This establishes desktop continuation on these inputs and
reproduces an original-only failure. It does not identify a cause or qualify
protected round trips. No F06 or N01 change follows from this observation.
