# M5a desktop review ledger

**M5a implementation complete and ready for hands-on qualification.**
M5a-07 remains open. M6 is blocked. [Human review record](testing/m5a-review-record.md).
Desktop checked means a scoped cleanroom result on the cited builds. It does
not certify an unassisted run, all possible content or original-game parity. See the [delivery order](m5a-desktop.md#delivery-order),
[dialog variants](m5a-dialogs.md), [resource index](testing/m5a-dialog-index.md),
[commands](m5a-commands.md) and [playthroughs](testing/m5a-playability.md).
The tables track all rows from the specifications independently of the controls
an implementation registers. Open includes untested variants. A failed row
records an observed defect. Keep failures when adding a retest. Link each
result to its build, input, starting context, layout, actual outcome, state
and return point. Local denial remains required on peer-only rows.

## Deliverables

| ID | Deliverable | Status | Evidence / next check |
| --- | --- | --- | --- |
| M5a-01 | Illustrated title, setup and first turn | desktop checked | [Title and setup](#title-and-setup), ST01–15 below and [seeded comparison](#seeded-comparison). Independent play review remains in M5a-07. |
| M5a-02 | Graphical city and worker assignment | desktop checked | [City input](#city-input) and [worker exercise](#worker-exercise). Human play review remains in M5a-07. |
| M5a-03 | Complete city management | desktop checked | [City input](#city-input). [Details](#city-details) added. [Cycling](#worker-exercise) checked. [City unit orders](#city-unit-orders) checked. [Production](#production-chooser) and [transactions](#production-advice-and-transactions) checked. [City turn review](#city-turn-review) checked. [Wonder races](#wonder-races) checked. [Capture and capital](#capture-and-capital) checked. [Turn news](#turn-news) checked. [Hotseat input](#hotseat-city-management) checked. Independent play remains in M5a-07. |
| M5a-04 | Map, status and orders | desktop checked | [Turn layout](#turn-layout). [Coordinate orders](#coordinate-orders). [Stack and city orders](#stack-and-city-orders). [Paradrop](#paradrop). [Turn flow](#turn-flow). [Motion comparison](#motion-comparison). [Display layers](#display-layers). [Trade links](#trade-links). [Opponent pacing](#opponent-pacing). Independent play review remains in M5a-07. |
| M5a-05 | Complete dialog and report coverage | desktop checked | [Civilopedia](#civilopedia), [Throne room](#throne-room), [High Council](#high-council), [Spaceships](#spaceships) and [scores](#scores-and-retirement). All 164 case rows have dispositions. [Shared prompts](#shared-prompt-order) and [translations](#translated-menus) checked. [Resource dispositions](testing/m5a-dialog-index.md#desktop-dispositions) and [layout review](#layout-review). |
| M5a-06 | Complete menus and hotkeys | desktop checked | [Command state](#command-state) and [stack and city orders](#stack-and-city-orders) landed. [Bundled menus](#bundled-menus) checked. [Keyboard aliases](#keyboard-aliases), [editor keys](#cheat-and-editor-access-keys) and [shared letters](#shared-access-letters). [Minister routes](#minister-routes). [Additional actions](#supplemental-actions), [dynamic routes](#dynamic-menu-routes), [dismissal](#menu-dismissal). |
| M5a-07 | Desktop play review | open | [Automated opening](#automated-opening) and [established empire](#established-empire). [Six unassisted runs and six independent comparisons](testing/m5a-review-record.md) outstanding, including live sound and matched keyboard and mouse play. |

## Corrective Linux Release

The [Release record](validation/m5a-corrective.json) for `1c5d9bb3` pins the binaries,
content, inputs and receipts. These are scripted cleanroom results.
Prior results and manifests retain their original build scope. The
integrated build passed 3,326 native cases, 1,622 advisor checks,
5,204 editor checks, 416 bundled startup and restoration checks,
108 CPU presentation rows and 800 renderer checks including 100 warmed
replacements. The project graph, content, inventory and 119 Python
tests passed. The validation record separates these from earlier
frame sampling on the pre-replay build.

- **Timed saving and Ctrl+S.** The chooser now pauses dispatcher time
  for the authenticated owner while retaining the turn timer registration.
  A fractional-delay check covers elapsed time before the next tick.
  Real keyboard input at 800×600 and 1200×850 cancelled, tried to replace
  a directory, corrected the destination, saved and cold-loaded an
  unanswered question. The chooser preserved the caller and the timer.
  Single-player government and private scenario decisions continued once
  with matching world and random state. The private countdown resumed
  after authentication, expired over a report and concealed the outgoing
  seat before the next handoff. Both sizes passed 53 hotseat and 26
  single-player scenario checks apiece. The restored timers initially
  matched the saved values (113 and 111 seconds respectively), then
  counted down to 111 and 109 in the next samples.
- **Replay retest.** The first combined rule runs diverged after
  `city.prepare` at frame 184 (800) and 202 (1200). A selected city alone
  could not establish whether opening its report affected turn completion.
  [Replay version 41](replay-format.md#open-city-during-replay-version-41)
  preserves that distinction. Both rule branches now compare the final
  world after replay without the original storage. Earlier traces missing
  the window state remain historical. For each accepted run, the first
  two owners used version 34 and the last used version 41 with base 34.
- **Test interruptions.** Earlier attempts sampled unavailable commands,
  missed clicks during layout, waited for an already consumed choice in
  the driver or exceeded the short password setup timer under load.
  Drivers now wait for the caller and controls, including the return
  from the city panorama. Timed replay uses a one-minute setup seat
  before the two-minute scenario. Stale build-input checks were rerun.
  The record cites the successful attempts separately from the original
  replay failures.
- **Camera.** Nine cases at each size exercise local selection and foreign
  movement after panning, a comfortable view, independent disabled follow,
  no slide on a flat map, undisclosed movement, skipped pauses and reduced
  motion. Receipts record camera offsets as well as settled outcomes.
  A spent-unit click kept the active unit, camera and command unchanged.
  The separate city capture retest sampled 52 frames per Previous and
  Next click at each size. Each worker map changed directly between two
  images, with no intervening world map or blank frame.
- **Calendar.** The turn panel, advisor, power history and Save Game
  checks use custom labels and annual and monthly values −13, 0 and 12.
  The displayed monthly zero follows P04. F06 filename rules are separate.
- **Readiness.** The full graphics title and all nine digest-checked
  practice saves opened in separate processes. Wheel zoom changed the
  camera without changing the observed play state. Complete the
  [human review](testing/m5a-review-record.md) before closing M5a.

## Evidence reconciliation

The final local scan checked 2,965 references across 267 manifests,
including the 15 recorded exceptions below, with zero unexpected errors.

Run `python3 tools/check_m5a_evidence.py` from a workspace retaining the
local evidence. It reads the M5a JSON manifests under `docs/validation`,
checks file, receipt, report, capture and identity references with explicit
paths or recorded naming conventions, and exits nonzero on unexpected
changes. It does not verify standalone hashes without artifact locations,
replay the tests or establish visual quality.

The [reconciliation record](validation/m5a-reconciled.json) preserves
the historical references separately from the reruns. Of the twelve
reported receipts, ten had other bytes and both statusquo receipts were
missing. The targets runs reused the missions destinations for incite,
theft and poison. The targets receipts themselves verify. Grant and
monarch had changed fixtures. Searching local M5a receipts by digest
found none of the twelve originals. The unit orders driver now reserves
a new output directory before creating any artifacts.

The same audit found three earlier mode61 control identities displaced
by intro61. The original result summaries remain historical. Fresh binding,
hotseat owner and editor runs passed (5,204 editor checks). Linux XWayland
reruns of grant, incite, theft, poison, monarch and statusquo passed at
800×600 and 1200×850 under distinct `build/m5a/corrections/audit1-*`
directories. The record includes the Release assembly list digest,
fixture, driver, results and capture hashes. The initial scan of 266
manifests checked 2,695 references including 15 unavailable originals
with separate reruns. These are cleanroom results only.

## City cycling and spent units

On `03c3714e` at 800×600, Previous and Next exposed the world map for
three and four frames respectively. Keeping the outgoing report visible
still left an occasional blank worker map. Each report now holds its own
terrain image until replaced. The outgoing controls are inert while the
next owned city loads. The editor regression also checks that a change of
observer hides the report.

Scripted Linux XWayland retest at 800×600 and 1200×850 used the station
fixture and a local capture variant of `run_unit_orders_desktop.py`.
From Pine, Previous opened Hazel and Next returned to Pine. At 40 fps
the sampled terrain region contained only the two cities' images across
52 frames per click in both layouts. Local recordings and receipts are
under `build/m5a/flash/city800-stable800` and `city1200-stable1200`.
Desktop assembly list SHA-256 (sorted compact JSON)
`65db14971ac2e17f06fe9e9e9a4324b6e8b6ac99158198c41a0c40375c424ddb`.

Clicking a lone idle unit with no movement previously shifted the camera
and showed command resolution. The `--turn pair` desktop regression now
clicks the skipped unit, checks the movement-spent message, cursor,
unchanged camera, command ID and active unit, then continues the turn.
Stacks and units with orders still use the activation path.
Both sizes passed on the same build. City management also passed at
800×600 with 150% scaling after enlarging the virtual display to fit
the initial title window.

## Active unit visibility

The active unit now blinks over its tile, including a city. Each activation
starts visible. The hidden phase shows the city or terrain. Reduced motion
keeps a steady unit and focus marker. Ordinary city clicks still open the
city. The renderer uses the observed slot and token, leaving stack order,
inspection and movement commands unchanged.

Linux XWayland runs used a local variant of
`tools/dotnet/run_unit_orders_desktop.py` that captured seven frames after
activation. At 1200×850 the map click and stack choice showed the veteran
alternating with open terrain. At 800×600 the city case used Activate and
close on the local guard instead of the remote unit. The guard and shield
alternated with Hazel's buildings and flag. Both sequences had two distinct
frames. The local receipts are `build/m5a/blink/stack1200-b/receipt.json`
and `build/m5a/blink/city800-b/receipt.json` (desktop assembly list SHA-256
`263814a4421a87861e26a8397cc2aae10e8d9739251e21d72a60597a70673465`,
sorted compact JSON). These are scripted cleanroom observations.

The MV18 regression compares the two phases with static unit, empty tile
and city frames. It also switches the active member within a garrison.
The first matrix runs caught a missing active object count, an MV21
fixture measuring the wrong stack member and a reduced-motion comparison
against the animated frame. MV21 now activates the worker it measures.
The motion test compares against the steady marked unit. The CPU rerun
passed 31 boards. Offscreen EGL on Radeon 890M passed the stock, native
and classic matrices at 1× and 2×. The GPU run preceded the final
test-only changes to the reduced-motion and slot-reuse assertions.
Local reports under `build/m5a/blink/` have these SHA-256 digests.

- `matrix/matrix.json` — `58eac4ea09f77a91b78af894504e238c03f2c0c945fc1d8429cefaa110e43b64`
- `gpu/gpu-matrix.json` — `e9409dc8b7deb3fa9ca5eadde8b7c5f534bc98f9605c2df52c9fcc866fb3622c`

## Desktop artwork follow-up

[Linux run identities and results](validation/m5a-desktop-artwork.json)
cover the supplied atlas and the cleanroom desktop. Earlier captures below
retain their original scope.

- Setup uses 13 stage illustrations alongside the choice previews. The
  tribe and chosen leader variant supply the seal and introduction. Audiences
  use the recorded portrait. The foreign report decorates known treaties
  and only shows military counts disclosed by the report.
- The city dashboard, worked tiles, storage, rates and research status use
  resource symbols beside the figures. Attitudes and Top Five Cities use
  compact portraits. Coastal lots separate waterfront facilities from ordinary
  buildings. The gate accompanies the walls. The editor probe checked the
  gate and harbor placement with a constructed coastal report.
- Large advance and wonder views can use 58 named advances and 28 stills.
  Custom rules, renamed subjects and explicit icon overrides retain rule
  icons. The tree stays compact. Movies retain priority over stills.
- The ship diagram shows installed sections, available slots, new parts
  and capacity warnings. The flight view lights the engines. Arrival has
  a separate still. The editor adds icons beside scope labels and limits
  its tool cursor to Apply. Map targeting retains the existing cursors.
- Scripted desktop input covered setup and city play at 800×600 and
  1200×850, city fallback at 800×600, first assembly, rival reports,
  launch, arrival, audience, embassy, tax rates and research. Inspected captures
  included the small setup, both city sizes, fallback, both citizen
  reports, rates, assembly, capacity warnings, flight and arrival. The synthetic
  audience used a custom identity and showed the fallback cameo.
- The combined control run stopped after the editor report. Encyclopedia
  and advisor checks ran separately. The first advisor run expected the
  previous drawn face. The revised probe checks labeled compact portraits
  in both reports and independently checks wonder art. No gameplay code
  changed for this retest. Cursor hot spots across display scales and
  independent human play remain unqualified.

## City and throne artwork follow-up

[Graphics and input retests](validation/m5a-city-throne-art.json) cover
the supplied full atlas on Linux. The earlier screenshots and names below
describe the builds captured at the time.

- **P06.** The city heading and Info panel use the observing owner's tribe
  name. The desktop fixture showed Romans. With the atlas selected, the
  citizen row uses era, mood, alternating portraits and specialist roles.
  Happiness uses the compact set. City View layers houses, improvements,
  wonders and walls over the site and era background. Placement is local
  to the view and uses neither simulation nor presentation randomness.
  The cleanroom coastal fixture showed the palace, temple and library.
  The editor probe also checked the two ends of the wonder range.
- **P09.** The full room uses the atlas pieces for throne, dais, columns,
  arch, rug, braziers, tapestry and medallion. A finished room can show
  all seven ornaments. The drawn room and city fallback remain available
  without the package. Checked the mouse and keyboard upgrade routes at
  800×600 and 1200×850, including the saved result after each choice.
- **Runs.** City management passed 46 checks at each standard size, 47
  at 800×600 logical and 150% scale, and 46 without the graphics package
  at 1200×850. The first scaled display constrained the initial window.
  A larger virtual display allowed the intended resize. One decoration
  run tried to click the following research question before layout finished.
  Its repeat passed. The first panorama assertion compared images from
  different caches. Comparing against the view's source passed in the
  5,169-check editor run. The Civilopedia and throne run passed 282 checks.
  The combined build and test job stopped before producing a native report.
  The standalone native rerun passed 3,326 cases.
  These are cleanroom regressions. The [human review](testing/m5a-review-record.md)
  remains open.

## Layout review

The [baseline](#baseline) records the problems at entry. The comparisons
below are against repository references. Independent comparisons with a
player using the original are recorded separately when available.

- **Title and setup.** Compared with [F05 §2](algorithms/F05-game-setup-and-starting-positions.md#2-from-the-main-menu-to-a-new-world)
  and the [illustration brief](m5a-desktop.md#title-and-main-menu).
  The panorama frames the primary list. Size and world questions show
  alternatives together and the introduction identifies the chosen leader.
  Paths and optional setup are off the ordinary start route.
  [Seeded replay](#seeded-comparison) checks focus changes separately.
- **City.** Against [P06 §3 and Appendix D](algorithms/P06-city-interface.md#appendix-d-original-presentation-reference),
  citizens sit across the top, labor at left, output alongside,
  food and production at right, and improvements and unit details below.
  Detail tabs keep the radius and balances visible. Compare the
  [worker changes](#worker-exercise) and [fractional review](#visible-units-and-scaled-play).
- **Map.** Against [P01](algorithms/P01-map-projection-and-interaction.md#original-behavior-reference)
  and the [turn layout contract](m5a-desktop.md#turn-screen), orders act
  directly on the large map. Overview, economy and subject share the right
  column. A second actor stays visible during inspection. Log and tools
  expand on demand. [Gestures](#coordinate-orders), [layers](#display-layers)
  and [minimap](#minimap-navigation) exercise those regions.
- **Reports and decisions.** [P07](algorithms/P07-advisors-reports-and-history.md#report-information-and-actions)
  keeps city and unit lists actionable. [P08](algorithms/P08-civilopedia-and-technology-tree.md#encyclopedia-obligations)
  connects topics and prerequisites. [P09](algorithms/P09-council-and-throne-room.md#council-and-throne-obligations)
  separates speakers, advice and the throne scene. The [ship](#spaceships)
  shows assembly alongside figures and the eligible action. The shared
  frame and scrollable choices keep the decision with its subject.
  See [dialog results](#dialogs) for the separate nested and failure cases.
- **Input.** [P05](algorithms/P05-input-and-command-dispatch.md#desktop-menus-and-hotkeys)
  supplies ordering and admission. Nine classic groups remain the primary
  routes. More preserves additional actions. A conflicting authored hint
  remains secondary to the working shortcut. [Command routes](#command-routes)
  distinguish disabled local Chat from an absent binding.

## Dynamic menu routes

- [Private turns](#private-turns) cover inserted 1f2, password, roster,
  host-only timer, saved preferences and changed seats. [About](#about-and-credits)
  covers the disabled classic route and the separate local credits action.
- [Script controls](#follow-up-checks) separate player and declared scenario
  tasks. [Human control](#map-visibility-and-human-control) includes the
  [menu test](../tests/OpenCiv2.MapProbe/DesktopEditorControlChecks.cs)
  that cancels a pending pause, preserves the accepted advance and requests
  another pause. This timing case uses in-process input.
- [Save destinations](#file-selection), [alternate single-player save](#city-and-save-retest)
  and [alternate hotseat save](#alternate-hotseat-save) distinguish manual
  format choice from the additional command when destinations differ.
  The [additional actions](#supplemental-actions) depend on the selected
  city, unit and registered services. [Bindings](#command-state) cover
  stale targets without constructing the old button collections.

## Baseline

At `f3988a04`, [capture hashes](validation/m5a-baseline.json) identify
local artifacts under `build/m5a/baseline`. Both sizes are real client areas
on an isolated 1600×1050 KWin display. Use the Release desktop with
`--map-renderer cpu`, the listed atlas and font roots, separate storage and
read-only observation. For each view resize to 800×600 and 1200×850 at
scale 1. Files use the view name and client width. No original installation
was used. The comparison here is against the product specification.

- **launcher / choice** — Start with `--game new`, leave paths empty and
  click Set up game. The form places file and seed fields before the main
  choices. At minimum size the file actions fall below the fold. World size
  hides the alternatives in a collapsed selector.
- **rates / map** — Launch `--game loaded --load-save` with the listed
  bundled single-player save. Caesar, turn 1, 4000 BC. The pending tax
  decision scrolls past the bottom at minimum size. Escape returns to the
  map. The sidebar consumes 370 of 800 pixels, orders extend below the
  window and Rome is cut off at the right edge after resize.
- **city** — Click Manage selected city for Rome. The worker controls use
  coordinates. Production and information are on separate tabs and the
  minimum size clips the bottom of the list. There is no worker map.

These are scripted X11 regression observations. Audio output was unavailable.
They do not count toward live play, original comparisons or human review.

## Command state

The [command registry](../src/OpenCiv2.App/SinglePlayerView.Commands.cs)
owns actions and eligibility before buttons are created. Menus and direct keys
resolve the registered operation. The Linux Release [regressions](validation/m5a-commands.json)
ran with the baseline atlas and fonts on isolated Xwayland, using
`--advisor-ui-checks` and `--desktop-binding-checks`. Each build-input digest
hashes the assembly entry in its adjacent local identity file as sorted compact JSON.

- Hiding and relabeling Found did not change the authored menu. An older open
  menu rejected a changed cursor. The fresh route reached naming once.
  Two handoffs concealed the outgoing player and rejected stale choices.
- The initial runs exposed synthetic clicks on disabled Save during government
  and foreign decisions. Fixtures now register their native persistence
  capability and verify enabled Save before invoking it. The government fixture
  owns its own scenario continuation. These tests qualify the named fixtures
  only. The rerun passed 1,450 checks without council video.
- The [turn layout](#turn-layout) removes the old command banks. The later
  [command ledger](#command-routes) pairs the independent checklist with
  the bundled letters and input evidence for both local modes.

## Title and setup

[Release identities, reports and 25 capture hashes](validation/m5a-title.json)
cover the [title driver](../tools/dotnet/run_title_desktop.py) and eight
MapProbe runs. Native X11 input, isolated Xwayland, CPU rendering, bundled
English rules, no classic installation. Reproduce with the
[desktop driver instructions](testing/README.md). The two wizard runs share
settings. They use the normal clock seed and are not paired RNG comparisons.

- **Preview, 800×600.** Start with no saved graphics, reject empty folders,
  verify both packages and return to the title. Tools → Advanced launch
  rejects a missing game folder and returns to the title. A fourth process
  with a moved asset path shows Preview and the repair prompt in Settings.
- **Full graphics, 800×600 and 1200×850.** Enter selects the first row.
  Escape from size returns to title. Click Customize World, choose Custom,
  submit width 19, read the bounds error, go back and accept a preset.
  Continue through all five questions, choose Old and change civilization
  and city style with the keyboard. The introduction precedes a rendered
  turn-one decision. The first review exposed a clipped Advanced launch row,
  a landscape overpainting starting knowledge and an Escape failure. After
  spacing, clipping and focus fixes, the final run reached both first turns.
  Screenshots show all six rows, enabled utilities and four distinct atlas
  city styles. Pointer hover and keyboard focus can highlight different rows.
- **Regression coverage.** Bundled startup, resume and autosave, package
  editor and reopen, package startup and resume, and launch UI passed 570
  checks combined. These exercise controls and owners. The package tests
  do not establish visual acceptance of every briefing or file error.
- **Native follow-up.** Five F05 cases initially expected the old choice
  without a leader. The fixture now checks the female leader supplied by
  its rules. The Linux Release FoundationProbe rerun on SDK 11.0.101 passed
  all 3,323 cases. Local report `build/m5a/native-check.json` SHA-256
  `2838172cf6aee4075ce823d41ba284cd1daaac7d48cb230e941322df6155ab21`.
- **Open at that build.** Review all ST variants, original comparison and fractional scale.
  The stock package omits the opening movie. No skip or audio result is
  inferred. First-turn captures still show the old turn layout and decision
  panel. No independent human playability signoff is recorded.

## City input

[Release receipts and image hashes](validation/m5a-city-input.json) cover
1200×850 and 800×600 at 100% (26 each) and 800×600 logical at 150% (29) on isolated
Xwayland. Run the [city driver](testing/README.md) with the full atlas,
fonts and classic text, using the cleanroom generated M4 save and the
FoundationProbe city fixture. The installed files supply content only.
These are production desktop inputs and cleanroom state observations.

- Load, choose the first own city and inspect Native City, size five.
  The overview shows the work diamonds, faces, food 11/10, net shields
  +5, storage 8/60 and Phalanx 1/20 together. All 21 targets have area.
  An outside click submits nothing. Pan City View and press Escape to
  return without a new city revision. Close drops a draft rename and a
  submitted rename survives the next report.
- Remove a worker through its yield marker, use Space after the redraw,
  cycle the specialist through all three roles and restore the worker.
  Check manual production after all three automation modes. Decline then
  confirm both a sale and a purchase. Check the treasury, stock, facilities
  and second-sale lock. Idle inspection preserves revision. Close the city,
  save the settled game and exit.
- Initial checks exposed zero-width tile targets, a clipped Sell control
  and cut-off City View captions. The worker buttons now fill their diamonds,
  the list scrolls independently and the panorama fits the available height.
  A run overlapping formatting failed its source identity check and is
  excluded. [Earlier integration checks](validation/m5a-city-regressions.json)
  exercised bundled startup, seat handoffs and advisor controls before the
  panorama height fix. They do not qualify the final layout.
- Still open are edge and wrapped assignments, blocked terrain, long lists,
  alternate owners, delayed decisions, report return and live play review.
  The production chooser needs a review with the city retained behind it.

## City details

At the next increment the [three X11 exercises](validation/m5a-city-detail.json)
repeat City input on the same fixtures and window matrix. They add clicks
on Happiness, Map and Units & trade with unchanged city identity and revision,
and verify an illustration on each offered production option. There were
30 checks at each standard size and 32 at fractional scale.

- The size-five city has two admitted mood rows and no units. The first
  support view cropped the lower map at 800×600. After resizing the drawing
  to the available space, the whole world frame fits. The gold city ring
  is visible. The empty fixture cannot qualify supported unit markers.
- Change now retains the inert city behind the choice and pins the city
  name, size and stock while the illustrated list scrolls. Inspecting the
  full-size capture also exposed a console reply field in ordinary play.
  Move this to an explicit tools action during M5a-04.
- [Bundled and advisor checks](validation/m5a-panels-keys.json) passed
  165 bundled, two binding and 1,450 advisor checks. The bundled cases use
  routed control events for H/M/I and V, Right, Space under both local
  owners. Disabled city keys leave V inactive. The seat checks cover stale
  controls and private data. They do not replace physical keyboard review.
- The first full native run failed N04.native-codec-reports and
  P07.native-owner-codec-reports when display data changed record equality.
  The P06 query now follows the exact live report and reuses C04 and C05
  values captured during explicit preparation. The frozen save format stays
  intact. The P07 test restores the saved report, verifies no transient
  display state and opens it again to compare fresh details. No additional
  calculation runs while displaying the map. The focused rerun passed 138
  cases including both codecs. Linux SDK 11.0.101 Release FoundationProbe
  passed all 3,323 cases. Local `build/m5a/display-native.json` SHA-256
  `e9f8ddaf161a5a6e3e0ea29595ee892f69f3cc0d66c77a3638522429a18eacc3`.
  Later runs cover [units](#city-unit-orders), [long production](#production-chooser)
  and [ownership](#capture-and-capital). The mature empire still needs human review.

## Turn layout

Compared with the [turn screen requirements](m5a-desktop.md#turn-screen),
the old map lost space to a scrolling panel and repeated buttons. The new
map occupies the left pane through to the message strip. The right pane
keeps the overview, empire, selected subject and End turn in view. Log &
tools opens the roster, console, music and history separately. Invalid
native menus report the content error and offer explicitly labeled local
controls. The invalid catalog supplies no actions. Missing classic sections
remain diagnosed.

Use the [city driver](../tools/dotnet/run_city_management_desktop.py) with
the City input fixture and sizes above. Check the absence of the movement,
founding, city, work and save banks. Open City Report Options with Ctrl+E,
dismiss it with Escape, then open Game Options by pointer through the native
popup and dismiss it. Right-click the central city to inspect without opening
it. Right and Left in View must return to the starting square without changing
the gameplay revision. Enter opens the owned city. After management, close
the city and save with Ctrl+S.

The [desktop receipts](validation/m5a-turn-input.json) record 35 checks
each at 1200×850 and 800×600, then 36 at 800×600 with 150% scaling.
Reviewed the map images at all three sizes. The city's Phalanx and one
stored shield appear alongside terrain, treasury and Alphabet. For the later lower panel review see [visible units](#visible-units-and-scaled-play).
The separate active unit uses the space below the inspected tile. An earlier fractional run was rejected because driver sources
changed mid-run. Only the clean rerun counts.

- [Production input](validation/m5a-turn-generated.json) with installed
  content and the generated cylindrical owner reached naming via the
  command console, prepared the city, completed four human/AI rounds and
  wrote a settled classic save. The first typing attempt raced console
  expansion. The driver now waits for stable bounds. The naming capture
  caught a transition, so it cannot establish the finished prompt layout.
  This functional exercise does not qualify as a playthrough.
- [Hut decision](validation/m5a-turn-hut.json) used the MapProbe hut
  fixture and real Move and Save menus. Three processes compared the
  uninterrupted and resumed Monarchy choice, including world and random
  state equality. This fixture has a missing classic GAME section and
  exercised the supplemental menu with a visible diagnostic.
- [Desktop regressions](validation/m5a-turn-regression.json) passed 165
  bundled startup, 106 cold resume, 44 autosave and 1,449 advisor checks.
  The Found command now has no backing button. The obsolete relabeling
  check was removed, while the authored caption and stale route checks
  remain. Two binding handoffs rejected stale interaction. Authentication
  initially let unit follow overwrite the restored cursor. The corrected
  owner preserved its saved view, expired the clock and reached seat two.
  The editor rerun passed 4,735 checks after resolving the current menu again
  when a control transfer invalidated the old one.
  These Linux cleanroom runs supply no original-game observations.

## Coordinate orders

The [targeting checks](validation/m5a-targeting.json) use the generated
driver with the seed-99 cylindrical start, full graphics, installed text,
one round and `--gesture-width 800` or `1200`. Compare P01 §6–7 and
U04 coordinate orders. Early release and dragging must leave the actor,
command and revision unchanged. Hold for 400 ms, release and inspect the
gold route from (69, 15) to (67, 15). The first run exposed Escape clearing
the selection while leaving Goto armed. Recheck cancellation with Escape
and with Ctrl+E after Shift-press. Repeat Shift-press, release, then click
the target and check the position, one order completion and a stable
command correlation before ending the turn.

Both sizes passed nine checks. The reviewed captures keep the destination
and active Settlers coordinates distinct, with the cancellation hint on the
bottom strip. Each run saved the same classic bytes after one human/AI round.
This exercise covers an adjacent target in ordinary play.
The [post-change regressions](validation/m5a-targeting-regression.json) passed
1,449 advisor checks and two private handoffs.

The preview uses a U03 uniform-cost local estimate through explored terrain
within 22 steps. Unknown or more distant destinations may have only the
target marker. The preview cannot query the simulation or establish legality.
The actual step goes through the existing U04 command. Goto City (440)
remains a separate acceptance item.

## Stack and city orders

Compare MP03 and MP04 with U04. The [desktop driver](../tools/dotnet/run_unit_orders_desktop.py)
uses a native fixture with two similar Settlers at one location. Click the stack,
wake the fortified veteran and cancel. Reopen with **a**, select the veteran,
then reopen via the menu and cancel. Check the slot and token after each choice.
The illustrated rows pair each unit with its own Wake control.

Press **g**, check Juniper's pollution indicator, toggle Show all, cancel and
compare the unit list. Choose Juniper via the menu and save. A separate
MapProbe process restores the native save and checks the veteran's order,
destination, unchanged position and unspent movement. This differs from a
coordinate order, which takes its first step immediately.

The fixture has one owned destination in both lists. Domain, range, knowledge
and Airport filtering have separate U04 coverage. The fixture uses supplemental
menus with a missing classic menu resource. See the later [unit routes](#unit-orders),
[established empire](#established-empire) and [hotseat cities](#hotseat-city-management)
for their respective contexts.

Both [X11 runs](validation/m5a-orders.json) passed ten checks each at
800×600 and 1200×850. Both screenshots show distinct veteran and regular
rows, aligned Wake actions and readable destination coordinates. The
[regression run](validation/m5a-orders-regression.json) passed 1,449
advisor/menu checks, two private handoffs, bundled startup/resume/autosave
(165/106/44), hotseat authentication and timer expiry. The first classic
menu run caught Activate incorrectly disabled on a lone active unit. The
rerun checks dispatch once and leaves the early return to U04. All 87
focused U04 cases passed including `U04.goto-city-destinations`. Both
solutions passed formatting checks. These are cleanroom exercises.

## Paradrop

MP11 and 441 use P01, P05 and U05. In the authored native save, unit type
zero has the paradrop ability, range two and an airbase at (22, 20).
Use [the orders driver](../tools/dotnet/run_unit_orders_desktop.py) with
`--drop base`. Cancel with Escape, repeated **p** and the repeated menu item.
Hover and click the distant grassland, ocean and visible foreign occupant.
Check red invalid targets, specific refusals and unchanged units. Right-click
the legal target to center without entering View. Left-click to land once at
(24, 20) and inspect the map, selection and status. Repeat with `--drop field`
and `--drop moved` for origin refusals.

Opening the menu initially lost the targeting state before dispatch and
rearmed the cursor. The first landing capture also retained the old selection
and the last refusal. The revised checks verify both corrections. The
[run records](validation/m5a-paradrop.json) separate the earlier 3,324-case
native rerun for stack and city orders from the targeting runs. The first
native process was interrupted and its empty output was discarded as evidence.
The focused U05 rerun passed all 48 cases including capture and contact.
At 800×600 and 1200×850 each base run passed 21 checks and captures.
The moved and field variants passed two each at each size. The reviewed
screenshots show range and location in the status strip, including a gold
target for the legal tile. Stack selection (10) and coordinate orders (9)
also passed. [Menu and privacy checks](validation/m5a-paradrop-regression.json)
passed 1,449 advisor/menu checks, both concealed handoffs, authentication
and timer expiry. These are local cleanroom fixtures with supplemental menus.
The GAME PARADROPRULES and PARADROPTARGET variants have semantic refusal
coverage here. [Turn routes](#turn-routes) adds the menu letter. The
[U05 tests](../tests/OpenCiv2.FoundationCases/ParadropCases.cs) exercise
the AI announcement, and [native text cases](../tests/OpenCiv2.FoundationCases/NativeResearchInformationCases.cs)
check interpolation. These are supporting tests, separate from the MP11
desktop refusals and landing. They do not establish original localized
wording or an observed AI drop during independent play.

## Civilopedia

[Generated desktop runs](validation/m5a-navigation.json) use the same
seed-99 game as coordinate orders. At 800×600 and 1200×850, hover at
the right edge, open options during scrolling and check a stationary camera.
Double-click (67, 15) to open grassland with a shield (terrain slot 13).
The first attempt opened the correct page but Escape failed to dismiss it.
The revised page handles Escape before the search control. The reviewed
small layout shows the topic index, art, yields and description together.

Open Civilopedia → Advances (901), then Technology relationships. Follow
Radio from Advanced Flight and go Back. Both captures show the selected
advance, prerequisite and successor arrows, secondary requirements and local
knowledge. At the larger size the unlocked units also fit above the fold.
Close and repeat the drag, hold, Shift, cancellation and one-step order
checks. Both runs passed 12 checks and saved identical classic bytes after
one round. This covers the installed first advance menu via pointer.

[Desktop checks](validation/m5a-navigation-regression.json) cover 254
classic and native cases and assertions across the Civilopedia and related
screens. They include the category indexes, custom cycles, duplicate names
and edges, traversal in both directions, an omitted advance, an unlocked
unit and Back, failed refresh, pending research Help, stale callbacks and
preservation of world bytes and both random streams. The advisor and menu suite passed 1,449 checks and both hotseat
handoffs were concealed. Both solutions were formatted and verified for
the changed files. The fixtures use authored content. They do not qualify
every description, caller, resource
key or menu mnemonic. The map run covers cylindrical scrolling and one
authorized terrain double-click. See the later [flat bounds](#minimap-navigation),
[article navigation](#article-navigation) and [category keys](#civilopedia-access-keys).

## Turn flow

Space on the last actor originally left a misleading Ready for orders strip.
The desktop now returns exhausted or unavailable actors to F04 after playback.
F04 owns the prior input wait, city latch and phase end. The bundled test
exposed another issue when a console action restarted an existing wait.
A first flag-only guard also stalled Skip at both sizes. The corrected guard checks the F04 input kind and leaves idle waits alone. The advisor stale-control
and launch checks isolate their own submissions before automatic advancement.

[Desktop runs](validation/m5a-turn-flow.json) use real X11 input at 800×600
and 1200×850. Wait switched settlers, Skip returned to the first and a second
Skip reached the prompt. Always Wait and an opened Juniper city each prevented
automatic advancement. View Enter cleared the cue without ending the phase.
End Turn advanced. With Wait off, Skip automatically advanced exactly once,
restoring movement. A subsequent start in View without prior active input
waited. The generated route settled once, then advanced and yielded identical
SAV bytes across sizes. [Regressions](validation/m5a-turn-flow-regression.json)
include founding with the last bundled settler, managing the city, returning
to the end-of-turn prompt, preparing it once from the console and saving
a pending tax choice. These are local integration checks.

## Throne room

[Four X11 visits](validation/m5a-throne.json) use authored ordinary owners
with synthetic achievement conditions. These fixtures intentionally lack a
GAME menu section and exercise the supplemental menu. They do not qualify
the classic H shortcut. The first Escape failed after the popup took focus.
Posting focus after dismissal fixed it. Inspection now returns to the map.
End Turn awarded one choice. At 800×600 the pointer raised the arch or
added steps. At 1200×850 Tab moved the highlight and Enter raised the floor
or added the sunburst. I inspected the rendered before, award and after
views. Each save restored in a separate probe process with one progress
increment, one selected change and the other levels and flags unchanged.

[Desktop regressions](validation/m5a-throne-regression.json) include interruption
before and after reply, decline, native authored text, comparison of resumed
and uninterrupted world and random state, inspection and hotseat timer expiry.
These checks use the private P09 snapshot and original vector artwork.
The [preceding turn build](validation/m5a-turn-flow.json) also passed 3,324
native cases. Neither run is an independent original-game observation.

## High Council

The first 800×600 run lost the Close button below a blank missing-video
player. The fallback now collapses it. The city driver also assumed Enter
would immediately inspect while waiting. It now verifies clearing the wait
first. [Both X11 sizes](validation/m5a-council.json) passed 48 checks each.
In a loaded classic-content fixture the menu opened the five portraits.
I inspected the visible captions and speaker highlight. Selecting Science
and continuing to the Economic response left the command intact. Replay
returned to the first caption. All five opinions, dismissal, Ctrl+Shift+T
in ordinary play, Shift+H inspection, Escape and the subsequent city inputs
worked. Both saves match. These are cleanroom runs.

[1,492 advisor checks](validation/m5a-council-regression.json) include the
restored invitation, stock summaries, classic and native replies, no rerolls,
skip, replay and timed private concealment. The local synthetic four-frame
fixture has SHA-256
`6b2aeef68919054e40f73dbe5c9d988e63050cba6bfe491223ffe3438bd57f47`.
It does not qualify original footage.

The [ordinary shortcut retest](validation/m5a-council-preview.json) passed
48 checks at 800×600. The [preview and seat checks](validation/m5a-preview-regression.json)
exercise Ctrl+Shift+T with cheat enabled in an authored single-player owner,
the domestic and other opinion limits, late-era advice, anarchy and reset.
The preview uses a private deterministic stream for draft response branches.
Restoring actual advice left the pending native save byte-identical and did
not advance the session presentation stream. Opening the next meeting
without Shift did not inherit preview intent. This is rendered control-test
evidence, separate from the X11 ordinary shortcut. I checked the revised
Preview heading after an earlier capture showed the underlying category.

## Spaceships

The [desktop runs](validation/m5a-ship.json) use authored ordinary native
saves with the bundled atlas. Run `run_unit_orders_desktop.py --ship` with
`disabled`, `empty`, `solo` and `fleet` at both review widths. Bloodlust
blocks F12. The empty message returns to play. Escape leaves the ordered
chooser. The six rival reports each omit a different part. Counts remain raw
while unsupported fittings are red. Only the ready local ship has Launch.
F12 while inspecting preserves the same interaction. Launch opens its own
private presentation. Continue with no video returns to the ship in flight.
Close and inspect again to compare the full report, then save and check the
arrival year in a separate process. These fixtures have no classic GAME
menu resource and exercise the supplemental menu and keyboard routes.

The [control checks](validation/m5a-ship-regression.json) include a degenerate
engine drawing which fails initialization before the graphical report. The
text path retains the over-limit marker, Fusion and explicit confirmation.
Declining leaves the ship unlaunched. Accepting once preserves the in-flight
description at year equality. The first restored launch check tried to
confirm a graphical launch twice. Its retest distinguishes direct graphical
launch and the separate text confirmation, then checks the report on return.
Both sizes saved byte-identical engine payloads within each launch profile.
The complete containers differ, including their temporary resource roots.
Passed 140 launch and 1,505 advisor checks with synthetic video, two concealed
handoffs, private timer expiry and 3,324 native cases.

### Travel checks

[Eight X11 runs](validation/m5a-travel.json) repeat the four profiles at
both sizes with the bundled World menu. The solo and fleet saves exercise
606, Alt+W then S and F12. Cancel preserves the owner list. The earlier
movie fixture had zero travel cost. At stock paradigm 75 the ready ship
shows 15.6 years and 100% success. The driver checks V07 §§2–3 separately
for every missing part, the AI module cap, a Fusion rival, raw population,
support, energy, weighted mass, fuel, thrust, flight penalty and success.
Excess counts carry the structural asterisk and red warning together.
The in-flight state reopens, and separate-process verification checks the
arrival year. Engine payloads match between sizes for each launch profile.

[Control checks](validation/m5a-travel-controls.json) passed 147 launch
checks including a real vector initialization failure at each size.
The fault is injected in the desktop control probe. It exercises both
confirmation replies and equality at the arrival year. The production
desktop run checks suppression of a second window. Both format checks,
Release build, 110 focused V07/P07/V08 checks, private binding and owner
checks passed. These calculations are specification comparisons.

### City production and assembly

[Fourteen desktop runs](validation/m5a-parts.json) start from authored city
production in ordinary native saves. At each width run `--ship first`,
`engine`, `fuel`, `habitat`, `life`, `solar` and `maxed`. End the turn and
choose research when asked. The initial driver assumed research always
preceded the build. A later run overlapped formatting and correctly failed
source validation. The recorded reruns use the actual interaction order
and matching source hashes.

The first structure creates a ship. Component and module choices show raw
counts against the production maxima. Selecting a full subtype retains the
warning and permits reselection. The F04 report highlights additions in
gold, shows the installed count and returns to play. Each report differed
from its pre-upkeep counts by exactly the selected part. Reopening via F12
preserved the counts. The fully built ship rejected another module. The
latest research recommendation occupied the strip, and Log & tools showed
Juniper's earlier production failure above the city list. Escape returned
to play. [Regression checks](validation/m5a-parts-regression.json) cover the
launch controls, advisors, handoffs and private expiry. These tests use the
authored profile's placeholder names for rules and advances.

### Automatic launch

[Eight desktop runs](validation/m5a-auto-launch.json) cover `--ship automatic`,
`pending`, `solo` and `solar` at both widths. An initial attempt had more
modules than the AI limit. The final authored rival builds its missing
solar array during city processing. Its existing launch mutation leads
directly to the private presentation and then its own read-only report.
No manual launch effect fires. Continue, answer research and inspect again
to verify the same ship and arrival. A separate fixture resumes a negative
request retained in the native desktop view. The local and production
controls still launch once or install one part respectively.

One driver saw outgoing buttons after the interaction ended. It now waits
for a current interaction identity. An early range check changed private
saved inputs during restoration. Validation now occurs at dispatch.
[Regression results](validation/m5a-auto-launch-regression.json) include
authentication, expiry, handoffs and the launch video checks. The latter
interrupt playback with Skip, reject a late frame, replay and continue
during playback without a second launch. Synthetic media qualifies control
flow only. Independent comparison remains open.

## Arrival, loss and endings

[Twelve desktop runs](validation/m5a-endings.json) used ordinary authored
native fixtures in fresh processes at 800×600 and 1200×850. Run the order
driver with `--ship arrival` or `rival` to cross the arrival year. The rival
path includes the dated landing notice. Both select the expected ending,
with launch and arrival dates, 30,000 people and ruler. Defeat and conquest
use scheduled outcomes (`defeat`, `conquest`). Missing movies leave original
illustrations, with portraits keyed by the recorded indices for the three
conquered peoples. An early version repeated the names below the portraits.
The retest shows each name and date once. Continue reached the scheduled
power history in all four cases. The fixtures are already scored and have
no completed history samples. They do not qualify the graph or scoring.

For `recall` and `destroy`, open F12 before capturing the capital. The
first attempt tried to move from View with no active unit. Acknowledge
the wait, select the unit, refuse the emissary on activation, then capture
and dismiss the city report. The first native regression caught a date prefix added outside the stock
formatter. Custom scenario messages now pass through unchanged. The dated
stock log distinguishes a returning ship
from destruction. The selector then reports no ships in either case.

[Control regressions](validation/m5a-endings-regression.json) cover 154 ending
checks including classic and native narrative substitutions, missing media,
decoder failure, Skip, late frames, replay and continuation. They also cover
launch controls, advisors, handoffs and timer expiry. Illustrations and
medallions are original work. No original-game observation is claimed.

## Scores and retirement

The order driver uses disposable native owners and authored GAME title
tables. [Window checks](validation/m5a-score.json) record the fixture and
build identities, prepared report values and image hashes for each width.
The sparse fixture omits the classic menu resource. These are X11 keyboard
and pointer checks of production views, separate from a full menu sweep.

- Run `--ship score` for live F9 components, deductions, excluded in-flight
  points and rating. `locked` and `low` show the prior scoring notice,
  gender-specific title ladders at ranks 24 and 1 and a dated history plot.
  The check compares each of 15 values per series with the fixture, including
  a lost civilization. Ordinary Hall visits expose Close alone. The first
  single-column ladder scrolled the achieved title out of view on focus.
  The compact retest shows the whole ladder in two columns.
- `retire` and `quit` cancel then confirm Ctrl+R and Ctrl+Q. Only retirement
  visits history, final score, rating and Hall, including reset and reinsertion.
  The first attempt left a stopped map because the movement completion
  replaced the closure effect. The desktop now follows successful round
  closure and both tests return to setup without offering the closed game.
- `warning`, `scheduled`, `limit`, `victory` and `loss` use an authored
  annual calendar. Advance through the year warning, 2020 retirement, turn
  limit warning or expiry with one objective and different thresholds.
  The first driver read a stale choice while the interaction changed. The
  retest waits for a new interaction. Keep Playing in 2020 locks the score.
  Expiry in 1900, including a marked cheated defeat, resumes without that
  question or lock as specified in V08 §6. Reopen F9 to check the distinction.

[Control regressions](validation/m5a-score-regression.json) also cover
endings, launch, bindings, hotseat ownership and advisors. Independent
play review, hotseat departure and application-close comparisons remain
separate. No original-game results are inferred from the fixtures.

## World reports

[Two window runs](validation/m5a-world.json) load the city fixture with
classic local content. Run the city management driver with `--reports`.
F7 opens the empty Wonders report, F8 ranks three cities including tied
scores and F11 displays all thirteen demographic rows. Escape originally
left F7 open. Moving focus alone failed the same check. With window key
handling for an unobstructed report, Escape returns to the map after
each one. City management continues normally and both 43-check runs
produce identical saves.

The first compact layout showed three whole metrics. The revised table
fits all thirteen with units and a dash for undisclosed leaders. The
city ranking uses size-based landscape illustrations, faces with counts
and wonder symbols. The first draft repeated scores below each heading.
The retest has one rank per city and preserves the owner-only city button.
[Advisor controls](validation/m5a-world-regression.json) include classic
and native prepared reports with a custom named wonder and a destroyed
wonder in separate eras. The sparse input exercises numbered era
fallbacks. For the named era and cityless variants see [Historian and report variants](#historian-and-report-variants). See [Shift menu previews](#shift-menu-previews). Independent play review remains separate.

## Historian and report variants

The earlier periodic report always used wealth. P07 permits different stock
flavor choices. The local implementation ranks wealth, units, known advances,
happiness or city sizes using retained values. It selects the topic from
the existing F04 scheduling draw modulo five and an author by turn, without
advancing gameplay or presentation randomness. Ranking precedes disclosure.
The native P07 historian case prepares all five with controlled deadlines,
tests last-equal priority and preserves the original contact and difficulty
checks. It also resumes the same question twice before acknowledgement.
This is a local selection policy, without a claim of matching original draws.

[Scheduled runs](validation/m5a-historian.json) use `--ship chronicle` on
the order driver. At each size F7 rendered the authored second era and
a destroyed wonder. The first rendering showed poor contrast in the toolbar.
With the lighter background, close F7, end turn and read the authored
historian and topic. The local entry is second. Rank one stays hidden.
Continue restores playable turn 61. The selected report and dates come
from the authored save, not an independent observation.

[Cityless runs](validation/m5a-cityless.json) use the generated seed 99
fixture and `--gesture-width` before founding. The first assertion incorrectly
expected zero population. V02 defines a minimum of one population unit,
so the corrected F11 check requires 10,000 people, no owned cities and
all thirteen metrics. Close with Escape, inspect terrain and research,
exercise movement and finish the round at both sizes.

An intermediate build raced the formatter and failed source identity
validation on ScoreView. Both window runs above used a fresh build after
that edit. The native run checked the same behavior before final whitespace
formatting. No stale window receipt was accepted.

## Shift menu previews

[Desktop captures and checks](validation/m5a-previews.json) cover 50 checks
each at 800×600 and 1200×850 on a loaded single-player game. Shift-click
602 first gave the ordinary report. After confirming 701, Shift-click
602 played the defeat movie, 603 showed an empty conquest record, 605
showed Japanese arrival and 606 Roman arrival. We cancelled 601, reopened
it and played the Pyramids movie. Shift-click 500 reached council preview
and actual advice. Play returned to city management with the same turn,
active units and treasury. Saves matched across sizes. These previews
invoke presentation only. The first conquest trial rejected missing
history. Previews now omit classic text requiring absent history or
advances and long ending captions scroll. Two runs that overlapped a
probe rebuild failed identity checks and were discarded.

[Regression results](validation/m5a-previews-regression.json) include
3,324 native cases, endings, advisors, bindings and private owner checks.
This is cleanroom integration evidence.

## Bundled menus

The exact shipped menu and built-in presentation use nine P05 groups.
A valid custom tree retains authored labels, order and repeated actions
with a separate Commands submenu. Host action validation still runs first.
[Control checks](validation/m5a-bundled-menus-regression.json) compare
the ordered IDs and separators against a separate expectation, including
1f2 only on hotseat. Startup, resume and autosave passed 168, 106 and
44 checks. The 1,510 advisor checks include the updated underlined More
caption, preserved custom labels, stale context rejection and restored
content. Bindings and owner privacy passed separately.

[Bundled X11 runs](validation/m5a-bundled-menus.json) opened all nine
popups and took 27 routes per size at 800×600 and 1200×850. After the
initial tutorial, pointer activation, direct keys and Alt plus group
and item mnemonics opened the expected reports for 501, 502, 504–506,
508, 601, 602 and 605. Escape cleared the report each time. This start
has settlers and no cities. Populated reports, child decisions and
independent comparisons need separate evidence. The initial captures
showed inapplicable settler orders and an empty Game separator gap.
The first attempt waited on tutorial input and a later capture failed
to select a popup. Only the rerun using owned popup windows is counted.

## Order menu context

[Restored X11 runs](validation/m5a-order-menus.json) at both sizes
compared the Orders popups before the stack and paradrop exercises.
An owned settler had Build City and Automate, without Fortify, Pillage
or Unload. The separate attack-role fixture with the paradrop ability
had Fortify and Paradrop, no settler-only actions, and disabled Road
and Unload. The earlier drop fixture deliberately gives a settler the
ability and cannot establish the second role. Opening and closing the
menus preserved the active unit and submission. Both stack orders
round-tripped. The targeting runs cancelled and completed one drop.
Early trials found only More for empty captured MENU. The desktop now
identifies the missing section and supplies the absent groups from
owned captions. Partial resources retain their captured groups.

[Regressions](validation/m5a-order-menus-regression.json) exercise live
Radio, Construction, road and Railroad changes, restoration of the
original road caption and a single lowercase r submission. The hotseat
credits test previously selected the first matching route. It now checks
that About is disabled and supplemental credits remain usable until
expiry. These are display and routing checks. Eligibility still depends
on the live command checks. For subsequent outcomes see [work orders](#work-orders).

## Current-game Load

[Restored desktop exercises](validation/m5a-load.json) at 800×600 and
1200×850 used Ctrl+L, Escape and Game → Load. Cancelling preserved
the original observation. A truncated save, unsupported version marker,
hotseat header and a .sav path without a classic folder produced four
distinct messages in the picker. Rejected inputs and the saved position
remained byte-identical. Returning after these errors preserved play.
The header and missing-folder cases are synthetic rejection tests.

Loading the initial native stack fixture removed the veteran's city order.
Loading the saved position restored it, the active unit, research, turn
and civilization. F2 opened Defense and Escape returned. The first trial
incorrectly expected a different runtime ID. The final checks compare
the two positions because native snapshots retain identity.

[Control regressions](validation/m5a-load-regression.json) cover bundled
startup, resume, autosave, advisors, bindings and hotseat privacy.
See [file selection](#file-selection) for the later system chooser review.
Independent comparison remains open.

## Save destinations

[Native X11 exercises](validation/m5a-save-native.json) at both sizes
cancelled Ctrl+S and uppercase S, used Game → Save game to try a directory
as a destination, declined replacement and then confirmed it. A fresh probe
loaded the chosen game and checked the veteran's order. Quick save still
used Single-Loaded.oc2save and preserved the chosen file. Ctrl+L restored
the ordered unit.

[Classic city runs](validation/m5a-save-classic.json) at both sizes saved
Loaded.SAV from the chooser, then switched to native and checked the
desktop envelope and unchanged SAV. The two SAV outputs matched. Earlier
test attempts used incorrect field IDs and timed out. Only completed reruns
are counted. This compares cleanroom outputs, without an original-game run.

[Regressions](validation/m5a-save-regression.json) cover both local modes
in shared storage with an unanswered tax decision, chosen and default files,
cold resume and autosave (180, 125 and 52 checks). The 1,518 advisor checks
include scenario monthly filenames for negative, zero and positive years.
The earlier unrebuilt probe run after a formatting failure is excluded.
The later [file selection](#file-selection) checks cover folder cancellation.
Independent usability review remains open.
No change to protected classic HOT qualification.

## Find city

[Desktop runs](validation/m5a-find.json) used the existing classic input
fixture at 800×600 and 1200×850. Each recorded 42 checks including Shift+C,
an empty filter with disabled actions, Escape, Kingdom → Find City, a partial
name, centering, opening with Ctrl+Enter or the button and returning to play.
Both SAV files matched the preceding save runs byte for byte.

[Desktop probes](validation/m5a-find-regression.json) include 1,534 advisor
checks. Both profiles tested a second same-name row with distinct coordinates
(synthetic list fixture only), transfer of the real city, centering permission,
loss of knowledge and retry. After scoring, opening the foreign city shows
a private, read-only visit. Its report stays outside owned-city queries.
An early capture scrolled the heading out of view. After pinning the heading
and action, both compact captures show output, stores, production and Close.
An interrupted earlier probe is excluded. Bundled save, resume and autosave
and private handoff checks passed. These are cleanroom observations.

## Music

[Game → Pick Music](validation/m5a-music.json) used X11 input at both
sizes in newly generated bundled games. End selected track 12 from 2.
Enter requested playback. Tab, Space, Stop and Play exercised the buttons
before Escape returned to the same gameplay revision. The earlier runs
exposed lost focus after native popup dismissal and after Stop disabled the
focused control. The final captures show the last track, unavailable audio
diagnostic and stopped state. The virtual desktop had no working sound
output. A transient playing message records a request, not audible output.
Each run continued into 27 report routes.

[Controlled output](validation/m5a-music-regression.json) checks switching,
cancellation, unavailable explicit scenario track 99, manual recovery,
preference gating, foreground interruption, hotseat authentication and
unchanged gameplay and cosmetic random streams. Bundled tracks 2 and 12
decoded to a silent sink. Speaker review remains part of play review.

## Options and privacy

[Four X11 runs](validation/m5a-option-turns.json) at 800×600 and 1200×850
started with the opposite Always Wait setting. Ctrl+O, toggle and Cancel
kept the old value. The menu, toggle and Apply changed it. Skipping the
last unit then advanced automatically or held at end of turn as selected.
[City input](validation/m5a-option-city.json) checked the grouped message
options and Escape at 800×600. A stale-source rejection during receipt
collection was excluded and the complete run repeated.

[Hotseat probes](validation/m5a-options-regression.json) checked the current
leader, live roster and settings on both sides of a handoff. The third human
and accepted name survived cold resume. A cancelled draft left movement
unchanged. Accepted production and movement multipliers persisted. Entry,
resume and autosave passed 190, 134 and 52 checks. The generated non-host
fixture rejected the timer action. The separate restored fixture explicitly
sets host authority and one local connection. The chooser rejected 9 and
3,601 seconds, accepted 113, suspended and resumed on cancel and cleared
the deadline for unlimited play. Separate dispatcher and restored-owner
runs exercised expiry, concealment and the next seat. Peer voting remains
in M6. Hotseat framing was reviewed on the private prompt and handoff,
including the high-contrast Cancel loading button. The later [private turns](#private-turns) cover the menu routes.
Extended unassisted hotseat review remains open.

## City notifications and cargo

The first restored notification check selected a historical completion from
before the save. A second, distinct production at Juniper now tests new
publication after restoration. [Desktop probes](validation/m5a-notice-regression.json)
toggle improvement reports and city zoom independently, check authored text
exactly once or suppressed, open the live city and return to the log. Repaint
left the world and both random streams unchanged. Old history without a live
target stays readable. A superseded button submitted nothing. The inspected
1000×800 capture was `build/m5a/ship-regnotice7/notice-visit.png`
(SHA-256 `9c991152ffb47cdce02ecea2751362a462cf71df560dd57fb90f74abd439c252`).

[Six production X11 runs](validation/m5a-cargo.json) at 800×600 and
1200×850 checked paired cargo and report choices, a demand and supply
list, Food with no other available supply, Choose again and the final load.
The zoom action survived the intervening research decision, opened Juniper
and returned to play one turn later. With zoom suppressed the mandatory
cargo choice remained and ordinary confirmation returned to play. Early
runs stalled at research and then used pre-layout Close bounds. The recorded
runs answer the decision and use the settled button. These are cleanroom
fixtures with synthetic rule names and no independent classic observation.

The first native pass failed F04.city-presentation-famine-maintenance
because the new publication path bypassed a wrapped notification failure.
The corrected version uses the same callback for both kinds of notice.
All five F04 city-presentation cases and all 3,324 native cases passed
(`build/m5a/notice3-native.json`, SHA-256
`cfab9a366043a118ec8b75a2528e4f1ec856e39468d2d7fd74dd775e765ee7ab`). A stale build rejected after formatting was excluded.
The final desktop build passed 1,553 advisor checks, two private handoffs
and restored hotseat authentication and expiry.

## Domestic advisors

[Loaded desktop runs](validation/m5a-domestic.json) passed 51 checks each
at 800×600 and 1200×850. F4, F1 and F5 opened aligned city reports.
Selecting Managed City, assigning an entertainer and changing Phalanx to
Settlers returned to updated rows with the correct mood, specialists,
art and shield costs. Selling, buying, finding the city and saving still
worked. The resulting SAVs matched byte for byte. A trial run rejected
during a concurrent source edit was excluded.

[Native fixture runs](validation/m5a-trade.json) at both sizes exercised a
city in civil disorder. Opening Juniper from F4 and removing a worker
updated the citizen groups on return. Supply search showed the local
supply and demand together and only the disclosed foreign demand, then
an empty result, retry and return to Trade. An unnamed foreign city
initially produced an invalid choice. It now has a nonempty fallback
label. Search results use the original disclosed roster.

[Desktop regressions](validation/m5a-domestic-regression.json) check
matching totals, duplicate names, private handoffs and the bottom of a
50-city descending filtered list after a production edit. A missing Trade
advance originally let the input loop progress an extra command. The
search now holds its completion boundary, explains the prerequisite and
restores the report without repeating its calculations. 95 focused C07
and P07 cases passed locally. This is cleanroom integration evidence.

## Science and research

[Four desktop runs](validation/m5a-research.json) at 800×600 and 1200×850
used a restored custom technology list. F6 showed the known advances,
categories and discovery cues without a target. Research goals opened unit
and improvement lists and prerequisite help, then showed the route to
Advance 12. Returning preserved the prepared science report. At turn end
the chooser recommended Advance 47 with its unlock. Help and Goal returned
to the same decision. Selecting Advance 12 gave 2/10 beakers and a five-turn
estimate in F6. With ordinary advances known the fourth future level was
offered and selected. Inspected both chooser sizes, path and active grid.

The first nested Escape stopped the round and returned to the title. The
round hosts now distinguish participant dismissal of a child question from
stop and timeout. [Six cargo reruns](validation/m5a-cargo-dismiss.json) also
checked that mandatory selection remains open and backing out of a report
or confirmation returns to cargo before continuing play.
[Advisor and privacy probes](validation/m5a-research-regression.json) passed
1,564 advisor checks including forced research, pending native restore and
report return, both handoffs and timed private expiry. Native suite passed
3,324 cases (local research-native.json SHA-256
`ba4869d95a6de0a75da53d00ef9f898fe59f2974b6d93373fc4d6eeba53dbac0`). For the later theft and exhausted goal tests see
[follow-up checks](#follow-up-checks).

## Defense and casualties

[Six desktop runs](validation/m5a-defense.json) used authored loaded games
at 800×600 and 1200×850. F2 showed active and planned counts, combat
statistics and unit art. Switching to losses showed the player's 12 losses
and an embassy rival's 7, then returned to the same unit list. Ctrl+D
showed 24 dated events, newest first. Scrolling to the oldest and choosing
Locate centered (6,6). Reopening preserved the records. A separate empty
history had no location actions. The first idle fixture advanced into
research before F2, so the rerun used Wait to hold the turn.

A separate encounter began with one active Unit 22 and no losses. Moving
east against the prepared defender removed it from active forces, added
one loss and recorded the opponent at (16,16) in year −25. Inspected
the columns, timeline and live loss at both sizes. [Report regressions](validation/m5a-defense-regression.json)
include sorted ring navigation, stale activation, report equivalence,
private expiry and handoffs. These are cleanroom exercises.

## Foreign Minister and intelligence

[Eight F3 runs](validation/m5a-foreign.json) at both window sizes used
authored native scenario text with deliberately long replacement strings.
After correcting the cityless fixture's owner format and waiting for layout,
the desktop showed rank, reputation, Help and the available leaders.
The embassy identified Morgan and 321 gold. Selecting Pine Hill showed the
disclosed wonder project inside the same decision. The list follows P07 §9
and confers no city management rights. Browsing advances and returning
preserved the prepared facts. Back from the second attitude chooser kept
focus on that rival. Separate runs verified a hidden 19,753 treasury, no
eligible rival and the S02 negotiation veto (PEACENOBETRAY). Inspected
contact, intelligence, city, attitude, advance and denial captures.

The first hotseat check incorrectly expected visible starts to admit the
other seat during movement. Only the active player belongs to the live
human mask there. [Desktop probes](validation/m5a-foreign-regression.json)
verified that exclusion and, with an explicitly authored two-human mask,
admission through visible starts or Chieftain. They also cover AI contact,
directed attitudes, veto before contact, authenticated resume, city and
advance browsing without new appraisal, and restored world and RNG equality.
Native suite passed 3,324 cases (local foreign-native.json
SHA-256 `e89f95e610a0701e97b46295f858c658db957ef7f2fed61be52df377f554ddbe`).
These exercises are independent of the remaining negotiation cases.

## Audiences and favors

[Ten X11 runs](validation/m5a-audience.json) at both sizes used the native
scenario text fixtures. The meeting shows a cameo, speaker, agreement,
attitude, patience derived from V05, recent private statements and actual
proposals. The first capture exposed a blank nation, clipped meter and a
second cancellation control. Inspected the revised audience, offers,
responses, embassy follow-up and return to play. The gift route backed out
of an amount, then gave 50 of 200 gold. The first patience test assumed
cancellation counted against patience. V05 refunds the request. The retest
checked that refund and requested aid, reaching the limit immediately. The
farewell and refusal were in the log and the same turn resumed with 200.

In three other positions, backing out of the target picker returned to the
favor menu. Accepting the 50 gold price against Silver Coast resulted in
war, 950 gold at home and 350 at the embassy. Decline and an existing
alliance left peaceable relations and balances of 1,000 and 300.
[Desktop probes](validation/m5a-audience-regression.json) covered private
restore at the gift and map decisions, one transfer in both treasuries,
herald playback, handoffs and expiry. Native suite passed 3,324
cases (local talk-native.json SHA-256
`627c361fd35616691500871f3894e7d0766e68f9926bf4f6bab5b6d9f1d86523`). No independent original observation.

## Technology and military gifts

[Twenty X11 runs](validation/m5a-exchange.json) exercised ten F3 routes
at each size. The authored test pack uses diagnostic strings and lacks
full Civilopedia data. Its original blank help panel also lost Escape.
Inspected the revised offer, rule-derived reference and return to the
same pending question. In F6 and the F3 embassy, exchange gave the
player Advance 13 and Cedar Union Advance 12. Sale took 1,000 of 1,200
gold. Both refusals kept the original holdings. A large gap yielded
Advance 23 as a gift. Identical knowledge produced the unavailable notice.

Giving Advance 12 updated the embassy. The first military fixture had
insufficient research. With equal counts, acceptance removed one unit
from the donor, while inadequate strength and an empty city removed none.
Inspected the city and unit choices and outcomes. The
[1,573 advisor checks and privacy probes](validation/m5a-exchange-regression.json)
include rejection of an unlisted amount before saving and resuming the
valid gold gift. Native suite passed 3,324 cases (local
exchange-native.json SHA-256 `eb0dfccaa69caab686c80944f328663e91c28f4b0830de7c054c139fa44c98b6`).
These synthetic positions do not establish visual parity or independent
original behavior.

## Treaty terms and threats

[Twenty X11 runs](validation/m5a-treaties.json) at both sizes exercised
incoming and proposed terms in F3. Inspected the greeting, agreement,
price, knowledge link, reply order, result notices and subsequent F3
and embassy views. Opening peace, ceasefire and alliance use zero for
acceptance, while payment uses one. The first declared reply is focused.
After accepting a ceasefire, Enter declined peace and left a ceasefire.
Clicking Accept established peace. An alliance could be made and cancelled
back to peace. Paying 550 for a conditional alliance left 650 and 850 in
the two treasuries. Declining kept peace and balances of 1,200 and 300.

The nuclear greeting and tribute demand used the native diagnostic
text fixture. Paying 1,000 left 200 and 1,300. In a separate position
with no money, giving Advance 12 enabled its entry in the recipient's
embassy report. In both refusal positions war followed, without a transfer.
The empty knowledge list correctly had no button. V05 §6 makes these two
demands separate accept/decline branches. It does not permit replacing a
live gold demand with an arbitrary advance. The refusal log and renewed
contact report identified the consequence.

[Desktop regressions](validation/m5a-treaties-regression.json) included
1,573 advisor checks and private handoffs. Native suite passed
3,324 cases (local treaties-native.json SHA-256
`d050b8be3e2f0fad1112ffffcef8af177be841dbfb015a62272adf9d61f2f586`). These are cleanroom fixtures.

## Incoming contacts

[Sixteen X11 runs](validation/m5a-incoming.json) at both sizes started
first contact by clicking an owned unit beside a rival. Accepted and
refused meetings, visited intelligence and returned to the reissued
reception question. The same selection command finished with the original
unit, position, moves and turn. A long greeting about both civilizations'
nuclear status initially hid the actual offer at 800×600. Inspected the
revised separate scrolling history and terms, replies and captioned
[herald checks](validation/m5a-incoming-regression.json). The desktop
probes used synthetic playback, skip, replay, late frame rejection,
restoration and hotseat expiry. Decoder failure remains to be exercised.

On turn 16, coordinated rivals in a space race triggered an allied appeal.
Ordinary reception was optional. The compulsory case showed the forced
notice and greeting and went directly to the appeal. Helping Cedar Union
resulted in war with Silver Coast. Both refusals kept the alliance and
left the player out of that war. Checked the log, F3 and return to play.
In the Democracy case, the first expectation missed a second Senate
intervention. Both ceasefire and peace refusals were overruled. Checked
both notices and final peace in F3. Native suite passed 3,324
cases (local incoming-native.json SHA-256
`cb4e274ba01e020b752851383b3c2cf21a89c38d0d692830321f7c30ee9de8fb`). These captures use native test text
and synthetic positions, without independent original observations.

## Borders and diplomatic news

[Twelve X11 runs](validation/m5a-border.json) at both sizes used native
scenario positions. The review panel lists only the recipient's units
already marked by A08, with coordinates and consequences. Inspected both
levels of warning, including the Democracy warning. A first warning left
the unit at (51, 23). Withdrawal returned it to Woodbridge (12, 8).
Refusal kept its position and caused war. Only the Democracy refusal
showed the Senate scandal. Checked F3 standings and return to turn 13.
In reverse, asking the neighbor to leave resulted in an apology. A second
demand found no violators. The V05 withdrawal regression separately checks
relocation. No hidden rival position is exposed to the desktop driver.

After an expired ceasefire, exchanging ambassadors opened the intelligence
report. Closing it returned to the same selection. Inspected the newest-first
log with the ambassador, expiry and rejected peace messages. See also
[peace, alliance](#treaty-terms-and-threats) and [war](#incoming-contacts).
V04.contact-peace-notices-forcing, V04.contact-alliance-observer-joins,
V04.contact-war-flags-failure and V05.audience-text-native-privacy cover
observer distinctions and suppression at the rules or session layer.
Native suite passed 3,324 cases (local border-native.json
SHA-256 `356ff2fb5f19dcbc563a8f1e765efccda1a5d1c0bf2a3c95aa93b62cac255615`).

[Desktop regressions](validation/m5a-border-regression.json) include
1,577 advisor checks. Both herald profiles injected a decoder exception
on Replay. The same private question and response controls remained
available without another submission. A subsequent Replay began at frame
zero, and answering closed the audience. Synthetic decoder and cleanroom
game evidence only.

## City missions

[Twenty-four X11 runs](validation/m5a-missions.json) at both sizes used
synthetic native positions. The first Right key after load reached Hilltop
without a preliminary map click. Escape preserved the agent. Investigation
opened a restricted city report and consumed one movement point. F3 withheld
Cedar's treasury until an embassy disclosed 100 gold. With an existing
embassy the menu omitted the duplicate action and retained investigation.

Checked government and funds at the revolt decision. Declining, insufficient
funds and immunity preserved the agent. Paying 71 or 142 from 10,023 and
receiving 42 in plunder left 9,994 or 9,923 respectively. Both runs took
advance 12 and listed Hilltop as owned. Selected theft delivered advance 12
in F6 despite losing the agent. Production sabotage and water poisoning
reported veteran returns to Homeland, confirmed against the live unit.

[Desktop regressions](validation/m5a-missions-regression.json) cover
advisors, private bindings and owner expiry. All 3,324 native
cases passed. Local missions-native.json SHA-256
`d763c95fc9676ddc71c53b005c139e4c499ddc21bc8371928bc9728858f007f6`. Cleanroom evidence only.

## Mission targets and consequences

[Thirty-eight X11 runs](validation/m5a-targets.json) with synthetic native
positions at 800×600 and 1200×850. Inspected risk prompts, illustrated
improvement choices, the recommendation and keyboard scrolling to advance
12. Research goal returned to the same captured-knowledge chooser after
both an exhausted path to advance 0 and an available path to 12. F6 showed
no gain after cancellation, an empty rival list or capture before theft.
Random, repeat and selected theft gave 12, including when the agent died
on the way out. Rechecked the revolt chooser and water supply mission.

The log named Hilltop and distinguished production from improvement 4.
Checked random selection, both targets, refusal of a difficult mission,
a protected improvement and Escape at the list. The player's city records
were unchanged. The V06.city-sabotage and V06.city-damage regressions
separately check the affected city's mutations. The major incident warning
allowed refusal. Interception lost the agent. F3 showed war after public
identification and peace after refusal, interception or an anonymous result.
An initial test expected catalog keys. The retest checks displayed words.
The anonymous local notice withheld the actor. V06.device-identification
and V06.device-session-privacy check treaty effects and recipient isolation.
No claim about network notices or independent original-game observations.

[Advisor and private-owner probes](validation/m5a-targets-regression.json)
passed alongside 3,324 native cases. Local targets-native.json
SHA-256 `e92db328c151ac2968938097aa6d509c85ab27e98beaa08cd328fbd4aff773a8`.

## Unit missions and diplomatic incidents

[Thirty X11 runs](validation/m5a-agents.json) from synthetic native saves
at both sizes. Down at (14, 16) offered the identified neighboring unit.
The first screenshots showed a false unavailable warning because the
target was foreign. Inspected the corrected prompts. Escape, refusal,
short funds and Democracy kept the original roster. Paying 47 for Unit 2
or 188 for Unit 0 charged exactly once and added the corresponding unit
at (14, 18) with zero spent moves. Sabotage reported the opponent and
cost the agent. See also [returns to Homeland](#city-missions) and
[interception before success](#mission-targets-and-consequences).

After theft the actor's log and F3 distinguished leniency from a broken
alliance, revenge under Fundamentalism and Democracy falling to Anarchy
with war. The broken alliance test now checks the native fixture's
displayed None label. In reverse, End Turn let an AI agent enter Homeland.
The defender could forgive or act. F3 confirmed peace or war, alliance
or no treaty. Only the allied cases reported transfer of advance 12 in
the log. No private agent fate appeared there. Play resumed each time.

[Desktop isolation checks](validation/m5a-agents-regression.json) and
97 V06 regressions passed, including local recruitment, victim
desertion and third-party exclusion. Local agents-focused.log SHA-256
`70cf0524806e80d221a94f515b392d01d7e726775cbc0d47e8065efa2116e975`. Cleanroom integration evidence only.

## View menu and temporary terrain

[Bundled desktop X11](validation/m5a-view.json), single-player generated
worlds at both sizes. Each run recorded 44 actions across all 12 entries.
Used menu clicks and Alt+V mnemonics for every entry, plus all listed
shortcuts. Moved the inspection cursor, centered it, resumed Move Pieces,
dragged away and centered the active unit. Compared live camera positions
and zoom after each change. Grid changed the check and saved preferences.
Arrange Windows closed Log & tools. No unit record changed.

The earlier toggle stayed bare until reselected and lacked lowercase t.
Retested the temporary display, including blocked arrows and F1, Escape
and pointer dismissal. Compared the terrain and restored frames at the
same camera. Unknown areas stayed obscured. [Desktop regression](validation/m5a-view-regression.json)
passed 1,579 advisor checks on a separate run after exit 143 in the
combined job. It exercises the classic menu, redraw, unchanged simulation and random
stream, held Ctrl+G and private seat transitions. Separate extended
play and reference comparisons remain outstanding.

## Minimap navigation

[Four seed-99 X11 runs](validation/m5a-overview.json) at both sizes using
local classic resources. Clicked the westernmost column and used Left
and Right with Enter. Inspected the split viewport crossing the cylindrical
seam and the clipped viewport at the flat boundary. Verified projected
camera centers, unchanged observations and roster, then returned to the
active unit with c. After founding, the original driver timed out waiting
for control during the automatic research prompt. The retest answered it
and reached two completed rounds. Ten checks per run passed. Both sizes
produced identical SAV bytes for each topology. This is cleanroom behavior.

## Tax rates and treasury

GV01 and Kingdom 201 pass the [two-size retest](validation/m5a-rates.json)
after the 800×600 baseline clipped adjustment choices. Inspected the linked
meters, hold and cap markings, percentage buttons and forecast. Each X11 run
recorded 78 checks including the subsequent city exercise. Shift+T, mouse and
Alt+K then T reached the same controls. Held each rate while changing another,
cancelled without changing gold or rates, applied 60% tax once and reopened
after F5. The final classic saves matched byte for byte.

The loaded fixture initially previews 1 tax, 1 science and 2 upkeep from stored
trade. Accepting the change recalculates the city under C03. F5 and the next
preview agree on 2 tax, 3 science and 2 upkeep. The 41 V02 cases and
[desktop probes](validation/m5a-rates-regression.json) cover a loaded rate
above the cap, one warning, legal choices, restored pending forecasts and
repaints without additional preview effects. These are local integration
results, with no new original-game observation.

## Government changes

Kingdom 220 and Shift+R both opened the Despotism confirmation at 800×600
and 1200×850. Escape and Enter kept the government unchanged in the
[classic menu runs](validation/m5a-revolution.json). The separate
[synthetic owner runs](validation/m5a-government.json) used the fallback
commands and synthetic names. Each size covered four paths.

- Confirmed a revolution on turn 99. Checked Anarchy, the turn 100
  transition to the eligible picker, the tax review and resumed play.
- With GovernmentChanged already set, went directly to the two eligible
  forms, opened and closed Help, chose Monarchy and reviewed the 70% cap
  before the new government announcement.
- Took Monarchy through an actual capture choice. Tested accepting the
  resulting invitation and keeping the current government in separate runs.
  The safe default is reply 0 here and reply 1 for a voluntary revolution.

Inspected both layouts including the revised wrapping line for a new form.
[Desktop regressions](validation/m5a-government-regression.json) include
scenario restrictions, private bindings and restored pending editor choices.
The 3,324 native cases passed (local government-native.json SHA-256
`8a5214d3e462556eff2b9b0c12473a95f6a0ee0a903b26a61a26a84e25b86729`).
This tests the turn-driven transition, without claiming a C04 disorder
overthrow observation or an independent original-game result.

## Advances received

RS03 uses the authorized notice for its subject, source and optional
category/epoch art. The log retains separate entries for completion, abilities,
gifts and acquisitions. The next decision can show the latest topic and
rule help without sending another reply. Private history saved as text still
restores as text. Illustrations and help use the original in-session rule
snapshot and are not inferred from saved prose.

[Six X11 runs](validation/m5a-advances.json) opened Help on a diplomatic
gift and a captured advance, then returned to the same decision ID. Gift
art stays off during the meeting. Monarchy displayed its source, illustration
and invitation together. The first Back implementation left focus on Help
and Return reopened it. The retest checked reply 0 had focus before keeping
the existing government, with a separate run accepting the invitation.

The [desktop probe](validation/m5a-advances-regression.json) used an authored
completion and rule edits to enable Engineers and obsolete a unit. Inspected
the transformation notice and expanded reference above the next topic.
Saved while choosing, restored the pending decision and compared the
continued world, both random streams and notices against uninterrupted
selection. The focused V03, V05 and V06 run passed 329 cases. This is cleanroom integration evidence.

## Caravan arrivals

TR02 [freight runs](validation/m5a-deliveries.json) use seven synthetic
positions at each size. Inspected the unit sprite, origin and destination,
food and demand labels, and the resulting route in the home city's report.
Escape and Enter both continued into Hilltop without consuming the freight.
Quick save and native restoration checked the order of the two escorts
left at the origin. At the home city itself Deliver was absent. Both wonder
donations consumed the unit and added 20 shields.

C07 offers the menu only at a qualifying owned city. Automatic foreign
delivery paid 40 gold and 40 research versus 16 each domestically. Food
increased the destination box by 20 with no money or science. All three
consumed freight and produced the expected partner and commodity in the
origin report. These amounts describe the fixture only. The 202 focused
U01, U02 and C07 cases and [binding checks](validation/m5a-deliveries-regression.json)
also passed.

## Local multiplayer and resource boundaries

[Title and menu input](validation/m5a-local-menu.json) used bundled content
at both sizes. Opened Hotseat, inspected the local-only explanation and
five enabled setup routes, returned to the title and started a single-player
game. The first driver could not locate Chat because its observation omitted
items without delegates. The next driver refused to click a disabled row.
The retest inspected its disabled flag, sent a pointer press and release at
its visible bounds, escaped from the still-open menu and pressed Ctrl+C.
No dialog, command or observation change followed. The 27 subsequent report
visits at each size checked continued input.

[Bundled checks](validation/m5a-local-modes.json) exercised both modes
through the desktop view (194 entry, 134 resume, 52 autosave). Checked
Chat's disabled menu item and routed Ctrl+C without changing the observer
or opening a dialog. These are local results only. The following route
review covers the seven NW rows in the [inventory](m5a-dialogs.md#network-screens).

- NW01–02. The title exposes only local setup. No provider, host, remote
  join, game transfer or lobby controls. Join in a running hotseat game
  enters N04 via HotseatGame.BeginJoin.
- NW03–04. Local handoff and timers use the [private gate](#options-and-privacy).
  LocalOptions applies permitted hotseat preferences without a proposal,
  peer vote or simultaneous-turn waiting screen.
- NW05. Advisors 507 is disabled. The chat-history flags in the hotseat
  preference transaction do not start a conversation or intercept.
- NW06. F3 and local diplomatic contacts use the [audience](#incoming-contacts)
  operations. DiplomaticContact has no peer parley transport or network
  offer screen. Local human contacts do not establish network availability.
- NW07. Exit hotseat, Retire and Quit have local owners. No session host
  can be transferred and no peer reconnect action is offered. See [local departures](#local-departures).

Reviewed the [indexed XR names](testing/m5a-dialog-index.md) against desktop
entry points, menu routes and literal callers in src. Scope below applies to
this build. It does not establish the intent of an unknown historical caller.

- XR01. N04 §9 leaves e-mail setup dormant. ClassicSaveMenu still handles
  EMAILSAVED under GameMode.Email and ClassicGameFiles retains .EML. The
  title and local join choices never select that mode.
- XR02. No modem, legacy daemon, physical disc or old memory advisory
  provider in the local launcher. See [content recovery](#title-and-setup)
  and [audio availability](#music) for the supported failure paths.
- XR03. No separate map analysis, reseeding or map-output executable here.
  No direct caller for those indexed GAME names was found. Shared world
  setup, premade inputs and in-game editor warnings remain in ST03–05 and ED11.
- XR04. Found no desktop consumer of the indexed DEBUG diagnostics or
  INSERTHERE. [Ending scenes](#arrival-loss-and-endings) use actual results.
- XR05. TutorialTextKind enumerates the fourteen informational topics.
  There is no END topic. A section marker cannot request a tutorial.

## Graphic Options

OP02 and Game 102. The two-column [bundled runs](validation/m5a-graphics.json)
checked all six F03 graphics fields at each size. Inspected both layouts.
Ctrl+P changed then cancelled, Game → Graphics changed then saved, Alt+G
then G reopened the changed values. Restored and checked the original six.
The first large-window driver stopped at a legitimate opening Historian
report. It now acknowledges that report and the movement hint separately.
The duplicate form title seen in the pilot was removed.

[Acquisition comparison](validation/m5a-graphic-notices.json) used the same
captured Monarchy fixture with Advance Civilopedia enabled and disabled.
Disabling suppressed its topic and log entry. Both retained the government
decision and returned to play. [Bundled checks](validation/m5a-graphic-modes.json)
also verified this setting through a saved pending command and autosave in
both local modes. The 51 focused F03 cases passed. F03 assigns mouse go-to,
enemy movement, pauses and slide speed to [Game Options](#options-and-privacy).
The six graphic switches do not change those settings.

## Local departures

HS05 and Game 1f0–1f2. [Six X11 runs](validation/m5a-departure.json)
loaded the synthetic two-seat Hotseat-Loaded save from the
[Graphic Options runs](validation/m5a-graphic-modes.json) through the title
screen. At both sizes Ctrl+R/Q/H then Enter kept Caesar playing. Alt+G
then R/Q/H then Escape did too. Checked the player, turn, units, treasury,
government and research after each cancellation. Confirmed by mouse through
the Game menu. Quit reached Hammurabi's private password screen directly.
Retire showed power, score, rating and Hall of Fame before that handoff.
No map, play or command was disclosed there. Exit hotseat closed the process.
Inspected confirmations, reports and handoff captures. These are local
cleanroom runs. Main window close is a separate EN02 path.

Both format checks, Release build, 120 focused N04/V08 cases and
[bundled startup, resume and autosave](validation/m5a-departure-modes.json)
(200, 138 and 56 checks) passed.

## Window close

EN02 and HS05. [Eight X11 runs](validation/m5a-window-close.json) at 800×600
and 1200×850 used the same two-seat fixture and a new bundled single-player
world. Sent WM_DELETE_WINDOW, cancelled with Enter and checked the same
ruler retained control. Confirming with the mouse returned single-player
to the title. In hotseat it reached the next seat with map and command
concealed. Closing during authentication asked about exiting for **everyone**.
Escape retained the handoff. Confirmed application exit and observed process
status 0. Rechecked Ctrl+H separately. No retirement reports appeared.

Quitting both players exposed an empty terminal handoff in the first run.
After the fix, authenticated the second player, confirmed the last-player
warning and saw the title again. Reviewed the warning, confirmation, exit
and title captures. The launcher retains a failed session's diagnostic.
At the map, cancel Quit and use Save before leaving. Application close
never forces a save or answers a pending interaction.

Release build, both format checks, [desktop regressions](validation/m5a-window-regression.json)
and [bundled round trips](validation/m5a-window-modes.json) passed.

## Opening movie

ST01 and ST14. [Ten desktop launches](validation/m5a-opening.json) on Linux
used `run_title_desktop.py --reports 800` or `1200` and `--opening` with
key, click, finish, absent and invalid. The driver supplies an independent
FFmpeg test pattern with a tone, a malformed file or an empty installation.
Both full runs rendered all 48 frames. Enter and click skipped within 16
frames and left the title ready. Enter started a game, cancellation returned
to the title, and the mouse reached world size again. Missing media went
straight to the title. The first malformed file failed before window attachment
and its warning was lost. Both retests showed the affected file and
Continue to title. Reviewed movie, title, warning and re-entry captures.

Both format checks, Release build, 88 focused P10/F05 cases and
[bindings, hotseat owner and free media](validation/m5a-opening-regression.json)
passed. The virtual desktop had no physical audio output. Decode and
cancellation checks cannot attest to perceived volume or audible cutoff.
Stock media still has no opening. No original movie was tested.

## Seeded comparison

[Two fresh Linux desktop launches](validation/m5a-setup-focus.json) used
`run_setup_desktop.py --record-replay` with installed text inputs and seed
99, then `--focus-compare` with the first report. Each repeated the setup
retry, invalid size, Back and custom leader path. The second added Tab and
Shift+Tab after resizing to 800×600 at world size and 1200×850 at the
illustrated introduction. Reviewed both introductions and maps. The second
map capture caught a command in progress. Each recording replayed without
its original content and storage directories. Both complete replay capsules
(including recorded RNG boundaries) and final saves matched byte for byte.
The pilot had identical saves but different workspace paths in the capsules.
The rerun created a new empty workspace at the same path each time.
This comparison has no movie. See [Opening movie](#opening-movie) for
separate skip tests.

[Fractional title](validation/m5a-scaled-title.json) used bundled graphics,
`run_title_desktop.py --reports 800 --opening absent --opening-scale 1.5`
and a fresh profile. A driver error lost the enabled flag on the first
scaled click. The retest opened world size with Enter, cancelled, reentered
by click, cancelled and quit. Reviewed selection, type, frame and actions
at 1200×900 physical pixels. These runs supply implementation evidence only.

## World generation

ST03 and ST04. [Four X11 launches](validation/m5a-world-size.json) used clean
bundled profiles and `run_title_desktop.py --world selected` or `random`
at both sizes. Reviewed the size scale, rejected and corrected totals,
terrain cards, summary and first turn. Width 19 failed. The F05 retry
reset both fields to 50 and 80. Entered 45 and 60. Changed all five
parameters, revisited the Climate selection before accepting, checked the
accumulating summary through difficulty and entered the generated map.
The random runs preserved Random in all five labels. The map reported
90 doubled X coordinates by 60 rows in each run. No seed equality or
particular Random outcome inferred. The pilot incorrectly labelled setup
cancellation as Go back on parameter screens. The rerun checked that
only Continue and Cancel setup remained there, preserving F05 exits.

Both format verifications, Release build, 90 focused F05/W02 cases and
[394 bundled checks](validation/m5a-world-size-modes.json) passed.

## Challenge and civilization

[Generated setup](validation/m5a-rivals.json) ran through the desktop at
800×600 and 1200×850 with both accelerated starts (24 and 26 checks per
size). Random opponents and barbarian activity, Back to difficulty, Prince,
six rivals, peaceful activity, custom rules including Bloodlust, leader
and title cancellation and retry, style, rival selections and the illustrated
introduction led to playable turns 22 and 42. The save reader checked identities,
titles, style and rivals. In the rival Back exercise, returning to style
reopened all six choices. Random retained the earlier explicit first slot
per F05. For the N04 limits see [scenario and seat setup](#scenario-and-seat-setup).

[Same-build replay](validation/m5a-setup-replay.json) reproduced the save
byte for byte after setup. Presentation text stays outside the recorded
question. Ctrl+Shift+Q opens application exit without queuing a player Quit.
[Window close](validation/m5a-exit-retest.json) and [local save and resume](validation/m5a-rival-modes.json)
were rechecked. Historical M4 capsules rejected by build/profile checks
provide no cross-build replay evidence. Both solutions formatted and verified,
178 focused F05/N04 checks passed. The full 3,324 native checks after the
size changes and before these desktop edits produced lineup-native.json
(SHA-256 `1dbff788743a91c0cb4eee2bfee1f841d0000403b531dac1713f6c963d79eb56`).

## Premade maps

[ST05 desktop comparisons](validation/m5a-maps.json) used FoundationProbe
`--desktop-premade-map` on the preceding line800-6a2 desktop save. The
resulting rivals.MP is a cleanroom fixture with seven start hints, flat,
45 × 60 tiles and pattern 99. Each of the four combinations passed 26
checks at 800×600 and 1200×850. Escape in the real file chooser preserved
the typed path. The summary showed the input and separate choices through
difficulty. Keeping starts put the settler at (19,45), replacing only starts
at (65,33), replacing both at (71,41). Only new patterns changed the saved
seed. All 2,700 terrain and river values matched, allowing the W02 resource
suppression bit to change for new patterns. [Fresh replay](validation/m5a-map-replay.json)
reproduced the save without the input map. Both solutions formatted and
verified. All 3,324 native checks passed. Full native result mapsetup-native.json SHA-256
`523440cb255b3f2131eb820d2976326e2734460cfa65bde7c5ecbfe04f1045c9`.

## Scenario and seat setup

The 800×600 and 1200×850 X11 trials used cleanroom campaigns and real
desktop controls. The classic installation supplied text data, with an
atlas and fonts for the illustrated starter. No executable was used.

- [Classic scenario](validation/m5a-classic-scenarios.json), 13 checks per
  size. From the mapkeep save, cancel a failed file, load decision and
  authored briefing. Check that the original save and actor survive.
  Retain the same active unit and set the objective side to its owner in
  the authored F06 fixture. The illustration now appears. The generic
  fallback omits it. Choose another side, retry gender and name, correct a
  24-character name and enter play. S01 §4 resets to Emperor. F06 step 16
  restores Dictator for the Roman tribe with this different stored plural.
  The earlier assertion expecting Emperor across both was incorrect.
  The rest of the compared player, unit and city state matched. The
  consumed load event stayed consumed through another human and AI round.
- [Native package](validation/m5a-package-scenes.json). Select the declared
  base, French test locale and campaign. Check literal text, reselect,
  inspect fallback and start. The fixture uses project English for other
  messages in both locales. Earlier envelopes lacked required city data and
  action messages. Manual save uses OC2DNC01. Damage and mount removal
  exercise recovery. This fixture uses a mounted package with classic data.
- [Local seats](validation/m5a-local-scenarios.json), 31 checks per size.
  Back from size offers the N04 world choices. Cancel exits setup. Two
  opponents permit two or three human seats. Set both private passwords,
  mismatch and retry, reject the wrong current password, cancel a change
  and remove a password. The first mismatch test found the covered
  player's data in the observation. The fixed view conceals its controls
  and observation, clears both masked fields and keeps the gate active.
  Verify the second seat, 30-second expiry, failed and cancelled private
  loads, authored scenario message, count retry, disabled first claim and
  both selected leaders. Resume the saved seat without repeating the event.
  City and military counts belong to S01 §7. The §4 list uses plural and
  leader only. These local checks do not qualify protected HOT interchange.

Both solution format checks and Release builds passed. The 254 focused
F06/S01/N04 checks, [bundled runs](validation/m5a-scenario-seats.json)
(202/138/56) and [desktop controls](validation/m5a-scenario-controls.json)
cover the shared contracts, password mismatch, handoffs and advisor views.
An early driver trusted an old save message or a not-yet-laid-out choice.
The reruns check publication and wait for the active question's control.

The 14 scripted seat checks include private retries and cold resume after
updating stale save selectors and toolbar waits. The source guard detected
a concurrent driver edit. A stable rerun matched all 82 Lua groups and
production effects. Local SHA-256 receipts under `build/m5a` follow.

- `scriptseat-8.json` — `2c13db8d49716669938d86b60ebee150c93d0bb53a3789aacf935135b729e528`
- `campaign-task-native.json` — `4f33e2922ab5ed1f52aa0ca57df0e831e3c75a5072af7bfd2166dd465d05e8ca`
- `campaign-task-browser.json` — `c3280683cb0152603c6bd25e3917fb2d911ec6ce0489e0fdf268bad7f25505cc`

The inherited cursor and mounted briefing source are covered below.

## Private turns

[Production input and window captures](validation/m5a-roster-inputs.json)
cover 800×600 and 1200×850. Run `tools/dotnet/run_hotseat_desktop.py`
under isolated X11 with `--review-width` and the local text fixture. Use
`--roster join`, `capacity` or `premade` with a bundled single-player
`--wrong-mode-save`. The last uses the cleanroom F05 map via `--world-map`
and pinned graphics. Omit the roster arguments for the timed two-seat run.
The interrupted 800 run was repeated. [Premade receipts](validation/m5a-roster-maps.json)
use a local copy byte-identical to the committed driver. The first two
premade trials at each size sent the next click before the restored menu
was stable. Waiting for the map to draw and the layout to settle fixed
both runs. The other receipts predate that driver wait.

- HS01. Start ordinary, customized seven-seat and premade worlds. Check
  count limits, distinct tribe colors and recovery from a long name. Load
  refuses the single-player file without changing its bytes. Return to the
  existing seat with its units and turn intact.
- HS03. The first trial showed an unnamed Roman computer turn and an empty
  view at (0,0). Reading the options dialog's state during authentication
  was too early. Use the authenticated owner's movement mode. After N04
  retains the logical coordinates for a cityless introduction, follow the
  first active unit in Move. The two generated positions are (60,8) and
  (43,39). Saved inspection positions use the restore path. Check private
  focus, labeled barbarian and human turns, failed password, expiry, two
  handoffs, interrupted load, authenticated resume and a consumed event.
- HS04 and 130–131. Cancel and retry Join. Accept a new name, confirm the
  roster and saved leader, return from no-AI and full-game notices and
  cancel password changes. Check the actual Game menu, Alt+G mnemonics and
  shortcuts. 101, 103–105 use the same routes where defined. Inspect the
  settings, return without applying and compare the original turn and units.
- 132. The first trial tried to change the timer as a non-host. Verify that
  refusal, then use the restored host for all three routes. Cancel each
  chooser with 30 seconds configured. The wrong-mode driver originally
  expected Back instead of the failure screen's direct Return to Game.

[Regression receipts](validation/m5a-roster-controls.json) include
202/138/56 bundled checks, private bindings, real timer callbacks, music
gating with controlled output and timed replay. After suspension the
replay test now refreshes the menu before opening City Status. An earlier
run with a stale assembly is excluded. Both solution format checks, Release
builds and 346 focused N03/N04/F04/U04 checks passed. The 14 scripted seat
checks repeated with cold resume (`scriptseat-r9.json`, SHA-256
`3ae5237975ec002770eec3215e1fe695debcaf8c227c06a1e6be77e59884b9c9`). Live listening
and unassisted play remain separate. No classic password qualification.

## Alternate hotseat save

[Hotseat menu exercises](validation/m5a-alternate-hotseat.json) with
`run_hotseat_desktop.py --native-save --review-width WIDTH` and the atlas
passed 44 checks per size. Initial timed runs tried to change passwords
before the incoming menu was ready. Wait for the incoming map, ruler and
enabled change action. The repeats cover mismatch and authentication,
timer expiry, a loaded decision, scenario entry, save from a loaded HOT
and the separate native menu command. After removing the fixture sources,
reject damage, cancel authentication, resume the native save, save again
and play the next seat. This is local cleanroom use of protected saves.
The [original-game deferral](m5-acceptance.md) still applies.

Both private rejection screens concealed the outgoing map. Restored
Scenario Two showed the correct map but the unselected Settlers in View
fell back to a text description with no portrait. The save tests passed
without checking that visual detail.

[Restored inspection retest](validation/m5a-inspect-result.json) passed
44 steps at each size. While no unit is active, View now follows the
visible unit at the cursor. After authentication the Settlers portrait
appeared with 20/20 HP, 3 moves and no home. No order or selection was
issued. The rejected password screen showed neither the portrait nor
unit details. The [foreign unit retest](validation/m5a-inspected-foreign.json)
showed only the public unit name, owner and portrait beside the inspected
terrain, with the player's active unit separately identified below.
Inspected both sizes. All 31 map captures matched the
[earlier gallery](validation/m5a-map-review.json) and the
[control reruns](validation/m5a-inspect3-controls.json) passed for advisors,
bindings, hotseat ownership and bundled entry, resume and autosave.

## City and save retest

[Full graphics city review](validation/m5a-last-city.json) repeated
`run_city_management_desktop.py` on the FoundationProbe city prepared
from the generated M4 save. The two standard sizes passed 45 checks each,
and the 150% run passed 46. The earlier production capture read “1 shields”.
The heading and fallback rows now show “1 shield” alongside the turns,
cost, current build and Help. Inspected all three layouts and verified
that the caption uses the stored count. Authored message templates still
control their own wording.

After finding the renamed city, save Loaded.SAV. Use the additional
Save native game menu item and check Single-Loaded.oc2save without a
decision or change of revision. Use Ctrl+S and the format chooser to save
second.oc2save. The earlier two files stayed byte-identical. The final
column shows the city status again with the active item, 40 shields and
a destination notice below the map.

[Control reruns](validation/m5a-count1-controls.json) cover advisors,
bindings, handoffs and bundled entry, resume and autosave. The linked
city record includes the 3,326-case native pass and .NET summaries.
The main run passed 3,469 with 11 skips. Separately ran NativeAudioTests,
NativeVideoTests and NativeVorbisTests with pinned providers and a private
Linux sink (2, 9 and 2 passes, including tests shared with the main run).
Only the Windows sharing-mode case remains platform-specific. No speaker
or original-game observations follow from these tests.

## Visible units and scaled play

- [Foreign inspection](validation/m5a-visible-unit.json). In View move west
  twice from the trooper at (22,20), then return east twice at both sizes.
  The old unit description could truncate on internal field names. The new
  subject uses the projected unit rule name and artwork above its owner.
  The synthetic name here is Unit 0. Only the separate active unit at
  (22,20) shows HP, movement and home. Both trips across the ocean cleared
  the portrait. Inspected both captures, then exercised paradrop refusals,
  cancellation and landing. Unit state stayed fixed during inspection.
- [Fractional review](validation/m5a-look.json) at 800×600 logical,
  1200×900 physical. The first virtual screen caused window maximization
  and one city invocation lacked arguments. Used a larger desktop and
  repeated both from startup. Reviewed the full graphics title and size
  choice, Roman map, labor and specialist views and scrolling production
  chooser. Food fell from 11 to 9 and the shortage appeared beside the
  map. The current Phalanx focus and Help targets remained visible.
  The city driver passed 44 checks. The production count showed “1 shields”.
- [Privacy, bindings and save controls](validation/m5a-look-controls.json)
  passed. All 31 native CPU map images matched the preceding matrix.
  The full FoundationProbe run passed 3,326 cases (`look-native.json`,
  SHA-256 `a7363a12837fba16d98242e4a033c2285786a72a47fc4085e599e118045ed5e3`).

## Follow-up checks

- [Research categories](validation/m5a-exhausted.json) — at both sizes
  choose Research goal with only the fourth future level available.
  Inspected both empty category returns. Browse units and Browse improvements
  each returned to the same required choice with unchanged options, command
  correlation and research. Selected the advance and confirmed progress in
  F6. [Mission targets](#mission-targets-and-consequences) covers the path with no available
  advances to steal and the return to captured technology.
- [File selection](#file-selection) supersedes the earlier Load and Save
  chooser questions. It includes cancellation in the Linux folder picker.
- [Native map matrix](validation/m5a-map-review.json) — generated authored
  P03 fixtures with `build_map_art_cases.py` and ran MapProbe `--matrix`.
  Verified fixture and image hashes for MV01–MV30 and Mixed. The CPU
  comparisons include retained versus fresh redraws with zero tolerance,
  worker transitions and replacement. These are offscreen checks.
- [Separate script commands](validation/m5a-joint-menu.json) — ran
  `run_native_scenario_desktop.py --scenario-scripts --player-steps` with
  the optional launcher. The pilot resized only the initial process. The
  rerun applies the requested client size at every launch. Reviewed the
  local Tools popup and the player's question at both sizes. With scenario
  scripts paused the menu offered Resume and Cancel for the scenario,
  and Start for the player. Cancel scenario scripts disabled both of its
  commands. Starting the player still opened its own question without a
  treasury change. Reloading the earlier save restored both controls.
  Paused and resumed the two tasks separately, checked one accepted branch,
  cold restore, player cancellation and rejection of unsupported recording.
  The independent runs each passed 11 checks.

## File selection

[Load and Save runs](validation/m5a-choosers.json) use
`run_unit_orders_desktop.py --reload` and `--save-as` on isolated
Linux desktops. At each review size, 28 and 19 checks respectively cover
the Game menu, Alt+G then L or S, hotkeys and the earlier rejection cases
above. The Load summary identifies the selected name and type by extension.
Validation stays with the actual reader. Typing never opens private files.
Cancel the system chooser, return to play, then select the earlier position
with Ctrl+L inside the chooser. Check its veteran's order, cancel another
Load and restore the later position. An initial comparison used the wrong
side of that replacement. The retest compares each cancellation to its
immediate caller. Cancelling the folder picker restores destination focus,
then Escape restores map focus. A failed write and declined overwrite
preserve existing bytes. Accept replacement and load the result.

[Package runs](validation/m5a-briefing-source.json) passed ten checks
at each size including fallback and continued play. The briefing now names
the package supplying its document. [Owner and restoration checks](validation/m5a-picker-controls.json),
161 focused F06/S01/P05 checks, both format verifications and Release build
passed. This covers the local Linux chooser, without additional platform claims.

## Media window

[More → Media](validation/m5a-media-window.json) opened a 584 × 225
window at both desktop sizes. The previous 760 × 680 preview reserved
empty video space even for sounds. Reviewed the new compact selector,
playback buttons and status line, then used Escape and continued to New
Game. The [supplemental actions](#supplemental-actions) runs retain the
earlier window manager close check. The same build passed 22 silent media
checks with the production window. Inspected the Pyramids and herald
frames with the extra space used for video. This checks layout and playback
control, without making an audible output claim.
[Bindings, private handoff and bundled save controls](validation/m5a-mediadesk-controls.json)
also passed.

## Supplemental actions

[18 X11 sessions](validation/m5a-more.json) at 800×600 and 1200×850
exercise each of the 23 additional entries in the prepared ordinary
profile. Use `run_unit_orders_desktop.py --order more` and separately
`--direction NE`, E, SE, S, SW, W, NW and N. Input goes through the
visible More menu. The directional saves are individually hashed. The
initial unit record matched in all 16 and each moved just one step to
the expected doubled-column tile, spending movement on the same turn.

- Before selection the five city commands were disabled. After visiting
  Juniper #2 from F1 the heading identified it separately from #19.
  Manage opened that exact city. Refresh and advice previously returned
  silently to the map. Now the strip confirms refresh and shows Unit 2 as
  the recommendation. Change production and Buy show Juniper's choices
  and the shortfall respectively. Cancel and check actor and city.
- Research goal reached its chooser. History and Hall of Fame gave their
  empty results. Before Trade, Commodities used to return silently.
  The strip now explains the prerequisite. The [trade search](#domestic-advisors)
  exercises known Trade. Each of the nine city and report commands advanced
  the command number by one, including after dismissal.
- Open and close Civilopedia and the general editor. In View move the
  cursor away and locate the selected unit. Save to the loaded-game
  destination, open and close the separate media window, then choose
  New / load game and Return to Game with the same actor, city and turn.
- [Controls](validation/m5a-more6-controls.json) include both handoffs,
  clearing private result text and its tooltip, advisor checks, hotseat
  ownership and bundled entry and restoration. The ordinary profile
  does not assert optional script or seat-specific operations.

## Minister routes

[Bundled opening at both sizes](validation/m5a-ministers.json) with
`run_title_desktop.py --reports WIDTH --ministers`. Use pointer, Alt+K
then R and Shift+R for 220. The same Despotism question opens with Keep
current government focused. For 503 use pointer, Alt+A then F and F3.
Each opens Foreign Minister with no known civilizations, Refresh focused,
Help and Close available. The twelve visits compare prompt, choices and
initial focus. Escape returned to the same active unit, turn and government
with map focus. The synthetic diplomatic fixtures have deliberately
incomplete menu data. Their fallback routes remain separate evidence for
populated rosters and accepted changes.

## Report routes

At both desktop sizes the [bundled opening](validation/m5a-route-reports.json)
checks nine report commands through menu clicks, mnemonics and hotkeys.
Verify a fresh report identity, expected category and return to play each
time. Empty opening reports complement the populated fixtures above.
Alt+G then U opens Pick Music. Native audio output remains unqualified.
[World score](validation/m5a-route-score.json) matches the F9 components
through Alt+W then C and menu selection.

[Classic-save visits](validation/m5a-route-cities.json) exercise High
Council, Throne Room and Find City including mnemonics, shortcuts and mouse
selection. The city test covers advisor navigation, renaming, centering
and reopening. The [seat test](validation/m5a-route-seat.json) confirms
Shift+H is inactive and Kingdom → Throne Room is visible but disabled in
hotseat. Earlier the shortcut blocked inspection while the menu admitted
it. The shared command now blocks both. The [control run](validation/m5a-route-controls.json)
also rejects stale invocation, explicitly places private art in the view
and checks expiry clears it. This replaces the older timer test's reliance
on an unauthorized inspection route. Both format checks, Release build,
1,587 advisor checks, concealed binding and timed owner checks passed.

## Unit orders

The [12 X11 runs](validation/m5a-home-orders.json) use native test worlds,
bundled commands and synthetic rules at 800×600 and 1200×850. These are
cleanroom checks. The fixture names units by number. Reviewed captures include
stack rows after Wake, destinations, the active unit below a city, the refusal
strip, both Disband choices and the recipient city's support list.

- **MP03–04** Repeat [stack and city orders](#stack-and-city-orders) with
  Orders → Activate unit and Go to city, Alt+O then A or G, and a or g.
  Escape retains the active veteran. The saved order survives a separate
  restore. The stale reply after Wake is injected at the session boundary
  by `U04.stack-selection-private-session`. The live UI replaces the old
  choices, so the driver checks the changed rows and interaction identity.
- **MP05** The sidebar identifies Juniper even when Harbor occupies the
  selected tile. Set home to Harbor moves the unit between the two support
  lists. The caravan (type 48) receives a refusal and stays with Juniper.
  In the field, h orders a return without changing support or taking a step.
- **MP06** Shift+D and Alt+O then D open the confirmation with Keep focused.
  Decline twice, then use the menu and accept. Harbor goes from 3 to 23
  shields. In the field the confirmation explains that no city gets credit.
  Each removal leaves the other unit active.

[Control regressions](validation/m5a-home-controls.json) cover binding,
private handoffs, advisors and bundled startup, resume and autosaves.
The U01, U04 and C05 focus run passed 176 cases. A standalone rerun of
the native suite passed 3,324 cases after an interrupted parallel attempt.

## Work orders

[Desktop receipts](validation/m5a-jobs.json) cover 33 isolated X11 runs per
size using native saves with authored worker rules. Use the orders driver
with `--work` and `--route key|mnemonic|menu`. These tests use the bundled
command tree. They exercise the following desktop behavior.

- **MP08** Road, Irrigate, Mine, Transform, Airbase, Fortress and Clean
  activate the next worker. A separate MapProbe process reads the saved job,
  spent movement and first work increment (two for the Engineer, one for the
  Settler). Both p and Shift+P clean pollution. With a railroad already
  present and no pollution, r and p show the rejection in the strip and
  leave both unit and command unchanged.
- **MP09** Shift+P for a combat unit and Alt+O then L open the chooser.
  Cancel keeps movement and both improvements. Repeat via the menu and
  remove the road. Check the next unit and verify on restore that irrigation
  remains, the road is gone and the actor spent movement. The illustrated
  map stays behind the choice. Reviewed captures show tile, cost and
  keyboard focus on Cancel.
- **MP02** f fortifies a combat unit and spends movement. Sleep passes
  activation without spending movement. k automates the worker. In the
  synthetic polluted tile exercise it starts cleanup. Check the automation
  flag in the player projection and again after restore.

The [control runs](validation/m5a-job-controls.json) cover hotseat, binding,
advisors and bundled saves. The W04, U04 and F04 focus run passed 249 cases. All
3,324 native cases passed.

## Turn routes

[Eight X11 runs](validation/m5a-turn-routes.json) repeat the two-unit turn
with `--turn pair` and `--route key|menu|mnemonic` at each client size.
Compare w, Space and Ctrl+N with the three bundled Orders entries and
Alt+O then W, V or N. Wait retains both movement allowances. Skip exhausts
one actor and returns to the other. The last Skip reaches the end cue.
Accept it from View and confirm that End Turn advances exactly one turn.

The `--drop trooper` runs add Alt+O then J to the [Paradrop](#paradrop)
exercise. Escape disarms without changing units. The repeat checks also
cover menu and key cancellation, range, occupation, ocean and landing.
These checks concern the bundled command tree, not translated menu files.

## City sites

[MP07 X11 receipts](validation/m5a-city-sites.json) cover seven native test
worlds per size. The two extra turn retests check the exhausted unit label.
Use `--site` with the following variants.

- **settle, last** Press b, inspect the worker and tile, cancel naming,
  compare the owned roster and reopen with Alt+O then B. The test catalog
  supplies an empty name. The field retains it and shows a 15-character
  hint. Type cedar, accept and inspect the founding picture and year above
  the retained C01 city visit. Dismiss once. The second settler activates
  when present. With no units left and Wait enabled the end cue appears
  and Road is disabled.
- **join, crowded** Use the Orders menu to join Bay at size 2 and check
  size 3 and removal of the settler. At size 8 the P05 menu gate still
  permits b. The active Aqueduct rule rejects the order. Check the limit
  in the strip and compare the roster and unit identity.
- **adjacent, sea, capacity** Check the blocked-key reason beside the map,
  including 255 occupied city slots. The first proximity fixture omitted
  the W01 tile owner and therefore allowed naming. The recorded retest
  sets the neighboring city owner on both the tile and the city record.

The [desktop controls](validation/m5a-site-controls.json) include bundled
and native naming suggestions, advisor checks and hotseat binding. The
C01, U04 and P05 focus run passed 144 cases. The full native run passed
3,324 cases.

## Transport

The [landfall](validation/m5a-landfall.json) and
[airlift](validation/m5a-airports.json) runs use authored native positions,
bundled Orders and live desktop input at both sizes. Their 28 receipts
record the U05 choices, resulting units and capture hashes.

- **MP10** Move east from the sea. Stay aboard, Escape and accept on the
  third try. The dialog identifies the actual selected passenger, ship
  and landing tile. Check their positions, orders and focus. Repeat with
  an exhausted passenger and enter a port with a sleeping passenger.
  Unload at sea with u, Alt+O then U and the menu. Check activation of the
  awakened unit. The first port screenshot showed the ocean after arrival.
  The retest follows the same active ship to Bay. At 800×600 the full
  movement refusal now fits on two lines.
- **MP12** l and Alt+O then F select a destination and allow cancellation.
  From the menu, fly from Harbor to Juniper. Repeat with authored fighters
  in range. Decline the warning first and then accept. Confirm focus after
  the loss, retry with the second unit and verify both used airport flags in
  a separate process. Also check an already used destination, no departure
  airport, no destination, used origin, aircraft and ship. The initial
  test lacked Radio, so P05 correctly hid the menu entry. The recorded
  menu checks supply it. No fighter counts or hidden positions are shown.

The [control checks](validation/m5a-transport-controls.json) cover private
handoff, binding, advisors and bundled saves. Generated-game gestures
passed 14 checks per size. U02, U04, U05 and W03 passed 247 focused cases.
All 3,324 native cases passed.

## Foreign city inspection

The ten [MP18 desktop runs](validation/m5a-map-cities.json) use View mode
at 800×600 and 1200×850. The two blocked cases deliberately place a
selectable local unit at Hillside. Without Trade or without the observer's
city knowledge, the click consumes the selection without changing the
active unit, issuing an order or centering the camera. The latter fixture
has a remembered tile, not an unexplored square. With Trade and knowledge,
the compact view shows the owner, location and three commodities, one
unavailable. Check both Back and Escape. An investigated city opens a
read-only report through the session, with permission and identity checked
again on submission. An owned city opens management.

[Desktop controls](validation/m5a-market-controls.json) cover advisors,
binding, hotseat and bundled saves. The two generated gesture runs passed
14 checks each and the city runs passed 43 each. The focused P01, P06,
W03 and C07 selection passed 61 checks. All 3,324 native cases passed.

## Border encounters

[Sixteen runs](validation/m5a-encounters.json) exercise U02 movement
from a native position at both sizes. Each ends in Save and a separate
process checking the saved result. The initial pilot also opened an
emissary audience. The fixtures here set recent contact to isolate combat
entry. See [Borders and diplomatic news](#borders-and-diplomatic-news)
for V04 protests, withdrawal and the DP10 notices.

- **MP14** Check the intruder, Juniper, tile, treaty and default Expel.
  Press Escape, retry and select Cancel. Expel to Hillside with Enter,
  repeat with an unnamed destination and verify the notice fallback.
  Both cancellation and expulsion leave the mover ready. Outside friendly
  territory, check the refusal in the log and decline the subsequent
  attack. Verify the visitor's position and treaty in both directions.
- **MP15** Choose Attack. Decline a peace violation and use the safe
  default on a cease-fire with tribute. Proceed under Democracy and
  check the Senate veto. U06 charges movement before V04 admission.
  All three leave the treaty intact and select the next unit. In the
  permitted reprisal case, check the Senate reason, combat, focus and
  bilateral war. These checks cover entry, not MP16 visual effects.

The [desktop controls](validation/m5a-encounter-controls.json) cover
advisors, binding, hotseat and bundled saves. The U02, U06 and V04
selection passed 265 checks. All 3,324 native cases passed.

## Trade links

[Four X11 runs](validation/m5a-links.json) use `--order links` and
`--order gap` at 800×600 and 1200×850. Inspect Harbor and Juniper in
the authored native position. Both have a road between the cities, but
only the first viewer remembers it. The status strip names Juniper.
Green marks the connection and a dashed segment shows the first break.
Switch to View, move one tile away to clear the overlay and return.
Check the same path points and active unit. The pilot's generic legend
was replaced with the specific partner and result.

MV20 combines the [coordinate preview](#coordinate-orders) with outgoing
C07 routes at the inspected owned city. The blue partner line can coincide
with a green connection. The bonus preview runs U03's selected uniform
route and obstruction tests on the player's known land, known city sites,
visible occupants and remembered road network. It is an estimate, not a
promise of payment or a probe of undisclosed conditions. The tests also
reject a stale revision, invalid token, foreign source and unknown partner,
ignore duplicates and hidden changes and preserve the retained path cache.

[Controls](validation/m5a-links-controls.json) include both local modes,
1,591 advisor checks and 396 bundled checks. Release FoundationProbe
passed all 3,326 cases including P02.trade-map-disclosure and
U03.road-connection-semantics. Local links-final-native.json SHA256
`52c5e53a22fb3615ca223a1a48386127067869eb88ea5dd256bcdf7b9a07775e`.

## Display layers

[Six repeat runs](validation/m5a-display-layers.json) add MV19 to
the ordinary-speed encounter at both sizes. Open Graphic Options with
Ctrl+P. Toggle City radius and Ownership and cancel. Repeat and apply,
inspect the explored diamonds at Juniper and turn both layers back off.
These viewer-local settings reset on concealment. Ownership shading uses
only disclosed tiles. Check the camera, cursor, active unit and roster,
then exercise the same attack and save comparison as below. An early
assertion incorrectly required an unchanged observation revision across
accepted options. The retest checks the actual unit records and restored
world instead. Compare [grid and bare terrain](#view-menu-and-temporary-terrain).

## Opponent pacing

[Eight X11 turns](validation/m5a-pacing.json) used the ordinary owner and
a prepared rival GoTo in `run_unit_orders_desktop.py --turn` at 800×600 and
1200×850. End turn, refuse the emissary when offered, resume with the same
active settler and save through Game. A separate probe restored both saves
and verified the rival token reached its ordered destination in **all** cases.

- `opponent` showed a slide followed by a pause.
- `noslide` disabled Enemy Moves and still paused.
- `nohold` enabled Skip Enemy Pauses and showed only the slide.
- `unseen` showed neither effect and offered no contact.

The viewer-scoped snapshot samples the live hold without disclosing an actor.
No sampled hold admitted player orders. The prompt covered the map and the
next turn recovered its orders panel at both sizes. The unseen destination
remained outside the explored map. These are cleanroom observations with test
rules and bundled menu fallback. [Control checks](validation/m5a-pace-controls.json)
cover clock deadlines, handoff, bindings and bundled play. The X11 samples
establish sequencing, not exact elapsed time.

## Motion comparison

[Six X11 runs](validation/m5a-motion.json) use the same attack at both
sizes with `run_unit_orders_desktop.py --encounter` steady, swift and
reduced. Compare the ordinary effect interrupted with Escape at 800×600,
ordinary completion at 1200×850, fast slides with sound muted via Game
Options and reduced motion applied after a cancellation. Screenshots show
a disclosed result throughout, with two participant markers and an impact
during animation and no impact in reduced motion. Inspect the log and
locate the encounter before saving.

Run MapProbe `--compare-map-motion` with the three run directories in
that order per size. Restore each starting and final native save in an
ordinary owner, check input readiness and expected preferences, normalize
only FastSlide and Sound and compare the encoded world and both PCG
positions. Both sizes agreed at each boundary. Gameplay draws advanced
from 15,515 to 15,526 and presentation draws stayed at zero. This checks
the named fixture and complements [Battle feedback](#battle-feedback).
The earlier pilot overlapped formatting and was excluded.

## Battle feedback

The [20 MP16 runs](validation/m5a-battles.json) cover both sizes on
virtual X11 with authored cleanroom saves. U06 supplies the result to
the authorized observer before removing the participants. The desktop
highlights the two units and shows the impact and outcome. Log & tools
retains the eight most recent reports for the current view, with unit
art and the player's effective strengths in rule units. Locate rechecks
the binding and map disclosure and moves the camera without activating
the winner. These transient reports clear on handoff and reload.

- Exercise an attack after Senate permission and a lost attack. Check
  the next active unit, interrupt the effect with Escape at 800×600 and
  let it finish at 1200×850. Compare a two-unit loss and a promotion
  with the restored roster. Repeat with an undisclosed defender. Only
  the attacker's marker appears and the defender stays unidentified.
  Verify 100 gold in ransom for the leader against the restored treasury.
- Repeat in fast mode. In Graphics options cancel, then apply **Reduce
  map motion for this session**. The message remains, without animation.
  This view preference leaves the six classic graphics values intact.
- Exercise the treaty question for a special attack. Escape cancels.
  In a second position the defenses intercept it. Only a completed hit
  shows the U07 effect and a location report. Verify survivors in
  fresh processes. The prompt uses the existing decision and default.
- Inspect the live effects, settled tiles, reports, warnings and next
  focus. A pilot left a duplicate unit on the stack unseen, so the
  recorded fixtures separately exercise disclosed and withheld defenders.
  [Control runs](validation/m5a-battle-controls.json) cover hotseat,
  binding, advisor and bundled saves. U02, U06, U07, V04 and W03
  contributed 293 focused cases in total. The P02 raster probe passed.
  The existing title, Graphics and report runs completed with 27 routes
  per size and the generated map runs passed 14 checks each. All 3,324
  native cases passed.

## Battle audio

The [twelve X11 runs](validation/m5a-sound.json) at both sizes cover
stock decoding for a visible battle and a special impact, a captured
two-sample PCM WAV, a malformed override, an undisclosed defender and
Sound turned off with Ctrl+O. The setup deletes the temporary sound
folder before launch. A present but malformed override stays silent.
A missing effect can use the free catalog. Each route still reaches
the saved outcome and passes a separate restore check.

The desktop coalesces cosmetic cues within a pump, cancels playback
when the player changes and keeps gameplay independent of decoding and
device availability. New classic resource acquisition includes available
unit WAVs within the existing capture limits. Older saves use their
captured resources. The view preference for reduced motion is separate
from muting audio.

[Control runs](validation/m5a-sound-controls.json) cover advisors,
binding, hotseat and bundled saves. The free media probe decoded 89
audio entries and checked two movies. The silent media UI passed 19
checks and P10, S04, U06 and U07 passed 328 focused cases. All 3,324 native cases passed. Playback
through speakers and subjective sound quality remain unverified.

## Movement interruptions

[Twenty-two X11 runs](validation/m5a-interruptions.json) at 800×600
and 1200×850 cover blocked zones, water without transport, insufficient
movement on expensive ground, noncombat units, fighters, amphibious
restrictions, fatigue, fuel exhaustion, ship loss and both long move
answers. The brief local refusal includes the attempted tile and unit.
The log retains the existing authored attack and loss messages.

Right Arrow reaches the reduced-strength question twice, first escaping
and then accepting combat. Shift-click and confirm starts the route.
Both long move answers leave the same unit at the intermediate tile,
with the Go To order retained only on Continue. Cancel and Stop receive
initial focus. Loss removes the actor and passes focus to the survivor.
The checks use synthetic native starts and real desktop input.

[Control runs](validation/m5a-stops-controls.json) cover rebinding,
hotseat, advisors and bundled saves. The U02, U04–06 and W03 selection
passed 349 cases. Both generated gesture runs passed 14 checks apiece.
All 3,324 native cases passed.

## Village alerts

[Fourteen X11 starts](validation/m5a-villages.json) at both sizes use
authored native saves with W06 random starts selected before launching
the desktop. Press Right into the village at 20, 12. Check the joining
city, mercenaries, treasure, deserted site, hostile village, scrolls
and nomads. Close the new city report or keep the current government
as applicable. The unnamed town in the test catalog uses its tile in
the report header. Open Log & tools, read the result, then Locate.
Each click returns to 20, 12 with the same active unit or none.

Village, landing and uprising notices link only to a known site in the
recipient's current map. Recheck the live notice, controller and action
state on click. Restored text history has no synthetic links. The X11
site exercises cover village outcomes. Landing and uprising trigger
coverage comes from W06, without a separate desktop capture of either.

The [desktop controls](validation/m5a-village-controls.json) include
the advisor probe's native ransom tests. Pay 500 gold at Ransom Harbor
and retain the city, or refuse and lose it. Repeat from each pre-encounter
save and compare the world and both random streams. The rendered literal
placeholder in the authored test message is intentional. Binding, hotseat
and bundled saves also ran. W06, U02, F04 and P06 passed 323 focused cases.
All 3,324 native cases passed.

## Worker exercise

[Thirty production desktop runs](validation/m5a-work-radius.json) use
the order driver with `--radius workers|tiny|crowded|flatborder|wrapborder`,
each with `--route key` and `--route pointer` at 800×600, 1200×850 and
800×600 logical at 150%. The saved starts are authored cleanroom inputs.
The receipt comparison requires identical prepared reports, transfers and
resulting economy across routes and sizes for each start.

- Open Hazel from the map in View mode. Inspect every diamond by pointer
  or from W with directional keys. Hit both sides of the center/northeast
  boundary and the east gap. Try Pine's shared tile 1 and unexplored 12.
  Neither changes the assignment. The flat edge has 12 targets instead
  of 21. The cylindrical case assigns index 4 across the seam to x=79.
- With no free specialist, release a worker, change the entertainer to a
  tax collector (S then Space on the keyboard) and work a different tile.
  In the size-one case check the size-five refusal. Verify food, shields
  and trade against the actual worked yields, stock and remaining turns.
  Compare automatic allocation from an idle tile with no spare citizen
  and from center after releasing a worker. Both reproduce initial labor.
- The size-five interior starts with 12 food, 10 eaten and 7 shields.
  Moving from index 2 to 0 costs one shield and changes 7 turns to 8.
  Check Happiness and resize without losing the change. Cycle to Pine
  and back. Reject an empty rename, accept holly and inspect its map
  label. Reopen the same city from F1, close back into the report.
- Pan City View for both cities. Return by Enter or the on-screen button.
  The size-24 case has disorder, a food deficit and six entertainers.
  Pan past 20 improvements to the wonder and return with Escape.
  The prepared reports stay unchanged throughout illustration viewing.

At minimum width the first label was cut off, the crowded strip hid
specialists and a failed rename exposed an internal code after recalculation.
The revised heading, grouped mood counts and shared error handling address
these findings. A floating tooltip interfered with target traversal. The
fixed detail below the map and accessible help now carry that information.
[Control checks](validation/m5a-radius-controls.json) cover desktop binding,
advisors, hotseat and bundled saves. P06, C02–04 and C06 passed 115 cases.
All 3,324 native cases passed.

## City unit orders

[Ten desktop exercises](validation/m5a-garrison.json) load a native
city with a damaged guard from Pine and a unit supported by Hazel at
Pine. Run the order driver with `--garrison` at both window sizes.
Inspect both markers on the support map and return to Units & trade.
Open either roster. Escape and switching tabs leave the report intact.

- **station** Open the guard's home. Return to Hazel, sleep the guard,
  clear orders, set home to Hazel and fortify. Check both support entries,
  spent movement and removal of the ineligible actions.
- **recall** Order the unit at Pine home. Quick save and decode in another
  process. Verify the unit still at 22, 20 and its Go To destination at
  the supporting city 18, 20.
- **recallvisit, activeclose** Locate without changing the unit. Activate
  while remaining in the city, then activate another unit and close.
- **removeguard** Keep the unit once, then confirm disband. Check its
  removal from the roster and the 25-shield credit in Hazel (2 to 27).

City-specific orders validate both live targets and their relationship
on admission and execution. Map activation and disband use their existing
command paths. The [control probes](validation/m5a-garrison-controls.json)
cover binding, hotseat, advisors and bundled saves. P06, U01, U04–05,
C02–03 and C06 passed 304 focused cases.
All 3,324 native cases passed.

## Production chooser

[Four native desktop runs](validation/m5a-industry.json) at 800×600 and
1200×850 used the synthetic Prince city Hazel and the real C06 chooser.
Run the unit orders desktop driver with `--industry select` or
`--industry switch`. C opened on the current unit. The restrictions
list explained the existing Palace, which had no selectable reply.
Help showed the scenario rules fallback for a unit, improvement,
Capitalization and wonder. Escape restored the same question and focused
the corresponding row. These captures do not establish authored article
coverage. A same-category switch retained 36 shields. Cancelling the
first penalty left 36, accepting left 18 and a subsequent wonder switch
left 9. Both confirmations focused Cancel.
[Desktop control regressions](validation/m5a-industry-controls.json) covered
advisor, binding, hotseat owner and bundled start, resume and autosave.
P04, P06, C06 and A02 passed 122 focused cases.
All 3,324 native cases passed.

## Production advice and transactions

[Desktop input](validation/m5a-deals.json) at 800×600 and 1200×850 used
`--industry advice`, `purchase`, `disorder`, `poor` and `sell`. Advice
showed both A02 alternatives and left the current build alone. Unit,
building and unrestricted automation selected unit 2, improvement 3
and unit 2 respectively. Cycling away and back preserved the automatic
build and a manual choice cleared automation. These synthetic cities
use fallback text. The authored advice probe separately checks notice
delivery and stable repaint with no additional random draws.

Declining preserved stock and treasury. Buying the remaining 14 shields
cost 37 gold and left 263, with the unit still due for city processing.
Disorder and insufficient funds offered only Close. The sale case clicked
the protected Palace, declined and accepted the 80-gold improvement sale,
then clicked the disabled second sale. Ownership, remaining upkeep and
treasury matched each result. These checks cover ordinary play. The
scenario edit exemption follows the same C06 predicate as the command.
[Desktop probes](validation/m5a-deals-controls.json) passed for the advisor,
bindings, hotseat owner, bundled startup, resume and autosave. P04, P06,
C06 and A02 passed 122 focused cases.
All 3,324 native cases passed.

## City turn review

[38 desktop runs](validation/m5a-news.json) used the production desktop
and the unit orders driver's `--cargo` fixtures at 800×600 and 1200×850.
The log retains authored wording and adds item art and event-time stores
when available. Older saved history has no inferred target or illustration.
The initial abandonment run observed an outgoing prompt after its reply.
The recorded driver waits for a new live interaction and enabled control.

- **CI01**. After the trade unit's load choice and research question,
  Juniper opened with Proceed. Clicking it or pressing Escape restored the
  same command and active unit exactly one turn later. With zoom disabled
  the mandatory cargo decision still ran and no visit opened.
- **CI10**. Review build opened a completed temple. C06 retained the manual
  item until the player chose a unit. Automatic production picked a unit
  without that input. An invalid repeat preserved the stock, obsolescence
  upgraded unit 2 to 3, and the diplomat appeared with its completion
  notice. Both responses to the last citizen's settler were checked against
  the surviving cities and units. Keep city had focus and Enter preserved the city. A deliberate click
  abandoned it. The lost city's notice had no Zoom target.
  Wonder completion is tracked under CI13.
- **CI11**. Famine reduced size three to two, a missing aqueduct stopped
  growth, and both growth and food warnings remained readable. Two of
  four guards were removed for lack of support. Unpaid upkeep sold the temple
  for 40 gold. Each live report opened the affected city and returned to
  the same turn and log.
- **CI12**. Disorder, restoration, revolution from democracy to anarchy,
  and both celebration transitions were checked against the resulting
  government or prepared city flags. Revolt retained both messages.

[Control probes](validation/m5a-news-controls.json) cover advisor,
binding, hotseat and bundled startup, resume and autosave. P06, C03–C07
F04 and V02 passed 352 focused cases. An earlier full run failed the F04
famine wording check. The corrected message preserves the food shortage
subject and states the population loss.
All 3,324 native cases passed on the corrected build.

## Wonder races

[Fourteen virtual desktop runs](validation/m5a-wonder-races.json) used
prepared native saves at 800×600 and 1200×850. In the city chooser
switching to a wonder, changing to an expired wonder and switching
back to a unit left 18, 18 and 9 shields respectively. Rival near-completion
and withdrawal appeared in order without exposing a city name or link.
Completion named Shore and prevented a second build at Juniper. The
destroyed-wonder case checked unavailability separately.

Local completion showed the movie with stock media. Skip restored the
illustration. With media absent the already obsolete wonder used the
illustration directly. Continue opened the applicable rules once, including
the cause of obsolescence. Review build returned to the city's facilities.
These are cleanroom fixtures, not observations of original playback.

[Desktop controls](validation/m5a-wonder-controls.json) cover advisor
presentation, binding, hotseat privacy and bundled startup, resume and
autosave. C06, C08, P10 and V03 passed 172 focused cases and the full
native suite passed 3,324 cases.

## Capture and capital

[18 desktop runs](validation/m5a-capture.json) used authored native starts
at 800×600 and 1200×850. These are synthetic cleanroom encounters. The
defensive runs advanced a turn through a rival attack. The attacking runs
moved a unit into Ashford.

- CI14 covered taking two wonders, selecting a captured advance before the
  required city report, recapture, the partisan reaction, plunder and the
  rival's abandoned build. The ally on either side saw the corresponding
  outcome and the eventual elimination without private proceeds or a link
  to the captured city. The former owner saw both losses and could only
  revisit the surviving city. Scrolling the log and returning from Zoom
  preserved the notices.
- CI15 covered a 1,000 gold offer with 4,000 in the treasury. Decline had
  initial focus. After capture and turn processing Reserve contained the
  palace only on acceptance. The final balances were 2,320 and 1,319,
  including upkeep. Separate attacking runs checked a rival escape and
  the distinct civil war branch with a new rebel civilization.

[Controls](validation/m5a-take-controls.json) cover binding, hotseat,
advisors and bundled startup, resume and autosave. C09, V01, V03 and P06
passed 201 focused checks. The native suite passed all 3,324 cases.

## Turn news

[Eight desktop runs](validation/m5a-weather.json) at the two review sizes
check CI16 against prepared native positions. The W05 starts set pressure
to 11 or 16 and the pollution counter to 20 independently of visible
improvements. They reveal the map to the test player. At 12 the warning
left the observed terrain totals unchanged. Crossing 16 produced the
transformation notice and changed those totals.

Juniper's ordinary pollution run gained one visible polluted tile.
Locate returned to (24, 20) without changing the active unit. Zoom opened
the size-12 city. In the disaster run six tiles showed pollution and
Juniper fell to size six. The power plant was absent on inspection.
Both runs retained disorder and the separate environmental notice.
The earlier [capture runs](#capture-and-capital) show the 500,000
population prompt and an allied loss followed by elimination.
[Abandonment](#city-turn-review) checked a destroyed target without Zoom.
The synthetic launch fixture retains an earlier blank founding name.

[Control checks](validation/m5a-weather-controls.json) cover binding,
hotseat, advisors, bundled startup, resume and autosave. W05, F04, V01
and C04 passed 242 focused cases. All 3,324 native cases passed.

## Hotseat city management

[Two generated games](validation/m5a-seat-city.json) used seed 99, two
human players, an unlimited timer and the [city review driver](testing/README.md)
at 800×600 and 1200×850. These are automated desktop inputs, separate
from the live hotseat review.

- After authentication, open Hidden One through Find City. Release worker
  15, inspect the specialist, assign tile 3, then visit Happiness, Map,
  Automation, Info and Units. Cancel the settler orders, inspect City View
  and check that the palace cannot be sold.
- Change Phalanx to Warriors, keeping three shields. A purchase costing
  16 gold was unavailable with an empty treasury. Check the concealed handoff
  and second seat. Return with the first player's password, verify the new
  assignment and production, move the remaining settler twice and found
  Hidden Two. Verify one Warriors unit and cycle both cities before closing.
- The first check ran before the palace control was arranged. Waiting for
  the control fixed that test. Both initial extended runs then ended with
  `operation_exception`. A diagnostic repeat timed out capturing a window.
  The next traced the failure to command effects when unit production
  finished during a round with no player actor. Both corrected runs
  reached city cycling. A concurrent build invalidated the first corrected
  runs' artifact hashes. The linked runs repeat the sequence against stable
  builds with explicit graphics and font packages. One 1200 run timed out
  opening the password menu. The repeated pair waits for the authenticated
  map to finish drawing before the menu check. The round publishes the change and the owning
  seat still receives its separate production event.

[Control checks](validation/m5a-seat-controls.json) covered desktop
bindings, hotseat, advisors and bundled startup, resume and autosave.
All 3,324 native cases passed.

## Article navigation

[Desktop runs](validation/m5a-book.json) extend the [Civilopedia](#civilopedia)
checks. The PNG headers show that both historical generated category
passes ran at 1200×850. The driver resized only before targeting.
[Corrected runs](#about-and-credits) verify all seven category captures at
both sizes after moving resize before Help. The hotseat runs below used
their own sizing. In generated play, use `--gesture-width` with
`--civilopedia` in `run_generated_desktop.py`. Open all seven installed
categories, follow a related link where present and return. Search for
Monarchy and check its government terms. The first Back test left Escape
without a keyboard target when Back disabled itself. The article now takes
focus. Both runs continued through a round and produced identical saves.

In `run_hotseat_desktop.py --city-review` at both review widths, open Help
for Phalanx, Barracks and Colossus. Check the illustrated page, authored
description, rule identity, original production question and focused reply
after Escape. Continue through the private handoff and completed production.
The installed descriptions and art stay local.

[Regression checks](validation/m5a-book-controls.json) include a replacement
unit and its advance, Monarchy and Democracy, alternate access via the Statue
of Liberty, duplicate concept names and Back to a scrolled article. The
research fixture now checks editor state before enabling it. The 275
Civilopedia checks, 1,587 advisor checks, owner and binding probes, bundled
startup, resume and autosave and all 3,324 native cases passed. These are
cleanroom desktop checks. The independent play comparison remains open.

## Turn guidance

[Bundled desktop runs](validation/m5a-guide.json) use
`run_title_desktop.py --reports` at 800 and 1200. Follow the first-move
illustration to Settlers, press Escape and compare the original command
and focused reply before Continue. Each run continues to 27 report routes.
The first layout duplicated dismissal with Cancel and left a console below
Continue. The revised layout places the illustration on the related article
and leaves a single acknowledgement. Escape also dismisses the guidance.

[Control checks](validation/m5a-guide-controls.json) include native restore
into authored city guidance, Help without a new submission, return to
the same interaction without advancing gameplay randomness and stale link
rejection. F04 retains its existing timing and Tutorial setting. The native
checks cover the previous unillustrated checkpoint format and reject a
mismatched article. All 3,324 native cases and 1,591 advisor checks passed.
This covers turn-start hints only.

## Contextual tips

[Desktop receipts](validation/m5a-hint.json) include these real window
exercises at 800×600 and 1200×850. The inputs are bundled content or
authored local fixtures. They do not establish original-game observations.

* `run_title_desktop.py --tutorial --reports WIDTH` follows first move,
  B, name, city confirmation and first production. Read Granary, return
  to the same player state and dismiss. Generated positions vary. A start
  that runs out of units may ask for research before returning to the map.
* `run_unit_orders_desktop.py --cargo mining` checks a worker near Juniper
  on custom hills with movement cost one. Mining and Roads arrive in order.
  `military` and `caravan` check newly produced units. Read the exact unit
  and dismiss with the button or Escape without changing the play snapshot.
  Early runs exposed empty Help with a sparse catalog and Escape clearing
  map selection before tip dismissal. Current rules fill absent articles.
* `--foreign republic` selects Republic, settles rates, checks the tutorial
  subject and dismisses it without changing the accepted result. The first
  driver clicked an unarranged button. It now waits for a live hit area.
* `--cargo teach` opens guidance alongside the research choice, then
  reviews the disorder notice. Follow both steps back to Happiness in
  the same city and return to the log. `persistent` checks Escape during
  prolonged disorder at Prince with Tutorial off. `king` and `riot` cover
  suppression at King and on first disorder with Tutorial off.

A bundled regression caught the first tip hiding “End of turn” after the
last settler founded a city. The status now shows both the wait and the
dismissal key. Drop and go-to instructions take priority while targeting.

[Owner and UI checks](validation/m5a-hint-controls.json) complement the
3,324 passing native cases, including U04 active-cycle tests for tied and superior nearby sites, expansion,
irrigation, the worker repeat gate and damage thresholds under autoplay.
Tutorial art and actions are private to the recipient. Dismissed tips do
not execute orders. Live notices carry links, while older history retains
only its text. P06's foreign-owner CITYSTUFF branch requires a foreign
management window. The local client only opens owned management windows.
Foreign intelligence and capture reports remain separate.

## About and credits

[Window checks](validation/m5a-credits.json) cover Civilopedia → About
(9f0) at 800×600 and 1200×850. In each run, check Base game, Multiplayer,
Fantastic Worlds and Scenarios, return to the map and compare the current
command and player observation. Use Close in bundled play
(`run_title_desktop.py --credits --reports WIDTH`) and Escape with
installed text (`run_generated_desktop.py --civilopedia --gesture-width WIDTH`).
Page Down, End, Page Up and Home move through the long base roll. Changing
editions resets the scroll position. In the first trial Page Down failed
after menu focus returned to the window. The open viewer now handles navigation
keys that reach the window and restores focus after layout. At the smaller size the
installed credits could start with an entire page of leading space.
Manual scrolling now begins with the first text and keeps group breaks.
A driver error during resize left the subsequent targeting check without
its height. After passing the size through, both generated runs passed all
33 checks. The title has no separate About command.
P05 disables the menu item in hotseat. [Desktop checks](validation/m5a-credits-controls.json)
also exercise the separate credits viewer, missing content, private return,
literal text and restored documents after removal of their sources.

Pointer hover obscured the Dismiss and Review city labels in the earlier
HL08 captures. Both labels remained legible under the pointer with the
shared hover colors in the new Mining and disorder runs.

## Scenario messages

[Ten window runs](validation/m5a-scenario-dialogs.json) on local fixtures
at 800×600 and 1200×850. The source of the dialog sets the heading.
S02 supplies lines and separate media actions. The current scripted choice
schema supplies prompt, labels, detail and optional text input. Neither
supplies a separate title or picture. S01 briefings retain their own title,
dates and permitted art. No message contents are interpreted as commands.

- `run_scenario_desktop.py` expanded the numbered field to 0. Cancelling
  during loading preserved the current game. Both runs passed 14 checks.
- `run_native_scenario_desktop.py` preserved literal %STRING0 and Unicode
  across multiple lines. Read from the beginning to “End of dispatch.”
  using the wheel. The second event opened at the top with a single
  Continue button. Verified the French briefing, fallback, save and next
  round in 13 checks each. The first short fixture fit at 1200×850.
  The longer fixture exercises scrolling at both sizes.
- `run_hotseat_desktop.py --native-save --custom-scenario data --native-scenario`
  with `--turn-event initial` and `--turn-event next-round` saved a pending
  event, restored in a new process after removing inputs, checked concealment,
  compared the command and player state and completed it once. The event
  changed the intended treasury by 31. Checked a further save, reload and
  ordinary handoffs. With `--scenario-scripts` on the optional launcher,
  pause, save, reject corrupt input, cancel approval, then restore the
  private question in a fresh process and resolve one branch. Both choices
  and Cancel remain distinct. No secret is included in the ledger.
- The first pending-save test rejected OC2GRC07. Its validator now accepts
  the production launch-media version with checksum verification. One timed
  setup handed off before password entry and one post-reply save menu
  timed out. Reruns used the same timer settings. Runs overlapping source
  changes or launched with missing paths are excluded.

[Desktop regressions](validation/m5a-cards-controls.json) include private
owner and bundled return paths. All 3,324 native cases passed, including
S02 expanded-text retention, wave search and CD retries. Native fixtures
request audio. No physical sound or independent original behavior is
certified by these runs.

## Cheat mode and unit creation

[Six X11 runs](validation/m5a-cheat.json) at 800×600 and 1200×850
used disposable worlds. Reviewed the focused warning, map status,
veteran portrait, filter and placement controls, protected map and
capacity message at both sizes.

- Generated single player with installed data, `--cheat-review`. Open
  701 from Cheat and escape. Decline Ctrl+K, repeat the chord and accept.
  Check the mark and 711 availability, disable and reenable without
  another warning. Open Create Unit, expand the type list with both
  filters, set veteran and cancel. Shift+F1 restores the filters.
  Create once, verify the roster increase, close, disable, finish a
  round and save. Ten checks per run.
- Protected hotseat, `--city-review`. After authentication Ctrl+K
  leaves command and observation intact, with the toggle disabled.
  Complete the private city and handoff exercise, 38 checks per run.
- Bundled `--cargo fullarmy`. A synthetic count alone failed to exercise
  the limit, even after filling allocation holes. The final fixture uses
  1,949 actual defenders. End turn, answer research, inspect Juniper and
  the log. The capacity notice appeared once in the reviewed log with
  no extra unit. Shields and the production target remained. Six checks
  per run. The separate editor probe checks slot reuse and exhaustion.

[Control results](validation/m5a-mode4-controls.json) include 4,736 editor
checks, binding and hotseat owner, and 396 bundled checks. A pilot
selected the first command tagged editor instead of Edit world. The
retest distinguished general and dedicated commands. Password-prompt
and first scenario warnings have editor coverage. No network result.

## Map visibility and human control

[Two generated X11 runs](validation/m5a-observer.json) with installed
data and `--cheat-review` passed 18 checks each. At both sizes inspect
the ten map choices and the separate roster of three living civilizations
plus No human. Check Shift+F2, Shift+F3, menu commands and cancellation.
Apply Reveal all and Normal view. Y and repeated Shift+Y toggle the
full map once per press. In the Japanese view, Y preserves slot 2 as
the view and local human. On returning to Roman view, Normal view clears
the view slot. Transfer control to the Japanese and back during turn one.
The named view retained the cursor on unexplored ground. Its minimap
showed known land. The human transfer followed the new active unit.

The initial dropdown left selection unresolved. Escape missed a list
after menu dismissal. Pilots also showed duplicate Roman labels and
a stale full-map message. The final roster identifies slot zero and
inactive slots. The status follows current visibility. The driver now
waits for menu layout after rebinding. An older probe expected a combo
box and an extra close. The [control rerun](validation/m5a-mode10-controls.json)
checks the dedicated list, command return, stale rejection, No human,
round pause and restoration alongside private and bundled play.

## Throne upgrade

[Generated desktop runs](validation/m5a-upgrade.json) passed 21 checks
each at 800×600 and 1200×850. In cheat mode with an active unit, Q
opens the illustrated P09 upgrade choices. Escape leaves the room
unchanged. Repeated Shift+Q followed by a pointer choice at the smaller
size or Enter at the larger size raises the arch to level two once.
The other pieces remain unchanged and progress reads zero. Inspected
the choice list alongside the room and the resulting illustrated arch.
The first pilot compared a later cancellation to the pre-upgrade
revision. The corrected driver checks one revision before continuing.

[Control checks](validation/m5a-mode12-controls.json) include desktop
bindings, hotseat ownership, advisors, editor and bundled play.
All 3,324 native checks passed including S03 editor replay and native
restoration (result SHA-256 `9495c129d3dd0edc1883319f64d803c58aeca00ab41f3a01a0a683c96aaa46d9`).
These runs cover the Q portion of ED23.

## Civilization edits

[Generated desktop runs](validation/m5a-civilization.json) with installed
data and `--cheat-review --editor-case civilization` passed 14 checks
each at 800×600 and 1200×850. Used menu entries and Shift+F4, F5, F7
and F9. Cancelled the year draft, then entered 65573 and observed turn
37 and year −2200. Restoring turn one restored the original date.
Treasury entries of 30001 and −5 produced 30000 and 0 in the Roman
editor and the main display. Opened the seven government choices and
cancelled. The first elimination pilot selected Caesar with one Down
from no selection. A visible roster now shows the selected ruler beside
the confirmation. Both runs checked the warning names Tokugawa of the
Japanese and cancelled. Inspected the date, treasury, government and
confirmation captures.

[Desktop controls](validation/m5a-mode15-controls.json) include the
classic menu destinations, government decisions and restoration in
`DesktopEditorGovernmentChecks` and confirmed elimination in
`DesktopDestructionChecks`. The latter checks removal of the selected
civilization, cities and human control and refresh of the roster.

## Research and technology edits

[Generated desktop runs](validation/m5a-knowledge.json) with installed
data and `--cheat-review --editor-case knowledge` passed 10 checks each
at 800×600 and 1200×850. Opened completion through 731 and Shift+F6
and dismissed the draft. Opened the technology list through 732 and
Ctrl+Shift+F6. Gave and removed Advanced Flight, checking the same ID
and name and the reversed knowledge flag after each edit. The first
layout clipped a seventh row. Inspected six full rows after resizing
the list, with the selected subject, prerequisite status, grant or
remove action and application feedback visible together.

[Desktop controls](validation/m5a-mode17-controls.json) include
`DesktopEditorChecks` for bulk knowledge and loss,
`DesktopEditorTechnologyChecks` for pending decisions and
`DesktopEditorCompletionChecks` for the normal completion path,
including Help and restored decisions. Removing a technology does
not undo the other consequences of granting it.

## Terrain and stack deletion

[Generated desktop runs](validation/m5a-ground.json) with installed
data and `--cheat-review --editor-case ground` passed 14 checks each
at 800×600 and 1200×850. Applied Railroad at (69,15), inspected
the grassland preview and both road flags, switched to View and
repeated at (71,15) with Ctrl+Shift+F8. Shift+F8 and menu 748 each
reset the retained choice while preserving applied features.
Ctrl+Shift+D cleared an empty tile and a newly created two-unit
stack without moving the cursor. Menu 750 did both with a trailing
U04 focusActive(0) step and returned to the original unit at
(69,15). Checked unit counts, effects, cursor position and captures.
The supplementary world editor retains its confirmation.

[Desktop controls](validation/m5a-mode21-controls.json) include menu
deletion on a city tile and an empty stack, terrain replacement,
stale drafts, supplementary destruction and hotseat ownership.
An initial implementation exposed refocus as an ordinary player command.
The S03 scenario editor boundary test caught this in the first full run.
The corrected trusted deletion operation also passed a queued native
restore and replay comparison with one focus effect. See
[replay version 40](replay-format.md#menu-stack-deletion-version-40).
All 3,324 native checks passed (result SHA-256 `00a07ae095d7a73ce3faaed67f050b3537452bc027196e22c00a07b8e5857a8f`).

## Unit and city editing

[Generated desktop runs](validation/m5a-objects.json) with installed
data and `--cheat-review --editor-case objects` passed 12 checks each
at 800×600 and 1200×850. Created two settlers, founded Rome with the
original settler, opened menu 755, cancelled and reopened with
Ctrl+Shift+U. Chose the second unit, discarded a damage draft of five,
then set three damage and assigned Rome as home. Inspected the 17/20
and 20/20 HP rows and reselected the unchanged first settler. Menu 760
set Rome to size four. Ctrl+Shift+C reopened the city and set 31 shields.
Checked the selected actions and applied feedback, then played through
the next round and saved.

The first driver clicked the old position of the founding report button.
After correcting the layout read, Escape missed the stack list and the
numeric field cleared applied feedback on refresh. Fixed both and kept
the selected action after Apply. The turn check also needed to close
Messages and tools after preparing the city and skip the two settlers
through the map. [Desktop controls](validation/m5a-mode28-controls.json)
exercise cancelling a city draft, changing its owner, a vanished source
and destination and choosing the second of two same-name, same-owner
sources. The refreshed city shows the copied improvement and preserves
its own palace status.

## Rulers and scenario preparation

Installed-data X11 runs at 800×600 and 1200×850 used `--cheat-review`
with each of the following editor cases. Inspected the ruler roster and
direction, scenario list with values, folder warnings and save result.

- [King](validation/m5a-king.json), 11 checks per size. Edited Caesar’s
  attitude toward Tokugawa to 217, checked the opposite direction, switched
  back and reopened with Ctrl+Shift+K. The first pilot tried to dismiss
  the mandatory research question. Accepted Alphabet in the retest and
  checked the ruler, research and relation on return.
- [Parameters](validation/m5a-parameters.json), nine checks per size.
  Cancelled a scenario name and used Ctrl+Shift+P to stage and apply a
  research multiplier of 16 tenths and toggle objective victory. An early
  control test lost the applied message on a delayed text change. Switched
  to immediate clearing on edit. The revised test compares the actual rule
  flags after each change. The restored scenario showed the same name,
  calendar, research cost, objectives, victory thresholds and toggles.
- [Folder](validation/m5a-folder.json), 14 checks per size. Used a temporary
  copy of selected data, cancelled folder preparation, then used Ctrl+F.
  Rejected a period and an existing name, checked the sentinel contents,
  created DESKTOP/DESKTOP.SCN and turned scenario mode off. Cancelled
  menu 770 in the native file chooser. Ctrl+Shift+S saved campaign.scn in
  the temporary root. Both output hashes are recorded.

[Desktop controls](validation/m5a-mode35-controls.json) include scenario
parameter changes, native restoration, mode transitions, output failures
and classic scenario decoding. These are cleanroom runs.

## Editor entry and keyboard focus

[Installed data and staged scenario runs](validation/m5a-editor-entry.json)
used `run_generated_desktop.py --cheat-review --editor-case rules`. The
original dedicated editor used most of the window before a draft existed.
The new centered entry shows the subject and scope, with focus on Begin.
At 800×600, Enter opened each of the six rule drafts and Events. At
1200×850 the pointer opened them. Both runs expanded to the editing
layout, exercised the working controls and returned to play. City graphics
keeps its immediate preview. The entry never starts an implicit edit.

[Control checks](validation/m5a-intro61-controls.json) include editing,
handoff, bindings and bundled save restoration. The first bundled attempt
reused an output directory and aborted. Only the new, isolated bundled
run counts. The generated editor receipts were archived under modeintro61
to distinguish them from the earlier city cheat records.

## Rule editor controls

[Generated desktop runs](validation/m5a-rule-editors.json) passed 30
checks per size using installed data in disposable scenario directories.
Open each of the eight Editor commands by menu, dismiss and open by
Ctrl+Shift+1 through 8. The selected editor has a fixed heading and
close or cancel action above the scrolling fields. Compare first and
last city styles including walls, inspect the unit, improvement, tribe
and terrain artwork and expand and dismiss technology and effects help.
The technology capture shows units and advances using the current row.
Command results here cover entry and return. Variant coverage for
terrain, tribes and events is tracked separately.

[Desktop controls](validation/m5a-mode42-controls.json) include 4,747
editor results, bindings, hotseat ownership and 396 bundled checks.
Reopen a changed prerequisite and inspect its unit dependency. Verify
help preserves an invalid effect and selection before clamping a large
value. Check staged building and wonder edits, expiration restrictions,
icon targets and correction before publication. Inspect imported city
pixels, individual sprite edits and accepted graphics restoration.
Check unit ability cancellation and publication, event name linkage
and native resave with renamed sound bytes after removing the source.
An early editor probe assumed the heading scrolled with the content.
The corrected probes scroll the body to the last controls.

## Terrain layers

[Real input](validation/m5a-terrain-art.json) passed 33 checks at each
size. From the selected desert row open Textures and overlays and expand
the layer guide. Inspect the installed base, coast and river images on
changing the group without selecting an import file.
[Control probes](validation/m5a-mode44-controls.json) select base and
special rows, all 16 connections each for forest, hills and mountains,
24 detail choices, 20 river and mouth choices and all 32 coastline
quarters. Check a visible current image for each target and retain the
parent row on return. Terrain edits cover movement, defense, yields,
irrigation, mining and transformation with two omitted resource rows
preserved. The asset probes check target pixels through save and restore.

## Tribe names and cities

[Installed desktop runs](validation/m5a-tribe-names.json) passed 36 checks
per size. Use Edit King → Identity → Edit names, accept the new leader,
people and adjective, then inspect the tribe editor. The captures show
the local names alongside Caesar and Livia and the 44 Roman city names.
Close and reopen the tribe editor with Ctrl+Shift+6. Compare the leader
and city text again. This is an editor reload. C01 selects cities using
the rule plural even when a civilization has a custom name.

[Control probes](validation/m5a-mode46-controls.json) show separate
numbered choices for duplicate plurals, check the selected leaders and
exercise government, title and commodity changes, including rejection
and reload. S04 stages traits and style and rewrites applicable scenario
CITY headers separately. Check absent, written and failed CITY outcomes
and unchanged home data. Inspection uses the live ordered catalog
without advancing its cursor. No draft or save format change.

## Event authoring

[Desktop input](validation/m5a-event-authoring.json) passed 41 checks
per size. Choose Turn, open matching help, then add a Move units action.
Select four ordered corners on the current overview, undo one and replace
it. Escape from destination selection preserves the typed value. Select
again and apply. Pick two creation locations, discard that draft and
return to the accepted action list. The overview uses the current
observation. Typed coordinates remain available for locations outside
that view and exact corner ordering.

[Integrated checks](validation/m5a-mode50-controls.json) include all nine
trigger drafts, all twelve classic action drafts and their help. Test
wildcards, unknown city confirmation, invalid turn, multiple text lines,
ten creation pairs, clamping, the applied action order and selection on
reload. An oversized message leaves the previous text usage and the
open draft intact. The meter uses the live host budget. Cancel a deletion
and then a whole session. Verify backup and classic export, retained
native text after failed encoding, and scenario event interchange.
The first picker build caught early callback registration. A duplicate
test declaration also failed compilation. Both were corrected before
the recorded runs.

## Pixel and sound tools

[Generated desktop input](validation/m5a-pixel-art.json) passed 44 checks
per size. Open the last walled city slot, select a palette color and
paint. Compare captured RGB pixels in the enlarged grid and actual-size
image. Both changed and Undo restored both exactly. Cancel back to the
same slot. The first pilot lacked EDITORPT.GIF. An early 800×600 layout
clipped Cancel, and a concurrent rebuild invalidated the larger run.
The recorded runs include the backdrop and show the whole action row.

[Control results](validation/m5a-mode53-controls.json) include unit
anchor and line input, swap and undo, selected and bulk imports,
sheet output failure with retained accepted pixels, and target checks
across native restoration and replay. Unit sound controls exercise
file choice, cancellation, accepted audio surviving parent cancellation
and cold restore. No original media is included in the evidence.

## City cheat actions

Combine [Shift menu previews](#shift-menu-previews) and [Throne upgrade](#throne-upgrade)
with [city actions](validation/m5a-city-cheats.json). In generated single-player
with installed data at both sizes, accept the cheat warning, create two
settlers, found Rome and Veii and open Rome from View. Choose a free Settlers
unit beside the regular production choice. Acknowledge the named receipt, check
the new unit and unchanged shields. Clear the unit with Ctrl+Shift+D. Shift+D
on the empty city defaults to Keep. Retain both cities, then choose Disband
from Orders, confirm removal and check one remaining city, the surviving unit
and a subsequent round. These are automated X11 runs with screenshot review.

The pilot that removed the only city ended in defeat. Two attempted coastal
sites refused founding on ocean. The final fixture uses land at (66,14) and
opens Rome directly before removal, avoiding a redundant console preparation
afterwards. Exclude the pilot whose source changed during formatting.
[Control regressions](validation/m5a-mode61-controls.json) cover editor and
binding behavior with 5,049 editor checks and 396 bundled checks.
Release FoundationProbe passed 3,325 cases (local grants-native.json SHA256
`e61b273cb7042e42355a2f3d2cd46f2e0b70384692f5df18d70afbf1dacd72f0`).
Native C06.session-free-items also checks refusal without
cheats, a unit, improvement, wonder and a spaceship component choice without
spending city shields or gold. These grants and city removal require
single-player cheat mode. They confer no hotseat authority.

## Shared prompt order

[Desktop retest](validation/m5a-prompt-order.json) repeats the 12
city-action checks per size. The production list now shows another row
at 800×600. The reply console stays below the choices and Cancel after
repeated prompts. Both seats expand the reply console in the
[binding checks](validation/m5a-visor-controls.json), write private text,
dismiss, and verify collapse and clearing. Rebinding rejects stale replies.
The 1,591 advisor checks include French option labels after removal of
the source directory, a literal ampersand and keyboard selection. The
first advisor process was terminated. Its isolated rerun passed.
See [Options and privacy](#options-and-privacy), [Event authoring](#event-authoring)
and [File selection](#file-selection) for field, list and numeric controls.

## Keyboard aliases

[X11 runs](validation/m5a-input-aliases.json) at both sizes with
`--order aliases` enable Enter closes city, switch to View and compare
all eight directions and their keypad keys against P05 coordinates,
unit records and the observation revision. Caps Lock+C opens Find City.
Space opens Harbor. Cycle Harbor and Juniper using arrows and keypad
2/4/6/8. Return dismisses City View alone. The pilot ignored Shift+X
because the handler rejected all modified keys. The corrected city
handler accepts shifted letters with the existing editing and modal
guards. Shift+X closes the city. Repeated Shift+V returns to Move once.

The first extended opening left keyboard navigation on a menu after
ending turns with the button. The intended road command reached the
Revolution question. Keep government returned to play. End turn now
focuses the map before submission can disable its button. In both
`--turn wait` runs click End turn, verify map focus and move the View
cursor one tile west without changing any unit. [Control checks](validation/m5a-keyfocus-controls.json)
include binding, hotseat, 1,591 advisor and 396 bundled checks.

## Established empire

[Two automated X11 passes](validation/m5a-empire.json) through a prepared
ordinary save with 18 cities and 36 units. Use
`run_unit_orders_desktop.py --order empire` at 800×600 and 1200×850.
The test uses synthetic rules with bundled menus. The first draft left
unvisited cities with empty totals. The retained fixture calculates their
economies before saving so the initial F1 report has the actual yields.

- In F4 scroll down to Unrest. Open Juniper #19, inspect disorder and
  both garrison orders, then Escape. Reopen via Return without a click.
  Scroll to the top and visit the smaller Juniper #2. Both names remained
  distinguishable by number. Each returned to its previous row position.
- In F1 click the first city, Escape, then Tab and Enter through the next
  17. Check slot and token for each visit, including rows below the fold.
  The last row stayed visible in both layouts. Return to the map and press
  Left. Only the initial settler moved, from (22,20) to (20,20). All 17
  fortified units and 17 sleeping workers kept their positions and orders.

[Controls](validation/m5a-empire-controls.json) cover reports and bundled
play. This exercises the long lists and keyboard focus. Judging the pace
and finding trouble without prompts still requires the unassisted run.

## Automated opening

[Two fresh profiles](validation/m5a-extended.json) reached 30 completed
rounds through the bundled title with `run_title_desktop.py --reports 800
--tutorial --extended` and the 1200 variant. This is supplementary X11
automation. Neither a human playthrough nor a matched starting position
is claimed. The two generated maps and initial settler counts can differ.
Use an opening with an accessible land tile, enough growth to produce a
settler and a road job that finishes within the exercise.

- Found Babylon, follow production guidance to the article and back,
  unassign a worker, use center assignment, change production to Settlers
  and choose research. Explore, issue r, observe the road order, check
  that the same settler finishes work and continue. At 800×600 the short
  job finished by round 2 between checks. At 1200×850 the order remained
  active at rounds 15 and 16 and finished by 17. Inspect the screenshots
  of the remembered road. Every recorded round had map focus and closed
  menus. The driver uses visible controls and reads observations.
- The first run exposed [lost focus](#keyboard-aliases). Subsequent pilot
  assertions assumed movement never advanced the round, that an exhausted
  unit always retained the cursor and that choice bounds were immediately
  ready. Record each round before the next order, follow the slot and token
  and wait for laid-out choices. The linked retests use the revised driver.

## Cheat and Editor access keys

[16 generated Linux sessions](validation/m5a-edit-keys.json) exercise all
17 Cheat and nine Editor letters at 800×600 and 1200×850. Use seed 99,
`run_generated_desktop.py --cheat-review --edit-mnemonics` and, after the
base pass, repeat with each recorded `--editor-case`. Staged game data omits
MENU to select bundled captions. This matters because the installed headings
share C between Cheat and Civilopedia. That first attempt stopped at heading
focus and does not count as bundled key evidence.

The access records give the heading and item strokes. Each case continues
through the same controls and assertions as its pointer pass below, including
declining Cheat, switching observer, changing the selected city and unit,
terrain repetition, draft cancellation, scenario creation and saving. The
rules case verifies each dedicated panel before starting an edit. The file
and driver identities distinguish these reruns from the earlier installed
menu and direct shortcut runs.

## Civilopedia access keys

[Bundled Linux review](validation/m5a-book-keys.json) at both sizes with
`run_title_desktop.py --reports WIDTH --credits`. Open 901 through 90d by
pointer and repeat each via Alt+P and the recorded letter. All 28 entries
matched category, selected article, position and count across input methods.
Escape restored map focus with the same observation and command. The
reviewed Buffalo, AEGIS Cruiser and trading company pages show the selected
index alongside the illustration, figures and links. The trading company
has an effect summary but no separate description. Alt+P then B opened
9f0. All four editions displayed and Close restored play. Installed pointer
coverage is in [About and credits](#about-and-credits).

## Working shortcut labels

[Translated rerun at both sizes](validation/m5a-shortcut-labels.json)
uses the shared letters exercise below. The popup initially displayed
Ctrl+Q from the test file for unrelated commands. The corrected menu
shows Ctrl+O for Game Options, Ctrl+S for Save, and Menu only for Profile.
A separate parenthesis retains each conflicting file hint. The long
Graphics label still wraps with its correct Ctrl+P hint, the two P entries
still cycle, and Enter opens the selected one. Native labels stay literal.
No file content participates in key admission.

[Regression checks](validation/m5a-display-controls.json) cover missing
and case-conflicting hints, a command without a shortcut, dynamic railroad
text, labels after load without the original files and the editor shortcuts.
Passed 1,594 advisor and 5,049 editor checks plus bindings, handoff and
bundled entry, resume and autosave.

## Menu dismissal

[Keyboard retests](validation/m5a-depth.json) use the bundled
`run_title_desktop.py --reports` path and the `--order more` fixture
at both sizes. The original disabled Chat check tried the mouse and
Ctrl+C. Adding Alt+A then C exposed a conflict with the Cheat heading.
The first fix held the letter in Advisors but left the heading focused
after Escape. The final runs confirm all of the following.

- Chat stays disabled and Advisors stays open after C. Escape returns
  map focus. Ctrl+C leaves play unchanged. Ctrl+P opens graphics.
- With Juniper #2 selected, Alt+M, Home, Down twice and Right opens
  Movement. The parent highlight is visible in the popup capture.
  The open branch is checked separately by its command path. Escape
  returns to More with the same city. The second Escape returns map
  focus before city actions, file operations and Return to Game.
- [Advisor, binding, handoff and save controls](validation/m5a-denial10-controls.json)
  exercise the related private and modal cases. Positive network Chat
  remains an M6 case.

## Shared access letters

[French menu rerun](validation/m5a-shared-letters.json) on the prepared
ordinary position at both sizes. The translated 102 and 103 entries now
share P. Previously the first enabled match ran immediately. With Alt+J,
P, P, P, desktop focus moved to 102, 103 and back to 102 without opening
options or changing the command. Enter opened Graphics. The earlier pointer
cancel, preference change, Ctrl+P persistence and map focus checks passed
again, as did [the bundled, advisor and handoff controls](validation/m5a-dup-controls.json).
The earlier single-P result below belongs to the unique-letter version.

## Translated menus

[Authored French input](validation/m5a-translated.json) loads an ordinary
native position with test MENU and HERALD data, without an installation.
The first 800×600 popup clipped the translated graphics caption and its
Ctrl+P hint. The top bar clipped the last group. Wrapping alone still left
the second line behind the map. The final layout wraps the caption and
sizes the menu bar to its rows. At both sizes open 102 by pointer,
change herald animation and cancel. Use Alt+J then P to open it again.
Check the unchanged field, toggle and apply. Reopen with Ctrl+P to
verify persistence, dismiss and check map focus, cursor and unit records.
Open 901 from the last heading and return to map focus. This fixture has
no articles and checks the empty list.

[Regression record](validation/m5a-wrap-controls.json) includes 222
bundled entry, 138 resume, 56 autosave and 1,591 advisor checks plus
bindings and hotseat ownership. The bundled check compares the ordered
underlined keys against independent expectations for nine headings, 99
fixed rows and the extra hotseat entry. It checks uniqueness within each
group. It does not establish activation of every mnemonic.

## Dialogs

| Case | Subject and owner | Status | Evidence or scope |
| --- | --- | --- | --- |
| ST01 | Launch, return to title · F05/P10 | desktop checked | [Title](#title-and-setup) and [opening](#opening-movie). |
| ST02 | Select multiplayer · N01/N04 | desktop checked | [Local routes](#local-multiplayer-and-resource-boundaries). |
| ST03 | Choose a world · F05/W02 | desktop checked | [Baseline](#baseline) choice failed. [World generation](#world-generation). |
| ST04 | Customize a world · F05/W02 | desktop checked | [World generation](#world-generation). |
| ST05 | Start on a premade map · F05/F06 | desktop checked | [Premade maps](#premade-maps) |
| ST06 | Game challenge · F05/N04 | desktop checked | [Scenario and seat setup](#scenario-and-seat-setup). [Single-player counts](#challenge-and-civilization). |
| ST07 | Rules and exceptions · F05 | desktop checked | [Challenge and civilization](#challenge-and-civilization) |
| ST08 | Choose civilization · F05 | desktop checked | [Challenge and civilization](#challenge-and-civilization) |
| ST09 | Pick rivals · F05 | desktop checked | [Challenge and civilization](#challenge-and-civilization) |
| ST10 | Scenario or package · S01/F06 | desktop checked | [Scenario and seat setup](#scenario-and-seat-setup).  |
| ST11 | World ready · F05 | desktop checked | [Challenge and civilization](#challenge-and-civilization) |
| ST12 | Load game · F06 | desktop checked | [Current-game Load](#current-game-load). [File selection](#file-selection). |
| ST13 | Save game · F06 | desktop checked | [Save destinations](#save-destinations). [File selection](#file-selection). |
| ST14 | Graphics, audio or resource failure · P03/P10 | desktop checked | [Graphics recovery](#title-and-setup) and [optional movie](#opening-movie). Physical audio review pending. |
| ST15 | Scenario side selection · S01 §§4–7 | desktop checked | [Scenario and seat setup](#scenario-and-seat-setup).  |
| HS01 | Start hotseat · N04 §§2–3 | desktop checked | [Private turns](#private-turns). |
| HS02 | Set, change or verify password · N04 | desktop checked | [Scenario and seat setup](#scenario-and-seat-setup).  |
| HS03 | Pass control · N04 §§4–5 | desktop checked | [Private turns](#private-turns). |
| HS04 | Join during play · N04 §6 | desktop checked | [Private turns](#private-turns). |
| HS05 | Leave hotseat · N04 §7 | desktop checked | [Local departures](#local-departures). |
| OP01 | Game Options · P05/F06 | desktop checked | [Options and privacy](#options-and-privacy), [Private turns](#private-turns). |
| OP02 | Graphic Options · P05/F06 | desktop checked | [Graphic Options](#graphic-options). |
| OP03 | City Report Options · P05/F06 | desktop checked | [Options and privacy](#options-and-privacy), [notification and zoom](#city-notifications-and-cargo) |
| OP04 | Multiplayer Options · N01/N04 | desktop checked | [Options and privacy](#options-and-privacy), [Private turns](#private-turns). |
| OP05 | Game Profile · P05/N04 | desktop checked | [Options and privacy](#options-and-privacy), [Private turns](#private-turns). |
| OP06 | Turn timer · N01/N03/N04 | desktop checked | [Options and privacy](#options-and-privacy), [Private turns](#private-turns). |
| OP07 | Pick Music · P10 | desktop checked | [Music](#music) including unavailable output |
| OP08 | Find City · P05/W03 | desktop checked | [Find city](#find-city) |
| OP09 | Menu or shared prompt · P04/P05 | desktop checked | [Shared prompt order](#shared-prompt-order) and [translated menus](#translated-menus). |
| MP01 | View menu, map and minimap · P01/P02 | desktop checked | [Baseline](#baseline) failed. [Turn layout](#turn-layout) retest. [Edge scroll](#civilopedia). [Layer retest](#view-menu-and-temporary-terrain). [Minimap and bounds](#minimap-navigation). |
| MP02 | Orders and end turn · F04/U04/W04 | desktop checked | [Coordinate orders](#coordinate-orders). [Turn flow](#turn-flow). [Work orders](#work-orders). [Disband](#unit-orders). [Turn routes](#turn-routes). |
| MP03 | Select from stack · U04 | desktop checked | [Stack and city orders](#stack-and-city-orders). [Unit orders](#unit-orders). |
| MP04 | Goto City · U04 | desktop checked | [Stack and city orders](#stack-and-city-orders). [Unit orders](#unit-orders). |
| MP05 | Home City · U04/C05 | desktop checked | [Unit orders](#unit-orders). |
| MP06 | Disband · U01/U04 | desktop checked | [Unit orders](#unit-orders). |
| MP07 | Build or join city · C01 | desktop checked | [City sites](#city-sites). |
| MP08 | Terrain job · W04 | desktop checked | [Order menu context](#order-menu-context). [Work orders](#work-orders). |
| MP09 | Pillage · W04 | desktop checked | [Work orders](#work-orders). |
| MP10 | Transport and landfall · U05 | desktop checked | [Transport](#transport). |
| MP11 | Paradrop · U05 | desktop checked | [Paradrop](#paradrop). [Turn routes](#turn-routes). |
| MP12 | Airlift · U05 | desktop checked | [Transport](#transport). |
| MP13 | Movement interruption · U02/U05 | desktop checked | [Movement interruptions](#movement-interruptions). |
| MP14 | Border encounter · U02/V04 | desktop checked | [Border encounters](#border-encounters). |
| MP15 | Hostile action · U06/V04 | desktop checked | [Border encounters](#border-encounters). |
| MP16 | Battle, special attack and result · U06/U07 | desktop checked | [Battle feedback](#battle-feedback). |
| MP17 | Village, landing or uprising · W06/U02 | desktop checked | [Village alerts](#village-alerts). |
| MP18 | Inspect foreign city · P01 §7/P06 | desktop checked | [Foreign city inspection](#foreign-city-inspection). |
| CI01 | Open city or change detail · P06 §§2–7 | desktop checked | [Worker exercise](#worker-exercise) and [turn return](#city-turn-review). |
| CI02 | City View · P06 §9 | desktop checked | [City input](#city-input) and [worker exercise](#worker-exercise). |
| CI03 | Rename · C01/P06 | desktop checked | [City input](#city-input) and [worker exercise](#worker-exercise). |
| CI04 | Present and supported units · P06 §6 | desktop checked | [City unit orders](#city-unit-orders) and [empty state](#city-details). |
| CI05 | Change Production · P06/C06 | desktop checked | [Production chooser](#production-chooser) |
| CI06 | Switch production · C06 | desktop checked | [Production chooser](#production-chooser) |
| CI07 | Advisor and automatic production · P06/A02 | desktop checked | [Production advice and transactions](#production-advice-and-transactions) |
| CI08 | Buy · C06 | desktop checked | [Production advice and transactions](#production-advice-and-transactions) |
| CI09 | Sell · C06 | desktop checked | [Production advice and transactions](#production-advice-and-transactions) |
| CI10 | Production completion · C06/P06 | desktop checked | [City turn review](#city-turn-review) |
| CI11 | Supplies, growth and upkeep · C03–C05 | desktop checked | [City turn review](#city-turn-review) |
| CI12 | Order and celebration · C04/V02 | desktop checked | [City turn review](#city-turn-review) |
| CI13 | Wonder race and completion · C06/C08/P10 | desktop checked | [Wonder races](#wonder-races). |
| CI14 | City capture or revolt · C09/V01/V03 | desktop checked | [Capture and capital](#capture-and-capital) and [city missions](#city-missions). |
| CI15 | Capital threatened · C09/V01 | desktop checked | [Capture and capital](#capture-and-capital). |
| CI16 | Turn news · F04/V01/W05 | desktop checked | [Turn news](#turn-news). |
| TR01 | Produce caravan or freight · C07 | desktop checked | [Production cargo](#city-notifications-and-cargo)  · [Dismissal](#science-and-research) |
| TR02 | Caravan city entry · U02/C07 | desktop checked | [Caravan arrivals](#caravan-arrivals). |
| TR03 | Commodity search · P07 §7/C07 | desktop checked | [Domestic advisors](#domestic-advisors) |
| AD01 | City Status · P07 §3 | desktop checked | [Domestic advisors](#domestic-advisors) |
| AD02 | Defense Minister · P07 §6 | desktop checked | [Defense and casualties](#defense-and-casualties). |
| AD03 | Foreign Minister · P07 §10 | desktop checked | [Foreign Minister and intelligence](#foreign-minister-and-intelligence). |
| AD04 | Embassy and intelligence · P07 §9 | desktop checked | [Foreign Minister and intelligence](#foreign-minister-and-intelligence). |
| AD05 | Attitude Advisor · P07 §3 | desktop checked | [Domestic advisors](#domestic-advisors) |
| AD06 | Trade Advisor · P07 §7 | desktop checked | [Domestic advisors](#domestic-advisors) |
| AD07 | Science Advisor · P07 §8 | desktop checked | [Science and research](#science-and-research). |
| AD08 | Casualties · P07 §13 | desktop checked | [Defense and casualties](#defense-and-casualties). |
| AD09 | High Council · P09 §§2–6 | desktop checked | [High Council](#high-council). Independent visual comparison pending. |
| AD10 | Throne Room · P09 §§7–11 | desktop checked | [Throne room](#throne-room). Independent visual comparison pending. [Throne upgrade](#throne-upgrade) covers Q. |
| GV01 | Tax Rate · P07 §18/V02 | desktop checked | [Baseline](#baseline) rates and [retest](#tax-rates-and-treasury). |
| GV02 | Revolution · V02 §5/V03 §11 | desktop checked | [Government changes](#government-changes). |
| GV03 | Government selection · V02 | desktop checked | [Government changes](#government-changes). |
| RS01 | Choose research · V03 §§4–5 | desktop checked | [Science and research](#science-and-research). |
| RS02 | Research goal · V03 §6 | desktop checked | [Research paths](#science-and-research). [Exhausted](#follow-up-checks). [Mission targets](#mission-targets-and-consequences). |
| RS03 | Advance received · V03 §§9–12 | desktop checked | [Advances received](#advances-received). |
| WR01 | Wonders of the World · P07 §11 | desktop checked | [World reports](#world-reports) and [variants](#historian-and-report-variants). |
| WR02 | Top Five Cities · P07 §4 | desktop checked | [World reports](#world-reports). |
| WR03 | Civilization Score · P07 §15/V08 | desktop checked | [Scores and retirement](#scores-and-retirement). Independent comparison pending. |
| WR04 | Demographics · P07 §12 | desktop checked | [World reports](#world-reports) and [variants](#historian-and-report-variants). |
| WR05 | Historian · F04/P07 §5 | desktop checked | [Historian and report variants](#historian-and-report-variants). |
| WR06 | Power history · P07 §14 | desktop checked | [Scores and retirement](#scores-and-retirement). Independent comparison pending. |
| WR07 | Fame and rating · P07 §16/V08 | desktop checked | [Scores and retirement](#scores-and-retirement). Independent comparison pending. |
| WR08 | Hall of Fame · P07 §17/V08 | desktop checked | [Scores and retirement](#scores-and-retirement). Independent comparison pending. |
| SP01 | World → Spaceships or F12 · P05/V07 §7 | desktop checked | [Spaceships](#spaceships) and [travel checks](#travel-checks). |
| SP02 | Build or add a part · C06/V07 §§4–5 | desktop checked | [Assembly](#city-production-and-assembly). Independent visual comparison pending. |
| SP03 | Inspect current or rival ship · P07 §19 | desktop checked | [Spaceships](#spaceships) and [travel checks](#travel-checks). |
| SP04 | Launch and return · V07 §§6–7/P10 | desktop checked | [Spaceships](#spaceships) and [automatic launch](#automatic-launch). Independent comparison pending. |
| SP05 | Graphical initialization fails · V07 §7 | desktop checked | [Spaceships](#spaceships) and [travel checks](#travel-checks). |
| SP06 | Arrival, recall or loss · V07 §8/F04 | desktop checked | [Arrival, loss and endings](#arrival-loss-and-endings). Independent comparison pending. |
| DP01 | Emissary and audience · V05 §§2,6 | desktop checked | Reception panel connected. [Nuclear greeting](#treaty-terms-and-threats). [First contact and compulsory reception](#incoming-contacts). [Media recovery](#borders-and-diplomatic-news). |
| DP02 | Diplomatic conversation · V05 §§5–6 | desktop checked | [Audiences and favors](#audiences-and-favors). |
| DP03 | Technology exchange or sale · V05 §3 | desktop checked | [Trade and help](#technology-and-military-gifts). |
| DP04 | Tribute, threats and restitution · V05 §6 | desktop checked | [Demands and escalation](#treaty-terms-and-threats). |
| DP05 | Treaty and alliance · V04/V05 | desktop checked | [Agreements and conditions](#treaty-terms-and-threats). Scenario veto checked under AD03. [Senate decisions](#incoming-contacts). |
| DP06 | Gifts and requests for aid · V05 §§4–5 | desktop checked | [Gold, aid and map exchange](#audiences-and-favors). [Unit, technology and invalid amount](#technology-and-military-gifts). |
| DP07 | Favor and third-party war · V05 §4 | desktop checked | [Audiences and favors](#audiences-and-favors). |
| DP08 | Alliance called or violated · V04/V05 | desktop checked | [Allied appeals and follow-up](#incoming-contacts). |
| DP09 | Withdraw troops or resolve intrusion · V04/V05 | desktop checked | [Borders and diplomatic news](#borders-and-diplomatic-news). |
| DP10 | Diplomatic news · V04/U06 | desktop checked | [Borders and diplomatic news](#borders-and-diplomatic-news). |
| ES01 | City mission · V06 §§3–4 | desktop checked | [City missions](#city-missions). |
| ES02 | Technology theft · V06 §5 | desktop checked | [Partial coverage](#city-missions). [Mission targets](#mission-targets-and-consequences). |
| ES03 | Sabotage or poison · V06 §6 | desktop checked | [Partial coverage](#city-missions). [Mission targets](#mission-targets-and-consequences). |
| ES04 | Plant device · V06 §7 | desktop checked | [Mission targets](#mission-targets-and-consequences). |
| ES05 | Incite revolt · V06 §8 | desktop checked | [City missions](#city-missions). |
| ES06 | Unit mission · V06 §9 | desktop checked | [Unit missions and diplomatic incidents](#unit-missions-and-diplomatic-incidents). |
| ES07 | Agent result · V06 §2 | desktop checked | [Unit missions and diplomatic incidents](#unit-missions-and-diplomatic-incidents). |
| ES08 | Incident and scandal · V06 §11 | desktop checked | [Unit missions and diplomatic incidents](#unit-missions-and-diplomatic-incidents). |
| HL01 | Civilopedia and contextual help · P04/P08 | desktop checked | [Article navigation](#article-navigation). |
| HL02 | Advances and technology tree · P08 §§12–13 | desktop checked | [Article navigation](#article-navigation). |
| HL03 | Improvements and wonders · P08 §11 | desktop checked | [Article navigation](#article-navigation). |
| HL04 | Units · P08 §11 | desktop checked | [Article navigation](#article-navigation). |
| HL05 | Governments · P08 | desktop checked | [Article navigation](#article-navigation). |
| HL06 | Terrain and resources · P08 §10 | desktop checked | [Article navigation](#article-navigation). |
| HL07 | Concepts · P08 | desktop checked | [Article navigation](#article-navigation). |
| HL08 | Tutorial and contextual hints · P04/P05/F04 | desktop checked | [Turn guidance](#turn-guidance) and [contextual tips](#contextual-tips). |
| HL09 | Event message or scenario choice · S01/S02 | desktop checked | [Scenario messages](#scenario-messages). |
| HL10 | About and credits · P05/P10 §16 | desktop checked | [About and credits](#about-and-credits). |
| EN01 | Retire or reach the end year · V08 §§5–7 | desktop checked | [Scores and retirement](#scores-and-retirement). Independent comparison pending. |
| EN02 | Quit or close · V08/N04 | desktop checked | [Scores and retirement](#scores-and-retirement). [Local departures](#local-departures). [Window close](#window-close). |
| EN03 | Space victory or rival arrival · V08/P10 | desktop checked | [Arrival, loss and endings](#arrival-loss-and-endings). Independent comparison pending. |
| EN04 | Defeat or conquest · V08/P10 | desktop checked | [Arrival, loss and endings](#arrival-loss-and-endings). Independent comparison pending. |
| EN05 | Scenario conclusion and continued play · S01/V08 | desktop checked | [Scores and retirement](#scores-and-retirement). Independent comparison pending. |
| ED01 | Toggle Cheat · S03 §2 | desktop checked | [Cheat mode and unit creation](#cheat-mode-and-unit-creation). |
| ED02 | Create Unit · S03 §4 | desktop checked | [Cheat mode and unit creation](#cheat-mode-and-unit-creation). |
| ED03 | Reveal Map and human assignment · S03 §3 | desktop checked | [Map visibility and human control](#map-visibility-and-human-control). |
| ED04 | Year, funds and civilization edits · S03 §3 | desktop checked | [Civilization edits](#civilization-edits). |
| ED05 | Research and technology edits · S03 §3 | desktop checked | [Research and technology edits](#research-and-technology-edits). |
| ED06 | Change Terrain or Destroy Units · S03 §§3–4 | desktop checked | [Terrain and stack deletion](#terrain-and-stack-deletion). |
| ED07 | Edit Unit · S03 §5 | desktop checked | [Unit and city editing](#unit-and-city-editing). |
| ED08 | Edit City · S03 §5 | desktop checked | [Unit and city editing](#unit-and-city-editing). |
| ED09 | Edit King · S03 §6 | desktop checked | [Rulers and scenario preparation](#rulers-and-scenario-preparation). |
| ED10 | Scenario parameters · S01/S03 §7 | desktop checked | [Rulers and scenario preparation](#rulers-and-scenario-preparation). |
| ED11 | Scenario mode and save · S03 §7 | desktop checked | [Rulers and scenario preparation](#rulers-and-scenario-preparation). |
| ED12 | Advances editor · S04 §3 | desktop checked | [Rule editor controls](#rule-editor-controls). |
| ED13 | Cities editor · S04 | desktop checked | [Rule editor controls](#rule-editor-controls). |
| ED14 | Effects editor · S04 §7 | desktop checked | [Rule editor controls](#rule-editor-controls). |
| ED15 | Improvements editor · S04 §4 | desktop checked | [Rule editor controls](#rule-editor-controls). |
| ED16 | Terrain editor · S04 §6 | desktop checked | [Terrain layers](#terrain-layers). |
| ED17 | Tribes editor · S04 §7 | desktop checked | [Tribe names and cities](#tribe-names-and-cities). |
| ED18 | Units editor · S04 §5 | desktop checked | [Rule editor controls](#rule-editor-controls). |
| ED19 | Events editor · S03 §§8–12 | desktop checked | [Event authoring](#event-authoring). |
| ED20 | Trigger details · S03 §§9–10 | desktop checked | [Event authoring](#event-authoring). |
| ED21 | Action details · S03 §11 | desktop checked | [Event authoring](#event-authoring). |
| ED22 | Shared graphics and sound tools · S04 §§9–12 | desktop checked | [Pixel and sound tools](#pixel-and-sound-tools). |
| ED23 | Contextual cheat actions and warnings · S03/P05 | desktop checked | [City cheat actions](#city-cheat-actions). |
| NW01 | Network entry and discovery · N01 §§2–5 | M6 peer case | [Local routes](#local-multiplayer-and-resource-boundaries). |
| NW02 | Lobby, connection and joining · N01 §§6–10 | M6 peer case | [Local routes](#local-multiplayer-and-resource-boundaries). |
| NW03 | Waiting and turn transition · N02/N03 | M6 peer case | [Local routes](#local-multiplayer-and-resource-boundaries). |
| NW04 | Timer and rules proposals · N01/N03 | M6 peer case | [Local routes](#local-multiplayer-and-resource-boundaries). |
| NW05 | Chat and interception · P07/V06 | M6 peer case | [Local routes](#local-multiplayer-and-resource-boundaries). |
| NW06 | Human audience and parley · P07/V05 | M6 peer case | [Local routes](#local-multiplayer-and-resource-boundaries). |
| NW07 | Leave, loss and host transfer · N01 §§11–13 | M6 peer case | [Local routes](#local-multiplayer-and-resource-boundaries). |
| XR01 | Dormant e-mail branches · N04 §9 | outside local profile | [Local routes](#local-multiplayer-and-resource-boundaries). |
| XR02 | Optional providers and legacy host errors · X01/N01/P10 | outside local profile | [Local routes](#local-multiplayer-and-resource-boundaries). |
| XR03 | Companion map editor candidates · P05/F05 | outside local profile | [Local routes](#local-multiplayer-and-resource-boundaries). |
| XR04 | Unconfirmed diagnostics or placeholders · P04 | outside local profile | [Local routes](#local-multiplayer-and-resource-boundaries). |
| XR05 | Tutorial boundary · P04 | outside local profile | [Local routes](#local-multiplayer-and-resource-boundaries). |

## Command routes

Use the [checklist](m5a-commands.md) for expected conditions, effects and
direct key casing. For **Bundled access**, press the Alt chord, release,
then press the unmodified item letter. These sequences apply to the English
bundled groups. Installed or authored menus can have other letters.
For [collisions](#shared-access-letters) select the intended item before
Enter. The [control runs](#working-shortcut-labels) check the ordered groups
and their underlines. Follow each row for the actual entry, target, result,
return and build records. A dash in the shortcut column means menu access
still applies. The inserted 1f2 exists only in hotseat. 507 is disabled
locally and positive peer chat remains in M6.

| ID | Dialog | Expected shortcut | Bundled access | Status | Evidence or scope |
| --- | --- | --- | --- | --- | --- |
| 101 | OP01 | Ctrl+O | Alt+G, O | desktop checked | [Private turns](#private-turns). |
| 102 | OP02 | Ctrl+P | Alt+G, G | desktop checked | [Graphic Options](#graphic-options). |
| 103 | OP03 | Ctrl+E | Alt+G, C | desktop checked | [Private turns](#private-turns). |
| 104 | OP04 | Ctrl+Y | Alt+G, M | desktop checked | [Private turns](#private-turns). |
| 105 | OP05 | — | Alt+G, F | desktop checked | [Private turns](#private-turns). |
| 106 | OP07 | — | Alt+G, U | desktop checked | [Music](#music). [Report routes](#report-routes). |
| 110 | ST13 | Ctrl+S, S | Alt+G, S | desktop checked | [Save destinations](#save-destinations). [File selection](#file-selection). |
| 120 | ST12 | Ctrl+L | Alt+G, L | desktop checked | [Current-game Load](#current-game-load). [File selection](#file-selection). |
| 130 | HS04 | Ctrl+J | Alt+G, J | desktop checked | [Private turns](#private-turns). |
| 131 | HS02 | Ctrl+W | Alt+G, W | desktop checked | [Private turns](#private-turns). |
| 132 | OP06 | Ctrl+T | Alt+G, T | desktop checked | [Private turns](#private-turns). |
| 1f0 | EN01 | Ctrl+R | Alt+G, R | desktop checked | [Local departures](#local-departures). |
| 1f1 | EN02 | Ctrl+Q | Alt+G, Q | desktop checked | [Local departures](#local-departures). |
| 1f2 | HS05 | Ctrl+H | Alt+G, H | desktop checked | [Local departures](#local-departures). |
| 201 | GV01 | T | Alt+K, T | desktop checked | [Tax rates](#tax-rates-and-treasury). |
| 205 | AD10 | H | Alt+K, H | desktop checked | [Throne room](#throne-room). [Report routes](#report-routes). [Throne upgrade](#throne-upgrade) covers Q. |
| 210 | OP08 | C | Alt+K, C | desktop checked | [Find city](#find-city) menu and shortcut. [Report routes](#report-routes). |
| 220 | GV02 | R | Alt+K, R | desktop checked | [Government changes](#government-changes). [Minister routes](#minister-routes). |
| 301 | MP01 | v from View | Alt+V, M | desktop checked | [View menu](#view-menu-and-temporary-terrain). |
| 302 | MP01 | v from Move | Alt+V, V | desktop checked | [View menu](#view-menu-and-temporary-terrain). |
| 310 | MP01 | z | Alt+V, I | desktop checked | [View menu](#view-menu-and-temporary-terrain). |
| 311 | MP01 | x | Alt+V, O | desktop checked | [View menu](#view-menu-and-temporary-terrain). |
| 320 | MP01 | Ctrl+Z | Alt+V, X | desktop checked | [View menu](#view-menu-and-temporary-terrain). |
| 321 | MP01 | Z | Alt+V, S | desktop checked | [View menu](#view-menu-and-temporary-terrain). |
| 322 | MP01 | X | Alt+V, E | desktop checked | [View menu](#view-menu-and-temporary-terrain). |
| 324 | MP01 | Ctrl+X | Alt+V, N | desktop checked | [View menu](#view-menu-and-temporary-terrain). |
| 327 | MP01 | Ctrl+G | Alt+V, G | desktop checked | [View menu](#view-menu-and-temporary-terrain). |
| 328 | MP01 | — | Alt+V, A | desktop checked | [View menu](#view-menu-and-temporary-terrain). |
| 330 | MP01 | t | Alt+V, T | desktop checked | [View menu](#view-menu-and-temporary-terrain). |
| 340 | MP01 | c in View | Alt+V, C | desktop checked | [View menu](#view-menu-and-temporary-terrain). |
| 401 | MP07 | b | Alt+O, B | desktop checked | [Order menu context](#order-menu-context). [City sites](#city-sites). |
| 410 | MP08 | r | Alt+O, R | desktop checked | [Order menu context](#order-menu-context). [Work orders](#work-orders). |
| 411 | MP08 | i | Alt+O, I | desktop checked | [Work orders](#work-orders). |
| 412 | MP08 | m | Alt+O, M | desktop checked | [Work orders](#work-orders). |
| 413 | MP08 | o | Alt+O, O | desktop checked | [Work orders](#work-orders). |
| 417 | MP08 | e | Alt+O, E | desktop checked | [Order menu context](#order-menu-context). [Work orders](#work-orders). |
| 418 | MP08 | f for Settle | Alt+O, T | desktop checked | [Order menu context](#order-menu-context). [Work orders](#work-orders). |
| 41b | MP02 | k | Alt+O, K | desktop checked | [Work orders](#work-orders). |
| 420 | MP08 | p or P for Settle | Alt+O, P | desktop checked | [Work orders](#work-orders). |
| 421 | MP09 | P | Alt+O, L | desktop checked | [Order menu context](#order-menu-context). [Work orders](#work-orders). |
| 430 | MP10 | u | Alt+O, U | desktop checked | [Order menu context](#order-menu-context). [Transport](#transport). |
| 440 | MP04 | g | Alt+O, G | desktop checked | [Stack and city orders](#stack-and-city-orders). [Unit orders](#unit-orders). |
| 441 | MP11 | p | Alt+O, J | desktop checked | [Paradrop](#paradrop). [Turn routes](#turn-routes). |
| 442 | MP12 | l | Alt+O, F | desktop checked | [Transport](#transport). |
| 445 | MP05 | h | Alt+O, H | desktop checked | [Unit orders](#unit-orders). |
| 450 | MP02 | f for other roles | Alt+O, Y | desktop checked | [Order menu context](#order-menu-context). [Work orders](#work-orders). |
| 451 | MP02 | s | Alt+O, S | desktop checked | [Work orders](#work-orders). |
| 460 | MP06 | D | Alt+O, D | desktop checked | [Unit orders](#unit-orders). |
| 468 | MP03 | a | Alt+O, A | desktop checked | [Stack and city orders](#stack-and-city-orders). [Unit orders](#unit-orders). |
| 470 | MP02 | w | Alt+O, W | desktop checked | [Turn flow](#turn-flow) key. [Turn routes](#turn-routes). |
| 480 | MP02 | Space in Move | Alt+O, V | desktop checked | [Turn flow](#turn-flow) key. [Turn routes](#turn-routes). |
| 490 | MP02 | Ctrl+N | Alt+O, N | desktop checked | [Turn flow](#turn-flow) strip. [Turn routes](#turn-routes). |
| 507 | NW05 | Ctrl+C | Alt+A, C | desktop checked | [Local routes](#local-multiplayer-and-resource-boundaries). [Chat denial](#menu-dismissal). |
| 500 | AD09 | Ctrl+Shift+T | Alt+A, H | desktop checked | [High Council](#high-council). Ordinary menu, key and cheat key checked. See [Shift menu previews](#shift-menu-previews). [Report routes](#report-routes). |
| 501 | AD01 | F1 | Alt+A, S | desktop checked | [Bundled routes](#bundled-menus), [F-key and return](#domestic-advisors). [Report routes](#report-routes). |
| 502 | AD02 | F2 | Alt+A, D | desktop checked | [Bundled routes](#bundled-menus). [Defense and casualties](#defense-and-casualties). |
| 503 | AD03 | F3 | Alt+A, F | desktop checked | [Foreign Minister and intelligence](#foreign-minister-and-intelligence). [Minister routes](#minister-routes). |
| 504 | AD05 | F4 | Alt+A, A | desktop checked | [Bundled routes](#bundled-menus), [F-key and return](#domestic-advisors). [Report routes](#report-routes). |
| 505 | AD06 | F5 | Alt+A, T | desktop checked | [Bundled routes](#bundled-menus), [F-key and return](#domestic-advisors). [Report routes](#report-routes). |
| 506 | AD07 | F6 | Alt+A, V | desktop checked | [Bundled routes](#bundled-menus). [Science and research](#science-and-research). |
| 508 | AD08 | Ctrl+D | Alt+A, U | desktop checked | [Bundled routes](#bundled-menus). [Defense and casualties](#defense-and-casualties). |
| 601 | WR01 | F7 | Alt+W, W | desktop checked | [World reports](#world-reports). [Bundled routes](#bundled-menus). [Report routes](#report-routes). |
| 602 | WR02 | F8 | Alt+W, T | desktop checked | [World reports](#world-reports). [Bundled routes](#bundled-menus). [Report routes](#report-routes). |
| 603 | WR03 | F9 | Alt+W, C | desktop checked | [Scores and retirement](#scores-and-retirement). [Report routes](#report-routes). |
| 605 | WR04 | F11 | Alt+W, D | desktop checked | [World reports](#world-reports). [Bundled routes](#bundled-menus). [Report routes](#report-routes). |
| 606 | SP01 | F12 | Alt+W, S | desktop checked | [Spaceships](#spaceships) and [travel checks](#travel-checks). |
| 701 | ED01 | Ctrl+K | Alt+C, C | desktop checked | [Cheat mode and unit creation](#cheat-mode-and-unit-creation). [Access](#cheat-and-editor-access-keys). |
| 711 | ED02 | Shift+F1 | Alt+C, U | desktop checked | [Cheat mode and unit creation](#cheat-mode-and-unit-creation). [Access](#cheat-and-editor-access-keys). |
| 712 | ED03 | Shift+F2 | Alt+C, R | desktop checked | [Map visibility and human control](#map-visibility-and-human-control). [Access](#cheat-and-editor-access-keys). |
| 713 | ED03 | Shift+F3 | Alt+C, H | desktop checked | [Map visibility and human control](#map-visibility-and-human-control). [Access](#cheat-and-editor-access-keys). |
| 721 | ED04 | Shift+F4 | Alt+C, Y | desktop checked | [Civilization edits](#civilization-edits). [Access](#cheat-and-editor-access-keys). |
| 722 | ED04 | Shift+F5 | Alt+C, E | desktop checked | [Civilization edits](#civilization-edits). [Access](#cheat-and-editor-access-keys). |
| 731 | ED05 | Shift+F6 | Alt+C, A | desktop checked | [Research and technology edits](#research-and-technology-edits). [Access](#cheat-and-editor-access-keys). |
| 732 | ED05 | Ctrl+Shift+F6 | Alt+C, N | desktop checked | [Research and technology edits](#research-and-technology-edits). [Access](#cheat-and-editor-access-keys). |
| 740 | ED04 | Shift+F7 | Alt+C, G | desktop checked | [Civilization edits](#civilization-edits). [Access](#cheat-and-editor-access-keys). |
| 748 | ED06 | Shift+F8, Ctrl+Shift+F8 | Alt+C, T | desktop checked | [Terrain and stack deletion](#terrain-and-stack-deletion). [Access](#cheat-and-editor-access-keys). |
| 750 | ED06 | Ctrl+Shift+D | Alt+C, D | desktop checked | [Terrain and stack deletion](#terrain-and-stack-deletion). [Access](#cheat-and-editor-access-keys). |
| 752 | ED04 | Shift+F9 | Alt+C, M | desktop checked | [Civilization edits](#civilization-edits). [Access](#cheat-and-editor-access-keys). |
| 755 | ED07 | Ctrl+Shift+U | Alt+C, I | desktop checked | [Unit and city editing](#unit-and-city-editing). [Access](#cheat-and-editor-access-keys). |
| 760 | ED08 | Ctrl+Shift+C | Alt+C, B | desktop checked | [Unit and city editing](#unit-and-city-editing). [Access](#cheat-and-editor-access-keys). |
| 765 | ED09 | Ctrl+Shift+K | Alt+C, K | desktop checked | [Rulers and scenario preparation](#rulers-and-scenario-preparation). [Access](#cheat-and-editor-access-keys). |
| 768 | ED10 | Ctrl+Shift+P | Alt+C, P | desktop checked | [Rulers and scenario preparation](#rulers-and-scenario-preparation). [Access](#cheat-and-editor-access-keys). |
| 770 | ED11 | Ctrl+Shift+S | Alt+C, S | desktop checked | [Rulers and scenario preparation](#rulers-and-scenario-preparation). [Access](#cheat-and-editor-access-keys). |
| 801 | ED11 | Ctrl+F | Alt+E, S | desktop checked | [Rulers and scenario preparation](#rulers-and-scenario-preparation). [Access](#cheat-and-editor-access-keys). |
| 802 | ED12 | Ctrl+Shift+1 | Alt+E, A | desktop checked | [Rule editor controls](#rule-editor-controls). [Access](#cheat-and-editor-access-keys). |
| 803 | ED13 | Ctrl+Shift+2 | Alt+E, C | desktop checked | [Rule editor controls](#rule-editor-controls). [Access](#cheat-and-editor-access-keys). |
| 804 | ED14 | Ctrl+Shift+3 | Alt+E, E | desktop checked | [Rule editor controls](#rule-editor-controls). [Access](#cheat-and-editor-access-keys). |
| 805 | ED15 | Ctrl+Shift+4 | Alt+E, I | desktop checked | [Rule editor controls](#rule-editor-controls). [Access](#cheat-and-editor-access-keys). |
| 806 | ED16 | Ctrl+Shift+5 | Alt+E, T | desktop checked | [Rule editor controls](#rule-editor-controls). [Access](#cheat-and-editor-access-keys). |
| 807 | ED17 | Ctrl+Shift+6 | Alt+E, R | desktop checked | [Rule editor controls](#rule-editor-controls). [Access](#cheat-and-editor-access-keys). |
| 808 | ED18 | Ctrl+Shift+7 | Alt+E, U | desktop checked | [Rule editor controls](#rule-editor-controls). [Access](#cheat-and-editor-access-keys). |
| 809 | ED19 | Ctrl+Shift+8 | Alt+E, V | desktop checked | [Rule editor controls](#rule-editor-controls). [Access](#cheat-and-editor-access-keys). |
| 901 | HL02 | — | Alt+P, A | desktop checked | [Article navigation](#article-navigation). [Access](#civilopedia-access-keys). |
| 903 | HL03 | — | Alt+P, I | desktop checked | [Article navigation](#article-navigation). [Access](#civilopedia-access-keys). |
| 905 | HL03 | — | Alt+P, W | desktop checked | [Article navigation](#article-navigation). [Access](#civilopedia-access-keys). |
| 907 | HL04 | — | Alt+P, U | desktop checked | [Article navigation](#article-navigation). [Access](#civilopedia-access-keys). |
| 909 | HL05 | — | Alt+P, G | desktop checked | [Article navigation](#article-navigation). [Access](#civilopedia-access-keys). |
| 90b | HL06 | — | Alt+P, T | desktop checked | [Article navigation](#article-navigation). [Access](#civilopedia-access-keys). |
| 90d | HL07 | — | Alt+P, C | desktop checked | [Article navigation](#article-navigation). [Access](#civilopedia-access-keys). |
| 9f0 | HL10 | — | Alt+P, B | desktop checked | [About and credits](#about-and-credits). [Access](#civilopedia-access-keys). |
