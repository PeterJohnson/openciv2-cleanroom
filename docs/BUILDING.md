# Building and testing

Run commands from the repository root. `global.json` pins **.NET SDK 11.0.101**
and Microsoft Testing Platform; projects pin runtime **11.0.0**. Install that
SDK on Windows, macOS or Linux; SDK roll-forward is disabled. Python **3.12+**
runs independent validators, CLI drivers and packaging. Use `python` instead of
`python3` on Windows. Commands below work in a terminal with the SDK on `PATH`.

The root `OpenCiv2.slnx` builds the core and CLI without a display, native compiler,
assets or optional UI/runtime packages. Optional solutions are in `solutions/`.
Package versions and hashes are locked; restore explicitly before `--no-restore`.

## Core and command-line tools

```sh
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test --project tests/OpenCiv2.Base.Tests -c Release --no-build --no-restore
dotnet run --project src/OpenCiv2.Cli -c Release --no-build -- --help
dotnet run --project src/OpenCiv2.Cli -c Release --no-build -- inspect path/to/game.sav --json
```

The suite combines portable groups, native I/O checks and API-boundary checks.
See the [validation records](validation/README.md) for dated test counts.
Test counts describe the current bounded implementation,
not whole-game compatibility. The CLI supports stored inspection, validation,
diff, content resolution/validation and classic rule/name/preference conversion.
An explicit loaded view is available for Alder Valley saves. It stages the
classic file under the authored rules and returns the local player's observation.

```sh
dotnet run --project src/OpenCiv2.Cli -c Release --no-build -- \
  inspect /path/to/alder-valley.sav --view loaded --rules alder-valley --json
```

The SQLite-enabled CLI takes the same options with
`export FILE --sqlite NEW_DATABASE`. The live application console issues
gameplay commands through the player's session.

Apphosts are `src/OpenCiv2.Cli/bin/Release/net11.0/oc2` (`oc2.exe` on Windows).
Framework-dependent apphosts require the runtime discoverable; set `DOTNET_ROOT`
when using an SDK outside the normal installation location. You can always invoke
`dotnet src/OpenCiv2.Cli/bin/Release/net11.0/oc2.dll`. See
[packaging](packaging.md) for tested self-contained archives.

## Avalonia desktop

### Play from source

Run `python3 play.py` at the checkout root. The launcher uses the pinned SDK,
Python's standard library, and a native C compiler. Linux additionally needs
GNU Make and binutils for the [video provider](content/video-profile.md).
Windows builds need a Visual Studio Developer Command Prompt with `cl` on
PATH. Use the macOS command line tools for `cc` on macOS. Desktop play
and the Vorbis/video provider are qualified on Linux.

First use needs an internet connection. The launcher restores the locked
desktop project, builds or verifies native audio and the Linux video tools,
and stages HD graphics, fonts and the [free media](content/free-media.md).
It builds Release and opens the game. Leave several minutes for the first
build. The two graphics archives total about 229 MiB. The launcher checks
the archive hashes in `dependencies.json` and verifies the selected files
and license notices against the runtime inventories. Only the reviewed
graphics and font files are extracted. The checkout keeps its local files
under ignored `build/`, `bin/` and `obj/` directories.

| Command | When to use it |
| --- | --- |
| `python3 play.py` | First launch, update after pulling changes, or repair staged assets |
| `python3 play.py --setup-only` | Prepare a desktop build without opening a window |
| `python3 play.py --no-build` | Start an existing build offline |
| `python3 play.py --no-build -- --map-renderer gpu` | Pass desktop flags after `--` |
| `dotnet run --project src/OpenCiv2.Desktop -c Release` | Build and launch after setup |

On a normal desktop launch, explicit `--assets` and `--fonts` take priority.
Next comes a valid saved graphics selection. For `dotnet run`, the project
supplies `build/desktop/content/assets` and `build/desktop/content/fonts`
as a fallback. This also works with `--no-build`. The fallback leaves
profile settings unchanged. It does not travel with a published desktop or
a direct DLL launch.

**If the map shows outlines**, rerun `python3 play.py` and check for
**Full graphics** on the title screen. To use existing packages, choose
**Settings → Preview graphics**, supply the folder with `package.json` and
`data/atlas-hd.pack` plus the DejaVu 2.37 folder with `LICENSE` and `ttf/`,
then **Verify and save** and restart. For a single launch you can use
`--assets /path/to/runtime-package --fonts /path/to/dejavu-fonts-ttf-2.37`.
Native compilation logs are in `build/audio/build.log` and `build/video/build.log`.
The launcher caches verified archives, so rerunning after a failed setup
can reuse them. Ordinary builds leave downloads to the launcher.

### Game content

Open **Settings → Game content**. Choose artwork, sound effects, music,
Civilopedia and other game content independently. To enable Classic, choose
the original game folder containing `RULES.TXT`. Select **Verify**, then
**Use for this game** or **Save defaults**. Keep **Other game content**
on **Modern** for bundled rules. **Play a Scenario** and hotseat look beside
the selected classic file. Use **Check content** before launch and **Graphic
Options** (Ctrl+P) during play. Click the active unit portrait to read about it.

For example, add `--sounds /games/classic --civilopedia modern` to use the
installation's SOUND folder and bundled articles. See [content selection](content/desktop-options.md#settings-and-launch)
and the [art guide](content/desktop-art.md). Use a **manual native save** to
keep captured content offline. Classic saves can still depend on custom files,
and engine-only autosaves keep their external dependencies. Treat native saves and recordings
as private when they include your installation files.

The bundled game opens directly on the illustrated title. With explicit
graphics and font paths and `--installation-art ROOT`, the Linux launcher
also looks for an optional `VIDEO/OPENING.AVI` in that folder. Click or press
a key to skip. Use **Continue to title** if the selected clip cannot play.
This uses the desktop AVI decoder and the saved Sound setting. Starting a
game or replay directly bypasses the opening.

**Edit world… → Human control and map view** offers **Set human**, **Reveal map**
and **Toggle reveal**. Choose a civilization or **No human**, then Apply; human
selection has no implicit default. Reveal offers all civilizations, **Reveal all**
and **Normal view**. Cancel draft, closing or changing sections discards pending
choices; stale drafts require Reload. Control changes retain the current turn
work and cursor. Outgoing player scripts stop; use Start explicitly to run for
the new civilization. Scenario scripts retain their independent authority.
Revealed terrain and entities appear on the map while ordinary commands and
scripts keep their knowledge limits. Native saves retain control and reveal state.

During automatic play, choose **Pause to change control…** to finish the accepted
operation and pause between rounds. Open questions still need an answer; **Cancel
pause** withdraws the pause request. At a completed round, only human control,
map view and the editing-mode toggle are available. Choose a human civilization
and close the editor to resume. Native saving becomes available at the next human
input phase. While the editor is open, automatic rounds and scripts wait.

**Edit world… → Destroy units or civilization** removes the entire stack at the
editor cursor or a selected alive civilization. Review the named target, then
choose **Confirm destruction**. Cancel, Reload, closing the editor or switching
sections discards an unsubmitted confirmation. A stale target requires Reload.
Accepted destruction follows the normal private questions and restart rules;
closing the editor preserves that work. Pending destruction survives native
save/load. Civilization destruction removes its cities and human control before
the normal elimination check, so recreation can still occur.

**Edit world… → Create units** creates at the editor cursor using the selected
owner and unit type. **Veteran**, **Show obsolete units** and **Ignore technology
prerequisites** control the creation choices. Owner, type and checkbox preferences
survive closing the editor within the game view; changing the local human resets
the retained owner. Cancel draft changes no game state. Accepted creation uses
the normal private contact dialogs, and Veteran applies after those finish.
Pending creation survives native saving and desktop attachment. Browser delivery
remains deferred.

**Edit world… → Terrain and features** edits non-city tiles at the editor cursor.
Choose an irrigation-chain terrain and apply features, commit that terrain choice
alone, or select a full terrain replacement. Cancel discards the draft and keeps
previously applied changes. **Repeat last features** applies the last accepted
checkbox set with the next tile's final irrigation-chain terrain; this preference
survives closing the editor within the same game view. Ocean tiles offer full
terrain replacement. Replaced terrain preserves features and does not recalculate
regions beyond S03's neighboring landmass choice.

**Edit world… → Enable scenario mode…** prepares S03 scenario editing. The first
confirmation marks the game as cheated; cancelling the subsequent folder draft
retains that accepted change. Folder names use the displayed eight-character
ASCII profile and are uppercased. The `SCENARIO` parent must already exist beneath
the game home. An accepted name publishes its directory, attempts the new folder,
`SOUND` subdirectory and initial `.SCN`, then enables scenario mode even if output
fails; the panel reports that failure. Outside the home directory, mode changes
do not create folders or write a new file. Disabling scenario mode preserves
editing mode, parameters and files.

In a single-player game, **Edit world… → Civilizations and turn** shows the
selected civilization's government and human/AI status. **Force government…**
opens all seven government choices for human civilizations, followed by the
normal rate dialog when applicable. Cancelling the chooser leaves government unchanged;
cancelling rates retains the chosen government. AI civilizations retain their
government. Native saves can resume either dialog, including held rate choices. Ordinary
single-player rate editing also survives native save/load at every submenu,
including a choice already accepted before saving.

The optional App solution includes `OpenCiv2.MapRendering`, the shared Skia
renderer library. App supplies the Avalonia controls and host integration;
MapProbe references both for raster and application-boundary checks. The root
headless solution remains independent of graphics packages.

```sh
dotnet restore solutions/OpenCiv2.App.slnx --locked-mode
python tools/dotnet/build_audio.py
python tools/dotnet/build_video.py # Linux only
python tools/stage_media.py # offline: --source /path/to/openciv2-assets
dotnet build solutions/OpenCiv2.App.slnx -c Release --no-restore
dotnet publish src/OpenCiv2.Desktop -c Release --no-restore
```

Launch the desktop without game arguments to open graphical local-game setup:

```sh
dotnet run --project src/OpenCiv2.Desktop -c Release --no-build
```

On the illustrated title screen, use the arrow keys and Enter or click a row.
**Start a New Game** goes straight to world size with bundled English content.
**Customize World** adds five illustrated world questions. **Settings** holds the
seed, game content preferences, gameplay rules and graphics package chooser.
Select the atlas and DejaVu folders together, verify them and restart. The desktop
stores their paths in `settings/graphics.oc2data` under its storage directory.
Missing or moved packages leave the title accessible with preview graphics.
Use **Tools** for the scenario package editor or the combined **Advanced launch**
form. Explicit graphics arguments override the saved pair for this launch.

In an owned city, the labor map fits the full work area to its panel.
Resources, cities and individual improvements follow the world map zoom
between native size and the size of the labor tiles. Food, production and
trade markers scale with the space available on each worked tile.
Unit sprites stay off this map so the assignment markers remain visible.
See **Units & trade** for present and supported units.
Click a worked tile to free a citizen, then click an available tile to put
that citizen back to work. Click the center to let the game assign workers.
Clicking an idle tile without a spare citizen also asks for automatic
placement. Select a specialist to change roles. A crowded strip groups faces by mood and shows
each specialist separately (E for entertainer, T for tax collector and S for
scientist). Tax collectors and scientists need a city of size five. On a focused work tile, use the arrow keys or Home, End,
Page Up and Page Down to move and Space to assign. **City View** opens a
separate illustration. Use Left and Right to pan and Escape to return.
The lower detail tabs switch between units and trade, Happiness, the
support map, automation and city information. With **Enter closes city**
enabled, W focuses the center tile and S focuses the first specialist.
H shows Happiness, M shows the support map, I restores units
and trade, and V opens City View. Escape closes the city independently.

When **Tutorial** is enabled, the first move and later turn tips offer
**Open in Civilopedia…**. Escape returns from the article to the tip.
Choose **Continue** or press Escape again to resume.

Worker and unit tips appear over the lower map. Read **Civilopedia…** or
dismiss the tip with Escape. Cancel a targeting gesture first. When several
tips apply, dismiss one to read the next. In a city review, **Show me** on
a disorder warning opens Happiness. **Skip** or Escape leaves the city open.

Open a category in **Civilopedia** and press Ctrl+F to search. Select a
topic, then follow the links in its article. **Back** and **Forward** restore
your place, including the topic filter and article scroll position. Escape
returns to play or to the choice that opened Help.

In a city, **Change…** (C) opens the production list. **Help** beside
a candidate opens its Civilopedia page or current rules. Escape returns to
that candidate. Expand **Unavailable here** to see why other products are
blocked. Check the retained shields before confirming a category change.

Open **Log & tools** to review recent city news. **Review build** or **Zoom**
opens the city if the current player can still visit it. Close the city to
return to the log. Figures marked **At report** record the event, while the
city overview shows the current totals. When you request a production visit
during turn processing, answer pending questions first. **Proceed** returns
to play once the visit is over.

For a new pollution report, **Locate** centers the affected tile and
**Zoom** opens the city. Links depend on your current access. Older
saved messages without location data remain readable.

When a capital falls, a relocation offer shows the destination, price
and treasury before the capture. **Decline** has initial focus. After
the turn, check **Log & tools** for the result. Scroll the messages to
find **Zoom** beside a city you still control.

When you complete a wonder, **Skip** stops the movie and leaves the
illustration on screen. If the movie is unavailable, the illustration
appears directly. **Continue** dismisses the announcement and opens
the wonder reference when help is enabled.

**Advice** shows the available military and domestic recommendations in
the Automation tab. Selecting an automation mode sets the build immediately.
Choose a product manually to take control again. **Buy…** fills the shield
box for completion during city processing. **Sell…** removes the selected
building. In ordinary play the Palace is protected and each city can sell
only one improvement per turn.

In **Units & trade**, select a unit under **Present** to change its orders
or home city. **Open home** takes you to its current supporting city.
Select an away unit under **Support** and choose **Go home** to set its
route. **Locate** centers the map. **Activate** keeps the city open and
**Activate + close** returns to the map. Escape cancels the action menu.

Use **Game → Save game** (Ctrl+S or uppercase S on the map) to choose a
destination and an available format. A name without a folder goes in the
current storage directory. Browse folder changes the destination. Check the
filename before replacing an existing save. Escape dismisses confirmation
first, then cancels the picker. **More → Game → Quick save** writes the
fixed destination for the current mode. A chosen path never changes the
quick-save or rotating autosave destinations.

During a decision, use **Ctrl+S** if Save game is available. Finish editing
text first. Saving leaves the question unanswered. In timed hotseat the
clock pauses while the chooser is open, including during confirmation or
a failed write. Correct the destination or cancel to return to the same
seat. A native save resumes the remaining countdown after authentication.

In single-player, **Game → Load game** (Ctrl+L) opens the file picker
directly. After a failed load, correct the path or return to the current
game. Use **New / load game** for other startup choices.

At the map, **Game → Quit game** (Ctrl+Q) or closing the window asks the
current player to leave. Press Enter to keep playing. **Retire** (Ctrl+R)
shows the final reports before departure. In hotseat the remaining players
continue. The last player's departure returns to the title in the ordinary
launcher. **Exit hotseat** (Ctrl+H) asks to close the application for everyone.
During a private handoff or pending decision, closing the window also asks to
exit the application. Cancel and save first to keep unsaved changes.

Use **Ctrl+Shift+Q** to exit OpenCiv2 directly with confirmation. This
leaves the current player command untouched. When recording, finish
any required decision first, save and use this shortcut at settled input.
The recorder continues to enforce its normal checks for pending commands.

Select **Hotseat** for a new world shared by multiple local players. The wizard
selects multiplayer options, a turn timer, the human roster and each civilization.
Players use concealed handoff screens and the same gameplay controls as ordinary
single-player games. **Center on selected unit** locates a unit explicitly; N04's
cityless introduction retains the previous cursor rather than choosing a unit.
For generated/customized worlds and classic maps in the classic profile,
**Quick save** writes `Generated.HOT`. **Change password** sets, replaces or clears the current
player's password while pausing the turn timer. Select **Hotseat**, choose a saved
game and click **Load game** to resume classic HOT play. Load-time private messages
require the recipient's password; cancellation or failure preserves the current
game. Loaded games quick-save to `Loaded.HOT`. For a new classic scenario, select
**Hotseat** and **Start scenario**. Private load messages precede the briefing,
difficulty, scenario options, timer, player count and existing-civilization choices.
Each player selects a leader name and gender; claimed civilizations are unavailable
to later players. Successful starts quick-save to `Scenario.HOT` and resume through
**Load game**.

Use **Map view** to zoom, center, or toggle the grid and bare terrain.
**View pieces** lets you inspect the map without following the active unit.
**Move pieces** focuses the active unit or selects the next available unit.
**Arrange windows** returns to the primary map.
**Activate** selects the unit and **Skip turn** spends its remaining movement.
Classic menus expose the same actions through View and Orders.
Open **Kingdom → Find city** with **Shift+C**. Type part of a name or
coordinates, then press **Enter** to center or **Ctrl+Enter** to open your
city. After scoring you can inspect foreign cities here, without taking
control. **Escape** cancels without moving the map. Use **Game → Pick Music** to browse tracks without changing playback.
**Play** or **Enter** requests the selection. **Stop** silences the playlist
until you resume it. **Done** or **Escape** leaves playback as chosen.
The game’s Music option still takes precedence. Unavailable scenario tracks
are identified in the list. The separate Media library remains available
when installed.

With the map focused, press **F1** for City Status, **Ctrl+G** to toggle the
grid, or **V** to switch between viewing and moving. In **Move pieces**,
lowercase **r** orders an eligible active settler to build a road or railroad.
Uppercase **R** requests Revolution. In classic menus, **Alt** plus an
underlined letter opens a menu. Press an underlined item letter inside that
menu. The text after `|` is a shortcut hint. Changing a label does not rebind
the [P05 shortcuts](algorithms/P05-input-and-command-dispatch.md).

In **Command console**, use **Complete** with a command prefix, argument or
owned unit/city reference. **Previous** and **Next** browse up to 32 parsed
commands and return to the unfinished draft. History stays in the current
controller's memory and clears on player changes or reload.

Native saves and rotating native autosaves use separate `Single-` and `Hotseat-`
prefixes in the same storage directory. Single-player native quick saves use
`Single-Generated.oc2save`, `Single-Scenario.oc2save` or `Single-Loaded.oc2save`.
Open older unprefixed files with **Load game** in the original mode. Quick save
writes the corresponding prefixed file and leaves the legacy input in place.

In hotseat, **Save native game** additionally writes `Hotseat-Generated.oc2save`,
`Hotseat-Loaded.oc2save` or `Hotseat-Scenario.oc2save` at settled human input. **Hotseat → Load game**
restores these files without the original content directories, behind the saved
player's password. Native loading retains exact world/RNG, private inputs and
countdown instead of running classic load/setup events. Shared tax/science/luxury
holds also survive native reload and later player handoffs, including holds chosen
before cancelling a rate dialog. Native hotseat saves also retain an open rate
dialog, including its current submenu, draft and already accepted reply; the saved
player must authenticate before it resumes. In a native-loaded game,
**Quick save** writes `Hotseat-Loaded.oc2save`. Generated, loaded and Classic scenario
hotseat games also accept an explicit **Rules bundle**; custom games use full native files for
manual saves. Their rotating autosaves are rule-bound `.oc2save` files that still
need the classic content folder and a fresh seed when loading. The captured rule
sources supply the behavior selection even if its original directory is gone.
Classic scenarios accept these selected rules and use `Hotseat-Scenario.oc2save` for
manual saves.
The automation launcher also preserves explicit per-player step tasks in native
files. **Hotseat → Start package** accepts declared native scenarios, including
localized briefings, native events and selected custom rules. Their manual saves
retain the package and remaining Classic resources; their OC2SCN02 autosaves
need Classic content and a new seed. Standalone package starts can use the
[package editor](content/content-archive-format.md) to set initial variables and global rule values.
Use the automation launcher to approve declared step tasks. Without script
support, select explicit recovery to start without them. A native save resumes
the saved owner. Exporting a standalone single-player world from **Edit world →
Scenario parameters** creates a new scenario. Eligible standalone owners can
also export after loading a manual native save or rotating scenario autosave.
The package includes accepted rules, event definitions, current variable values
as defaults and supported graphics and sounds. Events start fresh. Scripts need
new consent. The control is hidden for owners without package export.

In **Game options**, **Mouse go-to** enables directional clicks at the edges
of the active unit in **Move pieces** mode. Click the center for selection.
Drag to pan and use the wheel to zoom. Right-click a tile to inspect it
in View mode. For a Goto order, hold the left button or Shift-click with
an active unit, release, then click the destination. Escape cancels targeting.
Use **Graphics options** (Ctrl+P) to follow your own units, foreign units
or both for this session. Following moves the camera when needed. The
enemy animation and pause controls in Game options are separate.
For [renderer selection](application.md#desktop-map-renderer-selection)
use `--map-renderer cpu` (default with a fresh profile) or
`--map-renderer gpu` (experimental) at launch.

**Enter closes city** applies to unmodified Enter in city management. Finish
text editing or respond to an active prompt first.

To add a player during a game, select **Allow joining** in setup. On a human
turn choose **Join game…**, select a computer civilization, then complete the
leader and password prompts. Return the computer to the previous player for
authentication. Cancelling after naming keeps the accepted name. **Game profile**
shows the roster. Where **Change timer…** is available, use a preset, 10–3600
seconds or unlimited. Cancel resumes the previous clock. Changing options,
participants, passwords or timer settings can invalidate an active recording.
Save a new native game before continuing a replay workflow.

Password-free HOT files passed a two-seat [original exchange](m5-desktop.md#original-hotseat-interchange). [Protected HOT interchange](m5-acceptance.md#protected-interchange-handoff)
is deferred because the original rejected its own protected saves in the test
environment. Use native saves to resume password-protected desktop games.

To use installed classic data, choose a folder and seed in **Settings**. The wizard runs F05's actual size,
world-parameter and player choices, including custom sizes, advanced rules,
accelerated starts, custom names/titles and selected opponents. Back follows the
setup contract; **Cancel setup** discards the candidate. **New game…** in a running
generated game pauses it during setup, with **Return to game** available after
cancellation. A successful candidate replaces the previous game. The same screen's
**Load game** action accepts a classic save. Leave the data folder empty for
the Modern base or choose the matching folder for a modified game. Files
beside the save take priority by default. Use **Game content** to override
that choice per category. See [loading classic saves](content/desktop-options.md#loading-classic-saves).
For a direct single-player load, use the first command for Modern defaults or the second for modified data.

```sh
python3 play.py -- --game loaded --load-save /path/to/game.SAV
python3 play.py -- --game loaded --load-save /path/to/game.SAV --classic-content /path/to/modified-data
```

Loading uses the entered seed for a fresh reproducible RNG stream. Classic saves do not
contain this engine's RNG metadata. Scenario-loaded decisions and unit cleanup
finish before replacement. **Cancel loading** discards a pending candidate.
Quick saves from this path go to `Loaded.SAV` in the selected storage directory.
For a classic `.MP` file, choose **Start on a Premade World**. F05 asks whether to retain
its special-resource pattern and any stored tribe starting locations, then runs
player setup and the retained-terrain W02 path. Keeping the pattern avoids a clock
read; replacing it uses the native millisecond clock under F05's seed rule.
The map's topology supplies the advanced-rule default, which remains editable.
For a classic `.SCN` or `.SAV`, choose **Play a Scenario**, then **Start scenario**. Loading finishes
scenario events before showing the associated authored briefing (or the installed
generic briefing), civilization, difficulty, gender and leader-name choices.
Back follows S01's retry boundaries; cancellation preserves the previous game.
The selected civilization becomes the human player. Quick saves use `Scenario.SAV`
and resume through **Load game**. Custom classic scenario rule bundles, classic `.SCN` setup recording and
portrait/style previews remain separate work. Native package continuation and
recording use the explicit native workflows described below.

Single-player games expose **Edit world…** for the selected map tile and civilizations.
Enable editing explicitly; first use marks the game as cheated, and present
civilization passwords block mode changes. Choose a unit/city and operation,
then **Apply**. **Cancel draft** and **Close editor** discard unaccepted values.
The panel supports S03 unit/city edits, including home/cargo choices and copied
improvements. Select **Civilizations and turn** for treasury, treaties, contact,
attitude, reputation, audience counts, research progress/clearing, knowledge copying,
gender, names or world turn. The date edit accepts a turn number and recalculates its
calendar value. Intervening published changes invalidate civilization drafts;
reload before applying them. **Edit names…** explicitly materializes inherited
names and resets tribe titles; cancelling the subsequent text draft retains that
preparation. **Apply names** accepts leader, plural and adjective text, up to
23 Unicode characters each. Native saves retain accepted edits, and full-session
replay audits both world and mutable process rules. Select **Technologies** to give
or remove an enabled advance, or give/remove all technologies. The chooser marks
known advances and missing prerequisites; the bulk action uses the displayed
Future Tech count. Grants run normal technology effects and may open private game
decisions. Admitted edits continue after closing the editor, and native saves can
resume them. Research choice and completion use the same scope and private game
dialogs. Select **Scenario parameters** to edit the name, research multiplier,
calendar, maximum turns, objective civilization, victory thresholds and special
rules. The same scope assigns unowned tiles, clears empty-tile owners, reveals
the map or covers it. **Apply** publishes one edit; **Cancel draft** discards
unsubmitted values. Opening or reloading this scope explicitly refreshes the
calendar year. Native saves retain applied changes; replay audits their outcomes.
**Save as scenario…** opens a desktop file picker and writes a classic `.SCN`
after acceptance. Cancelling leaves the world unchanged; game and script pumping
pause while selecting the path. Export applies F06's knowledge/flag/name
preparation, including when the output later fails. Saved event progress is
omitted; distribute scenario rules, event definitions and assets separately.
Scenario-mode/folder creation and other world/scenario/rule/asset editor operations
remain unfinished.

Launch the Alder Valley playable profile with the desktop host. The pinned
graphics and font arguments are optional and use the same renderer as Riverbend.

```sh
dotnet run --project src/OpenCiv2.Desktop -c Release --no-build -- --game alder-valley
```

For ordinary generated or loaded games, select a gameplay JSON manifest in the
optional gameplay field under **Settings**, or pass `--gameplay PATH` with
`--game generated` or `--game loaded`. The selected manifest must explicitly
declare every behavior source; adjacent scripts are never discovered. Blank
selection uses the built-in classic bundle. The game displays the custom bundle
ID when custom mode is selected.

Custom games save as `.oc2save`, retaining their exact rule sources and installed
identity. Load that file through the same screen or `--load-save PATH`; no external
bundle is needed. An explicitly selected conflicting bundle rejects the candidate.
Classic `.SAV` imports remain supported. Manual custom-game saves now retain exact
world/RNG, desktop inputs and captured gameplay text/media; they need neither the
content folder nor fresh seeds. Classic games additionally offer **Save native
game**. Native-loaded games save natively. Existing rule-bound rotating autosaves
still need content and a fresh seed. Custom classic scenarios/events remain
outside this ordinary profile.

Pure Lua rule bundles require the optional `OpenCiv2.Desktop.Automation` launcher.
Use `--human [desktop options]` for manual play without a player script, or the
existing `--script` mode for player automation. Both modes pass the same explicit
pure-hook provider through generated setup, loaded games and subsequent replacements.
The ordinary desktop stays Lua-free and rejects hook bundles without a provider.
For the qualified numeric profile and its workload limits, see [the M4a work record](m4a-desktop.md).

Create the hook fixture with `rule_inputs.py NEW_DIRECTORY --terrain --hooks`.
Use `run_generated_desktop.py --terrain-work --rounds 4` for the Lua requirement
menus/commands and queued work, or its authored loaded modifier fixture for the
numeric upkeep display. The optional launcher supports either `--lua-human` or
`--record-replay` on these drivers. `run_setup_desktop.py --record-replay
--record-replacements` also captures accepted replacement owners while preserving
failed/cancelled attempts. Captured replay retains declared Lua sources and
requires the matching provider identity, even after the original files are removed.

`run_hook_failure_desktop.py` exercises safe query/command failures (`--mode query`)
and a confirmed Library sale whose later calculation fails (`--mode city`). Run
under `run_xvfb.py`, passing selected text data with `--content`, an authored
ordinary save with `--save`, the Release FoundationProbe with `--probe`, and the
optional desktop launcher after `--adapter dotnet`. Each isolated run records a
source-bound receipt and screenshot at `--output` and checks that the failed
calculation is not automatically retried.
Add `--fault growth` to exercise a deterministic table-index resource failure
through the same query or confirmed-sale path.

For the custom terrain-work desktop pilot, create a fresh fixture with
`python3 tools/dotnet/rule_inputs.py NEW_DIRECTORY --terrain`, then pass
`--gameplay NEW_DIRECTORY/gameplay.json --terrain-work --rounds 4` to
`run_generated_desktop.py`. The runner exercises configured rejection text,
the graphical work menu and queued fortress completion. Add `--record-replay`
with the optional desktop launcher to check captured rule sources and exact
custom continuation bytes. For the building-rejection pilot, create the fixture
with `--buildings` instead of `--terrain`, and pass `--building-rejections --rounds 2`
to the same runner. This verifies the configured Barracks denial in both the
command result and the city Production tab, followed by actual turns and replay.
For modifiers, create the bundle with `--modifiers`, and author an ordinary save
from a generated city save using `OpenCiv2.FoundationProbe.dll --desktop-modifiers
INPUT.SAV NEW.SAV`. Run with `--resume NEW.SAV --gameplay MANIFEST
--modifier-upkeep --rounds 2`; the city report must show the custom Barracks cost,
and the same recording option verifies the continuation/replay.

Launch a general generated game using an installed classic game's text data:

```sh
dotnet run --project src/OpenCiv2.Desktop -c Release --no-build -- \
  --game generated --classic-content /path/to/Civ2 --seed 99 \
  --world-size 0 --difficulty 2 --opponents 2 --barbarians 0 --tribe 0 \
  --topology cylindrical --storage-directory /path/to/saves
```

The installation supplies rules, labels, city names/preferences and game messages;
its executable is never loaded. Size 0/1/2 selects small/normal/large, difficulty
uses 0–5, opponents 2–6, barbarians 0–3 and tribe 0–20 in the selected rules.
Topology can be `flat` or `cylindrical`; `--leader NAME` overrides the ruler name.
Omit `--seed` to select a seed from the startup clock. Map graphics/font options
remain available. These options bypass the graphical wizard for a reproducible preset launch.

The general view provides owned-unit/city selection, movement and common orders,
retained decisions, city information/production, civilization reports and a
descriptor-driven command console. In the classic profile **Quick save** writes `Generated.SAV` in the
selected storage directory. Ordinary saves can be loaded through **New / load
game…**. Loaded games quick-save to `Loaded.SAV`. Owned-city management is connected;
the [desktop audit](m5-acceptance.md) covers graphical advisors and private reports. The optional automation
launcher also accepts generated and loaded full sessions, as described below.

Reproduce the native generated-game checks with Xvfb, XTest and ImageMagick:

```sh
python3 tools/dotnet/run_xvfb.py python3 tools/dotnet/run_generated_desktop.py \
  --content /path/to/Civ2 --topology cylindrical \
  --output build/test-results/generated-desktop.json \
  --adapter dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
```

Repeat with `--topology flat` for the other topology. The driver uses native input
and private read-only observations, writes screenshots/a classic save beside its
receipt, and records selected content and compiled/artifact identities. It does
not run the original game or establish independent original-game equivalence.

The graphical setup driver starts the default desktop, enters the selected content
folder, exercises custom-size retries and retained edits, then compares saves
across cancellation and a fresh replacement in one process:

```sh
python3 tools/dotnet/run_xvfb.py python3 tools/dotnet/run_setup_desktop.py \
  --content /path/to/Civ2 --output build/test-results/setup-desktop.json \
  --adapter dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
```

Use `--acceleration 1` or `--acceleration 2` before `--adapter` to exercise the
accelerated starts. Run graphical drivers only on an isolated display.

Selecting an owned unit clears its orders and focuses an eligible unit. If the
requested unit has exhausted its movement, focus advances to another eligible
unit, or leaves no active unit when all are unavailable.

The **Orders** menu offers **Wait unit**, **Sleep unit**, and **Set home city**.
Wait selects another eligible unit without spending movement. Sleep preserves
remaining movement; selecting the sleeping unit wakes it. Home is available at
the owned city and changes its support affiliation. The same actions are
`unit.wait`, `unit.sleep`, and `unit.home` in the console, each taking a unit
identity. Sleeping units survive save/reload. Off-city return-home/Goto execution
is not yet admitted by the authored profile.

**Orders → Disband unit** asks for confirmation. At a city, disbanding credits
that unit's shield value before removing it. Disbanding the last pioneer before
founding a city eliminates the civilization and shows the defeat reports. The
console command is `unit.disband unit=slot:token`.

When High Council is enabled in a loaded game's options, turns 51, 101, 151,
and subsequent fifty-turn intervals offer a council invitation before unit
activation. **Consult council** shows a stock summary of military, research,
treasury, foreign affairs and cities; **Continue turn** declines it. Tutorial
game options enable the specified early-turn and expansion reminders.

Use **Tax rates** in the local sidebar or Orders menu to preview balanced rate
choices, hold one rate, and apply or cancel the draft. The same decision is
available as `civilization.rates.edit` in the console. Holds persist across
editor openings and reloads in the current game session.

**Revolution** in the sidebar or Orders menu asks before entering Anarchy.
In Alder Valley, the next turn divisible by four offers a new government and
then the rate editor before play resumes. Anarchy games can be saved and
reloaded. The console command is `civilization.revolution`.

**Commodity search** in the Advisors menu lists known supply and demand when
Trade is known. The console command is `trade.commodities`; without Trade it
returns immediately. Selecting a city in the report returns to the commodity
list without opening the city. The authored profile supplies names for imported
Trade knowledge and commodities; its three researchable advances are unchanged.

In the local game's console, `civilization.rates tax=6 science=4` sets rates
in tenths. Tax, science and the remaining luxury rate must each respect the
current government cap. Early-game changes write preferred rates to `CIV2.DAT`
in the configured storage directory; the sidebar and classic game saves retain
the accepted rates even if preference output fails.

To see Riverbend with its river, road, rail and resource sprites, verify the
pinned archives against `dependencies.json`, extract them, and pass the package
root containing `package.json` and the font root containing `LICENSE` and `ttf/`.

```sh
dotnet run --project src/OpenCiv2.Desktop -c Release --no-build -- \
  --game riverbend --assets /path/to/runtime-package --fonts /path/to/dejavu-fonts-ttf-2.37
```

If startup reports **Asset package identity does not match the pinned release**,
compare the version in that directory's `package.json` with `assets.version` in
`dependencies.json`. Download the pinned `assets.url`, verify the archive against
`assets.sha256`, and extract it into a fresh directory. Point `--assets` to that
directory. The current pin is **2026.11.08.1**; an existing **2026.11.07.1** package
must be replaced because its atlas bytes also differ. Editing the manifest's
version does not update the assets and will fail the file hash checks.

The host validates the input pins before drawing. With stock graphics loaded,
Riverbend shows a blue river crossing a brown road and small resource sprites,
including pale Grassland shields. The header reads **Authored map / Riverbend**.
A `--game riverbend` launch without content opens **Riverbend / Limited graphics preview**, which
uses a fallback terrain palette. The
[bounded application](application.md) exposes one authored stack-order command.

Use `--showcase MV04`, `--showcase MV05`, or `--showcase MV07` instead of
`--game riverbend` to open the
authored river, resource, or road/rail board in the same desktop renderer. The
showcase selector also offers the other MV boards and the large `Mixed` world.

`--map-art ROOT` selects a native theme directory with `map-art.json`. Its
`openciv2-map-art/1` manifest lists exact catalog keys in an `images` object.
Each entry has a relative PNG `path`, `sha256`, and optional two-integer `marker`
and `flag` anchors. Use `--classic-art ROOT` to select only pictures
from the original game folder, or `--installation-art ROOT` for the existing opening movie
lookup as well. `--scenario-art ROOT` overrides automatic scenario art lookup
for this launch. Supply `--fonts ROOT` alone for pinned fonts without an
atlas. `--assets ROOT` still requires `--fonts ROOT`.

With art overrides loaded, **Use supplied art** in Map options or the showcase
switches between the admitted art and stock within the open window. **Reload
map textures** recreates drawing resources for the current selection.

Linux input automation uses an isolated X11 display (install `xvfb` and `libxtst6`):

```sh
python3 tools/dotnet/run_xvfb.py python3 tools/dotnet/run_application.py --report build/test-results/application-native.json --adapter dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
```

To exercise the pinned content, pass `--map-assets ROOT --map-fonts ROOT` before
`--adapter` in the input command above. The input driver also checks the Orders
and View menus and the custom confirmation dialog. The browser application driver
exercises the same routes at both densities. See the
[menus/dialogs record](validation/m2-menus-dialogs.md) for the current scope.
Run the software raster probe with the same
two extracted roots to measure preparation and redraw workloads:

```sh
dotnet run --project tests/OpenCiv2.MapProbe -c Release --no-build -- \
  /path/to/runtime-package /path/to/dejavu-fonts-ttf-2.37 build/test-results/map-raster.json
```

Generate the authored P03 map-sheet cases with Python and Pillow, then run the
Skia matrix. The same fixtures are accepted by the native window driver.

```sh
python3 tools/dotnet/build_map_art_cases.py build/test-results/map-art-cases
dotnet run --project tests/OpenCiv2.MapProbe -c Release --no-build -- \
  /path/to/runtime-package /path/to/dejavu-fonts-ttf-2.37 build/test-results/map-gallery \
  --matrix build/test-results/map-art-cases
```

To compare every pixel decoded by the production PNG reader with Pillow,
generate an atlas receipt and check it against the pinned pack:

```sh
dotnet run --project tests/OpenCiv2.MapProbe -c Release --no-build -- \
  /path/to/runtime-package /path/to/dejavu-fonts-ttf-2.37 build/test-results/atlas-pixels.json \
  --atlas-pixels
python3 tools/check_map_assets.py --pack /path/to/runtime-package/data/atlas-hd.pack \
  --decoded-report build/test-results/atlas-pixels.json
```

Reproduce the Linux window captures and input checks with the authored art
fixtures. To rerun input at 2× backing density, set
`AVALONIA_GLOBAL_SCALE_FACTOR=2`, pass `--screen 3000x2100x24` to Xvfb's
launcher, and add `--interaction-only --expected-density 2` before
`--adapter`. This exercises the Avalonia backing scale on a virtual display.

```sh
LIBGL_ALWAYS_SOFTWARE=1 python3 tools/dotnet/run_xvfb.py \
  python3 tools/dotnet/run_map_showcase_native.py \
  --assets /path/to/runtime-package --fonts /path/to/dejavu-fonts-ttf-2.37 \
  --art-cases build/test-results/map-art-cases --output build/test-results/map-gallery-native \
  --expected-density 1 --adapter dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
```

With RandR's `xrandr` command installed, the mixed-density run opens two maps
in one desktop process on independent 1× and 2× Xvfb monitors. It checks
the actual draw receipts after resize and display migration and compares
overview footprint and selection pixels.

```sh
LIBGL_ALWAYS_SOFTWARE=1 python3 tools/dotnet/run_xvfb.py --mixed-dpi \
  python3 tools/dotnet/run_map_showcase_native.py \
  --assets /path/to/runtime-package --fonts /path/to/dejavu-fonts-ttf-2.37 \
  --art-cases build/test-results/map-art-cases --output build/test-results/map-gallery-mixed-dpi \
  --mixed-dpi-only --expected-density 1 --adapter dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
```

For the scoped offscreen workloads, append `--performance` to the raster probe
command and use a separate output path. Append a workload name such as
`dirty-world` to repeat one series. For shorter software diagnostics, use
`--diagnostic-performance pan` and `--diagnostic-direct-performance pan` with
separate output files to compare retained-viewport rendering and the supported
direct fallback against independent fresh frames. The additional `pan-small` and
`pan-fast` workloads compare 3- and 96-pixel diagonal steps at zoom 1.5625 (one
step above the desktop's initial zoom), including newly exposed terrain and art.
These diagnostics also include a 1920×1080 backing at 2× display scaling.
Use `--diagnostic-performance pan-fast` for a short cache-miss diagnostic; these
offscreen runs do not establish input-to-display latency or performance acceptance.
Run Linux host timing separately to
observe actual pointer and world-update events through the desktop window:

```sh
LIBGL_ALWAYS_SOFTWARE=1 python3 tools/dotnet/run_xvfb.py --screen 5600x3300x24 \
  python3 tools/dotnet/measure_map_native.py \
  --assets /path/to/runtime-package --fonts /path/to/dejavu-fonts-ttf-2.37 \
  --output build/test-results/native-map-timing \
  --adapter dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
```

The Linux timing driver records event-to-draw receipts and the actual viewport
pixel dimensions. The draw receipt includes ground chunk build time, the time
within that build spent selecting and grouping sprites, and texture preparation
time across all layers. It also records demand raster loads, tint preparation
time and retained texture bytes. `--diagnostic` runs one short trial.
For `--mode dirty-world`, the receipt separates construction of the authored
update, production scene binding and map draw by observation revision. It
also reports the sum of those measured stages, the scene index's allocations,
renderer wait and ground invalidation on either side of the UI handoff.
Foreground band timings cover backing setup, command recording, parallel
replay and edge repair.
Add `--diagnostic-warmup 30 --diagnostic-frames 36` to observe the first
high-resolution body transition during pointer zoom. Texture preparation
can overlap the chunk-build measurement. Set `AVALONIA_GLOBAL_SCALE_FACTOR=2` and pass
`--expected-density 2` before `--adapter` for a 2× backing run at the same
physical dimensions. If half the world needs a scale below the minimum zoom,
the receipt records the limit and the actual visible tile count. Xvfb measures
software execution.

On Linux with KWin, Xwayland, `glxinfo`, `xrandr` and DRM graphics counters,
the same driver can exercise hardware acceleration on an isolated virtual
output. `--virtual-gpu` requires accelerated direct GLX and checks graphics
engine activity in the desktop process itself. The counters cover whole
workloads. Physical display presentation and per-frame GPU timing remain
separate checks under the [performance contract](performance/map-rendering.md).

```sh
AVALONIA_GLOBAL_SCALE_FACTOR=2 python3 tools/dotnet/run_xwayland_virtual.py \
  --compositor-log build/test-results/virtual-gpu/compositor.log \
  python3 tools/dotnet/measure_map_native.py --virtual-gpu --expected-density 2 \
  --size 5120x2880 --mode pan \
  --assets /path/to/runtime-package --fonts /path/to/dejavu-fonts-ttf-2.37 \
  --output build/test-results/virtual-gpu \
  --adapter dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
```

Pass `--flat` to measure the flat Mixed board at half-world scale. Use
`--flat-edge` for a separate pan that stages the same board near the camera
limit. The edge trial records its smaller starting tile count and requires
the measured gesture to reach the clamp.

Use `--mode resource-recovery` to repeat the native **Reload textures**
action at the measured camera. Each of three regular trials reloads
ground and textures 20 times while keeping the selected target. This
measures first redraw after resource loss within the running application.

Use `--mode cold-first-frame` to start a new desktop process for each sample.
It opens Mixed directly at full, half-world or overview detail and at the
requested backing size. Use `--cold-detail` to select a specific view. Three
regular trials take 20 first frames each per view and size. The receipt times
content validation separately from the interval through the end of the host's
Skia map draw. It also reports authored observation creation, scene binding
and inner map draw time. The benchmark uses reduced motion to keep the active
marker stable for screenshots. X11 readback happens after the measured interval.
Pass `--native-aot --adapter /path/to/published/OpenCiv2.Desktop` to verify
and measure the Linux Native AOT executable built from the signed lock.

Replay the first frames, pan and zoom cameras, dirty-world revisions and
resource recoveries from the Linux timing receipt against fresh serial renders.
The replay uses the authored Mixed scene, recorded backing dimensions,
dirty-world effect phases and any selected target recorded during recovery.
For cold startup it also compares the native map pixels outside the inset
overview. GPU and physical display presentation require separate measurements.

```sh
dotnet run --project tests/OpenCiv2.MapProbe -c Release --no-build -- \
  /path/to/runtime-package /path/to/dejavu-fonts-ttf-2.37 \
  build/test-results/native-map-replay.json \
  --replay-native-map build/test-results/native-map-timing/native-performance.json
```

Use the [platform checklist](testing/platforms.md) for actual Mac/Windows desktop
acceptance. Compilation or headless CI cannot establish native input, menus,
shutdown, IME, accessibility or mixed-DPI/fullscreen behavior.

### Opt-in Native AOT desktop

The commands above remain managed. To compile the desktop host to native machine
code, use `Oc2DesktopAot=true` on **both restore and publish**:

```sh
dotnet restore src/OpenCiv2.Desktop -p:Oc2DesktopAot=true --locked-mode
dotnet publish src/OpenCiv2.Desktop -c Release -p:Oc2DesktopAot=true --no-restore
```

The build selects the SDK's portable host RID. Checked-in AOT locks cover
`linux-x64`, `osx-arm64` and `win-x64`. Use Microsoft's SDK distribution and signed
NuGet compiler packages: distribution-rebuilt SDK/compiler packages can have
different hashes and dependency graphs even with the same version number.
Build on the target OS with the pinned SDK
and a native toolchain: Clang on Linux, Xcode command-line tools on macOS, or
Visual Studio's Desktop development with C++ workload on Windows. See the
[.NET Native AOT prerequisites](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/).
If Clang has a versioned executable name, append, for example,
`-p:CppCompilerAndLinker=clang-22` to the publish command.
Avalonia's OS libraries are still required. `Oc2DesktopAotRid` can select the RID
for intentional lock maintenance; cross-OS compilation is not supported.

Run `src/OpenCiv2.Desktop/bin/Release/net11.0/<rid>/publish/OpenCiv2.Desktop`
(`OpenCiv2.Desktop.exe` on Windows) directly. Keep the accompanying native graphics
libraries and dependency notices. The publication needs no installed .NET runtime.
`dotnet run` is still a managed development command; use the published executable
to run Native AOT.

On Linux, verify real pointer input, confirmation/cancellation and clean shutdown:

```sh
python3 tools/dotnet/run_xvfb.py python3 tools/dotnet/run_application.py --native-aot --report build/test-results/application-aot.json --adapter src/OpenCiv2.Desktop/bin/Release/net11.0/linux-x64/publish/OpenCiv2.Desktop
```

This also requires Native AOT dependency metadata, disabled dynamic code support,
and a publication without a managed entry assembly or CoreCLR library. CI publishes
AOT on all three listed hosts and runs this interaction check on Linux; macOS and
Windows interactive acceptance remains in the platform checklist. Local executed
evidence is recorded in [validation](validation/README.md).

AOT restore uses `packaging/locks/desktop-aot/<rid>.json` for the desktop host;
referenced libraries retain their ordinary locks. Restore assets are shared, so
run the ordinary application restore before returning to managed builds. Neither
mode changes the other mode's checked-in dependency graph.

## Browser

All Avalonia hosts use centrally pinned SkiaSharp **4.156.1** and HarfBuzzSharp
**14.4.0.101**, including matching Linux, macOS, Windows and WebAssembly native
assets. Central transitive pinning applies these versions to Avalonia's dependency
graph. The browser assets support the .NET 11 workload's Emscripten 6.0.2 linker.
Avalonia 12.1 supports explicitly selecting SkiaSharp 4;
its default SkiaSharp 3 WebAssembly assets reference older `setjmp` helpers and
cannot link with this workload. See the [Avalonia compatibility guidance](https://github.com/AvaloniaUI/Avalonia/issues/21696)
and [SkiaSharp package guidance](https://github.com/mono/SkiaSharp/blob/main/documentation/dev/packages.md).

Install the workload matching the pinned SDK, then publish the application:

```sh
dotnet workload install wasm-tools --skip-manifest-update
dotnet restore src/OpenCiv2.Browser --locked-mode
dotnet publish src/OpenCiv2.Browser -c Release --no-restore
python3 tools/dotnet/stage_browser_content.py \
  --bundle src/OpenCiv2.Browser/bin/Release/net11.0-browser/publish/wwwroot \
  --assets /path/to/runtime-package --fonts /path/to/dejavu-fonts-ttf-2.37
python3 -m http.server 8000 --directory src/OpenCiv2.Browser/bin/Release/net11.0-browser/publish/wwwroot
```

Open `http://localhost:8000`. Serve the published directory over HTTP; opening
`index.html` as a local file will not load the WebAssembly application correctly.
Stop the server before continuing if using the same terminal.

The browser requires the pinned content; missing or invalid content produces a
visible startup error. The staging helper verifies the release manifest and every
pinned file before copying. The browser independently validates the same pins
through asynchronous HTTP streams, retaining the atlas once and verifying the
remaining release files without keeping their payloads. The historical bitmap
font caches are checked as release files but never used to render text. All twelve
pinned DejaVu faces supply runtime text rendering.
Graphics-context loss presents a visible **Reload preview** action outside the
canvas. Reload reopens the preview and revalidates content; it does not restore
an unsaved session in place.

Browser CPU composition remains the default. `?renderer=gpu` selects the
existing opt-in GPU profile on WebGL; `?backend=software` uses Software2D/CPU.
Explicit software/GPU is rejected. The broader
[browser GPU validation](validation/m2-browser-gpu-default.md) found promotion
blockers, so terrain offload remains test-only and no default is changed.

Append `?showcase=MV01&observe=1` to open the shared authored gallery and enable
read-only draw receipts. Optional `--art-cases ROOT` staging admits the independently
authored native/scenario/installation fixtures. `&art=native` selects native PNGs;
`&art=classic` applies scenario BMP/GIF and installation fallback over native art.
The index preserves filenames; lookup rejects ambiguous case collisions.

Browser automation uses Node **24.19.0** and Playwright **1.58.2**:

```sh
npm install --prefix build/browser --no-save --package-lock=false playwright@1.58.2
node build/browser/node_modules/playwright/cli.js install chromium
```

On Linux CI use `install --with-deps chromium`. Set `NODE_PATH` to the absolute
`build/browser/node_modules` path (`export NODE_PATH="$PWD/build/browser/node_modules"`
in bash; `$env:NODE_PATH = "$PWD/build/browser/node_modules"` in PowerShell).
`OC2_CHROMIUM_EXECUTABLE` can select an existing compatible Chromium; reports
record its actual version. Execute the portable tests and real application input:

```sh
dotnet restore tests/OpenCiv2.Browser.Tests --locked-mode
dotnet publish tests/OpenCiv2.Browser.Tests -c Release --no-restore
node tools/dotnet/run_browser.cjs tests/OpenCiv2.Browser.Tests/bin/Release/net11.0-browser/publish/wwwroot build/test-results/browser.json
python3 tools/dotnet/run_application.py --report build/test-results/application-browser.json --browser-bundle src/OpenCiv2.Browser/bin/Release/net11.0-browser/publish/wwwroot
```

The portable suite runs the same shared groups as native. Browser hosts exclude
native filesystem, process CLI and SQLite projects. Release publication trims
assemblies and includes source-generated JSON; AOT is not an acceptance claim.

For the complete map matrix, build the separate browser acceptance host. It
links the production browser entry point and the existing exhaustive matrix,
and adds read-only fresh-frame and result exports. Reflection metadata is retained
only in this test host for its anonymous evidence records. Production remains
trimmed. Both use the same App and MapRendering libraries.

```sh
dotnet restore tests/OpenCiv2.MapBrowser --locked-mode
dotnet publish tests/OpenCiv2.MapBrowser -c Release --no-restore
python3 tools/dotnet/build_map_art_cases.py build/test-results/map-art-cases
python3 tools/dotnet/stage_browser_content.py \
  --bundle tests/OpenCiv2.MapBrowser/bin/Release/net11.0-browser/publish/wwwroot \
  --assets /path/to/runtime-package --fonts /path/to/dejavu-fonts-ttf-2.37 \
  --art-cases build/test-results/map-art-cases --acceptance
node tools/dotnet/run_map_browser.cjs \
  tests/OpenCiv2.MapBrowser/bin/Release/net11.0-browser/publish/wwwroot \
  build/test-results/map-browser
python3 tools/dotnet/check_browser_map_pixels.py build/test-results/map-browser
```

The WASM matrix runs the production CPU composition and semantic/pixel cases.
The browser gallery separately exercises WebGL2 presentation, real input and
resource lifecycle at both densities with stock/native/classic content. SwiftShader
evidence is functional fallback coverage, not hardware performance acceptance.
Presented frames after drag, wheel zoom, resize, texture reload and display-color
changes also compare exactly with fresh WebGL frames. `--matrix-only`,
`--gallery-only`, and `--transitions-only` can produce separate diagnostic receipts;
the default command executes the complete set.
For bounded runs, add `--gallery-only --theme=stock --density=1`, writing to
`build/test-results/map-browser/stock-1x`. Repeat for `stock`, `native`, `classic`
at both densities, then run `python3 tools/dotnet/merge_map_browser.py
build/test-results/map-browser` before the pixel checker. Merging requires all six
completed batches with identical compiled inputs, browser and driver. Interrupted
runs retain an explicitly incomplete checkpoint and cannot pass the pixel checker.
The native worker-race check is inapplicable to this single-thread browser host;
stale-generation, observer replacement and cache privacy cases still execute.

The browser also accepts `?backend=software` or `?backend=webgl` (default),
and `renderer=cpu` (default) or `renderer=gpu`. GPU map composition requires
WebGL. These choices are independent: WebGL can present a CPU-composed map.
For example, `?showcase=Mixed&observe=1&backend=webgl&renderer=gpu` opens the
large authored gallery with GPU composition and draw receipts.

Browser performance diagnostics use the same scoped authored world as the native
probe. Run configurations sequentially on an otherwise idle machine:

```sh
node tools/dotnet/measure_map_browser.cjs \
  tests/OpenCiv2.MapBrowser/bin/Release/net11.0-browser/publish/wwwroot \
  build/test-results/browser-map-performance \
  --backend=webgl --renderer=gpu --size=1920x1080 --density=1 \
  --runs=3 --warmup=30 --samples=300 --pan-pattern=travel --recover-check
python3 tools/dotnet/check_map_browser_performance.py build/test-results/browser-map-performance
```

Select `--backend=software --renderer=cpu` for Software2D, or
`--backend=webgl --renderer=cpu` for CPU composition in the WebGL host. Dimensions
are the physical map viewport; `--density=2` divides the logical extent once.
Hardware WebGL runs reject SwiftShader/llvmpipe. `OC2_CHROMIUM_EXECUTABLE` can select
the pinned Chromium executable. The test host alone accepts `--gpu-features=...`
for controlled feature experiments; production ignores these experiment switches.
`--pan-pattern=oscillate` (the default) screens two nearby warmed positions;
`travel` crosses tile boundaries and includes a one-physical-pixel change.
`--recover-check` also compares the actual host after reloading textures.

The driver records raw warmups and measured frames, source identities, per-run
quantiles, browser callback/GPU-query observations and WASM capacity. Its fresh
pixel checks sample workload endpoints. Even the larger sampling command above
is **not** the complete acceptance protocol: effects, edge/replacement/lifetime
workloads, every-changed-frame comparison and physical presentation remain
separate. See the [browser performance record](validation/m2-browser-performance.md)
for measured results and limitations. `run_map_browser.cjs --hardware
--renderer=gpu` also exercises the existing gallery on the hardware GPU path;
the driver's ordinary default remains CPU composition on WebGL/SwiftShader.
Use `--renderer=default` to omit the renderer override and verify the production
browser default. `--gpu-history-only --renderer=gpu` runs the shared 204-case
GPU navigation suite and 100 warmed resource replacements inside the production
Skia lease. To test terrain offload, also pass
`--gpu-features=Atlas,Direct,Textures,Terrain,Encoded,Commands` (acceptance host
only). Add `--hardware` to require hardware WebGL. The optional stable-layout
mask experiment is reported separately; it is not enabled by the default profile.

## Optional SQLite and Lua

SQLite needs its optional native dependency; Lua-CSharp restores through NuGet:

```sh
python3 tools/dotnet/build_sqlite.py
```

The SQLite builder verifies the archive hash in `dependencies.json`; `--archive PATH`
uses an offline download. Use a native C compiler (`cc` on Linux/macOS, Visual
Studio Developer Command Prompt/PowerShell on Windows). `--cc PATH` selects another
compiler. Build receipts and notices accompany the optional SQLite library.
Lua automation needs no C compiler or separate runtime preparation.

```sh
dotnet restore solutions/OpenCiv2.Sqlite.slnx --locked-mode
dotnet build solutions/OpenCiv2.Sqlite.slnx -c Release --no-restore
dotnet test --project tests/OpenCiv2.Sqlite.Tests -c Release --no-build --no-restore
dotnet restore solutions/OpenCiv2.Automation.slnx --locked-mode
dotnet build solutions/OpenCiv2.Automation.slnx -c Release --no-restore
dotnet test --project tests/OpenCiv2.Automation.Tests -c Release --no-build --no-restore
```

SQLite adds four tests and the independent export CLI driver. Lua has shared
player/scenario-session, pure-hook and resource groups. To test Lua-CSharp in WebAssembly:

```sh
dotnet restore tests/OpenCiv2.AutomationBrowser --locked-mode
dotnet publish tests/OpenCiv2.AutomationBrowser -c Release --no-restore
python3 tools/dotnet/run_automation.py --report build/test-results/lua-native.json --adapter dotnet tests/OpenCiv2.AutomationProbe/bin/Release/net11.0/OpenCiv2.AutomationProbe.dll
python3 tools/dotnet/run_automation.py --report build/test-results/lua-browser.json --browser-bundle tests/OpenCiv2.AutomationBrowser/bin/Release/net11.0-browser/publish/wwwroot
python3 tools/dotnet/compare_automation.py build/test-results/lua-native.json build/test-results/lua-browser.json
```

The browser command uses the Node/Playwright environment above. See the
[Lua contract](automation.md) for budgets, permissions and lifetime rules.

The optional desktop automation solution also builds the native ordinary-game
rule workload harness. It snapshots only selected classic text files (CITYPREF is
optional), authors 7- and 49-city saves from the production generated game, and
interleaves fresh classic/data/Lua processes. The report requires identical query
choices, round saves and final RNG state, and records compiled inputs, allocations,
per-site invocation counts and AI continuation timing. This measures game services
and UI observations, not frame rendering or an original-game comparison:

```sh
python3 tools/dotnet/measure_rule_workloads.py \
  --assembly tests/OpenCiv2.RuleHookWorkloads/bin/Release/net11.0/OpenCiv2.RuleHookWorkloads.dll \
  --content /path/to/classic-text-content --report build/test-results/rule-workloads.json
```

Add `--calculations` with a separate report path to measure all three whole-
calculation replacements delegating explicitly to their C# built-ins. This
measures replacement/dispatch overhead and equivalence, not the cost of arbitrary
Lua algorithms. Its report is distinct from numeric-profile qualification.

The default is five trials per mode and four rounds per trial. `--trials` and
`--rounds` can shorten diagnostic runs; a shortened run is not the recorded
qualification sample. The Lua fixture binds all 17 currently admitted sites to
equivalent classic expressions; counts explicitly show which sites are reached.
The [resource policy](performance/rule-hooks.md) defines reference regression
budgets. After collecting the game and primitive process reports, check them with
`python3 tools/dotnet/check_rule_hook_budgets.py WORKLOAD_RECEIPT RESOURCE_RECEIPT`.
This offline check never changes gameplay outcomes based on timing or allocation.

```sh
python3 tools/dotnet/measure_rule_hooks.py \
  --assembly tests/OpenCiv2.AutomationProbe/bin/Release/net11.0/OpenCiv2.AutomationProbe.dll \
  --report build/test-results/rule-hook-resources.json
python3 tools/dotnet/check_rule_hook_budgets.py \
  build/test-results/rule-workloads.json build/test-results/rule-hook-resources.json
```

The optional desktop launcher uses the existing Avalonia host and an explicit
script path. Build it separately from the normal desktop solution.

```sh
dotnet restore solutions/OpenCiv2.Desktop.Automation.slnx --locked-mode
dotnet build solutions/OpenCiv2.Desktop.Automation.slnx -c Release --no-restore
dotnet src/OpenCiv2.Desktop.Automation/bin/Release/net11.0/OpenCiv2.Desktop.Automation.dll \
  --script examples/automation/next-production.lua
```

Pass the usual graphics and storage options after the script path. The launcher
opens Alder Valley. Use **Start script** in the sidebar after opening any save
you want the script to run on. The regular desktop build retains its existing
dependency graph. Linux verification uses the native play runner with
`--automation-desktop` pointing at the optional launcher assembly. Each desktop
task starts a separate interpreter process with a 128 MiB managed heap cap and
a five-second exchange deadline. The native runner also tests heap exhaustion
and a stalled worker while continuing to use the game.

For an explicit player step task, use `--script PATH --steps VERSION`, where
VERSION is its positive state schema. This opens new-game setup by default;
`--game generated` and `--game loaded` are also supported. Native scenario owners
save the player task together with enabled scenario tasks and desktop input state.
Separate controls pause or cancel each profile. Load the resulting `.oc2save`
with `--human` and approve its archived scripts; their original files are not
needed. Ordinary generated/loaded and admitted classic-scenario games also save
player steps, pending dialogs and captured resources as [OC2DSP01](content/desktop-single-player-save-format.md).
Resume those with `--human --game loaded --load-save PATH`; no content folder or
script path is needed. Ready and paused tasks retain their explicit controls.
Live legacy coroutine tasks prevent native capture; use the explicit step profile
to save task progress. Native saving becomes available after a legacy task releases
its lease on completion or cancellation.
Hotseat setup also accepts player steps: each seat explicitly starts its own task,
and handoff preserves pause and accepted commands. Native hotseat saves retain
approved step tasks. Replay from supported native hotseat saves uses recorded
operations with renewed consent and authentication. Native scenario task
images retain their [existing desktop format](content/desktop-scenario-checkpoint-format.md).

Run the private worker protocol/resource checks without a display:

```sh
python3 tests/desktop_automation_worker.py src/OpenCiv2.Desktop.Automation/bin/Release/net11.0/OpenCiv2.Desktop.Automation.dll
```

Use `--game new` after the script path for the full setup/load screen, or
`--game generated --classic-content PATH` with the regular generation options.
Scripts attach to the human participant after loading completes. Start, pause,
resume and cancel controls sit above the map/dialog area; replacing a game
stops its task. Without `--game`, the launcher retains the Alder Valley default.

With `--script PATH --game new`, choose **Hotseat** to give each participant an
independent instance of the selected script. Each player starts their own task;
handoffs conceal its controls/output and suspend it until that player returns.
An explicit pause remains paused after return. New/load replacement stops every
old task. Classic saves do not contain task state. Finish or cancel live coroutine
tasks before making a native save. Use the step profile above for durable
continuation and the supported native hotseat replay workflows.

Add `--record TRACE` immediately after the script path to record Alder Valley,
a `--game generated` preset, or an ordinary `--game loaded [--classic-content HOME]
--load-save SAVE [--seed N]` save. Replay with the same optional launcher and
`--replay TRACE --output SAVE`. Both output paths must be new. Generated replay
capsules retain selected text, initial storage files and setup inputs, reconstruct
storage in memory, and require the same build/runtime. Close with gameplay settled;
pending commands or storage failures invalidate export. `--record TRACE --game new`
also records graphical random/custom/premade setup or an ordinary load selected in
the wizard. Failed/cancelled candidates can retry. The ordinary loaded profile rejects scenario
status/events; native scenario owners use the separate profile below. Successful replacements are recorded as
a bounded sequence of accepted games; replay checks every game and exports the
last owner output. See [replay scope](automation.md) and the
[capsule layout](replay-format.md#desktop-generated-capsule).

Native integration checks use `run_generated_desktop.py --record-replay` or
`run_single_player_automation.py --generated --interaction --record-replay` with
the optional launcher. They retain a `.oc2replay` beside the report, move the
original storage directory, and compare the headless output with the native save.
Run `python3 tests/desktop_replay.py ASSEMBLY CAPSULE` against the retained capsule
to check malformed inputs, initialization mismatches and existing-output protection.

## Independent CLI and conformance checks

[Test instructions](testing/README.md) list all eight CLI/helper suites, X02
execution and rejection checks, source-identity verification and package tests.
Round-trip helpers under `tests/` are test executables, not product CLI commands.

## Formatting and commits

```sh
dotnet format OpenCiv2.slnx --no-restore
dotnet format solutions/OpenCiv2.App.slnx --no-restore
```

Format the optional solution/project you changed too. Use `--verify-no-changes`
in checks. Review the diff before staging; formatting never authorizes unrelated
changes. Nullable analysis, checked arithmetic and warnings-as-errors are enabled.

The Lua-CSharp adapter shares task/resource tests between native and browser
hosts. Do not format dependency downloads or generated files.

## CI and metadata

[Build and test](../.github/workflows/ci.yml) runs core/CLI, optional Lua/SQLite,
packages and desktop compilation on Linux, macOS ARM64 and Windows x64; Chromium
runs portable, conformance, Lua and actual application input checks. Linux also
runs X11 input and signal-cancellation checks. [Repository checks](../.github/workflows/repository.yml)
validate specifications and content on all three operating systems.

```sh
python3 -m pip install -r tools/requirements-schemas.txt
python3 tools/check_conformance.py
python3 tools/check_assets.py
python3 tools/check_content_schemas.py
python3 tools/check_gameplay.py
python3 tools/dotnet/check_graph.py
python3 tools/dotnet/check_coverage.py
python3 -m unittest discover -s tests -p 'test_*.py' -v
```

[Validation status](validation/README.md) distinguishes executed evidence from
pending platform work. Publication includes verified full package/runtime/native
and font notices. SDK/package upgrades require updated locks and complete affected
checks; changing source or build inputs invalidates older compiled-source reports.


### Selecting the desktop map renderer

Pass `--map-renderer cpu` or `--map-renderer gpu` to the desktop executable (or
after `--` with `dotnet run`). GPU is experimental; CPU is the default. Use
`--map-gpu-cache-mib 512` to select a 128–1024 MiB Skia resource-cache ceiling and
`--renderer-settings build/renderer-test.json` to isolate preferences in tests.
The UI saves a choice for the next launch. CLI overrides do not rewrite it.
Research scripts additionally set `OPENCIV2_MAP_EXPERIMENT=1` before using
`OPENCIV2_MAP_COMPOSITION`, `OPENCIV2_MAP_GPU_FEATURES`, `OPENCIV2_MAP_GPU_SYNC`
and `OPENCIV2_MAP_GPU_CACHE_MIB`. Such experiments fail if GPU timing or the GPU
renderer is unavailable; they never silently benchmark CPU fallback as GPU.

After building the optional App solution, run `OpenCiv2.MapProbe ASSETS FONTS
OUTPUT --renderer-options` under `tools/dotnet/run_xwayland_virtual.py` for Linux
hardware context, preference codec, fallback and 100 warmed replacement checks.
`--gpu-experiment-matrix ART_FIXTURES` now requires exact fresh/retained frames
for the supported GPU configuration, as well as the declared cross-backend
raster tolerance. See [the integration report](validation/m2-renderer-options.md).

For opt-in optimization experiments, `--gpu-optimization-checks ART_FIXTURES`
exercises history, mask and sparse-damage cases. Use
`tools/dotnet/run_map_optimization.py` for separate `native`, `cold`, `profile`,
`pipeline`, `latency` and strict `replay` stages. Pass `--source-root` when
validating a frozen executable against archived sources. The
[optimization report](validation/m2-gpu-optimization.md) lists feature gates,
rejected experiments and exact local reproduction commands.

`--gpu-sampling-checks ART_FIXTURES` runs the focused nearest-sampling and chunk
coverage regressions under hardware EGL. The equivalent browser driver option
is `--renderer=gpu --gpu-sampling-only`, optionally with `--hardware`. Both
require the existing CPU raster bounds; see the
[sampling investigation](validation/m2-gpu-sampling.md).

### Application storage and service checks

**File → Files and preferences** stores imported bytes, exports unchanged copies
and saves local display preferences. With `--game alder-valley`, **Open selected
game** also resumes an admitted classic save from the library.
Native application storage defaults to the OS application-data folder under
`OpenCiv2/storage`; use `--storage-directory PATH` for an isolated profile.
Browser data is origin-scoped IndexedDB; renderer query overrides do not rewrite
saved preferences. Downloads report request, not durable completion.

After the ordinary desktop build and production browser publish/content stage:

```sh
python3 tools/dotnet/run_xwayland_virtual.py --compositor-log build/test-results/storage-compositor.log \
  python3 tools/dotnet/run_storage_native.py --output build/test-results/storage-native.json \
  --adapter dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
node tools/dotnet/run_storage_browser.cjs \
  src/OpenCiv2.Browser/bin/Release/net11.0-browser/publish/wwwroot \
  build/test-results/storage-browser.json
```

The Linux driver uses XTest, the actual GTK picker and ImageMagick `import` for
owned-window screenshots. Run it again with `AVALONIA_GLOBAL_SCALE_FACTOR=2`.
The browser driver tests both densities, process restart, byte equality and
IndexedDB failures with the pinned Playwright/Chromium environment above.
Continue running the existing application input and shared foundation suites.
See [scope and evidence](validation/m2-storage-services.md).

Native WAV playback uses the pinned miniaudio build copied with the desktop.
See [the audio profile](content/media-profile.md) for offline builds, admission
limits, cancellation semantics and isolated native/browser validation. For
startup transfer measurements, run `node tools/dotnet/compress_browser_content.cjs BUNDLE`
after staging content; serve `.br` files with `Content-Encoding: br` and the
original MIME type. This changes transport bytes only, not decoded content pins.


Graphical setup recording can be checked with `run_setup_desktop.py --record-replay`
and the optional launcher. The driver covers failed/cancelled initial attempts,
invalid custom size/Back, advanced choices and custom names/titles, then compares
replayed save bytes after moving input and storage paths away. Add `--map PATH`
for a classic raw-map fixture; `--new-map-pattern` exercises the captured pattern
clock. `--acceleration 1` or `2` exercises real accelerated initialization.

Declared native scenario Lua tasks require the optional Desktop.Automation launcher
in `--human` mode. **Start package** offers explicit enabling or **Start without
scripts (recovery)**; recovery is the default. The ordinary desktop host offers
recovery only. Enabled tasks have pause/resume/cancel controls. All-step catalogs
can save and resume through the desktop's OC2DSK01 image at settled human-input
boundaries, including pending private choices. Coroutine saves and scripted
autosaves remain unavailable. New / load game and `--human --game loaded` ask to
resume saved tasks before replacing the active game. See
[the declared script format](content/scenario-scripts.md).


Native scenario recording uses the optional launcher with `--human --record TRACE`
and normal desktop arguments (setup is the default). Explicit package selection
and native continuation loads are supported; classic `.SCN` setup is not yet a
recording profile. Replay with `--replay TRACE --output WORLD` returns an OC2WLD01
comparison artifact for a final native owner, without executing producer Lua or
reading original content/storage paths. This artifact is not a task checkpoint.
The same accepted sequence may include ordinary and native owners. See the
[format contract](replay-format.md#desktop-native-scenario-replay-oc2dnr01).
Use `run_native_scenario_desktop.py --scenario-scripts --record-replay` with the
optional host to exercise recording, source removal and fresh-process resume.


Add `--scenario-grants` with a generated source save containing an owned city and
a foreign city-owning civilization other than the grant recipient (slot 2 when
the human is slot 1, otherwise slot 1), such as the generated city-driver save, to
exercise an OC2OWN03 Great Library government choice. This requires
`--scenario-scripts --record-replay` and can be combined with `--scenario-values`.
The probe authors the scenario with `--desktop-grant-scenario INPUT OUTPUT RULES.TXT`;
the driver saves/restores the pending grant, continues to event text, and resumes
the grant in a fresh process before replaying from captured resources.

Use `--technology-task --scenario-scripts --record-replay` for the focused
`scenario.give-technology` desktop route with the same city-bearing source save.
It pauses at the real Library government choice, upgrades an older checkpoint,
removes the fixture package/classic directories, cold-loads OC2DSK03 and verifies
accepted-result restoration and the later task effect exactly once. New scenario
step saves include remaining classic gameplay resources and load without a
content path or new seed. Older OC2DSK01/OC2DSK02 saves still require their classic
installation. Original-file-free startup and redistributable catalogs remain
separate work.

Use `--creation-task --scenario-scripts --record-replay` instead for the focused
`scenario.create-unit` route. The probe's `--desktop-creation-scenario INPUT
OUTPUT RULES.TXT` builds an authored two-civilization encounter from an ordinary
generated save. The task pauses at first contact, restores the private emissary
choice without source files, refuses the audience and then verifies the created
unit's identity/count and the subsequent treasury effect. This mode also retains
pending, upgraded, completed-command and terminal native save artifacts.
Add `--creation-contact audience` to receive the emissary and restore each nested
audience/gift choice before giving 50 gold. `--creation-contact intelligence`
adds an authored existing embassy (`intelligence` after the probe's rules path),
saves the prepared intelligence report and cold-restores it before the same
audience. Both routes accept the AI's opening technology request and peace offer
before the gift. Every nested save loads without a content path or valid seed, retaining
the paused task; screenshots and checkpoints accompany the receipt. The driver
waits for a fresh save-file replacement before reading it, even when an earlier
save-success message remains visible.

Use `--creation-event --scenario-scripts --record-replay` for the turn-entry
variant, with the same optional `--creation-contact` choices. The probe's
`--desktop-creation-event INPUT OUTPUT RULES.TXT EVENTS.JSON [intelligence]`
authors the world, event catalog and converted rule/mapping catalogs. The event
creates a unit, changes treasury by 31 and shows text before publishing Consumed.
The driver retains creation (`OC2OWN05`), later text (`OC2OWN02`) and completed
human-input (`OC2OWN01`) saves, comparing unit identities and event flags through
an inert world-codec probe. A paused no-op declared task exercises the desktop
resource envelope without supplying the event's gameplay effects.

Add `--scenario-values` to the native scenario driver's `--scenario-scripts
--record-replay` invocation to test declared state in a custom behavior package.
It retains pending/accepted/completed `.oc2save` artifacts beside the report and
checks variable revisions through desktop restore, turn-entry event suspension,
fresh-process resume and source-hidden OC2WLD02 replay. This is an authored
integration fixture using installed classic data, not standalone native content.

### Free stock media

Desktop builds verify and include the [free audio/video baseline](content/free-media.md).
Run `python3 tools/stage_media.py` before building, or supply `--source` with a
local asset checkout for offline staging. The default output is `build/media/runtime`;
`-p:Oc2MediaDirectory=PATH` changes it. `--media ROOT` selects a verified media
root at launch. **Media…** plays the stock catalog or an explicitly opened
WAV/Ogg/AVI/animated WebP file. Linux provides the pinned Ogg/AVI decoder.
