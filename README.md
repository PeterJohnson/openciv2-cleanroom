# OpenCiv2 Cleanroom

A C#/.NET implementation of Civilization II Multiplayer Gold Edition
**5.4.0f, patch 3**, built from behavioral specifications. Avalonia supplies the
desktop and browser UI. The portable core and command-line tools also run without
a display, graphics assets, Lua or SQLite.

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

For the desktop application, restore the optional solution:

```sh
dotnet restore solutions/OpenCiv2.App.slnx --locked-mode
```

**Full map graphics need the asset and font folders.** Obtain and verify the
pinned graphics package and DejaVu fonts as described in the
[graphics setup instructions](docs/BUILDING.md#avalonia-desktop).
The asset root must contain `package.json` and `data/atlas-hd.pack`; the font root
must contain `LICENSE` and `ttf/`. On the title screen open **Settings**, then
**Preview graphics**, select both folders and choose **Verify and save**.
Restart to apply them. Command-line paths take precedence for one launch.

```sh
dotnet run --project src/OpenCiv2.Desktop -c Release -- \
  --assets /path/to/runtime-package \
  --fonts /path/to/dejavu-fonts-ttf-2.37
```

For example, if you extracted the packages under `build/desktop/content/`:

```sh
dotnet run --project src/OpenCiv2.Desktop -c Release -- \
  --assets build/desktop/content/assets \
  --fonts build/desktop/content/fonts
```

These packages are not included in a source checkout, and the launcher does not
discover them automatically. Without a valid saved or supplied pair,
the desktop shows preview shapes and outlines in place of map sprites.
Add `--no-build` before `--` when reusing an existing
Release build.

The [build guide](docs/BUILDING.md) covers Windows, macOS, Linux, browser
publication, optional Lua/SQLite, independent CLI tests and formatting.
[Packaging](docs/packaging.md) produces self-contained CLI archives.

Free audio/video is staged separately from the graphics ZIP:
`python3 tools/stage_media.py` (or add `--source /path/to/openciv2-assets` for
offline staging). Desktop builds include the pinned media and credits. The
**Media…** control plays stock sounds, music and movies; Linux supports Ogg
Vorbis and animated WebP alongside original WAV/AVI inputs. See the
[free-media guide](docs/content/free-media.md) for setup, compatibility and scope.

### Mixing Modern and Classic content

Open **Settings → Game content**. Artwork, sound effects, music, Civilopedia
and other game content each have a Modern or Classic choice. Style stays
disabled until classic dialogs are available. To unlock Classic, select
the original game folder containing `RULES.TXT`. Choose **Verify**, then
**Use for this game** or **Save defaults**. Classic music needs local
`Music/Track02.wav` through `Track12.wav` files or their Ogg Vorbis equivalents.

Leave **Other game content** on **Modern** to start a [bundled English
game](docs/content/bundled-classic.md) in single-player or hotseat without
any original installation. Classic maps, saves and scenarios can still
require separate data. See [content sources and remaining gaps](docs/content/desktop-options.md#modern-content-coverage).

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
Original-peer networking remains planned for M6.

Implement gameplay from this repository's specifications. Do not consult or
translate OpenCiv2 or Civ2 reconstruction/decompilation source. External source
links and filenames in specification provenance are historical research records,
not implementation or test inputs. Resolve missing behavior through the
specification contract or independent original-game observations. The designated
`PeterJohnson/openciv2-assets` content is an allowed data dependency.

[MIT license](LICENSE). See [third-party notices](THIRD_PARTY_NOTICES.txt) for
dependencies and publication-specific notices in generated packages.
