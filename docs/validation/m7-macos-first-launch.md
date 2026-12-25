# Apple silicon first launch after extraction, 2026-12-25 UTC

Follow-up to [MV14 and idle memory](m7-macos-idle.md), starting from
`32a46220` on `codex/m7-macos`. Earlier archives and measurements are
unchanged. The same Mac mini Mac16,10, M4, 16 GiB, macOS 27.3 (26C62),
arm64, 1920×1080 at 1×, Python 3.13.18, Apple clang 21.0.0, macOS SDK
27.3 and pinned .NET SDK 11.0.101 ran the tests. Unsigned managed
Release, self-contained CoreCLR 11.0.0, CPU default. No Native AOT,
browser, networking, signing or publication work.

## Results

**The folder package meets both budgets. The standalone app still misses
the fresh-launch target.** Both were built from the files committed as
`adb95731`. See the [raw measurements and hashes](m7-macos-first-launch.json).

| Layout and sample | Median ms | p95 / max ms | Peak idle MiB | Within both limits |
| --- | ---: | ---: | ---: | ---: |
| Folder, fresh extractions | 1,110.5 | 1,427.1 | 342.0 | 15/15 |
| Folder, repeated launches | 799.1 | 814.4 | 345.6 | 15/15 |
| Standalone, fresh control | 2,136.1 | 2,145.9 | 343.2 | 0/3 |

All 36 processes, including the three repeated-series warmups, validated
1,588 compiled inputs, completed the one-effect command and exited
normally. The standalone control missed startup in all three attempts
but passed idle memory. Both title launches found their graphics
automatically. No skipped measurements. Locked restore, Release build,
Python compilation, root and App solution formatting and verification
passed. No shared integration change is needed.

The separate traced fresh launches reached the apphost in 259 ms
(folder) and 1,246 ms (standalone). Repeat traces reached it in 6 and
4 ms. These traces are excluded from the uninstrumented measurements.

| Local archive | SHA-256 |
| --- | --- |
| `build/packages/first-folder/OpenCiv2-osx-arm64-folder.zip` | `9dbb1940c0d182f2f5e1331a8b730786b9ec003dfa1b2331798bbb72dcf8c571` |
| `build/packages/first-app/OpenCiv2-osx-arm64.zip` | `8d5a1d87cb3e1800472898bb953a57dc123ffa649acb79b218de50f2c970af69` |

The retained installation is `/private/tmp/M7 First 京都 6a0212/Game 試`.

## Diagnosis

With the earlier idle ZIP, tracing the dynamic loader and .NET host
put the first apphost message at 1,387 ms on a new extraction and 6 ms
on a repeat. The process creation call returned at 2 ms both times.
Actionable Riverbend appeared at 2,247 and 864 ms respectively.
Almost the entire gap preceded managed application code.

Separate disposable extractions timed only the first host trace line
with an invalid argument. An intact app took 1,245 and 1,281 ms.
Omitting Resources reduced that interval to 267 ms. Omitting managed
DLLs gave 1,165 ms and omitting media gave 1,212 ms. Those incomplete
layouts were diagnostic only. Moving media, notices and video into
Resources took 1,250 ms. Making DLLs non-executable also left full
startup over budget. These results isolate the cost to the contents of
the newly extracted bundle. They do not identify the macOS subsystem
responsible. No system caches or security settings were changed.

## Distribution

The default recipe still creates the individually movable app. The new
`--folder` option creates one enclosing OpenCiv2 directory. **Move that
whole directory**, keeping OpenCiv2 Graphics next to OpenCiv2.app.
Only the folder build has the empty Contents/Resources/ExternalGraphics
marker. The app uses a fixed relative directory, never a path read
from the marker. The two packages have identical inventories under
Contents/MacOS. All 20 graphics and font files have identical hashes
in both layouts. The same SHA-256 checks and private atlas snapshot
remain in effect. Allow 250 MiB temporary disk per live graphics pack.

Both archives passed arm64, plist, executable, notice, inventory,
local runtime, missing-media and corrupt-atlas checks. The folder test
renamed the installation, detached the graphics directory and removed
the marker in separate negative checks. The verifier rejected both.
The default title check omitted all graphics arguments, waited for
Start and checked for the open 249,808,905-byte snapshot using lsof.
This checks apphost discovery independently of the benchmark's explicit
graphics paths. Launch Services, downloaded quarantine, Gatekeeper
approval and Finder translocation were not tested in this follow-up.

## Measurement

The first-launch set uses a new ditto extraction for every process.
The folder was renamed before launch. The first three pairs alternate
layout order. No first launches are discarded. The separate repeated
series uses one folder extraction, three scheduled warmups and 15
measured launches. All runs use fresh profiles, an empty DOTNET_ROOT
and a minimal PATH, outside the worktree. Time starts before spawning
the apphost and excludes unpacking. The driver polls every 5 ms for
loaded content, a composed map, slots 0–2, observer 1 and actionable
Send. It validates compiled inputs, waits one second and samples ps
RSS ten times at 100 ms intervals. It then clicks Send and Confirm,
requires one effect and closes the window normally. RSS is idle
resident memory, not startup high-water. The 2,000 ms and 512 MiB
limits and nearest-rank p95 calculation are unchanged.

## Reproduction

Use the earlier pinned [Mac setup](m7-macos.md). The ignored local
build/m7/first-env defines the SDK, native tool paths, archive paths
and installation paths on this machine. Use a clean destination for a
new run. The timing scripts in build/m7 use the same local Swift
input helpers as the earlier record and require an idle foreground
desktop. Run them sequentially. The tracked archive test needs no
input driver.

```sh
source build/m7/first-env
dotnet restore solutions/OpenCiv2.App.slnx --locked-mode
dotnet build tests/OpenCiv2.MapProbe -c Release --no-restore
python3 tools/dotnet/package_desktop_macos.py --folder --output build/packages/first-folder
python3 tools/dotnet/package_desktop_macos.py --output build/packages/first-app
Z="$PWD/build/packages/first-folder/OpenCiv2-osx-arm64-folder.zip"
SINGLE="$PWD/build/packages/first-app/OpenCiv2-osx-arm64.zip"
export Z SINGLE
python3 tools/dotnet/test_desktop_macos.py "$Z"
python3 tools/dotnet/test_desktop_macos.py "$SINGLE"
export D="$(mktemp -d '/private/tmp/M7 First 京都.XXXXXX')"
ditto -x -k "$Z" "$D"
mv "$D/OpenCiv2" "$D/Game 試"
mkdir "$D/empty"
export APP="$D/Game 試/OpenCiv2.app"
export BIN="$APP/Contents/MacOS/OpenCiv2.Desktop"
export R="$D/Game 試/OpenCiv2 Graphics"
python3 tools/dotnet/package_desktop_macos.py --verify "$APP"
dotnet restore solutions/OpenCiv2.App.slnx --locked-mode
python3 "$M/fresh-layouts.py"
python3 "$M/bench-first.py"
python3 "$M/default-first.py"
python3 "$M/trace-folder.py"
Z="$SINGLE" python3 "$M/trace-first.py"
```

The measured command in each fresh profile is equivalent to the following.
For the standalone archive set R to the app's Contents/Resources directory.

```sh
profile="$(mktemp -d "$D/profile.XXXXXX")"
(cd "$D" && env -i HOME="$profile" PATH=/usr/bin:/bin DOTNET_ROOT="$D/empty" "$BIN" \
  --game riverbend --assets "$R/assets" --fonts "$R/fonts" \
  --observe "$profile/state.json" --storage-directory "$profile/storage" \
  --renderer-settings "$profile/renderer.json")
```
