# M5c Linux corrective review

**Implementation complete for independent desktop review.** The five
findings below were exercised on Linux x64, in the isolated M5c worktree.
The production changes end at `fe77d909` and the driver changes at
`221dfb16`. Physical listening and personal installation review remain open.
Use the [reproduction and listening guide](../testing/m5c-content.md).
The [initial record](m5c-content.md) retains its own scope and identities.

See the [corrective receipt index](m5c-corrections.json) for the implementation
commit, Release DLL digests, input and screen manifests, logs, PCM sequences,
checkpoint digests and per-run build identities. Private artifacts live in
`build/m5c-review/`. No installed assets, screenshots, credentials, saves or
replay traces accompany this report. Inputs are authored cleanroom fixtures.
No independent original-game observations were made.

## Findings

| Finding | Correction | Verification |
| --- | --- | --- |
| M5c-01/03 capture capacity | Acquire event paths before optional ordinary cues. Keep both S02 observations, including absence. For ordinary effects capture only the winning candidate. | `catalog-{external,embedded}-{single,hot}` each supplied all 35 effects in **both** directories plus 30 distinct event names. Each submitted 3000–3028 in order, 2029 from home, then combat 3001. Cold recovery with inputs moved submitted only 3001. |
| M5c-04 advance expiration | Apply the P08 standard fact gate independently of the expiration prefix. Preserve authored prefixes. | 24 combinations of scenario DESCRIBE present/absent, PEDIA absent/empty/other section/full and all three article modes after source deletion. 151 content and 356 UI checks. The rendered Communism fixture links to Pyramids and Hanging Gardens with the standard facts suppressed. |
| M5c-05 desktop drivers | Share outer OC2GRC01–09 checks, keeping the existing parent lengths and nested SHA-256 checks. Wait for actionable hotseat controls during concealment and scroll long setup panels into view. | Two Python tests include invalid versions, invalid lengths, truncation and altered digests. Real OC2GRC09 saves passed native scenario automation (26), private hotseat task (28) and turn-event (28) checks. The source-hidden recording run passed 28 checks. It replayed 11 segments and a one-segment continuation, rejecting eight malformed cases for each. The OC2ENV10 reader retains the earlier environment gates. |
| M5c-03 mute and ownership | Applying Sound off cancels the active device, drops pending cues and invalidates the queued generation. A new owner waits asynchronously for the old device to close. | In `cycle-single` and `cycle-hot`, disabling Sound during a held event closed the device. Two queued cues never opened it. A second save after re-enabling matched all four owner blocks. Combat submitted 3001. The separate held-device probe used a cold save and tested discarded startup, mute, conceal/reveal, disposal and replacement. It observed six alternating opens and closes and [3000, 3001] repeated three times. |
| M5c-01/02 diagnostics | The briefing and Graphics Options summarize outcomes without naming the event, trigger or path. Hotseat concealment gates the active summary. | OCR of 21 panels covers missing, empty, invalid, unreadable and over-budget BELL, home fallback and matching free fallback. In all seven cases ordinary combat still submitted 3001. |

The 128-path and 64 MiB ceilings and the save encoding are unchanged.
The focused resource tests cover 95 paths, the exact ceiling, an explicit
over-count error, a sparse oversized file and offline absence preservation.
A present but unusable override blocks substitution. On recovery a zero-byte
capture cannot distinguish an empty file from an unreadable or over-budget
input. The summary reports these together. A recovered fallback is identified
as captured without guessing whether the original input was installed or free.

## Cross-workflow verification

- **M5c-01/02/05.** All 18 fixed-seed scenario runs passed. In each mode
  the world, gameplay archive, gameplay RNG and presentation RNG matched
  across the eight source triples and Game default. Saved preferences,
  temporary selections, CLI overrides, scenario retry, A → cancel B → B →
  A → ordinary game and offline recovery were exercised. The hotseat driver
  checked silence at 29 handoff observations across the nine fixed runs.
- **Bundled rules.** All nine startup and resume pairs passed for both modes
  with the installation moved. The pending choice, identity, before/after
  state and next-turn receipts matched byte for byte within each mode.
  The engine-only autosave control passed. Four generated/predefined package
  pairs covered selected bases and explicit declarations.
- **Regression controls.** Ordinary replay (16), hotseat replay including
  timers, editor (5,217), package editor (41), file and binding suites passed.
  The private owner checks passed disabled timers, cancellation, throne
  timeout and next-seat behavior. CPU and GPU presentation each passed
  108 comparisons. M5b checks included captured editing through three
  processes, a hotseat artwork run and 800 × 600 at 1.5× GPU scale.
- **Build and repository.** SDK 11.0.101, Release, zero warnings or errors
  in root, App, Automation and Desktop Automation. Formatting and verification
  passed for root, App and Desktop Automation. Root tests passed 3,480,
  with 11 conditional skips. Enabled provider runs passed 9 video, 2 Vorbis
  and 2 audio tests, including the ten provider skips. Windows delete sharing
  is inapplicable here. Classic resource tests passed 70 and automation 82.
  Python discovery passed 121. Conformance, assets, content schemas,
  gameplay inventory, managed boundaries, coverage, dialog and map checks
  passed. The 15 recorded M5a Release binary digests matched before and
  after the pass.

## Reproducing the receipts

The index includes 39 scenario receipts and 28 probe directories. Screen
and input aggregates hash a sorted compact JSON object mapping relative
paths to lowercase SHA-256 digests. `reproduction` identifies the final
scripts. `fixtureDriverVariants` identifies the working copies used for
the full-catalog and small-window scroll checks, the additional free-effect
case and the mute-cycle resaves. The original 18 matrix runs preceded
those driver refinements. All 39 scenario receipts match every recorded
OpenCiv2 production DLL. The native and hotseat driver outputs retain
their own reporting-source hashes. `private` is the successful owner
rerun. The testing guide uses fresh names to avoid replacing these files.

## Evidence limits and reruns

Use the production Release directory for listening. Marker evidence uses
a copy with an instrumented native audio provider. The isolated PipeWire
sink verifies a real provider in a separate suite. Neither establishes
speaker output. The synthetic fixture has incomplete menu labels.
Use manual native saves for self-contained recovery. Classic saves retain
external dependencies and engine-only autosaves retain their prior scope.
Protected classic HOT, browser delivery and additional platforms remain
deferred. M5a hands-on qualification still gates M6.

Early development attempts included stale-build rejections, incomplete
fixtures, clicks outside a scrolled viewport, a transition mistaken for
a handoff, and a disabled-timer callback missed under load. The private
owner rerun passed without changing any timer or assertion threshold.
An early replay attempt exhausted a test-only heap cap. Another stopped
after recording. The full replay rerun passed with a larger test process
heap and unchanged resource limits. The held-device probe also caught
overlapping device lifetimes before the cross-owner wait was added. Only passing runs are indexed.
