# OpenCiv2 Cleanroom

A C#/.NET implementation of Civilization II Multiplayer Gold Edition
**5.4.0f, patch 3**, built from behavioral specifications. Avalonia supplies the
desktop and browser UI. The portable core and command-line tools also run without
a display, graphics assets, Lua or SQLite.

## Play from a checkout

From the repository root, run one command to prepare the Modern assets,
build the desktop and open the game.

```sh
python3 play.py
```

Use **Python 3.12+**, **.NET SDK 11.0.101** and a C compiler. Linux also
needs GNU Make and binutils. On Windows run `python play.py` in a Visual
Studio Developer Command Prompt. Linux is the qualified desktop platform.

The first run downloads and checks the pinned HD map graphics, DejaVu
fonts, free media and native dependencies. Allow several minutes for the
first build. Choose **Start a New Game** or **Hotseat**. A fresh profile
needs no folder selection or original game installation.

- **Play again offline** with `python3 play.py --no-build`.
- **Use the GPU renderer** with `python3 play.py -- --map-renderer gpu`.
- **Prepare without launching** with `python3 play.py --setup-only`.
  After setup, `dotnet run --project src/OpenCiv2.Desktop -c Release`
  also finds the graphics automatically.

See [desktop setup and troubleshooting](docs/BUILDING.md#avalonia-desktop)
and [mixing Modern and Classic content](#mixing-modern-and-classic-content).

## Project status

**Desktop M5 is complete with explicit deferrals, qualified on Linux.**
[M4](docs/m4-acceptance.md) covers single-player mechanics, classic AI and
player automation. [M4a](docs/m4a-acceptance.md) adds configurable rules and pure
Lua hooks. The [M5 acceptance audit](docs/m5-acceptance.md) covers scenarios,
editors, hotseat, content and UI. Password-protected classic HOT interchange
with the original game remains deferred. Use native saves for protected hotseat play.
Browser delivery and additional-platform qualification remain deferred.
[M2’s tracked deferrals](docs/m2-closeout.md) still apply. Whole-game
original equivalence remains unqualified.

**[M5a implementation](docs/m5a-progress.md) is ready for
[hands-on qualification](docs/testing/m5a-review-record.md).** M5a-07
remains open and blocks network implementation. The desktop starts with an [illustrated title menu and game setup](docs/m5a-desktop.md#game-startup)
and a graphical city map with worker assignments, yields, growth and production
visible together. The [turn screen](docs/m5a-desktop.md#turn-screen) gives
the map most of the window and keeps status, orders and feedback in view.
M5a also covers [dialogs and reports](docs/m5a-dialogs.md), including the
[graphical spaceship](docs/m5a-dialogs.md#spaceship), [menus and hotkeys](docs/m5a-commands.md)
and a [hands-on review](docs/testing/m5a-playability.md) of desktop
single-player and hotseat.

## Build and run

Install the pinned **.NET SDK 11.0.101**. Run from the repository root:

```sh
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test --project tests/OpenCiv2.Base.Tests -c Release --no-build --no-restore
dotnet run --project src/OpenCiv2.Cli -c Release --no-build -- --help
```

The [build guide](docs/BUILDING.md) covers manual desktop setup, Windows,
macOS, Linux, browser publication, optional Lua/SQLite, CLI tests and
formatting. [Packaging](docs/packaging.md) produces self-contained CLI archives.

### Mixing Modern and Classic content

Open **Settings → Game content**. Artwork, sound effects, music, Civilopedia
and other game content each have a Modern or Classic choice. Style stays
disabled until classic dialogs are available. To unlock Classic, select
the original game folder containing `RULES.TXT`. Choose **Verify**, then
**Use for this game** or **Save defaults**. Classic music needs local
`Music/Track02.wav` through `Track12.wav` files or their Ogg Vorbis equivalents.

Leave **Other game content** on **Modern** to start a [bundled English
game](docs/content/bundled-classic.md) in single-player or hotseat without
any original installation.

For a classic `.SAV`, choose **Load a Saved Game**. For a `.HOT`, choose
**Hotseat → Load a Saved Game**. Leave the data folder blank for Modern
defaults. In **Game content**, choose whether artwork, sound effects,
Civilopedia and rules beside the save take priority. For a modified game,
keep its companion files together or select the matching data folder.

During play, press **Ctrl+P** and expand **Game content for this session**
to change artwork, sound effects, music or Civilopedia. Choose **As loaded**
to undo a change. Rules can only be selected when loading.
See [loading classic saves](docs/content/desktop-options.md#loading-classic-saves)
and [remaining content gaps](docs/content/desktop-options.md#modern-content-coverage).

## Development

- [Architecture](docs/architecture.md): cleanroom boundary, project dependencies,
  ownership, commands, presentation and networking.
- [Source guide](docs/code-guide.md): projects, entry points and where to add code.
- [Implementation plan](docs/implementation-plan.md): current scope and the next
  specification families, milestone dependencies and acceptance gates.
- [Implementation coverage](docs/testing/coverage.md): current APIs, sources and
  shared/native test coverage.
- [Validation](docs/validation/README.md): executed CI evidence and remaining
  native desktop checks; a successful headless CI job is not desktop acceptance.
- [Application](docs/application.md) and [Lua automation](docs/automation.md):
  current host behavior and bounded scripting contracts.
- [Algorithm specifications](docs/algorithms/README.md), [compatibility (X01)](docs/algorithms/X01-classic-compatibility-contract.md)
  and [conformance (X02)](docs/conformance/README.md): behavioral requirements,
  registered operations, fixtures and explicit evidence gaps.
- [Content](docs/content/README.md), [JSON formats](docs/content/data-format.md),
  [schemas](docs/content/schemas/README.md) and [gameplay data](docs/content/gameplay-format.md):
  data contracts and the [bundled English profile](docs/content/bundled-classic.md).
- [Performance](docs/performance/README.md): workload budgets, measured costs and
  reproducible collectors.

Core/CLI, Lua/SQLite and self-contained packages have passed hosted CI on Linux
x64, macOS ARM64 and Windows x64. Browser tests execute in Chromium WebAssembly.
Bounded Windows/macOS desktop checks are recorded in the validation guide; full
platform and target-hardware performance acceptance remain open. Desktop
UI, content and hotseat are qualified on Linux within the M5 limits above.
[Desktop multiplayer](docs/m6.md) supports an experimental two-desktop sequential game over TCP/IP. Original-peer qualification and recovery remain open.

Implement gameplay from this repository's specifications. Do not consult or
translate OpenCiv2 or Civ2 reconstruction/decompilation source. External source
links and filenames in specification provenance are historical research records,
not implementation or test inputs. Resolve missing behavior through the
specification contract or independent original-game observations. The designated
`PeterJohnson/openciv2-assets` content is an allowed data dependency.

[MIT license](LICENSE). See [third-party notices](THIRD_PARTY_NOTICES.txt) for
dependencies and publication-specific notices in generated packages.
