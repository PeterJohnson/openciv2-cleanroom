# Desktop artwork

## Playing with your own pictures

Open **Settings**, then **Game content**. Choose the original game
folder containing `RULES.TXT`, select **Classic** for Artwork and choose **Verify**. Use **Forget**
to clear the stored selection. The local storage profile keeps the
selection in `artwork.oc2data`. A missing folder can be replaced from
the same screen. The classic data folder on the file page supplies rules
and game text separately.

| Base | Ordinary game | Classic scenario or classic file in a separate directory |
| --- | --- | --- |
| Modern | Available native theme and HD | Skip installation graphics |
| Classic | Try the selected installation first | Try the selected installation first |

Scenario sheets take priority at setup. For a SAV or HOT, clear **Artwork**
under **Prefer files beside classic saves** to skip local sheets and use the
selected base. During play, **Ctrl+P → Game content for this session**
can temporarily switch artwork or restore the loaded sheets. With an explicit
data folder, a save in that same folder uses the normal artwork preference. Use
**Play a Scenario** for SCN entry, including a scenario inside the home
directory. This works with and without scenario rules. A native package
uses the ordinary base for both generated and predefined maps. Its declared
graphics take precedence over that base. Its neighbors are never candidates.
Accepted sprite edits take precedence. Canceling a replacement leaves
the playing owner's selection intact.

For each of TERRAIN1, TERRAIN2, CITIES, UNITS, ICONS and PEOPLE the resolver
tries scenario BMP, scenario GIF and eligible installation GIF in order.
Use indexed 640×480 sheets, up to 4 MiB per file, following
[P03](../algorithms/P03-graphics-and-asset-processing.md). Use unambiguous
names regardless of case. Keep the palette, transparent indices, registration
marks and cell layout intact. A bad file generates a warning and lookup
continues. **Check content** previews classic candidates. The scenario
briefing and in-game graphics settings report effective sources. Classic,
Mixed, HD and Preview describe the six sheets. The illustrations line is
separate. Missing images use available native and HD graphics or the
desktop's built-in drawing, labels and diagrams. Preview alone has limited
detail.

For example, to use the bundled game with a locally supplied base and no HD
package, run the following from the repository root after building Release.

```sh
dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll \
  --classic-art /path/to/original-game --fonts /path/to/dejavu-fonts-ttf-2.37
```

Explicit switches take priority for the run. `--scenario-art ROOT` replaces
only the scenario picture folder. `--installation-art ROOT` retains optional
opening video lookup. Use `--classic-art ROOT` instead for artwork alone.
`--map-art ROOT` selects a native theme. `--assets ROOT --fonts ROOT`
provides HD fallback. Media, gameplay and classic data switches are separate.
A native continuation uses captured classic files and rejected identities
without consulting replacement folders. Keep HD packs, fonts and native
themes available separately. Older saves do not acquire uncaptured sheets.
Keep saves and replays containing private content local.

For owners with captured classic artwork, the graphics editor opens accepted
families first and otherwise uses the captured indexed sheets. Required
inputs such as UNITS for marker editing and EDITORPT for unit and tile
backdrops must be available in the capture or accepted archive. Moving the
art directory later cannot supply missing inputs. Preview and Cancel leave
files alone. Applying a pixel edit can write a BMP in the scenario output
directory. The separately selected picture folder grants no write access.
Use a working copy of a scenario when editing. Existing BMP destinations
still participate in composing an export, including other ICONS regions.

## Optional installation illustrations

Supply data-only files you may use. The desktop never opens an executable or
library to find pictures. The installation can include indexed 640×480
`EDITORPT.GIF` and `TILES86.GIF` (the loose equivalent of tiles image 86).
These provide tool, government and treaty crops. A UTF-8 `desktop-art.json`
object in the **installation** directory can provide individual PNGs,
including replacements for those crops. Example using your own pictures

```json
{
  "title": "landscape.png",
  "setup-0": "size.png",
  "leader-0": "portrait.png",
  "government-4": "government.png"
}
```

Use unique identifiers and simple PNG filenames of at most 128 ASCII letters,
digits, dots, underscores or hyphens. No subdirectories. Use non-interlaced
RGBA8 PNGs under the atlas profile, up to 4 MiB and 5 million pixels each.
The index is limited to 64 KiB and 384 bindings, with 32 MiB and 24 million
pixels combined. Unknown or duplicate keys reject the index. An invalid
individual picture leaves its fallback available. The closed
[binding table](../../src/OpenCiv2.Formats/Graphics/MapArtSelection.Pictures.cs)
maps these names to internal keys. Dimensions below describe reference
compositions or visible bounds. PNG input retains its source resolution.

| Identifier | Placement and fallback |
| --- | --- |
| `title`, `setup-0` … `setup-12` | Uniform title backdrop behind controls, setup images 901–913 by prompt with a 46-high header. Built-in landscape and prompt labels remain available. |
| `leader-0` … `leader-41`, `treaty-0` … `treaty-3` | Portrait index, including 64×78 audience space. Ceasefire, peace, war and alliance use 64×64 sources. Cameos or labels cover absent and undisclosed identities. |
| `government-0` … `government-6` | Rule slot, 34×34 reference. Anarchy (0) and Despotism (1) accept separate pictures and share the classic crop when absent. Text or stock symbol otherwise. |
| `tool-0` … `tool-14`, `editor-1`, `editor-2`, `editor-4` | Editor sheet cells, cosmic, terrain and research symbols. Scope labels use 18-high icons from 32×32 sources. Scopes display cells 4, 9, 10, 11, 13 and 14. Other cells remain readable for archive compatibility and have no current scope. |
| `pointer-N` | N in 500, 505, 507, 508, 509, 510. Apply button pointer at 32 logical pixels where supported, default pointer otherwise. |
| `advance-0` … `advance-99`, `wonder-0` … `wonder-27` | Match the bundled rule slot and name, plus category and epoch for advances, including Civilopedia illustrations within 108×76. Custom rules, mismatched subjects and scenario or changed icons retain rule symbols. A picture does not enable a reserved advance. |
| `panorama-0` … `panorama-14`, `house-0` … `house-3` | Five views each for coast, river and inland. 1280×480 composition, housing at roughly 40 logical units. Incomplete background or housing uses the drawn town. |
| `facility-N`, `wall-S-front`, `wall-S-rear`, `gate` | [P06 facility slots and widths](../../src/OpenCiv2.Formats/Graphics/MapArtSelection.CityFacilities.cs), S is coastal, river or inland. Full panorama wall layers and 120-wide gate. Missing optional layers are omitted without HD. |
| `hall`, `NAME-1` … `NAME-4`, `bonus-0` … `bonus-6` | 640×480 hall. NAME is arch, rug, dais, columns, tapestry, brazier, throne or ceiling-medallion. Supply all levels and ornaments for upgrade previews. Otherwise the built-in room is used. |
| `orbit`, `arrival`, `ship-NAME` | 640×480 assembly with 640×240 arrival view. NAME is structural-dock, structural-spine, structural-cross, structural-elbow, empty, propulsion, engine-active, fuel, solar, habitation or life-support. Missing installed parts use the diagram. |

Static illustrations do not replace movies or audio. The game retains
its existing windows, typography, drawn controls and layout. No arbitrary
resource extraction, new executable formats or new movie lookup is implied.
See [recovery format](classic-gameplay-resource-format.md#oc2grc08-desktop-artwork).
