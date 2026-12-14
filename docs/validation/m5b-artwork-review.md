# M5b artwork corrective review

Linux x64, 14 December 2026. The [initial review](m5b-artwork.md) remains
the record for its builds. This pass began at `d0311848` and tested
implementation `5dcc46be` on `codex/m5b-classic-art`.
[Receipts](m5b-artwork-review.json) identify the Release binaries and
individual runs. Local files below are relative to `build/m5b-review/`.
See the [reproduction procedure](../testing/m5b-artwork.md).

## Findings

| Finding | Correction | Evidence |
| --- | --- | --- |
| First graphics edit | The desktop import, pixel and export services share the owner's accepted graphics and captured sources. Conversion from displayed indexed artwork preserves the full logical palette, transparency, markers and backdrops. The separate external import palette window and S04 output rules still apply to their original operations. | `handoff-editor` uses three processes. Prepare captures a scenario BMP over a separately selected GIF installation, changes the scenario, supplies conflicting gameplay files and moves both source roots. Edit opens the first unit from a native save, paints, cancels, reopens, applies, checks the destination BMP and compares all other map units and markers. It opens unedited ICONS, saves again and replays the accepted edit offline. Restore repeats the checks and resaves. The editor suite covers import, export failure and retry. |
| Launch selection | Fresh native packages capture the ordinary base for generated and predefined worlds. Declared graphics overlay that base, including when classic gameplay data is supplied separately. Native recovery and recorded playback use their retained inputs. Alder Valley again accepts explicit map artwork. | The four package pairs below cover standalone packages. The scenario driver samples settings and direct commands. Classic gameplay folders for native packages were code-reviewed separately. |
| Subject bindings | Advance and wonder identities come from bundled rule definitions. The guard still checks slot, name, classification and custom rules as applicable. Explicit government pictures have distinct keys. Changing a symbol leaves other installation illustrations visible. Arrival can display without an orbit backdrop. | `handoff-editor/edit-subjects.png` and `handoff-editor/restore-subjects.png` check rendered Electronics, Flight, Nuclear Power, Anarchy and Despotism cards. Both runs verify distinct markers for every manifest binding, all 100 advance slots, 28 wonders and 7 governments, incompatible subjects and preservation of other illustrations after an icon edit. |

## Launch matrix

| Run | Selection and result |
| --- | --- |
| `verified-package-base`, `verified-package-declared` | Predefined native world. Single-player and hotseat each rendered the installation unit or the declared replacement, retaining the installation technology symbol. Both modes saved and reopened with the source sheets removed. |
| `verified-generated-package-base`, `verified-generated-package-declared` | Same four entry and four recovery checks for generated worlds. Each package run saves a real view and a separate rendered unit control from that owner's effective selection. The marker's blue channel is 60 for base and 153 for declared artwork. |
| `auto` | 1200×850 single-player. Automatic partial scenario over HD, cold load, canceled switch, second scenario, return and ordinary game. |
| `mixed`, `hd` | Game default at 1200×850 fills missing scenario families from installation. HD at 800×600 skips installation. Both retain scenario precedence. |
| `temporary` | 800×600 Classic with HD available. The setting lasts for the process. Cold recovery retains the images and a subsequent new game has no remembered installation. |
| `classic`, `private` | All six scenario families without HD. Single-player at 800×600 and 150% GL, hotseat at 1200×850. |
| `override` | Hotseat at 800×600 and 150% GL with HD available. Explicit pink override over the green neighboring file. |
| `alder` | Two direct 1200×850 launches. The installation produced orange units and the scenario override produced pink units. |

Each of the seven scenario cases checks a new process after source removal.
The authored campaign lacks full menu text and uses the existing bundled
menu fallback. The `hd-owner` and `art-owner` bundled runs compared
single-player and hotseat state including both random streams, pending
input, notices and next-turn behavior. Both expected-state files and the
next-turn record matched byte for byte after save, resume and autosave.

## Picture audit

All 359 identifiers resolve to distinct keys and marker pixels. This is
a binding check. A particular playthrough displays only eligible subjects
and layers. Reserved advance slots do not unlock research. Government slots
0 and 1 intentionally share the classic TILES86 crop only as fallback.
The [art guide](../content/desktop-art.md) distinguishes the six editor
tool cells currently used from nine other readable sheet cells. The three
editor resources and six pointers have separate consumers. Setup prompts,
leaders, treaties, city facilities and sites, throne layers and ship parts
retain their existing context and composition requirements. Scene and
Civilopedia probes check representative controls. No result here certifies
every possible subject in live play.

## Verification and limits

- SDK 11.0.101, runtime 11.0.0. Root, App and Desktop.Automation
  Release builds passed without warnings. All three solutions passed
  formatting verification. The native suite passed 3,474 tests with
  zero failures and 11 conditional skips in audio, video and platform
  storage. All 119 Python tests passed.
- Content schemas, gameplay values, pinned assets and 368 map bindings,
  project boundaries, coverage and conformance inventories, M5a dialog
  and command inventories passed. Inventory checks do not requalify play.
- The editor suite passed 5,215 checks. Civilopedia passed 282, package
  editor 41, advisors 1,586, launches 134, herald 27 and endings 146.
  Desktop binding, single-player and hotseat file operations, timers,
  private and timed replay passed.
- CPU covered 31 boards and 317 selector identities. All 348 retained
  GL results matched a fresh render on this Radeon 890M. The CPU and GL
  presentation checks each passed 108 retained versus fresh frames.
  CPU versus GL differences are reported separately.
- The driver recorded the same desktop build identity for all seven
  scenario runs and both Alder Valley launches. Probe receipts retain
  their individual identities. The formatter added a final newline to
  the illustration test after some probe runs. The handoff build includes that newline. The
  rebuilt commit repeated the full three-process editor and illustration
  exercise, declared predefined package entry and recovery in both modes
  (`handoff-package`) and both Alder Valley launches (`handoff-alder`).
  The receipt separates the earlier scenario DLLs (`reviewBinaries`)
  from the committed implementation build (`binaries`).

The 15 recorded M5a Release hashes matched before and after. No M5a build
or profile was used for these exercises. The branch remains isolated.
Only authored fixtures and pinned replacement content were tested.
Independent review with personal installations and scenarios remains
necessary for visual fidelity, unusual palettes, marker alignment and
real-world file combinations. The [earlier practice procedure](m5b-artwork.md#handoff)
still applies to the authored examples.
Keep private inputs, captures, saves and replays local. M5a-07, independent
sound and Civilopedia selection, protected classic HOT exchange, browser
delivery, additional platforms and M6 retain their previous dispositions.

## Hands-on launch

Run these in Bash. Each command starts in the isolated checkout and uses
a profile separate from the earlier review. For automatic scenario art over HD

```bash
cd /home/peter/.codex/worktrees/m5b-classic-art/openciv2-cleanroom
dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll \
  --assets build/m2-browser-content/runtime --fonts build/local/_deps/dejavu-src \
  --storage-directory "$PWD/build/m5b-review/hands-on/hd" \
  --renderer-settings "$PWD/build/m5b-review/hands-on/hd.json"
```

For classic artwork with no HD atlas, supply the absolute path to a
directory containing loose sheets at the prompt

```bash
cd /home/peter/.codex/worktrees/m5b-classic-art/openciv2-cleanroom
read -r -p 'Classic artwork directory > ' pictures
dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll \
  --classic-art "$pictures" --fonts build/local/_deps/dejavu-src \
  --storage-directory "$PWD/build/m5b-review/hands-on/classic" \
  --renderer-settings "$PWD/build/m5b-review/hands-on/classic.json"
```

Use **Play a Scenario**, select a working copy of the SCN, set its
classic gameplay directory separately and choose **Check artwork**.
Compare briefing and map, unit shields, city workers, reports and
Civilopedia. Try Cancel before applying a pixel edit. Apply can write to
the working copy. Save natively, quit and load that save again from the
same storage profile without the artwork argument. Check unedited units
and the edited cell. Repeat hotseat entry and inspect handoff concealment.
