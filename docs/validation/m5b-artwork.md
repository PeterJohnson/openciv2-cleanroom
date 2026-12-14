# M5b desktop artwork review

See the [follow-up review](m5b-artwork-review.md) for the corrected
editor inputs, package and Alder Valley entry, and illustration coverage.
The results below describe the earlier builds.

Linux x64, 14 December 2026. Implementation `f4decc1d`. [Build and result hashes](m5b-artwork.json)
identify the isolated implementation, earlier runs and handoff binaries.
[Reproduction](../testing/m5b-artwork.md) and the
[art guide](../content/desktop-art.md) cover setup, formats and fallbacks.
Paths below are relative to the isolated worktree's ignored `build/m5b/`.
The captures use authored geometric markers, repository fixtures and the
pinned replacement pack. No installed artwork is distributed. These are
cleanroom integration results. No original-game behavior is inferred.

## Delivery and inspection

| Delivery | Result | Evidence |
| --- | --- | --- |
| M5b-01 | Passed | Before general art work, `a5` opened a partial SCN at 1200×850 through Play a Scenario with HD and no art switches. Pink Lantern on the map and orders, city, production and Civilopedia. Cold native recovery with the two source trees moved. `a6` canceled replacement, switched to the green scenario without rules, switched back and started a bundled game. `h1` repeated private entry and recovery at 800×600. |
| M5b-02 | Passed | `r1`, `r3` and `s3` cover 150% at 800×600 without HD. `r2` supplies every scenario family with HD available. `s4` supplies them in 1200×850 hotseat without HD. `s1` uses Game default to fill gaps. `s2` uses HD despite a verified folder. `r8` overrides a conflicting neighbor explicitly. `r7` covers mixed 1200×850 hotseat. |
| M5b-03 | Passed for the documented data bindings | See the separate screen table below. HD compositions and loose pictures have distinct checks. The 640×480 and 1280×480 reference canvases retain their layout. Rendered probes use real controls with constructed presentation data. |
| M5b-04 | Passed | `r9` repeats A → cancel B → B → A → ordinary via X11. `editor8` covers accepted vs staged edits, cancellation, restoration and native replay environment round trip. `art4` and `baseline4` match across both owners and a full subsequent turn. CPU and GPU checks below. |

The handoff runs `final-sp`, `final-hot` and `final-hd` use the committed
Release binaries. Single-player also opens Ctrl+P after recovery and
zooms out and back through the keyboard.

The file picker independently previews the selected directory. In the partial
case the invalid BMP is reported and the mixed-case GIF supplies pink units.
The complete case selects a valid BMP over an orange GIF. The fixture's
minimal classic text intentionally causes a missing GAME menu section
notice. The bundled menu fallback works. This fixture tests image provenance
and placement. Its geometric shapes are deliberately easy to distinguish.

## Sheets seen in play

| Family | Evidence and visual check |
| --- | --- |
| TERRAIN1 | Teal ground on the map and city worker tiles. CPU network, agriculture, blending, fog and resource cases. |
| TERRAIN2 | Contrasting connected relief and water details in complete vs partial maps. Renderer checks cover orientations and shorelines. |
| CITIES | Houses beside the selected unit and city labels. Map cases exercise flags, size, styles, walls, markers, faction colors and fortifications. |
| UNITS | Pink marker on map, orders, Defense Minister (F2), production and Lantern article. Orange installation marker in ordinary play. Renderer exercises stack, status, shields and registration. |
| ICONS | City economy and rule images, plus grid, selection, radius, disorder and explosion bindings in the renderer. Editor checks exercise technology and building replacements. |
| PEOPLE | Row of portraits in the city, compact portrait in Attitude Advisor (F4). Four eras × eleven slots and eleven small slots have individual bindings. The fixture gives every slot a marker. The gameplay run samples the active era. |

Representative captures include `r1/entry-city.png`, `r1/entry-F2.png`,
`r1/entry-F4.png`, `r2/entry-production.png`, `r9/entry-pedia.png`,
`r9/recovery-second.png`, `r9/recovery-ordinary.png`,
`s3/recovery-ordinary.png` and `r3/entry-private-0.png`.

## Illustrated screens

The [binding inventory](../content/desktop-art.md#optional-installation-illustrations)
gives identifiers, dimensions, placement and fallback. The four
`supplied-*` captures in `editor8/rule-icons` use a source without an atlas.

| Family | Verification and limits |
| --- | --- |
| Title and setup | `r1/entry-title.png` and `r1/recovery-size.png`. New backdrop and setup marker appear behind or beside existing controls. |
| Leader, diplomacy and treaty | `supplied-subjects.png` has the actual audience header with portrait and peace symbol. The advisor and herald suites separately cover live behavior. No claim of witnessing every portrait in a negotiation. |
| Government, wonders, advances | The same window renders three Civilopedia cards. Subject and editor tests prevent attaching an unrelated stock picture to a renamed subject. The encyclopedia suite exercises classic and native pages. |
| Interface and editor | Economy crops in play, two supplied tool labels in the subject window. `s1` verifies EDITORPT and TILES86 admission and recovery. A supplied pointer binding was checked at 32×32. The OS cursor itself was outside the window capture. |
| City panorama | `r2/entry-panorama.png` via City View, `supplied-city.png` with an inland backdrop, housing and a facility. Compare HD coast, river, inland and crowded compositions. |
| Throne | `supplied-room.png` renders the opening state with paired columns and a complete source for upgrades. HD initial, preview, mixed and completed rooms plus advisor upgrade and cancel checks. |
| Spaceship | `supplied-ship.png` renders the populated bays. HD assembly, partial, launch and flight checks cover state transitions. Arrival still uses the existing arrival placement. |
| Other media | Existing drawn controls, layouts, built-in cameos, movie and sound paths remain. No new executable, library, animation or video extraction. No separate selector for sound or Civilopedia in M5b. |

## Regression scope

- Seeded production startup with and without installation art passed 224
  and 222 assertions respectively. Each pair then passed 138 cold resume
  and 56 autosave checks without an explicit installation. The byte-identical
  expected records include world and both RNG hashes before and after a
  pending decision, prompt, interaction, cursor and notices. The next-turn
  audit matched. Timed hotseat replay separately covered private report
  clearing, suspend/resume, obsolete deliveries and 35 replay frames.
- CPU matrix passed 31 boards and 317 selector identities. Sixteen no-atlas
  retained vs fresh camera changes covered zoom, resize, 1×, 1.5× and
  distant pans. The Radeon 890M GL run gave exact retained/fresh results
  in all 348 rows, including 102 classic-only rows at 1× and 2×. Both
  presentation runs passed 108 rows. CPU and GPU rasterization differs.
  The receipt reports the maximum mean channel error by theme. No speed,
  driver portability or additional platform qualification is implied.
- Editor 5,215 checks, advisors 1,586, encyclopedia 282, package editor 41,
  launches 134, herald 27 and endings 146. Desktop binding, single-player
  and hotseat file checks, failure-safe replacement, private replay and
  timers passed. Native artwork restoration and rejected inputs have codec
  tests. Classic files and preexisting unsupported replay cases keep their
  external dependencies and limitations.
- .NET SDK 11.0.101, runtime 11.0.0. Root, App and Desktop.Automation
  Release builds and format verification. Native suite 3,474 passed,
  11 conditional skips, zero failures. All 64 gameplay resource tests
  passed again on the handoff build. Python suite 119 passed. Project
  boundaries, coverage inventory, conformance metadata, schemas, gameplay
  data, pinned assets, 368 map bindings and the M5a dialog and command
  inventory passed. The inventory does not requalify every input route.

## Handoff

Keep the original M5a checkout on its playtest branch. All 15 recorded
M5a DLL hashes were checked before and after. The isolated build is for
hands-on testing. Keep private installation inputs, screenshots and derived
saves local. M5a-07 remains open. Protected classic HOT exchange, browser
delivery, additional platforms and M6 retain their previous dispositions.

From the isolated checkout, launch with HD and automatic scenario selection

```sh
cd /home/peter/.codex/worktrees/m5b-classic-art/openciv2-cleanroom
dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll \
  --assets build/m2-browser-content/runtime --fonts build/local/_deps/dejavu-src \
  --storage-directory "$PWD/build/m5b/hands-on/storage" \
  --renderer-settings "$PWD/build/m5b/hands-on/renderer.json"
```

For a second independent profile without HD, using the authored picture folder

```sh
cd /home/peter/.codex/worktrees/m5b-classic-art/openciv2-cleanroom
dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll \
  --classic-art "$PWD/build/m5b/practice/pictures" --fonts build/local/_deps/dejavu-src \
  --storage-directory "$PWD/build/m5b/hands-on/classic-storage" \
  --renderer-settings "$PWD/build/m5b/hands-on/classic-renderer.json"
```

1. Under Play a Scenario select `build/m5b/practice/lantern/art.scn`.
   Enter `build/m5b/practice/home` as classic data, choose **Check artwork**
   and start the classic scenario. Use Scenario People 4. Check the map,
   Ctrl+P, F2, F4, Homeland, City View, production and Lantern article.
2. Save natively and reload from the matching profile. Open `green/art.scn`
   under the same practice root, cancel at briefing and then accept it.
   Start an ordinary game and check that green artwork disappears.
3. Repeat with `complete/art.scn` and the no-HD profile. Try hotseat and
   confirm the outgoing map and reports disappear. In the HD profile,
   verify a personal artwork folder under Game content and compare
   Game default, Classic and HD for legibility, colors and alignment.
   The fixture checks cannot judge the aesthetics of a personal installation.
