# Implementation plan

The implementation is C#/.NET with Avalonia desktop and browser hosts. Develop
from the repository specifications and [architecture](architecture.md), preserving
the cleanroom boundary. A specification describes required behavior; it does not
establish that its entire family has been implemented or validated.

Desktop scope includes single-player, hotseat and original-peer TCP/IP multiplayer.
Browser scope is single-player and hotseat only. Browser network play and a
transport bridge are outside the delivery plan.

## Milestones and dependencies

| Milestone | Delivery | Current state |
| --- | --- | --- |
| M0 | Reproducible build, specification/content inventories and evidence boundaries | Implemented with pinned .NET tooling and cross-platform CI |
| M1 | Finite portable foundations, classic codecs, content/inspection CLI, session ownership and bounded checkpoints | Implemented; current test families and exclusions are in the coverage and validation guides |
| M2 | Map renderer, Avalonia interaction, platform menus/storage and content installation | Development closed with explicit M2-F01–F08 deferrals; full performance/platform acceptance remains open. See the [closeout](m2-closeout.md). |
| M3 | First playable local game slice | Alder Valley delivers the bounded Linux playable loop. Full cross-platform M3 acceptance is pending. |
| M4 | Complete single-player mechanics, AI and expanded automation | Complete for desktop (2026-11-26); browser and cross-platform qualification deferred. See the [acceptance audit](m4-acceptance.md). |
| M4a | Configurable rules and pure Lua hooks for ordinary games | Complete for desktop (2026-11-27), qualified on Linux. See the [acceptance audit](m4a-acceptance.md) and [resource policy](performance/rule-hooks.md). M5 covers scenario integration. Browser and cross-platform delivery remain deferred. |
| M5 | Scenarios, editors, UI feature coverage and hotseat | Complete for desktop on Linux (2026-12-12), including the [U02 pause follow-up](m5-desktop.md#u02-enemy-movement-pause-follow-up). The [acceptance matrix](m5-acceptance.md) records the protected classic HOT, browser and additional-platform deferrals. |
| M5a | Desktop layout and playability | [Desktop checks recorded for M5a-01 through M5a-06](m5a-progress.md). [Unassisted play and independent comparisons](testing/m5a-review-record.md) remain open. |
| M5b | [Classic art on desktop](content/desktop-options.md#m5b--classic-art-on-desktop) | Implemented on Linux. [Corrective review](validation/m5b-artwork-review.md) covers the editor, launch paths and illustration bindings. Ready for independent hands-on review. |
| M5c | [Sound and Civilopedia](content/desktop-options.md#m5c--sound-and-civilopedia) | Implemented on Linux. [Corrective verification](validation/m5c-corrections.md) covers both local modes. Device listening and personal installation review remain open. |
| M6 | Desktop original-peer multiplayer | [In progress](m6.md). G16–G18 still require original-peer qualification in both host roles. |
| M7 | Complete conformance evidence and distributable releases | [In progress](m7.md). Portable replay and Linux CLI checks started alongside M6. |

Platform checks grow with each slice. CI passes core/CLI, Lua/SQLite and package
checks on Linux x64, macOS ARM64 and Windows x64; Chromium executes portable,
Lua and application-input tests. Bounded native Windows/macOS input, shutdown,
menus and pickers now have executed evidence and corrected defects. Complete
platform coverage, OS interruption and performance acceptance remain open. See
[validation](validation/README.md) and the [platform checklist](testing/platforms.md).

## Current implementation status

**Desktop M5 closed on Linux. [M5a](m5a-desktop.md) awaits play review.** The desktop supports standalone
play with [bundled English content](content/bundled-classic.md), scenario
authoring and export, and authenticated local hotseat. The [M5 audit](m5-acceptance.md)
covers G13–G15, G19–G22 and M5-R01–R04. Local handoffs and replay provide
regression coverage for M6. Live mixed-peer sessions remain a separate exit gate.

The [source guide](code-guide.md) maps existing projects and APIs. The
[coverage inventory](testing/coverage.md) maps implemented families to specifications
and tests. The root solution builds headless libraries and the CLI; optional
solutions build Avalonia, automation, SQLite export and performance probes.

The desktop host supports generated and ordinary loaded single-player games with
the M4 mechanics, classic AI and optional player Lua automation, alongside the
bounded Alder Valley local game and authored Riverbend interaction fixture. These
use scoped clients, the console and asynchronous interactions; automation uses
the same session APIs with explicit resource and authority limits.

M4 is complete for desktop as of 2026-11-26, with final qualification on Linux.
The [acceptance audit](m4-acceptance.md) records the tested paths, historical
evidence limits and retained W02 independent original-target reconciliation gap.
Browser delivery and cross-platform qualification remain deferred. M2's renderer
and platform implementation is closed under the [explicit handoff](m2-closeout.md),
with its failed/pending acceptance gates retained.

M4a's ordinary-game terrain requirements, building dependencies, technology
modifiers and pure Lua hook pilot are complete for desktop. Its
[acceptance audit](m4a-acceptance.md) and [resource policy](performance/rule-hooks.md)
record actual callers, save/replay identity, measured budgets and platform scope.
M4's closeout and retained platform and evidence limits remain unchanged.

## M0 — Build and evidence infrastructure

Preserve locked builds, project dependency checks, source-identity verification,
metadata/content validators, publication notices and reproducible package tests.
The [build guide](BUILDING.md) is the human entry point; CI executes the same
commands. Test upgrades to SDK/runtime/packages together. Original-game evidence
remains distinct from authored contract vectors and implementation regression tests.

## M1 — Portable foundations

Maintain the finite implemented surface rather than recursively implementing all
reachable gameplay children. Supported services include explicit arithmetic and
PCG32 contexts; entity/world state; classic binary/text codecs; content validation,
resolution and conversion; stored inspection/diff/SQLite; network primitives;
scoped clients and continuations; setup/load/save; and bounded local checkpoints.
The X02 adapter executes fifteen registered operations and 57 selected fixtures.

Key contracts are [foundations](m1-foundations.md), [state/session ownership](m1-session-foundations.md),
[commands](m1-command-contract.md), [checkpoint profile](m1-checkpoint.md),
[stored saves](m1-stored-saves.md), [content conversion](m1-content-conversion.md),
[inspection](m1-inspection.md) and [network primitives](m1-network-foundations.md).
The [finite scope](m1-closeout.md) records exclusions. W02 terrain generation now has
a [portable implementation and F05 caller](map-generation.md); original-target
reconciliation remains open. Civilization creation, balancing, acceleration, event execution, turn processing
and multiplayer sessions remain the responsibilities of later owning milestones.

### State representation boundary

Game status, tile features, unit/city/civilization status, rules/options,
relationships, scenario/event settings, unit abilities and regional presence
now use named logical values. Membership sets cover civilizations, technologies,
improvements, worked positions and neighboring regions; specialists and their
count have separate fields. File bit positions and opaque values live in the
adapters, with lifetime checks and explicit configuration copy/reset handling.
Lossless stored codecs and live import/edit/export are tested separately.
Do not reintroduce raw masks or `BitN` members when extending these APIs.

`MapFeatures` and `MapPoint` are shared between Core and Contracts. The feature
name includes occupancy and environmental changes; observer output excludes
remembered unit presence. Cosmic parameters are named properties, with ordering
and normalization in Formats. Rule definitions and live leaders own their text;
parallel name bindings and the shared text pool have been removed. Label rebuilds
and rule reloads are checked for independent text retention. All paired map
locations now use `MapPoint`, including entity positions, destinations, goals,
starts, views and events. Text in Core/Contracts uses C# strings; classic byte
encoding, termination, widths and password scrambling belong to Formats.
Unicode names, coordinate/carrier conversion and adapter round trips have regression
coverage. The authored fresh-game conformance projection observes eight logical
passwords, separately from F06 encoding tests.
Nullable slot references replace signed link wrappers. F06 retains raw negative
sentinels in adapter metadata while core absence uses null. Shared entity, rule,
city and map limits now drive bounds, allocation and domain inline-array extents;
preference-field counts, password image sizes and history/AI capacities remain
with their respective owners.

One specification terminology gap remains: P02 calls the `0x8000` unit state
AwaitingInput, while F02/U03 name it Automated and F02 assigns Waiting to
`0x4000`. The projection preserves P02's existing marker using `Automated`;
resolve the naming conflict before changing that visible behavior.

### Compatibility scope for every milestone

Implement each owning specification's admitted domain, meaningful failure prefixes,
ordering, lifecycle and sampling laws. Use explicit codecs for classic bytes and
protocol values. Public projections are owned and observer-filtered; mutations
enter through scoped Session commands. A GUI callback or script does not bypass
authority or expose mutable records. New features require behavior checks on
their supported platforms and independent provenance for compatibility claims.
Shared portable contracts retain native/browser checks; network-session delivery
and live original-peer interoperability gates apply to desktop.

## M2 — Prove the graphical and platform boundaries

Owners: P01–P05 foundations, P10 service boundary; F03/P03 content lookup.

**Development closed with tracked deferrals.** The [M2 closeout](m2-closeout.md)
records the accepted Mac/Windows review, resolved findings, delivered scope and
M2-F01–F08 follow-ups. M4 desktop is closed in its [acceptance audit](m4-acceptance.md). The functional,
performance and full-acceptance criteria below remain technical obligations;
the user-approved closeout changes milestone scheduling, not pass/fail results.

**Map follow-up, 2026-12-12.** Known foreign cities use the observer's
remembered population and withhold garrison and disorder details (`a6b27e31`).
The renderer now batches high-resolution terrain and prepares newly visible
art during pans (`7765e714`). The Linux software matrix passed on MV01–MV30
and the mixed board. The [pan diagnostics](BUILDING.md#avalonia-desktop)
added in `4c6979eb` matched fresh renders on all 288 frames across retained
and direct drawing. These offscreen comparisons establish pixel correctness.
[Interactive performance and GPU qualification](performance/map-rendering.md)
remain open.

The following slice history retains its original evidence boundaries.

The Riverbend slice establishes rendering infrastructure: scoped W01/W03
observations, pinned atlas/fonts, Skia drawing, pan/zoom, picking and the shared
local stack interaction on Linux. Its [validation record](validation/m2-map-slice.md)
retains that finite scope and simulated 4K/5K results. It does not complete the
map renderer. Pinned browser content and WASM/WebGL execution are now recorded
in the [browser map acceptance report](validation/m2-browser-map.md).
Interactive performance and the full platform/services gate below remain open.

The shared Skia renderer now lives in the optional `OpenCiv2.MapRendering`
library. App retains Avalonia controls, input, authored galleries and session
composition. This dependency extraction preserves the existing renderer scope;
it does not close visual, performance or platform acceptance gaps.

Map completeness is [P02 MV01–MV30](algorithms/P02-map-rendering-and-minimap.md#minimum-map-visual-feature-set),
with the mandatory [acceptance matrix](testing/map-rendering.md), tracked in the
[visual coverage ledger](validation/map-visual-coverage.md). The stock theme uses
the [exact atlas mapping](content/map-assets.md). All thirty rows, their enumerated
selectors and combined cases are required; a loaded pack or representative scene
does not close a row. Small implementation slices are progress checkpoints, not
permission to stop the complete-renderer task early.

The Linux showcase now has one authored board per MV row plus the large mixed
world. Stock and classic replacement selectors run through the same painter as
Riverbend. Pixel comparisons cover every terrain and special resource,
all coast, edge-blend, relief, river and mouth variants, agricultural
combinations, remembered route updates, and river/road/rail/resource crossings.
The authored Riverbend map also demonstrates a continuous river with a
tributary, a road crossing and a wrapped gulf mouth, with resource art chosen
from the projected W01 facts.
They also cover localized world changes with label reflow and whole-pixel
terrain scrolling with foreground recomposition. Isolated Linux input exercised both
1× and 2× backing density, including same-process windows with independent
cameras and a window moved between virtual monitors. The local selection,
route, notification, overview, camera, detail-band and effect checks pass,
including native navigation during effects and decision completion under
reduced motion.
The Linux application CI step verifies the archive pins and runs the software
matrix, native gallery, scoped map input and fresh-frame comparisons for
startup and recovery.
Exact unit, stack, health, order and city comparisons cover the stock theme,
native-only replacements and classic sheets. City annotations remain visible
when the body selector is withheld, and dirty redraw clears a custom stack
shield's overhang.
Flat and wrapped map-region replays preserve admitted pixels and inspection
after changes outside the region. Native pointer and keyboard inspection reach
the same worker and city facts, including withheld and unavailable work.
Configured role changes update flags, shields, aircraft, annotations, overlays
and overview in place. Ownership edges match fresh frames after clipped
repaints, and W01 radius overlays match the flat and wrapped city footprints.
Crowded captions use a documented size floor and complete text elements.
The pinned font fallback, numerical badges and overlapping translucent layers
match independent compositions at both Linux backing densities.
The live theme selector replaces terrain, foreground, textures and overview
resources together. Recovery keeps the selected target and camera and shows
an explicit limited frame when resources cannot be recreated.
Current evidence and outstanding combinations are
recorded in the [visual coverage ledger](validation/map-visual-coverage.md).
Parallel chunk rasterization shortened the large overview transition. Bounded
viewport-sized cache caps retain the active backing tiers during repeated
4K and 5K zoom changes. The renderer prepares missing ground textures in
bounded batches from the admitted images needed by the frame. Large warm
redraws, first-time high-tier construction and cold resource replacement still
exceed the interactive budgets. Parallel foreground replay reduces warm
half-world pan time at 4K and 5K. Padded redraw clips preserve the serial
pixels across parallel band edges and around dirty-world updates.
Vectorized Paeth and Adler calculations and grouped CRC checks reduce
cold PNG preparation. The scoped renderer still validates each image
before preparing textures.
Full redraws prepare missing visible body images in parallel. A camera move
can expose additional bodies within an existing backing tier. The cache
uses its resident keys to find those misses. Ground workers use resident
textures to draw their chunks directly when the batch fits the cache.
Compatible ground sprites use a temporary atlas with padded alpha bounds.
Workers keep world draw order. On Linux x64, integer-aligned sprites can blend
one-to-one into an opaque chunk with the pinned Skia rounding rule. The
portable Native AOT build uses SSE2 and AVX2 uses wider lanes where available.
The regular Skia atlas path handles other layouts and formats.
Double-size chunks also use aligned packing in parallel batches of two or
three when the textures qualify. In software X11 zoom trials the signed
Native AOT build meets the 4K p95 and p99 budgets and the 5K p99 budget.
The 5K p95 remains open.
At the half-size terrain tier, exactly registered sprites can be sampled
once per build and then use the same aligned compositor. The full Skia
sampling path handles other registrations. Vectorized PNG row reconstruction
preserves the exact decoded atlas pixels and reduces cold decode work. Bulk
inflation and checksum validation allow in-place row compaction in one bounded
buffer.
Cold full draws can prepare visible unit and city textures while building
ground chunks. The simulated 4K and 5K replacement trials now meet the
250 ms p95 budget. Large redraws of a retained viewport can replay ground and
foreground in the same worker bands. Backing regions of at least eight
million pixels can use up to twelve bands with independent edge repairs.
When the bands also paint ground, they clear their own rows and initialize
the repair strips without copying the previous background. The final native
texture reload workload met the 250 ms p95 target at 1080p, 4K and 5K under
X11 software rendering.
The process-cold desktop workload measures through the first map draw after
admission, with separate timings for content validation, authored observation
creation and scene binding. It compares the native window's map pixels with a
fresh serial frame at each tested detail level. Keep process startup, resource
reload and physical presentation timings separate.
The signed Linux Native AOT publish meets the 1080p first-frame budget at full
detail, half-world scale and overview in the measured X11 software trials.
Straight-RGBA sprite tints now use SSE2 in portable x64 builds and share their
immutable bitmap with the texture cache. Desktop painter setup and bounded
CPU texture preparation now overlap platform and window setup after content
admission. Large viewports prepare visible unit and city textures during
first layout and admit them for the matching draw generation. Accelerated
virtual-display startup meets 250 ms p95 at all three detail levels in the
1080p, 4K and 5K trials. Physical presentation timing remains pending.
Large first frames replay ground and foreground into the same worker bands.
The first eligible pan prepares the separate terrain-scroll raster. Combined
replay clears only the background outside guaranteed opaque ground coverage.
Large full draws share one scratch surface between seam repair and terrain
scroll. Viewport replacement and resource recovery release those backings.
Separated dirty chunk misses prepare in bounded batches, and large damage
patches preserve the viewport outside the patch. Repeated edits in a banded
view can retain one immutable 4 MiB terrain atlas within the ground cache cap.
At a settled camera, the viewport updates its composed terrain by changed
chunk and uses it to initialize the foreground bands. Near sampling ties
it uses the full ordered replay. Camera changes and resource replacement
release the settled terrain. Flat and wrapped 1080p dirty-world runs meet the
combined p95 and p99 budgets on Radeon virtual Xwayland. The 4K and 5K
update-and-draw p95 budgets remain open.
Texture reloads at 1080p, 4K and 5K meet the 250 ms draw budget on that
accelerated virtual output. The 5K pan, zoom and world-change trials still
exceed the warm draw p95 budget. Physical presentation remains open.
Inward zooms on large desktop viewports can prepare the next unit and city
texture tier in bounded background batches. The 4× texture crossing is shorter
in paired native diagnostics. The full continuous zoom runs meet the draw
p99 budget at all three sizes. Draw p95 exceeds the budget at 4K and 5K.
Dirty-world receipts now measure authored update
construction and production scene binding alongside rendering. Same-layout
publication can advance while the renderer is busy. The render generation
guards canvas submission, and observer replacement still releases old
resources synchronously. The scene indexes full object records only for
occupied cells. On the isolated Radeon display, 5K dirty binding now takes
1.17–1.25 ms p95, with the combined p95 still at 30.30–31.70 ms.
Native startup receipts include framework initialization, font and renderer
setup, draw scheduling and first-map-draw time. The receipts capture admission
start through draw completion and the time spent joining background work.
Independently clipped dirty patches matched fresh 5K pixels with full-width
ground and exceeded the cost of the full redraw.

The opt-in [GPU experiments](validation/m2-gpu-experiments.md) reuse the same
art, selectors and foreground ordering and compare batching, preparation offload,
retained content, cache budgets and pipelining at 1080p, 4K and 5K. They exposed
and repaired stale GPU uploads after aliased CPU viewport writes. The first
prototype's performance conclusion and earlier warm hardware-Xwayland timings
using that path are superseded as evidence of correctly updated frames.
Software-only and independently read-back cold-frame measurements retain their
stated scope. CPU composition remains the default. The desktop now offers a saved,
startup-only experimental GPU option with controlled CPU fallback and context
cache ownership; see [integration evidence](validation/m2-renderer-options.md).
That integration's other-platform tests were deferred. The subsequent
[browser performance study](validation/m2-browser-performance.md) compares
Software2D/CPU, WebGL/CPU and WebGL/GPU at 1080p, 4K and 5K. Ordered foreground
commands now join the supported opt-in GPU configuration: three sustained 1080p
pan runs improve p95 from 13.6–14.1 ms to 10.5–11.9 ms with exact paired
endpoints. Large zoom/dirty updates and dense overviews still miss budget.
The [zoom-stall investigation](validation/m2-browser-stalls.md) traces the
multi-second browser frames to synchronous terrain construction at detail/backing
transitions and tests serial atlas batching without increasing the cache budget.
The [browser GPU default validation](validation/m2-browser-gpu-default.md) covers
broader native/WASM navigation, art, density and lifetime cases. Native gates
pass, but browser pixel failures block promotion: CPU remains the default and
terrain offload remains experimental. Full M2 visual, performance and platform
acceptance remains open.
The [GPU sampling investigation](validation/m2-gpu-sampling.md) repairs the
reproducible SwiftShader terrain errors with explicit texel-center selection and
physical pixel coverage. Intermittent hardware presentation/resource failures
remain distinct gates; no default or tolerance is changed.

The [menus and custom dialogs slice](validation/m2-menus-dialogs.md) adds a
single action model for the admitted Riverbend order and display actions,
in-window menus, a macOS NativeMenu adapter, and correlated custom dialog choices.
Linux/browser input exercises dropdown selection, checked states, focus,
shortcuts, cancellation and resizing. Shared native/WASM cases cover stale
targets, observer changes, duplicate replies, deadlines and queued peer requests.
That slice left macOS native tracking, Windows input, IME and assistive technology
to subsequent platform validation; it did not implement later gameplay menu commands.

The subsequent [Mac follow-up](validation/m2-macos-fixes-2026-11-20.md) validates
actual native menu/input paths and repairs initial keyboard focus. It also fixes
the reviewed P02 registry hash and reduces dirty-world rendering work while
retaining the failed performance target. The [Windows correction](validation/m2-windows-storage-fix-2026-11-20.md)
repairs concurrent file replacement. Bounded Windows input, picker and shutdown
checks are recorded in the [initial run](validation/m2-windows-2026-11-20.md).
Remaining native tracking/device/accessibility coverage is tracked in M2-F04–F08.

The [storage and service slice](validation/m2-storage-services.md) adds a native/
IndexedDB file library with unchanged import/export, explicit persistence
completion, selection cancellation, display/renderer preferences and injected
clock/silent-media services. Linux and WASM input validate host storage and
restart behavior. This does not load a playable session or replace the existing
classic save/load failure contracts; that caller joins the M3 setup path.

The [local media and platform follow-up](validation/m2-local-closeout.md) adds
authored PCM WAV preview through native miniaudio and browser Web Audio, explicit
failure/cancellation, and fullscreen modal-focus recovery. Both content loaders
now exclude the historical bitmap font caches. Current startup measurements
include the pinned graphics/fonts and first map draw; the earlier empty-seam
startup receipt does not establish these costs. Cross-platform input, physical
device/display acceptance, browser GPU pixel failures and the fixed performance
budgets remain explicit gates. Full scenario video decoding belongs to M5.

- Complete all MV01–MV30 capabilities in the production desktop/browser renderer:
  terrain/coasts/relief, every feature/network/resource, all supported unit/city
  art and annotations, ownership/status, knowledge edges, overlays, overview,
  effects, camera, labels, clipping and recovery. Deliver a reproducible authored
  scene gallery and a mixed large map using the same production renderer as the
  actual application. Preserve visible results and target identity at full,
  reduced and overview detail. Generic placeholders are not completed coverage.
- Extend owned observations with the permitted facts each visual needs, including
  huts, compound improvements, health/orders, city appearance/status, color roles,
  routes, work and effects. Integrate existing production facts through scoped
  clients now. Exercise missing producers with explicitly authored observations;
  track their W/U/C/P owners and M3–M5 joins separately. Do not infer hidden world
  state, synthesize game rules, or require playable combat/trade to test drawing.
- Complete stock and map-facing native/classic scenario content selection,
  including authored BMP/GIF sheet overrides, exact bindings, registration,
  transparency and F03/P03 precedence. The browser now stages and asynchronously
  admits the pinned graphics/fonts and selected art; the shared matrix and actual
  WebGL gallery/input driver supply execution evidence. Keep non-map
  screens/media/editor formats in their own scope.
- Implement and test incremental redraw against fresh output for every layer.
  Satisfy the [map interaction workloads and budgets](performance/map-rendering.md):
  full/unchanged frames, actual cached panning, continuous zoom, dirty world
  changes and replacement/recovery, including half-world 4K/5K views. Record
  complete frame work, input latency, allocations, GC and cache/resource lifetime.
  Fast unchanged blits or selection-only updates cannot substitute for navigation.
- Use the pinned DejaVu Sans/Serif/Mono TrueType faces and runtime glyph
  rasterization through the Avalonia text stack. Exclude the asset package's
  historical bitmap font caches. Extend font roles/measurement to custom dialogs;
  verify DPI/zoom, glyph fallback, size/cache lifetime, native/WASM rendering and
  required text coverage. Font metrics and window geometry must not select
  simulation work; do not infer full shaping from glyph availability.
- Implement the single action/menu model with macOS NativeMenu and
  in-window Avalonia menus on Windows/Linux/web, with optional
  Linux global-menu export. Route native and drawn selections to the
  same semantic commands, with P05 availability and execution rules distinct.
  The shared model and both adapters now exist for admitted actions; validate
  native macOS tracking and actual Windows behavior separately.
- Implement dialog lifecycle and stable testable custom hit regions. Exercise
  keyboard/focus routing, double-dispatch prevention, accept/cancel, and a target
  changed while the dialog is open. The correlated confirmation path now has
  shared lifecycle tests and Linux/browser input evidence; later city/report
  screens retain their owning milestone joins.
- Extend the implemented platform storage/time adapters and browser import/export/
  persistence flow to playable session loading/saving and remaining hosts.
  Check high DPI, window resizing, menu insets, atlas/texture limits,
  browser startup/download costs, and case-independent classic resource lookup.
- Keep a pending desktop interaction responsive to fake network traffic and
  deadlines. Test real native menu tracking rather than assuming the ordinary
  application dispatcher keeps running inside platform menu loops. Test desktop
  file dialogs and asynchronous browser file selection through their respective adapters.
- Keep silent media and explicit/fake-clock services independent of semantic
  completion. The admitted command completes with skipped media; authored WAV
  playback now has native/browser adapters and actual file-library callers.
  Validate physical output and remaining platforms using the
  [media profile](content/media-profile.md). Video requests explicitly report
  unavailable here; full scenario media decoding and resolution remain M5.

**Renderer functional gate:** all MV01–MV30 rows pass the acceptance matrix on
the production native and browser paths, with semantic assertions, visual review,
input/lifecycle cases and reproducible source/content-bound evidence. Exact
art-key validation and aggregate test counts are not renderer acceptance. Live
producer joins may remain explicitly assigned to later milestones; required
rendering capabilities and available backend tests may not. Report unavailable
OS/hardware execution separately without calling it passed.

**Renderer performance gate:** run the prescribed changing-camera/world workloads
and pass the fixed budgets on measured target hardware. Software/offscreen
correctness measurements remain separately labeled. Measured failures require
resolution; unmeasured targets remain pending rather than weakening the budgets.

**Retained full-acceptance gate (open):** both renderer gates and the remaining services pass; the
same shell and content run on macOS, Windows, Linux, and in a
browser. Menu selections produce the expected action once. Avalonia and browser
automation can operate the custom dialog; real desktops validate native menus,
IME, accessibility and mixed-DPI/fullscreen transitions. Headless tests still
reference no graphical library. Resolve the comparison's browser dropdown issue.
Any renderer or native-loop issue has a resolved approach before full UI work.
This was the original full M2 exit gate. The accepted development closeout moves
its outstanding work to the named follow-ups without claiming it has passed.

## M3 — Deliver the first playable slice

Owners: F04/F05 subset, W01/W03/W04, U01–U04, C01–C06, V02/V03, P01–P06.

### Linux desktop playable slice

[Alder Valley](validation/m3-linux-playable.md) ships a transport-free Linux
playable profile over the shared session and command registry. It covers
manual land movement and exploration, founding and working one city, unit
production, ordinary research, turn progression and classic save/resume.
The desktop can also import and open a classic Alder Valley save from the file
library. Both reload paths stage and validate the candidate before replacing
the live session. The authored Linux desktop slice passed its headless and
native graphical acceptance runs.
The CPU renderer remains the default and M2-F01–F08 stay tracked in the
[M2 closeout](m2-closeout.md).

Browser-specific integration, WASM validation and Windows/macOS qualification
are deferred. The full cross-platform exit gate below remains open. W02
generation and world entry are available for their own profile. Full
civilization creation, start placement and generated-world play remain pending.

### Mechanics and integration scope

Use a small authored map and rules fixture so this slice does not depend on
finished W02 generation or a full stock content bundle. Implement real rules
for the chosen domain; keep unsupported mechanics visibly unavailable.

- Select and move a unit, respect movement/zone/visibility rules, activate orders,
  found a city, assign workers, choose production/research, and end a turn.
- Compose an embedded single-player runtime with lifecycle control and a human
  participant binding. Route frontend, console and scripted test inputs through
  its client API, including scoped queries and interaction replies. The frontend
  must not own or directly mutate game state. Run the same slice headlessly with
  transport disabled; no separate server process or loopback connection is needed.
- Render the world and minimap from observer-filtered models. Open a city dialog
  whose controls invoke the same tested economy/production operations used by
  the headless session.
- Grow F04's explicit phases and F05 setup around these mechanics. Exercise
  retained state and resume gates, not just a fresh-process happy path.
  The mode adapter owns phase progression; controllers supply admitted decisions
  rather than driving upkeep or independently advancing turns.
- Save and reload the slice through F06. Continue after reload and compare its
  specified transformations. Keep replay checkpoints separate from classic saves.
- Add the portable console parser and an Avalonia console panel with help, queries,
  completion, history and structured command results. Expose the slice's normal
  player actions through the same registry/dispatch as menus, including pending
  interactions and replies. Verify typed input cannot leak into map shortcuts.
- Add player-scoped city/unit/known-map queries and semantic event subscriptions
  with explicit ordering and delivery cursors. Filter query results, completion,
  events and errors by the session's observer context. Keep developer/editor
  diagnostics separate from the normal player's API.
- Enable explicit loaded-state CLI analysis for the implemented F06 domain in
  an isolated session with declared rules, entry state and RNG/services. Label
  load transformations and partial failure separately from the stored view.
- Extend optional SQLite export to that loaded view and selected headless
  session snapshots. Capture immutable records at declared boundaries with
  revision and observer metadata; export them without mutating state or consuming
  RNG. Compare snapshots across turns using explicit identities and test that
  player-scoped exports, including diagnostics, cannot reveal hidden data.
- Add interface seams for combat, diplomacy, AI, events, and network authority;
  no placeholder child counts as a completed integrated operation.

**Full M3 exit gate:** an automated headless and graphical script completes multiple
turns with a city and units, saves, reloads, and continues. Key state/results
agree between frontends. Cover changed/deleted targets, fog privacy, cancellation,
and the first G03/G05/G08/G19/G20 joins. This is a bounded playable prototype,
not complete single-player compatibility. Direct session calls, console commands
and GUI actions agree for the supported player operations, including rejection,
pending decisions and partial effects. Queries leave state and RNG unchanged;
fogged information and stale identities cannot escape through console results
or completion. Loaded-state inspection is reproducible for declared inputs.
Local gameplay and pending decisions work with transport disabled on native and
WASM builds. Session replacement invalidates old bindings and queued client
inputs without leaking an earlier game's view or duplicating a completed action.

## M4 — Complete single-player mechanics and AI

Owners: all F/W/U/C/V/A mechanics, with S02 and presentation hooks integrated
as their callers require them.

The desktop scope is complete as of 2026-11-26. Final desktop qualification ran
on Linux; original-game F04 observations are tracked through
the [capture procedure](testing/f04-original-observations.md). Browser
integration/WASM execution and cross-platform qualification are
deferred; this does not reduce the mechanics or AI scope below. The
[desktop work record](m4-desktop.md) tracks delivered operations, remaining
dependencies and acceptance evidence. The [acceptance audit](m4-acceptance.md)
maps the exit gates to concrete cases, refreshed native receipts and the retained
W02 independent-evidence gap. The final 470-round game, all 471 settled saves and
exact replay pass after the F05/P07 contract implementation.

Implement in dependency groups, with real parent/child integration in each:

1. Complete F05 setup/start placement around the implemented
   [W02 generation pipeline](map-generation.md). Shared tests cover presets,
   custom-size boundaries, odd height, both topologies, signed rules and starting
   another game in one process. Extend independent original-game evidence and
   retain X02's W02 original-target reconciliation gap explicitly.
2. Complete city economy, happiness, growth/support, buildings/wonders, trade,
   research, government, and full F04 city/civilization/global turn passes.
3. Complete combat, capture/revolt, civilization elimination/civil war, diplomacy,
   espionage, transport, air operations, nuclear effects, pollution/warming,
   huts, and barbarians. Preserve ownership, event, and network publication hooks.
4. Implement A01 assessment/orchestration and A02–A08 policies against those
   mechanics. Preserve score formulas, scan consequences, scratch retention,
   candidate retries and tie rules. Do not substitute a generic strategy AI.
   Associate policies with participants but execute them as engine operations
   at the specified mode/phase boundaries. Test mutating assessment/production
   advice, including human callers; preserve AI-specific admission and knowledge
   rules. A controller abstraction must not force snapshot-only decisions, human
   menu checks, per-AI threads or network connections.
5. Complete spaceships, scoring, victory, retirement, history and Hall of Fame;
   connect semantic reports and end-game choices.

Use controlled-choice cases for exact conditional behavior and same-policy
replay for complete runs. Long AI runs and generated-map invariants catch
integration defects but do not independently establish original behavior.

**Exit gate:** a complete human/AI game reaches supported end conditions without
supplied gameplay children. Full-turn snapshots and G01/G04–G12 integration
families have concrete cases, including custom rules and failure variants.
Any unclosed evidence gap remains scoped and reported rather than hidden by
successful playthroughs.

Current desktop evidence includes generated cylindrical and flat 470-round human/AI
games reaching scheduled retirement in AD 2020, with native ending reports and
settled saves. The flat run also captures every input through a compact advance
audit and replays from isolated initialization/storage to identical save bytes.
The human policy is deliberately passive; these runs qualify that retirement path,
not all AI/outcome/custom-rule paths. See the desktop work record for the traversal
and replay-budget repairs they exposed and the remaining acceptance requirements.
Authored loaded-game fixtures now also qualify human/rival spaceship arrival,
Continue/End choices and isolated replay through native controls. Shared full-owner
cases add scaled custom flight timing and Hall output failure. They exposed and
fixed loaded autosaves escaping the selected output root. These are near-outcome
integrations, not complete from-start spaceship games.
Loaded two-city encounters also join ordinary movement/combat, capture and
last-rival elimination to conquest reports and both continuation choices, with
native input and isolated replay. They exposed a stale input-required signal
that prevented desktop shutdown after an ending reached inside a player command;
the session now permits final round cleanup. Full from-start conquest and defeat
qualification remain distinct from these authored encounters. Inverse encounters
now also join actual AI turns and last-human-city loss to defeat reports and
unconditional quit, with native input and isolated replay; these remain loaded
integration cases rather than full from-start games.
G07 loaded-owner and native cases also cover ordinary nuclear movement into
defended and empty enemy cities, with SDI and blast outcomes, population/pollution
checks and isolated exact-save replay.

### Initial Lua automation slice

Owners: the extension API, with P05 player dispatch, W03 query privacy, F04 event
boundaries and each command's existing mechanic. This work depends on M3's
contracts, not on the completion of every classic AI policy.

The [two Lua access profiles](architecture.md#lua-access-profiles) separate player
automation from scenario authority. This M4 slice delivers the player profile and
shared dialog foundation; the scenario profile and durable continuation follow in
M5, with desktop network qualification in M6. Current API 1 already has bounded
player commands, production events/choices and interaction replies, including text.
The optional desktop launcher attaches tasks to generated/loaded full sessions,
including the production policy's current owned-city choices and normal commands.
The optional launcher records/replays generated presets and ordinary loaded saves,
as well as Alder Valley.
Current player observations are bound to Lua with 32-row pages, exact revisions,
filtered map facts, private notice cursors and explicit city/advisor report reads.
Player-authored message/choice dialogs now use Session interactions with bounded
content, typed outcomes, text input, deadlines/defaults, and host-side waiting.
The same example runs headlessly and through native desktop input. Authored-game
replay includes replies and timeout decisions. A full-session owner API now journals
and replays commands, controller lifetimes, saves and stop requests on separately
reconstructed generated/loaded games. A bounded binary codec now binds canonical
initialization metadata and round-trips those owner journals. Pre-input host cursor
and selected-city context now replay through a trusted host adapter, with the
desktop owner binding its presentation state. A native generated-preset capsule
captures selected text, setup and initial storage, reconstructs isolated services
and replays without Lua. An ordinary loaded-save profile also captures home/save-relative
text and actual F06 completion, rejecting scenario inputs whose resources are not yet
captured. Graphical random/custom/premade setup now captures exact replies, selected
map bytes and the external pattern clock value for actual F05 reconstruction.
Accepted desktop replacement owners now record as a bounded sequence of independently
reconstructed capsules, with failed/cancelled candidates excluded. Scenario resource
capture and scenario bindings remain open; see the desktop acceptance audit.

- Extend the optional `OpenCiv2.Automation` integration; pin the Lua-CSharp
  runtime and binding API for native/WASM through central NuGet versions and locks. Keep
  basic console and tools builds independent of the interpreter.
- Bind permitted queries, events, commands and correlated results. Implement
  an example production policy using an authored fixture: observe own-city
  production completion, query current choices, submit a normal choice, wait
  for its result. Do not replace A02 or change automated opponents' decisions.
  Attach automation to the existing human participant context and verify that
  it neither changes human-control flags nor gains classic AI capabilities.
- Expand the player observations to own cities, permitted unit details, visible
  and remembered map information, notices and advisor/report data as their live
  providers become available. Preserve observation revisions, provenance and
  target lifetimes. Add bounded paging/window queries for large maps and lists;
  do not remove host payload limits. Separate pure report reads from explicit
  preparation operations that recalculate gameplay.
- Implement the [shared Lua dialog API](architecture.md#shared-lua-dialog-api):
  `ui.message` for acknowledged information and `ui.choose` for labelled options,
  using the existing Session interactions and frontend. Bind player requests to
  their own recipient and retain the same contracts for the later scenario
  profile. Define typed accepted/cancelled/timeout outcomes, stable option IDs,
  defaults and optional bounded text input. Yield while waiting for a reply;
  human wait time must not consume interpreter resumes or worker deadlines.
- Implement task start/pause/cancel and waiting at declared session boundaries,
  stable event ordering, bounded queues/output and task diagnostics. Bound
  instructions, memory and host calls, including infinite-loop and allocation
  failures, without blocking protocol/deadline service. Preserve committed
  effects and normal interaction defaults when tasks stop.
- Expose a restricted library/capability set with explicit script selection;
  block direct state writes and implicit file/process/network/native-module
  access. Test permission and observer boundaries independently of the GUI.
- Record emitted commands for gameplay replay without executing scripts again.
  Specify explicit versioned task state and script identity for later resume;
  keep Lua VM/coroutine state out of classic save and wire formats. Provide a
  script-private RNG only with recorded policy/state, separate from game RNG.

**Automation exit gate:** the same example policy runs headlessly, in the game
and in WASM, issuing the same command sequence for the same ordered observations.
Compare its outcomes with equivalent manual commands. Cover rejected commands,
changed/deleted targets, script errors after a completed command, runaway code,
memory limits, cancellation and pending interactions. M4's initial scripts may
be session-local; saved task restoration and hotseat isolation close in M5.

Expanded observations must hide undisclosed data in values, errors and events,
and preserve RNG/state during pure reads. Run the same authored message/choice
flow headlessly and through the frontend, with shared native/browser Lua tests.
Cover wrong-recipient, stale and duplicate replies, task cancellation/error,
deadline/default handling, changed targets, bounded payloads and continued session
service while awaiting input. The desktop acceptance audit records concrete cases
and native evidence for these extensions separately from the initial production
policy; the user-deferred browser qualification is not implied by those receipts.

## M4a — Configurable rules and pure Lua hooks

**Desktop scope complete, 2026-11-27.** The [acceptance audit](m4a-acceptance.md)
maps every requirement below to implementation and execution evidence. Numeric
profile 2 uses the selected [in-process resource policy](performance/rule-hooks.md).
Shared native/WASM adapter tests pass; browser product and cross-platform
qualification remain deferred. The original acceptance requirements are retained
below rather than replaced with a smaller retrospective scope.

Owners: F03 content/rule binding; W04 terrain work; C06 eligibility; C03/C04/C08
and U02 modifiers; corresponding A01–A08 policy reads; Contracts, Session and the
optional Lua adapter. This follows the completed M4 desktop mechanics.

Implement the [data-driven rules and Lua hooks design](rule-customization.md)
for ordinary generated/loaded games. Classic defaults and custom data use one
typed evaluator. C# retains state, arithmetic, mechanics, authority and operation
continuations. Lua remains optional; pure rule functions do not gain player or
scenario mutation capabilities. M5 owns scenario-specific content/state bindings,
effect hooks, event continuations and hotseat integration.

### Four implementation slices

1. **M4a-01 — Definitions and binding.** Extend the gameplay bundle with versioned
   behavior definitions and explicit hook descriptors, provisionally format 2.
   Map version 1 to bundled classic behavior without adjacent-file discovery.
   Resolve semantic identities and per-site typed operands; retain classic/custom
   mode, byte hashes, provenance and effective fingerprints. Define structured
   rejections with configured rule references and observer-safe presentation.
   Bind selection and identity through actual generated/loaded sessions and
   ordinary-game save/sidecar/replay metadata. Validate unknown fields, unresolved
   references, significant list order, failed installation and fresh-session
   isolation. Do not defer ordinary custom-game continuation identity to M5.
2. **M4a-02 — Terrain and building checks.** Extract the declared advance,
   role/type, location, building-prerequisite and wonder-exclusion policy reads.
   Join player projections/commands, queued/direct work and corresponding AI
   checks, preserving their different admission paths. Retain W04's conversion
   bypasses and live completion checks, C06's no-city early return, nonrecursive
   dependencies and ordered plant exceptions. Update rejection names and explicit
   notice bindings without merging distinct classic predicates. Test each custom
   requirement through real callers, repeated queries and changed live state.
3. **M4a-03 — Technology modifiers.** Introduce ordered operands at named city
   and unit sites, initially building content, Barracks upkeep and naval movement.
   Share definitions across C03/C04 consumers while preserving their separate
   writes and normalization. Keep direct/installed/disabled-walk references,
   F01 arithmetic, later exemptions and partial-failure effects intact. Exercise
   classic defaults and isolated custom changes through city/owner turns and
   corresponding AI consumers; do not replace classic heuristic algorithms.
4. **M4a-04 — Pure Lua pilot and qualification.** Bind one custom requirement
   predicate and one numeric modifier to the same typed sites. Enforce declared
   owned inputs, bounded outputs, no mutation/RNG/dialog/yield/reentry, and no
   retained mutable globals/upvalues/library state. Explicitly fail a reached
   hook rather than substituting default behavior. Prove repeat-query and replay
   determinism with pinned rule/script/API/runtime identity. Measure data-only
   and hook execution against the classic baseline in full-turn/AI and UI-query
   workloads, including allocations and invocation counts, then select resource
   limits and the supported isolation model. Run shared native/browser hook
   cases and the shared Lua task/resource tests for changed adapter machinery.

**Exit gate:** all four slices have actual ordinary-game callers, classic-default
regressions and custom full-turn integrations. Rule selection survives supported
save/load and replay without silent fallback; pure reads preserve world/RNG state.
The pilot has recorded performance/resource budgets, deterministic failures and
explicit native/browser evidence. Data-only and scripting-disabled builds remain
usable. M4's browser/cross-platform deferrals are neither erased nor evidence for
the new adapter; record any new platform gap rather than claiming qualification.

### Coarse calculation follow-up

The [whole-calculation extension](rule-calculations.md) adds C# defaults with
optional Lua replacements for building upkeep, shared C03/C04 building content,
and complete C04 happiness. It includes city-specific upkeep consumers,
versioned content/provider identity and ordinary continuation/replay integration.
Existing declarative dependencies and numeric hooks remain supported. This is
additional work beyond the completed M4a pilot; its regression/resource evidence
does not relabel M4a's earlier performance receipts as calculation-profile results.
Further formula boundaries require their own consumer/side-effect audit.
The [calculation baseline review](m5-desktop.md#calculation-baseline-review)
records the inputs to M5. The [scenario rule exit gate](#scenario-rule-customization)
covers their integration with scenario content and continuations.

## M5 — Complete scenarios, editors, UI, and hotseat

**Desktop complete with explicit deferrals, reviewed 2026-12-12.** The
[acceptance audit](m5-acceptance.md) records Linux qualification and supersedes
the incremental status notes below. The user deferred [password-protected HOT
interchange with the original game](m5-acceptance.md#protected-interchange-handoff)
after the original rejected its own unchanged saves under Wine. This deferral
applies only to that X02 interoperability variant. Native password protection,
private handoffs, save/resume and [two-way password-free HOT interchange](m5-desktop.md#original-hotseat-interchange)
passed their desktop checks.

[Local desktop controls](m5-desktop.md#local-game-menus-and-joining-a-running-game)
now include running join, timer changes, options and authenticated return.
[Scheduling and content evidence](m5-desktop.md#desktop-scheduling-and-content-audit)
covers the desktop scenario rule exit gate. Browser product and other platform
qualification stay deferred.

The [corrective review](m5-desktop.md#desktop-corrective-review) in `19b40949`
verified current-world export after native scenario autosave loading, desktop
input preferences and shared storage across both modes. The [corrective index](validation/m5-desktop-corrections-2026-12-12.json)
pins those builds and reports.

The subsequent [U02 fix](m5-desktop.md#u02-enemy-movement-pause-follow-up)
in `d220f28b` honors enemy movement pauses even when no slide is displayed.
The follow-up passed 101 U02 cases, 1,458 desktop advisor checks, two private
handoffs and the turn-timer regression. The earlier indexed advisor run
retains its original 1,451 checks.

### Implementation history

Native packages now provide the 27 existing city-turn notice branches through
selected `city-notice.*` fragments, including native spaceship arrival dates.
Owner restoration/replay and desktop production qualify this consumer; complete
locale catalogs and classic section bindings remain open. See the
[city-notice work record](m5-desktop.md#native-city-turn-notice-integration).
The 18 global/civilization-turn notices also bind native warming, uprising,
border, war-ended and casualty text while retaining Core disclosure and failure
ordering; see the [turn-notice record](m5-desktop.md#native-turn-notice-integration).
Native government chooser/revolution fragments and labels now join existing
private selection and Library-grant saves/replay without changing numeric replies
or pending-save admission; see the [government-text record](m5-desktop.md#native-government-decision-text).
The following rate report, adjustment and hold menus now use native text through
the existing retained draft, with desktop editor/Save/Apply/Cancel qualification;
see the [rate-text record](m5-desktop.md#native-government-to-rates-flow).
Native research navigation now joins the retained forced-choice/goal/Help path
and desktop Save controls; see the [research-navigation record](m5-desktop.md#native-research-navigation-and-retained-help).
The related completion/acquisition/advice notices and short rule-derived Help
pages now consume native fragments, preserving private delivery and already
applied discovery effects through restoration; see the
[research-information record](m5-desktop.md#native-research-notices-and-rule-facts).
Foreign Minister and embassy navigation/facts now bind native text through their
existing prepared reports, private saves and S02 veto boundary; see the
[foreign-report record](m5-desktop.md#native-foreign-minister-and-embassy-text).
The next Contact → allied conversation → gold gift path now binds native audience
text through existing private saves; see the
[audience record](m5-desktop.md#native-audience-to-gold-gift-flow). The remaining
local diplomacy consumers now bind selected native text for treaty/technology
negotiation, favors/aid, attack permission and announcements, including desktop
map-exchange Save/restore; see the
[diplomacy record](m5-desktop.md#native-local-diplomacy-text-integration).
Movement/trade/village and combat/capture text consumers now bind native fragments;
the existing native scenario capture-report path qualifies desktop Save and cold
restart. Native scenario hut-government choices remain explicitly rejected for
Save; see the [movement record](m5-desktop.md#native-movement-and-combat-text).
Native founding/unit-action/lifecycle consumers and rule explanations now bind
selected content, with desktop settled-founding Save/restoration; pending naming
remains rejected. See the [unit-action record](m5-desktop.md#native-city-founding-and-unit-action-text).
Native production transactions and city-turn cargo/part choices now bind selected
text; desktop settled purchase Save/restoration retains prices and effects. See the
[production record](m5-desktop.md#native-production-transactions-and-city-turn-choices).
Complete redistributable catalogs and classic section mapping remain open.

The trusted desktop editor now exports classic `.MP` files through **Scenario
parameters → Save map…**. It retains F06 map metadata without game-save effects,
and records output results for isolated replay. One round-world export now passes
an exact load/save and reload/save through the supplied original MGE map editor;
other map domains and scenario/asset interchange remain separate gates. See the
[map-export record](m5-desktop.md#desktop-classic-map-export) and
[original-map observation](m5-desktop.md#original-map-editor-interchange).
One authored scenario export also completes original begin/save → cleanroom
desktop load/save → original reopen/save. This qualifies its file path under
the original installation's rules, not matching custom rules/events/assets or
simulation parity; see the [scenario observation](m5-desktop.md#original-scenario-and-returned-save-interchange).
An actual desktop-authored every-turn message / 23-gold / JustOnce event now also
executes in the original game, retains Consumed through a cleanroom desktop save,
and stays suppressed on the next original turn. Other event families and
pre-consumption interruptions remain separate; see the
[event observation](m5-desktop.md#original-event-execution-and-consumption-interchange).

Owners: S01–S04, N04, P01–P10; F03/F06 and the actual mutation owners.

The first integrated movement save path is an ordinary desktop land move into a hut scroll
that grants Monarchy and opens its government choice. OC2ONE15 retains only this
common-finish/hut/research child path. Native owner, accepted reply, actual
Save/dialog and cold-process restore now pass together against uninterrupted
world/RNG state, with 261 selected regression groups. Broader sabotage/poison
work remains parked for integration-priority review. This gate does not complete M5. See the exact scope and evidence
in [the desktop work record](m5-desktop.md#desktop-hut-government-save-path).

C09's production child now has explicit capture/restore state for entry, nested
support loss, the required city window and completion. Restoring the child does
not repeat accepted losses, repair or exploration. Core state tests compare
cloned world/RNG continuations and validate retained child/window identities.
The ordinary frontend land-arrival path now carries the surviving city's required
P06 report through OC2ONE16, exact Session restoration and actual desktop cold
restart. Waiting/accepted Close and Cancel retain the prepared report and earlier
plunder, ownership and production repair. OC2OWN19 also carries the native
scenario capture report with prior one-shot event effects through desktop cold
restart. Broader capture branches and hotseat admission remain open; see the [integrated evidence](m5-desktop.md#desktop-capture-city-report-save-path).
Population loss now retains its already applied size/draw and actual C01 deletion
child. Partisans retain the computed attempt count/veteran threshold, placement,
prior successes/failures and actual U01/W03/S02 child. Core restore tests cover
first and later contacts without repeating accepted unit effects; these join the
production child in the enclosing capture checkpoint.
Civil war now retains its S02 permission child, selected rebel/original capital,
raw region sums, actual creation child and completed fallback transfers. Core
tests cover inert grant/event restoration and a cold-world transfer continuation.
The capture parent now joins those child states with the Palace choice, captured
presentation operands, population/taken-event/technology ordering, required city
window and finalization. Core restore checks cover every child kind. The enclosing
movement chain, native continuation codecs and desktop save admission remain open.

Movement finish prerequisites now retain aircraft/coast losses through actual
lifecycle and recreation children, plus the accepted long-move warning. Shared
movement snapshots preserve the original slot bound and changed origin/work
values. Cold-world tests verify that restore does not repeat fuel/coast choices,
deletions or timer increments. The enclosing movement operations, session
presentation and native/desktop save admission remain open. City creation
now retains its allocated slot and actual first-AI-defender child without repeating
allocation, naming or catch-up awards. Its final route/environment/commodity pass
still follows the completed defender contact. Hut entry now retains this child,
unit and research rewards, repeating redirects and the accepted city visit.
Core restoration preserves accepted rewards and random choices while later
award/home/visibility work continues from live state.
The movement-finish parent now retains arrival/common-finish progress through
capture, revelation, losses, huts and long-move warnings. Its state separates the
finishing unit from shared operands and preserves bound-sensitive cleanup. The
outer dispatcher, prepared Session reports, native codecs and desktop pending-save
admission remain open; these core checkpoints do not close the M5 save gate.
Movement-admission prerequisites now retain attack warnings, landfall's accepted
passenger and expulsion offers/choices. Native-cloned tests preserve captured text
and selection while later senate, role/city/autoplay and shared-answer effects
remain live. Nuclear action now retains its unit-pass index and actual stack-loss
child, deferring blast damage until loss completes. The foreign-city parent
retains attack, nuclear and intercepted cargo-loss children with its captured
victim and shared mover. Core restoration preserves prior admission/diplomacy
while later neighbor, blast and aggression effects remain live. The enclosing
land-entry parent still needs retained state before the full dispatcher can
participate in native saving. Combat entry and bounded rounds
now retain their shared workspace, actual attack warning and next choice ordinal.
Native-cloned tests preserve charges, damage and accepted animation state while
later alliance/difficulty, HP and combat-mode reads remain live. Casualties now
retain their raw stack walk, accepted history and actual UnitKilled/lifecycle
children, including recreation grants. Restore preserves event replacement of
current/next slots without repeating prior effects. Resolution now retains the
actual casualty, city-removal and elimination children, ransom eligibility and the
city selected after casualties. Native-cloned and retained-service tests preserve
nested choices and prior population loss while later shared-cache changes leave
the captured target intact. Aftermath now retains its actual ally-help child and
completed publication, ransom and ally-activation prefix. Native-cloned tests
preserve emissary/intelligence decisions, captured recipient and payment offers
through later observer/treasury changes. The U05 paradrop
prerequisite now retains admission, actual attack/capture/revelation children and
original versus continuing actors, with native-cloned and retained-service tests.
A04 attack response now retains the selected paratrooper, actual drop child and
completed ground-retasking count without reselecting or reissuing orders. Its
native-cloned and retained-service tests cover pending capture/contact choices
and a different post-capture actor. Survivor and nuclear-delivery checkpoints now
retain the captured moving actor, fuel prefix, AI-city predicate and actual
nuclear/deletion/response children. Native-cloned tests cover pending incidents,
recreation research and capture choices, inert restoration and retained child
diagnostics. The enclosing combat execution now retains its actual child at
permission, round, resolution, aftermath and survivor/nuclear boundaries, with
captured inputs, outcome, force-war state and diagnostics. Native-cloned tests
cover real nested incidents, recreation and capture choices; retained-service
scenario tests preserve actual Library and prepared-text decisions. Foreign-unit
movement now retains actual expulsion/combat children and the captured fatigue
offer. Its checkpoints preserve the distinction between combat admission and
live movement options/finishing actors at return. Native-cloned and retained-service
tests cover nested recreation and scenario decisions. Land-entry and enclosing
movement, codecs and desktop pending-save admission remain open.
Caravan entry/delivery now retains displayed menus, accepted donation/payment,
pre-deletion type and the actual lifecycle/recreation child. Native-cloned checks
preserve prior payment and loss while later routes use live supply/demand inputs.
Land-entry's mission children and enclosing dispatcher still need checkpoints;
these core prerequisites do not close native saving or desktop acceptance.
Unit espionage now retains displayed mission/bribe choices and the actual
sabotage escape child, including nested incidents and recreation grants. Core
checkpoints preserve quoted price/old owner and accepted sabotage while transfer
uses live unit type. City mission children and land-entry remain prerequisites
for enclosing movement and native desktop save admission.
Embassy/investigation visits now retain the captured mission/human branch,
required window and actual plain-deletion, escape or AI destruction child. Core
restoration covers cargo losses and recreation grants without repeating acquired
embassies, movement charges or notices. The other city-mission children and
controller remain prerequisites for land-entry and native desktop saving.
Technology theft now retains its selected cyclic candidate, prepared prompts and
actual captured-choice, research-grant and loss children, including recreation.
Core checkpoints preserve accepted draws and acquisition while retaining the
distinct ordinary/targeted theft-flag timing. Other mission children, their
controller and native save integration remain open.

Desktop About now displays selected native or captured classic credits. Native
records retain ordered headings, blanks and literal text, including pack-specific
identities; classic files use the four P10 mappings, selected language and F03
section fallback. Native saves retain these inputs after source removal. The view
closes without a game command, releases content on handoff and honors the native
turn deadline. Missing or uncaptured input is diagnosed. This completes this
credits consumer; complete redistributable catalogs and other P10 flows remain.

Accepted UNITS and CITIES archives now supply owned pixels to desktop map
presentation, including source-free restoration, subsequent resource refresh
and baseline restoration on removal or candidate cancellation. Unit shield
markers and existing city anchors/colors are retained. This closes these
archive presentation joins. Later entries below cover additional sheet families,
city editing authority and pixel acceptance; independent sheet-export evidence
remains open. Trusted all-unit
imports now have shared ordinary/native owner replay audits and cumulative
archive preflight. Desktop ports publish accepted archives to map-facing
resources and native saves, with ordered graphics journals and source-free
replay. Rule-linked bulk imports now have a shared trusted command and audited
v30 replay for staged advance, improvement, terrain and unit parents. Desktop
bindings now join these imports to resources, cold native saves, inert previews
and source-free ordinary/native replay with mixed-sheet journals. Desktop rule
editors now offer cell previews and confirmed bulk imports for units, technology
icons, buildings/wonders, explosions, terrain textures/details, overlays and coasts.
Accepted terrain now reaches map presentation for bodies/resources/details,
rivers, Forest, Hills, Mountains, mouths and coasts. Baseline blends/fog remain
separately loaded; both initial and accepted relief use the corrected P03/S04 banks.
Classic ICONS now supplies map cursors, grids, disorder markers and explosions;
accepted archives refresh cursor/explosion sprites and retain the other baseline
images. Technology and improvement rule editors now show selected icons, and
city reports/management display building production and facilities with stock,
native/classic and accepted-art precedence and source-free restoration. Research
choices, goal lists and Help submenus now use retained public illustration metadata
and selected artwork, including native restore and legacy text-only questions.
Desktop City graphics now exposes confirmed bulk imports for city sprites,
fortifications/airbases and flags under standalone editor authority. Ordinary/native
saves and replay retain accepted CITIES resources after source removal. Pixel
editing and single-image acceptance remain open. Accepted graphics now have a
separate confirmed classic BMP export under current editor authority, with scoped
writers, retained failure effects and isolated replay v32. Original-game export
qualification remains open.
Civilopedia pages, links and research Help references now show
selected advance/building/unit/terrain/government artwork. Graphics refresh retains
page text/history; native government portraits use validated resource-86 bindings.

Native encyclopedia admission now validates the selected locale, all eligible
rule/topic associations, literal prose, links and scenario policies. The catalog
keeps authored identities separate from active rule slots/names and filters
ineligible lookup targets. `content validate-encyclopedia` exposes that authoring
check with source receipts. The page adapters below compose these inputs; desktop
browsing/technology navigation now uses the desktop controls described below.

The classic reader now decodes DESCRIBE indices/concepts/descriptions and PEDIA
improvement/unit/advance fact text through F03 per-section fallback. It keeps
rule IDs separate from description ordinals and preserves each text family's
marker rules, mandatory reads and unavailable results. The desktop page adapter
below composes those inputs for desktop browsing.
The terrain/resource `Gls` abbreviation mapping is awaiting contract clarification;
the reader accepts an explicit profile and does not guess that mapping.

Desktop gameplay-resource capture now includes DESCRIBE/PEDIA and explicit
absences. A captured Civilopedia source applies the separate P08 description and
advance-fact gates, preserving section fallback. New scenario folders extend the
closure; saves and ordinary/native replay retain first text inputs after source
removal. Older envelopes remain loadable and report uncaptured presentation input
instead of inventing absence. Static numeric facts and relationships now have a
pure query over the active rule snapshot, including resource comparisons and a
bounded technology graph that preserves repeated/cyclic prerequisites. Existing
private research Help consumes its costs, scaled unit statistics and dependent
relationships. Explicit owner preparation now supplies immutable rules/labels,
selected native catalogs and only the authenticated observer's own advances, with
hotseat handoff/password/private-interjection gates. A page composer now combines
prepared authored text with rule rows, stable links and observer-specific technology
graphs. Desktop classic adapters now bind captured DESCRIBE/PEDIA with their distinct
scenario gates and current resource selection through owner admission. Native pages
now bind selected-locale captions and typed facts through the documented
[encyclopedia text registry](content/encyclopedia-text-profile.md), apply native
scenario policies, and retain source-free restoration and hybrid rule identities.
Desktop Civilopedia now provides category/search filtering, literal descriptions,
rule rows, stable links, Back/Forward history and a bounded prerequisite view.
World-revision changes require explicit refresh; handoff, timer expiry, private
decisions, editor/control changes and detach discard the private book. Research Help
now opens its exact subject through the same owner/content gates while preserving
the underlying private question. Saved research subjects, captured prerequisites,
legacy prompts and stale/external replies retain their continuation semantics.
Desktop advisors now present nine prepared report types with explicit opening and
refresh, read-only search/sort, rule artwork and owned-city navigation. Hotseat keeps
the report at its command boundary while native timer expiry continues independently;
revision changes, handoffs and private-view transitions clear retained facts.
Prepared report text now includes current civilization/wonder names and annual or
scenario-monthly dates, retained through native saves with exact legacy decoding.
The Foreign Minister now offers prepared embassy intelligence and identified
advance links, directed attitude choices and actual local Contact audiences.
Contact retains the S02 veto before publication and V05's separate audience check,
including event decisions and committed effects. Ordinary/native and two-human
hotseat controls are covered. Ordinary/native single-player and hotseat native
owners now retain the open report/Contact command and accepted replies. Hotseat
restoration gates the retained private report behind the normal seat's password;
actual desktop controls follow and resave the command.
Science now links each known advance to its identified Civilopedia entry and
opens the existing Research Goals command. Trade opens the existing commodity
supply/demand search, retaining its discovery and disclosure gates. Report actions
reject stale snapshots; ordinary Help retains the current input boundary while
native deadlines and accepted commands still proceed.
Pending global-turn throne upgrades now survive ordinary and native-package
save/load, including authored text and already accepted choices. Restore resumes
after the old-turn prefix without repeating scoring or progress. Source-free
desktop controls exercise both selection and decline before and after saving.
Scenario and exact hotseat admission exclusions remain in force. Native-package
mode switching now retains manual/automatic F06 continuation through OC2SCN05
when both scenario flags are clear. Exact single-player/hotseat owners also keep
their package, native events and previously authorized queued choices across that
change. Desktop controls qualify disabling mode, saving and source-free restore.
Remaining report interactions, artwork and media retain the wider M5 inventory.

- Implement the scenario Lua profile as a separate host-issued Contracts client
  with scenario/session identity, provisionally `IScenarioClient`. Keep read
  scope, mutation authority and permitted dialog recipients separate. Provide
  near-global owned observations and explicit scenario operations through the
  owning mechanics; no mutable world objects or civilization impersonation.
  Require explicit enabling of declared scripts, with script/API identity and
  grants recorded. Importing classic content must not execute adjacent scripts.
- Reuse the interpreter, transport and limits while separating player/scenario
  dispatch. Bind scenario operations incrementally to the existing S02 trigger,
  dispatcher and Session adapter foundations; complete their missing caller joins
  without treating Lua as a replacement for classic events. Define extension hook
  order, nested-event scheduling, subscription cursors and overflow handling before
  exposing each event. Preserve S02 action order and one-shot publication.
- Enable scenario-authored messages and choices through M4's shared dialog API,
  routing to explicit participants without exposing global observations to their
  frontends. Retain the owning event across the choice and resume its remaining
  effects once. Use the operation's decision boundary, not a competing player
  command that cannot be admitted while the scenario operation is pending.
- Complete scenario setup, authored resources, native JSON events and classic
  event grammar into the same S02 execution model: one-shot state, fixed action
  order, reentry and load/save continuation. Exercise real mechanics for reactive
  events and random-turn laws. Native event object key order must not reorder
  actions or move Consumed publication before effects.
- Supply complete redistributable native rules/city names and all runtime text
  families in the [per-file inventory](content/text-resources.md), with provenance.
  Implement semantic JSON messages/inputs/defaults, labels, named help/facts and
  production advice, menu action trees, encyclopedia, scenario-ID briefings/credits
  and council dialogue. Keep slots/source addresses in the compatibility descriptor
  alongside their classic adapters. Register every reachable required resource
  and test standalone startup without original files, five-component locale
  selection, dynamic advice keys, all credits modes and final-alternative briefing
  lookup. Exercise council accepted-state retention, same-line continuations,
  opinion/seen-category gates and the three-chapter limit. Keep documentation-only
  files out of runtime input selection and report unclassified legacy inputs.
  Partial format examples do not satisfy this playable-content gate.
- Complete world/scenario/rules/asset editor operations, apply/cancel behavior,
  and classic exports. Load exported maps/scenarios/assets in the original game;
  a cleanroom import of its own output is insufficient.
- Complete advisors/reports/history, diplomacy/chat presentation, Civilopedia
  and technology links, council/throne choices, and meaningful media flows.
  M5 covers P01–P10's semantic contracts and original configuration/scenario
  decoding. [M5a](m5a-desktop.md) adds desktop layout, graphical content and
  playability requirements for the main screens.
  Move required calculations into explicit preparation/refresh operations and
  keep drawing read-only. Apply P06/P07/V08's layout-independent repairs, with
  no old viewport/font compatibility state. Test different layouts, page sizes,
  navigation and repaint counts against the same game outcomes.
- Implement N04 roster, passwords, handoff, per-player views, save/resume and
  concealment on desktop and browser. Test cached map/dialog/report information
  across two handoffs.
  Keep one runtime/world and switch the frontend's participant binding only at
  the prescribed handoff points. Revoke outgoing input access before exposing
  the incoming view; test queued input and replies tagged with an old binding.
  Preserve N04's distinct active human set, roster, actor and resume transitions.
- Extend concealment to console history, output/completion caches and script
  observations. Suspend outgoing-player tasks and detach their subscriptions;
  resume only under that player's restored authority with current target checks.
- Implement explicit automation checkpoint/sidecar state, schema/version and
  script-hash checks, event cursors and pending-command reconciliation. Verify
  that resuming does not duplicate a command already accepted or completed.
  Missing/mismatched metadata leaves automation stopped while classic saves
  still load normally. Extend this to scenario script data, pending event/dialog
  state and recorded choices/defaults, without persisting VM stacks or coroutines.
  A Lua-dependent scenario with missing metadata requires explicit recovery or
  restart; loading its classic game alone does not establish a complete resume.
  Player tasks follow seat authority; scenario tasks retain session authority
  across hotseat handoff while their prompts remain private to the recipient.
  Provide separately enabled editor commands through the same descriptors without
  granting those capabilities to player scripts.
- Use the [free media baseline](content/free-media.md) as stock content: 78 effects,
  11 music tracks, the Pyramids movie and Russian herald are pinned and staged
  independently of the graphics release. Linux desktop Ogg/WebP playback, the
  media library, native scenario music and captured stock sound fallback are
  implemented. Keep original/scenario WAV/AVI inputs and their precedence.
  Automatic desktop wonder completion, private audience herald greeting/idle
  playback and accepted spaceship-launch media are integrated, including captured
  resources, Skip and seat cleanup. Launch Continue preserves V07 ownership and
  exactly-once completion across missing/failed media.
  Automatic desktop stock music now follows the active game view, with mute/next
  controls, explicit scenario-track priority and authenticated hotseat gating.
  Complete other gameplay media callers, remaining free movies,
  other desktop providers and browser delivery.
  Test completion, skip/cancel, privacy and incoming events during playback;
  content availability is not evidence of physical A/V or full flow qualification.

P06 production advice now selects native/classic authored headings and bodies by
live name, with wonder/default fallback, after the real A02 command. Private
Messages delivery, native save/replay and desktop button/repaint checks cover
this consumer. Native city-name catalogs and production preferences now feed
single-player/hotseat gameplay, including actual founding, A02 recommendations,
autobuild and native restoration/replay. The bundled English profile now supplies
these catalogs through original-file-free desktop startup. Native throne introduction/selection
fragments now bind at the actual F04 upgrade boundary and retain their private
prompt through native restoration/replay; P09's scenario/hotseat admission remains
unchanged.
Native city mission/revolt labels now reach actual diplomatic movement, embassy
intelligence and ordinary/treaty offers, with private replies, settled native
save/replay and desktop controls. Enclosing pending espionage movement remains
explicitly unsavable. Paid revolt now reaches scenario-gated production repair
and a one-shot event through actual desktop controls; broader hotseat
qualification remains open.

The post-replay desktop audit identified W06's `CITY/BARBARIANS` as a distinct
native text consumer. Its native registry and binding now preserve coordinate
selection and absent/empty outcomes through actual barbarian turns, private
accept/decline and settled owner restoration/replay. Desktop Save and reply
controls use the archived catalog. Pending barbarian turns remain unsavable;
this integration adds no Core checkpoints. Hotseat graphical ransom qualification
remains open. See the
[ransom integration](m5-desktop.md#native-barbarian-ransom-text).

Native dates now use the archived locale's annual/monthly labels in S01 desktop
briefings and shared local advisor preparation, without installed classic date
labels. Existing F04 conversion and P04 signed monthly formatting remain the
owners; retained report text is unchanged until explicit preparation. Explicit
per-scenario `ruleSource: "package"` now supplies native definitions through both
local entry and F06 capsule reload, preserving live edits and N04 movement scaling.
Omitted/host selection retains hybrid behavior. Desktop package-rule entry and
scenario-capsule reload now allow no classic-content folder; the host does not
search for unselected classic resources. Package-rule profiles without a stored
world also supply actual F05/W02 generation in single-player and hotseat, with
native city names, runtime events and existing save formats. The bundled English
profile now supplies the registered catalogs, [including semantic forms and help](content/bundled-classic.md#local-form-and-help-bindings).

**Exit gate:** G13–G15 and G19–G22 have integrated coverage with custom content,
changed-owner/deleted targets, timeout/reply cases, discarded unsubmitted drafts
and retained already accepted effects after cancel. Original interchange works
for the advertised scenario/editor domain. M5's qualitative review covered
the familiar map/city/turn/advisor feel. The [M5a review](m5a-desktop.md#acceptance-checks)
separately checks the layout and usability of those screens.
GUI tests exercise semantic outcomes and custom controls; desktop smoke tests
cover both native menus and browser tests cover persistence/import/export.
Scripted and console-driven play pass hotseat concealment and save/resume tests
on desktop and browser, including absent sidecars, changed scripts and interrupted
pending work.

An authored Lua scenario must observe hidden state, invoke real scenario mechanics,
present a private branching choice and survive save/load during that choice without
duplicating earlier or later effects. Verify the player profile cannot acquire the
same observations or operations, including through forged IDs and error paths.
Replay recorded operations and choices without executing Lua again. Exercise task
failure after effects and two-player hotseat routing on native and browser hosts;
retain the shared Lua resource tests for both profiles.

Native spaceship selection/status and launch confirmation/presentation now use
selected catalog text, including native arrival dates. Actual desktop cancel,
launch and settled Save/restoration qualify this consumer; pending launch saves
remain rejected. See the [work record](m5-desktop.md#native-spaceship-report-to-launch-flow).
Approved stock rule and city-name components now load through the current native
readers and package-generated single-player/hotseat owners, with founding,
restoration and replay checks. Their original conversion provenance is retained;
the source branch's Civilopedia and presentation payloads were not imported.
See the [stock-data integration](m5-desktop.md#approved-stock-rules-and-city-names).
Native action trees now reach the main desktop game's existing command controls,
including pending-choice Save, archived restoration and hotseat concealment.
See the [menu integration](m5-desktop.md#native-desktop-menu-actions).
Original MENU files now decode through F03 and retained desktop resource archives;
supported classic command IDs reach the same handlers, including nested-choice
Save and production desktop restoration. Unsupported classic commands remain
disabled. See the [classic menu integration](m5-desktop.md#classic-menu-resource-integration).
The bundled English desktop pack now joins approved stock data, independently
authored catalogs, the actual new-game wizard and exact native manual saves.
See the [standalone integration](m5-desktop.md#bundled-standalone-english-desktop).
The [desktop audit](m5-acceptance.md) records the later command and availability checks.
Classic MENU now also routes all nine prepared-report commands and all seven
Civilopedia category commands to their specific semantic destinations, retaining
current-target admission and private hotseat cleanup. See the
[information menu integration](m5-desktop.md#classic-report-and-civilopedia-menu-routes).
Classic EDITOR IDs 802–809 now open their matching existing desktop panels after
live scenario/editing/directory admission, with actual event authoring/export
and stale/busy-response checks. See the
[editor menu integration](m5-desktop.md#classic-editor-menu-routes).
Classic CHEAT IDs 701–770 and the Scenario toggle (801) now route to the
corresponding existing single-player world editor actions, including explicit
turn/treasury and unit/city selection, mode confirmation and scenario export.
See the [world-menu integration](m5-desktop.md#classic-world-editor-menu-routes).
The [local GAME controls](m5-desktop.md#local-game-menus-and-joining-a-running-game)
and [VIEW operations](m5-desktop.md#desktop-forms-contextual-help-and-map-focus)
cover options, joining, inspection, focus and layout. Chat requires a network mode.
An [independent original pixel-editor observation](m5-desktop.md#original-pixel-editor-color-contract)
now resolves the S04 OK color pair as logical palette9→7. This removes that
contract blocker. The [accepted pixel integration](m5-desktop.md#desktop-pixel-acceptance)
now joins host validation, actual desktop painting/single import, classic sheet
output, native restoration and source-free replay. The nested bulk-import workflow
now preserves the outer draft's extent/key/markers while retaining accepted images
through Cancel, Save and replay; extended sheet fallback traces use replay v37.
See [pixel import completion](m5-desktop.md#nested-pixel-import-and-export-fallbacks).
The desktop target selector now reaches the supported city, flag, explosion,
cursor, terrain/detail, Forest, river and coast choices through the existing host.
Connected Hills/Mountains now use the resolved mapping; these integrations do not
complete M5. See [target selection](m5-desktop.md#desktop-asset-target-selection).
The [original asset observation](m5-desktop.md#original-asset-interchange-and-capture-key)
loads all five exported sheet families and checks original editor output. It
resolves another S04 detail: accepted-target capture samples its key from the
normalized top-left pixel. The cleanroom acceptance path now samples that key;
replay v38 distinguishes new captures from legacy v36/v37 frames. Existing stored
graphics are not migrated. See the [capture correction](m5-desktop.md#sampled-pixel-capture-and-legacy-replay)
for validation and remaining editor gates.
The [connected-terrain observation](m5-desktop.md#original-connected-terrain-bank-resolution)
now resolves the remaining bank question: Hills48…63, Mountains32…47 for both
initial loading and bulk import. Initial/accepted rendering and desktop targets
now use that mapping; replay v39 preserves historical rejected requests separately
from new admission. See [the integration evidence](m5-desktop.md#connected-terrain-desktop-integration)
for validation and remaining gates.
The six desktop rule editors now have a complete-file original-MGE interchange
observation: custom exports load in the original editors, all 356 required rows
across nine sections survive original rewriting with one intentional unit-cost
edit, and the production F03 reader verifies the complete returned definitions.
The separate original technology numeric-input discrepancy remains recorded,
without changing the explicit S04 contract. See
[rule interchange](m5-desktop.md#original-rule-editor-interchange).

### Scenario rule customization

Extend M4a's four slices according to the
[rule customization design](rule-customization.md#scope-and-delivery). Reuse its
definitions, evaluator and pure-hook contract; do not introduce a second scenario
rule engine. These tasks join the scenario client, event/dialog, editor and
checkpoint work above. They do not move ordinary-game Lua rules out of M4a.

1. **M5-R01 — Scenario definitions and binding.** Select behavior documents and
   declared scripts through actual scenario packages and editor validation.
   Capture their resources, fingerprints and grants in scenario saves/replay.
   Require explicit enabling; classic import does not execute adjacent scripts.
   Verify package/editor round trips, changed or missing resources and rejection
   before installation without damaging the current session.
   The [desktop package editor](m5-desktop.md#desktop-package-authoring-and-archive-startup)
   now validates behavior/script selections and exports exact source archives;
   archive editing, inheritance, locale selection and fresh-process startup are
   covered. Editor-produced single-player step tasks now have waiting/accepted
   private-choice cold restoration, cancelled-approval isolation and producer-free
   replay evidence. Current-world export now connects standalone native single-player
   world authoring and restored owners to fresh-process startup with accepted
   rule, event and media changes. The offline package editor also sets typed
   variable defaults for single-player and hotseat. Fresh starts require new
   task approval. See [the supported path](content/content-archive-format.md#exporting-a-current-desktop-world).
   Other editor/profile exit review remains separate M5 work.
2. **M5-R02 — Scenario terrain and building checks.** Bind declared scenario
   facts/restrictions at their owning eligibility sites and exercise real
   scenario/editor callers. Preserve the existing classic scenario gates and
   separate player, direct/queued and AI paths. Test scenario-state changes,
   absent cities, changed-owner/deleted targets, and observer-safe explanations.
   Native owner/replay cases now cover stale/reused worker slots, foreign replacement
   units, direct terrain-editor bypass and live A03 terrain recommendations. Actual
   AI worker selection and farmland completion now have full-round native restore/
   replay evidence for allowed/revoked scenario permission. A full F04 round now qualifies actual AI A02 building selection after
   completion against allowed and
   revoked scenario permission, with native restore/replay and private observation
   checks. Human conquest now checks production
   repair against declared facts and new-owner knowledge through the P06 window
   and settled native save/replay. OC2OWN19 now retains the native scenario capture
   at its required report, including prior one-shot event effects and accepted
   replies. Paid V06 revolt also qualifies production repair through ordinary,
   treaty-incident and double-payment paths, one-shot CityTaken effects, settled
   save/replay and desktop double-payment reports. [Editor copying after revolt](m5-desktop.md#scenario-requirement-and-modifier-review)
   also qualifies the direct S03 bypass, Palace retention and native restoration.
   The enclosing pending espionage command remains outside save admission.
3. **M5-R03 — Scenario technology modifiers.** Supply declared persistent
   scenario inputs to the existing modifier sites, keeping pure functions
   stateless. Run actual scenario operations that change those inputs or grant
   advances, then verify city/unit effects and supported save/load/replay.
   Native scenario integration now exercises all nine registered modifier operands
   through real variable/technology commands, C03 content/tax, turn upkeep and
   naval allowance, including revocation, queued restoration and replay. The
   [C04 integration](m5-desktop.md#scenario-requirement-and-modifier-review)
   checks five governments, wrapping arithmetic and a failed operand after a grant.
   Preserve arithmetic,
   event/mechanic ordering and already committed prefixes; no script writes
   directly to calculation scratch or world fields.
4. **M5-R04 — Scenario effects and continuations.** Bind effect hooks through
   the host-issued scenario client and actual owning operations. Define exact
   event stages, nested scheduling, one-shot order and failures before exposing
   acquisition or other event effects. Preserve V03 grant/Library/government
   ordering rather than replacing it with a deferred generic notification.
   Integrate private branching dialogs, explicit versioned scenario variables
   and pending operations, interruption/resume and hotseat authority. Replay
   recorded task operations/choices once; pure rule hooks reevaluate under the
   pinned behavior identity. Run shared native/browser resource and integration
   cases, including task failure after committed effects.

The implemented [declared-value boundary](content/scenario-variables.md) joins native
package schemas, scenario writes, existing terrain/building/modifier conditions,
pure hook inputs and native owner/step checkpoint/replay. The separate desktop editor, event-stage and hotseat evidence is indexed in the
[acceptance matrix](m5-acceptance.md).
A combined native hotseat fixture now joins fortress/Bank requirements and a
Radio-dependent naval modifier to declared scenario effects, a second seat's private
choice, waiting/accepted native restoration and two handoffs. Desktop consent and
reply controls preserve earlier effects and conceal the interrupted actor's data.
The shared Lua step fixture additionally runs these rule/technology/treasury
effects and both private branches through the actual adapter, including failure
after committed effects, waiting/accepted task restoration and source/version
rejection. Both branches now also pass through the actual desktop task host and
Save controls: cold restoration of the private choice without source files,
accepted-response reload, exact world/process and both RNG comparisons against
uninterrupted completion, city/unit rule outcomes and two normal handoffs.
See [the combined desktop evidence](m5-desktop.md#combined-hotseat-rules-through-desktop-cold-loads).
The native hotseat owner now also journals and replays recorded operations without
a Lua producer, including private authentication, both rule branches, task failure
after effects and two normal handoffs. Explicit update delivery preserves command
retirement, and recorded private timeouts preserve their deadline semantics.
Desktop native-save recording now captures resources, storage and private view
inputs in OC2DHR01, with fresh replay consent and authentication. Accepted owners
join the existing replay sequence, and capture precedes task teardown. This
profile includes explicitly approved initial player-task leases. Its OC2DHR02 extension records enabled
human-turn timer clock/scheduler inputs and suspend/resume, with exact state audits.
The real desktop Lua route also qualifies private cold saves, countdown report
retention, natural expiry and authenticated handoff through this timed capsule;
see the [branch evidence](m5-desktop.md#timed-lua-producer-and-countdown-report-retention).
The joint player/scenario route also records four accepted native-save owners,
including a paused player's restored binding, and replays them after source/storage
removal. Missing player authority approval rejects without output; see the
[joint replay evidence](m5-desktop.md#joint-player-and-scenario-operation-replay).
The [turn subscription](m5-desktop.md#private-choice-and-next-turn-continuation)
also survives a cold load and producer-free replay. It observes settled global
turns and does not supply nested acquisition effects. V03 retains the grant and Library stages within its owning operation.
The four scenario rule integrations pass together on the documented desktop
profiles. No general replay claim is made for other startup profiles.
See [desktop replay evidence](m5-desktop.md#desktop-native-hotseat-replay-capsule).
Operation replay is distinct from task restoration.

**Scenario rule exit gate:** all four integrations pass with an authored scenario
using custom terrain/building requirements, a technology modifier and an actual
effect/decision continuation. Verify save/resume during a private choice, unchanged
earlier effects, changed/missing script handling, deterministic replay and two-seat
hotseat privacy. Classic/default scenarios retain their contract behavior. These
gates supplement M5's existing scenario/editor and original-interchange scope;
arbitrary custom behavior is not a claim of original-peer compatibility.

## M5a — Desktop layout and playability

**M5a implementation is ready for hands-on qualification.**
M5a-07 remains open independently of M6. The
[Linux Release record](validation/m5a-corrective.json) identifies the
build and retests for timed saving, pending decisions, movement following,
scenario calendars and city replay. The [ledger](m5a-progress.md)
records desktop checks for M5a-01 through M5a-06. Complete the
[playthroughs and independent comparisons](testing/m5a-review-record.md)
and retest any resulting fixes before closing M5a. Follow the
[desktop plan and acceptance matrix](m5a-desktop.md) for Linux single-player
and hotseat. M5's completed feature checks remain the regression baseline.

1. Capture the desktop baseline. Deliver an [illustrated title menu and setup](m5a-desktop.md#game-startup)
   with a clear route through world and civilization choices to the first turn.
   Include graphics configuration, loading, scenarios and hotseat entry.
2. Deliver [P06's city overview](algorithms/P06-city-interface.md#desktop-city-overview)
   with a playable work map next to citizens, resource balances,
   growth and production. Complete city actions and verify the effects in place.
3. Make the [turn screen](m5a-desktop.md#turn-screen) map-first with a
   compact status column. Verify mouse gestures, unit tracking, turn
   progression, live effects and notices. Use the [shared theme](m5a-desktop.md#shared-desktop-presentation)
   across the [dialog inventory](m5a-dialogs.md). Deliver the [graphical spaceship](m5a-dialogs.md#spaceship),
   council, throne, technology tree, world reports and endings. Check nested
   and automatic interactions. Preserve P01–P10, W03 and N04 semantics and
   existing map, content and shortcut coverage.
4. Complete the [desktop menu and hotkey checklist](m5a-commands.md).
   Separate commands from button construction before removing the toolbars.
   Wire all nine classic menu groups, session additions, local menus,
   mnemonics and context-sensitive keys to their correct dialogs and actions.
   Prove each route through real input, including blocked and stale cases.

**Exit gate.** Close M5a-01 through M5a-07 with inspected desktop captures,
real input and gameplay checks at the [specified sizes](m5a-desktop.md#acceptance-checks)
and the complete [hands-on review](testing/m5a-playability.md). Include a
30-turn opening, an empire of at least 15 cities, war, late game, hotseat,
save recovery and comparisons of common tasks with classic play. Reconcile
every [dialog case and variant](m5a-dialogs.md#evidence-and-closure), including
the [resource index](testing/m5a-dialog-index.md). Original screen pixels
and native control sequences remain optional.

## M5b — Classic art on desktop

**Implemented on Linux in the isolated M5b worktree.** The
[acceptance record](validation/m5b-artwork.md) covers M5b-01 through
M5b-04. The [corrective pass](validation/m5b-artwork-review.md) adds
first edits from captured sheets, generated and predefined native package
artwork, and exhaustive subject binding checks. Personal installation
review remains separate. Single-player and hotseat use the selected classic scenario's
sheets, including partial overrides. Ordinary games can select classic
art independently of game data and the HD atlas. See the
[art guide](content/desktop-art.md) for the six sheets, additional
data-only illustrations, fallback behavior and recovery limits.

## M5c — Sound and Civilopedia

**Implemented for Linux single-player and hotseat.** The
[initial record](validation/m5c-content.md) and [corrective review](validation/m5c-corrections.md) cover the
[five deliverables](content/desktop-options.md#m5c--sound-and-civilopedia)
through desktop automation, rendered pages and PCM submission. The
[manual checks](testing/m5c-content.md#listening-and-personal-installation-review)
remain open. Classic scenarios retain overrides across native manual saves.
Effects and compatible articles can also be selected independently of
artwork and gameplay data with bundled rules.

**Exit gate.** Verify M5c-01 through M5c-05 in the desktop. Exercise all eight
art, sound and article combinations plus game defaults. Check actual playback,
visible articles, scenario restrictions, cancellation, offline recovery,
supported replay and private handoff. Record device listening and independent
review separately. Preserve the M5a-07 build, profile and evidence. Its
hands-on qualification remains required for M5a. Music, movies, general interface
translation and new platforms remain outside M5c.

## M6 — Complete desktop original-peer multiplayer

Owners: N01–N05, with F04/F06, simulation, scenario, and P05 interaction joins.

Track [M6 acceptance](m6.md) alongside M5a-07. Continue live mixed-peer
development in the [Linux/Wine lab](m6.md#private-wine-lab) following the
[Windows handoff](m6.md#311-windows-closeout-and-return-to-wine).
Prioritize the simultaneous turn stalls, reconnect and pending host transfer.
Keep deterministic cleanroom regressions for admission, identity and operation
authority. Reserve native Windows for targeted qualification and Windows-specific
discrepancies. Exercise the [network-only menu and shortcut cases](m5a-commands.md#implementation-and-evidence)
in their eligible peer contexts. Keep live original-peer runs in both host
roles as distinct evidence for G16–G18.

- Finish native TCP/UDP adapters and discovery, lobby/admission, player versus
  connection identities, password/setup exchanges, and both host roles.
- Complete sequential and simultaneous turns, per-operation authority, state
  sections/diffs/checksums, locks, deferred inputs/popups, barriers and clocks.
  Apply received outcomes exactly once and never reroll them.
  Implement these paths behind the session mode/authority adapter, preserving
  N03's distinct host/client loops. Keep controller and transport identities
  separate; map to classic fields without a mandatory protocol extension.
  Prove requests execute only on the designated peer and resolved results do
  not reenter player-command execution. The logical service boundary does not
  imply that the host owns every simulation operation.
- Complete save/resume, running join/reconnect, disconnect recovery, and host
  transfer while operations are pending. Test both migration directions and
  failure prefixes, including required replies after dialog failure/timeout.
- Run multiple cleanroom peers under a deterministic fake transport, then live
  original/cleanroom mixed sessions in both host roles. Replay captured transcripts
  for regression; retain live runs as a distinct interoperability requirement.
  Give each simulated peer its own runtime and process context; exercise binding
  and pending-interaction changes during disconnect/reconnect and host transfer.
  No peer independently runs F04's single-player loop as a multiplayer substitute.
- Exercise local console/script commands with original peers in both host roles.
  Verify ordinary N02 authority, request/result routing and exactly-once effects
  with no new wire fields or peer runtime requirement. Test stale authority,
  disconnect/reconnect, host transfer and task suspension/resume; received
  resolved outcomes must never cause a script to apply or reroll them again.
- Qualify scenario scripts separately from player automation: assign each supported
  operation its mode-defined executor, route private choices, and reconcile pending
  script/event state during reconnect and host transfer. Prove exactly-once effects
  with original peers using existing wire contracts. Reject unsupported scenario
  extensions before admission; do not assume arbitrary Lua branches or dialogs are
  representable by the classic protocol. No browser network scope is added.

**Exit gate:** G16–G18 pass against the original target for sequential and
simultaneous play, random operations, join/resume, discovery, and host transfer
in both directions on desktop. Browser releases have single-player and hotseat
gates; browser mixed-peer sessions are outside this milestone.

## M7 — Close conformance and package releases

Track [M7 evidence and remaining work](m7.md) separately from the
[M6 desktop qualification](m6.md). Reconcile G16–G18 and repeat affected
checks against the combined candidate before making release claims.

- Close the applicable [M2-F01–F08 follow-ups](m2-closeout.md#explicit-follow-up-work)
  before claiming full performance/platform/device acceptance. GPU promotion
  remains conditional on M2-F03; closing development did not change defaults,
  budgets or the evidence required for support claims.
- Complete the X02 G01–G23 ledger across the advertised nominal domain. Give
  each unresolved retained read, specification ambiguity, original-run gap,
  or restricted feature an explicit disposition and evidence needed for closure.
  Keep optional legacy transports and original-pixel fidelity separate.
- Run bidirectional save/map/scenario interchange with absent/stale replay
  metadata, real mixed-peer sessions on desktop, and native/WASM replay consistency
  for shared portable behavior.
- Run sanitizer, parser/codec/protocol fuzz, partial-I/O, resource-failure,
  long-session, browser memory/performance, and packaging smoke tests appropriate
  to the implemented domain. Ensure diagnostics preserve committed effects and
  cannot manufacture success or drop required replies.
- Produce desktop bundles/packages and web artifacts with pinned content,
  checksums, notices, dependency inventory, documented save locations, and
  capability limits. Verify clean installation without a development checkout.
- Verify the browser offers single-player and hotseat only, including
  console/script admission. Check explicit unavailability of network resume while
  preserving supported classic file import/export and F06 mode adaptation. Qualify
  browser local play against its own release gates without a transport service dependency.
- Package the native inspection CLI and document output/API versions, exit
  statuses, console commands and example player scripts. Exercise tools-only,
  scripting-disabled and headless scripting configurations. Include script
  import/export and task-state persistence in browser packaging tests; do not
  bundle Lua into targets that do not use it.
- Document the optional native SQLite exporter, analysis schema and sample
  cross-snapshot queries. Verify enabled/disabled export packaging, source and
  access provenance, and opening an export with an independent SQLite client.
  Keep SQLite out of core, ordinary web and non-export tool packages; analysis
  databases are not supported save files or replay checkpoints.
- Publish bounded test reports with specification/fixture/policy/content hashes,
  original executable identity where used, exact tested platforms, and remaining
  gaps. Never infer whole-game conformance from test counts alone.

**Exit gate:** the release's stated feature and platform claims match the
evidence. A full X01 compatibility claim requires closing its required gaps;
an earlier release must name its narrower supported scope.

## Coverage map

This routes every specification family into implementation work. It supplements,
and does not replace, X02's operation-level coverage ledger.

| Specifications | Main delivery milestones |
| --- | --- |
| F01–F03 | M1 foundations; M4a behavior definitions/binding; consuming-rule variants through M3–M7 |
| F04–F05 | M3 turn/setup slice, M4 completion, M5/M6 mode integration, M5a desktop setup and introduction |
| F06 | M1 codecs; M3 playable round trip; M5/M6 scenario/session coverage |
| W01–W06 | M1 geometry; M3 visibility/work; M4 complete world behavior; M4a terrain requirements |
| U01–U07 | M3 lifecycle/movement/orders; M4 complete unit/combat behavior; M4a declared movement modifiers |
| C01–C09 | M3 city slice; M4 complete economy/trade/capture; M4a building dependencies and modifiers |
| V01–V08 | M3 basic government/research; M4 full civilization/outcome behavior |
| A01–A08 | M4 real mechanics/policies; M4a configurable policy reads; later scenario/network variants |
| S01–S04 | Foundations/hooks in M1/M4; full scenario/editor domain and M4a rule integrations in M5 |
| N01–N03, N05 | M1/M2 protocol experiments; ongoing hooks; M6 desktop mixed peers |
| N04 | M5 desktop/browser hotseat and mode adaptation, M5a desktop concealment and handoff review |
| P01–P03 | M2 map rendering, interactions and content, M3–M5 live mechanics and editors, M5a turn screen and graphical city map |
| P04–P05 | M2 map text, input, shell and dialogs, M3 live commands, M5 remaining interactions, M5a startup, all desktop menus, hotkeys and dialog routing |
| P06–P10 | M3 city UI, M4 caller integration, M5 reports, media and content, M5a city layout, reports and play review, M5c Civilopedia and sound effects |
| X01–X02 | M0 boundary; M1 runner; every milestone; M7 claim audit |

## Immediate implementation backlog

Implement [M6](m6.md) in parallel with the outstanding desktop review.
Run [M5a-07](testing/m5a-review-record.md) on Linux. Record the six
unassisted sessions, focused checks, physical audio review and independent
classic comparisons. Reproduce defects from saved positions where possible
and repeat affected checks after corrections. Keep the
[independent command list](m5a-commands.md#command-availability) and
[dialog inventory](m5a-dialogs.md) as review inputs. Preserve the
following obligations throughout.

1. Preserve [desktop M5 acceptance](m5-acceptance.md), including M5-R01–R04,
   the [corrective review](m5-desktop.md#desktop-corrective-review) and explicit deferrals.
   M4a-01–04 are complete for ordinary desktop games; preserve their
   [acceptance evidence](m4a-acceptance.md), selected resource limits and the
   completed M4 desktop behavior with its separate qualification limits.
2. Carry the remaining cross-platform M3 checks and F06 scenario/browser
   file-library work into their owning milestones. Preserve failure effects,
   cancellation and explicit persistence completion; generated/ordinary-loaded
   desktop games are already covered by the M4 closeout.
3. Preserve every MV01–MV30 row in the [map acceptance matrix](testing/map-rendering.md)
   as live providers replace authored fixtures. Run applicable Linux regressions
   and exact retained/fresh comparisons with source/content-bound evidence;
   browser execution is deferred for this pass.
4. Carry [M2-F01–F03](m2-closeout.md#explicit-follow-up-work): unchanged interactive
   performance and startup/download/resource budgets, plus GPU correctness and
   promotion. CPU remains the default; neither the Mac timing improvement nor
   passing GPU reruns erase outstanding failures.
5. Carry [M2-F04–F08](m2-closeout.md#explicit-follow-up-work) through host/UI/media
   integration and [platform qualification](testing/platforms.md): remaining
   browser/OS matrices, native loops, accessibility/displays, physical audio and
   storage failure coverage. Preserve separate OS-interruption, extra-RID and
   release gates before claiming support.

For each slice, read the owning specification, record any gap, implement the
smallest coherent operation, test its boundary and failures, update coverage and
integrate a real caller before declaring the family delivered. Do not count source
files, assertions or green headless CI as proof of complete gameplay or desktop UX.
When the assigned task is the complete renderer, continue through all its matrix
rows and gates; completing one coherent slice does not complete that assignment.
