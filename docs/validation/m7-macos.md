# Apple silicon release checks, 2026-12-24 UTC

**Unsigned managed test candidate. Release qualification remains open.**
The self-contained app launches and plays from an extracted directory. Core
networking failures, a map pixel assertion, desktop RSS, browser delivery and
performance, and device gates remain open. The [machine-readable record](m7-macos.json)
lists each failed and skipped core case, native input checks, measurements and
local report hashes. No peer, private installation or original executable was used.

## Scope and machine

- Separate worktree on `codex/m7-macos` from verified
  `cb07bffb6a0212dcdfc653a1d12af9551b8832a9`. Initial core, inventory and X02
  used that revision. The registry, selection and coverage SHA-256 values were
  `f83adddc9e5bff8c4b6e082df5be31c435d4ed612e4da4dc9b3c6318c06ce3a9`,
  `2b435ef96fcccfd2c725d4ab4d0359caf906205f5cc9650a022ab809605ee167` and
  `aea878dd4c92b6a273183e02d1d8541b846887817748d1a2fb6f0696c67e2bba`.
  The [Linux record](../m7.md) and [earlier Mac checks](m2-macos-fixes-2026-11-20.md)
  retain their own revisions and scope.
- CLI archives were made before the storage test changes and desktop host edits.
  See their embedded source manifests. The managed candidate was built before
  committing the patch. Its host and provider correspond to `3bd0ec70` and
  `64fc6ad8`, its package recipe to `d323590f`. The repeat core suite used the
  test edits in `ac03026b`. The AOT retry used the project graph in `fbb2796a`.
- Mac mini Mac16,10, M4, 16 GiB, Darwin arm64, macOS 27.3 (26C62), one
  1920×1080 screen at 1×. Apple clang 21.0.0 (clang-2100.5.3.3), SDK 27.3,
  GNU Make 3.81. Python 3.13.18, .NET SDK 11.0.101 (official arm64 tarball
  checked against the Microsoft release SHA-512), installed CoreCLR 11.0.1,
  distributed CoreCLR 11.0.0. Node 24.22.3, Playwright 1.58.2, Chromium
  145.0.7632.6 and Safari 27.3. Isolated SDK, home and NuGet cache under
  `build/m7`. Prior local Python, Node and Chromium tools reused read-only.
- The first native audio and SQLite links mixed Xcode clang-2100.1.1.101
  with newer Command Line Tools stubs. Both rejected arm64e.x1. Selecting
  matching Command Line Tools fixed both. The first SQLite package and its
  archive test failed in sequence before this correction.

## Results

| Check | Observed result |
| --- | --- |
| Locked core Release | First run 4,019 passed, 50 failed, 11 skipped. Repeat 4,023 passed, 46 failed, 11 skipped. Three assertions used the lexical temp directory and two text snapshots were queried with the wrong working identity. Tests now retain the canonical directory used by native storage. Both runs skipped nine provider tests, isolated device audio and one Windows sharing test. |
| M6 handoff | All repeat failures were DesktopNetworkTests. 38 missing connection IDs, three reconnect and two rebind timeouts, two founding countdown mismatches and one offer balance mismatch (87 versus 100). Individual failing variants changed across runs. No networking changes. |
| Foundation | Inventory passed for 65 specifications, 15 operations, 32 keys, 57 cases and 23 integration descriptions. Native X02 passed all 50 controlled and seven replay cases. Adapter checks passed 7, script checks 8 and session checks 4. No whole-game or peer claim. |
| CLI | Extracted base 43/43, SQLite 49/49, no skips. Bundled CoreCLR, manifest rejection, disabled base export and SQLite 3.54.1 checked. SQLite managed suite 5/5. |
| App | Locked Release build, root and App format then verification passed. Nine identity validator tests and four video receipt tests passed. Binding, timer and hotseat owner probes passed. Bundled entry 280, cold resume 138, autosave 56 and music 50 checks passed. Resume and autosave first failed in unrelated output directories, then passed in sequence against entry's shared storage. The first music probe lacked ffprobe, then passed with the verified extracted provider beside MapProbe. |
| Pixels | CPU presentation passed 280 retained/fresh comparisons. Native matrix stopped at MV14. No pixel in the saved silhouette matched #f4eee1 exactly. The most frequent body sample in the inspection window was #f2ecdf. Keep the exact assertion for shared renderer review. |
| Audio and movies | 400 offline PCM checks passed with a separate test-only miniaudio 0.11.26 build. FFmpeg 8.0.4 and ffprobe verified arm64, OS linkage, restricted protocols, formats, notices and source. Nine synthetic AVI tests passed including cancellation, bad input, ranges and absent audio. The invalid/cancelled Vorbis test passed. The encoder fixture lacked Ogg output and libvorbis so the owned stereo Vorbis test failed at fixture creation. Independently, the extracted provider decoded the first 50 ms of all 90 pinned Ogg files to nonempty PCM. Missing required media produced a diagnostic and nonzero exit. |
| Native AOT | Initial locked restore failed NU1004. Only the osx-arm64 opt-in lock lacked the existing Platform.Native → Network project edge. Correcting it restored successfully. Publish failed IL2026 and IL3050 at the four graphics preference serialization calls. No AOT execution claim or analyzer suppression. |

## Extracted installation

All paths here are relative to the dedicated Mac worktree. Keep the ZIP and
its adjacent checksum and START.txt together. Verify before opening. The
candidate targets Apple silicon macOS with its standard system libraries and
frameworks. No system FFmpeg, Python, SDK or separately installed .NET is
needed to play. Earlier OS versions, quarantine and Gatekeeper distribution
are untested. There was no signing, notarization or upload.

| Artifact | SHA-256 |
| --- | --- |
| `build/packages/candidate/OpenCiv2-osx-arm64.zip` | `bb09068fe438f3a452363b7c0e03e4d6dece19b38d15d13bacae73e8d1e45524` |
| `build/packages/oc2-osx-arm64.tar.gz` | `b780060bd143f499a0dd010fe36f1743d128d901ca83dfacac1c8f6974455fb7` |
| `build/packages/oc2-sqlite-osx-arm64.tar.gz` | `be95d97a92bdbc6176600619d898cc6e999f9f03dacefff46c4700e42a64eb71` |

The Mac wrapper publishes to Contents/MacOS with a native apphost. It uses the
existing graphics allowlist for release 2026.11.08.1 and DejaVu 2.37 under
Contents/Resources. The normal desktop publish verifies 91 free media entries.
The notice collector includes 28 locked packages and 42 notice files, along
with native receipts and runtime provenance. Both the managed graph and shipped
binaries exclude Lua and SQLite. There is no project .icns. Finder uses the
generic icon. No optional automation or DB export is advertised.

A direct locked RID restore failed NU1004. The wrapper copies ordinary lock
graphs into its temporary directory with an empty net11.0/osx-arm64 target.
A dependency change still fails locked restore. Global locks are untouched.
The package inventory binds each shipped file except itself. The external
checksum covers the ZIP. Local tests rejected a removed execute bit and a
changed or missing provider notice. The first host trace check compared /var
with /private/var. Canonicalizing the extraction directory fixed the comparison.

The preliminary shell launcher archive in build/packages/macos is superseded.
The candidate was extracted with ditto under `/private/tmp/M7 Release 京都 6a0212`.
With a test home, empty runtime roots and PATH limited to /usr/bin and /bin,
a no-argument LaunchServices open showed the title and **Full graphics**.
Trace output identified Contents/MacOS/libcoreclr.dylib. Finder's Open command
on the selected bundle reactivated that same isolated process. A separate
cold double-click under a new macOS login remains unverified. The build machine
still had its SDK and checkout elsewhere. The default ApplicationData base was
verified separately. Saves normally live under
`~/Library/Application Support/OpenCiv2/storage`. The interaction runs passed
explicit storage and renderer settings to avoid the user's profile.

With clean storage, choose Start a New Game, Small, Chieftain, standard rules
and Romans. Dismiss the hint. Ctrl+S saved Candidate.oc2save. Ctrl+Shift+Q,
Tab and Space confirmed exit. Reopen with `--game loaded --load-save PATH`.
Caesar, turn 1, 4000 BC and the observation matched. End Turn reached turn 2.
Close the game, confirm, choose Hotseat, a small world, no limit and two
players. Continue through the barbarian turn and both human prompts. Caesar
and Hammurabi each reached CanAct. Each handoff had focus and concealed play,
map and commands. Both processes exited 0. This tests native self-continuation.

### Input and services

The earlier local M2 mac-input and mac-window Swift tools supplied real CGEvent
and Accessibility actions. The ignored driver uses the extracted executable,
`--game riverbend`, the installed graphics roots and fresh storage. Identity
validation matched 1,587 inputs on all four successful sessions. 29 shell
checks and nine map checks passed including initial keyboard focus, one-effect
confirmation, no-op, rejection, Tab, Escape, Command+Enter/G, native menu
dispatch, drag/pan/wheel, fullscreen entry and restoration and native close.
Dispatcher ticks advanced during menu tracking and a file panel. A cancelled
panel returned focus to Import. Import and export preserved 131,077 bytes.
Preferences and the file survived restart, then removal succeeded.

First input attempts timed out with inactive windows or rapidly resubmitted
controls. Activating the title bar and allowing layout to settle fixed driver
delivery. The map test first expected “Remembered features Road” but the actual
tile at (12,4) reports “River · Remembered road”. The Mac rerun checked the
current wording and coordinates. Flag the stale expectation in the X11 driver.
The setup pilot also assumed an 800-point height and a dictionary prompt
during gameplay. The corrected driver measures the client area and distinguishes
gameplay prompts. Keyboard Option+E then E and Unicode input displayed
“Café 京都” in the focused console with zero effects. The native accessibility tree exposed all ten named setup buttons, Riverbend controls and its text field. The field had no title or description in this sample. Real input-method
candidate selection, VoiceOver, mixed physical displays and Retina transitions
remain open. Timed hotseat and native tracking were separate tests. Peer
delivery or a deadline expiring while tracking remains unverified. No isolated
device sink, speaker listening, device removal or physical A/V sync claim.

### Browser handoff

The standard production publish failed IL2026 in NewGameView, SeamView.Actions
and SinglePlayerView. A diagnostic publish with trimming off and JSON
reflection enabled ran the current browser seam. It exposes Riverbend,
storage and display services. It has no qualified title-to-single-player or
hotseat path, script/task persistence or explicit network resume rejection.
Linux M7 should restore trim-safe serialization and exercise those release flows.
The MapBrowser project also failed CS0234 in NativeMapMatrix.cs at the native
ClassicArtwork capture. The local diagnostic MSBuild override used a monitored
copy without the native-only no-atlas loop. No complete browser matrix claim.

SafariDriver refused sessions because remote automation was disabled. No
settings were changed. Two ephemeral loopback origins served the diagnostic
WASM output with local test modules. Safari loaded graphics and observer 1.
IndexedDB write, navigation, read, list and removal passed. A synthetic file
and intercepted export blob preserved four bytes. Injected storage denial
raised SecurityError. Audio resume denial returned unavailable and a genuine
page exit cancelled a pending loop. The second page used Safari's real picker.
Cancel and a four-byte import passed. A user gesture completed silent Web Audio.
Export raised Safari's download permission prompt. Cancel produced no named
file. No completed download, physical audibility or app-level denial feedback
claim. Test modules used the real storage and audio JS services directly.

## Performance

The managed Riverbend command below ran in 18 new processes with clean storage.
Timing from process start to loaded map composition, actionable Send and slots
0–2 used 5 ms polling. Each run clicked Send and Confirm, verified one effect,
then closed normally. Discarding three warmups, median was 769.0 ms and
nearest-rank p95/max 791.0 ms, within 2,000 ms. After one second the driver
sampled RSS ten times at 100 ms intervals with ps. Maximum idle RSS 621.8 MiB
**exceeds 512 MiB**. Startup high-water was not measured.

One fresh Safari origin and one repeat reached actionable layout plus another
animation frame in 5,745 and 5,409 ms. Resource Timing reported 308,915,951
and 249,811,305 transfer bytes. The repeat exceeded 3,000 ms and both exceeded
25 MiB. This diagnostic pair cannot qualify the 15-run production budgets.

Hardware Chromium WebGL on ANGLE (Apple M4, OpenGL 4.1), CPU composition,
1920×1080 at 1×, full dirty world, three runs of 30 warmups and 300 samples
gave p95 54.53/59.99/58.07 ms and p99 55.09/63.31/59.25 ms. All three endpoints
matched fresh renders. All runs **exceeded 16.7/33.3 ms**. Formatting and
desktop diagnostics overlapped this run. Desktop input checks also overlapped
parts of the separate native CPU raster sweep. These diagnostics do not
establish isolated performance or input-to-display latency. Budgets and CPU
defaults are unchanged.

MapProbe used installed .NET 11.0.1, CPU dirty-world, 30 warmups and 300
measured frames per run. All 2,700 matched fresh frames. Offscreen results
met the numeric limits. Screen scale and physical presentation remain separate.

| Surface | Three p95 values (ms) | Three p99 values (ms) |
| --- | --- | --- |
| 1920×1080 1× | 5.49 / 5.28 / 5.49 | 9.05 / 6.27 / 6.24 |
| 3840×2160 1× | 8.18 / 8.30 / 7.98 | 8.83 / 11.05 / 8.65 |
| 5120×2880 2× | 10.01 / 10.47 / 10.34 | 11.42 / 11.33 / 11.56 |

## Reproduction and integration

Run at the repository root with SDK 11.0.101, Python 3.13 and matching
Command Line Tools. Use fresh output paths. The commands below show the
successful setup sequence and the tests to rerun, including known failures.
The ignored build/m7 directory retains logs, native input drivers, test-only
fixture encoder, machine reports and the exact local diagnostic overrides.
No earlier validation record was replaced.

```sh
export DEVELOPER_DIR=/Library/Developer/CommandLineTools
export DOTNET_CLI_HOME="$PWD/build/m7/home" NUGET_PACKAGES="$PWD/build/m7/nuget"
export DOTNET_ROOT="$PWD/build/m7/sdk"
export PATH="$DOTNET_ROOT:$PATH"
M="$PWD/build/m7"
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test --project tests/OpenCiv2.Base.Tests -c Release --no-build --no-restore
python3 tools/check_conformance.py
A=tests/OpenCiv2.ConformanceAdapter/bin/Release/net11.0/OpenCiv2.ConformanceAdapter.dll
python3 tools/dotnet/run_conformance.py --report "$M/conformance-native.json" --adapter dotnet "$A"
python3 tools/dotnet/test_conformance.py --adapter dotnet "$A"
python3 tests/conformance_script_adapter.py dotnet "$A"
python3 tests/conformance_session_adapter.py dotnet "$A"
python3 tools/dotnet/build_sqlite.py
python3 tools/dotnet/package_cli.py
python3 tools/dotnet/test_package.py build/packages/oc2-osx-arm64.tar.gz --report "$M/package-base.json"
python3 tools/dotnet/package_cli.py --sqlite
python3 tools/dotnet/test_package.py build/packages/oc2-sqlite-osx-arm64.tar.gz --report "$M/package-sqlite.json"
dotnet restore solutions/OpenCiv2.Sqlite.slnx --locked-mode
dotnet test --project tests/OpenCiv2.Sqlite.Tests -c Release --no-restore
python3 play.py --setup-only
python3 tools/dotnet/build_video.py
python3 tools/dotnet/test_video_build.py
dotnet restore solutions/OpenCiv2.App.slnx --locked-mode
dotnet build solutions/OpenCiv2.App.slnx -c Release --no-restore
python3 tools/dotnet/package_desktop_macos.py --output build/packages/candidate
Z=build/packages/candidate/OpenCiv2-osx-arm64.zip
python3 tools/dotnet/test_desktop_macos.py "$Z"
D=$(mktemp -d '/private/tmp/M7 Release 京都.XXXXXX')
ditto -x -k "$Z" "$D"
APP="$D/OpenCiv2.app"
R="$APP/Contents/Resources"
BIN="$APP/Contents/MacOS/OpenCiv2.Desktop"
mkdir -p "$D/profile/Library/Application Support" "$D/empty"
python3 tools/dotnet/package_desktop_macos.py --verify "$APP"
open -n --env "HOME=$D/profile" --env "DOTNET_ROOT=$D/empty" --env 'PATH=/usr/bin:/bin' "$APP"
# Quit before the next run. Omit --game and its graphics arguments for title setup.
env -i HOME="$D/profile" PATH=/usr/bin:/bin DOTNET_ROOT="$D/empty" "$BIN" \
  --game riverbend --assets "$R/assets" --fonts "$R/fonts" --observe "$D/state.json" \
  --storage-directory "$D/profile/storage" --renderer-settings "$D/profile/renderer.json"
P=tests/OpenCiv2.MapProbe/bin/Release/net11.0
cp -R "$APP/Contents/MacOS/video" "$P/"
for t in desktop-binding turn-timer hotseat-owner music-ui presentation; do
  dotnet "$P/OpenCiv2.MapProbe.dll" "$R/assets" "$R/fonts" "$M/$t.json" "--$t-checks"
done
for t in startup resume autosave; do
  dotnet "$P/OpenCiv2.MapProbe.dll" "$R/assets" "$R/fonts" "$M/bundled" "--bundled-$t-checks"
done
python3 tools/dotnet/build_map_art_cases.py "$M/art"
dotnet "$P/OpenCiv2.MapProbe.dll" "$R/assets" "$R/fonts" "$M/gallery" --matrix "$M/art"
dotnet "$P/OpenCiv2.MapProbe.dll" "$R/assets" "$R/fonts" "$M/dirty.json" --performance dirty-world
python3 tools/dotnet/build_audio.py --test --output "$M/pcm" --archive build/audio/native/miniaudio.tar.gz
python3 tools/dotnet/test_audio_native.py "$M/pcm/liboc2_audio.dylib" "$M/pcm.json"
dotnet restore src/OpenCiv2.Desktop -p:Oc2DesktopAot=true --locked-mode
dotnet publish src/OpenCiv2.Desktop -c Release -p:Oc2DesktopAot=true --no-restore -o "$M/aot"
```

The AVI fixture encoder was built separately from the same verified FFmpeg
archive. From the extracted source run the following, then set
`OC2_TEST_VIDEO_FIXTURE_FFMPEG` to the absolute path of that ffmpeg for the
[provider test commands](../content/video-profile.md). Production decoding
uses the two binaries in build/video/native. Never ship the fixture encoder.

```sh
./configure --disable-autodetect --disable-network --disable-everything --disable-doc \
  --disable-debug --disable-ffprobe --enable-encoder=cinepak,pcm_s16le,rawvideo \
  --enable-decoder=rawvideo,pcm_f32le --enable-protocol=file \
  --enable-demuxer=rawvideo,pcm_f32le --enable-muxer=avi \
  --enable-filter=scale,format,aresample,aformat
make -j5 ffmpeg
```

For the web diagnostics follow [browser setup](../BUILDING.md#browser) with
wasm-tools 11.0.1. After the production failure add
`-p:PublishTrimmed=false -p:JsonSerializerIsReflectionEnabledByDefault=true`
to the browser publish. The local map test publish used
`-p:CustomAfterMicrosoftCommonTargets=$M/map.targets`. Stage both with
stage_browser_content.py, including --art-cases and --acceptance for MapBrowser.
The Mac-only diagnostic drivers assume the local paths in build/m7/env.

```sh
source build/m7/env
node tools/dotnet/measure_map_browser.cjs "$MAP" "$M/perf" --backend=webgl \
  --renderer=cpu --size=1920x1080 --density=1 --warmup=30 --samples=300 \
  --runs=3 --details=full --modes=dirty
python3 tools/dotnet/check_map_browser_performance.py "$M/perf"
```

Linux integration should retain the video builder hooks and Mac module together.
The builder hash changed, so rebuild existing Linux providers before verifying
receipts. Keep the desktop identity input aligned with write_identity.py.
The Apple wrapper depends on the common notice collector, CLI inventory/archive
helpers and graphics allowlist. Replace its temporary lock adaptation with the
common desktop RID graph when available. The Mac AOT project edge needs review
for other RIDs. Leave all M6 network fixes to the owner and repeat the failed
cases on the combined revision before publishing.

### Setup details and exclusions

Earlier setup failures also included sandbox DNS, no SDK on the default
PATH, invoking the PCM driver before supplying its library/report arguments,
and running a temporary ApplicationData path probe inside the repository where
the identity target required a project file. Network access for pinned inputs,
the local SDK, explicit PCM inputs and a probe outside the repository resolved
these. The first FFmpeg link inspection rejected three additional Apple
frameworks. CoreFoundation, CoreVideo and CoreMedia now have explicit system
paths alongside libSystem. The first window check ran before the observation
existed and an initial Swift session query used an invalid CFDictionary
subscript. Both were corrected. Safari navigation interrupted an outstanding
loopback request. Persistent storage was checked after navigation.

To repeat media checks after the core build, set the following paths and
run each class separately. The second class requires a fixture encoder with
Ogg and libvorbis support for a full pass.

```sh
export OC2_TEST_NATIVE_VIDEO=1
export OC2_TEST_FFMPEG="$PWD/build/video/native/ffmpeg"
export OC2_TEST_FFPROBE="$PWD/build/video/native/ffprobe"
export OC2_TEST_VIDEO_FIXTURE_FFMPEG="$M/fixture/ffmpeg-8.0.4/ffmpeg"
for suite in NativeVideoTests NativeVorbisTests; do
  dotnet test --project tests/OpenCiv2.Base.Tests -c Release --no-build --no-restore -- --filter-class "*$suite"
done
```

No x64, alternate physical displays, physical input latency, private network
qualification, browser eviction, long-session or other-platform claims follow
from this run. Historical Mac evidence was left in place.
