# Validation status

The C# core/CLI and bounded application/automation hosts have executed native and
browser evidence. This page distinguishes those checks from desktop acceptance
and whole-game compatibility. Build and test commands are in the
[build guide](../BUILDING.md) and [test matrix](../testing/README.md).

**M2 development is closed with tracked deferrals.** The
[closeout review](../m2-closeout.md) reconciles the Linux, Mac, Windows and browser
records and assigns M2-F01–F08 to follow-up work. [Desktop M5](../m5-acceptance.md) closed on Linux with protected classic HOT interchange explicitly deferred.
The [Linux review index](m5-desktop-review-2026-12-11.json) identifies the initial cleanroom runs.
The [corrective review](m5-desktop-corrections-2026-12-12.json) pins the
subsequent build and fresh-process checks. Only the latter bundled probe used
shared storage for both modes.
The [legacy save exchange](m5-legacy-interchange-2026-12-11.json) and
[flat map comparison](m5-flat-map-2026-12-11.json) separate original UI
observations from the desktop reimport checks.
The [original HOT observation](m5-hotseat-interchange-2026-12-11.json) records the separate exchange and control limitation.
Original full performance/platform acceptance remains open; the
dated failures and skips below are preserved, and CPU remains the default.
The combined Linux checkout passes native tests and CPU/GPU matrices. Its shared
WASM matrix hit an allocation failure; a logging-only diagnostic rerun passed.
Both results are retained in the closeout, with the unresolved failure assigned
to M2-F02/F04 rather than declaring the current browser matrix accepted.

## Linux M5c sound and Civilopedia

The [corrective review](m5c-corrections.md) and its [receipts](m5c-corrections.json)
track the five follow-up findings. The [initial record](m5c-content.md) and [receipt index](m5c-content.json)
cover authored fixtures, both local modes, offline recovery and submitted PCM.
[Device listening and personal content review](../testing/m5c-content.md#listening-and-personal-installation-review)
remain open.

## Linux M5b desktop artwork

The [corrective review](m5b-artwork-review.md) and
[receipts](m5b-artwork-review.json) cover the three independent findings.
The [initial review](m5b-artwork.md) and [hashes](m5b-artwork.json)
cover the isolated classic artwork build. They distinguish authored scenario
entry, cold recovery, illustrated controls, editor and renderer checks from
[unassisted M5a qualification](../testing/m5a-review-record.md). Reproduce
with the [Linux driver](../testing/m5b-artwork.md).

## Linux M5a desktop review

The [ledger](../m5a-progress.md) links the individual builds, captures
and retests for M5a-01 through M5a-06. All 100 command routes have desktop
checks. Of 164 dialog cases, 152 have desktop checks, seven concern M6
peers and five fall outside the local profile. Local denials still apply.

- [Corrective Release](m5a-corrective.json) identifies the Linux build,
  timed private saves and replay, keyboard recovery, camera, calendar and
  practice position checks. The [reconciliation](m5a-reconciled.json)
  records 15 unavailable historical artifacts and their separate reruns.
  Run `python3 tools/check_m5a_evidence.py` with local evidence present.
- [Desktop artwork](m5a-desktop-artwork.json) records the supplied atlas,
  setup, city, ship, diplomacy, research and related control runs.
  The [ledger](../m5a-progress.md#desktop-artwork-follow-up) explains
  the advisor retest and the limits of visual review.
- [City and native checks](m5a-last-city.json) cover both sizes, 150%
  scaling, the native suite and separate Linux media runs.
  [Related controls](m5a-count1-controls.json) identify the matching
  advisor, input, ownership and bundled runs.
- [Restored inspection](m5a-inspect-result.json) covers both 44-step
  hotseat reruns and compares 31 images with the [map gallery](m5a-map-review.json).
  See [foreign inspection](m5a-inspected-foreign.json) and the
  [control repeats](m5a-inspect3-controls.json) on that build.

These are cleanroom results. [M5a-07](../testing/m5a-review-record.md)
still requires unassisted play, listening and independent comparisons
with classic play. M6 remains blocked.

## Linux M3 playable profile

The [Alder Valley record](m3-linux-playable.md) covers the local game under
the authored rules, the direct and console flows, native graphical input,
classic resume, loaded inspection and optional SQLite export. Full
cross-platform M3 acceptance remains pending.

## Current local validation

The [2026-12-11 original map-editor observation](../m5-desktop.md#original-map-editor-interchange)
qualifies one desktop-exported round map through exact original load/save and
reload/save. Its [metadata receipt](m5-original-map-2026-12-11.json) identifies the
supplied binary, Wine, input/output and screenshots. Other map domains and
scenario/asset interchange remain open.

The [2026-12-11 scenario round trip](../m5-desktop.md#original-scenario-and-returned-save-interchange)
also reaches original play/save, production desktop load/save and original
reopen/save for one authored exported world. Its
[receipt](m5-original-scenario-2026-12-11.json) separates original observations
from nine cleanroom regression checks and records all comparison differences.
Matching custom rules/events/assets and broader scenario acceptance remain open.

The [one-time event observation](../m5-desktop.md#original-event-execution-and-consumption-interchange)
qualifies one desktop-authored every-turn message and gold grant in the original
game. Consumed survives desktop load/save and suppresses the next original turn's
reward/message. Its [receipt](m5-original-event-2026-12-11.json) retains the exact
event fields and eight desktop load checks; other event families remain open.

The [classic Editor menu integration](../m5-desktop.md#classic-editor-menu-routes)
joins eight existing panels to captured MENU command IDs, with live admission,
event export and pending-choice/stale-click checks. It is desktop integration
evidence, separate from the independent original-game observations above.

The [original pixel-editor observation](../m5-desktop.md#original-pixel-editor-color-contract)
resolves S04's indexed OK conversion using an original unit editor, Cancel/OK
file comparisons and ordinary palette controls. Its
[metadata receipt](m5-original-pixel-2026-12-11.json) binds the reusable driver,
external original runtime, screenshots and output. Desktop pixel acceptance,
nested bulk import and target selection now have authored integration evidence.
The subsequent [five-family original asset observation](../m5-desktop.md#original-asset-interchange-and-capture-key)
loads exported UNITS, CITIES, ICONS and both TERRAIN sheets. Its
[receipt](m5-original-assets-2026-12-11.json) records three fresh controls and exact
pixel/palette comparisons. It exposes an additional sampled-capture-key contract
now implemented by cleanroom acceptance, with legacy replay semantics retained
by versioned pixel frames. See the [correction record](../m5-desktop.md#sampled-pixel-capture-and-legacy-replay).

The [connected-terrain observation](../m5-desktop.md#original-connected-terrain-bank-resolution)
resolves the remaining P03/S04 bank discrepancy across all connected Hills and
Mountains, before and after bulk import. Its
[receipt](m5-connected-terrain-2026-12-11.json) binds the original observations and
exact complete-sheet output. The subsequent
[desktop integration](../m5-desktop.md#connected-terrain-desktop-integration)
records corrected routing/rendering, persistence and replay checks. These bounded
results do not close the whole asset-editor gate.

The [Windows M2 validation](m2-windows-2026-11-20.md) on 2026-11-20 Pacific
records managed/Native AOT input and shutdown, native pickers and persistence,
the 31-board CPU raster matrix and offline audio checks. Its two native storage
failures are fixed in the [storage correction](m2-windows-storage-fix-2026-11-20.md):
nine storage tests and 488 native tests pass, with one audio-device skip. Full
platform, browser and performance gates remain open; the initial receipt is retained.

The [2026-11-20 Mac M2 follow-up](m2-macos-fixes-2026-11-20.md) fixes the reviewed
P02 registry hash and initial focus of keyboard-opened native dialogs. Two
renderer iterations reduce the 1080p browser dirty-world p95 to 54.6–55.2 ms, with
exact endpoint images. The 16.7 ms target and remaining platform gates are still
failed/pending under full acceptance; they are explicit closeout deferrals.
The [initial Mac run](m2-macos-2026-11-20.md) retains the original
failures, broader Apple M4 native/Chromium checks and baseline timing evidence.

The opt-in desktop Native AOT build passed
[Linux validation](desktop-aot-2026-11-17.md) on 2026-11-17 Pacific: publication,
six actual pointer checks and normal shutdown, plus the same checks for the
managed default and all 454 core tests. AOT locks cover Linux x64, macOS ARM64 and
Windows x64; that earlier record exercised only Linux AOT compilation/execution.

The .NET 11 and shared SkiaSharp 4 upgrade passed
[local Linux/Chromium validation](dotnet11-2026-11-18.md) on 2026-11-18 UTC,
including native/browser behavior, actual application input, extracted CLI
packages and collector smoke checks. That record identifies the uncommitted
tested tree and report hashes. The [previous .NET 10 run](local-2026-11-17.md)
remains historical evidence. The upgraded hosted workflows have now passed for
the signed Native AOT lock correction, as recorded below. The later Mac/Windows
records above add bounded desktop checks; complete platform qualification remains open.

## M2 map slice

The [local media and platform follow-up](m2-local-closeout.md) adds native/browser
WAV playback, explicit failure/cancellation, fullscreen modal-focus recovery,
and current startup measurements with pinned graphics/fonts. Its handoff keeps
physical output, other platforms, GPU pixel failures and performance budgets open.

The [storage and service record](m2-storage-services.md) covers native/IndexedDB
persistence, actual Linux/browser selection and export, restart behavior,
preference writes, explicit time and silent completion. The local follow-up adds
WAV output; live-session loading, scenario video and remaining host acceptance
retain their own gates.

The [menus and dialogs record](m2-menus-dialogs.md) covers the shared action model,
Linux/browser dropdowns, correlated custom choices, focus and stale-target
handling. The later Mac records add real NativeMenu/input and dispatcher-progress
evidence; full deadline/peer delivery under native tracking remains M2-F05.

The [browser GPU default record](m2-browser-gpu-default.md) covers shared native
and WASM navigation/history, art/density galleries, resource replacement and
production startup choices. Native gates pass, but browser pixel failures block
promotion; CPU remains the default on both platforms. Full performance and
platform gates remain open.

The [GPU sampling follow-up](m2-gpu-sampling.md) isolates and repairs the
SwiftShader terrain errors with a shared native/WASM regression probe. It keeps
the intermittent hardware failures and GPU-default decision open.

The [staged GPU optimization record](m2-gpu-optimization.md) evaluates command
reuse, shared tint masks, stable placement, sparse damage and retained map
regions against the preserved renderer. Its experimental visual failures and
target-hardware measurements remain separate from complete M2 acceptance.

The [browser performance record](m2-browser-performance.md) compares Software2D
and WebGL with CPU/GPU composition at 1080p, 4K and 5K. Ordered foreground
commands improve sustained 1080p GPU pan with exact paired endpoints; terrain
rebuilds, world updates and dense overviews retain failed performance gates.
The [zoom stall investigation](m2-browser-stalls.md) follows those terrain rebuilds
through raster/detail transitions and evaluates serial browser atlas batching.

The [GPU composition experiments](m2-gpu-experiments.md) compare batching,
preparation offload, retained content, cache budgets, pipelining and native input
latency at 1080p, 4K and 5K. They repair a stale-upload error in the CPU baseline
and supersede the [first prototype's](m2-gpu-composition-prototype.md) performance
conclusion and earlier warm hardware-Xwayland timings using the affected path.
GPU composition remains experimental; the measurements and pixel comparisons
are separate from full M2 acceptance.

The [Riverbend validation record](m2-map-slice.md) covers pinned graphics and
fonts, the Linux interaction and the CPU raster workloads. The later
[browser map record](m2-browser-map.md) covers pinned HTTP content admission,
the full shared MV01–MV30 matrix in WASM and the production WebGL gallery.
Unavailable platform checks remain open.

Complete-renderer acceptance is separately tracked for
[P02 MV01–MV30](map-visual-coverage.md) against the
[M2 matrix](../testing/map-rendering.md) and
[interactive performance contract](../performance/map-rendering.md). Backend
functional evidence, hardware performance and complete platform gates are
separate; expanding the specification does not extend earlier test reports.

## Executed cross-platform CI

Commit `9bc6e0176872d63504b2a206ecadbe3a3c9624b4` passed the
[build and test workflow](https://github.com/PeterJohnson/openciv2-cleanroom/actions/runs/44235017302)
and [repository checks](https://github.com/PeterJohnson/openciv2-cleanroom/actions/runs/44235017244).
All five build/test jobs succeeded: implementation coverage, browser/Lua/application
input, and the Linux x64, macOS ARM64 and Windows x64 core/CLI/package jobs.
The native jobs include successful managed desktop builds and Native AOT
publication with the corrected signed-package locks. Linux additionally passed
managed and AOT X11 input; Windows/macOS desktop interaction remains unverified.
This is a workflow/job-status check of the .NET 11 revision, not a new downloaded
artifact receipt or target-hardware performance measurement.

### Earlier artifact receipt

Commit `7a3a3199f90ab0bb98bb425590e04ab17b311c4f` passed the
[application/core CI run](https://github.com/PeterJohnson/openciv2-cleanroom/actions/runs/44027604903)
and [repository checks](https://github.com/PeterJohnson/openciv2-cleanroom/actions/runs/44027604889)
on 2026-11-17 UTC. The immutable [receipt](ci-2026-11-17.json) records original
run/job IDs, architectures, report hashes and artifact/package digests. Its paths
and branch names identify that executed revision; they are not current build
instructions. Repository layout changes require fresh validation before claiming
that CI has executed the new revision.

| Surface | Executed result |
| --- | --- |
| Linux x64, macOS ARM64, Windows x64 | 454 core tests per target: 432 shared groups, twenty native I/O and two API-boundary checks; zero skips |
| X02 | 57 selected cases on all three native targets and Chromium, with equal observations and consumed prefixes |
| Independent CLI/helper drivers | Eight suites, 56 tests per native target, including five SQLite CLI tests |
| Optional runtimes | Thirteen Lua groups and four SQLite tests on each native target; thirteen Lua groups also on WASM |
| Self-contained CLI archives | 36 base and 41 SQLite extracted-package cases per target, zero skips; bundled CoreCLR observed with installed-runtime roots empty; two manifest rejection checks per archive |
| Browser application | Sixteen actual pointer/keyboard checks; 432 shared groups; versioned conformance and Lua parity |
| Linux application/runtime | Six actual X11 pointer checks and normal window close; Lua sanitizer harness; SIGINT/SIGTERM/closed-output checks |
| Tooling/publication | Locked restores, formatting, dependency graph, source identities, desktop build/publication and dependency/font notices |

The native targets used Ubuntu 24.04 x64, macOS 15 ARM64 and Windows Server 2022
x64, with SDK 10.0.404/runtime 10.0.15. Browser CI used Chromium 145.0.7632.6 and
Playwright 1.58.2. Reports preserve the actual runtime/compiler and binary hashes.
CI artifacts are evidence, not signed releases or original-game interoperability.

## Remaining acceptance

- Actual Windows/macOS desktop input and normal shutdown.
- Native OS interruption/output delivery and target-hardware performance on those
  platforms; Linux results do not establish them.
- Native execution of additional RIDs (`osx-x64`, `linux-arm64`, `win-arm64`).
- M2 map rendering, menus, fullscreen/mixed-DPI, IME/accessibility, content loading
  and native/browser storage.
- Later gameplay, complete automation, original-peer networking and signed releases.

Use [platform acceptance](../testing/platforms.md) to record results and failures.
Headless tests, emulated density and restore-only checks cannot close native
interaction or hardware-performance gates. Authored fixtures and C# regression
cases cannot replace independently captured original-game observations.

The [two-renderer integration](m2-renderer-options.md) adds desktop preferences,
GPU fallback/retry and deterministic atlas placement. Its scope is Linux only;
other-platform execution is explicitly deferred.
