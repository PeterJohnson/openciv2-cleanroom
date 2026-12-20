# Desktop content options

**Linux single-player and hotseat.** The [art guide](desktop-art.md)
describes the M5b implementation. [M5c](#m5c--sound-and-civilopedia) adds
independent sound and Civilopedia choices and a combined scenario exercise.
Keep the [M5a playtest build](../testing/m5a-review-record.md) fixed.
The [current settings](#settings-and-launch) extend those milestones with
Modern and Classic bases, music and a shared original game folder.

## What a player should be able to do

- Choose **Classic art**, keep the free sound effects and read the bundled
  Civilopedia in a new game. Keep the same rules, world seed and language.
- Keep HD art, choose installed sound effects and use classic Civilopedia
  articles. Leave music and movies alone.
- Open a classic scenario once through **Play a Scenario**. See its custom
  units, hear its event sound and read its descriptions without entering
  the same folder in several places or restarting the desktop.
- Return to an ordinary game without carrying over the scenario's art,
  sounds, text or preferences.

### Settings and launch

Open **Settings → Game content**. A fresh profile starts with **Modern**
in every row. To unlock **Classic**, choose the original game folder. The
desktop checks for a readable, nonempty `RULES.TXT` at its root, ignoring
filename case. This identifies a data folder without opening an executable.
Each family still needs its own files. **Verify** reports what was found.
**Forget** clears the folder and restores Modern. Style stays disabled even
with a valid folder.

| Setting | Modern | Classic |
| --- | --- | --- |
| Artwork | HD package, native theme or preview | [Installed sheets and illustrations](desktop-art.md) |
| Sound effects | Free effects for known sound identities | Installed `SOUND` WAVs for those identities |
| Music | Eleven pinned tracks | Personal track files in `Music` |
| Civilopedia | Bundled articles for compatible topics | Installed `DESCRIBE` and `PEDIA` in the selected language |
| Other game content | [Bundled English game](bundled-classic.md) | Installed rules, names, labels, text and other game resources for new worlds |
| Style | Current desktop dialogs | Unavailable |

Choose **Use for this game** for the next successful launch or **Save defaults**
for future games. The folder alone never selects installed rules for new
worlds. Advanced launch can explicitly override the data folder. Map and
scenario setup can reuse the original folder. Native packages
retain their declared content. Scenarios keep their overrides, including
named event sounds. Only Classic artwork fills gaps from the installation.
Movies follow the game's existing resource lookup. Opening movie playback
still requires the explicit launch option.

Manual native saves restore captured game data, artwork, effects and articles.
The music playlist belongs to the local player and is chosen when opening
a game. Tracks are never embedded in saves. In an older profile, explicit
Classic choices with a valid folder survive. Former automatic choices become
Modern. A moved or incomplete original folder disables Classic for the session
until the player selects a valid folder and applies the choices again.

For file-based Classic music, place your own `Music/Track02.wav` through
`Music/Track12.wav` in the original game folder. The desktop also accepts
the same filenames ending in `.ogg` (Vorbis on Linux) when a WAV is absent.
It lists only tracks present, with their original numbers. No CD drive is
accessed. A missing requested track remains unavailable. The existing
[media limits](free-media.md) apply, including 32 MiB per encoded file,
ten minutes and 32 Mi samples. Use Vorbis for large PCM recordings.
The separate Media browser previews the pinned free library.

Keep the Sound and Music switches, font settings and CPU/GPU choice independent.

On **Play a Scenario** and **Load game**, show the actual sources and any
warnings. For example, “Units from scenario · Terrain from installation ·
Cities from HD · 1 sound unavailable”. Let the player inspect the affected
family, candidate, reason and fallback. Distinguish missing, invalid,
unsupported, intentionally empty and suppressed by scenario policy.
Keep unrevealed event details and private seat information out of this view.
Offer the same summary from the active game.

Explicit launch choices override remembered settings for that run. Preserve
`--assets`, `--fonts`, `--media`, `--map-art`, `--installation-art`,
`--scenario-art` and `--classic-content`, including existing showcase cases
and the optional opening movie. The art preference grants no movie or script access.

| Linux switch | Values | Scope |
| --- | --- | --- |
| `--sounds` | `modern`, `default` or an installation root | Ordinary effects in SOUND |
| `--civilopedia` | `modern`, `default` or an installation root | DESCRIBE and PEDIA in the active language |
| `--music` | `modern` or an installation root | Local playlist and logical track requests |
| `--classic-art` | Installation root | [Supported art](desktop-art.md) |

Each explicit argument applies for this launch. Use an absolute path or
`./default` for a folder named like a choice. The roots can differ. Each Classic
root must identify the original game. The old `openciv2` spelling is an
alias for `modern`. The explicit `default` for effects or articles follows
the game. For example, `--sounds /games/classic --music modern` keeps the
artwork and article choices. The settings preview checks TXT, while game
capture uses the game extension. OpenCiv2 keeps active names and game
facts. It cannot supply a compatible article for every custom subject.
See [effect identities](desktop-effects.md) and [reproduction steps](../testing/m5c-content.md).

### Loading classic saves

Choose **Load a Saved Game** for a single-player `.SAV` or **Hotseat → Load a
Saved Game** for a `.HOT`. Leave the data folder blank to use the bundled
English rules, city names and text. Choosing Classic artwork, music, sound
effects or articles in Settings does not change that choice.

**Advanced launch** shares one data folder field between new games and
loads. If **Other game content** is set to **Classic**, that field starts
with the installation path. Clear it to load a save with Modern defaults.

Choose **Game content** from the load screen or Settings. Under **Prefer
files beside classic saves**, each checked category gives nearby files
priority. All four start checked. Choose **Use for this game** or **Save
defaults**, then **Back to load**. The file and data folder stay selected.

| Clear this box | Result when loading a classic save |
| --- | --- |
| Artwork | Use the selected artwork base and skip nearby sheets. |
| Sound effects | Use the selected base for ordinary effects. Named scenario event sounds still follow their events. |
| Civilopedia | Ignore local `PEDIA` and `DESCRIBE` files and use the selected article base. |
| Rules | Ignore local `RULES.TXT`. Use the explicit data folder or bundled Modern rules if the folder is blank. |

Music already uses the selected playlist. The Rules checkbox controls only
the rules table. Local names, messages and scenario events keep their own
lookups. A selected rules file must be complete. Invalid selected rules
stop loading. Keep the scenario files together when moving a save.

Use **Check content** to see which rules source the desktop found.
Classic saves record numeric types without a complete copy of the rules.
OpenCiv2 cannot tell whether missing custom rules once changed those types.
For a modified game, choose its **Data folder for modified classic games**
or pass `--classic-content PATH` on a direct single-player load. That folder
supplies the base instead of Modern. To use its rules despite a conflicting
file beside the save, clear **Rules**. A mismatched table can change what a
saved unit or technology represents.
Use **Save native game** to keep the imported rules and captured resources
together. A classic quick save can still need its companion files.

**Play a Scenario** starts a new scenario, including from a `.SAV` used as
a scenario template. That setup and premade map setup still use classic data.

### Changing content during play

Open **Graphics options** with **Ctrl+P**. Expand **Game content for this
session** and choose **Modern**, **Classic** or **As loaded** independently
for artwork, ordinary effects, music and Civilopedia. Browse to a folder
containing `RULES.TXT` to enable Classic. **Apply** switches the active
presentation. **Cancel** discards the draft. **As loaded** returns a category
to its original selection, including any captured scenario files.

These changes last for this game session, shared by the local hotseat
players. Native saves keep the content selected at load time. Change that
selection on the load screen for a lasting change. Named event sounds,
accepted editor graphics and package-specific Civilopedia catalogs retain
their own behavior. The content selectors cannot replace live rules.
**Active artwork and content sources** lists the current selections.

Animated heralds play automatically when diplomacy screens are enabled
and the appropriate movie is available. An older save's herald preference
does not disable them. Skip and replay remain available.

### Modern content coverage

**Playing without an installation.** New single-player and hotseat worlds
work with the [embedded English pack](bundled-classic.md). Full map graphics
need the separate [HD atlas and DejaVu fonts](../BUILDING.md#avalonia-desktop).
The desktop uses preview graphics if those packages are missing. The staged
[free media](free-media.md) provides 78 effects and all 11 music tracks.

**Remaining gaps**

- The free movies cover the Pyramids and the Russian herald. The other
  27 wonder movies, 20 heralds, council films, opening, victory, defeat and
  space sequences have no free movie equivalents in this build.
- The English Civilopedia covers game mechanics and live facts. More
  historical articles, additional languages and custom scenario subjects
  need authored content. Council captions cover the supported lines.
- [Custom and extra sound slots](desktop-effects.md) and named scenario
  files can need scenario audio. Classic graphics editing can need original
  indexed sheets even when the game displays HD art.
- There is no bundled library of playable scenarios. Modified saves, classic
  scenario and map setup, and packages relying on host rules can need external data.
  Self-contained native packages and manual native saves can run offline.
  A save may itself contain imported classic files.

**Removing all classic-derived data.** The built-in pack currently embeds
four [converted stock components](../../data/gameplay/classic-mge-5.4.0f/README.md).
An independently authored replacement would need rules (including tribes
and leaders), city names, city preferences and compatibility mappings.
Preserve the existing stock data's provenance when distributing it.

## Starting point before M5b

| Area | Starting behavior | Change needed |
| --- | --- | --- |
| Art | [Program](../../src/OpenCiv2.Desktop/Program.cs) loads art overrides with explicit atlas and font paths. [MapArtSelection](../../src/OpenCiv2.Formats/Graphics/MapArtSelection.cs) reads five sheet families. | Resolve the actual candidate's files on every start, retry and replacement. Remove the atlas dependency for supported classic images. |
| Sound | [DesktopStockMedia](../../src/OpenCiv2.Desktop/DesktopStockMedia.cs) captures classic event waves and selected unit effects. [The game view](../../src/OpenCiv2.App/SinglePlayerView.Sound.cs) can play a stock effect. | Make the base selectable and report acquisition failures consistently across event and ordinary playback. |
| Civilopedia | [DesktopEncyclopedia](../../src/OpenCiv2.Desktop/DesktopEncyclopedia.cs) chooses classic or native pages from the active game. [ClassicEncyclopediaResources](../../src/OpenCiv2.Platform.Native/ClassicEncyclopediaResources.cs) already knows the scenario presence rules. | Select compatible article sources independently of the rules while retaining scenario restrictions, facts and links. |

## M5b — Classic art on desktop

### M5b-01 — Open a scenario with its own art

Start with one end-to-end desktop case. Use an authored `.SCN` with a renamed
unit, a distinctive `UNITS.GIF` and a partial terrain override. Open it from
the title with HD defaults and no art flags. Check the briefing where permitted,
map, orders panel, production list and Civilopedia. Save natively, quit, remove
the source folders and verify the same unit after reopening. Switch back to a
bundled game in the same process. Complete this case before widening coverage.

- Use the [F06 selected directory](../algorithms/F06-save-load-and-file-formats.md#entry-and-rule-context)
  from the actual requested file, including S01 retries, classic saves and
  hotseat. An art-only scenario can lack `RULES.TXT`. Avoid using the rule
  loader's temporary search directory or the previous game's directory.
- Apply [P03](../algorithms/P03-graphics-and-asset-processing.md) separately
  to each sheet. Try scenario BMP, then scenario GIF, then the installation
  GIF when enabled. Report a rejected candidate before taking the next
  permitted one. Fill remaining bindings from the selected native theme,
  then HD when available. When `--scenario-art` selects a different folder,
  show that explicit choice for this launch and use it as the scenario art
  source only. Never let a base preference displace a valid scenario override.
- For native packages, keep explicitly declared resources authoritative.
  Never discover neighboring assets or scripts through a package path.
  Apply accepted editor changes last, retaining the original selection for
  undo, cancellation and unedited families.

### M5b-02 — Make classic art a complete map option

Give **Classic** its own selectable installation source for ordinary games
and for gaps in scenarios. Support the following loose sheets independently.

| Sheet | Required visible coverage |
| --- | --- |
| `TERRAIN1` | Ground, resources, blends, fog, roads, rails and improvements |
| `TERRAIN2` | Rivers, mouths, coasts and connected relief |
| `CITIES` | Styles, sizes, walls, flags, owner colors, markers and fortifications |
| `UNITS` | Unit types, shield placement, stack and status overlays |
| `ICONS` | Technology, buildings, wonders, selection, grid, radius, disorder and explosions |
| `PEOPLE` | Add the P03 citizen sheets for four eras and small portraits across city and advisor views |

Retain indexed colors, transparency keys, anchors and logical dimensions.
Check the actual sheet dimensions against the classic profiles before
extending `IndexedMapSheet`, which currently expects 640×480. Use one art
selection for the map, city work tiles, setup, reports, Help and Civilopedia.
Audit `MapTextures.HasStock`, `MapPainter` and `RuleIconSource.Artwork` so
they test whether each requested image is available. An absent atlas must
not hide a valid sheet. Keep fonts independently usable and verify readable
labels without the HD package.

Show **Classic**, **HD**, **Mixed** or **Preview** based on effective coverage.
If only some sheets are usable, identify the gaps and retain usable supplied
art. Require a recognizable playable map with the complete classic set and
no HD pack. Test transparent edges, ownership colors and crisp scaling at
normal zoom, fractional scaling and after zoom changes.

### M5b-03 — Cover the rest of the desktop

Inventory each visible family against the [asset bindings](asset-format.md)
and the [desktop screens](../m5a-desktop.md). Include additional interface
icons, leader and diplomacy portraits, government symbols, editor tools,
title and setup pictures, wonder illustrations, city panoramas, the throne
room and the spaceship. For each family record the supported user-supplied
image source, semantic key, dimensions, placement, fallback and a real
screen check. Verify original-size compositions separately from the HD
layouts. Keep the current desktop controls and accessibility behavior.

Support explicitly supplied data-only images through documented bindings.
Atlas keys that resemble DLL paths are identifiers. They grant no filesystem
access. Keep unsupported resource families visible in the coverage list
with their replacement or unavailable state. Record missing format details
as specification gaps. Report sheet coverage and illustrated-screen coverage
separately before claiming complete classic art.

### M5b-04 — Verify replacement and rendering

Use one immutable selection per candidate in `LoadedGame`, `LoadedHotseatGame`
and the generated game paths. Hand that selection to the setup and play
views. On cancellation, restore the old owner's selection. On installation,
invalidate stale map textures, city images and cached icons together.
Exercise A → B → A with different images under identical filenames.
Verify the [map rendering matrix](../testing/map-rendering.md), including
CPU retained versus fresh frames, GPU comparisons, fast long pans into new
terrain, resize and zoom. Record any GPU limitations separately.

**M5b acceptance** requires the scenario round trip, complete six-sheet
coverage with and without HD, inspected mixed-source screens and a published
result for every illustrated family. Include single-player and hotseat at
800×600, 1200×850 and fractional scaling. A decoded sheet alone cannot
establish that a player saw it. Record any unsupported families explicitly.

## M5c — Sound and Civilopedia

**Implemented on Linux.** See the [acceptance record](../validation/m5c-content.md),
[reproduction and listening guide](../testing/m5c-content.md) and
[effect inventory](desktop-effects.md). Device listening and review with
personal installations remain open. Keep separate build outputs, storage,
renderer settings and test saves from M5a. The following requirements
define the delivery and qualification criteria.

### M5c-01 — Play a scenario with its own sounds and articles

Start with the authored M5b scenario. Give its renamed unit a distinctive
effect and description, trigger a named `PlayWaveFile` event and include a
topic with a scenario-specific fact. Supply distinguishable home versions.
From a fresh profile, choose **Play a Scenario**, the SCN and its classic
data folder once. Use the actual selected scenario directory, including
after a retry. Require no media switches or repeated folder selection.

Verify the unit art, both sounds and the article opened from the unit.
Save natively, quit, move the source folders, reopen and trigger another
cue and article read. Return to a bundled game without carrying over any
scenario content. Complete this desktop path before broadening the settings.

### M5c-02 — Choose each source independently

The original M5c checks covered Game default, OpenCiv2 and Classic, including
partial input folders. The [current settings](#settings-and-launch) require
the original game folder for every Classic choice. Bundled rules can still
use either classic family alone or both.

Use the same resolver for remembered defaults, one-game choices and explicit
command-line options. Show the effective sources and actionable diagnostics
before launch and in play. Test change, forget, restart, a moved folder and
cancellation. Check fresh generated and predefined worlds, classic file entry
and native packages in both modes. Keep package declarations authoritative
and retain accepted editor changes. Only the base choices may vary. Never
override scenario policy, change gameplay files or scan package neighbors.

### M5c-03 — Play the selected sound effects

Inventory the effects the desktop actually requests and map each supported
identity to its installed WAV and [free effect](free-media.md), where available.
For ordinary cues use the selected base after scenario overrides, following
[P10](../algorithms/P10-audio-video-and-animation.md). For named
[S02 PlayWaveFile](../algorithms/S02-event-language-and-execution.md#10-presentation-actions)
requests always check scenario `SOUND` first and preserve the required home
lookup, even when the player prefers free effects for ordinary cues.
Only an absent eligible fallback may use the matching free effect.
A present empty, unreadable or malformed override gets a diagnostic and
silence. Never substitute another sound. Retain native event bindings and
accepted sound edits. Check the capture limits before adding more cues.

On Linux, check the scenario briefing and Graphics Options (Ctrl+P) for
aggregate event sound results. Check the scenario and home SOUND directories
if a cue is missing. Repair a broken override or remove it to allow fallback.
No action filenames or triggers are listed. Native recovery preserves silence.
The existing save encoding represents both empty files and failed reads with
zero bytes, so recovery reports those together. The capture ceiling remains
128 paths and 64 MiB. A distinct scenario and home cost two paths per event
name, including observed absences. Remaining capacity can hold the winning
ordinary effects. Applying Sound off cancels active and queued event cues.
Re-enabling applies to future cues.

Test a named event WAV and a regular unit cue with different scenario,
installation and free versions. Include mute, failure, repeat, cancellation,
cold restore and concealment. Check the samples reaching the playback
device boundary, including expected silence. Confirm the actual sound by
listening on a device. Keep music and movies separate. Preserve existing
AVI lookup rules and track identities. CD emulation and new codecs need
their own scope.

### M5c-04 — Show compatible Civilopedia articles

Use [F03](../algorithms/F03-rules-and-configuration.md) section lookup and
[P08](../algorithms/P08-civilopedia-and-technology-tree.md) presence checks.
`DESCRIBE` supplies indices, descriptions and concepts. `PEDIA` supplies
authored facts and templates. In a separate scenario directory, missing
`DESCRIBE` can suppress descriptions and advance facts. A present scenario
`PEDIA` can suppress standard advance facts even when a section comes from
home. Preserve these distinctions, including empty files and the concept
exception. An eligible wonder expiration prefix and its wonder links can still
appear when an authored PEDIA suppresses standard advance facts.
A generic fallback article can be actively misleading here.

Bind by compatible topic and rule identity. Read names, numerical effects,
relationships and observer knowledge from the active game. Where a scenario
or native catalog owns the topic, honor its policy. Explain unavailable or
incompatible articles. Test renamed and duplicate topics, translations,
missing sections, empty descriptions, Help links, history, refreshed editor
art and private hotseat knowledge.

Check the rendered article and follow its links from the Help menu and
in-game controls. Preserve the selected language and the other consumers
in the [text inventory](text-resources.md). General interface translation,
council, briefings and credits are outside this milestone.

### Save, replay and distribution

- Capture approved inputs once at the appropriate load boundary. Record
  source family, logical name, selected layer, digest, absence and diagnostics.
  Keep new local folder preferences out of saves and shared reports.
- Extend the existing [gameplay resources](classic-gameplay-resource-format.md)
  only where necessary. Preserve the baseline art and its metadata separately
  from [accepted editor sprites](classic-asset-archive-format.md). Those
  sprites alone omit city anchors, civilization colors and some terrain
  layers. Specify versioning, byte limits, validation and old-reader behavior
  before adding fields. Check every manual save and supported replay envelope.
- New native saves must recover selected classic content after local files
  disappear or preferences change. Existing saves retain recorded absences
  and uncaptured states. Preserve replay limitations and existing autosave
  semantics. A restored path never authorizes a fresh disk read.
- Classic `.SAV` and `.HOT` retain their external content dependencies.
  Warn when saving away from a scenario folder could lose its overrides.
  Offer native save for self-contained recovery. Leave classic formats,
  wire behavior and scenario export rules intact.
- Follow the [cleanroom boundary](../architecture.md#1-cleanroom-and-compatibility-boundary).
  Read only selected, bounded data. Keep original executables and code out
  of the application and build. Use authored fixtures in CI. Keep private
  inputs, captures and saves containing them local. Exclude installed art,
  sound and prose from release packages and automatic scenario exports.

### M5c-05 — Combined scenario acceptance

Run the first M5b scenario again with a scenario WAV, a custom Civilopedia
topic and a second family available only in the installation. Try all eight
Classic/OpenCiv2 combinations for the three base choices, plus game defaults.
For each combination check both a scenario override and an unmodified
item that exposes each permitted base choice. Verify the bases separately
with bundled rules and no scenario overrides. Include a
missing base, mixed-case filenames, malformed overrides and two scenarios
with identical filenames but different content. Exercise A → cancel B → B
→ A → ordinary game. Verify the briefing, unit, city, event and article in
normal play. Save during a supported unanswered decision, restart with the
source folders unavailable and preferences changed, resume once and complete
a private handoff. Verify supported replay and legacy saves without fresh
reads, duplicate sounds or disclosure to the next seat.

**M5c acceptance** requires M5c-01 through M5c-05 on Linux single-player
and hotseat. Compare identical commands and seeds across presentation choices.
Require unchanged gameplay, random streams, pending decisions and timer
behavior. Record the build, input hashes, screens, playback results and
actual fallbacks. Publish reproducible launch and hands-on steps. Keep
automated fixture results separate from device listening, personal installation
review and independent original-game observations. Mark any unperformed
check open and give exact steps to finish it.
