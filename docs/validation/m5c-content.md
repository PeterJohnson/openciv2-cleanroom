# M5c Linux desktop acceptance

**2026-12-14 · Linux x64 · .NET SDK 11.0.101 · Release.** Implementation
`ba56628a` follows the prepared plan `6c5ddd95` on corrected M5b
`53880a7f`. [Run the checks and listening exercise](../testing/m5c-content.md).
The [SHA-256 index](m5c-content.json) identifies the actual builds, authored
inputs, pictures, checkpoints and playback results. Raw outputs are local
under `build/m5c` in the isolated worktree.

All five deliverables have desktop automation evidence. **Open manual
qualification** covers physical listening and review with a personal
installation and scenarios. No original executables, reconstructed behavior
or original-game observations contributed to these results. Historical M5a
and M5b evidence retains its original scope.

## What passed

| Deliverable | Evidence and result |
| --- | --- |
| M5c-01 | `unit3` and `seat3` exercised the scenario before the new settings. The final fixed-seed runs repeat title → Play a Scenario → classic data folder → briefing → map → manual native save → separate process with the input directories moved. The pink Lantern, terrain, event, combat and authored article survive. The one-shot load sound stays consumed. |
| M5c-02 | Settings, Verify, Use for this game, Save defaults, restart, Forget, moved folder and independent CLI roots. `settings.log` covers partial roots, bad candidates and profile separation. `verify-settings`, `verify-temp` and the matrix use desktop controls. Both generated and predefined package probes cover both modes with and without declared replacements, startup and cold recovery. Package sounds win and a package catalog keeps its own subject policy. |
| M5c-03 | [35 fixed identities](../content/desktop-effects.md), separate S02 lookup, matching free effects and silence. The desktop submits the expected PCM at the native ABI. The editor suite covers installed sound, stale input, accepted replacement, parent cancellation, failed writes, resave and replay. A separate real provider run used a private sink. |
| M5c-04 | Rendered unit and government pages, scenario facts and description, rule compatibility, active statistics, blanks, invalid indices, duplicates, selected-language FRE, concept exception, advance suppression and section fallback. `last-book` passed 151 checks and `last-help` passed 282 including links, history, refresh and private Help. `private-owner2` covers concealment and expiry. |
| M5c-05 | Nine configurations in **each** of single-player and hotseat, first with the authored scenario and separately with bundled rules. The default single-player run cancels B, opens B, returns to A and starts an ordinary game. `release-single` and `retry2` exercise briefing Back, selection of another SCN, city view, article and combat. No rejected candidate sound was submitted. |

## Scenario comparison

The production desktop ran in private Xwayland windows at 1200×850.
The input driver enters 123 through Settings. The `fixed-XYZ-{single,hot}`
receipts use d for Game default, o for HD or OpenCiv2 and c for Classic.
X selects art, Y ordinary sound and Z articles. Compare `ddd` and all eight
binary triples. The driver checks the map colors, selected sheet digests,
article pixels via OCR, submitted samples and the recovered game. It moves
the scenario, home and any installation before opening the save. CLI
selections return to default on the recovery launch.

| Item | Default | OpenCiv2 | Classic |
| --- | --- | --- | --- |
| Remaining art under the partial scenario | HD | HD | Installed sheets and pictures |
| Unmodified BIGGUN in the captured resolver | Home 2002 | No classic WAV, eligible for free effect | Installed 4002 |
| Anarchy description on screen | Home article | Revolution | Copper compass |
| Scenario content in every configuration | Lantern, beacon, Glass Island signal | Same | Same |

Both modes have the same world, gameplay RNG, presentation RNG and gameplay
archive hashes **within each mode** across all nine selections at the
pre-combat native save. Earlier `game-*` runs used the title's clock seed
and are excluded from that equality claim. Save envelopes themselves carry
different presentation resources. The per-mode hashes are in `seed123`.

The driver copies the application and substitutes a recording audio provider
in that copy. Each numeric marker identifies all 800 alternating mono samples
at 8 kHz, in signed 16-bit source units. An empty list means no submission.

| Exercise | Initial event then combat | After cold open and combat |
| --- | --- | --- |
| Scenario A | 3000, 3001 | 3001 |
| A, cancel B, B, A, ordinary game | 3000, 3001 | 3001, 5000, 5001, 3000, 3001 |
| Both scenario overrides absent, installed effects | 2000, 4001 | 4001 |
| Both absent, OpenCiv2 effects | 2000, matching free LARGEXPL | Matching free LARGEXPL |
| Malformed, empty or unreadable override | Silence | Silence |
| Disable Sound after the event | 3000 | Silence |

The free case checks the selected leaf and nonzero 22.05 kHz PCM. These
are representative cue executions. BIGGUN tests base selection directly.
The table of 35 identities is a binding inventory. Mixed-case names are
intentional. Authored fixture menus and synthetic labels are incomplete,
so the desktop can also show a missing GAME menu warning. Seven fixed-seed hotseat runs
explicitly checked silence before Continue at 21 gates across entry and
recovery. The other two ran before this assertion was added.
The native audio suite separately tested completion, looping, cancellation
and replacement against an isolated PipeWire sink.

## Bundled rules, persistence and replay

`bundled-XYZ` uses real Avalonia controls, owners and storage with separate
entry and resume processes. It renders Settlers, checks the active effect
resolver, saves an unanswered tax choice, verifies concealment before
authentication, answers once and continues the handoff. Source reports
match before and after removal. Within each mode the entire expected
choice, interaction identity, cursor, notices and before/after world and
RNG checks match byte for byte. The next-turn audit matches too. The
final `last-bundle` rerun includes the engine-only autosave control.

The four package pairs run generated and predefined startup and resume
in both modes. They verify installed and declared HELISHOT selection and
guard against substituting a generic article when the package omits
required policy. Ordinary startup and replay (`replay-fresh`, 16 checks),
native editor replay, source-deleted hotseat replay, timer, binding, file,
package editor and CPU/GPU presentation suites passed. The presentation
checks exercised 108 rows per backend. The private owner probe initially
missed its 700 ms callback under concurrent load. Its unchanged rerun
passed disabled timer, private history removal, throne timeout, cancellation
and next seat. No timing threshold was relaxed.

Use [manual native saves](../content/classic-gameplay-resource-format.md#m5c-desktop-bases)
for offline recovery. Existing engine-only autosaves retain package content
and their prior limitations. Older uncaptured inputs stay uncaptured.
Classic SAV and HOT remain externally dependent. Protected classic HOT
interchange remains deferred. Keep saves and replay files with installed
inputs private. Music, movies, general translation, browser delivery and M6
are outside this change. M5a-07 still gates M6.

## Build and regression record

- Release builds of root, App, Desktop Automation and the optional Automation
  test solution passed. Formatting and verification passed for root, App
  and Desktop Automation. Both Python driver files passed Black.
- Root tests passed 3,479 with 11 conditional skips and zero failures.
  Enabled separately, native audio passed 2, video 9 and Vorbis 2, including
  the ten provider skips. Windows delete-sharing is inapplicable on Linux.
  The focused classic gameplay resource suite passed 69. Automation passed 82.
- Conformance, assets, schemas, gameplay, graph, coverage, dialog and map
  validation passed. Python discovery passed 119. These inventory checks
  complement desktop execution.
- All 15 recorded M5a Release binary hashes matched before and after.
  The M5a profile and evidence were left untouched.

The index lists 35 scenario exercises with 513 screenshots, plus 30 probe
directories. It records the available build identity file digests. Early scenario,
bundled, failure and regression runs are incremental builds. Fixed-seed
scenarios and the final focused reruns use the final managed Release code.
Manifest hashes cover compact sorted JSON maps of relative names to file
SHA-256. The index keeps distinct results for the selected runs. Local
development attempts and private saves are excluded from the published
artifacts.
