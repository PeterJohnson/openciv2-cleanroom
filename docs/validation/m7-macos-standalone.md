# Apple silicon standalone first launch, 2026-12-25 UTC

Follow-up on `codex/m7-macos` from `db506a10`. The [previous control
and folder results](m7-macos-first-launch.md) and both earlier ZIPs
remain at their original revisions. The new artifacts were built from
the files committed through `63bcf2a5` (reader `3038d698`). This is a
local unsigned managed release test, with the existing CPU default.
No networking, browser, AOT, signing or publication work.

## Results

**The standalone app met both limits on all 15 fresh extractions with
graphics inside the app.** The folder package also passed. See the
[raw samples and local evidence hashes](m7-macos-standalone.json).
The input driver and benchmark are committed as `afdbf10f`.

| Sample | Median ms | p95 / max ms | Maximum idle MiB | Within 2,000 ms and 512 MiB |
| --- | ---: | ---: | ---: | ---: |
| Standalone, new extraction every launch | 1,271.9 | 1,537.3 | 342.8 | 15/15 |
| Standalone, repeated launch | 799.6 | 824.9 | 344.3 | 15/15 |
| Folder, new extraction every launch | 1,111.2 | 1,325.1 | 344.3 | 15/15 |

All 48 runs including the three repeat warmups validated 1,589 compiled
inputs, completed the one-effect command and closed normally. No runs
were skipped. A separate trace reached the .NET apphost at 413 ms on
first launch and 3 ms on repeat, with map readiness at 1,255 and 813 ms.
The earlier standalone trace reached the host at 1,246 ms on first launch.
The folder remains faster, with a median 161 ms below the new standalone.

| Archive | SHA-256 |
| --- | --- |
| `build/packages/inside/OpenCiv2-osx-arm64.zip` | `22e5921db7aca0f81edb9a850a41178b613a8bafeb1eaf48b2d5d05f30d0e927` |
| `build/packages/inside-folder/OpenCiv2-osx-arm64-folder.zip` | `5e1bff4decd4b7bd6768ea36d7be7edf3eed3753be8797d93e09665773d7edc0` |

The retained app is `/private/tmp/M7 Inside 京都 db506a/OpenCiv2.app`.
Both new packages have identical hashes for all 399 files in
Contents/MacOS. All 20 logical graphics and font hashes match each
other and the earlier folder package. Both earlier ZIPs still match
their recorded checksums.

## Additional checks

- Locked restore, Release MapProbe build, root and App solution
  formatting and verification, Python and Swift compilation passed.
- Both archive tests passed, including arm64 binaries, permissions,
  inventory, notices, bundled CoreCLR, absence of optional Lua/SQLite,
  missing media and changed final atlas byte. Standalone rejected a
  missing middle part, an outside link to the correct bytes and trailing
  data. Failed admissions left no scratch files.
- Native MapProbe read the extracted standalone parts. All 2,105
  decoded images matched Pillow against the staged pack, all 368
  bindings passed and CPU presentation matched 280/280 frames.
- Both default title launches found the atlas. A separate fresh
  standalone Launch Services run via `open -n` with isolated HOME,
  empty runtime roots and no graphics arguments reached Start in
  1,500 ms. The app owned a visible window and had the expected atlas
  snapshot open. This single title diagnostic is outside the map series.
- One preliminary directed-input experiment timed out at Send. The
  foreground driver using real mouse events passed the next pilot and
  every measured launch. Neither pilot contributes a timing sample.

## What changed

The original standalone control took 2,099–2,146 ms after extraction.
Earlier traces placed most of the delay before the .NET apphost. To
compare physical resource layouts, the diagnostic used fresh copies of
that archive, an invalid argument and time to the first host trace line.
It observed 1,376 and 1,251 ms with the original atlas. Splitting into
64, 32, 16 or 8 MiB files gave 536, 417, 413 and 414 ms respectively.
Gzip gave 1,143 ms. Only the original layout was runnable in that
screening experiment. These single timings informed the choice of
32 MiB and do not count as readiness evidence. The tests do not
identify the responsible macOS subsystem.

In the standalone app, Contents/Resources/assets/data/atlas-hd.pack
is now a directory containing part-0 through part-7. Seven parts are
32 MiB each and the last contains the remainder. The total is
249,808,905 bytes with the original SHA-256
`9e1ec3b46b32f9926cac43e314ca0cd6a0115195bf474e8986a402323c42d007`.
The folder option still ships one regular atlas file beside the app
under OpenCiv2 Graphics. Both use unchanged fonts and approved media.
Move the standalone app alone or the entire folder distribution.

The standalone archive inventory covers every physical part. The
offline verifier rebuilds a temporary logical file for the shared
graphics checks. Runtime opens one contained part at a time and
streams through the existing size and SHA-256 checks into the private
unlinked snapshot. No cache, writes inside the app or extra installed
pack are required. Allow 250 MiB of temporary space per loaded atlas.
Tools that require a regular pack path should use the verified original
pack or the folder distribution. No pin, lock or budget was changed.

## Machine and procedure

Mac mini Mac16,10, Apple M4, 16 GiB, arm64, macOS 27.3 (26C62),
one 1920×1080 screen at 1×, Apple clang 21.0.0, SDK 27.3, Python
3.13.18, pinned .NET SDK 11.0.101, self-contained CoreCLR 11.0.0.
The benchmark runs locally built archives with ditto, clean profiles,
an empty runtime root, a minimal PATH and a working directory outside
the checkout. Fresh series include the first sample and every subsequent
extraction. The repeated series uses one extraction and three scheduled
warmups. No operating system caches were flushed.

Timing starts at process creation and excludes extraction. It ends on
the first 5 ms poll with pinned content, map composition, observer 1,
slots 0–2 and enabled Send with positive dimensions. After one second
the driver takes ten ps RSS readings at 100 ms intervals. It then
activates the real window, clicks Send and Confirm, verifies one effect
and closes via the title bar. This measures idle RSS, not startup peak
memory. The budget check uses the slowest measured launch and highest
idle RSS. With 15 measurements nearest-rank p95 equals the maximum.

The measured command uses explicit graphics paths inside the extraction.
Separate default title launches without those arguments wait for Start,
validate the compiled identity and use lsof to check the live atlas
snapshot size. This evidence concerns direct apphost launch. It does
not establish Finder or downloaded quarantine behavior, notarization
or performance on another Mac.

## Reproduction

Use the [Mac build setup](m7-macos.md) on Apple silicon with matching
Command Line Tools and the staged pinned content. Use fresh output
directories. The measurement commands require an idle foreground
desktop, a standard Mac window with the close button on the left,
Swift and permission to post input. They move the pointer. Use only
trusted locally built ZIPs and run the measurements sequentially.

```sh
dotnet restore solutions/OpenCiv2.App.slnx --locked-mode
dotnet build tests/OpenCiv2.MapProbe -c Release --no-restore
python3 tools/dotnet/package_desktop_macos.py --output build/packages/inside
python3 tools/dotnet/package_desktop_macos.py --folder --output build/packages/inside-folder
dotnet restore solutions/OpenCiv2.App.slnx --locked-mode
S=build/packages/inside/OpenCiv2-osx-arm64.zip
F=build/packages/inside-folder/OpenCiv2-osx-arm64-folder.zip
python3 tools/dotnet/test_desktop_macos.py "$S"
python3 tools/dotnet/test_desktop_macos.py "$F"
D="$(mktemp -d '/private/tmp/M7 Inside 京都.XXXXXX')"
ditto -x -k "$S" "$D"
python3 tools/dotnet/package_desktop_macos.py --verify "$D/OpenCiv2.app"
R="$D/OpenCiv2.app/Contents/Resources"
P=tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll
O=build/m7/inside
mkdir -p "$O"
dotnet "$P" "$R/assets" "$R/fonts" "$O/atlas.json" --atlas-pixels
python3 tools/check_map_assets.py --pack build/desktop/content/assets/data/atlas-hd.pack --decoded-report "$O/atlas.json"
dotnet "$P" "$R/assets" "$R/fonts" "$O/presentation" --presentation-checks
python3 tools/dotnet/measure_desktop_macos.py "$S" --report "$O/fresh.json"
python3 tools/dotnet/measure_desktop_macos.py "$S" --report "$O/repeat.json" --repeat
python3 tools/dotnet/measure_desktop_macos.py "$F" --report "$O/folder.json"
```

For the additional title and diagnostic traces, the local ignored
drivers from the previous round are still available on this Mac.

```sh
source build/m7/inside/env
python3 "$M/default-first.py"
Z="$SINGLE" python3 "$M/trace-first.py"
python3 "$I/services.py"
```
